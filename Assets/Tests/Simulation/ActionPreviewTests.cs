namespace BottleneckShift.Simulation.Tests {
  using System;
  using System.Collections.Generic;
  using NUnit.Framework;
  using Photon.Deterministic;
  using Quantum;
  using Assert = NUnit.Framework.Assert;

  public unsafe class ActionPreviewTests {
    static CarryPreview Carry(ShiftDriver driver, int player = 0) => WorkerActions.PreviewCarry(driver.Frame, driver.WorkerOf(player));

    static UsePreview Use(ShiftDriver driver, int player = 0, bool pressed = true) =>
      WorkerActions.PreviewUse(driver.Frame, driver.WorkerOf(player), pressed);

    static void AssertDoes(CarryAction expected, CarryPreview preview) {
      Assert.IsFalse(preview.Refusal.HasValue, $"Carry is not refused, got {preview.Refusal}");
      Assert.AreEqual(expected, preview.Action);
    }

    static void AssertDoes(UseAction expected, UsePreview preview) {
      Assert.IsFalse(preview.Refusal.HasValue, $"Use is not refused, got {preview.Refusal}");
      Assert.AreEqual(expected, preview.Action);
    }

    static ShiftDriver ToteOnSaw(int parts, int partType = 0) {
      var driver = ShiftDriver.Create();
      driver.StartShift();
      driver.ReleaseAt(0, partType == 0 ? "Flange rack" : "Bracket rack", parts);
      driver.PutOnMachine(0, "Saw");
      return driver;
    }

    [Test]
    public void Lobby_NeitherButtonDoesAnything() {
      using var driver = ShiftDriver.Create();
      driver.TeleportTo(0, "Flange rack");

      AssertDoes(CarryAction.Nothing, Carry(driver));
      AssertDoes(UseAction.Nothing, Use(driver));
    }

    [Test]
    public void Rack_WithEmptyHands_CarryTakesAPartAndUseDoesNothing() {
      using var driver = ShiftDriver.Create();
      driver.StartShift();
      driver.TeleportTo(0, "Flange rack");

      AssertDoes(CarryAction.TakePart, Carry(driver));
      AssertDoes(UseAction.Nothing, Use(driver));
      AssertDoes(UseAction.Nothing, Use(driver, pressed: false));
    }

    [Test]
    public void Rack_RefusalsMatchTheToteInHand() {
      using var driver = ShiftDriver.Create();
      driver.StartShift();
      driver.ReleaseAt(0, "Flange rack", 2);
      driver.WalkTo(0, "Bracket rack");
      Assert.AreEqual(RefusalReason.OtherPartType, Carry(driver).Refusal);
      AssertDoes(UseAction.Throw, Use(driver));

      driver.WalkTo(0, "Flange rack");
      AssertDoes(CarryAction.AddPart, Carry(driver));
      driver.ReleaseAt(0, "Flange rack", 4);
      Assert.AreEqual(RefusalReason.ToteAtLimit, Carry(driver).Refusal);
    }

    [Test]
    public void Rack_WithWorkedParts_RefusesPartsNotRaw() {
      using var driver = ShiftDriver.Create();
      driver.StartShift();
      driver.ReleaseAt(0, "Flange rack", 1);
      driver.CarryThroughRoute(0, "Saw");
      driver.WalkTo(0, "Flange rack");

      Assert.AreEqual(RefusalReason.PartsNotRaw, Carry(driver).Refusal);
    }

    [Test]
    public void Shelf_CarryPutsOnTakesOffAndSwaps_UseOnlyAimsAThrow() {
      using var driver = ShiftDriver.Create();
      driver.StartShift();
      driver.TeleportTo(0, "Shelf 2");
      AssertDoes(CarryAction.Nothing, Carry(driver));
      AssertDoes(UseAction.Nothing, Use(driver));

      driver.HandTote(0, 0, 2, 0);
      AssertDoes(CarryAction.PutOnShelf, Carry(driver));
      AssertDoes(UseAction.Throw, Use(driver));

      driver.Press(0, DriverButton.Carry);
      AssertDoes(CarryAction.TakeFromShelf, Carry(driver));
      AssertDoes(UseAction.Nothing, Use(driver));

      driver.HandTote(0, 1, 3, 2);
      AssertDoes(CarryAction.SwapAtShelf, Carry(driver));
    }

    [Test]
    public void EmptyMachine_CarryLoadsTheToteAndUseAsksForATote() {
      using var driver = ShiftDriver.Create();
      driver.StartShift();
      driver.ReleaseAt(0, "Flange rack", 2);
      driver.WalkTo(0, "Saw");

      AssertDoes(CarryAction.SetToteOnMachine, Carry(driver));
      Assert.AreEqual(RefusalReason.NoToteOnMachine, Use(driver).Refusal);
      AssertDoes(UseAction.Nothing, Use(driver, pressed: false));
    }

    static ShiftDriver ToteOnOven(int parts) {
      var driver = ShiftDriver.Create();
      driver.StartShift();
      driver.ReleaseAt(0, "Flange rack", parts);
      driver.CarryThroughRoute(0, "Saw", "Mill");
      driver.PutOnMachine(0, "Oven");
      return driver;
    }

    [Test]
    public void LoadedOven_SetForThisPartType_UsePressStartsTheRun_HoldingDoesNothing() {
      using var driver = ToteOnOven(2);

      AssertDoes(UseAction.StartRun, Use(driver));
      AssertDoes(UseAction.Nothing, Use(driver, pressed: false));
      AssertDoes(CarryAction.TakeToteOffMachine, Carry(driver));
    }

    [Test]
    public void LoadedHandOperatedMachine_SetForThisPartType_UseWorksThePartsWhilePressedOrHeld() {
      using var driver = ToteOnSaw(2);

      AssertDoes(UseAction.WorkParts, Use(driver));
      AssertDoes(UseAction.WorkParts, Use(driver, pressed: false));
      AssertDoes(CarryAction.TakeToteOffMachine, Carry(driver));
    }

    [Test]
    public void LoadedMachine_SetForTheOtherPartType_UseSetsUpWhilePressedOrHeld_ThenWorksTheParts() {
      using var driver = ToteOnSaw(2, partType: 1);

      AssertDoes(UseAction.SetUp, Use(driver));
      AssertDoes(UseAction.SetUp, Use(driver, pressed: false));

      driver.SetUp(0, "Saw");
      AssertDoes(UseAction.WorkParts, Use(driver, pressed: false));
    }

    [Test]
    public void PausedHandRun_CarryIsRefusedAndUseKeepsWorking() {
      using var driver = ToteOnSaw(3);
      driver.Hold(0, DriverButton.Use, 5);

      Assert.AreEqual(RefusalReason.RunNotFinished, Carry(driver).Refusal);
      AssertDoes(UseAction.WorkParts, Use(driver));
      AssertDoes(UseAction.WorkParts, Use(driver, pressed: false));
    }

    [Test]
    public void BlockedMachine_CarryingAToteForThisStep_CarrySwapsTheTotes() {
      using var driver = ToteOnSaw(1);
      driver.WorkByHand(0, "Saw");
      driver.ReleaseAt(0, "Flange rack", 2);
      driver.WalkTo(0, "Saw");

      AssertDoes(CarryAction.SwapTotes, Carry(driver));
      Assert.AreEqual(RefusalReason.MachineBlocked, Use(driver).Refusal);
    }

    [Test]
    public void LoadedMachine_AtAnotherRouteStep_RefusesNotAtThisStep() {
      using var driver = ShiftDriver.Create();
      driver.StartShift();
      driver.ReleaseAt(0, "Flange rack", 2);
      driver.PutOnMachine(0, "Mill");

      Assert.AreEqual(RefusalReason.NotAtThisStep, Use(driver).Refusal);
      AssertDoes(UseAction.Nothing, Use(driver, pressed: false));
    }

    [Test]
    public void OvenInRun_RefusesBothButtons() {
      using var driver = ToteOnOven(2);
      driver.Press(0, DriverButton.Use);

      Assert.AreEqual(RefusalReason.MachineInRun, Carry(driver).Refusal);
      Assert.AreEqual(RefusalReason.MachineInRun, Use(driver).Refusal);
    }

    [Test]
    public void BlockedMachine_CarryTakesTheToteAndUseIsRefused() {
      using var driver = ToteOnSaw(1);
      driver.WorkByHand(0, "Saw");

      AssertDoes(CarryAction.TakeToteOffMachine, Carry(driver));
      Assert.AreEqual(RefusalReason.MachineBlocked, Use(driver).Refusal);
    }

    [Test]
    public void Dock_ShipsOnlyFinishedParts() {
      using var driver = ShiftDriver.Create();
      driver.StartShift();
      driver.ReleaseAt(0, "Flange rack", 1);
      driver.WalkTo(0, "Shipping dock");
      Assert.AreEqual(RefusalReason.PartsUnfinished, Carry(driver).Refusal);

      driver.CarryThroughRoute(0, "Saw", "Mill", "Oven");
      driver.WalkTo(0, "Shipping dock");
      AssertDoes(CarryAction.Ship, Carry(driver));
    }

    [Test]
    public void CarriedTote_AddsAPartAtItsRack_SetsDownOnOpenFloor_IsRefusedAgainstTheFloorEdge() {
      using var driver = ShiftDriver.Create();
      driver.StartShift();
      driver.ReleaseAt(0, "Flange rack", 1);
      AssertDoes(CarryAction.AddPart, Carry(driver));

      driver.PlaceAt(0, new FPVector2(0, -FP._3), FPVector2.Down);
      Assert.AreEqual(RefusalReason.NoRoomToSetDown, Carry(driver).Refusal);

      driver.Face(0, FPVector2.Up);
      AssertDoes(CarryAction.SetDown, Carry(driver));

      driver.Press(0, DriverButton.Carry);
      AssertDoes(CarryAction.PickUpTote, Carry(driver));
    }

    [Test]
    public void Preview_AgreesWithWhatThePressDoes_OverRandomPlay() {
      using var driver = ShiftDriver.Create(2, (shift, floor, worker) => {
        shift.ShiftLengthSeconds = 3600;
        floor.Stations[System.Array.FindIndex(floor.Stations, s => s.Name == "Oven")].ProcessSecondsByWorkerCount = new FP[] { 5 };
      });
      driver.StartShift();
      var random = new Random(7);
      var stations = new[] { "Flange rack", "Bracket rack", "Saw", "Mill", "Oven", "Shipping dock", "Shelf 1", "Shelf 2", "Shelf 3" };
      var carrySeen = new HashSet<string>();
      var useSeen = new HashSet<string>();

      for (int i = 0; i < 1500; i++) {
        var player = random.Next(2);
        var worker = driver.WorkerOf(player);
        Place(driver, random, player, stations);
        ScrambleCarriedTote(driver, random, worker);
        driver.Step(random.Next(1, 40));
        WaitPastRunEnds(driver);

        var useButton = random.Next(2) == 0;
        if (useButton) {
          var preview = Use(driver, player);
          useSeen.Add(preview.Refusal?.ToString() ?? preview.Action.ToString());
          CheckUse(driver, player, preview);
          if ((preview.Action == UseAction.SetUp || preview.Action == UseAction.WorkParts) && random.Next(2) == 0) {
            var machine = driver.Frame.Get<Machine>(driver.WorkerState(player).Target);
            var untilDone = machine.SetupTimeTicks + machine.RunLengthTicks + machine.ProcessTimeTicks * 6;
            driver.Hold(player, DriverButton.Use, random.Next(3) == 0 ? random.Next(1, untilDone) : untilDone);
          }
        } else {
          var preview = Carry(driver, player);
          carrySeen.Add(preview.Refusal?.ToString() ?? preview.Action.ToString());
          CheckCarry(driver, player, preview);
        }
      }

      foreach (var expected in new[] { "TakePart", "AddPart", "PickUpTote", "TakeToteOffMachine", "SetToteOnMachine", "SwapTotes", "Ship", "SetDown", "PutOnShelf",
                 "TakeFromShelf", "SwapAtShelf", "Nothing", "ToteAtLimit", "OtherPartType", "PartsNotRaw", "MachineInRun", "RunNotFinished", "PartsUnfinished",
                 "NoRoomToSetDown" }) {
        Assert.IsTrue(carrySeen.Contains(expected), $"random play covered Carry outcome {expected}");
      }
      foreach (var expected in new[] { "SetUp", "StartRun", "WorkParts", "Throw", "Nothing", "NotAtThisStep", "MachineInRun", "MachineBlocked", "NoToteOnMachine" }) {
        Assert.IsTrue(useSeen.Contains(expected), $"random play covered Use outcome {expected}");
      }
    }

    static void Place(ShiftDriver driver, Random random, int player, string[] stations) {
      var worker = driver.WorkerOf(player);
      var roll = random.Next(10);
      if (roll < 6) {
        driver.TeleportTo(player, stations[random.Next(stations.Length)]);
        return;
      }
      if (roll < 8 && TryFindFloorTote(driver, random, out var tote)) {
        var facing = Direction(random);
        driver.Frame.Unsafe.GetPointer<Transform2D>(worker)->Position = driver.PositionOf(tote) - facing * FP._0_75;
        driver.Frame.Unsafe.GetPointer<Worker>(worker)->Facing = facing;
        driver.Step();
        return;
      }
      driver.Frame.Unsafe.GetPointer<Worker>(worker)->Facing = Direction(random);
      driver.Step();
    }

    static FPVector2 Direction(Random random) => random.Next(4) switch {
      0 => FPVector2.Up,
      1 => FPVector2.Down,
      2 => FPVector2.Left,
      _ => FPVector2.Right,
    };

    static bool TryFindFloorTote(ShiftDriver driver, Random random, out EntityRef tote) {
      var floorTotes = new List<EntityRef>();
      foreach (var pair in driver.Frame.GetComponentIterator<Tote>()) {
        if (pair.Component.Place == TotePlace.Floor) {
          floorTotes.Add(pair.Entity);
        }
      }
      tote = floorTotes.Count > 0 ? floorTotes[random.Next(floorTotes.Count)] : EntityRef.None;
      return floorTotes.Count > 0;
    }

    static void ScrambleCarriedTote(ShiftDriver driver, Random random, EntityRef worker) {
      var tote = driver.Frame.Get<Worker>(worker).Tote;
      if (tote == EntityRef.None || random.Next(4) != 0) {
        return;
      }
      var t = driver.Frame.Unsafe.GetPointer<Tote>(tote);
      t->RouteStepsDone = random.Next(4);
      t->PartType = random.Next(2);
      t->PartCount = random.Next(1, 7);
    }

    static void WaitPastRunEnds(ShiftDriver driver) {
      for (int guard = 0; guard < 4; guard++) {
        var endsNextTick = false;
        foreach (var pair in driver.Frame.GetComponentIterator<Machine>()) {
          var m = pair.Component;
          endsNextTick |= m.InRun && m.RunElapsedTicks + 2 >= m.RunLengthTicks;
        }
        if (!endsNextTick) {
          return;
        }
        driver.Step(3);
      }
    }

    static int RefusalsOf(ShiftDriver driver, EntityRef worker, RefusalReason reason) {
      var count = 0;
      foreach (var (who, why) in driver.RefusalsBy) {
        if (who == worker && why == reason) {
          count++;
        }
      }
      return count;
    }

    static void CheckCarry(ShiftDriver driver, int player, CarryPreview preview) {
      var worker = driver.WorkerOf(player);
      var before = driver.WorkerState(player);
      var refusalsBefore = driver.RefusalsBy.Count;
      var machineToteBefore = driver.Frame.TryGet<Machine>(before.Target, out var m) ? m.Tote : EntityRef.None;
      var shelfToteBefore = driver.Frame.TryGet<Shelf>(before.Target, out var s) ? s.Tote : EntityRef.None;
      var shippedBefore = driver.Tally.PartsShipped;
      var releasedBefore = driver.Tally.PartsReleased;
      var carriedCount = before.Tote != EntityRef.None ? driver.ToteState(before.Tote).PartCount : 0;

      driver.SetButton(player, DriverButton.Carry, true);
      driver.Step();
      driver.SetButton(player, DriverButton.Carry, false);

      var after = driver.WorkerState(player);
      Assert.AreEqual(before.Target, after.Target, "standing still keeps the target");
      var what = $"Carry preview {preview.Action}/{preview.Refusal}";
      if (preview.Refusal.HasValue) {
        Assert.AreEqual(refusalsBefore + 1, driver.RefusalsBy.Count, what);
        Assert.AreEqual(1, RefusalsOf(driver, worker, preview.Refusal.Value) - CountBefore(driver, refusalsBefore, worker, preview.Refusal.Value), what);
        Assert.AreEqual(before.Tote, after.Tote, what);
        driver.Step();
        return;
      }
      Assert.AreEqual(refusalsBefore, driver.RefusalsBy.Count, what);
      switch (preview.Action) {
        case CarryAction.Nothing:
          Assert.AreEqual(before.Tote, after.Tote, what);
          Assert.AreEqual(releasedBefore, driver.Tally.PartsReleased, what);
          break;
        case CarryAction.TakePart:
          Assert.AreNotEqual(EntityRef.None, after.Tote, what);
          Assert.AreEqual(1, driver.ToteState(after.Tote).PartCount, what);
          Assert.AreEqual(releasedBefore + 1, driver.Tally.PartsReleased, what);
          break;
        case CarryAction.AddPart:
          Assert.AreEqual(before.Tote, after.Tote, what);
          Assert.AreEqual(carriedCount + 1, driver.ToteState(after.Tote).PartCount, what);
          Assert.AreEqual(releasedBefore + 1, driver.Tally.PartsReleased, what);
          break;
        case CarryAction.PutOnShelf:
          Assert.AreEqual(EntityRef.None, after.Tote, what);
          Assert.AreEqual(before.Tote, driver.Frame.Get<Shelf>(before.Target).Tote, what);
          Assert.AreEqual(TotePlace.OnShelf, driver.ToteState(before.Tote).Place, what);
          break;
        case CarryAction.TakeFromShelf:
          Assert.AreEqual(shelfToteBefore, after.Tote, what);
          Assert.AreEqual(EntityRef.None, driver.Frame.Get<Shelf>(before.Target).Tote, what);
          break;
        case CarryAction.SwapAtShelf:
          Assert.AreEqual(shelfToteBefore, after.Tote, what);
          Assert.AreEqual(before.Tote, driver.Frame.Get<Shelf>(before.Target).Tote, what);
          break;
        case CarryAction.PickUpTote:
          Assert.AreEqual(before.Target, after.Tote, what);
          break;
        case CarryAction.TakeToteOffMachine:
          Assert.AreEqual(machineToteBefore, after.Tote, what);
          Assert.AreEqual(EntityRef.None, driver.Frame.Get<Machine>(before.Target).Tote, what);
          break;
        case CarryAction.SetToteOnMachine:
          Assert.AreEqual(EntityRef.None, after.Tote, what);
          Assert.AreEqual(before.Tote, driver.Frame.Get<Machine>(before.Target).Tote, what);
          break;
        case CarryAction.Ship:
          Assert.AreEqual(EntityRef.None, after.Tote, what);
          Assert.IsFalse(driver.Frame.Exists(before.Tote), what);
          Assert.AreEqual(shippedBefore + carriedCount, driver.Tally.PartsShipped, what);
          break;
        case CarryAction.SetDown:
          Assert.AreEqual(EntityRef.None, after.Tote, what);
          Assert.AreEqual(TotePlace.Floor, driver.ToteState(before.Tote).Place, what);
          break;
        case CarryAction.SwapTotes:
          Assert.AreEqual(machineToteBefore, after.Tote, what);
          Assert.AreEqual(before.Tote, driver.Frame.Get<Machine>(before.Target).Tote, what);
          Assert.IsFalse(driver.Frame.Get<Machine>(before.Target).Blocked, what);
          break;
      }
      driver.Step();
    }

    static void CheckUse(ShiftDriver driver, int player, UsePreview preview) {
      var worker = driver.WorkerOf(player);
      var before = driver.WorkerState(player);
      var refusalsBefore = driver.RefusalsBy.Count;
      var releasedBefore = driver.Tally.PartsReleased;
      var partsBefore = before.Tote != EntityRef.None ? driver.ToteState(before.Tote).PartCount : 0;
      var machineBefore = driver.Frame.TryGet<Machine>(before.Target, out var m) ? m : default;

      driver.SetButton(player, DriverButton.Use, true);
      driver.Step();
      driver.SetButton(player, DriverButton.Use, false);

      var after = driver.WorkerState(player);
      Assert.AreEqual(before.Target, after.Target, "standing still keeps the target");
      var what = $"Use preview {preview.Action}/{preview.Refusal}";
      if (preview.Refusal.HasValue) {
        Assert.AreEqual(refusalsBefore + 1, driver.RefusalsBy.Count, what);
        Assert.AreEqual(1, RefusalsOf(driver, worker, preview.Refusal.Value) - CountBefore(driver, refusalsBefore, worker, preview.Refusal.Value), what);
        Assert.AreEqual(releasedBefore, driver.Tally.PartsReleased, what);
        driver.Step();
        return;
      }
      Assert.AreEqual(refusalsBefore, driver.RefusalsBy.Count, what);
      switch (preview.Action) {
        case UseAction.Nothing:
          Assert.AreEqual(releasedBefore, driver.Tally.PartsReleased, what);
          if (driver.Frame.TryGet<Machine>(before.Target, out var idle)) {
            Assert.AreEqual(machineBefore.InRun, idle.InRun, what);
            Assert.AreEqual(machineBefore.SetupProgressTicks, idle.SetupProgressTicks, what);
          }
          break;
        case UseAction.SetUp:
          var setUp = driver.Frame.Get<Machine>(before.Target);
          Assert.IsTrue(setUp.SetupProgressTicks > machineBefore.SetupProgressTicks || setUp.SetUpFor != machineBefore.SetUpFor ||
                        setUp.SetupTowards != machineBefore.SetupTowards, what);
          break;
        case UseAction.StartRun:
          Assert.IsTrue(driver.Frame.Get<Machine>(before.Target).InRun, what);
          break;
        case UseAction.WorkParts:
          var worked = driver.Frame.Get<Machine>(before.Target);
          Assert.IsTrue(worked.Blocked || worked.RunElapsedTicks == (machineBefore.InRun ? machineBefore.RunElapsedTicks : 0) + 1, what);
          Assert.IsTrue(after.IsWorkingParts, what);
          break;
        case UseAction.Throw:
          Assert.IsTrue(after.IsAiming, what);
          Assert.AreEqual(before.Tote, after.Tote, what);
          break;
      }
      driver.Step();
    }

    static int CountBefore(ShiftDriver driver, int count, EntityRef worker, RefusalReason reason) {
      var n = 0;
      for (int i = 0; i < count; i++) {
        if (driver.RefusalsBy[i].Worker == worker && driver.RefusalsBy[i].Reason == reason) {
          n++;
        }
      }
      return n;
    }
  }
}
