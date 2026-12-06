namespace BottleneckShift.Simulation.Tests {
  using NUnit.Framework;
  using Photon.Deterministic;
  using Quantum;
  using Assert = NUnit.Framework.Assert;

  public unsafe class ReleaseTests {
    [Test]
    public void Carry_AtRackWithEmptyHands_CreatesAToteWithOneRawPartAndPaysForIt() {
      using var driver = ShiftDriver.Create();
      driver.StartShift();
      driver.TeleportTo(0, "Bracket rack");

      driver.Press(0, DriverButton.Carry);

      var tote = driver.ToteState(driver.CarriedTote(0));
      Assert.AreEqual(1, tote.PartType);
      Assert.AreEqual(1, tote.PartCount);
      Assert.AreEqual(0, tote.RouteStepsDone);
      Assert.AreEqual(TotePlace.Carried, tote.Place);
      Assert.AreEqual(1, driver.Tally.PartsReleased);
      Assert.AreEqual(driver.RawCost(1), driver.Money.RawMaterialReleasedCents);
      Assert.AreEqual(1, driver.Tally.PartsInInventory);
    }

    [Test]
    public void Carry_WithTheBackToTheRack_ReleasesNothing() {
      using var driver = ShiftDriver.Create();
      driver.StartShift();
      driver.TeleportTo(0, "Flange rack");
      driver.Frame.Unsafe.GetPointer<Worker>(driver.WorkerOf(0))->Facing = driver.Frame.Get<Station>(driver.Station("Flange rack")).Front;

      driver.Press(0, DriverButton.Carry);

      Assert.AreEqual(EntityRef.None, driver.WorkerState(0).Target);
      Assert.AreEqual(EntityRef.None, driver.CarriedTote(0));
      Assert.AreEqual(0, driver.Tally.PartsReleased);
    }

    [Test]
    public void Carry_AtRackWithAMatchingRawTote_AddsOnePartPerPressUpToTheToteLimit() {
      using var driver = ShiftDriver.Create();
      driver.StartShift();
      driver.TeleportTo(0, "Flange rack");

      for (int i = 0; i < 7; i++) {
        driver.Press(0, DriverButton.Carry);
      }

      Assert.AreEqual(6, driver.ToteState(driver.CarriedTote(0)).PartCount);
      Assert.AreEqual(6, driver.Tally.PartsReleased);
      Assert.AreEqual(6 * driver.RawCost(0), driver.Money.RawMaterialReleasedCents);
      Assert.AreEqual(new[] { RefusalReason.ToteAtLimit }, driver.Refusals.ToArray());
    }

    [Test]
    public void Carry_HoldingTheButton_ReleasesOnlyOnePart() {
      using var driver = ShiftDriver.Create();
      driver.StartShift();
      driver.TeleportTo(0, "Flange rack");

      driver.Hold(0, DriverButton.Carry, 64);

      Assert.AreEqual(1, driver.ToteState(driver.CarriedTote(0)).PartCount);
    }

    [Test]
    public void Carry_AtRackOfAnotherPartType_IsRefused() {
      using var driver = ShiftDriver.Create();
      driver.StartShift();
      driver.ReleaseAt(0, "Flange rack", 2);

      driver.ReleaseAt(0, "Bracket rack", 1);

      var tote = driver.ToteState(driver.CarriedTote(0));
      Assert.AreEqual(0, tote.PartType);
      Assert.AreEqual(2, tote.PartCount);
      Assert.AreEqual(new[] { RefusalReason.OtherPartType }, driver.Refusals.ToArray());
      Assert.AreEqual(2, driver.Tally.PartsReleased);
    }

    [Test]
    public void Carry_AtRackWithPartsThatAreNoLongerRaw_IsRefused() {
      using var driver = ShiftDriver.Create();
      driver.StartShift();
      driver.ReleaseAt(0, "Flange rack", 1);
      driver.CarryThroughRoute(0, "Saw");

      driver.ReleaseAt(0, "Flange rack", 1);

      Assert.AreEqual(1, driver.ToteState(driver.CarriedTote(0)).PartCount);
      Assert.AreEqual(new[] { RefusalReason.PartsNotRaw }, driver.Refusals.ToArray());
    }

    [Test]
    public void Use_AtRackWithEmptyHands_DoesNothing() {
      using var driver = ShiftDriver.Create();
      driver.StartShift();
      driver.TeleportTo(0, "Flange rack");

      driver.Press(0, DriverButton.Use);
      driver.Hold(0, DriverButton.Use, 64);

      Assert.AreEqual(EntityRef.None, driver.CarriedTote(0));
      Assert.AreEqual(0, driver.Tally.PartsReleased);
      Assert.AreEqual(0, driver.Refusals.Count);
    }

    [Test]
    public void Use_HeldAtRackWhileCarrying_AimsAThrowAndAddsNoPart() {
      using var driver = ShiftDriver.Create();
      driver.StartShift();
      driver.ReleaseAt(0, "Flange rack", 2);
      var tote = driver.CarriedTote(0);

      driver.Press(0, DriverButton.Use);
      Assert.AreEqual(tote, driver.CarriedTote(0), "a tap shorter than the aim time throws nothing");

      driver.SetButton(0, DriverButton.Use, true);
      driver.Step(3);
      Assert.IsTrue(driver.WorkerState(0).IsAiming);
      driver.SetButton(0, DriverButton.Use, false);
      driver.Step();

      Assert.AreEqual(tote, driver.CarriedTote(0));
      Assert.AreEqual(2, driver.ToteState(tote).PartCount);
      Assert.AreEqual(2, driver.Tally.PartsReleased);
      Assert.AreEqual(0, driver.Refusals.Count);
    }

    [Test]
    public void Carry_SetsAToteDownInFrontAndPicksItUpAgain() {
      using var driver = ShiftDriver.Create();
      driver.StartShift();
      driver.ReleaseAt(0, "Flange rack", 3);
      driver.Face(0, FPVector2.Down);
      var tote = driver.CarriedTote(0);

      driver.Press(0, DriverButton.Carry);

      Assert.AreEqual(EntityRef.None, driver.CarriedTote(0));
      Assert.AreEqual(TotePlace.Floor, driver.ToteState(tote).Place);
      Assert.That(driver.PositionOf(tote).Y < driver.PositionOf(driver.WorkerOf(0)).Y);
      Assert.AreEqual(tote, driver.WorkerState(0).Target, "the floor Tote is the interaction target");

      driver.Press(0, DriverButton.Carry);

      Assert.AreEqual(tote, driver.CarriedTote(0));
      Assert.AreEqual(3, driver.ToteState(tote).PartCount);
    }

    [Test]
    public void Carry_SetDownWithoutRoom_IsRefusedAndTheWorkerKeepsTheTote() {
      using var driver = ShiftDriver.Create();
      driver.StartShift();
      driver.ReleaseAt(0, "Flange rack", 1);
      var tote = driver.CarriedTote(0);
      driver.PlaceAt(0, new FPVector2(0, -FP._3), FPVector2.Down);

      driver.Press(0, DriverButton.Carry);

      Assert.AreEqual(tote, driver.CarriedTote(0));
      Assert.AreEqual(new[] { RefusalReason.NoRoomToSetDown }, driver.Refusals.ToArray());
    }
  }
}
