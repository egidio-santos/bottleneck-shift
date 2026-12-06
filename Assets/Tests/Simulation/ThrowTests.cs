namespace BottleneckShift.Simulation.Tests {
  using System;
  using System.Collections.Generic;
  using NUnit.Framework;
  using Photon.Deterministic;
  using Quantum;
  using Assert = NUnit.Framework.Assert;

  public unsafe class ThrowTests {
    const int Tps = ShiftDriver.TicksPerSecond;
    const int Raw = 0;
    const int Finished = 3;
    const int Flange = 0;
    const int Bracket = 1;

    static FPVector2 At(float x, float y) => new FPVector2(FP.FromFloat_UNSAFE(x), FP.FromFloat_UNSAFE(y));

    static ShiftDriver Running(int players = 1, Action<ShiftConfig, FloorConfig, WorkerConfig> configure = null) {
      var driver = ShiftDriver.Create(players, configure);
      driver.StartShift();
      return driver;
    }

    static ThrowAim AimOf(ShiftDriver driver, int player) => ToteThrows.Aim(driver.Frame, driver.WorkerOf(player));

    [Test]
    public void ATapUnderTheAimTime_ThrowsNothing_HoldingForTheAimTimeThrows() {
      using var driver = Running();
      driver.PlaceAt(0, At(0f, -1.5f), FPVector2.Down);
      var tote = driver.HandTote(0, Flange, 2, Raw);
      Assert.AreEqual(13, driver.AimTicksNeeded, "0.2 s at 64 ticks per second");

      driver.Press(0, DriverButton.Use);
      driver.Hold(0, DriverButton.Use, driver.AimTicksNeeded - 1);

      Assert.AreEqual(tote, driver.CarriedTote(0));
      Assert.IsFalse(driver.WorkerState(0).IsAiming);
      Assert.AreEqual(0, driver.Thrown.Count);

      driver.Throw(0);

      Assert.AreEqual(EntityRef.None, driver.CarriedTote(0));
      Assert.AreEqual(1, driver.Thrown.Count);
      Assert.AreEqual(1, driver.Tally.TotesThrown);
    }

    [Test]
    public void ThrowOntoAFreeMachine_LandsAsIfSetThereWithCarry([Values("Saw", "Mill", "Oven")] string machineName) {
      using var driver = Running();
      var machine = driver.Station(machineName);
      var routeStep = Array.IndexOf(new[] { "Saw", "Mill", "Oven" }, machineName);
      driver.PlaceAt(0, driver.PositionOf(machine) + At(0f, -3.2f), FPVector2.Up);
      var tote = driver.HandTote(0, Flange, 3, routeStep);
      Assert.AreEqual(ThrowOutcome.LandsOnMachine, AimOf(driver, 0).Outcome);

      driver.ThrowAndWait(0);

      var state = driver.MachineState(machineName);
      Assert.AreEqual(tote, state.Tote);
      Assert.IsFalse(state.Blocked);
      Assert.AreEqual(TotePlace.OnMachine, driver.ToteState(tote).Place);
      Assert.AreEqual(machine, driver.ToteState(tote).Holder);
      Assert.AreEqual(driver.PositionOf(machine), driver.PositionOf(tote));
      Assert.AreEqual((tote, machine, false), driver.Landed[0]);
      Assert.AreEqual(0, driver.Broken.Count);

      driver.TeleportTo(0, machineName);
      var use = WorkerActions.PreviewUse(driver.Frame, driver.WorkerOf(0), true);
      Assert.AreEqual(state.HandOperated ? UseAction.WorkParts : UseAction.StartRun, use.Action, "the landed Tote is ready for its Run");
    }

    [Test]
    public void ThrowOntoAMachineThatHoldsATote_Breaks() {
      using var driver = Running();
      driver.LoadDirectly("Saw", Flange, 2, Raw);
      var first = driver.MachineState("Saw").Tote;
      driver.PlaceAt(0, At(-3f, -0.3f), FPVector2.Up);
      driver.HandTote(0, Bracket, 2, Raw);
      Assert.AreEqual(ThrowOutcome.Breaks, AimOf(driver, 0).Outcome);
      Assert.AreEqual(driver.Station("Saw"), AimOf(driver, 0).Target);

      driver.ThrowAndWait(0);

      Assert.AreEqual(1, driver.Broken.Count);
      Assert.AreEqual(driver.Station("Saw"), driver.Broken[0].Struck);
      Assert.AreEqual(first, driver.MachineState("Saw").Tote, "the Tote already on the Saw stays");
      Assert.AreEqual(2 * driver.RawCost(Bracket), driver.Money.BreakageCents);
    }

    [Test]
    public void FinishedToteThrownOntoTheDock_ShipsAndFillsTheOrder() {
      using var driver = Running();
      var order = driver.OrderState(0);
      Assert.AreEqual(Flange, order.PartType);
      driver.PlaceAt(0, driver.StandingPointAt("Oven"), driver.DirectionFrom(driver.StandingPointAt("Oven"), "Shipping dock"));
      var tote = driver.HandTote(0, Flange, order.Quantity, Finished);
      Assert.AreEqual(ThrowOutcome.Ships, AimOf(driver, 0).Outcome);

      driver.ThrowAndWait(0);

      Assert.IsFalse(driver.Frame.Exists(tote));
      Assert.AreEqual((tote, driver.Station("Shipping dock"), true), driver.Landed[0]);
      Assert.AreEqual(order.Quantity, driver.Tally.PartsShipped);
      Assert.AreEqual(OrderStatus.Paid, driver.OrderState(0).Status);
      Assert.AreEqual(1, driver.OrdersPaid.Count);
    }

    [Test]
    public void UnfinishedToteThrownOntoTheDock_Breaks() {
      using var driver = Running();
      driver.PlaceAt(0, driver.StandingPointAt("Oven"), driver.DirectionFrom(driver.StandingPointAt("Oven"), "Shipping dock"));
      driver.HandTote(0, Flange, 2, 2);
      Assert.AreEqual(ThrowOutcome.Breaks, AimOf(driver, 0).Outcome);

      driver.ThrowAndWait(0);

      Assert.AreEqual(driver.Station("Shipping dock"), driver.Broken[0].Struck);
      Assert.AreEqual(0, driver.Tally.PartsShipped);
      Assert.AreEqual(OrderStatus.Open, driver.OrderState(0).Status);
    }

    [Test]
    public void AFreeHandedWorker_CatchesTheTote_FacingTheThrowerOrNot([Values(true, false)] bool facingTheThrower) {
      using var driver = Running(2);
      driver.PlaceAt(1, At(1f, -1.5f), facingTheThrower ? FPVector2.Left : FPVector2.Right);
      driver.PlaceAt(0, At(-2f, -1.5f), FPVector2.Right);
      var tote = driver.HandTote(0, Flange, 2, Raw);
      Assert.AreEqual(ThrowOutcome.Caught, AimOf(driver, 0).Outcome);

      driver.ThrowAndWait(0);

      Assert.AreEqual(tote, driver.CarriedTote(1));
      Assert.AreEqual(TotePlace.Carried, driver.ToteState(tote).Place);
      Assert.AreEqual((tote, driver.WorkerOf(1), driver.WorkerOf(0)), driver.Caught[0]);
      Assert.AreEqual(0, driver.Broken.Count);
      Assert.AreEqual(0, driver.Money.BreakageCents);
    }

    [Test]
    public void AWorkerCarryingATote_DoesNotCatch_TheToteFliesOverAndBreaksOnTheFloor() {
      using var driver = Running(2);
      driver.PlaceAt(1, At(0f, -0.5f), FPVector2.Up);
      var theirs = driver.HandTote(1, Bracket, 1, Raw);
      driver.PlaceAt(0, At(-2f, -0.5f), FPVector2.Right);
      driver.HandTote(0, Flange, 2, Raw);

      driver.ThrowAndWait(0);

      Assert.AreEqual(theirs, driver.CarriedTote(1));
      Assert.AreEqual(0, driver.Caught.Count);
      Assert.AreEqual(EntityRef.None, driver.Broken[0].Struck);
      Assert.That(driver.Broken[0].Position.X > FP._2, $"it flew past the Worker, broke at {driver.Broken[0].Position}");
    }

    [Test]
    public void AThrowAtOpenFloor_Breaks_AtTheEndOfItsRange() {
      using var driver = Running();
      driver.PlaceAt(0, At(2f, -1.5f), FPVector2.Left);
      driver.HandTote(0, Flange, 2, Raw);
      Assert.AreEqual(EntityRef.None, AimOf(driver, 0).Target);

      driver.ThrowAndWait(0);

      Assert.AreEqual(EntityRef.None, driver.Broken[0].Struck);
      Assert.That(FPMath.Abs(driver.Broken[0].Position.X - (FP._2 - driver.Worker.ThrowRange)) < FP.EN2, $"broke at {driver.Broken[0].Position}");
    }

    [Test]
    public void AThrowAtAWall_BreaksAtTheWall() {
      using var driver = Running();
      driver.PlaceAt(0, At(0f, -2.5f), FPVector2.Down);
      driver.HandTote(0, Flange, 2, Raw);

      driver.ThrowAndWait(0);

      var wallY = -(driver.Floor.Size.Y / 2) + driver.Floor.ToteSize / 2;
      Assert.AreEqual(EntityRef.None, driver.Broken[0].Struck);
      Assert.That(FPMath.Abs(driver.Broken[0].Position.Y - wallY) < FP.EN2, $"broke at {driver.Broken[0].Position}");
    }

    [Test]
    public void AThrowAtARack_Breaks() {
      using var driver = Running();
      driver.PlaceAt(0, At(-3.5f, -0.8f), FPVector2.Left);
      driver.HandTote(0, Flange, 2, Raw);

      driver.ThrowAndWait(0);

      Assert.AreEqual(driver.Station("Bracket rack"), driver.Broken[0].Struck);
    }

    [Test]
    public void ACatcherWhoWalksOffDuringTheFlight_LetsItBreak() {
      using var driver = Running(2);
      driver.PlaceAt(1, At(1f, -1.5f), FPVector2.Left);
      driver.PlaceAt(0, At(-2f, -1.5f), FPVector2.Right);
      driver.HandTote(0, Flange, 2, Raw);
      Assert.AreEqual(driver.WorkerOf(1), AimOf(driver, 0).Target);

      driver.Throw(0);
      driver.SetMove(1, FPVector2.Down);
      driver.WaitUntil(() => !driver.AnyToteFlying(), 2 * Tps, "the Tote comes down");

      Assert.AreEqual(EntityRef.None, driver.CarriedTote(1));
      Assert.AreEqual(0, driver.Caught.Count);
      Assert.AreEqual(1, driver.Broken.Count);
    }

    [Test]
    public void AFreeHandedWorkerWhoStepsIntoTheLine_CatchesIt() {
      using var driver = Running(2);
      driver.PlaceAt(1, At(1f, 1.1f), FPVector2.Down);
      driver.PlaceAt(0, At(-2f, -0.5f), FPVector2.Right);
      var tote = driver.HandTote(0, Flange, 2, Raw);
      Assert.AreEqual(ThrowOutcome.Breaks, AimOf(driver, 0).Outcome, "nobody is in the line when the throw leaves");

      driver.Throw(0);
      driver.SetMove(1, FPVector2.Down);
      driver.WaitUntil(() => !driver.AnyToteFlying(), 2 * Tps, "the Tote comes down");

      Assert.AreEqual(tote, driver.CarriedTote(1));
      Assert.AreEqual(0, driver.Broken.Count);
    }

    [Test]
    public void AimAssist_SnapsToAFreeMachineInsideTheCone() {
      using var driver = Running();
      driver.PlaceAtStation(0, "Saw", FPVector2.Right);
      driver.HandTote(0, Flange, 2, 1);

      var aim = AimOf(driver, 0);

      Assert.AreEqual(driver.Station("Mill"), aim.Target, "the Mill is 17 degrees off the facing");
      Assert.AreEqual(driver.PositionOf(driver.Station("Mill")), aim.Landing);
      driver.ThrowAndWait(0);
      Assert.AreNotEqual(EntityRef.None, driver.MachineState("Mill").Tote);
    }

    [Test]
    public void AimAssist_IgnoresAFreeMachineOutsideTheCone() {
      using var driver = Running();
      var millDirection = driver.PositionOf(driver.Station("Mill")) - driver.StandingPointAt("Saw");
      var awayFromMill = FPVector2.Rotate(millDirection.Normalized, -(driver.Worker.ThrowAssistConeDegrees + 10) * FP.Deg2Rad);
      driver.PlaceAtStation(0, "Saw", awayFromMill);
      driver.HandTote(0, Flange, 2, 1);

      var aim = AimOf(driver, 0);

      Assert.AreEqual(EntityRef.None, aim.Target);
      Assert.AreEqual(ThrowOutcome.Breaks, aim.Outcome);
    }

    [Test]
    public void AimAssist_IgnoresAFreeMachineOutOfRange() {
      using var driver = Running();
      var from = driver.StandingPointAt("Bracket rack");
      var toMill = driver.PositionOf(driver.Station("Mill")) - from;
      Assert.That(toMill.Magnitude > driver.Worker.ThrowRange, "the Mill is out of range from the Bracket rack");
      driver.PlaceAt(0, from, toMill);
      driver.HandTote(0, Bracket, 2, 1);

      var aim = AimOf(driver, 0);

      Assert.AreEqual(EntityRef.None, aim.Target);
      Assert.AreEqual(ThrowOutcome.Breaks, aim.Outcome);
    }

    [Test]
    public void AMachineAwaitingAThrownTote_IsNoLongerASafeTarget() {
      using var driver = Running(2);
      driver.PlaceAtStation(0, "Saw", FPVector2.Right);
      driver.HandTote(0, Flange, 2, 1);
      driver.PlaceAt(1, At(0.4f, -0.5f), FPVector2.Up);
      driver.HandTote(1, Bracket, 2, 1);
      Assert.AreEqual(ThrowOutcome.LandsOnMachine, AimOf(driver, 1).Outcome);

      driver.Throw(0);

      Assert.IsTrue(driver.AnyToteFlying());
      Assert.AreEqual(ThrowOutcome.Breaks, AimOf(driver, 1).Outcome);
    }

    static readonly FPVector2[] KeyboardDirections = {
      FPVector2.Right, new FPVector2(1, 1).Normalized, FPVector2.Up, new FPVector2(-1, 1).Normalized,
      FPVector2.Left, new FPVector2(-1, -1).Normalized, FPVector2.Down, new FPVector2(1, -1).Normalized,
    };

    [Test]
    public void AimAssist_FromEachStandingSpot_TheKeyboardDirectionNearestTheNextStopReachesIt(
      [Values("Flange rack>Saw", "Bracket rack>Saw", "Saw>Mill", "Mill>Oven", "Oven>Shipping dock")] string hop) {
      using var driver = Running();
      var names = hop.Split('>');
      var from = driver.StandingPointAt(names[0]);
      var to = driver.Station(names[1]);
      var toTarget = (driver.PositionOf(to) - from).Normalized;
      var nearest = KeyboardDirections[0];
      foreach (var direction in KeyboardDirections) {
        if (FPVector2.Dot(direction, toTarget) > FPVector2.Dot(nearest, toTarget)) {
          nearest = direction;
        }
      }
      driver.PlaceAt(0, from, nearest);
      driver.HandTote(0, Flange, 2, names[1] == "Shipping dock" ? Finished : Raw);

      var aim = AimOf(driver, 0);

      Assert.AreEqual(to, aim.Target, $"facing {nearest} from {from}");
      Assert.IsTrue(aim.IsSafe);
    }

    [Test]
    public void Breakage_IsItsOwnLedgerFigure_AndTheLinesStillAddUpToNetProfit() {
      using var driver = Running(configure: (shift, floor, worker) => shift.ShiftLengthSeconds = 20);
      driver.PlaceAt(0, At(2f, -1.5f), FPVector2.Left);
      driver.HandTote(0, Bracket, 3, Raw);
      driver.ThrowAndWait(0);
      driver.HandTote(0, Flange, 2, Raw);
      driver.Press(0, DriverButton.Carry);

      driver.RunToEnd();

      var money = driver.Money;
      Assert.AreEqual(3 * driver.RawCost(Bracket), money.BreakageCents);
      Assert.AreEqual(3 * driver.RawCost(Bracket), driver.Broken[0].LostCents);
      Assert.AreEqual(2 * driver.RawCost(Flange), money.WriteOffCents, "only the Tote left on the floor is written off");
      Assert.AreEqual(3, driver.Tally.PartsBroken);
      Assert.AreEqual(1, driver.Tally.TotesBroken);
      Assert.AreEqual(money.ThroughputCents - money.WageCents - money.PowerCents - money.CarryingCostCents - money.WriteOffCents - money.BreakageCents,
        money.NetProfitCents);
      Assert.AreEqual(money.SalesCents - money.RawMaterialReleasedCents - money.OperatingExpenseCents, money.NetProfitCents, "Net profit is still the cash balance");
    }

    [Test]
    public void AfterABreak_ThePartsLeaveInventory_AndStopDrawingCarryingCost() {
      using var driver = Running();
      driver.PlaceAt(0, At(2f, -1.5f), FPVector2.Left);
      driver.HandTote(0, Flange, 3, Raw);
      Assert.AreEqual(3, driver.Tally.PartsInInventory);

      driver.ThrowAndWait(0);
      var partTicks = driver.Money.InventoryPartTicks;
      var carrying = driver.Money.CarryingCostCents;
      driver.Step(10 * Tps);

      Assert.AreEqual(0, driver.Tally.PartsInInventory);
      Assert.AreEqual(0, driver.Tally.PartsInTotes);
      Assert.AreEqual(partTicks, driver.Money.InventoryPartTicks);
      Assert.AreEqual(carrying, driver.Money.CarryingCostCents);
    }

    [Test]
    public void WithAToteAndNoStationForUse_UseAimsAThrow_AndCarryCancelsIt() {
      using var driver = Running();
      driver.PlaceAt(0, At(0f, -1.5f), FPVector2.Down);
      var tote = driver.HandTote(0, Flange, 2, Raw);
      var worker = driver.WorkerOf(0);
      Assert.AreEqual(UseAction.Throw, WorkerActions.PreviewUse(driver.Frame, worker, true).Action);
      Assert.AreEqual(UseAction.Nothing, WorkerActions.PreviewUse(driver.Frame, worker, false).Action);

      driver.SetButton(0, DriverButton.Use, true);
      driver.Step(5);
      Assert.IsTrue(driver.WorkerState(0).IsAiming);
      Assert.AreEqual(UseAction.Throw, WorkerActions.PreviewUse(driver.Frame, worker, false).Action);
      Assert.AreEqual(CarryAction.CancelThrow, WorkerActions.PreviewCarry(driver.Frame, worker).Action);

      driver.Press(0, DriverButton.Carry);
      Assert.IsFalse(driver.WorkerState(0).IsAiming);
      driver.Step(2 * driver.AimTicksNeeded);
      driver.SetButton(0, DriverButton.Use, false);
      driver.Step();

      Assert.AreEqual(tote, driver.CarriedTote(0));
      Assert.AreEqual(0, driver.Thrown.Count);
    }

    [Test]
    public void WhileAiming_TheWorkerTurnsButDoesNotWalk() {
      using var driver = Running();
      var start = At(0f, -1.5f);
      driver.PlaceAt(0, start, FPVector2.Down);
      driver.HandTote(0, Flange, 2, Raw);

      driver.SetButton(0, DriverButton.Use, true);
      driver.Step();
      driver.SetMove(0, FPVector2.Left);
      driver.Step(20);

      Assert.That((driver.PositionOf(driver.WorkerOf(0)) - start).Magnitude < FP.EN2, "stood still");
      Assert.AreEqual(FPVector2.Left, driver.WorkerState(0).Facing);
      driver.SetMove(0, FPVector2.Zero);
      driver.SetButton(0, DriverButton.Use, false);
      driver.Step();
      driver.WaitUntil(() => !driver.AnyToteFlying(), 2 * Tps, "the Tote comes down");
      Assert.That(driver.Broken[0].Position.X < FP._0, "thrown to the left");
    }

    [Test]
    public void UseAtAMachine_WorksTheRun_WhileCarryingATote() {
      using var driver = Running();
      driver.HandTote(0, Bracket, 1, Raw);

      driver.LoadDirectly("Saw", Flange, 3, Raw);
      driver.TeleportTo(0, "Saw");
      var carried = driver.CarriedTote(0);
      driver.Hold(0, DriverButton.Use, 30);

      Assert.AreEqual(30, driver.MachineState("Saw").RunElapsedTicks);
      Assert.AreEqual(carried, driver.CarriedTote(0));
      Assert.AreEqual(0, driver.Thrown.Count);
    }

    [Test]
    public void TheAim_PredictsWhatTheThrowDoes_OverRandomThrows() {
      using var driver = Running(2, (shift, floor, worker) => shift.ShiftLengthSeconds = 3600);
      var random = new Random(11);
      var seen = new HashSet<ThrowOutcome>();
      var machines = new[] { "Saw", "Mill", "Oven" };

      for (int i = 0; i < 250; i++) {
        ClearFloor(driver);
        foreach (var name in machines) {
          if (random.Next(2) == 0) {
            driver.LoadDirectly(name, Flange, 1, Raw);
          }
        }
        driver.PlaceAt(1, RandomOpenSpot(driver, random, new FPVector2(100, 100)), FPVector2.Up);
        if (random.Next(2) == 0) {
          driver.HandTote(1, Bracket, 1, Raw);
        }
        driver.PlaceAt(0, RandomOpenSpot(driver, random, driver.PositionOf(driver.WorkerOf(1))), RandomDirection(random));
        var tote = driver.HandTote(0, Flange, random.Next(1, 7), random.Next(4));
        var aim = AimOf(driver, 0);
        seen.Add(aim.Outcome);
        var landed = driver.Landed.Count;
        var caught = driver.Caught.Count;
        var broken = driver.Broken.Count;

        driver.ThrowAndWait(0);

        var what = $"throw {i}: aim said {aim.Outcome} at {aim.Target}";
        switch (aim.Outcome) {
          case ThrowOutcome.LandsOnMachine:
            Assert.AreEqual((tote, aim.Target, false), driver.Landed[landed], what);
            break;
          case ThrowOutcome.Ships:
            Assert.AreEqual((tote, aim.Target, true), driver.Landed[landed], what);
            break;
          case ThrowOutcome.LandsOnShelf:
            Assert.AreEqual((tote, aim.Target, false), driver.Landed[landed], what);
            Assert.AreEqual(tote, driver.Frame.Get<Shelf>(aim.Target).Tote, what);
            break;
          case ThrowOutcome.Caught:
            Assert.AreEqual(caught + 1, driver.Caught.Count, what);
            Assert.AreEqual(aim.Target, driver.Caught[caught].Worker, what);
            break;
          default:
            Assert.AreEqual(broken + 1, driver.Broken.Count, what);
            Assert.AreEqual(aim.Target, driver.Broken[broken].Struck, what);
            break;
        }
      }

      foreach (ThrowOutcome outcome in Enum.GetValues(typeof(ThrowOutcome))) {
        Assert.IsTrue(seen.Contains(outcome), $"random throws covered {outcome}");
      }
    }

    static void ClearFloor(ShiftDriver driver) {
      var totes = new List<EntityRef>();
      foreach (var pair in driver.Frame.GetComponentIterator<Tote>()) {
        totes.Add(pair.Entity);
      }
      foreach (var tote in totes) {
        driver.Frame.Destroy(tote);
      }
      foreach (var pair in driver.Frame.GetComponentIterator<Machine>()) {
        var machine = driver.Frame.Unsafe.GetPointer<Machine>(pair.Entity);
        machine->Tote = EntityRef.None;
        machine->Blocked = false;
        machine->InRun = false;
      }
      foreach (var pair in driver.Frame.GetComponentIterator<Shelf>()) {
        driver.Frame.Unsafe.GetPointer<Shelf>(pair.Entity)->Tote = EntityRef.None;
      }
      for (int player = 0; player < 2; player++) {
        driver.Frame.Unsafe.GetPointer<Worker>(driver.WorkerOf(player))->Tote = EntityRef.None;
      }
      driver.Step();
    }

    static FPVector2 RandomOpenSpot(ShiftDriver driver, Random random, FPVector2 awayFrom) {
      var half = driver.Floor.Size / 2 - new FPVector2(1, 1);
      for (int attempt = 0; attempt < 100; attempt++) {
        var spot = new FPVector2(FP.FromFloat_UNSAFE((float)(random.NextDouble() * 2 - 1)) * half.X,
          FP.FromFloat_UNSAFE((float)(random.NextDouble() * 2 - 1)) * half.Y);
        if (IsClearOfStations(driver, spot) && (spot - awayFrom).Magnitude > 1) {
          return spot;
        }
      }
      return new FPVector2(0, -2);
    }

    static bool IsClearOfStations(ShiftDriver driver, FPVector2 spot) {
      foreach (var pair in driver.Frame.GetComponentIterator<Station>()) {
        var center = driver.PositionOf(pair.Entity);
        var reach = pair.Component.HalfSize + new FPVector2(1, 1);
        if (FPMath.Abs(spot.X - center.X) < reach.X && FPMath.Abs(spot.Y - center.Y) < reach.Y) {
          return false;
        }
      }
      return true;
    }

    static FPVector2 RandomDirection(Random random) {
      if (random.Next(2) == 0) {
        return KeyboardDirections[random.Next(KeyboardDirections.Length)];
      }
      var radians = FP.FromFloat_UNSAFE((float)(random.NextDouble() * Math.PI * 2));
      return new FPVector2(FPMath.Cos(radians), FPMath.Sin(radians));
    }
  }
}
