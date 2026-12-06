namespace Quantum {
  public unsafe class WorkerActionSystem : SystemMainThread {
    public override void Update(Frame f) {
      var phase = f.Global->Phase;
      if (phase == ShiftPhase.Ended) {
        foreach (var pair in f.Unsafe.GetComponentBlockIterator<Worker>()) {
          pair.Component->IsSettingUp = false;
          pair.Component->IsWorkingParts = false;
          pair.Component->AimTicks = 0;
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
        worker->IsWorkingParts = false;
        worker->Target = InteractionTargeting.Find(f, f.Get<Transform2D>(entity).Position, worker->Facing);
        if (phase != ShiftPhase.Running) {
          continue;
        }
        var input = f.GetPlayerInput(worker->Player);
        if (worker->IsAiming && !input->Use.IsDown) {
          LetGoOfThrow(f, entity);
          continue;
        }
        if (input->Carry.WasPressed) {
          Carry(f, entity);
        }
        if (input->Use.IsDown) {
          Use(f, entity, input->Use.WasPressed);
        }
      }
    }

    static void Carry(Frame f, EntityRef workerEntity) {
      var preview = WorkerActions.PreviewCarry(f, workerEntity);
      var worker = f.Unsafe.GetPointer<Worker>(workerEntity);
      if (preview.Refusal.HasValue) {
        f.Events.ActionRefused(workerEntity, worker->Target, preview.Refusal.Value);
        return;
      }
      switch (preview.Action) {
        case CarryAction.TakePart:
        case CarryAction.AddPart:
          AddPart(f, workerEntity, f.Unsafe.GetPointer<Rack>(worker->Target)->PartType);
          break;
        case CarryAction.PickUpTote:
          PickUpFromFloor(f, workerEntity, worker->Target);
          break;
        case CarryAction.TakeToteOffMachine:
          TakeOffMachine(f, workerEntity, worker->Target);
          break;
        case CarryAction.SetToteOnMachine:
          SetOnMachine(f, workerEntity, worker->Target);
          break;
        case CarryAction.Ship:
          Ship(f, workerEntity);
          break;
        case CarryAction.SetDown:
          SetDownInFront(f, workerEntity);
          break;
        case CarryAction.SwapTotes:
          SwapOnMachine(f, workerEntity, worker->Target);
          break;
        case CarryAction.PutOnShelf:
          PutOnShelf(f, workerEntity, worker->Target);
          break;
        case CarryAction.TakeFromShelf:
          TakeFromShelf(f, workerEntity, worker->Target);
          break;
        case CarryAction.SwapAtShelf:
          SwapAtShelf(f, workerEntity, worker->Target);
          break;
        case CarryAction.CancelThrow:
          worker->AimTicks = 0;
          break;
      }
    }

    static void SwapOnMachine(Frame f, EntityRef workerEntity, EntityRef machineEntity) {
      var worker = f.Unsafe.GetPointer<Worker>(workerEntity);
      var machine = f.Unsafe.GetPointer<Machine>(machineEntity);
      var finished = machine->Tote;
      var brought = worker->Tote;
      machine->Tote = brought;
      machine->Blocked = false;
      ToteRules.Place(f, brought, TotePlace.OnMachine, machineEntity);
      ToteRules.Place(f, finished, TotePlace.Carried, workerEntity);
      worker->Tote = finished;
    }

    static void PutOnShelf(Frame f, EntityRef workerEntity, EntityRef shelfEntity) {
      var worker = f.Unsafe.GetPointer<Worker>(workerEntity);
      var tote = worker->Tote;
      worker->Tote = EntityRef.None;
      ToteRules.SetOnShelf(f, tote, shelfEntity);
    }

    static void TakeFromShelf(Frame f, EntityRef workerEntity, EntityRef shelfEntity) {
      var shelf = f.Unsafe.GetPointer<Shelf>(shelfEntity);
      var tote = shelf->Tote;
      shelf->Tote = EntityRef.None;
      ToteRules.Place(f, tote, TotePlace.Carried, workerEntity);
      f.Unsafe.GetPointer<Worker>(workerEntity)->Tote = tote;
    }

    static void SwapAtShelf(Frame f, EntityRef workerEntity, EntityRef shelfEntity) {
      var worker = f.Unsafe.GetPointer<Worker>(workerEntity);
      var shelved = f.Unsafe.GetPointer<Shelf>(shelfEntity)->Tote;
      var brought = worker->Tote;
      ToteRules.SetOnShelf(f, brought, shelfEntity);
      ToteRules.Place(f, shelved, TotePlace.Carried, workerEntity);
      worker->Tote = shelved;
    }

    static void PickUpFromFloor(Frame f, EntityRef workerEntity, EntityRef tote) {
      ToteRules.Place(f, tote, TotePlace.Carried, workerEntity);
      f.Unsafe.GetPointer<Worker>(workerEntity)->Tote = tote;
    }

    static void TakeOffMachine(Frame f, EntityRef workerEntity, EntityRef machineEntity) {
      var machine = f.Unsafe.GetPointer<Machine>(machineEntity);
      var tote = machine->Tote;
      machine->Tote = EntityRef.None;
      machine->Blocked = false;
      ToteRules.Place(f, tote, TotePlace.Carried, workerEntity);
      f.Unsafe.GetPointer<Worker>(workerEntity)->Tote = tote;
    }

    static void SetOnMachine(Frame f, EntityRef workerEntity, EntityRef machineEntity) {
      var worker = f.Unsafe.GetPointer<Worker>(workerEntity);
      var tote = worker->Tote;
      worker->Tote = EntityRef.None;
      ToteRules.LoadOnMachine(f, tote, machineEntity);
    }

    static void Ship(Frame f, EntityRef workerEntity) {
      var worker = f.Unsafe.GetPointer<Worker>(workerEntity);
      var tote = worker->Tote;
      worker->Tote = EntityRef.None;
      ToteRules.Ship(f, tote);
    }

    static void LetGoOfThrow(Frame f, EntityRef workerEntity) {
      var worker = f.Unsafe.GetPointer<Worker>(workerEntity);
      if (worker->AimTicks >= ToteThrows.AimTicksNeeded(f) && worker->Tote != EntityRef.None) {
        ToteThrows.Launch(f, workerEntity);
        return;
      }
      worker->AimTicks = 0;
    }

    static void SetDownInFront(Frame f, EntityRef workerEntity) {
      var worker = f.Unsafe.GetPointer<Worker>(workerEntity);
      var tote = worker->Tote;
      f.Unsafe.GetPointer<Transform2D>(tote)->Position = WorkerActions.SetDownSpot(f, f.Get<Transform2D>(workerEntity).Position, worker->Facing);
      ToteRules.Place(f, tote, TotePlace.Floor, EntityRef.None);
      worker->Tote = EntityRef.None;
    }

    static void Use(Frame f, EntityRef workerEntity, bool pressed) {
      var preview = WorkerActions.PreviewUse(f, workerEntity, pressed);
      var target = f.Unsafe.GetPointer<Worker>(workerEntity)->Target;
      if (preview.Refusal.HasValue) {
        f.Events.ActionRefused(workerEntity, target, preview.Refusal.Value);
        return;
      }
      switch (preview.Action) {
        case UseAction.SetUp:
          AdvanceSetup(f, workerEntity, f.Unsafe.GetPointer<Machine>(target));
          break;
        case UseAction.StartRun:
          MachineRuns.Start(f, f.Unsafe.GetPointer<Machine>(target));
          break;
        case UseAction.WorkParts:
          f.Unsafe.GetPointer<Worker>(workerEntity)->IsWorkingParts = true;
          MachineRuns.WorkByHand(f, f.Unsafe.GetPointer<Machine>(target), workerEntity);
          break;
        case UseAction.Throw:
          f.Unsafe.GetPointer<Worker>(workerEntity)->AimTicks += 1;
          break;
      }
    }

    static void AddPart(Frame f, EntityRef workerEntity, int partType) {
      var worker = f.Unsafe.GetPointer<Worker>(workerEntity);
      if (worker->Tote == EntityRef.None) {
        var created = ToteRules.CreateCarried(f, workerEntity, partType);
        worker = f.Unsafe.GetPointer<Worker>(workerEntity);
        worker->Tote = created;
      }
      f.Unsafe.GetPointer<Tote>(worker->Tote)->PartCount += 1;
      Ledger.PayRelease(f, partType);
    }

    static void AdvanceSetup(Frame f, EntityRef workerEntity, Machine* machine) {
      var partType = f.Unsafe.GetPointer<Tote>(machine->Tote)->PartType;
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
