namespace BottleneckShift.Simulation.Tests {
  using NUnit.Framework;
  using Quantum;
  using Assert = NUnit.Framework.Assert;

  public unsafe class EndToEndTests {
    const int Tps = ShiftDriver.TicksPerSecond;
    const long TicksPerMinute = 60L * Tps;

    [Test]
    public void OneWorker_ReleasesABatch_CarriesItThroughTheRoute_AndShipsTheFirstOrder() {
      using var driver = ShiftDriver.Create();
      driver.StartShift();

      var first = driver.OrderState(0);
      Assert.AreEqual(OrderStatus.Open, first.Status, "the first Order is open when the Shift starts");
      Assert.AreEqual(0, first.PartType, "the first Order is for Flanges");
      var parts = first.Quantity;
      var price = first.PricePerPartCents;
      var rawCost = driver.Shift.PartTypes[0].RawMaterialCostCents;
      driver.ReleaseAt(0, "Flange rack", parts);
      var releasedAt = driver.ClockTicks;
      Assert.AreEqual(parts, driver.ToteState(driver.CarriedTote(0)).PartCount);

      driver.PutOnMachine(0, "Saw");
      Assert.IsFalse(driver.NeedsSetup("Saw"), "the Saw starts set up for Flanges");
      driver.SetUpAndRun(0, "Saw");
      driver.TakeWhenBlocked(0, "Saw");

      driver.PutOnMachine(0, "Mill");
      driver.SetUpAndRun(0, "Mill");
      driver.TakeWhenBlocked(0, "Mill");

      driver.PutOnMachine(0, "Oven");
      Assert.IsFalse(driver.NeedsSetup("Oven"), "the first Batch flows through every Machine without a Setup");
      driver.SetUpAndRun(0, "Oven");
      driver.TakeWhenBlocked(0, "Oven");
      Assert.AreEqual(3, driver.ToteState(driver.CarriedTote(0)).RouteStepsDone, "Saw, Mill and Oven done");

      driver.ShipAtDock(0);
      var soldAt = driver.ClockTicks - 2;

      var order = driver.OrderState(0);
      Assert.AreEqual(OrderStatus.Paid, order.Status);
      Assert.IsFalse(order.PaidLate, $"paid at {order.ClosedTick / Tps} s, due at {order.DueTick / Tps} s");
      Assert.That(order.ClosedTick <= 25 * Tps, $"the first payment comes by 25 s, came at {order.ClosedTick / Tps} s");
      Assert.AreEqual(parts * price, order.PaidCents);
      Assert.AreEqual(1, driver.OrdersPaid.Count);

      var money = driver.Money;
      var throughput = parts * (price - rawCost);
      Assert.AreEqual(parts * price, money.SalesCents);
      Assert.AreEqual(parts * rawCost, money.RawMaterialReleasedCents);
      Assert.AreEqual(parts * rawCost, money.RawMaterialSoldCents);
      Assert.AreEqual(throughput, money.ThroughputCents);
      Assert.AreEqual(0, money.WriteOffCents);
      Assert.That(money.InventoryPartTicks <= (long)parts * (soldAt - releasedAt + 4 * Tps));
      Assert.That(money.InventoryPartTicks >= (long)parts * (soldAt - releasedAt));

      driver.RunToEnd();

      money = driver.Money;
      var shiftTicks = (long)driver.Frame.Global->ShiftLengthTicks;
      Assert.AreEqual(shiftTicks, money.PowerTicks);
      Assert.AreEqual(shiftTicks * driver.Shift.WageCentsPerWorkerMinute / TicksPerMinute, money.WageCents);
      Assert.AreEqual(shiftTicks * driver.Shift.PowerCentsPerMinute / TicksPerMinute, money.PowerCents);
      Assert.AreEqual(money.InventoryPartTicks * driver.Shift.CarryingCostCentsPerPartMinute / TicksPerMinute, money.CarryingCostCents);
      Assert.AreEqual(money.WageCents + money.PowerCents + money.CarryingCostCents, money.OperatingExpenseCents);
      Assert.AreEqual(0, money.WriteOffCents);
      Assert.AreEqual(throughput - money.OperatingExpenseCents, money.NetProfitCents);

      var tally = driver.Tally;
      Assert.AreEqual(parts, tally.PartsReleased);
      Assert.AreEqual(parts, tally.PartsShipped);
      Assert.AreEqual(parts, tally.PartsSold);
      Assert.AreEqual(0, tally.PartsInTotes);
      Assert.AreEqual(1, tally.OrdersCompleted);
      Assert.AreEqual(0, tally.OrdersCompletedLate);

      var oven = driver.MachineState("Oven");
      Assert.AreEqual(parts * oven.ProcessTimeTicks, oven.TicksInRun);
      Assert.AreEqual(0, oven.TicksInSetup);
      Assert.AreEqual(shiftTicks, oven.TicksInRun + oven.TicksInSetup + oven.TicksBlocked + oven.TicksIdle);
      var saw = driver.MachineState("Saw");
      Assert.AreEqual(parts * saw.ProcessTimeTicks, saw.TicksInRun, "the Saw ran only while it was worked by hand");
      Assert.AreEqual(ShiftPhase.Ended, driver.Phase);
    }
  }
}
