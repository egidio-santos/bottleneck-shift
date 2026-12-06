namespace BottleneckShift.Simulation.Tests {
  using NUnit.Framework;
  using Photon.Deterministic;
  using Quantum;
  using Assert = NUnit.Framework.Assert;

  public unsafe class MachineTests {
    const int Tps = ShiftDriver.TicksPerSecond;

    static ShiftDriver ToteOnSaw(int parts, int partType = 0, int players = 1) {
      var driver = ShiftDriver.Create(players);
      driver.StartShift();
      driver.ReleaseAt(0, RackOf(partType), parts);
      driver.PutOnMachine(0, "Saw");
      return driver;
    }

    static ShiftDriver ToteOnOven(int parts, int partType = 0) {
      var driver = ShiftDriver.Create();
      driver.StartShift();
      driver.ReleaseAt(0, RackOf(partType), parts);
      driver.CarryThroughRoute(0, "Saw", "Mill");
      driver.PutOnMachine(0, "Oven");
      return driver;
    }

    static string RackOf(int partType) => partType == 0 ? "Flange rack" : "Bracket rack";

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
    public void SawAndMill_AreHandOperated_TheOvenIsNot() {
      using var driver = ShiftDriver.Create();

      Assert.IsTrue(driver.MachineState("Saw").HandOperated);
      Assert.IsTrue(driver.MachineState("Mill").HandOperated);
      Assert.IsFalse(driver.MachineState("Oven").HandOperated);
    }

    [Test]
    public void OvenRun_GoesOnItsOwnAfterOnePress_OneProcessTimePerPart_ThenBlocks() {
      using var driver = ToteOnOven(3);
      var processTicks = driver.MachineState("Oven").ProcessTimeTicks;

      driver.Press(0, DriverButton.Use);
      var oven = driver.MachineState("Oven");
      Assert.IsTrue(oven.InRun);
      Assert.AreEqual(3 * processTicks, oven.RunLengthTicks);

      driver.WaitUntil(() => driver.MachineState("Oven").Blocked, 3 * processTicks + Tps, "the Run finishes with nobody at the Oven");
      oven = driver.MachineState("Oven");
      Assert.IsFalse(oven.InRun);
      Assert.AreEqual(3, driver.ToteState(oven.Tote).RouteStepsDone);
      Assert.AreEqual(3 * processTicks, oven.TicksInRun);
    }

    [Test]
    public void HandRun_AdvancesOnlyWhileUseIsHeld_AndPausesWithProgressKeptOnRelease() {
      using var driver = ToteOnSaw(3);
      var processTicks = driver.MachineState("Saw").ProcessTimeTicks;
      var held = processTicks / 2;

      driver.Hold(0, DriverButton.Use, held);
      var saw = driver.MachineState("Saw");
      Assert.IsTrue(saw.InRun);
      Assert.AreEqual(3 * processTicks, saw.RunLengthTicks);
      Assert.AreEqual(held, saw.RunElapsedTicks);
      Assert.AreEqual(held, saw.TicksInRun);

      driver.Step(2 * Tps);
      saw = driver.MachineState("Saw");
      Assert.IsTrue(saw.InRun, "letting go pauses the Run, it does not end it");
      Assert.AreEqual(held, saw.RunElapsedTicks, "progress is kept while paused");
      Assert.AreEqual(held, saw.TicksInRun, "a paused Run is not counted as running");

      driver.Hold(0, DriverButton.Use, 3 * processTicks - held);
      saw = driver.MachineState("Saw");
      Assert.IsTrue(saw.Blocked);
      Assert.IsFalse(saw.InRun);
      Assert.AreEqual(1, driver.ToteState(saw.Tote).RouteStepsDone);
      Assert.AreEqual(3 * processTicks, saw.TicksInRun);
    }

    [Test]
    public void HandRun_FinishesPartsOneByOne_EachInUnderASecond() {
      using var driver = ToteOnSaw(3);
      var processTicks = driver.MachineState("Saw").ProcessTimeTicks;
      Assert.That(processTicks < Tps, $"a Part on the Saw takes {processTicks} ticks");

      driver.Hold(0, DriverButton.Use, processTicks);
      Assert.AreEqual(1, driver.MachineState("Saw").RunPartsDone);
      driver.Hold(0, DriverButton.Use, processTicks);
      Assert.AreEqual(2, driver.MachineState("Saw").RunPartsDone);
    }

    [Test]
    public void HandRun_ASecondWorkerDoublesTheSpeed() {
      using var driver = ToteOnSaw(4, players: 2);
      driver.TeleportTo(1, "Saw");
      var ticks = driver.MachineState("Saw").ProcessTimeTicks;

      driver.SetButton(0, DriverButton.Use, true);
      driver.SetButton(1, DriverButton.Use, true);
      driver.Step(ticks);

      var saw = driver.MachineState("Saw");
      Assert.AreEqual(2 * ticks, saw.RunElapsedTicks);
      Assert.AreEqual(2, saw.RunPartsDone);
      Assert.AreEqual(ticks, saw.TicksInRun, "Utilization counts time, not hands");
      Assert.IsTrue(driver.WorkerState(0).IsWorkingParts);
      Assert.IsTrue(driver.WorkerState(1).IsWorkingParts);
    }

    [Test]
    public void HandRun_AThirdWorkerIsRefused_AndTakesOverWhenAHandLetsGo() {
      using var driver = ToteOnSaw(6, players: 3);
      driver.TeleportTo(1, "Saw");
      driver.PlaceAt(2, driver.StandingPointAt("Saw") + new FPVector2(FP._0_75, 0), -driver.Frame.Get<Station>(driver.Station("Saw")).Front);
      driver.SetButton(0, DriverButton.Use, true);
      driver.SetButton(1, DriverButton.Use, true);
      driver.Step(4);
      Assert.AreEqual(driver.Station("Saw"), driver.WorkerState(2).Target);

      var elapsedBefore = driver.MachineState("Saw").RunElapsedTicks;
      driver.SetButton(2, DriverButton.Use, true);
      driver.Step(10);
      Assert.AreEqual(new[] { RefusalReason.TwoAlreadyWorking }, driver.Refusals.ToArray());
      Assert.IsFalse(driver.WorkerState(2).IsWorkingParts);
      Assert.AreEqual(elapsedBefore + 2 * 10, driver.MachineState("Saw").RunElapsedTicks, "a third Worker adds no speed");

      driver.SetButton(0, DriverButton.Use, false);
      driver.Step(3);
      Assert.IsFalse(driver.WorkerState(0).IsWorkingParts);
      Assert.IsTrue(driver.WorkerState(2).IsWorkingParts, "the free hand goes to the Worker still holding");
    }

    [Test]
    public void HandRun_OneHoldCarriesFromTheSetupStraightIntoTheRun() {
      using var driver = ToteOnSaw(2, partType: 1);
      var saw = driver.MachineState("Saw");
      var setupTicks = saw.SetupTimeTicks;
      var runTicks = 2 * saw.ProcessTimeTicks;

      driver.SetButton(0, DriverButton.Use, true);
      driver.Step(setupTicks);
      Assert.AreEqual(1, driver.MachineState("Saw").SetUpFor);
      Assert.IsTrue(driver.WorkerState(0).IsSettingUp);

      driver.Step(runTicks);
      saw = driver.MachineState("Saw");
      Assert.IsTrue(saw.Blocked, "the same hold finished the Run");
      Assert.AreEqual(setupTicks, saw.TicksInSetup);
      Assert.AreEqual(runTicks, saw.TicksInRun);
    }

    [Test]
    public void Blocked_LastsUntilAWorkerTakesTheTote() {
      using var driver = ToteOnSaw(1);
      driver.WorkByHand(0, "Saw");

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
    public void Carry_DuringAnOvenRun_IsRefused() {
      using var driver = ToteOnOven(2);
      driver.Press(0, DriverButton.Use);

      driver.Press(0, DriverButton.Carry);

      Assert.AreEqual(EntityRef.None, driver.CarriedTote(0));
      Assert.IsTrue(driver.MachineState("Oven").InRun);
      Assert.Contains(RefusalReason.MachineInRun, driver.Refusals);
    }

    [Test]
    public void Carry_DuringAPausedHandRun_IsRefused() {
      using var driver = ToteOnSaw(2);
      driver.Hold(0, DriverButton.Use, 10);

      driver.Press(0, DriverButton.Carry);

      Assert.AreEqual(EntityRef.None, driver.CarriedTote(0));
      Assert.IsTrue(driver.MachineState("Saw").InRun);
      Assert.AreEqual(new[] { RefusalReason.RunNotFinished }, driver.Refusals.ToArray());
    }

    [Test]
    public void Carry_AtABlockedMachine_WithAToteForThisStep_SwapsTheTwoTotes() {
      using var driver = ToteOnSaw(2);
      driver.WorkByHand(0, "Saw");
      var finished = driver.MachineState("Saw").Tote;
      driver.ReleaseAt(0, "Flange rack", 3);
      var brought = driver.CarriedTote(0);
      driver.WalkTo(0, "Saw");

      driver.Press(0, DriverButton.Carry);

      var saw = driver.MachineState("Saw");
      Assert.AreEqual(finished, driver.CarriedTote(0));
      Assert.AreEqual(brought, saw.Tote);
      Assert.IsFalse(saw.Blocked);
      Assert.IsFalse(saw.InRun, "the swapped-in Tote waits for its own Run");
      Assert.AreEqual(TotePlace.Carried, driver.ToteState(finished).Place);
      Assert.AreEqual(TotePlace.OnMachine, driver.ToteState(brought).Place);
      Assert.IsEmpty(driver.Refusals);
    }

    [Test]
    public void Carry_AtABlockedMachine_WithAToteForAnotherStep_DoesNotSwap() {
      using var driver = ToteOnSaw(2);
      driver.WorkByHand(0, "Saw");
      driver.Press(0, DriverButton.Carry);
      driver.PutOnMachine(0, "Mill");
      driver.WorkByHand(0, "Mill");
      var milled = driver.MachineState("Mill").Tote;
      driver.ReleaseAt(0, "Flange rack", 1);
      var raw = driver.CarriedTote(0);
      driver.WalkTo(0, "Mill");

      driver.Press(0, DriverButton.Carry);

      Assert.AreEqual(raw, driver.CarriedTote(0));
      Assert.AreEqual(milled, driver.MachineState("Mill").Tote);
      Assert.IsTrue(driver.MachineState("Mill").Blocked);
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
    public void OvenSetup_AdvancesOnlyWhileUseIsHeld_PausesOnRelease_AndNeedsAPressToStartTheRun() {
      using var driver = ToteOnOven(2, partType: 1);
      var setupTicks = driver.MachineState("Oven").SetupTimeTicks;
      var held = setupTicks / 2;

      driver.Hold(0, DriverButton.Use, held);
      Assert.AreEqual(held, driver.MachineState("Oven").SetupProgressTicks);
      Assert.AreEqual(held, driver.MachineState("Oven").TicksInSetup);

      driver.Step(3 * Tps);
      Assert.AreEqual(held, driver.MachineState("Oven").SetupProgressTicks, "progress pauses, it does not reset");
      Assert.AreEqual(0, driver.MachineState("Oven").SetUpFor);

      driver.Hold(0, DriverButton.Use, setupTicks - held + Tps);
      var oven = driver.MachineState("Oven");
      Assert.AreEqual(1, oven.SetUpFor);
      Assert.AreEqual(0, oven.SetupProgressTicks);
      Assert.IsFalse(oven.InRun, "holding through the end of an Oven Setup does not start the Run");
      Assert.AreEqual(setupTicks, oven.TicksInSetup);

      driver.Press(0, DriverButton.Use);
      Assert.IsTrue(driver.MachineState("Oven").InRun);
    }

    [Test]
    public void Setup_ASecondWorkerAddsNoSpeed() {
      using var driver = ToteOnSaw(1, partType: 1, players: 2);
      driver.TeleportTo(1, "Saw");
      var ticks = driver.MachineState("Saw").SetupTimeTicks - 4;

      driver.SetButton(0, DriverButton.Use, true);
      driver.SetButton(1, DriverButton.Use, true);
      driver.Step(ticks);

      Assert.AreEqual(ticks, driver.MachineState("Saw").SetupProgressTicks);
    }

    [Test]
    public void Setup_IsNotNeededForTheSamePartType() {
      using var driver = ToteOnSaw(1, partType: 0);

      driver.Press(0, DriverButton.Use);

      Assert.IsTrue(driver.MachineState("Saw").InRun);
      Assert.AreEqual(1, driver.MachineState("Saw").RunElapsedTicks);
      Assert.AreEqual(0, driver.MachineState("Saw").TicksInSetup);
    }

    [Test]
    public void MachineTicks_AddUpToTheClock() {
      using var driver = ToteOnSaw(2, partType: 1);
      var saw = driver.MachineState("Saw");
      var setupTicks = saw.SetupTimeTicks;
      var runTicks = 2 * saw.ProcessTimeTicks;
      driver.WorkByHand(0, "Saw");
      driver.Step(20 * Tps);

      foreach (var name in new[] { "Saw", "Mill", "Oven" }) {
        var m = driver.MachineState(name);
        Assert.AreEqual(driver.ClockTicks, m.TicksInRun + m.TicksInSetup + m.TicksBlocked + m.TicksIdle, name);
      }
      saw = driver.MachineState("Saw");
      Assert.AreEqual(runTicks, saw.TicksInRun);
      Assert.AreEqual(setupTicks, saw.TicksInSetup);
      Assert.That(saw.TicksBlocked >= 20 * Tps);
    }

    [Test]
    public void ProcessAndSetupTimes_ComeFromTheEntryForTheWorkersAtStart([Values(1, 2, 3, 4)] int players) {
      using var driver = ShiftDriver.Create(players);
      driver.StartShift();

      foreach (var spec in driver.Floor.Stations) {
        if (spec.Kind != StationKind.Machine) {
          continue;
        }
        var machine = driver.MachineState(spec.Name);
        Assert.AreEqual(ShiftAssets.ToTicks(driver.Frame, spec.ProcessSecondsFor(players)), machine.ProcessTimeTicks, spec.Name);
        Assert.AreEqual(ShiftAssets.ToTicks(driver.Frame, spec.SetupSecondsFor(players)), machine.SetupTimeTicks, spec.Name);
      }
      Assert.AreEqual(driver.Station("Oven"), driver.Frame.Global->Bottleneck, "the Oven is the slowest Machine for every team size");
      Assert.AreEqual(driver.Shift.ProfitTargetCentsFor(players), driver.Frame.Global->ProfitTargetCents);
    }

    [Test]
    public void OvenProcessTime_FollowsPlayersJoiningInTheLobby_AndIsFixedOnceTheShiftRuns() {
      using var driver = ShiftDriver.Create(1);
      var oven = driver.Floor.Stations[driver.Frame.Get<Station>(driver.Station("Oven")).SpecIndex];
      Assert.AreEqual(ShiftAssets.ToTicks(driver.Frame, oven.ProcessSecondsFor(1)), driver.MachineState("Oven").ProcessTimeTicks);

      driver.Emulator.AddPlayer(1, new RuntimePlayer());
      driver.Step();
      Assert.AreEqual(ShiftAssets.ToTicks(driver.Frame, oven.ProcessSecondsFor(2)), driver.MachineState("Oven").ProcessTimeTicks);
      Assert.AreNotEqual(oven.ProcessSecondsFor(1), oven.ProcessSecondsFor(2), "the Oven is faster for two Workers");

      driver.StartShift();
      driver.Emulator.AddPlayer(2, new RuntimePlayer());
      driver.Step();
      Assert.AreEqual(ShiftAssets.ToTicks(driver.Frame, oven.ProcessSecondsFor(2)), driver.MachineState("Oven").ProcessTimeTicks);
    }
  }
}
