namespace BottleneckShift.Simulation.Tests {
  using System.Linq;
  using NUnit.Framework;
  using Photon.Deterministic;
  using Quantum;
  using Assert = NUnit.Framework.Assert;

  public unsafe class ShelfTests {
    const int Tps = ShiftDriver.TicksPerSecond;
    const long TicksPerMinute = 60L * Tps;
    const int Flange = 0;
    const int Bracket = 1;
    const int Raw = 0;
    const int Finished = 3;
    static readonly string[] ShelfNames = { "Shelf 1", "Shelf 2", "Shelf 3" };

    static FPVector2 At(float x, float y) => new FPVector2(FP.FromFloat_UNSAFE(x), FP.FromFloat_UNSAFE(y));

    static ShiftDriver Running(int players = 1, System.Action<ShiftConfig, FloorConfig, WorkerConfig> configure = null) {
      var driver = ShiftDriver.Create(players, configure);
      driver.StartShift();
      return driver;
    }

    static ThrowAim AimOf(ShiftDriver driver, int player) => ToteThrows.Aim(driver.Frame, driver.WorkerOf(player));

    [Test]
    public void Carry_AtAFreeShelf_SetsTheCarriedToteOnIt() {
      using var driver = Running();
      driver.TeleportTo(0, "Shelf 2");
      var tote = driver.HandTote(0, Flange, 3, 1);

      driver.Press(0, DriverButton.Carry);

      var shelf = driver.Station("Shelf 2");
      Assert.AreEqual(EntityRef.None, driver.CarriedTote(0));
      Assert.AreEqual(tote, driver.ShelfState("Shelf 2").Tote);
      Assert.AreEqual(TotePlace.OnShelf, driver.ToteState(tote).Place);
      Assert.AreEqual(shelf, driver.ToteState(tote).Holder);
      Assert.AreEqual(driver.PositionOf(shelf), driver.PositionOf(tote));
      Assert.AreEqual(0, driver.Refusals.Count);
    }

    [Test]
    public void Carry_AtAShelfHoldingATote_WithEmptyHands_TakesIt() {
      using var driver = Running();
      driver.TeleportTo(0, "Shelf 1");
      var tote = driver.HandTote(0, Bracket, 2, Raw);
      driver.Press(0, DriverButton.Carry);

      driver.Press(0, DriverButton.Carry);

      Assert.AreEqual(tote, driver.CarriedTote(0));
      Assert.AreEqual(TotePlace.Carried, driver.ToteState(tote).Place);
      Assert.AreEqual(EntityRef.None, driver.ShelfState("Shelf 1").Tote);
    }

    [Test]
    public void Carry_AtAShelfHoldingATote_WhileCarryingAnyOtherTote_SwapsThem() {
      using var driver = Running();
      driver.TeleportTo(0, "Shelf 3");
      var shelved = driver.HandTote(0, Flange, 2, Raw);
      driver.Press(0, DriverButton.Carry);
      var brought = driver.HandTote(0, Bracket, 5, Finished);

      driver.Press(0, DriverButton.Carry);

      Assert.AreEqual(shelved, driver.CarriedTote(0));
      Assert.AreEqual(TotePlace.Carried, driver.ToteState(shelved).Place);
      Assert.AreEqual(brought, driver.ShelfState("Shelf 3").Tote);
      Assert.AreEqual(TotePlace.OnShelf, driver.ToteState(brought).Place);
      Assert.AreEqual(0, driver.Refusals.Count, "a Shelf takes any Tote");
    }

    [Test]
    public void Carry_AtAFreeShelf_WithEmptyHands_DoesNothing() {
      using var driver = Running();
      driver.TeleportTo(0, "Shelf 2");

      driver.Press(0, DriverButton.Carry);
      driver.Hold(0, DriverButton.Use, 30);

      Assert.AreEqual(EntityRef.None, driver.CarriedTote(0));
      Assert.AreEqual(0, driver.Refusals.Count);
      Assert.AreEqual(0, driver.Tally.PartsReleased);
    }

    [Test]
    public void AShelvedTote_IsInventory_PaysCarryingCostEverySecond() {
      using var driver = Running();
      driver.TeleportTo(0, "Shelf 2");
      driver.HandTote(0, Flange, 3, Raw);
      driver.Press(0, DriverButton.Carry);
      var partTicksBefore = driver.Money.InventoryPartTicks;

      driver.Step(10 * Tps);

      Assert.AreEqual(3, driver.Tally.PartsInInventory);
      Assert.AreEqual(3 * 10 * Tps, driver.Money.InventoryPartTicks - partTicksBefore);
      Assert.AreEqual(driver.Money.InventoryPartTicks * driver.Shift.CarryingCostCentsPerPartMinute / TicksPerMinute, driver.Money.CarryingCostCents);
    }

    [Test]
    public void AToteLeftOnAShelfAtTheEnd_IsWrittenOff() {
      using var driver = Running(configure: (shift, floor, worker) => shift.ShiftLengthSeconds = 30);
      driver.TeleportTo(0, "Shelf 1");
      driver.HandTote(0, Bracket, 4, 2);
      driver.Press(0, DriverButton.Carry);

      driver.RunToEnd();

      var money = driver.Money;
      Assert.AreEqual(4 * driver.RawCost(Bracket), money.WriteOffCents);
      Assert.AreEqual(4, driver.Tally.PartsInTotes);
      Assert.AreEqual(4, driver.Tally.PartsInInventory);
      Assert.AreEqual(-(money.OperatingExpenseCents + money.WriteOffCents), money.NetProfitCents);
    }

