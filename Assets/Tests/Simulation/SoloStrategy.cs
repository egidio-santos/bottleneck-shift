namespace BottleneckShift.Simulation.Tests {
  using System.Collections.Generic;
  using System.Linq;
  using Photon.Deterministic;
  using Quantum;

  public sealed unsafe class SoloStrategy {
    const int Player = 0;

    public int MaxTotesOnFloor = int.MaxValue;
    public bool BatchesAtToteLimitOnly;
    public bool KeepReleasingWhenOrdersAreCovered;
    public int StopReleasingSecondsBeforeEnd;

    readonly ShiftDriver _driver;
    readonly string[] _machines;
    readonly string[] _racks;
    readonly int[] _released = new int[Constants.MaxPartTypes];
    readonly FPVector2[] _floorSpots;
    readonly EntityRef[] _floorTotes;

    public SoloStrategy(ShiftDriver driver) {
      _driver = driver;
      _machines = driver.Floor.Stations.Where(s => s.Kind == StationKind.Machine).Select(s => s.Name).ToArray();
      _racks = new string[driver.Shift.PartTypes.Length];
      foreach (var rack in driver.Floor.Stations.Where(s => s.Kind == StationKind.Rack)) {
        _racks[rack.PartType] = rack.Name;
      }
      _floorSpots = Enumerable.Range(-5, 11).Select(x => new FPVector2(x, -FP._2 - FP._0_50)).ToArray();
      _floorTotes = new EntityRef[_floorSpots.Length];
    }

    public static SoloStrategy Paced(ShiftDriver driver) => new SoloStrategy(driver) {
      MaxTotesOnFloor = 3,
      StopReleasingSecondsBeforeEnd = 100,
    };

    public static SoloStrategy KeepEveryMachineBusy(ShiftDriver driver) => new SoloStrategy(driver) {
      BatchesAtToteLimitOnly = true,
      KeepReleasingWhenOrdersAreCovered = true,
    };

    public void PlayShift() {
      _driver.StopAtShiftEnd = true;
      if (_driver.Phase == ShiftPhase.Lobby) {
        _driver.StartShift();
      }
      while (_driver.Phase == ShiftPhase.Running) {
        if (!Act()) {
          _driver.Step(ShiftDriver.TicksPerSecond / 4);
        }
      }
    }

    bool Act() {
      var carried = _driver.CarriedTote(Player);
      if (carried != EntityRef.None) {
        ActOnCarried(carried);
        return true;
      }
      for (int step = _machines.Length - 1; step >= 0; step--) {
        var machine = _driver.MachineState(_machines[step]);
        if (machine.Blocked) {
          _driver.WalkTo(Player, _machines[step]);
          _driver.Press(Player, DriverButton.Carry);
          return true;
        }
        if (machine.Tote == EntityRef.None) {
          var ready = OldestFloorToteAtStep(step);
          if (ready >= 0) {
            FetchFromFloor(ready);
            return true;
          }
        }
      }
      if (_driver.MachineState(_machines[0]).Tote == EntityRef.None && TryRelease()) {
        return true;
      }
      return false;
    }

    void ActOnCarried(EntityRef carried) {
      var tote = _driver.ToteState(carried);
      var route = _driver.Shift.PartTypes[tote.PartType].Route;
      if (tote.RouteStepsDone >= route.Length) {
        _driver.ShipAtDock(Player);
        return;
      }
      var next = _machines[route[tote.RouteStepsDone]];
      if (_driver.MachineState(next).Tote == EntityRef.None) {
        _driver.PutOnMachine(Player, next);
        _driver.SetUpAndRun(Player, next);
        return;
      }
      SetDownOnFloor(carried);
    }

    bool TryRelease() {
      if (_driver.Frame.ComponentCount<Tote>() >= MaxTotesOnFloor) {
        return false;
      }
      var ticksLeft = _driver.Frame.Global->ShiftLengthTicks - _driver.ClockTicks;
      if (ticksLeft < StopReleasingSecondsBeforeEnd * ShiftDriver.TicksPerSecond) {
        return false;
      }
      if (!NextRelease(out var partType, out var parts)) {
        return false;
      }
      _driver.ReleaseAt(Player, _racks[partType], parts);
      _released[partType] += parts;
      return true;
    }

    bool NextRelease(out int partType, out int parts) {
      var limit = _driver.Shift.ToteLimit;
      var uncovered = (int[])_released.Clone();
      var orders = new List<Order>();
      foreach (var pair in _driver.Frame.GetComponentIterator<Order>()) {
        orders.Add(pair.Component);
      }
      foreach (var order in orders.OrderBy(o => o.ScheduleIndex)) {
        uncovered[order.PartType] -= order.Quantity;
        if (uncovered[order.PartType] < 0) {
          partType = order.PartType;
          parts = BatchesAtToteLimitOnly ? limit : System.Math.Min(limit, -uncovered[order.PartType]);
          return true;
        }
      }
      partType = orders.OrderBy(o => o.ScheduleIndex).Last().PartType;
      parts = limit;
      return KeepReleasingWhenOrdersAreCovered;
    }

    int OldestFloorToteAtStep(int step) {
      var best = -1;
      for (int i = 0; i < _floorTotes.Length; i++) {
        var tote = _floorTotes[i];
        if (tote == EntityRef.None || _driver.ToteState(tote).RouteStepsDone != step) {
          continue;
        }
        if (best < 0 || tote.Index < _floorTotes[best].Index) {
          best = i;
        }
      }
      return best;
    }

    void SetDownOnFloor(EntityRef carried) {
      for (int i = 0; i < _floorSpots.Length; i++) {
        if (_floorTotes[i] != EntityRef.None) {
          continue;
        }
        WalkToFloorSpot(i);
        _driver.Press(Player, DriverButton.Carry);
        if (_driver.CarriedTote(Player) == EntityRef.None) {
          _floorTotes[i] = carried;
        }
        return;
      }
      _driver.Step(ShiftDriver.TicksPerSecond);
    }

    void FetchFromFloor(int spot) {
      WalkToFloorSpot(spot);
      _driver.Press(Player, DriverButton.Carry);
      if (_driver.CarriedTote(Player) == _floorTotes[spot]) {
        _floorTotes[spot] = EntityRef.None;
      }
    }

    void WalkToFloorSpot(int spot) {
      var reach = WorkerActionSystem.SetDownSpot(_driver.Frame, FPVector2.Zero, FPVector2.Down);
      _driver.WalkVia(Player, _floorSpots[spot] - reach, FPVector2.Down);
    }
  }
}
