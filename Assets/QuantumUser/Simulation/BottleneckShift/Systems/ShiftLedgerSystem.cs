namespace Quantum {
  public unsafe class ShiftLedgerSystem : SystemMainThread {
    public override void Update(Frame f) {
      Ledger.CountParts(f);
      if (f.Global->Phase == ShiftPhase.Running) {
        Ledger.AccrueRunningTick(f);
        CountMachineActivity(f);
        f.Global->ClockTicks += 1;
      }
      Ledger.ComputeLines(f);

      if (f.Global->Phase == ShiftPhase.Running && f.Global->ClockTicks >= f.Global->ShiftLengthTicks) {
        f.Global->Phase = ShiftPhase.Ended;
        f.Events.ShiftPhaseChanged(ShiftPhase.Ended);
      }
    }

    static void CountMachineActivity(Frame f) {
      foreach (var pair in f.Unsafe.GetComponentBlockIterator<Machine>()) {
        var machine = pair.Component;
        machine->Activity = ActivityThisTick(f, machine);
        switch (machine->Activity) {
          case MachineActivity.Run:
            machine->TicksInRun++;
            break;
          case MachineActivity.Setup:
            machine->TicksInSetup++;
            break;
          case MachineActivity.Blocked:
            machine->TicksBlocked++;
            break;
          default:
            machine->TicksIdle++;
            break;
        }
      }
    }

    static MachineActivity ActivityThisTick(Frame f, Machine* machine) {
      if (machine->IsProcessingOnTick(f.Number)) {
        return MachineActivity.Run;
      }
      if (machine->Blocked) {
        return MachineActivity.Blocked;
      }
      if (machine->SetupAdvancedOnTick == f.Number) {
        return MachineActivity.Setup;
      }
      return MachineActivity.Idle;
    }
  }
}
