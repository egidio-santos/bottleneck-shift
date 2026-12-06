namespace BottleneckShift.View {
  using System.Collections.Generic;
  using Quantum;
  using UnityEngine;

  public sealed class FloorView {
    const float EdgeHeight = 0.4f;
    const float TargetMargin = 0.12f;
    const float TargetMarginPerPlayer = 0.2f;
    const float PanelGap = 12f;
    const float SemitoneRatio = 1.0594631f;
    const float AimLift = 0.5f;
    const float MarkerLift = 0.03f;
    const float AimDotAvoidPixels = 14f;
    const float AimMarkerAvoidPixels = 50f;
    const float ShelfLabelPixels = 44f;
    const float ShippedBelowDockPixels = 70f;
    const float ShippedDropPixels = 20f;
    const float DockMessageLiftPixels = 90f;
    const int DashHintSeconds = 20;

    sealed class WorkerParts {
      public WorkerVisual Visual;
      public PromptCard Card;
      public NextStopMarker Marker;
      public AimPreview Aim;
      public PlayerRef Player;
      public bool Dashing;
      public bool HasDashed;
    }

    readonly Transform _root;
    readonly UiKit _ui;
    readonly ScreenText _text;
    readonly Sounds _sounds;
    readonly Popups _popups;
    readonly Prompts _prompts;
    readonly BreakBursts _bursts;
    readonly string[] _panelValues;
    readonly Dictionary<EntityRef, StationVisual> _stations = new Dictionary<EntityRef, StationVisual>();
    readonly Dictionary<EntityRef, ToteVisual> _totes = new Dictionary<EntityRef, ToteVisual>();
    readonly Dictionary<EntityRef, WorkerParts> _workers = new Dictionary<EntityRef, WorkerParts>();
    readonly HashSet<EntityRef> _seen = new HashSet<EntityRef>();
    readonly List<EntityRef> _stale = new List<EntityRef>();
    readonly Dictionary<int, string> _machineNames = new Dictionary<int, string>();
    readonly Dictionary<EntityRef, string> _workVerbs = new Dictionary<EntityRef, string>();
    readonly Dictionary<int, StationVisual> _machineByIndex = new Dictionary<int, StationVisual>();
    readonly Dictionary<int, StationVisual> _rackByPartType = new Dictionary<int, StationVisual>();
    readonly List<StationVisual> _panelOrder = new List<StationVisual>();
    readonly float[] _panelX = new float[8];
    readonly Seat[] _seatOfPlayer = new Seat[LocalPlayerSeats.MaxSeats];
    readonly List<WorkerParts> _cardOrder = new List<WorkerParts>();
    readonly List<ToteVisual> _shelfLabels = new List<ToteVisual>();
    static readonly IComparer<ToteVisual> ByLabelX = Comparer<ToteVisual>.Create((a, b) => a.LabelArea.x.CompareTo(b.LabelArea.x));
    static readonly IComparer<StationVisual> LeftToRight = Comparer<StationVisual>.Create((a, b) => a.Center.x.CompareTo(b.Center.x));
    static readonly IComparer<WorkerParts> ByPlayer =
      Comparer<WorkerParts>.Create((a, b) => Look.PlayerIndex(a.Player).CompareTo(Look.PlayerIndex(b.Player)));
    StationVisual _dock;
    bool _groundBuilt;
    int _shippedSeen = -1;

    public FloorView(Transform parent, UiKit ui, ScreenText text, Sounds sounds) {
      _root = Shapes.Group(parent, "Floor");
      _ui = ui;
      _text = text;
      _sounds = sounds;
      _popups = new Popups(ui);
      _prompts = new Prompts(text);
      _bursts = new BreakBursts(_root);
      _panelValues = new[] {
        text["machine.state.empty"], text["machine.state.ready"], text["machine.state.wrongStep"], text["machine.state.needsSetup"],
        text.Format("machine.state.setup", 100), text.Format("machine.state.run", 6, 6), text["machine.state.blocked"],
        text.Format("machine.state.work", 6, 6), text.Format("machine.state.paused", 6, 6), text.Format("machine.processByHand", "0.7"),
        text.Format("machine.setFor", text.PartType("Flange")), text.Format("machine.setFor", text.PartType("Bracket")),
      };
    }

    public void Sync(QuantumGame game, Camera camera, LocalPlayerSeats seats, bool clean) {
      var f = game.Frames.Predicted;
      var previous = game.Frames.PredictedPrevious;
      var alpha = game.InterpolationFactor;
      var shift = ShiftAssets.Shift(f);
      var floor = ShiftAssets.Floor(f);
      var running = ShiftGlobals.Read(f).Phase == ShiftPhase.Running;
      var time = Time.time;
      var deltaTime = Time.deltaTime;
      if (!_groundBuilt) {
        BuildGround(floor);
      }
      MapSeats(game, seats);
      SyncStations(f, shift, floor, camera, running, clean, time, deltaTime);
      SyncTotes(f, previous, alpha, shift, floor, camera, running, clean, deltaTime);
      CueShipping(f);
      SyncWorkers(f, previous, alpha, floor, shift, camera, running, time, deltaTime);
      _bursts.Update(time, deltaTime);
      _popups.Update(camera);
    }

    void MapSeats(QuantumGame game, LocalPlayerSeats seats) {
      System.Array.Clear(_seatOfPlayer, 0, _seatOfPlayer.Length);
      for (int slot = 0; slot < LocalPlayerSeats.MaxSeats; slot++) {
        var seat = seats[slot];
        if (seat != null && LocalPlayerSeats.TryGetPlayer(game, slot, out var player) && Look.PlayerIndex(player) < _seatOfPlayer.Length) {
          _seatOfPlayer[Look.PlayerIndex(player)] = seat;
        }
      }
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

    void SyncStations(Frame f, ShiftConfig shift, FloorConfig floor, Camera camera, bool running, bool clean, float time, float deltaTime) {
      _seen.Clear();
      _panelOrder.Clear();
      foreach (var pair in f.GetComponentIterator<Station>()) {
        _seen.Add(pair.Entity);
        var spec = floor.Stations[pair.Component.SpecIndex];
        if (!_stations.TryGetValue(pair.Entity, out var visual)) {
          var center = Look.Flat(f.Get<Transform2D>(pair.Entity).Position);
          visual = new StationVisual(_root, _ui, _text, f, pair.Entity, pair.Component, center, spec, _sounds, _panelValues);
          _stations.Add(pair.Entity, visual);
          _workVerbs[pair.Entity] = _text.TryGet("prompt.use.WorkParts." + spec.Name, out var verb) ? verb : null;
        }
        if (f.Has<Machine>(pair.Entity)) {
          var reading = MachineReading.Read(f, pair.Entity, shift);
          _machineNames[reading.MachineIndex] = spec.Name;
          _machineByIndex[reading.MachineIndex] = visual;
          visual.UpdateMachine(reading, shift, running, clean, time, deltaTime);
          _panelOrder.Add(visual);
        } else {
          visual.UpdateStation(deltaTime);
        }
        if (pair.Component.Kind == StationKind.Rack) {
          _rackByPartType[spec.PartType] = visual;
        }
        if (pair.Component.Kind == StationKind.Dock) {
          _dock = visual;
        }
        visual.UpdateLabel(camera, _ui, clean);
      }
      RemoveStale(_stations, v => v.Destroy());
      if (clean) {
        PlaceBadges(camera);
      } else {
        PlacePanels(camera);
      }
    }

    void PlaceBadges(Camera camera) {
      var count = Mathf.Min(_panelOrder.Count, _panelX.Length);
      _panelOrder.Sort(LeftToRight);
      for (int i = 0; i < count; i++) {
        _panelX[i] = _panelOrder[i].BadgeScreenAnchor(camera, _ui).x;
      }
      SpreadApart(count, true);
      var top = _ui.ReferenceScreenHeight - HudLayout.Bottom - PanelGap;
      for (int i = 0; i < count; i++) {
        var anchor = _panelOrder[i].BadgeScreenAnchor(camera, _ui);
        _panelOrder[i].Badge.Place(new Vector2(_panelX[i], Mathf.Min(anchor.y, top - MachineBadge.Height)), _ui.Scale);
      }
    }

    float WidthOf(int index, bool badges) => badges ? MachineBadge.Width : _panelOrder[index].Panel.Width;

    void SpreadApart(int count, bool badges) {
      for (int pass = 0; pass < 12; pass++) {
        var moved = false;
        for (int i = 0; i + 1 < count; i++) {
          var needed = (WidthOf(i, badges) + WidthOf(i + 1, badges)) / 2f + PanelGap;
          var overlap = needed - (_panelX[i + 1] - _panelX[i]);
          if (overlap > 0.01f) {
            _panelX[i] -= overlap / 2f;
            _panelX[i + 1] += overlap / 2f;
            moved = true;
          }
        }
        if (!moved) {
          break;
        }
      }
    }

    void PlacePanels(Camera camera) {
      var count = Mathf.Min(_panelOrder.Count, _panelX.Length);
      _panelOrder.Sort(LeftToRight);
      for (int i = 0; i < count; i++) {
        _panelX[i] = _panelOrder[i].PanelScreenAnchor(camera, _ui).x;
      }
      SpreadApart(count, false);
      var canvasWidth = _ui.ReferenceScreenWidth;
      var hudBottom = _ui.ReferenceScreenHeight - TopBar.Margin - OrdersStrip.CardHeight - PanelGap;
      for (int i = 0; i < count; i++) {
        var anchor = _panelOrder[i].PanelScreenAnchor(camera, _ui);
        var panel = _panelOrder[i].Panel;
        var half = panel.Width / 2f;
        var x = Mathf.Clamp(_panelX[i], half + PanelGap, canvasWidth - half - PanelGap);
        var y = Mathf.Min(anchor.y, hudBottom - panel.Height);
        _panelOrder[i].PlacePanel(new Vector2(x, y), _ui);
      }
    }

    void SyncTotes(Frame f, Frame previous, float alpha, ShiftConfig shift, FloorConfig floor, Camera camera, bool running, bool clean,
      float deltaTime) {
      _seen.Clear();
      foreach (var pair in f.GetComponentIterator<Tote>()) {
        _seen.Add(pair.Entity);
        var tote = pair.Component;
        var route = shift.PartTypes[tote.PartType].Route;
        if (!_totes.TryGetValue(pair.Entity, out var visual)) {
          visual = new ToteVisual(_root, _ui, floor.ToteSize.AsFloat, tote.PartType, route.Length, shift.ToteLimit);
          _totes.Add(pair.Entity, visual);
        }
        var flat = InterpolatedPosition(f, previous, alpha, pair.Entity);
        var holderFound = f.TryGet<Worker>(tote.Holder, out var holder);
        var height = tote.Place != TotePlace.Flying && previous != null && previous.TryGet<Tote>(pair.Entity, out var before) &&
          before.Place == TotePlace.Flying ? FlightHeight(f, before, flat) : tote.Place switch {
          TotePlace.Carried => holderFound && holder.IsAiming ? Look.CarryHeight + AimLift : Look.CarryHeight,
          TotePlace.OnMachine => Look.MachineHeight,
          TotePlace.OnShelf => Look.ShelfHeight,
          TotePlace.Flying => FlightHeight(f, tote, flat),
          _ => 0f,
        };
        var restsOnFloorOrShelf = tote.Place == TotePlace.Floor || tote.Place == TotePlace.OnShelf;
        var yaw = tote.Place == TotePlace.Carried && holderFound ? Look.Yaw(Look.Flat(holder.Facing)) : 0f;
        var partsDone = tote.Place == TotePlace.OnMachine && f.TryGet<Machine>(tote.Holder, out var machine) && machine.InRun ? machine.RunPartsDone : 0;
        if (visual.LabelStale(tote.PartCount, tote.RouteStepsDone)) {
          visual.SetLabel(tote.PartCount, tote.RouteStepsDone, _text.Format("tote.label", tote.PartCount, Stage(tote, route)));
        }
        visual.ShowPartIcon(clean);
        var change = visual.Update(tote, new Vector3(flat.x, height, flat.y), yaw, partsDone, restsOnFloorOrShelf && !clean,
          tote.Place == TotePlace.Flying ? SurfaceHeightAt(flat) : 0f, camera, _ui, running, deltaTime);
        CueTote(f, shift, tote, holderFound ? holder : default, holderFound, change, flat);
        if (tote.Place == TotePlace.OnShelf && !clean) {
          _shelfLabels.Add(visual);
        }
      }
      RemoveStale(_totes, v => v.Destroy());
      StaggerShelfLabels();
    }

    void StaggerShelfLabels() {
      _shelfLabels.Sort(ByLabelX);
      for (int i = 1; i < _shelfLabels.Count; i++) {
        var area = _shelfLabels[i].LabelArea;
        for (int j = 0; j < i; j++) {
          var other = _shelfLabels[j].LabelArea;
          if (area.Overlaps(other)) {
            var lift = other.yMax - area.yMin;
            _shelfLabels[i].LiftLabel(lift);
            area.y += lift;
            j = -1;
          }
        }
      }
      _shelfLabels.Clear();
    }

    void CueTote(Frame f, ShiftConfig shift, Tote tote, Worker holder, bool holderFound, ToteChange change, Vector2 at) {
      if (change.PartsAdded > 0) {
        _sounds.PlayAt(Sound.PartAdded, at.x, Mathf.Pow(SemitoneRatio, 2f * (tote.PartCount - 1)));
        if (holderFound && f.Has<Rack>(holder.Target) && _stations.TryGetValue(holder.Target, out var rack)) {
          var cost = shift.PartTypes[tote.PartType].RawMaterialCostCents * change.PartsAdded;
          _popups.Show(new Vector3(rack.Center.x, rack.Height + 0.4f, rack.Center.y), _text.Format("popup.cost", _text.Euros(cost)), Look.Warn, 1.1f,
            Look.BodyTextSize, 60f);
          rack.KickBody(1.5f);
        }
        if (holderFound && _workers.TryGetValue(tote.Holder, out var worker)) {
          worker.Visual.Bump(0.8f);
        }
      }
      if (change.PickedUp) {
        _sounds.PlayAt(Sound.ToteUp, at.x);
      }
      if (change.SetDown) {
        _sounds.PlayAt(Sound.ToteDown, at.x);
      }
      if (change.Loaded) {
        _sounds.PlayAt(Sound.ToteDown, at.x, 1.2f);
        if (_stations.TryGetValue(tote.Holder, out var station)) {
          station.KickBody(1.5f);
        }
      }
    }

    void CueShipping(Frame f) {
      var g = ShiftGlobals.Read(f);
      var shipped = g.Tally.PartsShipped;
      if (_shippedSeen >= 0 && shipped > _shippedSeen && _dock != null) {
        _sounds.PlayAt(Sound.Shipped, _dock.Center.x);
        _dock.KickBody(3f);
        _popups.Show(new Vector3(_dock.Center.x, _dock.Height + 0.3f, _dock.Center.y), _text.Format("popup.shipped", shipped - _shippedSeen), Look.Text,
          1.4f, Look.BodyTextSize, -ShippedDropPixels, -ShippedBelowDockPixels);
      }
      _shippedSeen = shipped;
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

    void SyncWorkers(Frame f, Frame previous, float alpha, FloorConfig floor, ShiftConfig shift, Camera camera, bool running, float time,
      float deltaTime) {
      _seen.Clear();
      _cardOrder.Clear();
      foreach (var pair in f.GetComponentIterator<Worker>()) {
        _seen.Add(pair.Entity);
        var worker = pair.Component;
        if (!_workers.TryGetValue(pair.Entity, out var parts)) {
          var color = Look.Player(worker.Player);
          parts = new WorkerParts {
            Visual = new WorkerVisual(_root, color),
            Card = new PromptCard(_ui, _text.Format("worker.label", Look.PlayerNumber(worker.Player)), color, _prompts.HoldWord),
            Marker = new NextStopMarker(_root, color),
            Aim = new AimPreview(_root, color),
            Player = worker.Player,
          };
          _workers.Add(pair.Entity, parts);
        }
        var position = InterpolatedPosition(f, previous, alpha, pair.Entity);
        var dashing = worker.DashTicksLeft > 0;
        if (dashing && !parts.Dashing && running) {
          _sounds.PlayAt(Sound.Dash, position.x);
        }
        parts.Dashing = dashing;
        if (!running) {
          parts.HasDashed = false;
        } else if (dashing) {
          parts.HasDashed = true;
        }
        var cooldownTicks = Mathf.Max(1f, ShiftAssets.Worker(f).DashCooldownSeconds.AsFloat * f.UpdateRate);
        var dashReady = 1f - Mathf.Clamp01(worker.DashCooldownTicksLeft / cooldownTicks);
        parts.Visual.Update(position, Look.Flat(worker.Facing), dashing, dashReady, worker.Tote != EntityRef.None, worker.IsAiming, worker.IsSettingUp,
          worker.IsWorkingParts, deltaTime);
        ShowTarget(f, floor, parts.Visual.TargetFrame, worker, running);
        ShowAim(f, pair.Entity, parts.Aim, worker, running, time);
        ShowNextStop(f, shift, parts, worker, running, time, deltaTime);
        FillCard(f, pair.Entity, parts, worker, running);
        _cardOrder.Add(parts);
      }
      RemoveStale(_workers, v => {
        v.Visual.Destroy();
        v.Card.Destroy();
        v.Marker.Destroy();
        v.Aim.Destroy();
      });
      PlaceCards(camera, deltaTime);
    }

    void FillCard(Frame f, EntityRef entity, WorkerParts parts, Worker worker, bool running) {
      var index = Look.PlayerIndex(worker.Player);
      var seat = index < _seatOfPlayer.Length ? _seatOfPlayer[index] : null;
      if (seat == null) {
        parts.Card.Show(0, default, default, default, default, default);
        return;
      }
      var carry = WorkerActions.PreviewCarry(f, entity);
      var use = WorkerActions.PreviewUse(f, entity, pressed: true);
      var workVerb = _workVerbs.TryGetValue(worker.Target, out var verb) ? verb : null;
      var count = _prompts.Build(carry, use, workVerb, out var first, out var second);
      if (count == 0 && running && !parts.HasDashed && ShiftGlobals.Read(f).ClockTicks < DashHintSeconds * f.UpdateRate) {
        first = _prompts.DashLine;
        count = 1;
      }
      parts.Card.Show(count, first, second, _prompts.CarryFace(seat.Kind), _prompts.UseFace(seat.Kind), _prompts.DashFace(seat.Kind));
    }

    void PlaceCards(Camera camera, float deltaTime) {
      _cardOrder.Sort(ByPlayer);
      _prompts.BeginLayout();
      var canvasSize = new Vector2(_ui.ReferenceScreenWidth, _ui.ReferenceScreenHeight);
      foreach (var station in _stations.Values) {
        if (station.Kind == StationKind.Shelf) {
          var area = ShelfArea(camera, station);
          _prompts.Avoid(area, area);
        }
      }
      foreach (var parts in _cardOrder) {
        if (parts.Aim.Visible) {
          AvoidAim(camera, parts.Aim);
        }
      }
      foreach (var parts in _cardOrder) {
        var feet = _ui.ToCanvas(camera.WorldToScreenPoint(parts.Visual.Position));
        var head = _ui.ToCanvas(camera.WorldToScreenPoint(parts.Visual.Position + Vector3.up * (Look.WorkerHeight + 0.1f)));
        var target = _prompts.Place(feet, head, parts.Card.Size, canvasSize);
        parts.Card.Smoothed = Prompts.Smooth(parts.Card.Smoothed, target, parts.Card.Placed, deltaTime);
        parts.Card.Placed = true;
        parts.Card.PlaceAt(parts.Card.Smoothed, _ui.Scale, deltaTime);
      }
    }

    void AvoidAim(Camera camera, AimPreview aim) {
      var outline = ScreenPoint(camera, aim.Dot(0), Vector2.zero);
      var previous = outline;
      for (int i = 1; i < AimPreview.DotCount; i++) {
        var dot = ScreenPoint(camera, aim.Dot(i), Vector2.zero);
        outline = Grow(outline, dot);
        _prompts.Avoid(Grow(previous, dot), outline);
        previous = dot;
      }
      var marker = ScreenPoint(camera, aim.Marker, Vector2.one * AimMarkerAvoidPixels);
      _prompts.Avoid(Grow(previous, marker), Grow(outline, marker));
      if (aim.PointerShown) {
        var pointer = ScreenPoint(camera, aim.Pointer, Vector2.one * AimMarkerAvoidPixels);
        _prompts.Avoid(pointer, Grow(outline, pointer));
      }
    }

    Rect ShelfArea(Camera camera, StationVisual shelf) {
      var top = shelf.Height + Look.ToteHeight;
      var area = default(Rect);
      for (int i = 0; i < 8; i++) {
        var corner = new Vector3(shelf.Center.x + ((i & 1) == 0 ? -shelf.HalfSize.x : shelf.HalfSize.x), (i & 4) == 0 ? 0f : top,
          shelf.Center.y + ((i & 2) == 0 ? -shelf.HalfSize.y : shelf.HalfSize.y));
        var point = ScreenPoint(camera, corner, Vector2.zero);
        area = i == 0 ? point : Grow(area, point);
      }
      return Rect.MinMaxRect(area.xMin, area.yMin - ShelfLabelPixels, area.xMax, area.yMax + ShelfLabelPixels);
    }

    Rect ScreenPoint(Camera camera, Vector3 world, Vector2 halfSize) {
      var point = _ui.ToCanvas(camera.WorldToScreenPoint(world));
      var half = Vector2.Max(halfSize, Vector2.one * AimDotAvoidPixels);
      return new Rect(point - half, half * 2f);
    }

    static Rect Grow(Rect a, Rect b) => Rect.MinMaxRect(Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin), Mathf.Max(a.xMax, b.xMax),
      Mathf.Max(a.yMax, b.yMax));

    void ShowNextStop(Frame f, ShiftConfig shift, WorkerParts parts, Worker worker, bool running, float time, float deltaTime) {
      var stop = !running ? null : f.TryGet<Tote>(worker.Tote, out var tote) ? NextStopOf(shift, tote) : RackWhileNoToteExists(f);
      if (stop == null) {
        parts.Marker.Show(false, default, default, 0, time, deltaTime);
        return;
      }
      parts.Marker.Show(true, stop.FrontEdge, stop.Front, Look.PlayerIndex(worker.Player), time, deltaTime);
    }

    StationVisual RackWhileNoToteExists(Frame f) {
      if (f.ComponentCount<Tote>() > 0) {
        return null;
      }
      var first = default(Order);
      var found = false;
      foreach (var pair in f.GetComponentIterator<Order>()) {
        var order = pair.Component;
        if (order.Status == OrderStatus.Open && order.Filled < order.Quantity && (!found || order.DueTick < first.DueTick)) {
          first = order;
          found = true;
        }
      }
      return found && _rackByPartType.TryGetValue(first.PartType, out var rack) ? rack : null;
    }

    StationVisual NextStopOf(ShiftConfig shift, Tote tote) {
      var route = shift.PartTypes[tote.PartType].Route;
      if (tote.RouteStepsDone >= route.Length) {
        return _dock;
      }
      return _machineByIndex.TryGetValue(route[tote.RouteStepsDone], out var machine) ? machine : null;
    }

    void ShowTarget(Frame f, FloorConfig floor, TargetFrame frame, Worker worker, bool running) {
      var margin = TargetMargin + TargetMarginPerPlayer * Look.PlayerIndex(worker.Player);
      if (worker.IsAiming) {
        frame.Hide();
        return;
      }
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
      var at = f.Get<Transform2D>(e.Worker).Position;
      var position = Look.World(at, Look.WorkerHeight + 0.6f);
      _popups.Show(position, _text["refusal." + e.Reason], Look.Warn, 1.6f, Look.BodyTextSize);
      _sounds.PlayAt(Sound.Refused, at.X.AsFloat);
      if (_workers.TryGetValue(e.Worker, out var parts)) {
        parts.Visual.Refused();
      }
    }

    void ShowAim(Frame f, EntityRef entity, AimPreview preview, Worker worker, bool running, float time) {
      if (!running || !worker.IsAiming) {
        preview.Hide();
        return;
      }
      var aim = ToteThrows.Aim(f, entity);
      var from = Look.World(aim.From, Look.CarryHeight + AimLift);
      var arcEnd = Look.World(aim.Landing, ArcEndHeight(f, aim.Target));
      var caught = f.Has<Worker>(aim.Target);
      var marker = Look.World(aim.Landing, (caught ? 0f : arcEnd.y) + MarkerLift);
      var mark = caught ? AimMark.Caught : aim.IsSafe ? AimMark.Lands : AimMark.Breaks;
      preview.Show(from, arcEnd, marker, mark, time);
    }

    float FlightHeight(Frame f, Tote tote, Vector2 flat) {
      var from = Look.Flat(tote.FlightFrom);
      var to = Look.Flat(tote.FlightTo);
      var start = new Vector3(from.x, Look.CarryHeight + AimLift, from.y);
      var end = new Vector3(to.x, ArcEndHeight(f, tote.FlightTarget), to.y);
      return ThrowArc.Point(start, end, ThrowArc.Progress(from, to, flat)).y;
    }

    float SurfaceHeightAt(Vector2 flat) {
      var height = 0f;
      foreach (var station in _stations.Values) {
        var offset = flat - station.Center;
        if (Mathf.Abs(offset.x) <= station.HalfSize.x && Mathf.Abs(offset.y) <= station.HalfSize.y) {
          height = Mathf.Max(height, station.Height);
        }
      }
      return height;
    }

    float ArcEndHeight(Frame f, EntityRef target) {
      if (_stations.TryGetValue(target, out var station)) {
        return station.Height;
      }
      return f.Has<Worker>(target) ? Look.CarryHeight : 0f;
    }

    public void ShowThrown(EventToteThrown e) {
      if (_workers.TryGetValue(e.Worker, out var parts)) {
        parts.Visual.Threw();
        _sounds.PlayAt(Sound.Throw, parts.Visual.Position.x);
      }
    }

    public void ShowCaught(EventToteCaught e) {
      if (_workers.TryGetValue(e.Worker, out var parts)) {
        parts.Visual.Bump(2f);
        _sounds.PlayAt(Sound.Catch, parts.Visual.Position.x);
      }
      if (_totes.TryGetValue(e.Tote, out var tote)) {
        tote.Kick(3f);
      }
    }

    public void ShowLanded(EventToteLanded e) {
      _sounds.PlayAt(Sound.Land, e.Position.X.AsFloat);
      if (_stations.TryGetValue(e.Station, out var station)) {
        station.KickBody(2.5f);
      }
      if (_totes.TryGetValue(e.Tote, out var tote)) {
        tote.Kick(4f);
      }
    }

    public void ShowBroken(EventToteBroken e) {
      var at = Look.World(e.Position, ArcEndHeight(e.Game.Frames.Predicted, e.Struck));
      _bursts.Burst(at, Look.PartType(e.PartType), e.PartCount, Time.time);
      _sounds.PlayAt(Sound.Break, at.x);
      _popups.Show(at + Vector3.up * 0.4f, _text.Format("popup.broken", _text.Euros(-e.LostCents)), Look.Bad, 2.4f, Look.BigTextSize, 60f);
      if (_stations.TryGetValue(e.Struck, out var station)) {
        station.KickBody(3f);
      }
    }

    public Vector3 DockWorldPoint => _dock != null ? new Vector3(_dock.Center.x, _dock.Height + 0.5f, _dock.Center.y) : Vector3.zero;

    public void ShowAtDock(string message, Color color) {
      if (_dock == null) {
        return;
      }
      _popups.Show(DockWorldPoint, message, color, 2.6f, Look.BigTextSize, lift: DockMessageLiftPixels);
      _dock.KickBody(4f);
    }

    public int MachineHumsPlaying {
      get {
        var count = 0;
        foreach (var station in _stations.Values) {
          if (station.HumPlaying) {
            count++;
          }
        }
        return count;
      }
    }
  }
}
