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

      var parts = driver.OrderState(0).Quantity;
      Assert.AreEqual(4, parts, "the first Order is 4 Flanges for every team size");
      driver.ReleaseAt(0, "Flange rack", parts);
      var releasedAt = driver.ClockTicks;
      Assert.AreEqual(4, driver.ToteState(driver.CarriedTote(0)).PartCount);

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
      Assert.AreEqual(4 * 5000, order.PaidCents);
      Assert.AreEqual(1, driver.OrdersPaid.Count);

      var money = driver.Money;
      Assert.AreEqual(20000, money.SalesCents);
      Assert.AreEqual(4000, money.RawMaterialReleasedCents);
      Assert.AreEqual(4000, money.RawMaterialSoldCents);
      Assert.AreEqual(16000, money.ThroughputCents);
      Assert.AreEqual(0, money.WriteOffCents);
      Assert.That(money.InventoryPartTicks <= 4L * (soldAt - releasedAt + 4 * Tps));
      Assert.That(money.InventoryPartTicks >= 4L * (soldAt - releasedAt));

      driver.RunToEnd();

      money = driver.Money;
      Assert.AreEqual(300L * Tps, money.PowerTicks);
      Assert.AreEqual(3000, money.WageCents);
      Assert.AreEqual(3000, money.PowerCents);
      Assert.AreEqual(money.InventoryPartTicks * 300 / TicksPerMinute, money.CarryingCostCents);
      Assert.AreEqual(6000 + money.CarryingCostCents, money.OperatingExpenseCents);
      Assert.AreEqual(0, money.WriteOffCents);
      Assert.AreEqual(16000 - money.OperatingExpenseCents, money.NetProfitCents);

      var tally = driver.Tally;
      Assert.AreEqual(4, tally.PartsReleased);
      Assert.AreEqual(4, tally.PartsShipped);
      Assert.AreEqual(4, tally.PartsSold);
      Assert.AreEqual(0, tally.PartsInTotes);
      Assert.AreEqual(1, tally.OrdersCompleted);
      Assert.AreEqual(0, tally.OrdersCompletedLate);

      var oven = driver.MachineState("Oven");
      Assert.AreEqual(4 * 5 * Tps, oven.TicksInRun);
      Assert.AreEqual(0, oven.TicksInSetup);
      Assert.AreEqual(300L * Tps, oven.TicksInRun + oven.TicksInSetup + oven.TicksBlocked + oven.TicksIdle);
      Assert.AreEqual(ShiftPhase.Ended, driver.Phase);
    }
  }
}
