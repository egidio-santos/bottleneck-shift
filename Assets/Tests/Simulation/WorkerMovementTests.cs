namespace BottleneckShift.Simulation.Tests {
  using NUnit.Framework;
  using Photon.Deterministic;
  using Quantum;
  using Assert = NUnit.Framework.Assert;

  public unsafe class WorkerMovementTests {
    [Test]
    public void Worker_MovesAtConfiguredSpeedAndFacesItsDirection() {
      using var driver = ShiftDriver.Create();
      var start = driver.PositionOf(driver.WorkerOf(0));

      driver.SetMove(0, FPVector2.Left);
      driver.Step(32);

      var moved = start.X - driver.PositionOf(driver.WorkerOf(0)).X;
      Assert.That(FPMath.Abs(moved - 2) < FP._0_05, $"moved {moved} m in half a second at 4 m/s");
      Assert.AreEqual(FPVector2.Left, driver.WorkerState(0).Facing);
    }

    [Test]
    public void Worker_CannotLeaveTheFloor() {
      using var driver = ShiftDriver.Create();

      driver.SetMove(0, FPVector2.Down);
      driver.Step(5 * ShiftDriver.TicksPerSecond);

      var y = driver.PositionOf(driver.WorkerOf(0)).Y;
      var edge = -driver.Floor.Size.Y / 2 + driver.Worker.Radius;
      Assert.That(y > edge - FP._0_05, $"Worker at y {y}, floor edge allows {edge}");
    }

    [Test]
    public void Worker_IsBlockedByAStation() {
      using var driver = ShiftDriver.Create();
      driver.TeleportTo(0, "Mill");

      driver.SetMove(0, FPVector2.Up);
      driver.Step(2 * ShiftDriver.TicksPerSecond);

      var mill = driver.Frame.Get<Station>(driver.Station("Mill"));
      var millBottom = driver.PositionOf(driver.Station("Mill")).Y - mill.HalfSize.Y;
      var y = driver.PositionOf(driver.WorkerOf(0)).Y;
      Assert.That(y < millBottom - driver.Worker.Radius + FP._0_05, $"Worker at y {y} pushed into the Mill at {millBottom}");
    }

    [Test]
    public void Workers_BlockEachOther() {
      using var driver = ShiftDriver.Create(players: 2);
      var standing = driver.PositionOf(driver.WorkerOf(1));
      var walker = driver.WorkerOf(0);
      driver.Frame.Unsafe.GetPointer<Transform2D>(walker)->Position = standing + new FPVector2(-2, 0);

      driver.SetMove(0, FPVector2.Right);
      driver.Step(2 * ShiftDriver.TicksPerSecond);

      var walkerX = driver.PositionOf(walker).X;
      var standingNow = driver.PositionOf(driver.WorkerOf(1));
      Assert.That(walkerX < standingNow.X - driver.Worker.Radius, $"walker at {walkerX} passed the teammate at {standingNow.X}");
      Assert.That((standingNow - standing).Magnitude < FP._0_10, $"standing teammate was pushed from {standing} to {standingNow}");
    }

    [Test]
    public void Workers_WalkingIntoEachOtherDoNotPass() {
      using var driver = ShiftDriver.Create(players: 2);
      var a = driver.WorkerOf(0);
      var b = driver.WorkerOf(1);
      driver.Frame.Unsafe.GetPointer<Transform2D>(a)->Position = new FPVector2(-2, -2);
      driver.Frame.Unsafe.GetPointer<Transform2D>(b)->Position = new FPVector2(2, -2);

      driver.SetMove(0, FPVector2.Right);
      driver.SetMove(1, FPVector2.Left);
      driver.Step(2 * ShiftDriver.TicksPerSecond);

      Assert.That(driver.PositionOf(a).X < driver.PositionOf(b).X);
      Assert.That(driver.PositionOf(b).X - driver.PositionOf(a).X > driver.Worker.Radius * 2 - FP._0_10);
    }

    [Test]
    public void Dash_CoversMoreGroundThenCoolsDown() {
      using var driver = ShiftDriver.Create();
      var worker = driver.WorkerOf(0);
      driver.Face(0, FPVector2.Right);
      var start = driver.PositionOf(worker);

      driver.Press(0, DriverButton.Dash);
      driver.Step(20);
      var dashed = driver.PositionOf(worker).X - start.X;
      var dashTicks = FPMath.RoundToInt(driver.Worker.DashSeconds * ShiftDriver.TicksPerSecond);
      var expected = driver.Worker.DashSpeed * dashTicks / ShiftDriver.TicksPerSecond;
      Assert.That(FPMath.Abs(dashed - expected) < FP._0_10, $"dashed {dashed} m, expected {expected} m");

      var afterFirst = driver.PositionOf(worker);
      driver.Press(0, DriverButton.Dash);
      driver.Step(5);
      Assert.That((driver.PositionOf(worker) - afterFirst).Magnitude < FP._0_10, "a dash during the cooldown is ignored");
    }

    [Test]
    public void Dash_BeatsWalkingOverAThreeAndAHalfMetreHop() {
      using var walker = ShiftDriver.Create();
      using var dasher = ShiftDriver.Create();
      var hop = FP._3 + FP._0_50;

      int TicksToCover(ShiftDriver driver, bool dash) {
        var worker = driver.WorkerOf(0);
        driver.Face(0, FPVector2.Right);
        var start = driver.PositionOf(worker).X;
        driver.SetMove(0, FPVector2.Right);
        if (dash) {
          driver.SetButton(0, DriverButton.Dash, true);
        }
        var ticks = 0;
        while (driver.PositionOf(worker).X - start < hop && ticks < 5 * ShiftDriver.TicksPerSecond) {
          driver.Step();
          driver.SetButton(0, DriverButton.Dash, false);
          ticks++;
        }
        return ticks;
      }

      var walking = TicksToCover(walker, false);
      var dashing = TicksToCover(dasher, true);
      Assert.That(dashing, Is.LessThan(walking * 0.65f), $"dash and walk took {dashing} ticks, walking {walking} ticks");
    }

    [Test]
    public void Dash_WhileCarrying_TakesTheToteAlong() {
      using var driver = ShiftDriver.Create();
      driver.StartShift();
      driver.ReleaseAt(0, "Flange rack", 1);
      var tote = driver.CarriedTote(0);
      driver.Face(0, FPVector2.Down);
      var start = driver.PositionOf(driver.WorkerOf(0));

      driver.Press(0, DriverButton.Dash);
      driver.Step(20);

      Assert.That(start.Y - driver.PositionOf(driver.WorkerOf(0)).Y > FP._1, "the dash did not move the Worker");
      Assert.AreEqual(TotePlace.Carried, driver.ToteState(tote).Place);
      Assert.AreEqual(tote, driver.WorkerState(0).Tote);
    }

    [Test]
    public void Dash_IntoAStandingTeammate_StopsWithoutShovingThem() {
      using var driver = ShiftDriver.Create(players: 2);
      var standing = driver.PositionOf(driver.WorkerOf(1));
      var dasher = driver.WorkerOf(0);
      driver.Frame.Unsafe.GetPointer<Transform2D>(dasher)->Position = standing + new FPVector2(-1, 0);
      driver.Face(0, FPVector2.Right);

      driver.Press(0, DriverButton.Dash);
      driver.Step(20);

      var standingNow = driver.PositionOf(driver.WorkerOf(1));
      Assert.That(driver.PositionOf(dasher).X < standingNow.X - driver.Worker.Radius, "the dash passed through the teammate");
      Assert.That((standingNow - standing).Magnitude < FP._0_10, $"standing teammate was shoved from {standing} to {standingNow}");
    }

    [Test]
    public void FloorTote_BlocksWorkers_CarriedToteDoesNot() {
      using var driver = ShiftDriver.Create(players: 2);
      driver.StartShift();
      driver.ReleaseAt(0, "Flange rack", 1);
      driver.Face(0, FPVector2.Right);
      var tote = driver.CarriedTote(0);
      driver.Press(0, DriverButton.Carry);
      Assert.AreEqual(TotePlace.Floor, driver.ToteState(tote).Place);
      var totePosition = driver.PositionOf(tote);

      var other = driver.WorkerOf(1);
      driver.Frame.Unsafe.GetPointer<Transform2D>(other)->Position = totePosition + new FPVector2(0, -2);
      driver.SetMove(1, FPVector2.Up);
      driver.Step(ShiftDriver.TicksPerSecond);
      var blockedY = driver.PositionOf(other).Y;
      Assert.That(blockedY < totePosition.Y - FP._0_25, $"Worker at y {blockedY} walked into the floor Tote at {totePosition.Y}");

      driver.SetMove(1, FPVector2.Zero);
      driver.Press(0, DriverButton.Carry);
      Assert.AreEqual(TotePlace.Carried, driver.ToteState(tote).Place);
      driver.Frame.Unsafe.GetPointer<Transform2D>(other)->Position = driver.PositionOf(tote) + new FPVector2(0, -2);
      driver.SetMove(1, FPVector2.Up);
      driver.Step(ShiftDriver.TicksPerSecond / 4);
      Assert.That(driver.PositionOf(other).Y > driver.PositionOf(tote).Y - FP._1 - driver.Worker.Radius);
    }
  }
}
