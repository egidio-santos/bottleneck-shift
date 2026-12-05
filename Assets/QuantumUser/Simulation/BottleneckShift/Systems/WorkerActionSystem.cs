namespace Quantum {
  using Photon.Deterministic;

  public unsafe class WorkerActionSystem : SystemMainThread {
    public override void Update(Frame f) {
      var phase = f.Global->Phase;
      if (phase == ShiftPhase.Ended) {
        foreach (var pair in f.Unsafe.GetComponentBlockIterator<Worker>()) {
          pair.Component->IsSettingUp = false;
        }
        return;
      }
      var count = f.ComponentCount<Worker>();
      var workers = stackalloc EntityRef[count];
      var n = 0;
      foreach (var pair in f.Unsafe.GetComponentBlockIterator<Worker>()) {
        if (n < count) {
          workers[n++] = pair.Entity;
        }
      }

      for (int i = 0; i < n; i++) {
        var entity = workers[i];
        var worker = f.Unsafe.GetPointer<Worker>(entity);
        worker->IsSettingUp = false;
        worker->Target = InteractionTargeting.Find(f, f.Get<Transform2D>(entity).Position, worker->Facing);
        if (phase != ShiftPhase.Running) {
          continue;
        }
        var input = f.GetPlayerInput(worker->Player);
        if (input->Carry.WasPressed) {
          Carry(f, entity);
        }
        if (input->Use.IsDown) {
          Use(f, entity, input->Use.WasPressed);
        }
      }
    }

    static void Carry(Frame f, EntityRef workerEntity) {
      var worker = f.Unsafe.GetPointer<Worker>(workerEntity);
      var target = worker->Target;
      if (worker->Tote == EntityRef.None) {
        PickUp(f, workerEntity, target);
        return;
      }
      if (f.Unsafe.TryGetPointer<Machine>(target, out var machine) && machine->Tote == EntityRef.None) {
        SetOnMachine(f, workerEntity, target);
        return;
      }
      if (f.Has<Dock>(target)) {
        ShipAtDock(f, workerEntity, target);
        return;
      }
      SetDownInFront(f, workerEntity);
    }

    static void PickUp(Frame f, EntityRef workerEntity, EntityRef target) {
      var worker = f.Unsafe.GetPointer<Worker>(workerEntity);
      if (f.Unsafe.TryGetPointer<Tote>(target, out var floorTote) && floorTote->Place == TotePlace.Floor) {
        ToteRules.Place(f, target, TotePlace.Carried, workerEntity);
        worker->Tote = target;
        return;
      }
      if (f.Unsafe.TryGetPointer<Machine>(target, out var machine) && machine->Tote != EntityRef.None) {
        if (machine->InRun) {
          f.Events.ActionRefused(workerEntity, target, RefusalReason.MachineInRun);
          return;
        }
        var tote = machine->Tote;
        machine->Tote = EntityRef.None;
        machine->Blocked = false;
        ToteRules.Place(f, tote, TotePlace.Carried, workerEntity);
        worker->Tote = tote;
      }
    }

    static void SetOnMachine(Frame f, EntityRef workerEntity, EntityRef machineEntity) {
      var worker = f.Unsafe.GetPointer<Worker>(workerEntity);
      var machine = f.Unsafe.GetPointer<Machine>(machineEntity);
      machine->Tote = worker->Tote;
      machine->Blocked = false;
      ToteRules.Place(f, worker->Tote, TotePlace.OnMachine, machineEntity);
      worker->Tote = EntityRef.None;
    }

    static void ShipAtDock(Frame f, EntityRef workerEntity, EntityRef dock) {
      var worker = f.Unsafe.GetPointer<Worker>(workerEntity);
      var toteEntity = worker->Tote;
      var tote = f.Unsafe.GetPointer<Tote>(toteEntity);
      if (!ToteRules.IsFinished(ShiftAssets.Shift(f), tote)) {
        f.Events.ActionRefused(workerEntity, dock, RefusalReason.PartsUnfinished);
        return;
      }
      var partType = tote->PartType;
      var partCount = tote->PartCount;
      worker->Tote = EntityRef.None;
      f.Destroy(toteEntity);
      OrderBook.Ship(f, partType, partCount);
    }

    static void SetDownInFront(Frame f, EntityRef workerEntity) {
      var worker = f.Unsafe.GetPointer<Worker>(workerEntity);
      var spot = SetDownSpot(f, f.Get<Transform2D>(workerEntity).Position, worker->Facing);
      if (!IsFloorSpotFree(f, spot)) {
        f.Events.ActionRefused(workerEntity, worker->Target, RefusalReason.NoRoomToSetDown);
        return;
      }
      var tote = worker->Tote;
      f.Unsafe.GetPointer<Transform2D>(tote)->Position = spot;
      ToteRules.Place(f, tote, TotePlace.Floor, EntityRef.None);
      worker->Tote = EntityRef.None;
    }

    public static FPVector2 SetDownSpot(Frame f, FPVector2 workerPosition, FPVector2 facing) {
      var config = ShiftAssets.Worker(f);
      var toteHalf = ShiftAssets.Floor(f).ToteSize / 2;
      var distance = config.Radius + toteHalf * FP._1_50 + config.SetDownGap;
      return workerPosition + facing * distance;
    }

    static bool IsFloorSpotFree(Frame f, FPVector2 spot) {
      var floor = ShiftAssets.Floor(f);
      var half = ToteRules.HalfSize(floor);
      var floorHalf = floor.Size / 2;
      if (FPMath.Abs(spot.X) + half.X > floorHalf.X || FPMath.Abs(spot.Y) + half.Y > floorHalf.Y) {
        return false;
      }
      var hits = f.Physics2D.OverlapShape(spot, FP._0, Shape2D.CreateBox(half), options: QueryOptions.HitAll);
      return hits.Count == 0;
    }

    static void Use(Frame f, EntityRef workerEntity, bool pressed) {
      var worker = f.Unsafe.GetPointer<Worker>(workerEntity);
      var target = worker->Target;
      if (pressed && f.Unsafe.TryGetPointer<Rack>(target, out var rack)) {
        Release(f, workerEntity, target, rack->PartType);
        return;
      }
      if (f.Has<Machine>(target)) {
        UseMachine(f, workerEntity, target, pressed);
      }
    }

    static void Release(Frame f, EntityRef workerEntity, EntityRef rack, int partType) {
      var worker = f.Unsafe.GetPointer<Worker>(workerEntity);
      if (worker->Tote == EntityRef.None) {
        worker->Tote = ToteRules.CreateCarried(f, workerEntity, partType);
        worker = f.Unsafe.GetPointer<Worker>(workerEntity);
      }
      var tote = f.Unsafe.GetPointer<Tote>(worker->Tote);
      var refusal = ReleaseRefusal(f, tote, partType);
      if (refusal.HasValue) {
        f.Events.ActionRefused(workerEntity, rack, refusal.Value);
        return;
      }
      tote->PartCount += 1;
      Ledger.PayRelease(f, partType);
    }

    static RefusalReason? ReleaseRefusal(Frame f, Tote* tote, int partType) {
      if (tote->PartCount >= ShiftAssets.Shift(f).ToteLimit) {
        return RefusalReason.ToteAtLimit;
      }
      if (tote->PartCount > 0 && tote->PartType != partType) {
        return RefusalReason.OtherPartType;
      }
      if (!tote->IsRaw) {
        return RefusalReason.PartsNotRaw;
      }
      return null;
    }

    static void UseMachine(Frame f, EntityRef workerEntity, EntityRef machineEntity, bool pressed) {
      var machine = f.Unsafe.GetPointer<Machine>(machineEntity);
      var refusal = MachineRefusal(f, machine);
      if (refusal.HasValue) {
        if (pressed) {
          f.Events.ActionRefused(workerEntity, machineEntity, refusal.Value);
        }
        return;
      }
      var tote = f.Unsafe.GetPointer<Tote>(machine->Tote);
      if (machine->SetUpFor != tote->PartType) {
        AdvanceSetup(f, workerEntity, machine, tote->PartType);
        return;
      }
      if (pressed) {
        machine->InRun = true;
        machine->RunElapsedTicks = 0;
        machine->RunLengthTicks = tote->PartCount * machine->ProcessTimeTicks;
      }
    }

    static RefusalReason? MachineRefusal(Frame f, Machine* machine) {
      if (machine->Tote == EntityRef.None) {
        return RefusalReason.NoToteOnMachine;
      }
      if (machine->InRun) {
        return RefusalReason.MachineInRun;
      }
      if (machine->Blocked) {
        return RefusalReason.MachineBlocked;
      }
      var tote = f.Unsafe.GetPointer<Tote>(machine->Tote);
      if (!ToteRules.IsAtStepOf(ShiftAssets.Shift(f), tote, machine->MachineIndex)) {
        return RefusalReason.NotAtThisStep;
      }
      return null;
    }

    static void AdvanceSetup(Frame f, EntityRef workerEntity, Machine* machine, int partType) {
      f.Unsafe.GetPointer<Worker>(workerEntity)->IsSettingUp = true;
      if (machine->SetupTowards != partType) {
        machine->SetupTowards = partType;
        machine->SetupProgressTicks = 0;
      }
      if (machine->SetupAdvancedOnTick == f.Number) {
        return;
      }
      machine->SetupAdvancedOnTick = f.Number;
      machine->SetupProgressTicks += 1;
      if (machine->SetupProgressTicks >= machine->SetupTimeTicks) {
        machine->SetUpFor = partType;
        machine->SetupTowards = -1;
        machine->SetupProgressTicks = 0;
      }
    }
  }
}
