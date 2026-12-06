namespace BottleneckShift.View {
  using Quantum;
  using UnityEngine;
  using UnityEngine.UI;

  public sealed class MachinePanel {
    const float RowHeight = 38f;
    const float TitleHeight = 46f;
    const float Padding = 6f;
    const float BarHeight = 44f;
    const float TextInset = 14f;
    const int DetailTextSize = 36;
    const float SlowBlinkPerSecond = 1.1f;
    const float BlockedPulsePerSecond = 0.6f;

    readonly ScreenText _text;
    readonly RectTransform _root;
    readonly Text _setFor;
    readonly Text _process;
    readonly Text _setup;
    readonly Image _setForBackground;
    readonly Image _bar;
    readonly Image _barFill;
    readonly Text _state;
    Punch _punch;
    string _stateKey;
    int _stateA = -1, _stateB = -1;
    int _setForShown = -1;
    int _processTicks = -1;
    int _setupTicks = -1;

    public float Width { get; }
    public float Height { get; }
    public RectTransform Rect => _root;

    public MachinePanel(UiKit ui, ScreenText text, string name, MachineReading reading, string[] widestValues) {
      _text = text;
      _root = UiKit.Rect(ui.StationLabels, "Machine panel " + name);
      var background = ui.Rounded(_root, "Background", Look.Panel);
      UiKit.Stretch(background.rectTransform);

      var y = -Padding;
      var title = Row(ui, "Name", text.Station(name), Look.TitleTextSize, Look.Text, true, ref y, TitleHeight);
      _process = Row(ui, "Process", "", DetailTextSize, Look.Text, false, ref y, RowHeight);
      _setup = Row(ui, "Setup", "", DetailTextSize, Look.TextDim, false, ref y, RowHeight);
      ShowDetails(reading);
      y -= 2f;
      _setForBackground = ui.Rounded(_root, "Set for background", Look.BarBack);
      UiKit.Place(_setForBackground.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(10f, RowHeight + 2f));
      _setFor = Row(ui, "Set for", "", DetailTextSize, Look.Text, true, ref y, RowHeight + 2f);
      y -= 4f;

      _bar = ui.Rounded(_root, "Bar", Look.BarBack);
      UiKit.Place(_bar.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(10f, BarHeight));
      _barFill = UiKit.Box(_bar.rectTransform, "Fill", Look.MachineRun);
      _barFill.rectTransform.anchorMin = Vector2.zero;
      _barFill.rectTransform.anchorMax = new Vector2(0f, 1f);
      _barFill.rectTransform.pivot = new Vector2(0f, 0.5f);
      _barFill.rectTransform.offsetMin = Vector2.zero;
      _barFill.rectTransform.offsetMax = Vector2.zero;
      _state = ui.Text(_bar.rectTransform, "State", Look.BodyTextSize, TextAnchor.MiddleCenter, Look.Text, bold: true);
      UiKit.Stretch(_state.rectTransform);
      y -= BarHeight + Padding;

      var widest = Mathf.Max(title.preferredWidth, _process.preferredWidth, _setup.preferredWidth);
      foreach (var value in widestValues) {
        _state.text = value;
        widest = Mathf.Max(widest, _state.preferredWidth);
        _setFor.text = value;
        widest = Mathf.Max(widest, _setFor.preferredWidth);
      }
      _state.text = "";
      _setFor.text = "";
      Width = Mathf.Ceil(widest + TextInset * 2f + Padding * 2f);
      Height = -y;
      UiKit.Place(_root, Vector2.zero, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(Width, Height));
      foreach (Transform child in _root) {
        var rect = (RectTransform)child;
        if (rect != background.rectTransform) {
          rect.sizeDelta = new Vector2(Width - Padding * 2f, rect.sizeDelta.y);
        }
      }
    }

    Text Row(UiKit ui, string name, string value, int size, Color color, bool bold, ref float y, float height) {
      var text = ui.Text(_root, name, size, TextAnchor.MiddleCenter, color, bold);
      UiKit.Place(text.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(10f, height));
      text.text = value;
      y -= height;
      return text;
    }

    public void Kick(float strength) => _punch.Kick(strength);

    void ShowDetails(MachineReading reading) {
      if (reading.ProcessTicks == _processTicks && reading.SetupTicks == _setupTicks) {
        return;
      }
      _processTicks = reading.ProcessTicks;
      _setupTicks = reading.SetupTicks;
      var seconds = _text.Seconds(reading.ProcessTicks, reading.TicksPerSecond);
      UiKit.Set(_process, _text.Format(reading.HandOperated ? "machine.processByHand" : "machine.process", seconds));
      UiKit.Set(_setup, _text.Format("machine.setup", _text.Seconds(reading.SetupTicks, reading.TicksPerSecond)));
    }

    public void Show(MachineReading reading, ShiftConfig shift, float time, float deltaTime) {
      ShowDetails(reading);
      if (reading.SetUpFor != _setForShown) {
        _setForShown = reading.SetUpFor;
        UiKit.Set(_setFor, _text.Format("machine.setFor", _text.PartType(shift.PartTypes[reading.SetUpFor].Name)));
      }
      var fill = 0f;
      var barColor = Look.BarBack;
      var barBack = Look.BarBack;
      var stateColor = Look.Text;
      var partShown = Mathf.Min(reading.PartsDone + 1, reading.Parts);
      switch (reading.Mood) {
        case MachineMood.Running when reading.HandOperated:
          SetState("machine.state.work", partShown, reading.Parts);
          fill = reading.PartProgress;
          barColor = Look.MachineRun;
          break;
        case MachineMood.Running:
          SetState("machine.state.run", partShown, reading.Parts);
          fill = reading.RunProgress;
          barColor = Look.MachineRun;
          break;
        case MachineMood.Paused:
          SetState("machine.state.paused", partShown, reading.Parts);
          stateColor = StationVisual.Blink(time, SlowBlinkPerSecond) ? Look.Warn : Look.Text;
          fill = reading.PartProgress;
          barColor = Look.Darker(Look.MachineRun, 0.6f);
          barBack = Look.Darker(Look.MachineRun, 0.3f);
          break;
        case MachineMood.Blocked:
          SetState("machine.state.blocked");
          fill = 1f;
          barColor = Color.Lerp(Look.MachineBlocked, Look.Darker(Look.MachineBlocked, 0.7f), StationVisual.Wave(time, BlockedPulsePerSecond));
          break;
        case MachineMood.SettingUp:
        case MachineMood.NeedsSetup:
          if (reading.Mood == MachineMood.SettingUp) {
            SetState("machine.state.setup", Mathf.FloorToInt(reading.SetupProgress * 100f));
          } else {
            SetState("machine.state.needsSetup");
            stateColor = StationVisual.Blink(time, SlowBlinkPerSecond) ? Look.Warn : Look.Text;
          }
          fill = reading.SetupProgress;
          barColor = Look.MachineSetup;
          barBack = Look.Darker(Look.MachineSetup, 0.3f);
          break;
        case MachineMood.Ready:
          SetState("machine.state.ready");
          barBack = Look.Darker(Look.MachineRun, StationVisual.Blink(time, SlowBlinkPerSecond) ? 0.45f : 0.3f);
          break;
        case MachineMood.WrongParts:
          SetState("machine.state.wrongStep");
          stateColor = Look.Bad;
          break;
        default:
          SetState("machine.state.empty");
          stateColor = Look.TextDim;
          break;
      }
      _setForBackground.color = Look.Darker(Look.PartType(reading.SetUpFor), 0.7f);
      _state.color = stateColor;
      _bar.color = barBack;
      _barFill.color = barColor;
      _barFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(fill), 1f);
      var punch = _punch.Update(deltaTime);
      _root.localScale = Vector3.one * (1f + punch * 0.12f);
    }

    void SetState(string key, int a = -1, int b = -1) {
      if (ReferenceEquals(_stateKey, key) && a == _stateA && b == _stateB) {
        return;
      }
      _stateKey = key;
      _stateA = a;
      _stateB = b;
      _state.text = a < 0 ? _text[key] : b < 0 ? _text.Format(key, a) : _text.Format(key, a, b);
    }

    public void Hide() => UiKit.Show(_root, false);

    public void Destroy() => Object.Destroy(_root.gameObject);
  }
}
