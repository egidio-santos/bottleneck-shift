namespace BottleneckShift.Simulation.Tests {
  using NUnit.Framework;
  using Quantum;
  using Assert = NUnit.Framework.Assert;

  public unsafe class MachineTests {
    const int Tps = ShiftDriver.TicksPerSecond;

    static ShiftDriver ToteOnSaw(int parts, int partType = 0, int players = 1) {
      var driver = ShiftDriver.Create(players);
      driver.StartShift();
      driver.ReleaseAt(0, partType == 0 ? "Flange rack" : "Bracket rack", parts);
      driver.PutOnMachine(0, "Saw");
      return driver;
    }

    [Test]
    public void Carry_SetsTheToteOnAnEmptyMachine() {
      using var driver = ToteOnSaw(3);

      var saw = driver.MachineState("Saw");
      Assert.AreNotEqual(EntityRef.None, saw.Tote);
      Assert.AreEqual(EntityRef.None, driver.CarriedTote(0));
      Assert.AreEqual(TotePlace.OnMachine, driver.ToteState(saw.Tote).Place);
      Assert.AreEqual(driver.PositionOf(driver.Station("Saw")), driver.PositionOf(saw.Tote));
      Assert.IsFalse(saw.InRun, "setting a Tote down does not start a Run");
    }

    [Test]
    public void Carry_WithTheBackToAnEmptyMachine_SetsTheToteOnTheFloor() {
      using var driver = ShiftDriver.Create();
      driver.StartShift();
      driver.ReleaseAt(0, "Flange rack", 2);
      driver.WalkTo(0, "Saw");
      var tote = driver.CarriedTote(0);
      driver.Frame.Unsafe.GetPointer<Worker>(driver.WorkerOf(0))->Facing = driver.Frame.Get<Station>(driver.Station("Saw")).Front;

      driver.Press(0, DriverButton.Carry);

      Assert.AreEqual(EntityRef.None, driver.MachineState("Saw").Tote);
      Assert.AreEqual(EntityRef.None, driver.CarriedTote(0));
      Assert.AreEqual(TotePlace.Floor, driver.ToteState(tote).Place);
    }

    [Test]
    public void Run_ProcessesEveryPartForOneProcessTimeEachThenBlocks() {
      using var driver = ToteOnSaw(3);

      driver.Press(0, DriverButton.Use);
      var saw = driver.MachineState("Saw");
      Assert.IsTrue(saw.InRun);
      Assert.AreEqual(3 * 2 * Tps, saw.RunLengthTicks);

      driver.WaitUntil(() => driver.MachineState("Saw").Blocked, 7 * Tps, "the Run finishes");
      saw = driver.MachineState("Saw");
      Assert.IsFalse(saw.InRun);
      Assert.AreEqual(1, driver.ToteState(saw.Tote).RouteStepsDone);
      Assert.AreEqual(3 * 2 * Tps, saw.TicksInRun);
    }

    [Test]
    public void Blocked_LastsUntilAWorkerTakesTheTote() {
      using var driver = ToteOnSaw(1);
      driver.Press(0, DriverButton.Use);
      driver.WaitUntil(() => driver.MachineState("Saw").Blocked, 3 * Tps, "the Run finishes");

      driver.Step(2 * Tps);
      Assert.IsTrue(driver.MachineState("Saw").Blocked);
      Assert.That(driver.MachineState("Saw").TicksBlocked >= 2 * Tps);

      driver.Press(0, DriverButton.Use);
      Assert.Contains(RefusalReason.MachineBlocked, driver.Refusals);

      driver.Press(0, DriverButton.Carry);
      Assert.IsFalse(driver.MachineState("Saw").Blocked);
      Assert.AreEqual(EntityRef.None, driver.MachineState("Saw").Tote);
      Assert.AreNotEqual(EntityRef.None, driver.CarriedTote(0));
    }

    [Test]
    public void Carry_DuringARun_IsRefused() {
      using var driver = ToteOnSaw(2);
      driver.Press(0, DriverButton.Use);

      driver.Press(0, DriverButton.Carry);

      Assert.AreEqual(EntityRef.None, driver.CarriedTote(0));
      Assert.IsTrue(driver.MachineState("Saw").InRun);
      Assert.Contains(RefusalReason.MachineInRun, driver.Refusals);
    }

    [Test]
    public void Run_NeedsThePartsToBeAtThisMachinesStep() {
      using var driver = ShiftDriver.Create();
      driver.StartShift();
      driver.ReleaseAt(0, "Flange rack", 2);
      driver.PutOnMachine(0, "Mill");

      driver.Press(0, DriverButton.Use);

      Assert.IsFalse(driver.MachineState("Mill").InRun);
      Assert.AreEqual(new[] { RefusalReason.NotAtThisStep }, driver.Refusals.ToArray());
    }

    [Test]
    public void Use_AtAnEmptyMachine_IsRefused() {
      using var driver = ShiftDriver.Create();
      driver.StartShift();
      driver.TeleportTo(0, "Mill");

      driver.Press(0, DriverButton.Use);

      Assert.AreEqual(new[] { RefusalReason.NoToteOnMachine }, driver.Refusals.ToArray());
    }

    [Test]
    public void Setup_AdvancesOnlyWhileUseIsHeldAndPausesOnRelease() {
      using var driver = ToteOnSaw(2, partType: 1);
      var setupTicks = driver.MachineState("Saw").SetupTimeTicks;
      Assert.AreEqual(4 * Tps, setupTicks);

      driver.Hold(0, DriverButton.Use, 2 * Tps);
      Assert.AreEqual(2 * Tps, driver.MachineState("Saw").SetupProgressTicks);
      Assert.AreEqual(2 * Tps, driver.MachineState("Saw").TicksInSetup);

      driver.Step(3 * Tps);
      Assert.AreEqual(2 * Tps, driver.MachineState("Saw").SetupProgressTicks, "progress pauses, it does not reset");
      Assert.AreEqual(0, driver.MachineState("Saw").SetUpFor);

      driver.Hold(0, DriverButton.Use, 2 * Tps);
      var saw = driver.MachineState("Saw");
      Assert.AreEqual(1, saw.SetUpFor);
      Assert.AreEqual(0, saw.SetupProgressTicks);
      Assert.IsFalse(saw.InRun, "the press that completes a Setup does not start the Run");
      Assert.AreEqual(4 * Tps, saw.TicksInSetup);

      driver.Press(0, DriverButton.Use);
      Assert.IsTrue(driver.MachineState("Saw").InRun);
    }

    [Test]
    public void Setup_ASecondWorkerAddsNoSpeed() {
      using var driver = ToteOnSaw(1, partType: 1, players: 2);
      driver.TeleportTo(1, "Saw");

      driver.SetButton(0, DriverButton.Use, true);
      driver.SetButton(1, DriverButton.Use, true);
      driver.Step(3 * Tps);

      Assert.AreEqual(3 * Tps, driver.MachineState("Saw").SetupProgressTicks);
    }

    [Test]
    public void Setup_IsNotNeededForTheSamePartType() {
      using var driver = ToteOnSaw(1, partType: 0);

      driver.Press(0, DriverButton.Use);

      Assert.IsTrue(driver.MachineState("Saw").InRun);
      Assert.AreEqual(0, driver.MachineState("Saw").TicksInSetup);
    }

    [Test]
    public void MachineTicks_AddUpToTheClock() {
      using var driver = ToteOnSaw(2, partType: 1);
      driver.Hold(0, DriverButton.Use, 4 * Tps);
      driver.Press(0, DriverButton.Use);
      driver.Step(20 * Tps);

      foreach (var name in new[] { "Saw", "Mill", "Oven" }) {
        var m = driver.MachineState(name);
        Assert.AreEqual(driver.ClockTicks, m.TicksInRun + m.TicksInSetup + m.TicksBlocked + m.TicksIdle, name);
      }
      var saw = driver.MachineState("Saw");
      Assert.AreEqual(2 * 2 * Tps, saw.TicksInRun);
      Assert.AreEqual(4 * Tps, saw.TicksInSetup);
      Assert.That(saw.TicksBlocked > 0);
    }
  }
}
