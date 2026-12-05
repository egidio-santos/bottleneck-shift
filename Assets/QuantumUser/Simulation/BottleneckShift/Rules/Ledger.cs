namespace Quantum {
  public static unsafe class Ledger {
    public static void PayRelease(Frame f, int partType) {
      f.Global->Money.RawMaterialReleasedCents += ShiftAssets.Shift(f).PartTypes[partType].RawMaterialCostCents;
      f.Global->Tally.PartsReleased += 1;
    }

    public static long Break(Frame f, int partType, int partCount) {
      var lostCents = ShiftAssets.Shift(f).PartTypes[partType].RawMaterialCostCents * partCount;
      f.Global->Money.BreakageCents += lostCents;
      f.Global->Tally.PartsBroken += partCount;
      f.Global->Tally.TotesBroken += 1;
      return lostCents;
    }

    public static void AccrueRunningTick(Frame f) {
      var money = &f.Global->Money;
      money->WorkerTicks += WorkerRoster.Count(f);
      money->PowerTicks += 1;
      money->InventoryPartTicks += f.Global->Tally.PartsInInventory;
    }

    public static void CountParts(Frame f) {
      var tally = &f.Global->Tally;
      tally->PartsInInventory = tally->PartsReleased - tally->PartsSold - tally->PartsBroken;

      var inTotes = 0;
      foreach (var pair in f.Unsafe.GetComponentBlockIterator<Tote>()) {
        inTotes += pair.Component->PartCount;
      }
      tally->PartsInTotes = inTotes;

      var atDock = 0;
      for (int i = 0; i < Constants.MaxPartTypes; i++) {
        atDock += f.Global->DockSurplus[i];
      }
      var openOrders = 0;
      foreach (var pair in f.Unsafe.GetComponentBlockIterator<Order>()) {
        if (pair.Component->Status == OrderStatus.Open) {
          atDock += pair.Component->Filled;
          openOrders += 1;
        }
      }
      tally->PartsAtDock = atDock;
      tally->OrdersOpen = openOrders;
    }

    public static void ComputeLines(Frame f) {
      var shift = ShiftAssets.Shift(f);
      var money = &f.Global->Money;
      long ticksPerMinute = 60L * f.UpdateRate;
      money->ThroughputCents = money->SalesCents - money->RawMaterialSoldCents;
      money->WageCents = money->WorkerTicks * shift.WageCentsPerWorkerMinute / ticksPerMinute;
      money->PowerCents = money->PowerTicks * shift.PowerCentsPerMinute / ticksPerMinute;
      money->CarryingCostCents = money->InventoryPartTicks * shift.CarryingCostCentsPerPartMinute / ticksPerMinute;
      money->OperatingExpenseCents = money->WageCents + money->PowerCents + money->CarryingCostCents;
      money->WriteOffCents = money->RawMaterialReleasedCents - money->RawMaterialSoldCents - money->BreakageCents;
      money->NetProfitCents = money->ThroughputCents - money->OperatingExpenseCents - money->WriteOffCents - money->BreakageCents;
      f.Global->ProfitTargetReached = money->NetProfitCents >= f.Global->ProfitTargetCents;
    }
  }
}
