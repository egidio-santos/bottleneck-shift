namespace Quantum {
  public static unsafe class MachineRuns {
    public static void Start(Frame f, Machine* machine) {
      machine->InRun = true;
      machine->RunElapsedTicks = 0;
      machine->RunLengthTicks = f.Unsafe.GetPointer<Tote>(machine->Tote)->PartCount * machine->ProcessTimeTicks;
    }

    public static void AdvanceOneTick(Frame f, Machine* machine) {
      machine->RunElapsedTicks++;
      if (machine->RunElapsedTicks >= machine->RunLengthTicks) {
        Finish(f, machine);
      }
    }

    public static void WorkByHand(Frame f, Machine* machine) {
      if (!machine->InRun) {
        Start(f, machine);
      }
      if (machine->RunAdvancedOnTick == f.Number) {
        return;
      }
      machine->RunAdvancedOnTick = f.Number;
      AdvanceOneTick(f, machine);
    }

    static void Finish(Frame f, Machine* machine) {
      machine->InRun = false;
      machine->Blocked = true;
      f.Unsafe.GetPointer<Tote>(machine->Tote)->RouteStepsDone += 1;
    }
  }
}