    [Test]
    public void ThrowOntoAFreeShelf_LandsOnIt() {
      using var driver = Running();
      var shelf = driver.Station("Shelf 2");
      driver.PlaceAt(0, driver.PositionOf(shelf) + At(0f, 1.5f), FPVector2.Down);
      var tote = driver.HandTote(0, Flange, 2, 1);
      var aim = AimOf(driver, 0);
      Assert.AreEqual(ThrowOutcome.LandsOnShelf, aim.Outcome);
      Assert.AreEqual(shelf, aim.Target);

      driver.ThrowAndWait(0);

      Assert.AreEqual(tote, driver.ShelfState("Shelf 2").Tote);
      Assert.AreEqual(TotePlace.OnShelf, driver.ToteState(tote).Place);
      Assert.AreEqual(driver.PositionOf(shelf), driver.PositionOf(tote));
      Assert.AreEqual((tote, shelf, false), driver.Landed[0]);
      Assert.AreEqual(0, driver.Broken.Count);
      Assert.AreEqual(0, driver.Money.BreakageCents);
    }

    [Test]
    public void ThrowOntoAShelfThatHoldsATote_Breaks() {
      using var driver = Running();
      driver.TeleportTo(0, "Shelf 2");
      var first = driver.HandTote(0, Bracket, 1, Raw);
      driver.Press(0, DriverButton.Carry);
      var shelf = driver.Station("Shelf 2");
      driver.PlaceAt(0, driver.PositionOf(shelf) + At(0f, 1.5f), FPVector2.Down);
      driver.HandTote(0, Flange, 3, Raw);
      var aim = AimOf(driver, 0);
      Assert.AreEqual(ThrowOutcome.Breaks, aim.Outcome);
      Assert.AreEqual(shelf, aim.Target);

      driver.ThrowAndWait(0);

      Assert.AreEqual(1, driver.Broken.Count);
      Assert.AreEqual(shelf, driver.Broken[0].Struck);
      Assert.AreEqual(first, driver.ShelfState("Shelf 2").Tote, "the Tote already on the Shelf stays");
      Assert.AreEqual(3 * driver.RawCost(Flange), driver.Money.BreakageCents);
    }

    static System.Action<ShiftConfig, FloorConfig, WorkerConfig> ShelvesAt(params (string Name, float X, float Y)[] moves) => (shift, floor, worker) => {
      foreach (var move in moves) {
        floor.Stations.First(s => s.Name == move.Name).Position = At(move.X, move.Y);
      }
    };

    [Test]
    public void AimAssist_WithShelvesBesideTheLineToTheOven_PicksTheOvenInTheCone() {
      using var driver = Running(configure: ShelvesAt(("Shelf 2", 2.15f, -0.5f), ("Shelf 3", 3.05f, -0.5f)));
      driver.PlaceAt(0, At(2.6f, -2f), FPVector2.Up);
      driver.HandTote(0, Flange, 2, 2);

      var aim = AimOf(driver, 0);

      Assert.AreEqual(driver.Station("Oven"), aim.Target, "the Oven in the cone wins over the free Shelves closer to the line");
      Assert.AreEqual(ThrowOutcome.LandsOnMachine, aim.Outcome);
    }

    [Test]
    public void AimAssist_WithAShelfInTheConeAndTheOvenOnTheLine_PicksTheOven() {
      using var driver = Running(configure: ShelvesAt(("Shelf 3", 3.4f, -0.5f)));
      var oven = driver.PositionOf(driver.Station("Oven"));
      driver.PlaceAt(0, new FPVector2(oven.X, -FP._2), FPVector2.Up);
      driver.HandTote(0, Flange, 2, 2);

      Assert.AreEqual(driver.Station("Oven"), AimOf(driver, 0).Target);
    }

    [Test]
    public void AimAssist_WithNothingElseInTheCone_HelpsOntoAFreeShelf() {
      using var driver = Running();
      driver.PlaceAt(0, At(0.3f, -2.4f), FPVector2.Right);
      driver.HandTote(0, Flange, 2, Raw);

      var aim = AimOf(driver, 0);

      Assert.AreEqual(driver.Station("Shelf 3"), aim.Target, "the free Shelf closest to the line, which passes above the row");
      Assert.AreEqual(ThrowOutcome.LandsOnShelf, aim.Outcome);
    }

    [Test]
    public void FirstFloor_HasThreeShelvesSideBySide_ClearOfEveryOtherStation() {
      using var driver = Running();
      var floor = driver.Floor;
      var shelves = floor.Stations.Where(s => s.Kind == StationKind.Shelf).ToArray();
      Assert.AreEqual(ShelfNames, shelves.Select(s => s.Name).ToArray());
      Assert.That(shelves.All(s => s.Position.Y == shelves[0].Position.Y), "side by side in one row");
      var passable = 2 * driver.Worker.Radius + FP._0_10;
      foreach (var shelf in shelves) {
        foreach (var other in floor.Stations.Where(s => s.Kind != StationKind.Shelf)) {
          var gap = FPMath.Max(FPMath.Abs(shelf.Position.X - other.Position.X) - (shelf.Size.X + other.Size.X) / 2,
            FPMath.Abs(shelf.Position.Y - other.Position.Y) - (shelf.Size.Y + other.Size.Y) / 2);
          Assert.That(gap >= passable, $"{shelf.Name} leaves a Worker room to pass {other.Name}, gap {gap}");
        }
      }
    }
  }
}
