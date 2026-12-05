namespace Quantum {
  public unsafe class MachineSystem : SystemMainThread {
    public override void Update(Frame f) {
      if (f.Global->Phase != ShiftPhase.Running) {
        return;
      }
      foreach (var pair in f.Unsafe.GetComponentBlockIterator<Machine>()) {
        var machine = pair.Component;
        if (!machine->InRun) {
          continue;
        }
        machine->RunElapsedTicks++;
        if (machine->RunElapsedTicks >= machine->RunLengthTicks) {
          FinishRun(f, machine);
        }
      }
    }

    static void FinishRun(Frame f, Machine* machine) {
      machine->InRun = false;
      machine->Blocked = true;
      f.Unsafe.GetPointer<Tote>(machine->Tote)->RouteStepsDone += 1;
    }
  }
}
