namespace BottleneckShift.View {
  using Quantum;
  using UnityEngine;
  using UnityEngine.UI;

  public sealed class StationVisual {
    const float FrontMarkDepth = 0.14f;
    const float BlockedBlinkPerSecond = 3f;

    readonly Transform _root;
    readonly Renderer _body;
    readonly Text _label;
    readonly MachinePanel _panel;
    readonly Vector3 _labelAnchor;

    public readonly float Height;
    public readonly Vector2 Center;
    public readonly Vector2 HalfSize;

    public StationVisual(Transform parent, UiKit ui, ScreenText text, Frame f, EntityRef entity, Station station, Vector2 center, StationSpec spec) {
      Center = center;
      HalfSize = Look.Flat(station.HalfSize);
      _root = Shapes.Group(parent, "Station " + spec.Name);
      _root.position = new Vector3(center.x, 0f, center.y);
      Height = HeightOf(station.Kind);
      var size = HalfSize * 2f;

      var bodyColor = station.Kind switch {
        StationKind.Rack => Look.Darker(Look.PartType(spec.PartType), 0.55f),
        StationKind.Dock => Look.Dock,
        _ => Look.MachineIdle,
      };
      var front = Look.Flat(station.Front);
      _body = Shapes.Box(_root, "Body", new Vector3(0f, Height / 2f, 0f), new Vector3(size.x, Height, size.y), bodyColor);
      AddFrontMark(front, size);

      var backSide = Mathf.Abs(front.x) > Mathf.Abs(front.y) ? -Mathf.Sign(front.x) : 0f;
      _labelAnchor = _root.position + new Vector3(backSide * HalfSize.x, Height, HalfSize.y);
      switch (station.Kind) {
        case StationKind.Rack:
          AddRawParts(spec.PartType, size);
          _label = BackSideLabel(ui, text.Station(spec.Name), Look.BodyTextSize, backSide);
          break;
        case StationKind.Dock:
          Shapes.Box(_root, "Bay", new Vector3(0f, Height + 0.01f, 0f), new Vector3(size.x * 0.8f, 0.02f, size.y * 0.9f), Look.Darker(Look.Dock, 0.6f));
          _label = BackSideLabel(ui, text.Station(spec.Name), Look.TitleTextSize, backSide);
          break;
        case StationKind.Machine:
          Shapes.Box(_root, "Plate", new Vector3(0f, Height + 0.01f, 0f), new Vector3(size.x * 0.7f, 0.02f, size.y * 0.7f), Look.Darker(Look.MachineIdle, 0.6f));
          var machine = f.Get<Machine>(entity);
          _panel = new MachinePanel(ui, text, spec.Name, machine.ProcessTimeTicks, machine.SetupTimeTicks, f.UpdateRate);
          break;
      }
    }

    static Text BackSideLabel(UiKit ui, string value, int size, float backSide) {
      var alignment = backSide < 0f ? TextAnchor.LowerRight : backSide > 0f ? TextAnchor.LowerLeft : TextAnchor.LowerCenter;
      var label = ui.Text(ui.StationLabels, "Label " + value, size, alignment, Look.Text, bold: true);
      label.rectTransform.pivot = new Vector2(0.5f - backSide / 2f, 0.5f);
      label.text = value;
      return label;
    }

    public static float HeightOf(StationKind kind) => kind switch {
      StationKind.Rack => Look.RackHeight,
      StationKind.Dock => Look.DockHeight,
      _ => Look.MachineHeight,
    };

    void AddFrontMark(Vector2 front, Vector2 size) {
      var alongX = Mathf.Abs(front.y) > Mathf.Abs(front.x);
      var offset = alongX ? HalfSize.y : HalfSize.x;
      var position = front * (offset + FrontMarkDepth / 2f + 0.02f);
      var markSize = alongX ? new Vector3(size.x, 0.02f, FrontMarkDepth) : new Vector3(FrontMarkDepth, 0.02f, size.y);
      Shapes.Box(_root, "Front", new Vector3(position.x, 0.01f, position.y), markSize, Look.FrontMark);
    }

