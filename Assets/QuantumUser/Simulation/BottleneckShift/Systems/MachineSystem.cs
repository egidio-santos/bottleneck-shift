namespace Quantum {
  public unsafe class MachineSystem : SystemMainThread {
    public override void Update(Frame f) {
      if (f.Global->Phase != ShiftPhase.Running) {
        return;
      }
      foreach (var pair in f.Unsafe.GetComponentBlockIterator<Machine>()) {
        var machine = pair.Component;
        if (machine->InRun && !machine->HandOperated) {
          MachineRuns.AdvanceOneTick(f, machine);
        }
      }
    }
  }
}
