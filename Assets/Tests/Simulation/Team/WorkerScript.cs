namespace BottleneckShift.Simulation.Tests {
  using System.Collections.Generic;
  using System.Linq;
  using Quantum;
  using UnityEngine;

  public enum WorkerActivity {
    Idle,
    Waiting,
    Thinking,
    Walking,
    Carrying,
    Releasing,
    SettingUp,
    WorkingParts,
    Handling,
    WastedTrip,
  }

  public sealed unsafe class WorkerScript {
    const int ReplanTicks = 24;
    const int StuckWindowTicks = 16;
    const float MaxWalkSeconds = 8f;

    public readonly int Player;
    public readonly int Seat;
    public readonly EntityRef Entity;
    public readonly System.Random Random;
    public readonly HumanHandicap Handicap;

    readonly TeamShift _team;
    IEnumerator<WorkerActivity> _job;
    Vector2 _move;
    bool _carryDown;
    bool _useDown;

    public WorkerActivity Activity { get; private set; }
    public string JobName { get; private set; } = "";
    public Vector2 CommandedMove => _move;
    public int TicksWithoutJob { get; private set; }
    public bool LastActionSucceeded { get; private set; }

    public WorkerScript(TeamShift team, int player, int seat, HumanHandicap handicap) {
      _team = team;
      Player = player;
      Seat = seat;
      Handicap = handicap;
      Random = handicap.RandomFor(player);
      Entity = team.Driver.WorkerOf(player);
    }

    ShiftDriver Driver => _team.Driver;
    FloorMap Map => _team.Map;
    float StepLength => Driver.Worker.Speed.AsFloat / ShiftDriver.TicksPerSecond;

    public Vector2 Position => Driver.Frame.Get<Transform2D>(Entity).Position.ToVector2();
    public Vector2 Facing => Driver.Frame.Get<Worker>(Entity).Facing.ToVector2();
    public EntityRef Carried => Driver.Frame.Get<Worker>(Entity).Tote;
    public EntityRef Target => Driver.Frame.Get<Worker>(Entity).Target;
    public bool IsCarrying => Carried != EntityRef.None;
    public bool HasJob => _job != null;

    public void Tick() {
      if (_job == null) {
        var job = _team.Plan.NextJob(this, out var name);
        if (job != null) {
          _job = WithReaction(job).GetEnumerator();
          JobName = name;
          _team.JobLog.Add($"{(float)Driver.ClockTicks / ShiftDriver.TicksPerSecond:0.0}s W{Player + 1} {name} at {Position.x:0.0},{Position.y:0.0}");
        } else {
          TicksWithoutJob++;
          JobName = "";
        }
      }
      if (_job != null) {
        if (_job.MoveNext()) {
          TicksWithoutJob = 0;
          Activity = _job.Current;
          return;
        }
        EndJob();
      }
      SetMove(Vector2.zero);
      Activity = WorkerActivity.Idle;
    }

    public void EndJob() {
      _job?.Dispose();
      _job = null;
      _team.Plan.Claims.DropAll(this);
      SetButton(DriverButton.Carry, false);
      SetButton(DriverButton.Use, false);
      SetMove(Vector2.zero);
    }

    IEnumerable<WorkerActivity> WithReaction(IEnumerable<WorkerActivity> job) {
      if (Handicap.IsOn) {
        foreach (var a in Pause(ReactionTicks(), WorkerActivity.Thinking)) yield return a;
        if (Random.NextDouble() < Handicap.LookAtOrdersChance) {
          foreach (var a in Pause(HumanHandicap.Ticks(Handicap.LookAtOrdersSeconds), WorkerActivity.Idle)) yield return a;
        }
        if (Random.NextDouble() < Handicap.WastedTripChance) {
          foreach (var a in WastedTrip()) yield return a;
        }
      }
      foreach (var a in job) yield return a;
    }

    IEnumerable<WorkerActivity> WastedTrip() {
      var station = Map.Stations[Random.Next(Map.Stations.Count)];
      var from = Position;
      var toward = station.Slots[0];
      var halfway = Vector2.Lerp(from, toward, 0.5f);
      foreach (var a in WalkTo(halfway, WorkerActivity.WastedTrip, 0.3f, 3f)) yield return a;
      foreach (var a in Pause(HumanHandicap.Ticks(0.4f), WorkerActivity.WastedTrip)) yield return a;
    }

    public int ReactionTicks() {
      return Handicap.IsOn ? HumanHandicap.Ticks(HumanHandicap.Between(Random, Handicap.ReactionSecondsMin, Handicap.ReactionSecondsMax)) : 0;
    }

    public void SetMove(Vector2 move) {
      _move = move;
      Driver.SetMove(Player, move.ToFP());
    }

    public void SetButton(DriverButton button, bool down) {
      switch (button) {
        case DriverButton.Carry:
          if (_carryDown == down) return;
          _carryDown = down;
          break;
        case DriverButton.Use:
          if (_useDown == down) return;
          _useDown = down;
          break;
      }
      Driver.SetButton(Player, button, down);
    }

    public IEnumerable<WorkerActivity> Pause(int ticks, WorkerActivity activity) {
      SetMove(Vector2.zero);
      for (int i = 0; i < ticks; i++) {
        yield return activity;
      }
    }

    WorkerActivity Moving(WorkerActivity label) {
      if (label != WorkerActivity.Walking) {
        return label;
      }
      return IsCarrying ? WorkerActivity.Carrying : WorkerActivity.Walking;
    }

    public IEnumerable<WorkerActivity> WalkTo(Vector2 goal, WorkerActivity label = WorkerActivity.Walking, float tolerance = 0.05f, float maxSeconds = MaxWalkSeconds) {
      if (Handicap.IsOn && (goal - Position).magnitude > 2.5f && Random.NextDouble() < Handicap.DetourChance) {
        var from = Position;
        var mid = Vector2.Lerp(from, goal, 0.5f);
        var side = Vector2.Perpendicular((goal - from).normalized) * (Random.NextDouble() < 0.5 ? -1f : 1f);
        var detour = mid + side * HumanHandicap.Between(Random, 0.3f, Handicap.DetourMetres);
        if (Map.Grid.IsFree(detour)) {
          foreach (var a in WalkStraightish(detour, label, 0.4f, 3f)) yield return a;
        }
      }
      foreach (var a in WalkStraightish(goal, label, tolerance, maxSeconds)) yield return a;
    }

    IEnumerable<WorkerActivity> WalkStraightish(Vector2 goal, WorkerActivity label, float tolerance, float maxSeconds) {
      LastActionSucceeded = false;
      var stick = Handicap.IsOn ? HumanHandicap.Between(Random, Handicap.StickMagnitudeMin, 1f) : 1f;
      List<Vector2> path = null;
      var plannedAt = -ReplanTicks;
      var plannedOnFloor = -1;
      var windowStart = Position;
      var stuckCount = 0;
      var avoidWorkers = false;
      var sidestepTicks = 0;
      var sidestep = Vector2.zero;
      var maxTicks = HumanHandicap.Ticks(maxSeconds);
      for (int t = 0; t < maxTicks; t++) {
        var position = Position;
        var toGoal = goal - position;
        if (toGoal.magnitude <= tolerance) {
          SetMove(Vector2.zero);
          LastActionSucceeded = true;
          yield break;
        }
        if (sidestepTicks > 0) {
          sidestepTicks--;
          SetMove(sidestep);
          yield return Moving(label);
          continue;
        }
        if (t > 0 && t % StuckWindowTicks == 0) {
          var moved = (position - windowStart).magnitude;
          windowStart = position;
          if (moved < 0.3f * StuckWindowTicks * StepLength * stick) {
            stuckCount++;
            avoidWorkers = true;
            path = null;
            if (stuckCount >= 3) {
              stuckCount = 0;
              sidestep = Vector2.Perpendicular(toGoal.normalized) * (Random.NextDouble() < 0.5 ? -1f : 1f);
              sidestepTicks = 8 + Random.Next(12);
              continue;
            }
          } else {
            stuckCount = 0;
            avoidWorkers = false;
          }
        }
        if (path == null || t - plannedAt >= ReplanTicks || plannedOnFloor != _team.FloorVersion) {
          path = _team.PlanPath(this, position, goal, avoidWorkers);
          plannedAt = t;
          plannedOnFloor = _team.FloorVersion;
          if (path == null) {
            SetMove(Vector2.zero);
            yield return WorkerActivity.Waiting;
            continue;
          }
        }
        while (path.Count > 1 && ((path[0] - position).magnitude < 0.08f || (!avoidWorkers && Map.Grid.LineIsFree(position, path[1])))) {
          path.RemoveAt(0);
        }
        var waypoint = path.Count == 1 ? goal : path[0];
        var toWaypoint = waypoint - position;
        var distance = toWaypoint.magnitude;
        var step = StepLength * stick;
        SetMove(distance >= step ? toWaypoint / distance * stick : toWaypoint / StepLength);
        yield return Moving(label);
      }
      SetMove(Vector2.zero);
    }

    public IEnumerable<WorkerActivity> Face(Vector2 facePoint) {
      var direction = (facePoint - Position).normalized;
      SetMove((direction == Vector2.zero ? Facing : direction) * 0.2f);
      yield return WorkerActivity.Handling;
      SetMove(Vector2.zero);
    }

    public IEnumerable<WorkerActivity> Press(DriverButton button, EntityRef expectedTarget, Vector2 facePoint) {
      LastActionSucceeded = false;
      for (int attempt = 0; attempt < 4; attempt++) {
        foreach (var a in Face(facePoint)) yield return a;
        if (expectedTarget == EntityRef.None || Target == expectedTarget) {
          SetButton(button, true);
          yield return WorkerActivity.Handling;
          SetButton(button, false);
          yield return WorkerActivity.Handling;
          LastActionSucceeded = true;
          yield break;
        }
        SetMove((facePoint - Position).normalized * 0.4f);
        yield return WorkerActivity.Handling;
      }
      SetMove(Vector2.zero);
    }

    public IEnumerable<WorkerActivity> PressRepeatedly(DriverButton button, EntityRef target, Vector2 facePoint, int times, WorkerActivity label) {
      for (int i = 0; i < times; i++) {
        if (i > 0 && Handicap.IsOn) {
          foreach (var a in Pause(HumanHandicap.Ticks(HumanHandicap.Between(Random, Handicap.PressGapSecondsMin, Handicap.PressGapSecondsMax)), label)) yield return a;
        }
        foreach (var a in Press(button, target, facePoint)) yield return a == WorkerActivity.Handling ? label : a;
        if (!LastActionSucceeded) {
          yield break;
        }
      }
    }

    public IEnumerable<WorkerActivity> HoldUse(System.Func<bool> stillNeeded, System.Func<WorkerActivity> label, int maxTicks) {
      SetMove(Vector2.zero);
      if (Handicap.IsOn) {
        foreach (var a in Pause(HoldReactionTicks(), WorkerActivity.Thinking)) yield return a;
      }
      var letGoAt = NextLetGo(0);
      for (int i = 0; i < maxTicks && stillNeeded(); i++) {
        if (i == letGoAt) {
          SetButton(DriverButton.Use, false);
          foreach (var a in Pause(ReactionTicks(), WorkerActivity.Waiting)) yield return a;
          letGoAt = NextLetGo(i);
        }
        SetButton(DriverButton.Use, true);
        yield return label();
      }
      if (Handicap.IsOn) {
        var overrun = HumanHandicap.Ticks(HumanHandicap.Between(Random, 0f, Handicap.HoldOverrunSecondsMax));
        for (int i = 0; i < overrun; i++) {
          yield return WorkerActivity.Waiting;
        }
      }
      SetButton(DriverButton.Use, false);
      yield return WorkerActivity.Handling;
    }

    public IEnumerable<WorkerActivity> HoldUseFor(int ticks) {
      SetMove(Vector2.zero);
      if (Handicap.IsOn) {
        foreach (var a in Pause(HoldReactionTicks(), WorkerActivity.Thinking)) yield return a;
        ticks += HumanHandicap.Ticks(HumanHandicap.Between(Random, 0f, Handicap.HoldOverrunSecondsMax));
      }
      SetButton(DriverButton.Use, true);
      for (int i = 0; i < ticks; i++) {
        yield return WorkerActivity.Handling;
      }
      SetButton(DriverButton.Use, false);
      yield return WorkerActivity.Handling;
    }

    int HoldReactionTicks() => HumanHandicap.Ticks(HumanHandicap.Between(Random, Handicap.HoldReactionSecondsMin, Handicap.HoldReactionSecondsMax));

    int NextLetGo(int now) {
      if (!Handicap.IsOn || Random.NextDouble() >= Handicap.LetGoEarlyChance) {
        return -1;
      }
      return now + 8 + Random.Next(ShiftDriver.TicksPerSecond);
    }

    public Vector2 FreeSlotOf(StationInfo station) {
      var others = _team.Workers.Where(w => w != this).Select(w => w.Position).ToArray();
      var position = Position;
      return station.Slots
        .OrderBy(slot => others.Any(o => (o - slot).magnitude < 0.6f) ? 1 : 0)
        .ThenBy(slot => (slot - station.Slots[0]).magnitude * 0.5f + (slot - position).magnitude)
        .First();
    }
  }
}
