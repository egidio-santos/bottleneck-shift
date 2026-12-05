namespace Quantum {
  public static unsafe class WorkerCountScaling {
    public static void Apply(Frame f, int workerCount) {
      var shift = ShiftAssets.Shift(f);
      OrderBook.CreateSchedule(f, shift, workerCount);
      SetMachineTimes(f, ShiftAssets.Floor(f), workerCount);
      f.Global->ProfitTargetCents = shift.ProfitTargetCentsFor(workerCount);
    }

    static void SetMachineTimes(Frame f, FloorConfig floor, int workerCount) {
      var slowestProcessTicks = -1;
      foreach (var pair in f.Unsafe.GetComponentBlockIterator<Machine>()) {
        var spec = floor.Stations[f.Get<Station>(pair.Entity).SpecIndex];
        var machine = pair.Component;
        machine->ProcessTimeTicks = ShiftAssets.ToTicks(f, spec.ProcessSecondsFor(workerCount));
        machine->SetupTimeTicks = ShiftAssets.ToTicks(f, spec.SetupSecondsFor(workerCount));
        if (machine->ProcessTimeTicks > slowestProcessTicks) {
          slowestProcessTicks = machine->ProcessTimeTicks;
          f.Global->Bottleneck = pair.Entity;
        }
      }
    }
  }
}
