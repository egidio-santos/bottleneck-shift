namespace BottleneckShift.View {
  using System.Collections.Generic;
  using Quantum;
  using UnityEngine;

  public sealed class FloorView {
    const float EdgeHeight = 0.4f;
    const float TargetMargin = 0.12f;
    const float TargetMarginPerPlayer = 0.2f;

    readonly Transform _root;
    readonly UiKit _ui;
    readonly ScreenText _text;
    readonly Popups _popups;
    readonly Dictionary<EntityRef, StationVisual> _stations = new Dictionary<EntityRef, StationVisual>();
    readonly Dictionary<EntityRef, ToteVisual> _totes = new Dictionary<EntityRef, ToteVisual>();
    readonly Dictionary<EntityRef, WorkerVisual> _workers = new Dictionary<EntityRef, WorkerVisual>();
    readonly HashSet<EntityRef> _seen = new HashSet<EntityRef>();
    readonly List<EntityRef> _stale = new List<EntityRef>();
    readonly Dictionary<int, string> _machineNames = new Dictionary<int, string>();
    bool _groundBuilt;

    public FloorView(Transform parent, UiKit ui, ScreenText text) {
      _root = Shapes.Group(parent, "Floor");
      _ui = ui;
      _text = text;
      _popups = new Popups(ui);
    }

    public void Sync(QuantumGame game, Camera camera) {
      var f = game.Frames.Predicted;
      var previous = game.Frames.PredictedPrevious;
      var alpha = game.InterpolationFactor;
      var shift = ShiftAssets.Shift(f);
      var floor = ShiftAssets.Floor(f);
      if (!_groundBuilt) {
        BuildGround(floor);
      }
      SyncStations(f, shift, floor, camera);
      SyncTotes(f, previous, alpha, shift, floor, camera);
      SyncWorkers(f, previous, alpha, floor, camera);
      _popups.Update(camera);
    }

    void BuildGround(FloorConfig floor) {
      _groundBuilt = true;
      var size = Look.Flat(floor.Size);
      var edge = Look.EdgeThickness;
      Shapes.Box(_root, "Ground", new Vector3(0f, -0.05f, 0f), new Vector3(size.x, 0.1f, size.y), Look.Floor);
      for (int x = 1; x < Mathf.RoundToInt(size.x); x++) {
        Shapes.Box(_root, "Line", new Vector3(x - size.x / 2f, 0.002f, 0f), new Vector3(0.03f, 0.002f, size.y), Look.FloorLines);
      }
      for (int z = 1; z < Mathf.RoundToInt(size.y); z++) {
        Shapes.Box(_root, "Line", new Vector3(0f, 0.002f, z - size.y / 2f), new Vector3(size.x, 0.002f, 0.03f), Look.FloorLines);
      }
      var outerX = size.x + edge * 2f;
      Shapes.Box(_root, "Edge", new Vector3(0f, EdgeHeight / 2f, size.y / 2f + edge / 2f), new Vector3(outerX, EdgeHeight, edge), Look.FloorEdge);
      Shapes.Box(_root, "Edge", new Vector3(0f, EdgeHeight / 2f, -size.y / 2f - edge / 2f), new Vector3(outerX, EdgeHeight, edge), Look.FloorEdge);
      Shapes.Box(_root, "Edge", new Vector3(size.x / 2f + edge / 2f, EdgeHeight / 2f, 0f), new Vector3(edge, EdgeHeight, size.y), Look.FloorEdge);
      Shapes.Box(_root, "Edge", new Vector3(-size.x / 2f - edge / 2f, EdgeHeight / 2f, 0f), new Vector3(edge, EdgeHeight, size.y), Look.FloorEdge);
    }

    void SyncStations(Frame f, ShiftConfig shift, FloorConfig floor, Camera camera) {
      _seen.Clear();
      foreach (var pair in f.GetComponentIterator<Station>()) {
        _seen.Add(pair.Entity);
        var spec = floor.Stations[pair.Component.SpecIndex];
        if (!_stations.TryGetValue(pair.Entity, out var visual)) {
          var center = Look.Flat(f.Get<Transform2D>(pair.Entity).Position);
          visual = new StationVisual(_root, _ui, _text, f, pair.Entity, pair.Component, center, spec);
          _stations.Add(pair.Entity, visual);
        }
        if (f.TryGet<Machine>(pair.Entity, out var machine)) {
          _machineNames[machine.MachineIndex] = spec.Name;
          visual.UpdateMachine(f, machine, shift, _text);
        }
        visual.UpdateLabels(camera, _ui);
      }
      RemoveStale(_stations, v => v.Destroy());
    }

    void SyncTotes(Frame f, Frame previous, float alpha, ShiftConfig shift, FloorConfig floor, Camera camera) {
      _seen.Clear();
      foreach (var pair in f.GetComponentIterator<Tote>()) {
        _seen.Add(pair.Entity);
        var tote = pair.Component;
        var route = shift.PartTypes[tote.PartType].Route;
        if (!_totes.TryGetValue(pair.Entity, out var visual)) {
          visual = new ToteVisual(_root, _ui, floor.ToteSize.AsFloat, tote.PartType, route.Length);
          _totes.Add(pair.Entity, visual);
        }
        var flat = InterpolatedPosition(f, previous, alpha, pair.Entity);
        var height = tote.Place switch {
          TotePlace.Carried => Look.CarryHeight,
          TotePlace.OnMachine => Look.MachineHeight,
          _ => 0f,
        };
        var yaw = tote.Place == TotePlace.Carried && f.TryGet<Worker>(tote.Holder, out var holder) ? Look.Yaw(Look.Flat(holder.Facing)) : 0f;
        var label = _text.Format("tote.label", tote.PartCount, Stage(tote, route));
        visual.Update(new Vector3(flat.x, height, flat.y), yaw, tote.RouteStepsDone, label, tote.Place == TotePlace.Carried, camera, _ui);
      }
      RemoveStale(_totes, v => v.Destroy());
    }

    string Stage(Tote tote, int[] route) {
      if (tote.RouteStepsDone <= 0) {
        return _text["tote.stage.raw"];
      }
      if (tote.RouteStepsDone >= route.Length) {
        return _text["tote.stage.finished"];
      }
      var machineIndex = route[tote.RouteStepsDone - 1];
      var machineName = _machineNames.TryGetValue(machineIndex, out var name) ? _text.Station(name) : machineIndex.ToString();
      return _text.Format("tote.stage.after", machineName);
    }

    void SyncWorkers(Frame f, Frame previous, float alpha, FloorConfig floor, Camera camera) {
      var running = ShiftGlobals.Read(f).Phase == ShiftPhase.Running;
      _seen.Clear();
      foreach (var pair in f.GetComponentIterator<Worker>()) {
        _seen.Add(pair.Entity);
        var worker = pair.Component;
        if (!_workers.TryGetValue(pair.Entity, out var visual)) {
          var label = _text.Format("worker.label", Look.PlayerNumber(worker.Player));
          visual = new WorkerVisual(_root, _ui, Look.Player(worker.Player), label);
          _workers.Add(pair.Entity, visual);
        }
        var position = InterpolatedPosition(f, previous, alpha, pair.Entity);
        visual.Update(position, Look.Flat(worker.Facing), worker.DashTicksLeft > 0, camera, _ui);
        ShowTarget(f, floor, visual.TargetFrame, worker, running);
      }
      RemoveStale(_workers, v => v.Destroy());
    }

    void ShowTarget(Frame f, FloorConfig floor, TargetFrame frame, Worker worker, bool running) {
      var margin = TargetMargin + TargetMarginPerPlayer * Look.PlayerIndex(worker.Player);
      if (running && _stations.TryGetValue(worker.Target, out var station)) {
        frame.Show(station.Center, station.HalfSize, 0f, margin);
        return;
      }
      if (running && f.TryGet<Tote>(worker.Target, out var tote) && tote.Place == TotePlace.Floor) {
        var half = floor.ToteSize.AsFloat / 2f;
        frame.Show(Look.Flat(f.Get<Transform2D>(worker.Target).Position), new Vector2(half, half), 0f, margin);
        return;
      }
      frame.Hide();
    }

    static Vector2 InterpolatedPosition(Frame f, Frame previous, float alpha, EntityRef entity) {
      var now = Look.Flat(f.Get<Transform2D>(entity).Position);
      if (previous != null && previous.TryGet<Transform2D>(entity, out var before)) {
        return Vector2.Lerp(Look.Flat(before.Position), now, alpha);
      }
      return now;
    }

    void RemoveStale<T>(Dictionary<EntityRef, T> visuals, System.Action<T> destroy) {
      _stale.Clear();
      foreach (var entity in visuals.Keys) {
        if (!_seen.Contains(entity)) {
          _stale.Add(entity);
        }
      }
      foreach (var entity in _stale) {
        destroy(visuals[entity]);
        visuals.Remove(entity);
      }
    }

    public void ShowRefusal(EventActionRefused e) {
      var f = e.Game.Frames.Predicted;
      if (!f.Exists(e.Worker)) {
        return;
      }
      var position = Look.World(f.Get<Transform2D>(e.Worker).Position, Look.WorkerHeight + 0.6f);
      _popups.Show(position, _text["refusal." + e.Reason], Look.Warn, 1.6f, Look.BodyTextSize);
    }

    public void ShowAtDock(Frame f, string message, Color color) {
      foreach (var pair in f.GetComponentIterator<Dock>()) {
        var position = Look.World(f.Get<Transform2D>(pair.Entity).Position, Look.DockHeight + 0.5f);
        _popups.Show(position, message, color, 2.6f, Look.BigTextSize);
        return;
      }
    }
  }
}
