namespace BottleneckShift.Simulation.Tests {
  using System;
  using System.Collections.Generic;
  using Quantum;
  using UnityEngine;

  public sealed unsafe class TeamShift : IDisposable {
    public ShiftDriver Driver { get; }
    public FloorMap Map { get; }
    public TeamPlan Plan { get; }
    public WorkerScript[] Workers { get; }
    public HumanHandicap Handicap { get; }
    public ShiftMeasurement Measurement { get; }
    public int FloorVersion { get; private set; }
    public readonly List<string> JobLog = new List<string>();
    public Action<TeamShift> AfterTick;

    readonly Dictionary<EntityRef, int> _bornTick = new Dictionary<EntityRef, int>();
    long _floorSignature = -1;

    TeamShift(int workerCount, TeamPolicy policy, HumanHandicap handicap, Action<ShiftConfig, FloorConfig, WorkerConfig> configure)
      : this(ShiftDriver.Create(workerCount, configure), workerCount, policy, handicap) { }

    TeamShift(ShiftDriver driver, int workerCount, TeamPolicy policy, HumanHandicap handicap) {
      Driver = driver;
      Handicap = handicap ?? HumanHandicap.None;
      Map = new FloorMap(Driver);
      Workers = new WorkerScript[workerCount];
      for (int p = 0; p < workerCount; p++) {
        Workers[p] = new WorkerScript(this, p, p, Handicap);
      }
      Plan = new TeamPlan(this, policy, workerCount);
      Measurement = new ShiftMeasurement(this);
    }

    public static TeamShift Create(int workerCount, TeamPolicy policy, HumanHandicap handicap = null,
      Action<ShiftConfig, FloorConfig, WorkerConfig> configure = null) {
      return new TeamShift(workerCount, policy, handicap, configure);
    }

    public static ShiftMeasurement Play(int workerCount, TeamPolicy policy, HumanHandicap handicap = null,
      Action<ShiftConfig, FloorConfig, WorkerConfig> configure = null) {
      using var team = Create(workerCount, policy, handicap, configure);
      return team.PlayShift();
    }

    public static TeamShift Live(int workerCount, TeamPolicy policy, HumanHandicap handicap, Func<Frame> frame) {
      return new TeamShift(ShiftDriver.Live(frame), workerCount, policy, handicap);
    }

    public void TickLive() {
      RefreshFloor();
      foreach (var worker in Workers) {
        worker.Tick();
      }
      Measurement.Sample();
      AfterTick?.Invoke(this);
    }

    public ShiftMeasurement FinishLive() {
      foreach (var worker in Workers) {
        worker.EndJob();
      }
      Measurement.Finish();
      return Measurement;
    }

    public void Dispose() {
      Driver.Dispose();
    }

    public ShiftMeasurement PlayShift() {
      if (Driver.Phase == ShiftPhase.Lobby) {
        Driver.StartShift();
      }
      while (Driver.Phase == ShiftPhase.Running) {
        RefreshFloor();
        foreach (var worker in Workers) {
          worker.Tick();
        }
        Driver.Step();
        Measurement.Sample();
        AfterTick?.Invoke(this);
      }
      foreach (var worker in Workers) {
        worker.EndJob();
      }
      Measurement.Finish();
      return Measurement;
    }

    public int BornTick(EntityRef tote) => _bornTick.TryGetValue(tote, out var tick) ? tick : int.MaxValue;

    void RefreshFloor() {
      var f = Driver.Frame;
      long signature = 17;
      foreach (var pair in f.GetComponentIterator<Tote>()) {
        if (!_bornTick.ContainsKey(pair.Entity)) {
          _bornTick[pair.Entity] = f.Global->ClockTicks;
        }
        if (pair.Component.Place != TotePlace.Floor) {
          continue;
        }
        var p = f.Get<Transform2D>(pair.Entity).Position;
        signature = signature * 31 + p.X.RawValue;
        signature = signature * 31 + p.Y.RawValue;
      }
      if (signature == _floorSignature) {
        return;
      }
      _floorSignature = signature;
      FloorVersion++;
      RebuildGrid(null, Vector2.zero, 0f);
    }

    void RebuildGrid(WorkerScript avoidFor, Vector2 around, float range) {
      var f = Driver.Frame;
      var grid = Map.Grid;
      grid.ClearDynamic();
      var toteHalf = Vector2.one * Map.ToteHalf;
      foreach (var pair in f.GetComponentIterator<Tote>()) {
        if (pair.Component.Place == TotePlace.Floor) {
          grid.AddBox(new SolidBox(f.Get<Transform2D>(pair.Entity).Position.ToVector2(), toteHalf));
        }
      }
      if (avoidFor == null) {
        return;
      }
      foreach (var other in Workers) {
        if (other != avoidFor && (other.Position - around).magnitude < range) {
          grid.AddCircle(other.Position, Map.WorkerRadius);
        }
      }
    }

    public List<Vector2> PlanPath(WorkerScript worker, Vector2 from, Vector2 to, bool avoidWorkers) {
      if (!avoidWorkers) {
        return Map.Grid.FindPath(from, to);
      }
      RebuildGrid(worker, from, 2.5f);
      var path = Map.Grid.FindPath(from, to);
      RebuildGrid(null, Vector2.zero, 0f);
      return path;
    }
  }
}
