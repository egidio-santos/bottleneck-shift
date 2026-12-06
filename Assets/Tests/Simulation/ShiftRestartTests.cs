namespace BottleneckShift.Simulation.Tests {
  using System.Linq;
  using NUnit.Framework;
  using Quantum;
  using Assert = NUnit.Framework.Assert;

  public unsafe class ShiftRestartTests {
    static void PlayIntoTheShift(ShiftDriver driver) {
      driver.StartShift();
      driver.ReleaseAt(0, "Flange rack", 3);
      driver.Step(5 * ShiftDriver.TicksPerSecond);
      Assert.Greater(driver.Tally.PartsReleased, 0);
      Assert.Greater(driver.ClockTicks, 5 * ShiftDriver.TicksPerSecond);
    }

    static void AssertFreshFloor(ShiftDriver driver, int players) {
      var f = driver.Frame;
      Assert.AreEqual(players, f.ComponentCount<Worker>());
      for (int p = 0; p < players; p++) {
        Assert.AreEqual(driver.Floor.WorkerStartPoints[p], driver.PositionOf(driver.WorkerOf(p)), $"player {p} stands at the start point");
        Assert.AreEqual(EntityRef.None, driver.CarriedTote(p));
      }
      Assert.AreEqual(0, f.ComponentCount<Tote>());
      Assert.AreEqual(0, driver.Tally.PartsReleased);
      Assert.AreEqual(0, driver.Money.RawMaterialReleasedCents);
      Assert.AreEqual(0, driver.Money.WriteOffCents);
      Assert.AreEqual(driver.Floor.Stations.Length, f.ComponentCount<Station>());
      foreach (var pair in f.GetComponentIterator<Order>()) {
        Assert.AreEqual(0, pair.Component.Filled);
      }
    }

    [Test]
    public void RestartShift_WhileRunning_StartsTheSameShiftAgainFromZeroWithTheSameWorkers() {
      using var driver = ShiftDriver.Create(players: 2);
      PlayIntoTheShift(driver);
      driver.PhaseChanges.Clear();

      driver.Send(1, new CommandRestartShift());

      Assert.AreEqual(ShiftPhase.Running, driver.Phase);
      Assert.AreEqual(1, driver.ClockTicks, "the restart tick is the first tick of the new Shift");
      Assert.AreEqual(ShiftAssets.ToTicks(driver.Frame, driver.Shift.ShiftLengthSeconds), driver.Frame.Global->ShiftLengthTicks);
      Assert.AreEqual(2, driver.Frame.Global->WorkersAtStart);
      AssertFreshFloor(driver, 2);
      CollectionAssert.AreEqual(new[] { ShiftPhase.Running }, driver.PhaseChanges);
    }

    [Test]
    public void RestartShift_OnTheShiftReport_StartsAFreshShift() {
      using var driver = ShiftDriver.Create(players: 2, configure: (shift, floor, worker) => shift.ShiftLengthSeconds = 20);
      PlayIntoTheShift(driver);
      driver.RunToEnd();

      driver.Send(0, new CommandRestartShift());

      Assert.AreEqual(ShiftPhase.Running, driver.Phase);
      Assert.AreEqual(1, driver.ClockTicks);
      AssertFreshFloor(driver, 2);
      driver.Step(10);
      Assert.AreEqual(11, driver.ClockTicks, "the clock runs again");
    }

    [Test]
    public void RestartShift_InTheLobby_DoesNothing() {
      using var driver = ShiftDriver.Create();

      driver.Send(0, new CommandRestartShift());
      driver.Step(10);

      Assert.AreEqual(ShiftPhase.Lobby, driver.Phase);
      Assert.AreEqual(0, driver.ClockTicks);
      CollectionAssert.IsEmpty(driver.PhaseChanges);
    }

    [Test]
    public void BackToLobby_WhileRunning_ReturnsToAFreshLobbyWithTheSeatsKept() {
      using var driver = ShiftDriver.Create(players: 3);
      PlayIntoTheShift(driver);
      driver.PhaseChanges.Clear();

      driver.Send(2, new CommandBackToLobby());

      Assert.AreEqual(ShiftPhase.Lobby, driver.Phase);
      Assert.AreEqual(0, driver.ClockTicks);
      Assert.AreEqual(0b111, driver.Frame.Global->JoinedPlayers);
      AssertFreshFloor(driver, 3);
      CollectionAssert.AreEqual(new[] { ShiftPhase.Lobby }, driver.PhaseChanges);
      driver.Step(10);
      Assert.AreEqual(ShiftPhase.Lobby, driver.Phase, "the Lobby waits for Start");
      driver.StartShift(1);
      Assert.AreEqual(3, driver.Frame.Global->WorkersAtStart);
    }

    [Test]
    public void BackToLobby_OnTheShiftReport_ReturnsToTheLobby() {
      using var driver = ShiftDriver.Create(configure: (shift, floor, worker) => shift.ShiftLengthSeconds = 2);
      driver.StartShift();
      driver.RunToEnd();

      driver.Send(0, new CommandBackToLobby());

      Assert.AreEqual(ShiftPhase.Lobby, driver.Phase);
      Assert.AreEqual(0, driver.ClockTicks);
      Assert.AreEqual(ShiftPhase.Lobby, driver.PhaseChanges.Last());
      AssertFreshFloor(driver, 1);
    }

    [Test]
    public void BackToLobby_InTheLobby_DoesNothing() {
      using var driver = ShiftDriver.Create();
      var worker = driver.WorkerOf(0);

      driver.Send(0, new CommandBackToLobby());

      Assert.AreEqual(ShiftPhase.Lobby, driver.Phase);
      Assert.AreEqual(worker, driver.WorkerOf(0), "the Lobby floor is not rebuilt");
      CollectionAssert.IsEmpty(driver.PhaseChanges);
    }

    [Test]
    public void MenuCommands_FromAPlayerWhoHasNotJoined_AreIgnored() {
      using var driver = ShiftDriver.Create();
      PlayIntoTheShift(driver);
      var clock = driver.ClockTicks;

      driver.Send(3, new CommandRestartShift());
      driver.Send(3, new CommandBackToLobby());

      Assert.AreEqual(ShiftPhase.Running, driver.Phase);
      Assert.AreEqual(clock + 2, driver.ClockTicks);
      Assert.Greater(driver.Tally.PartsReleased, 0);
    }

    [Test]
    public void RestartShift_IncludesAPlayerWhoJoinedDuringTheShift() {
      using var driver = ShiftDriver.Create();
      driver.StartShift();
      driver.Emulator.AddPlayer(1, new RuntimePlayer());
      driver.Step();
      Assert.AreEqual(1, driver.Frame.ComponentCount<Worker>());

      driver.Send(0, new CommandRestartShift());

      Assert.AreEqual(ShiftPhase.Running, driver.Phase);
      Assert.AreEqual(2, driver.Frame.Global->WorkersAtStart);
      AssertFreshFloor(driver, 2);
    }
  }
}
