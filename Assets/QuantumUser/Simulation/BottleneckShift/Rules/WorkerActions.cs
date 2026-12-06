namespace Quantum {
  using Photon.Deterministic;

  public enum CarryAction {
    Nothing,
    TakePart,
    AddPart,
    PickUpTote,
    TakeToteOffMachine,
    SetToteOnMachine,
    Ship,
    SetDown,
    SwapTotes,
    PutOnShelf,
    TakeFromShelf,
    SwapAtShelf,
    CancelThrow
  }

  public enum UseAction {
    Nothing,
    SetUp,
    StartRun,
    WorkParts,
    Throw
  }

  public readonly struct CarryPreview {
    public readonly CarryAction Action;
    public readonly RefusalReason? Refusal;

    CarryPreview(CarryAction action, RefusalReason? refusal) {
      Action = action;
      Refusal = refusal;
    }

    public static CarryPreview Does(CarryAction action) => new CarryPreview(action, null);

    public static CarryPreview Refused(RefusalReason reason) => new CarryPreview(CarryAction.Nothing, reason);

    public static readonly CarryPreview Nothing = Does(CarryAction.Nothing);
  }

  public readonly struct UsePreview {
    public readonly UseAction Action;
    public readonly RefusalReason? Refusal;

    UsePreview(UseAction action, RefusalReason? refusal) {
      Action = action;
      Refusal = refusal;
    }

    public static UsePreview Does(UseAction action) => new UsePreview(action, null);

    public static UsePreview Refused(RefusalReason reason) => new UsePreview(UseAction.Nothing, reason);

    public static readonly UsePreview Nothing = Does(UseAction.Nothing);
  }

  public static unsafe class WorkerActions {
    public static CarryPreview PreviewCarry(Frame f, EntityRef workerEntity) {
      if (f.Global->Phase != ShiftPhase.Running || !f.Unsafe.TryGetPointer<Worker>(workerEntity, out var worker)) {
        return CarryPreview.Nothing;
      }
      if (worker->IsAiming) {
        return CarryPreview.Does(CarryAction.CancelThrow);
      }
      var target = worker->Target;
      if (f.Unsafe.TryGetPointer<Rack>(target, out var rack)) {
        return PreviewRelease(f, worker, rack->PartType);
      }
      if (f.Unsafe.TryGetPointer<Shelf>(target, out var shelf)) {
        return PreviewShelf(worker, shelf);
      }
      if (worker->Tote == EntityRef.None) {
        return PreviewPickUp(f, target);
      }
      if (f.Unsafe.TryGetPointer<Machine>(target, out var machine)) {
        if (machine->Tote == EntityRef.None) {
          return CarryPreview.Does(CarryAction.SetToteOnMachine);
        }
        if (machine->Blocked && ToteRules.IsAtStepOf(ShiftAssets.Shift(f), f.Unsafe.GetPointer<Tote>(worker->Tote), machine->MachineIndex)) {
          return CarryPreview.Does(CarryAction.SwapTotes);
        }
      }
      if (f.Has<Dock>(target)) {
        return ToteRules.IsFinished(ShiftAssets.Shift(f), f.Unsafe.GetPointer<Tote>(worker->Tote))
          ? CarryPreview.Does(CarryAction.Ship)
          : CarryPreview.Refused(RefusalReason.PartsUnfinished);
      }
      var spot = SetDownSpot(f, f.Get<Transform2D>(workerEntity).Position, worker->Facing);
      return IsFloorSpotFree(f, spot) ? CarryPreview.Does(CarryAction.SetDown) : CarryPreview.Refused(RefusalReason.NoRoomToSetDown);
    }

    static CarryPreview PreviewPickUp(Frame f, EntityRef target) {
      if (f.Unsafe.TryGetPointer<Tote>(target, out var floorTote) && floorTote->Place == TotePlace.Floor) {
        return CarryPreview.Does(CarryAction.PickUpTote);
      }
      if (f.Unsafe.TryGetPointer<Machine>(target, out var machine) && machine->Tote != EntityRef.None) {
        return machine->InRun ? CarryPreview.Refused(InRunRefusal(machine)) : CarryPreview.Does(CarryAction.TakeToteOffMachine);
      }
      return CarryPreview.Nothing;
    }

    static CarryPreview PreviewRelease(Frame f, Worker* worker, int partType) {
      if (worker->Tote == EntityRef.None) {
        return CarryPreview.Does(CarryAction.TakePart);
      }
      var refusal = ReleaseRefusal(f, f.Unsafe.GetPointer<Tote>(worker->Tote), partType);
      return refusal.HasValue ? CarryPreview.Refused(refusal.Value) : CarryPreview.Does(CarryAction.AddPart);
    }

    static CarryPreview PreviewShelf(Worker* worker, Shelf* shelf) {
      var handsFree = worker->Tote == EntityRef.None;
      if (shelf->Tote == EntityRef.None) {
        return handsFree ? CarryPreview.Nothing : CarryPreview.Does(CarryAction.PutOnShelf);
      }
      return CarryPreview.Does(handsFree ? CarryAction.TakeFromShelf : CarryAction.SwapAtShelf);
    }

    public static UsePreview PreviewUse(Frame f, EntityRef workerEntity, bool pressed) {
      if (f.Global->Phase != ShiftPhase.Running || !f.Unsafe.TryGetPointer<Worker>(workerEntity, out var worker)) {
        return UsePreview.Nothing;
      }
      if (worker->IsAiming) {
        return UsePreview.Does(UseAction.Throw);
      }
      if (f.Unsafe.TryGetPointer<Machine>(worker->Target, out var machine)) {
        return PreviewMachine(f, workerEntity, machine, pressed);
      }
      return pressed && worker->Tote != EntityRef.None ? UsePreview.Does(UseAction.Throw) : UsePreview.Nothing;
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

    static UsePreview PreviewMachine(Frame f, EntityRef workerEntity, Machine* machine, bool pressed) {
      var refusal = MachineRefusal(f, machine);
      if (refusal.HasValue) {
        return pressed ? UsePreview.Refused(refusal.Value) : UsePreview.Nothing;
      }
      if (machine->HandOperated && machine->InRun) {
        return PreviewWorkParts(f, workerEntity, machine, pressed);
      }
      if (machine->SetUpFor != f.Unsafe.GetPointer<Tote>(machine->Tote)->PartType) {
        return UsePreview.Does(UseAction.SetUp);
      }
      if (machine->HandOperated) {
        return PreviewWorkParts(f, workerEntity, machine, pressed);
      }
      return pressed ? UsePreview.Does(UseAction.StartRun) : UsePreview.Nothing;
    }

    static UsePreview PreviewWorkParts(Frame f, EntityRef workerEntity, Machine* machine, bool pressed) {
      if (MachineRuns.HasHandFree(f, machine, workerEntity)) {
        return UsePreview.Does(UseAction.WorkParts);
      }
      return pressed ? UsePreview.Refused(RefusalReason.TwoAlreadyWorking) : UsePreview.Nothing;
    }

    static RefusalReason InRunRefusal(Machine* machine) => machine->HandOperated ? RefusalReason.RunNotFinished : RefusalReason.MachineInRun;

    static RefusalReason? MachineRefusal(Frame f, Machine* machine) {
      if (machine->Tote == EntityRef.None) {
        return RefusalReason.NoToteOnMachine;
      }
      if (machine->InRun && !machine->HandOperated) {
        return RefusalReason.MachineInRun;
      }
      if (machine->Blocked) {
        return RefusalReason.MachineBlocked;
      }
      if (!ToteRules.IsAtStepOf(ShiftAssets.Shift(f), f.Unsafe.GetPointer<Tote>(machine->Tote), machine->MachineIndex)) {
        return RefusalReason.NotAtThisStep;
      }
      return null;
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
  }
}