    void AddRawParts(int partType, Vector2 size) {
      var color = Look.PartType(partType);
      for (int row = 0; row < 3; row++) {
        for (int column = 0; column < 2; column++) {
          var x = (column - 0.5f) * size.x * 0.45f;
          var z = (row - 1f) * size.y * 0.3f;
          Shapes.Box(_root, "Raw part", new Vector3(x, Height + 0.1f, z), new Vector3(0.3f, 0.2f, 0.3f), color);
        }
      }
    }

    public void UpdateLabels(Camera camera, UiKit ui) {
      if (_label != null) {
        ui.PinToWorld(_label.rectTransform, camera, _labelAnchor, new Vector2(0f, 6f));
      }
      if (_panel != null) {
        ui.PinToWorld(_panel.Rect, camera, _labelAnchor, new Vector2(0f, 6f));
      }
    }

    public void UpdateMachine(Frame f, Machine machine, ShiftConfig shift, ScreenText text) {
      var partName = text.PartType(shift.PartTypes[machine.SetUpFor].Name);
      var setFor = text.Format("machine.setFor", partName);
      var state = MachineStateOf(f, machine, shift, text);
      _panel.Update(setFor, Look.PartType(machine.SetUpFor), state.Text, state.Fill, state.BarColor);
      Shapes.Paint(_body, state.BodyColor);
    }

    readonly struct MachineState {
      public readonly string Text;
      public readonly float Fill;
      public readonly Color BarColor;
      public readonly Color BodyColor;

      public MachineState(string text, float fill, Color barColor, Color bodyColor) {
        Text = text;
        Fill = fill;
        BarColor = barColor;
        BodyColor = bodyColor;
      }
    }

    static MachineState MachineStateOf(Frame f, Machine machine, ShiftConfig shift, ScreenText text) {
      if (machine.InRun) {
        var batch = machine.ProcessTimeTicks > 0 ? machine.RunLengthTicks / machine.ProcessTimeTicks : 0;
        return new MachineState(text.Format("machine.state.run", machine.RunPartsDone, batch), machine.RunProgress.AsFloat, Look.MachineRun, Look.MachineRun);
      }
      if (machine.Blocked) {
        var blink = Mathf.PingPong(Time.time * BlockedBlinkPerSecond, 1f);
        return new MachineState(text["machine.state.blocked"], 1f, Look.MachineBlocked, Color.Lerp(Look.MachineBlocked, Look.Darker(Look.MachineBlocked, 0.5f), blink));
      }
      if (!f.Exists(machine.Tote)) {
        return new MachineState(text["machine.state.empty"], 0f, Look.BarBack, Look.MachineIdle);
      }
      var tote = f.Get<Tote>(machine.Tote);
      var route = shift.PartTypes[tote.PartType].Route;
      var atThisStep = tote.RouteStepsDone < route.Length && route[tote.RouteStepsDone] == machine.MachineIndex;
      if (!atThisStep) {
        return new MachineState(text["machine.state.wrongStep"], 0f, Look.BarBack, Look.MachineIdle);
      }
      if (machine.SetUpFor != tote.PartType) {
        var progress = machine.SetupTowards == tote.PartType ? machine.SetupProgress.AsFloat : 0f;
        var settingUp = machine.SetupAdvancedOnTick >= f.Number - 1;
        return new MachineState(text.Format("machine.state.setup", Mathf.FloorToInt(progress * 100f)), progress, Look.MachineSetup,
          settingUp ? Look.MachineSetup : Look.MachineIdle);
      }
      return new MachineState(text["machine.state.ready"], 0f, Look.BarBack, Look.MachineIdle);
    }

    public void Destroy() {
      Object.Destroy(_root.gameObject);
      if (_label != null) {
        Object.Destroy(_label.gameObject);
      }
      _panel?.Destroy();
    }
  }
}
