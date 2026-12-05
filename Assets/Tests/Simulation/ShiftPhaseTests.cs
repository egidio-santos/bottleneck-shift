namespace BottleneckShift.Simulation.Tests {
  using NUnit.Framework;
  using Photon.Deterministic;
  using Quantum;
  using Assert = NUnit.Framework.Assert;

  public unsafe class ShiftPhaseTests {
    [Test]
    public void Lobby_FloorIsBuiltFromConfig() {
      using var driver = ShiftDriver.Create();
      var f = driver.Frame;

      Assert.AreEqual(ShiftPhase.Lobby, driver.Phase);
      Assert.AreEqual(driver.Floor.Stations.Length, f.ComponentCount<Station>());
      Assert.AreEqual(2, f.ComponentCount<Rack>());
      Assert.AreEqual(3, f.ComponentCount<Machine>());
      Assert.AreEqual(1, f.ComponentCount<Dock>());
      Assert.AreEqual(4, f.ComponentCount<FloorEdge>());
      Assert.AreEqual(driver.Shift.OrderSchedule.Length, f.ComponentCount<Order>());
      Assert.AreEqual(driver.Station("Oven"), f.Global->Bottleneck);
      Assert.AreEqual(0, driver.MachineState("Saw").MachineIndex);
      Assert.AreEqual(2, driver.MachineState("Oven").MachineIndex);
      Assert.AreEqual(0, driver.MachineState("Oven").SetUpFor);
      Assert.AreEqual(5 * ShiftDriver.TicksPerSecond, driver.MachineState("Oven").ProcessTimeTicks);
      Assert.AreEqual(300 * ShiftDriver.TicksPerSecond, f.Global->ShiftLengthTicks);
    }

    [Test]
    public void Lobby_OrdersAreUpcomingWithArrivalTimes() {
      using var driver = ShiftDriver.Create();

      var second = driver.OrderState(1);
      Assert.AreEqual(OrderStatus.Upcoming, second.Status);
      Assert.AreEqual(15 * ShiftDriver.TicksPerSecond, second.ArrivalTick);
      Assert.AreEqual(5, second.Quantity, "the second Order asks one Worker for 5 Flanges");
    }

    [Test]
    public void Lobby_AddedPlayerGetsAWorker() {
      using var driver = ShiftDriver.Create(players: 2);

      Assert.AreEqual(2, driver.Frame.ComponentCount<Worker>());
      Assert.AreNotEqual(driver.PositionOf(driver.WorkerOf(0)), driver.PositionOf(driver.WorkerOf(1)));
    }

    [Test]
    public void Lobby_ClockStandsStillAndWorkersWalk() {
      using var driver = ShiftDriver.Create();
      var start = driver.PositionOf(driver.WorkerOf(0));

      driver.SetMove(0, FPVector2.Right);
      driver.Step(64);

      Assert.AreEqual(0, driver.ClockTicks);
      Assert.That(driver.PositionOf(driver.WorkerOf(0)).X > start.X + 3);
    }

    [Test]
    public void Lobby_ReleaseIsNotPossibleBeforeTheShiftStarts() {
      using var driver = ShiftDriver.Create();
      driver.TeleportTo(0, "Flange rack");

      driver.Press(0, DriverButton.Use);

      Assert.AreEqual(EntityRef.None, driver.CarriedTote(0));
      Assert.AreEqual(0, driver.Tally.PartsReleased);
    }

    [Test]
    public void Start_BeginsRunningAndTheClockAdvances() {
      using var driver = ShiftDriver.Create();

      driver.StartShift();
      driver.Step(10);

      Assert.AreEqual(ShiftPhase.Running, driver.Phase);
      Assert.AreEqual(12, driver.ClockTicks);
      Assert.Contains(ShiftPhase.Running, driver.PhaseChanges);
    }

    [Test]
    public void Clock_EndsTheShiftExactlyAtShiftLength() {
      using var driver = ShiftDriver.Create(configure: (shift, floor, worker) => shift.ShiftLengthSeconds = 2);
      driver.StartShift();

      driver.WaitUntil(() => driver.Phase == ShiftPhase.Ended, 200, "the Shift ends");

      Assert.AreEqual(128, driver.ClockTicks);
      Assert.Contains(ShiftPhase.Ended, driver.PhaseChanges);
      driver.Step(64);
      Assert.AreEqual(128, driver.ClockTicks, "the clock stops in Ended");
    }

    [Test]
    public void Ended_FloorIsFrozen() {
      using var driver = ShiftDriver.Create(configure: (shift, floor, worker) => shift.ShiftLengthSeconds = 1);
      driver.StartShift();
      driver.RunToEnd();
      var position = driver.PositionOf(driver.WorkerOf(0));

      driver.SetMove(0, FPVector2.Right);
      driver.Step(32);

      Assert.AreEqual(position, driver.PositionOf(driver.WorkerOf(0)));
    }

    [Test]
    public void Start_InEndedResetsToAFreshLobbyWithTheSamePlayers() {
      using var driver = ShiftDriver.Create(players: 2, configure: (shift, floor, worker) => shift.ShiftLengthSeconds = 20);
      driver.StartShift();
      driver.ReleaseAt(0, "Flange rack", 3);
      driver.RunToEnd();
      Assert.Greater(driver.Money.WriteOffCents, 0);

      driver.Press(1, DriverButton.Start);

      Assert.AreEqual(ShiftPhase.Lobby, driver.Phase);
      Assert.AreEqual(0, driver.ClockTicks);
      Assert.AreEqual(2, driver.Frame.ComponentCount<Worker>());
      Assert.AreEqual(0, driver.Frame.ComponentCount<Tote>());
      Assert.AreEqual(0, driver.Tally.PartsReleased);
      Assert.AreEqual(0, driver.Money.NetProfitCents);
      Assert.AreEqual(0, driver.Money.WriteOffCents);
      Assert.AreEqual(OrderStatus.Upcoming, driver.OrderState(0).Status);
      Assert.AreEqual(driver.Floor.Stations.Length, driver.Frame.ComponentCount<Station>());

      driver.Step(10);
      Assert.AreEqual(ShiftPhase.Lobby, driver.Phase, "the reset press does not also start the Shift");
      driver.StartShift();
    }

    [Test]
    public void PlayerAddedWhileRunning_JoinsAtTheNextLobby() {
      using var driver = ShiftDriver.Create(configure: (shift, floor, worker) => shift.ShiftLengthSeconds = 1);
      driver.StartShift();

      driver.Emulator.AddPlayer(1, new RuntimePlayer());
      driver.Step();
      Assert.AreEqual(1, driver.Frame.ComponentCount<Worker>());

      driver.RunToEnd();
      driver.Press(0, DriverButton.Start);
      Assert.AreEqual(2, driver.Frame.ComponentCount<Worker>());
    }

    [Test]
    public void PlayerRemovedInLobby_LosesTheWorkerAndOrdersRescale() {
      using var driver = ShiftDriver.Create(players: 2);
      Assert.AreEqual(6, driver.OrderState(1).Quantity);

      driver.Emulator.RemovePlayer(1);
      driver.Step();

      Assert.AreEqual(1, driver.Frame.ComponentCount<Worker>());
      Assert.AreEqual(5, driver.OrderState(1).Quantity);
    }

    [Test]
    public void OrderQuantities_ScaleWithWorkersAtStart() {
      using var driver = ShiftDriver.Create(players: 4);

      driver.StartShift();

      Assert.AreEqual(4, driver.Frame.Global->WorkersAtStart);
      Assert.AreEqual(driver.Shift.OrderSchedule[2].QuantityFor(4), driver.OrderState(2).Quantity);
      Assert.AreEqual(6, driver.OrderState(2).Quantity);
    }
  }
}
