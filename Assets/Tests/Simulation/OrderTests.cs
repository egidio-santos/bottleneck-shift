namespace BottleneckShift.Simulation.Tests {
  using NUnit.Framework;
  using Photon.Deterministic;
  using Quantum;
  using Assert = NUnit.Framework.Assert;

  public unsafe class OrderTests {
    const int Tps = ShiftDriver.TicksPerSecond;

    static OrderSpec Flanges(int quantity, int arrival, int due) {
      return new OrderSpec { PartType = 0, QuantityByWorkerCount = new[] { quantity }, ArrivalSeconds = arrival, DueSeconds = due, PricePerPartCents = 6000 };
    }

    static ShiftDriver FastFloor(FP priceFallSeconds, params OrderSpec[] schedule) {
      var driver = ShiftDriver.Create(configure: (shift, floor, worker) => {
        shift.OrderSchedule = schedule;
        shift.OrderPriceFallSeconds = priceFallSeconds;
        shift.InitialSetUpFor = new[] { 0, 0, 0 };
        foreach (var station in floor.Stations) {
          station.ProcessSecondsByWorkerCount = new[] { FP._0_10 };
          station.SetupSecondsByWorkerCount = new[] { FP._0_10 };
        }
      });
      driver.StartShift();
      return driver;
    }

    static void MakeFinishedFlanges(ShiftDriver driver, int parts) {
      driver.ReleaseAt(0, "Flange rack", parts);
      driver.CarryThroughRoute(0, "Saw", "Mill", "Oven");
    }

    [Test]
    public void Quantity_ComesFromTheEntryForTheWorkerCount_TheLastEntryCoversLargerTeams() {
      var spec = new OrderSpec { QuantityByWorkerCount = new[] { 3, 5 } };

      Assert.AreEqual(3, spec.QuantityFor(1));
      Assert.AreEqual(5, spec.QuantityFor(2));
      Assert.AreEqual(5, spec.QuantityFor(4));
      Assert.AreEqual(1, new OrderSpec { QuantityByWorkerCount = null }.QuantityFor(2));
    }

    [Test]
    public void Quantity_IsSetForTheWorkersAtStart() {
      using var driver = ShiftDriver.Create(players: 3, configure: (shift, floor, worker) =>
        shift.OrderSchedule = new[] { new OrderSpec { PartType = 0, QuantityByWorkerCount = new[] { 2, 4 }, ArrivalSeconds = 10, DueSeconds = 100, PricePerPartCents = 6000 } });

      driver.StartShift();

      Assert.AreEqual(4, driver.OrderState(0).Quantity);
    }

    [Test]
    public void Order_OpensAtItsArrivalTime() {
      using var driver = FastFloor(60, Flanges(2, 0, 100), Flanges(2, 3, 100));

      Assert.AreEqual(OrderStatus.Open, driver.OrderState(0).Status);
      Assert.AreEqual(OrderStatus.Upcoming, driver.OrderState(1).Status);

      driver.WaitUntil(() => driver.OrderState(1).Status == OrderStatus.Open, 4 * Tps, "the second Order opens");
      Assert.AreEqual(3 * Tps + 1, driver.ClockTicks);
    }

    [Test]
    public void Ship_FinishedTote_PaysTheOldestOpenOrderWhenComplete() {
      using var driver = FastFloor(60, Flanges(2, 0, 200), Flanges(2, 0, 100));
      MakeFinishedFlanges(driver, 2);

      driver.ShipAtDock(0);

      Assert.AreEqual(EntityRef.None, driver.CarriedTote(0), "the Tote is consumed");
      Assert.AreEqual(0, driver.Frame.ComponentCount<Tote>());
      var paid = driver.OrderState(0);
      Assert.AreEqual(OrderStatus.Paid, paid.Status);
      Assert.AreEqual(12000, paid.PaidCents);
      Assert.IsFalse(paid.PaidLate);
      Assert.AreEqual(OrderStatus.Open, driver.OrderState(1).Status);
      Assert.AreEqual(0, driver.OrderState(1).Filled);
      Assert.AreEqual(1, driver.OrdersPaid.Count);
      Assert.AreEqual(12000, driver.Money.SalesCents);
      Assert.AreEqual(2 * driver.RawCost(0), driver.Money.RawMaterialSoldCents);
      Assert.AreEqual(12000 - 2 * driver.RawCost(0), driver.Money.ThroughputCents);
      Assert.AreEqual(2, driver.Tally.PartsShipped);
      Assert.AreEqual(2, driver.Tally.PartsSold);
      Assert.AreEqual(0, driver.Tally.PartsInInventory);
      Assert.AreEqual(1, driver.Tally.OrdersCompleted);
    }

    [Test]
    public void Ship_UnfinishedParts_IsRefusedAndTheWorkerKeepsTheTote() {
      using var driver = FastFloor(60, Flanges(2, 0, 200));
      driver.ReleaseAt(0, "Flange rack", 2);
      driver.CarryThroughRoute(0, "Saw", "Mill");
      var tote = driver.CarriedTote(0);

      driver.ShipAtDock(0);

      Assert.AreEqual(tote, driver.CarriedTote(0));
      Assert.AreEqual(new[] { RefusalReason.PartsUnfinished }, driver.Refusals.ToArray());
      Assert.AreEqual(0, driver.Tally.PartsShipped);
    }

    [Test]
    public void Ship_PartOfAnOrder_StaysAtTheDockUntilComplete() {
      using var driver = FastFloor(60, Flanges(4, 0, 200));
      MakeFinishedFlanges(driver, 3);

      driver.ShipAtDock(0);

      var order = driver.OrderState(0);
      Assert.AreEqual(OrderStatus.Open, order.Status);
      Assert.AreEqual(3, order.Filled);
      Assert.AreEqual(0, driver.Money.SalesCents);
      Assert.AreEqual(3, driver.Tally.PartsAtDock);
      Assert.AreEqual(3, driver.Tally.PartsInInventory, "Parts at the dock are still Inventory");
    }

    [Test]
    public void Surplus_StaysAtTheDockAndFillsTheNextOrderWhenItOpens() {
      using var driver = FastFloor(60, Flanges(2, 0, 200), Flanges(2, 150, 250));
      MakeFinishedFlanges(driver, 3);

      driver.ShipAtDock(0);

      Assert.AreEqual(OrderStatus.Paid, driver.OrderState(0).Status);
      Assert.AreEqual(1, driver.Frame.Global->DockSurplus[0]);
      Assert.AreEqual(1, driver.Tally.PartsAtDock);
      Assert.AreEqual(1, driver.Tally.PartsInInventory);

      driver.WaitUntil(() => driver.OrderState(1).Status == OrderStatus.Open, 150 * Tps, "the next Order opens");
      driver.Step();
      Assert.AreEqual(1, driver.OrderState(1).Filled);
      Assert.AreEqual(0, driver.Frame.Global->DockSurplus[0]);
    }

    [Test]
    public void LateOrder_PaysAPriceFallingSteadilyAfterTheDueTime() {
      using var driver = FastFloor(100, Flanges(2, 0, 1));
      MakeFinishedFlanges(driver, 2);
      driver.WalkTo(0, "Shipping dock");
      var lateTicks = driver.ClockTicks - 1 * Tps;
      var fallTicks = 100 * Tps;

      driver.Press(0, DriverButton.Carry);

      var order = driver.OrderState(0);
      var expected = 6000L * (fallTicks - lateTicks) / fallTicks * 2;
      Assert.AreEqual(OrderStatus.Paid, order.Status);
      Assert.IsTrue(order.PaidLate);
      Assert.AreEqual(expected, order.PaidCents);
      Assert.That(order.PaidCents < 12000);
      Assert.AreEqual(1, driver.Tally.OrdersCompletedLate);
      Assert.IsTrue(driver.OrdersPaid[0].Late);
    }

    [Test]
    public void CurrentPrice_IsUnchangedUntilDueThenFallsToZero() {
      using var driver = FastFloor(10, Flanges(2, 0, 20));
      var order = driver.OrderState(0);

      Assert.AreEqual(6000, order.PricePerPartAt(20 * Tps));
      Assert.AreEqual(3000, order.PricePerPartAt(25 * Tps));
      Assert.AreEqual(0, order.PricePerPartAt(30 * Tps));
    }

    [Test]
    public void Order_IsCancelledWhenItsPriceReachesZero() {
      using var driver = FastFloor(2, Flanges(2, 0, 1));

      driver.WaitUntil(() => driver.OrderState(0).Status == OrderStatus.Cancelled, 4 * Tps, "the Order is cancelled");

      Assert.AreEqual(3 * Tps, driver.OrderState(0).ClosedTick);
      Assert.AreEqual(1, driver.Tally.OrdersCancelled);
      Assert.AreEqual(1, driver.OrdersCancelled.Count);
      Assert.AreEqual(0, driver.Money.SalesCents);
    }

    [Test]
    public void CancelledPartialOrder_LeavesItsPartsAtTheDockForTheNextOrder() {
      using var driver = FastFloor(1, Flanges(3, 0, 60), Flanges(2, 90, 200));
      MakeFinishedFlanges(driver, 1);
      driver.ShipAtDock(0);
      Assert.AreEqual(1, driver.OrderState(0).Filled);

      driver.WaitUntil(() => driver.OrderState(0).Status == OrderStatus.Cancelled, 70 * Tps, "the first Order is cancelled");
      driver.Step();
      Assert.AreEqual(1, driver.Frame.Global->DockSurplus[0]);
      Assert.AreEqual(1, driver.Tally.PartsAtDock);

      driver.WaitUntil(() => driver.OrderState(1).Status == OrderStatus.Open, 40 * Tps, "the next Order opens");
      driver.Step();
      Assert.AreEqual(1, driver.OrderState(1).Filled);
      Assert.AreEqual(0, driver.Frame.Global->DockSurplus[0]);
    }
  }
}
