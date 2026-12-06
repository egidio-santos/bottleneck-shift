namespace Quantum {
  using Photon.Deterministic;

  public enum ThrowOutcome {
    Breaks,
    LandsOnMachine,
    LandsOnShelf,
    Ships,
    Caught
  }

  public readonly struct ThrowAim {
    public readonly FPVector2 From;
    public readonly FPVector2 Landing;
    public readonly EntityRef Target;
    public readonly ThrowOutcome Outcome;

    public ThrowAim(FPVector2 from, FPVector2 landing, EntityRef target, ThrowOutcome outcome) {
      From = from;
      Landing = landing;
      Target = target;
      Outcome = outcome;
    }

    public bool IsSafe => Outcome != ThrowOutcome.Breaks;
  }

  public static unsafe class ToteThrows {
    enum AimTier {
      OnTheLine,
      InTheCone,
      ShelfInTheCone
    }

    readonly struct Candidate {
      public readonly EntityRef Entity;
      public readonly AimTier Tier;
      public readonly FP Rank;

      public Candidate(EntityRef entity, AimTier tier, FP rank) {
        Entity = entity;
        Tier = tier;
        Rank = rank;
      }

      public bool BeatsOrNone(Candidate other) {
        if (other.Entity == EntityRef.None) {
          return true;
        }
        return Tier != other.Tier ? Tier < other.Tier : Rank < other.Rank;
      }
    }

    public static int AimTicksNeeded(Frame f) => ShiftAssets.ToTicks(f, ShiftAssets.Worker(f).ThrowAimSeconds);

    public static ThrowAim Aim(Frame f, EntityRef workerEntity) {
      var worker = f.Unsafe.GetPointer<Worker>(workerEntity);
      var config = ShiftAssets.Worker(f);
      var origin = f.Get<Transform2D>(workerEntity).Position;
      var from = origin + worker->Facing * config.CarryOffset;
      if (!f.Unsafe.TryGetPointer<Tote>(worker->Tote, out var tote)) {
        return new ThrowAim(from, from, EntityRef.None, ThrowOutcome.Breaks);
      }
      var line = new ThrowLine(origin, worker->Facing, config.ThrowRange);
      var target = BestSafeTarget(f, workerEntity, line, tote, config).Entity;
      FPVector2 landing;
      if (target != EntityRef.None) {
        landing = f.Get<Transform2D>(target).Position;
      } else {
        target = FirstStationOnLine(f, line, out var distance);
        landing = line.PointAt(distance);
      }
      var catcher = FirstCatcherOnFlight(f, workerEntity, from, landing, FlightTicks(f, from, landing));
      if (catcher != EntityRef.None) {
        return new ThrowAim(from, f.Get<Transform2D>(catcher).Position, catcher, ThrowOutcome.Caught);
      }
      return new ThrowAim(from, landing, target, ExpectedOutcome(f, target, tote));
    }

    static int FlightTicks(Frame f, FPVector2 from, FPVector2 to) {
      var config = ShiftAssets.Worker(f);
      var ticks = FPMath.RoundToInt((to - from).Magnitude / config.ThrowSpeed * f.UpdateRate);
      return System.Math.Max(ShiftAssets.ToTicks(f, config.ThrowMinFlightSeconds), ticks);
    }

    static FPVector2 FlightPosition(FPVector2 from, FPVector2 to, int elapsedTicks, int flightTicks) {
      return FPVector2.Lerp(from, to, (FP)elapsedTicks / flightTicks);
    }

    static EntityRef FirstCatcherOnFlight(Frame f, EntityRef thrower, FPVector2 from, FPVector2 to, int flightTicks) {
      for (int tick = 1; tick <= flightTicks; tick++) {
        var catcher = CatcherAt(f, FlightPosition(from, to, tick, flightTicks), thrower);
        if (catcher != EntityRef.None) {
          return catcher;
        }
      }
      return EntityRef.None;
    }

    static Candidate BestSafeTarget(Frame f, EntityRef thrower, ThrowLine line, Tote* tote, WorkerConfig config) {
      var coneCos = FPMath.Cos(config.ThrowAssistConeDegrees * FP.Deg2Rad);
      var best = default(Candidate);
      foreach (var pair in f.Unsafe.GetComponentBlockIterator<Machine>()) {
        if (pair.Component->Tote == EntityRef.None && !IsAwaitingAThrow(f, pair.Entity)) {
          ConsiderStation(f, pair.Entity, line, coneCos, AimTier.InTheCone, ref best);
        }
      }
      if (ToteRules.IsFinished(ShiftAssets.Shift(f), tote)) {
        foreach (var pair in f.Unsafe.GetComponentBlockIterator<Dock>()) {
          ConsiderStation(f, pair.Entity, line, coneCos, AimTier.InTheCone, ref best);
        }
      }
      foreach (var pair in f.Unsafe.GetComponentBlockIterator<Shelf>()) {
        if (pair.Component->Tote == EntityRef.None && !IsAwaitingAThrow(f, pair.Entity)) {
          ConsiderStation(f, pair.Entity, line, coneCos, AimTier.ShelfInTheCone, ref best);
        }
      }
      foreach (var pair in f.Unsafe.GetComponentBlockIterator<Worker>()) {
        if (pair.Entity != thrower && pair.Component->Tote == EntityRef.None && !IsAwaitingAThrow(f, pair.Entity)) {
          var center = f.Get<Transform2D>(pair.Entity).Position;
          var onLine = line.HitsCircle(center, config.CatchRadius, out var entry);
          Consider(pair.Entity, center, onLine, entry, line, coneCos, AimTier.InTheCone, ref best);
        }
      }
      return best;
    }

    static void ConsiderStation(Frame f, EntityRef entity, ThrowLine line, FP coneCos, AimTier coneTier, ref Candidate best) {
      var center = f.Get<Transform2D>(entity).Position;
      var onLine = line.HitsBox(center, f.Get<Station>(entity).HalfSize, out var entry);
      Consider(entity, center, onLine, entry, line, coneCos, coneTier, ref best);
    }

    static void Consider(EntityRef entity, FPVector2 landing, bool onLine, FP entry, ThrowLine line, FP coneCos, AimTier coneTier,
      ref Candidate best) {
      var toLanding = landing - line.Origin;
      var distance = toLanding.Magnitude;
      if (distance > line.Length || distance < FP.EN3) {
        return;
      }
      var cos = FPVector2.Dot(toLanding / distance, line.Direction);
      if (!onLine && cos < coneCos) {
        return;
      }
      var candidate = onLine ? new Candidate(entity, AimTier.OnTheLine, entry) : new Candidate(entity, coneTier, -cos);
      if (candidate.BeatsOrNone(best)) {
        best = candidate;
      }
    }

    static EntityRef FirstStationOnLine(Frame f, ThrowLine line, out FP distance) {
      var floorHalf = ShiftAssets.Floor(f).Size / 2 - ToteRules.HalfSize(ShiftAssets.Floor(f));
      distance = line.DistanceToEdge(floorHalf);
      var struck = EntityRef.None;
      foreach (var pair in f.Unsafe.GetComponentBlockIterator<Station>()) {
        var center = f.Get<Transform2D>(pair.Entity).Position;
        if (line.HitsBox(center, pair.Component->HalfSize, out var entry) && entry < distance) {
          distance = entry;
          struck = pair.Entity;
        }
      }
      return struck;
    }

    static ThrowOutcome ExpectedOutcome(Frame f, EntityRef target, Tote* tote) {
      if (f.Unsafe.TryGetPointer<Machine>(target, out var machine)) {
        return machine->Tote == EntityRef.None && !IsAwaitingAThrow(f, target) ? ThrowOutcome.LandsOnMachine : ThrowOutcome.Breaks;
      }
      if (f.Has<Dock>(target)) {
        return ToteRules.IsFinished(ShiftAssets.Shift(f), tote) ? ThrowOutcome.Ships : ThrowOutcome.Breaks;
      }
      if (f.Unsafe.TryGetPointer<Shelf>(target, out var shelf)) {
        return shelf->Tote == EntityRef.None && !IsAwaitingAThrow(f, target) ? ThrowOutcome.LandsOnShelf : ThrowOutcome.Breaks;
      }
      return ThrowOutcome.Breaks;
    }

    static bool IsAwaitingAThrow(Frame f, EntityRef entity) {
      foreach (var pair in f.Unsafe.GetComponentBlockIterator<Tote>()) {
        if (pair.Component->Place == TotePlace.Flying && pair.Component->FlightTarget == entity) {
          return true;
        }
      }
      return false;
    }

    public static void Launch(Frame f, EntityRef workerEntity) {
      var aim = Aim(f, workerEntity);
      var worker = f.Unsafe.GetPointer<Worker>(workerEntity);
      var toteEntity = worker->Tote;
      var tote = f.Unsafe.GetPointer<Tote>(toteEntity);

      ToteRules.Place(f, toteEntity, TotePlace.Flying, EntityRef.None);
      tote->FlightFrom = aim.From;
      tote->FlightTo = aim.Landing;
      tote->FlightTicks = FlightTicks(f, aim.From, aim.Landing);
      tote->FlightElapsedTicks = 0;
      tote->FlightTarget = aim.Target;
      tote->Thrower = workerEntity;
      f.Unsafe.GetPointer<Transform2D>(toteEntity)->Position = aim.From;
      worker->Tote = EntityRef.None;
      worker->AimTicks = 0;
      f.Global->Tally.TotesThrown += 1;
      f.Events.ToteThrown(toteEntity, workerEntity, aim.Target, aim.Landing, aim.IsSafe);
    }

    public static void Advance(Frame f, EntityRef toteEntity) {
      var tote = f.Unsafe.GetPointer<Tote>(toteEntity);
      tote->FlightElapsedTicks += 1;
      var position = FlightPosition(tote->FlightFrom, tote->FlightTo, tote->FlightElapsedTicks, tote->FlightTicks);
      f.Unsafe.GetPointer<Transform2D>(toteEntity)->Position = position;

      var catcher = CatcherAt(f, position, tote->Thrower);
      if (catcher != EntityRef.None) {
        var thrower = tote->Thrower;
        ToteRules.Place(f, toteEntity, TotePlace.Carried, catcher);
        f.Unsafe.GetPointer<Worker>(catcher)->Tote = toteEntity;
        f.Events.ToteCaught(toteEntity, catcher, thrower);
        return;
      }
      if (tote->FlightElapsedTicks >= tote->FlightTicks) {
        Arrive(f, toteEntity, tote, position);
      }
    }

    static EntityRef CatcherAt(Frame f, FPVector2 position, EntityRef thrower) {
      var reach = ShiftAssets.Worker(f).CatchRadius;
      var best = EntityRef.None;
      var bestDistance = FP.UseableMax;
      foreach (var pair in f.Unsafe.GetComponentBlockIterator<Worker>()) {
        if (pair.Entity == thrower || pair.Component->Tote != EntityRef.None) {
          continue;
        }
        var distance = (f.Get<Transform2D>(pair.Entity).Position - position).Magnitude;
        if (distance <= reach && distance < bestDistance) {
          best = pair.Entity;
          bestDistance = distance;
        }
      }
      return best;
    }

    static void Arrive(Frame f, EntityRef toteEntity, Tote* tote, FPVector2 position) {
      var target = tote->FlightTarget;
      if (f.Unsafe.TryGetPointer<Machine>(target, out var machine) && machine->Tote == EntityRef.None) {
        ToteRules.LoadOnMachine(f, toteEntity, target);
        f.Events.ToteLanded(toteEntity, target, position, false);
        return;
      }
      if (f.Has<Dock>(target) && ToteRules.IsFinished(ShiftAssets.Shift(f), tote)) {
        f.Events.ToteLanded(toteEntity, target, position, true);
        ToteRules.Ship(f, toteEntity);
        return;
      }
      if (f.Unsafe.TryGetPointer<Shelf>(target, out var shelf) && shelf->Tote == EntityRef.None) {
        ToteRules.SetOnShelf(f, toteEntity, target);
        f.Events.ToteLanded(toteEntity, target, position, false);
        return;
      }
      Break(f, toteEntity, tote, target, position);
    }

    static void Break(Frame f, EntityRef toteEntity, Tote* tote, EntityRef struck, FPVector2 position) {
      var partType = tote->PartType;
      var partCount = tote->PartCount;
      var lostCents = Ledger.Break(f, partType, partCount);
      f.Events.ToteBroken(struck, position, partType, partCount, lostCents);
      f.Destroy(toteEntity);
    }
  }
}
