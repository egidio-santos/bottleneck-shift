namespace BottleneckShift.Simulation.Tests {
  using NUnit.Framework;
  using Quantum;
  using Assert = NUnit.Framework.Assert;

  public unsafe class MoneyTests {
    const int Tps = ShiftDriver.TicksPerSecond;
    const long TicksPerMinute = 60L * Tps;

    [Test]
    public void CarryingCost_IsChargedPerSecondForEachPartInInventory() {
      using var driver = ShiftDriver.Create();
      driver.StartShift();
      driver.ReleaseAt(0, "Flange rack", 3);
      var partTicksBefore = driver.Money.InventoryPartTicks;

      driver.Step(10 * Tps);

      Assert.AreEqual(3 * 10 * Tps, driver.Money.InventoryPartTicks - partTicksBefore);
      Assert.AreEqual(driver.Money.InventoryPartTicks * driver.Shift.CarryingCostCentsPerPartMinute / TicksPerMinute, driver.Money.CarryingCostCents);
    }

    [Test]
    public void CarryingCost_HasNoDriftOverAWholeShift() {
      using var driver = ShiftDriver.Create();
      driver.StartShift();
      driver.ReleaseAt(0, "Flange rack", 1);
      var releasedAt = driver.ClockTicks;

      driver.RunToEnd();

      var partTicks = (long)driver.Frame.Global->ShiftLengthTicks - releasedAt + 2;
      Assert.AreEqual(partTicks, driver.Money.InventoryPartTicks);
      Assert.AreEqual(partTicks * driver.Shift.CarryingCostCentsPerPartMinute / TicksPerMinute, driver.Money.CarryingCostCents);
    }

    [Test]
    public void WageAndPower_AreChargedPerSecondOfTheShift() {
      using var driver = ShiftDriver.Create(players: 2);
      driver.StartShift();

      driver.RunToEnd();

      long shiftTicks = driver.Frame.Global->ShiftLengthTicks;
      var wagePerWorker = shiftTicks * 600 / TicksPerMinute;
      var power = shiftTicks * 600 / TicksPerMinute;
      Assert.AreEqual(2L * shiftTicks, driver.Money.WorkerTicks);
      Assert.AreEqual(2 * wagePerWorker, driver.Money.WageCents, "2 Workers at 600 cents per minute");
      Assert.AreEqual(power, driver.Money.PowerCents);
      Assert.AreEqual(0, driver.Money.CarryingCostCents);
      Assert.AreEqual(2 * wagePerWorker + power, driver.Money.OperatingExpenseCents);
      Assert.AreEqual(-(2 * wagePerWorker + power), driver.Money.NetProfitCents);
    }

    [Test]
    public void NoOperatingExpenseInTheLobby() {
      using var driver = ShiftDriver.Create();

      driver.Step(10 * Tps);

      Assert.AreEqual(0, driver.Money.OperatingExpenseCents);
      Assert.AreEqual(0, driver.Money.NetProfitCents);
    }

    [Test]
    public void WriteOff_IsTheRawMaterialCostOfInventoryLeftWhenTheShiftEnds() {
      using var driver = ShiftDriver.Create(configure: (shift, floor, worker) => shift.ShiftLengthSeconds = 30);
      driver.StartShift();
      driver.ReleaseAt(0, "Flange rack", 4);
      driver.Face(0, Photon.Deterministic.FPVector2.Right);
      driver.Press(0, DriverButton.Carry);
      driver.ReleaseAt(0, "Bracket rack", 2);

      driver.RunToEnd();

      var money = driver.Money;
      Assert.AreEqual(4 * driver.RawCost(0) + 2 * driver.RawCost(1), money.WriteOffCents);
      Assert.AreEqual(0, money.ThroughputCents);
      Assert.AreEqual(-(money.OperatingExpenseCents + money.WriteOffCents), money.NetProfitCents);
      Assert.AreEqual(6, driver.Tally.PartsInTotes, "left on the floor");
      Assert.AreEqual(6, driver.Tally.PartsInInventory);
      Assert.IsFalse(driver.Frame.Global->ProfitTargetReached);
    }

    [Test]
    public void NetProfit_EqualsTheCashBalanceAtAnyMoment() {
      using var driver = ShiftDriver.Create();
      driver.StartShift();
      driver.ReleaseAt(0, "Bracket rack", 5);
      driver.Step(7 * Tps);

      var money = driver.Money;
      var cash = money.SalesCents - money.RawMaterialReleasedCents - money.OperatingExpenseCents;
      Assert.AreEqual(cash, money.NetProfitCents);
      Assert.AreEqual(money.ThroughputCents - money.OperatingExpenseCents - money.WriteOffCents, money.NetProfitCents);
      Assert.That(money.NetProfitCents < 0, "the balance may go negative");
    }

    [Test]
    public void ProfitTarget_IsReachedWhenNetProfitMeetsIt() {
      using var driver = ShiftDriver.Create(configure: (shift, floor, worker) => {
        shift.ShiftLengthSeconds = 10;
        shift.ProfitTargetCentsByWorkerCount = new[] { -2000L };
      });
      driver.StartShift();

      driver.RunToEnd();

      Assert.AreEqual(-2000, driver.Frame.Global->ProfitTargetCents);
      Assert.AreEqual(-200, driver.Money.NetProfitCents);
      Assert.IsTrue(driver.Frame.Global->ProfitTargetReached);
    }
  }
}
