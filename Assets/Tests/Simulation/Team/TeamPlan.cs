namespace BottleneckShift.Simulation.Tests {
  using System;
  using System.Collections.Generic;
  using System.Linq;
  using Quantum;
  using UnityEngine;

  public readonly struct ReleaseRecord {
    public readonly int Tick;
    public readonly int PartType;
    public readonly int Parts;

    public ReleaseRecord(int tick, int partType, int parts) {
      Tick = tick;
      PartType = partType;
      Parts = parts;
    }
  }

  public sealed class TeamClaims {
    readonly Dictionary<string, WorkerScript> _owners = new Dictionary<string, WorkerScript>();
    readonly List<string> _scratch = new List<string>();

    public bool IsFreeFor(string key, WorkerScript worker) => !_owners.TryGetValue(key, out var owner) || owner == worker;

    public bool Take(string key, WorkerScript worker) {
      if (!IsFreeFor(key, worker)) {
        return false;
      }
      _owners[key] = worker;
      return true;
    }

    public void Drop(string key, WorkerScript worker) {
      if (_owners.TryGetValue(key, out var owner) && owner == worker) {
        _owners.Remove(key);
      }
    }

    public void DropAll(WorkerScript worker) {
      _scratch.Clear();
      _scratch.AddRange(_owners.Where(pair => pair.Value == worker).Select(pair => pair.Key));
      _scratch.ForEach(key => _owners.Remove(key));
    }

    public static string Feed(int machine) => "feed " + machine;
    public static string Unload(int machine) => "unload " + machine;
    public static string Tote(EntityRef tote) => "tote " + tote;
    public static string Spot(int spot) => "spot " + spot;
    public const string Release = "release";
  }

  public sealed unsafe class TeamPlan {
    const int Tps = ShiftDriver.TicksPerSecond;
    const float ReleaseHandlingSeconds = 8f;
    const float HandlingBetweenMachinesSeconds = 4f;
    const float CarryToDockSeconds = 5f;
    const float SetupSkipBonusSeconds = 40f;

    static readonly Vector2[] Sides = { Vector2.down, Vector2.up, Vector2.left, Vector2.right };

    public readonly TeamPolicy Policy;
    public readonly List<ReleaseRecord> Releases = new List<ReleaseRecord>();
    public readonly TeamClaims Claims = new TeamClaims();

    readonly TeamShift _team;
    readonly int[][] _stagesBySeat;
    int _lastReleasedType = -1;

    public TeamPlan(TeamShift team, TeamPolicy policy, int workerCount) {
      _team = team;
      Policy = policy;
      _stagesBySeat = RolesFor(workerCount, Map.Machines.Length + 1);
    }

    public static int[][] RolesFor(int workerCount, int stageCount) {
      var all = Enumerable.Range(0, stageCount).ToArray();
      switch (workerCount) {
        case 1: return new[] { all };
        case 2: return new[] { new[] { 0, 1 }, new[] { 2, 3 } };
        case 3: return new[] { new[] { 0, 1 }, new[] { 2 }, new[] { 3, 2 } };
        default: return Enumerable.Range(0, workerCount).Select(i => new[] { Math.Min(i, stageCount - 1) }).ToArray();
      }
    }

    ShiftDriver Driver => _team.Driver;
    FloorMap Map => _team.Map;
    Frame F => Driver.Frame;
    ShiftConfig Shift => Driver.Shift;
    int Clock => F.Global->ClockTicks;
    int MachineCount => Map.Machines.Length;

    Machine MachineAt(int index) => F.Get<Machine>(Map.Machines[index].Entity);

    int[] RouteOf(int partType) => Shift.PartTypes[partType].Route;

    bool IsFinished(Tote tote) => tote.RouteStepsDone >= RouteOf(tote.PartType).Length;

    int NextMachineOf(Tote tote) => RouteOf(tote.PartType)[tote.RouteStepsDone];

    public IEnumerable<WorkerActivity> NextJob(WorkerScript w, out string name) {
      if (w.IsCarrying) {
        name = "deliver";
        return Deliver(w);
      }
      var stages = StagesFor(w);

      for (int m = MachineCount - 1; m >= 0; m--) {
        var machine = MachineAt(m);
        if (stages.Contains(m + 1) && machine.Blocked && Claims.Take(TeamClaims.Unload(m), w)) {
          name = "unload " + Map.Machines[m].Name;
          return Unload(w, m);
        }
        if (!stages.Contains(m) || !Claims.IsFreeFor(TeamClaims.Feed(m), w)) {
          continue;
        }
        if (machine.Tote != EntityRef.None && !machine.InRun && !machine.Blocked) {
          Claims.Take(TeamClaims.Feed(m), w);
          name = "start " + Map.Machines[m].Name;
          return RunMachine(w, m);
        }
        if (machine.Tote == EntityRef.None) {
          var waiting = ChooseWaitingTote(m, w);
          if (waiting != EntityRef.None) {
            Claims.Take(TeamClaims.Feed(m), w);
            Claims.Take(TeamClaims.Tote(waiting), w);
            name = "feed " + Map.Machines[m].Name;
            return Feed(w, m, waiting);
          }
        }
      }
      if (stages.Contains(MachineCount)) {
        var finished = FloorTotes().FirstOrDefault(t => IsFinished(F.Get<Tote>(t)) && Claims.IsFreeFor(TeamClaims.Tote(t), w));
        if (finished != EntityRef.None) {
          Claims.Take(TeamClaims.Tote(finished), w);
          name = "ship from floor";
          return PickUpAndDeliver(w, finished);
        }
      }
      if (stages.Contains(0) && Claims.IsFreeFor(TeamClaims.Release, w) && DecideRelease(out var partType, out var parts)) {
        Claims.Take(TeamClaims.Release, w);
        name = $"release {parts} {Shift.PartTypes[partType].Name}";
        return Release(w, partType, parts);
      }
      var aside = StepAsideSpot(w);
      if (aside.HasValue) {
        name = "step aside";
        return w.WalkTo(aside.Value, WorkerActivity.Walking, 0.05f, 2f);
      }
      name = "";
      return null;
    }

    int[] StagesFor(WorkerScript w) {
      var own = _stagesBySeat[w.Seat % _stagesBySeat.Length];
      if (w.TicksWithoutJob < Policy.HelpAfterSeconds * Tps) {
        return own;
      }
      return Enumerable.Range(0, MachineCount + 1)
        .Where(stage => own.Contains(stage) || !_team.Workers.Any(o => o != w && !o.HasJob && OwnsStage(o, stage)))
        .ToArray();
    }

    bool OwnsStage(WorkerScript w, int stage) => _stagesBySeat[w.Seat % _stagesBySeat.Length].Contains(stage);

    IEnumerable<WorkerActivity> Unload(WorkerScript w, int m) {
      var station = Map.Machines[m];
      foreach (var a in w.WalkTo(w.FreeSlotOf(station))) yield return a;
      if (!MachineAt(m).Blocked) {
        yield break;
      }
      foreach (var a in w.Press(DriverButton.Carry, station.Entity, station.Box.NearestPoint(w.Position))) yield return a;
      Claims.Drop(TeamClaims.Unload(m), w);
      if (w.IsCarrying) {
        foreach (var a in Deliver(w)) yield return a;
      }
    }

    IEnumerable<WorkerActivity> Feed(WorkerScript w, int m, EntityRef tote) {
      foreach (var a in PickUp(w, tote)) yield return a;
      if (w.Carried != tote) {
        yield break;
      }
      foreach (var a in PutOnAndRun(w, m)) yield return a;
    }

    IEnumerable<WorkerActivity> PickUpAndDeliver(WorkerScript w, EntityRef tote) {
      foreach (var a in PickUp(w, tote)) yield return a;
      Claims.Drop(TeamClaims.Tote(tote), w);
      if (w.Carried == tote) {
        foreach (var a in Deliver(w)) yield return a;
      }
    }

    IEnumerable<WorkerActivity> PickUp(WorkerScript w, EntityRef tote) {
      for (int attempt = 0; attempt < 3 && w.Carried != tote; attempt++) {
        if (!F.Exists(tote) || F.Get<Tote>(tote).Place != TotePlace.Floor) {
          yield break;
        }
        var center = F.Get<Transform2D>(tote).Position.ToVector2();
        var stand = BestStandPoint(w, center, Map.PickUpDistance);
        if (!stand.HasValue) {
          foreach (var a in w.Pause(Tps / 2, WorkerActivity.Waiting)) yield return a;
          continue;
        }
        foreach (var a in w.WalkTo(stand.Value)) yield return a;
        foreach (var a in w.Press(DriverButton.Carry, tote, center)) yield return a;
      }
    }

    Vector2? BestStandPoint(WorkerScript w, Vector2 center, float distance) {
      var position = w.Position;
      var others = _team.Workers.Where(o => o != w).Select(o => o.Position).ToArray();
      Vector2? best = null;
      var bestCost = float.MaxValue;
      foreach (var side in Sides) {
        var stand = center + side * distance;
        if (!Map.Grid.IsFree(stand) || others.Any(o => (o - stand).magnitude < Map.WorkerRadius * 2f)) {
          continue;
        }
        var cost = (stand - position).magnitude;
        if (cost < bestCost) {
          bestCost = cost;
          best = stand;
        }
      }
      return best;
    }

    IEnumerable<WorkerActivity> Deliver(WorkerScript w) {
      var tote = w.Carried;
      for (int tries = 0; tries < 60 && w.Carried == tote && tote != EntityRef.None; tries++) {
        var state = F.Get<Tote>(tote);
        if (IsFinished(state)) {
          foreach (var a in Ship(w)) yield return a;
          continue;
        }
        var m = NextMachineOf(state);
        if (MachineAt(m).Tote == EntityRef.None && Claims.Take(TeamClaims.Feed(m), w)) {
          foreach (var a in PutOnAndRun(w, m)) yield return a;
          if (w.Carried == tote) {
            Claims.Drop(TeamClaims.Feed(m), w);
          }
          continue;
        }
        var spot = ClaimWaitingSpot(w, m);
        if (spot < 0) {
          foreach (var a in w.Pause(Tps / 4, WorkerActivity.Waiting)) yield return a;
          continue;
        }
        foreach (var a in SetDownAt(w, Map.ToteSpots[spot])) yield return a;
        Claims.Drop(TeamClaims.Spot(spot), w);
      }
    }

    IEnumerable<WorkerActivity> Ship(WorkerScript w) {
      var dock = Map.Dock;
      foreach (var a in w.WalkTo(w.FreeSlotOf(dock))) yield return a;
      foreach (var a in w.Press(DriverButton.Carry, dock.Entity, dock.Box.NearestPoint(w.Position))) yield return a;
    }

    IEnumerable<WorkerActivity> SetDownAt(WorkerScript w, Vector2 spot) {
      var stand = BestStandPoint(w, spot, Map.SetDownDistance);
      if (!stand.HasValue) {
        yield break;
      }
      foreach (var a in w.WalkTo(stand.Value)) yield return a;
      foreach (var a in w.Face(spot)) yield return a;
      var target = w.Target;
      if ((F.TryGet<Machine>(target, out var machine) && machine.Tote == EntityRef.None) || F.Has<Dock>(target)) {
        yield break;
      }
      foreach (var a in w.Press(DriverButton.Carry, target, spot)) yield return a;
    }

    IEnumerable<WorkerActivity> PutOnAndRun(WorkerScript w, int m) {
      var station = Map.Machines[m];
      foreach (var a in w.WalkTo(w.FreeSlotOf(station))) yield return a;
      if (MachineAt(m).Tote != EntityRef.None) {
        yield break;
      }
      foreach (var a in w.Press(DriverButton.Carry, station.Entity, station.Box.NearestPoint(w.Position))) yield return a;
      if (w.IsCarrying) {
        yield break;
      }
      foreach (var a in RunMachine(w, m)) yield return a;
    }

    IEnumerable<WorkerActivity> RunMachine(WorkerScript w, int m) {
      var station = Map.Machines[m];
      if (station.Box.DistanceTo(w.Position) > Driver.Worker.Reach.AsFloat - 0.1f) {
        foreach (var a in w.WalkTo(w.FreeSlotOf(station))) yield return a;
      }
      if (Driver.NeedsSetup(station.Name)) {
        foreach (var a in w.Face(station.Box.NearestPoint(w.Position))) yield return a;
        if (w.Target != station.Entity) {
          yield break;
        }
        foreach (var a in w.HoldUseWhile(() => Driver.NeedsSetup(station.Name) && w.Target == station.Entity, 60 * Tps)) yield return a;
      }
      var machine = MachineAt(m);
      if (machine.Tote == EntityRef.None || machine.InRun || machine.Blocked || Driver.NeedsSetup(station.Name)) {
        yield break;
      }
      foreach (var a in w.Press(DriverButton.Use, station.Entity, station.Box.NearestPoint(w.Position))) yield return a;
      Claims.Drop(TeamClaims.Feed(m), w);
    }

    IEnumerable<WorkerActivity> Release(WorkerScript w, int partType, int parts) {
      var rack = Map.Racks[partType];
      foreach (var a in w.WalkTo(w.FreeSlotOf(rack))) yield return a;
      foreach (var a in w.PressRepeatedly(DriverButton.Use, rack.Entity, rack.Box.NearestPoint(w.Position), parts, WorkerActivity.Releasing)) yield return a;
      if (w.IsCarrying) {
        _lastReleasedType = partType;
        Releases.Add(new ReleaseRecord(Clock, partType, F.Get<Tote>(w.Carried).PartCount));
      }
      Claims.Drop(TeamClaims.Release, w);
      if (w.IsCarrying) {
        foreach (var a in Deliver(w)) yield return a;
      }
    }

    int ClaimWaitingSpot(WorkerScript w, int m) {
      var floorTotes = FloorTotes().Select(t => F.Get<Transform2D>(t).Position.ToVector2()).ToArray();
      var others = _team.Workers.Where(o => o != w).Select(o => o.Position).ToArray();
      var keepApart = Map.ToteHalf * 2f + 0.1f;
      foreach (var spot in Map.WaitingSpotsFor(Map.Machines[m])) {
        var index = Map.ToteSpots.IndexOf(spot);
        if (!Claims.IsFreeFor(TeamClaims.Spot(index), w)) {
          continue;
        }
        if (floorTotes.Any(t => Mathf.Abs(t.x - spot.x) < keepApart && Mathf.Abs(t.y - spot.y) < keepApart)) {
          continue;
        }
        if (others.Any(o => (o - spot).magnitude < Map.WorkerRadius + Map.ToteHalf + 0.1f)) {
          continue;
        }
        if (!BestStandPoint(w, spot, Map.SetDownDistance).HasValue) {
          continue;
        }
        Claims.Take(TeamClaims.Spot(index), w);
        return index;
      }
      return -1;
    }

    Vector2? StepAsideSpot(WorkerScript w) {
      var position = w.Position;
      foreach (var station in Map.Stations) {
        foreach (var slot in station.Slots) {
          if ((slot - position).magnitude < 0.5f) {
            var aside = slot + station.Front * 1.1f;
            return Map.Grid.IsFree(aside) ? aside : (Vector2?)null;
          }
        }
      }
      return null;
    }

    IEnumerable<EntityRef> FloorTotes() {
      var result = new List<EntityRef>();
      foreach (var pair in F.GetComponentIterator<Tote>()) {
        if (pair.Component.Place == TotePlace.Floor) {
          result.Add(pair.Entity);
        }
      }
      return result;
    }

    int QueuePriorityTick(int partType, int setUpFor) {
      var earliestDue = int.MaxValue;
      foreach (var pair in F.GetComponentIterator<Order>()) {
        var order = pair.Component;
        if (order.PartType == partType && (order.Status == OrderStatus.Open || order.Status == OrderStatus.Upcoming)) {
          earliestDue = Math.Min(earliestDue, order.DueTick);
        }
      }
      if (earliestDue == int.MaxValue || partType != setUpFor) {
        return earliestDue;
      }
      return earliestDue - (int)(SetupSkipBonusSeconds * Tps);
    }

    EntityRef ChooseWaitingTote(int m, WorkerScript w) {
      var setUpFor = MachineAt(m).SetUpFor;
      return FloorTotes()
        .Where(t => Claims.IsFreeFor(TeamClaims.Tote(t), w))
        .Where(t => {
          var tote = F.Get<Tote>(t);
          return !IsFinished(tote) && NextMachineOf(tote) == m;
        })
        .OrderBy(t => Policy.QueueByDueTimeAndSetup ? QueuePriorityTick(F.Get<Tote>(t).PartType, setUpFor) : 0)
        .ThenBy(t => _team.BornTick(t))
        .FirstOrDefault();
    }

    bool DecideRelease(out int partType, out int parts) {
      partType = -1;
      parts = 0;
      if (Policy.Release == ReleaseRule.WheneverTheSawIsFree) {
        var saw = MachineAt(0);
        if (saw.Tote != EntityRef.None || ChooseWaitingTote(0, null) != EntityRef.None) {
          return false;
        }
      }

      var demand = VisibleDemand();
      var pipeline = PartsInPipeline();
      var limit = Shift.ToteLimit;
      var covered = (int[])pipeline.Clone();
      var shortOrders = new List<(int type, int missing)>();
      foreach (var (type, quantity) in demand) {
        var fromPipeline = Math.Min(covered[type], quantity);
        covered[type] -= fromPipeline;
        if (quantity > fromPipeline) {
          shortOrders.Add((type, quantity - fromPipeline));
        }
      }

      if (shortOrders.Count == 0) {
        if (Policy.Release != ReleaseRule.WheneverTheSawIsFree) {
          return false;
        }
        partType = _lastReleasedType < 0 ? 0 : (_lastReleasedType + 1) % Shift.PartTypes.Length;
        parts = limit;
        return true;
      }

      partType = shortOrders[0].type;
      if (Policy.FullTotesOnly) {
        parts = limit;
      } else {
        parts = Math.Min(limit, shortOrders[0].missing);
        for (int i = 1; i < shortOrders.Count; i++) {
          if (shortOrders[i].type == partType && parts + shortOrders[i].missing <= limit) {
            parts += shortOrders[i].missing;
          }
        }
      }

      if (Policy.Release != ReleaseRule.PacedToTheOven) {
        return true;
      }
      var ovenSecondsAhead = OvenSecondsNotYetStarted();
      if (ovenSecondsAhead + parts * OvenProcessSeconds > Policy.RopeSecondsOfOvenWork && ovenSecondsAhead > 0f) {
        return false;
      }
      return !Policy.StopReleasingInTime || FinishesInTime(partType, parts, ovenSecondsAhead);
    }

    List<(int type, int quantity)> VisibleDemand() {
      var orders = new List<Order>();
      foreach (var pair in F.GetComponentIterator<Order>()) {
        orders.Add(pair.Component);
      }

      var upcoming = orders.Where(o => o.Status == OrderStatus.Upcoming).OrderBy(o => o.ArrivalTick).ThenBy(o => o.ScheduleIndex).Take(Policy.UpcomingOrdersSeen);
      return orders
        .Where(o => o.Status == OrderStatus.Open || o.Status == OrderStatus.Paid)
        .Concat(upcoming)
        .OrderBy(o => o.ArrivalTick).ThenBy(o => o.ScheduleIndex)
        .Select(o => (o.PartType, o.Quantity))
        .ToList();
    }

    int[] PartsInPipeline() {
      var pipeline = new int[Constants.MaxPartTypes];
      foreach (var pair in F.GetComponentIterator<Tote>()) {
        pipeline[pair.Component.PartType] += pair.Component.PartCount;
      }
      for (int i = 0; i < Constants.MaxPartTypes; i++) {
        pipeline[i] += F.Global->DockSurplus[i];
      }
      foreach (var pair in F.GetComponentIterator<Order>()) {
        var order = pair.Component;
        if (order.Status == OrderStatus.Open) {
          pipeline[order.PartType] += order.Filled;
        } else if (order.Status == OrderStatus.Paid) {
          pipeline[order.PartType] += order.Quantity;
        }
      }
      return pipeline;
    }

    int OvenIndex => F.Get<Machine>(F.Global->Bottleneck).MachineIndex;

    float OvenProcessSeconds => (float)MachineAt(OvenIndex).ProcessTimeTicks / Tps;

    float OvenSecondsNotYetStarted() {
      var oven = OvenIndex;
      var parts = 0;
      foreach (var pair in F.GetComponentIterator<Tote>()) {
        var tote = pair.Component;
        var stepOfOven = Array.IndexOf(RouteOf(tote.PartType), oven);
        if (tote.RouteStepsDone > stepOfOven) {
          continue;
        }
        var inOvenRun = tote.Place == TotePlace.OnMachine && tote.Holder == Map.Machines[oven].Entity;
        if (!inOvenRun) {
          parts += tote.PartCount;
        }
      }
      return parts * OvenProcessSeconds;
    }

    bool FinishesInTime(int partType, int parts, float ovenSecondsAhead) {
      var now = (float)Clock / Tps;
      var end = (float)F.Global->ShiftLengthTicks / Tps;
      var oven = MachineAt(OvenIndex);
      var ovenRunLeft = oven.InRun ? (float)(oven.RunLengthTicks - oven.RunElapsedTicks) / Tps : 0f;
      var ovenFreeAt = now + ovenRunLeft + ovenSecondsAhead;
      var upstream = 0f;
      for (int m = 0; m < MachineCount; m++) {
        if (m == OvenIndex) {
          continue;
        }
        var machine = MachineAt(m);
        upstream += parts * (float)machine.ProcessTimeTicks / Tps + HandlingBetweenMachinesSeconds;
        if (machine.SetUpFor != partType) {
          upstream += (float)machine.SetupTimeTicks / Tps;
        }
      }
      var reachesOven = now + ReleaseHandlingSeconds + upstream;
      var ovenSetup = oven.SetUpFor != partType ? (float)oven.SetupTimeTicks / Tps : 0f;
      var shipped = Mathf.Max(reachesOven, ovenFreeAt) + ovenSetup + parts * OvenProcessSeconds + CarryToDockSeconds;
      return shipped <= end;
    }
  }
}
