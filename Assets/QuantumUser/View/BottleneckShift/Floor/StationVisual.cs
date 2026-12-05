namespace BottleneckShift.View {
  using Quantum;
  using UnityEngine;
  using UnityEngine.UI;

  public enum MachineMood {
    Empty,
    Ready,
    WrongParts,
    NeedsSetup,
    SettingUp,
    Running,
    Paused,
    Blocked
  }

  public sealed class StationVisual {
    const float FrontMarkDepth = 0.14f;
    const float SlowBlinkPerSecond = 1.1f;
    const float BlockedPulsePerSecond = 0.6f;
    const float SetupTickSeconds = 0.25f;
    const float BlockedReminderSeconds = 12f;
    const float HumVolume = 0.55f;
    const float HumFadePerSecond = 2.5f;
    const float FinishFlashSeconds = 0.45f;

    readonly Transform _root;
    readonly Transform _bodyGroup;
    readonly Renderer _body;
    readonly Renderer _tooling;
    readonly Renderer _frontMark;
    readonly Text _label;
    readonly MachinePanel _panel;
    readonly MachineMotion _motion;
    readonly StackLight _light;
    readonly Sounds _sounds;
    readonly AudioSource _hum;
    readonly ScreenText _text;
    readonly Vector3 _labelAnchor;
    readonly float _humPitch;

    public readonly StationKind Kind;
    public readonly float Height;
    public readonly Vector2 Center;
    public readonly Vector2 HalfSize;
    public readonly Vector2 Front;

    bool _known;
    MachineMood _mood;
    int _setUpFor;
    int _partsDone;
    float _setupTickAt;
    float _blockedSince;
    bool _reminded;
    float _flashUntil;
    float _humLevel;
    Punch _punch;
    string _stateText;
    string _stateKey;
    int _stateA = -1, _stateB = -1;
    int _setForShown = -1;
    string _setForText;
    int _processTicks;
    int _setupTicks;

    public MachinePanel Panel => _panel;
    public MachineMood Mood => _mood;

    public StationVisual(Transform parent, UiKit ui, ScreenText text, Frame f, EntityRef entity, Station station, Vector2 center, StationSpec spec,
      Sounds sounds, string[] panelValues) {
      Center = center;
      HalfSize = Look.Flat(station.HalfSize);
      Front = Look.Flat(station.Front);
      Kind = station.Kind;
      _text = text;
      _sounds = sounds;
      _root = Shapes.Group(parent, "Station " + spec.Name);
      _root.position = new Vector3(center.x, 0f, center.y);
      _bodyGroup = Shapes.Group(_root, "Body group");
      Height = HeightOf(station.Kind);
      var size = HalfSize * 2f;

      var bodyColor = station.Kind switch {
        StationKind.Rack => Look.Darker(Look.PartType(spec.PartType), 0.55f),
        StationKind.Dock => Look.Dock,
        _ => Look.MachineIdle,
      };
      _body = Shapes.Box(_bodyGroup, "Body", new Vector3(0f, Height / 2f, 0f), new Vector3(size.x, Height, size.y), bodyColor);
      _frontMark = AddFrontMark(Front, size);

      var backSide = Mathf.Abs(Front.x) > Mathf.Abs(Front.y) ? -Mathf.Sign(Front.x) : 0f;
      _labelAnchor = _root.position + new Vector3(backSide * HalfSize.x, Height, HalfSize.y);
      switch (station.Kind) {
        case StationKind.Rack:
          AddRawParts(spec.PartType, size);
          _label = BackSideLabel(ui, text.Station(spec.Name), Look.BodyTextSize, backSide);
          break;
        case StationKind.Dock:
          Shapes.Box(_bodyGroup, "Bay", new Vector3(0f, Height + 0.01f, 0f), new Vector3(size.x * 0.8f, 0.02f, size.y * 0.9f), Look.Darker(Look.Dock, 0.6f));
          _label = BackSideLabel(ui, text.Station(spec.Name), Look.TitleTextSize, backSide);
          break;
        case StationKind.Machine:
          var machine = f.Get<Machine>(entity);
          _tooling = Shapes.Box(_bodyGroup, "Tooling", new Vector3(0f, Height + 0.04f, size.y / 2f - 0.12f), new Vector3(size.x * 0.5f, 0.08f, 0.14f),
            Look.Darker(Look.PartType(machine.SetUpFor), 0.75f));
          _motion = new MachineMotion(_bodyGroup, spec.Name, size, Height);
          _light = new StackLight(_bodyGroup, new Vector3(size.x / 2f - 0.12f, Height, -size.y / 2f + 0.12f));
          var process = ProcessText(machine, f.UpdateRate);
          var setup = SetupText(machine, f.UpdateRate);
          _processTicks = machine.ProcessTimeTicks;
          _setupTicks = machine.SetupTimeTicks;
          _panel = new MachinePanel(ui, text, spec.Name, process, setup, panelValues);
          _hum = sounds.CreateLoop("Hum " + spec.Name);
          _humPitch = Look.HumPitch(machine.MachineIndex);
          break;
      }
    }

    string ProcessText(Machine machine, int ticksPerSecond) =>
      _text.Format(machine.HandOperated ? "machine.processByHand" : "machine.process", _text.Seconds(machine.ProcessTimeTicks, ticksPerSecond));

    string SetupText(Machine machine, int ticksPerSecond) => _text.Format("machine.setup", _text.Seconds(machine.SetupTimeTicks, ticksPerSecond));

    void UpdateDetails(Machine machine, int ticksPerSecond) {
      if (machine.ProcessTimeTicks == _processTicks && machine.SetupTimeTicks == _setupTicks) {
        return;
      }
      _processTicks = machine.ProcessTimeTicks;
      _setupTicks = machine.SetupTimeTicks;
      _panel.SetDetails(ProcessText(machine, ticksPerSecond), SetupText(machine, ticksPerSecond));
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

    public Vector2 FrontEdge => Center + Front * (Mathf.Abs(Front.x) * HalfSize.x + Mathf.Abs(Front.y) * HalfSize.y);

    Renderer AddFrontMark(Vector2 front, Vector2 size) {
      var alongX = Mathf.Abs(front.y) > Mathf.Abs(front.x);
      var offset = alongX ? HalfSize.y : HalfSize.x;
      var position = front * (offset + FrontMarkDepth / 2f + 0.02f);
      var markSize = alongX ? new Vector3(size.x, 0.02f, FrontMarkDepth) : new Vector3(FrontMarkDepth, 0.02f, size.y);
      return Shapes.Box(_root, "Front", new Vector3(position.x, 0.01f, position.y), markSize, Look.FrontMark);
    }

    void AddRawParts(int partType, Vector2 size) {
      for (int row = 0; row < 3; row++) {
        for (int column = 0; column < 2; column++) {
          var x = (column - 0.5f) * size.x * 0.45f;
          var z = (row - 1f) * size.y * 0.3f;
          var part = Shapes.Box(_bodyGroup, "Raw part", new Vector3(x, Height + 0.1f, z), new Vector3(0.3f, 0.2f, 0.3f), Look.RawSteel);
          part.transform.localRotation = Quaternion.Euler(0f, row * 13f + column * 29f, 0f);
          Shapes.Box(_bodyGroup, "Tag", new Vector3(x, Height + 0.205f, z), new Vector3(0.14f, 0.01f, 0.14f), Look.PartType(partType));
        }
      }
    }

    public void KickBody(float strength) => _punch.Kick(strength);

    public void UpdateLabel(Camera camera, UiKit ui) {
      if (_label != null) {
        ui.PinToWorld(_label.rectTransform, camera, _labelAnchor, new Vector2(0f, 6f));
      }
    }

    public Vector2 PanelScreenAnchor(Camera camera, UiKit ui) => ui.ToCanvas(camera.WorldToScreenPoint(_labelAnchor)) + new Vector2(0f, 6f);

    public void PlacePanel(Vector2 canvasBottomCenter, UiKit ui) {
      _panel.Rect.position = new Vector3(canvasBottomCenter.x * ui.Scale, canvasBottomCenter.y * ui.Scale, 0f);
      UiKit.Show(_panel.Rect, true);
    }

    public void UpdateStation(float deltaTime) {
      var punch = _punch.Update(deltaTime);
      _bodyGroup.localScale = new Vector3(1f + punch * 0.06f, 1f - punch * 0.08f, 1f + punch * 0.06f);
    }

    public void UpdateMachine(Frame f, Machine machine, ShiftConfig shift, bool running, float time, float deltaTime) {
      var mood = MoodOf(f, machine, shift);
      Cue(machine, mood, running, time);

      var toteType = f.TryGet<Tote>(machine.Tote, out var tote) ? tote.PartType : -1;
      var toolingColor = Look.PartType(machine.SetUpFor);
      if (mood == MachineMood.SettingUp || (mood == MachineMood.NeedsSetup && machine.SetupTowards == toteType)) {
        toolingColor = Color.Lerp(toolingColor, Look.PartType(toteType), machine.SetupProgress.AsFloat);
      }
      Shapes.Paint(_tooling, Look.Darker(toolingColor, 0.8f));

      var flash = Mathf.Clamp01((_flashUntil - time) / FinishFlashSeconds);
      Shapes.Paint(_body, Color.Lerp(BodyColor(mood, time), Color.white, flash * 0.6f));
      _light.Show(mood, time);
      _motion.Update(mood == MachineMood.Running, mood == MachineMood.SettingUp, deltaTime, time);
      UpdateStation(deltaTime);
      UpdateHum(mood == MachineMood.Running, deltaTime);
      UpdateDetails(machine, f.UpdateRate);
      UpdatePanel(machine, shift, mood, time, deltaTime);
    }

    void Cue(Machine machine, MachineMood mood, bool running, float time) {
      var partsDone = machine.InRun ? machine.RunPartsDone : 0;
      if (!_known) {
        _known = true;
        _mood = mood;
        _setUpFor = machine.SetUpFor;
        _partsDone = partsDone;
        return;
      }
      var x = Center.x;
      if (running) {
        if (mood == MachineMood.Running && _mood != MachineMood.Running) {
          _sounds.PlayAt(Sound.RunStart, x);
          _punch.Kick(2f);
          _panel.Kick(2f);
        }
        if (mood == MachineMood.Running && partsDone > _partsDone) {
          _sounds.PlayAt(Sound.PartDone, x, 1f + 0.08f * partsDone);
          _punch.Kick(0.8f);
        }
        if (mood == MachineMood.Blocked && _mood != MachineMood.Blocked) {
          _sounds.PlayAt(Sound.RunDone, x);
          _punch.Kick(3.5f);
          _panel.Kick(3f);
          _flashUntil = time + FinishFlashSeconds;
          _blockedSince = time;
          _reminded = false;
        }
        if (mood == MachineMood.Blocked && !_reminded && time - _blockedSince >= BlockedReminderSeconds) {
          _reminded = true;
          _sounds.PlayAt(Sound.BlockedReminder, x);
          _panel.Kick(2f);
        }
        if (mood == MachineMood.SettingUp && time >= _setupTickAt) {
          _setupTickAt = time + SetupTickSeconds;
          _sounds.PlayAt(Sound.SetupTick, x);
        }
        if (machine.SetUpFor != _setUpFor) {
          _sounds.PlayAt(Sound.SetupDone, x);
          _punch.Kick(2.5f);
          _panel.Kick(3f);
        }
      }
      _mood = mood;
      _setUpFor = machine.SetUpFor;
      _partsDone = partsDone;
    }

    void UpdateHum(bool on, float deltaTime) {
      var target = on ? HumVolume : 0f;
      _humLevel = Mathf.MoveTowards(_humLevel, target, HumFadePerSecond * deltaTime);
      var volume = _humLevel * _sounds.Level;
      if (volume > 0.0001f) {
        if (!_hum.isPlaying) {
          _hum.pitch = _humPitch;
          _hum.Play();
        }
        _hum.volume = volume;
      } else if (_hum.isPlaying) {
        _hum.Stop();
      }
    }

    public bool HumPlaying => _hum != null && _hum.isPlaying;

    static MachineMood MoodOf(Frame f, Machine machine, ShiftConfig shift) {
      if (machine.InRun) {
        return !machine.HandOperated || machine.RunAdvancedOnTick >= f.Number - 1 ? MachineMood.Running : MachineMood.Paused;
      }
      if (machine.Blocked) {
        return MachineMood.Blocked;
      }
      if (!f.TryGet<Tote>(machine.Tote, out var tote)) {
        return MachineMood.Empty;
      }
      var route = shift.PartTypes[tote.PartType].Route;
      var atThisStep = tote.RouteStepsDone < route.Length && route[tote.RouteStepsDone] == machine.MachineIndex;
      if (!atThisStep) {
        return MachineMood.WrongParts;
      }
      if (machine.SetUpFor != tote.PartType) {
        return machine.SetupAdvancedOnTick >= f.Number - 1 ? MachineMood.SettingUp : MachineMood.NeedsSetup;
      }
      return MachineMood.Ready;
    }

    static Color BodyColor(MachineMood mood, float time) {
      switch (mood) {
        case MachineMood.Running:
          return Color.Lerp(Look.MachineIdle, Look.MachineRun, 0.7f);
        case MachineMood.Paused:
          return Color.Lerp(Look.MachineIdle, Look.MachineRun, 0.25f);
        case MachineMood.SettingUp:
          return Color.Lerp(Look.MachineIdle, Look.MachineSetup, 0.6f);
        case MachineMood.Blocked:
          return Color.Lerp(Look.MachineIdle, Look.MachineBlocked, 0.45f + 0.2f * Wave(time, BlockedPulsePerSecond));
        default:
          return Look.MachineIdle;
      }
    }

    public static float Wave(float time, float perSecond) => 0.5f + 0.5f * Mathf.Sin(time * perSecond * Mathf.PI * 2f);

    public static bool Blink(float time, float perSecond) => Mathf.Repeat(time * perSecond, 1f) < 0.55f;

    void UpdatePanel(Machine machine, ShiftConfig shift, MachineMood mood, float time, float deltaTime) {
      if (machine.SetUpFor != _setForShown) {
        _setForShown = machine.SetUpFor;
        _setForText = _text.Format("machine.setFor", _text.PartType(shift.PartTypes[machine.SetUpFor].Name));
      }
      var fill = 0f;
      var barColor = Look.BarBack;
      var barBack = Look.BarBack;
      var stateColor = Look.Text;
      switch (mood) {
        case MachineMood.Running when machine.HandOperated:
          SetState("machine.state.work", Mathf.Min(machine.RunPartsDone + 1, machine.RunParts), machine.RunParts);
          fill = machine.PartProgress.AsFloat;
          barColor = Look.MachineRun;
          break;
        case MachineMood.Running:
          SetState("machine.state.run", Mathf.Min(machine.RunPartsDone + 1, machine.RunParts), machine.RunParts);
          fill = machine.RunProgress.AsFloat;
          barColor = Look.MachineRun;
          break;
        case MachineMood.Paused:
          SetState("machine.state.paused", Mathf.Min(machine.RunPartsDone + 1, machine.RunParts), machine.RunParts);
          stateColor = Blink(time, SlowBlinkPerSecond) ? Look.Warn : Look.Text;
          fill = machine.PartProgress.AsFloat;
          barColor = Look.Darker(Look.MachineRun, 0.6f);
          barBack = Look.Darker(Look.MachineRun, 0.3f);
          break;
        case MachineMood.Blocked:
          SetState("machine.state.blocked");
          fill = 1f;
          barColor = Color.Lerp(Look.MachineBlocked, Look.Darker(Look.MachineBlocked, 0.7f), Wave(time, BlockedPulsePerSecond));
          break;
        case MachineMood.SettingUp:
        case MachineMood.NeedsSetup:
          var progress = machine.SetupProgress.AsFloat;
          if (mood == MachineMood.SettingUp) {
            SetState("machine.state.setup", Mathf.FloorToInt(progress * 100f));
          } else {
            SetState("machine.state.needsSetup");
            stateColor = Blink(time, SlowBlinkPerSecond) ? Look.Warn : Look.Text;
          }
          fill = progress;
          barColor = Look.MachineSetup;
          barBack = Look.Darker(Look.MachineSetup, 0.3f);
          break;
        case MachineMood.Ready:
          SetState("machine.state.ready");
          barBack = Look.Darker(Look.MachineRun, Blink(time, SlowBlinkPerSecond) ? 0.45f : 0.3f);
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
      _panel.Update(_setForText, Look.PartType(machine.SetUpFor), _stateText, stateColor, fill, barColor, barBack, deltaTime);
    }

    void SetState(string key, int a = -1, int b = -1) {
      if (ReferenceEquals(_stateKey, key) && a == _stateA && b == _stateB) {
        return;
      }
      _stateKey = key;
      _stateA = a;
      _stateB = b;
      _stateText = a < 0 ? _text[key] : b < 0 ? _text.Format(key, a) : _text.Format(key, a, b);
    }

    public void Destroy() {
      Object.Destroy(_root.gameObject);
      if (_label != null) {
        Object.Destroy(_label.gameObject);
      }
      _panel?.Destroy();
      if (_hum != null) {
        Object.Destroy(_hum.gameObject);
      }
    }
  }
}
