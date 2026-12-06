namespace BottleneckShift.View {
  using Quantum;
  using UnityEngine;
  using UnityEngine.UI;

  public sealed class StationVisual {
    const float FrontMarkDepth = 0.14f;
    const float BlockedPulsePerSecond = 0.6f;
    const float SetupTickSeconds = 0.25f;
    const float BlockedReminderSeconds = 12f;
    const float HumVolume = 0.55f;
    const float HumFadePerSecond = 2.5f;
    const float FinishFlashSeconds = 0.45f;
    const float SignSize = 76f;
    const float SignLiftPixels = 10f;
    const float BadgeLiftMetres = 0.55f;

    readonly Transform _root;
    readonly Transform _bodyGroup;
    readonly Renderer _body;
    readonly Renderer _tooling;
    readonly Renderer _frontMark;
    readonly Text _label;
    readonly PartTile _sign;
    readonly MachinePanel _panel;
    readonly MachineBadge _badge;
    readonly MachineMotion _motion;
    readonly StackLight _light;
    readonly Sounds _sounds;
    readonly AudioSource _hum;
    readonly Vector3 _labelAnchor;
    readonly Vector2 _labelLift;
    readonly Vector3 _badgeAnchor;
    readonly float _backSide;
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

    public MachinePanel Panel => _panel;
    public MachineBadge Badge => _badge;
    public MachineMood Mood => _mood;

    public StationVisual(Transform parent, UiKit ui, ScreenText text, Frame f, EntityRef entity, Station station, Vector2 center, StationSpec spec,
      Sounds sounds, string[] panelValues) {
      Center = center;
      HalfSize = Look.Flat(station.HalfSize);
      Front = Look.Flat(station.Front);
      Kind = station.Kind;
      _sounds = sounds;
      _root = Shapes.Group(parent, "Station " + spec.Name);
      _root.position = new Vector3(center.x, 0f, center.y);
      _bodyGroup = Shapes.Group(_root, "Body group");
      Height = HeightOf(station.Kind);
      var size = HalfSize * 2f;

      if (station.Kind == StationKind.Shelf) {
        _body = AddBench(size, ShiftAssets.Floor(f).ToteSize.AsFloat);
      } else {
        var bodyColor = station.Kind switch {
          StationKind.Rack => Look.Darker(Look.PartType(spec.PartType), 0.55f),
          StationKind.Dock => Look.Dock,
          _ => Look.MachineIdle,
        };
        _body = Shapes.Box(_bodyGroup, "Body", new Vector3(0f, Height / 2f, 0f), new Vector3(size.x, Height, size.y), bodyColor);
        _frontMark = AddFrontMark(Front, size);
      }

      _backSide = Mathf.Abs(Front.x) > Mathf.Abs(Front.y) ? -Mathf.Sign(Front.x) : 0f;
      var labelBelow = station.Kind == StationKind.Shelf;
      _labelAnchor = labelBelow
        ? _root.position + new Vector3(0f, 0f, -HalfSize.y)
        : _root.position + new Vector3(_backSide * HalfSize.x, Height, HalfSize.y);
      _labelLift = labelBelow ? new Vector2(0f, -2f) : new Vector2(0f, 6f);
      _badgeAnchor = _root.position + new Vector3(0f, Height + BadgeLiftMetres, HalfSize.y);
      switch (station.Kind) {
        case StationKind.Rack:
          AddRawParts(spec.PartType, size);
          _label = BackSideLabel(ui, text.Station(spec.Name), Look.BodyTextSize, _backSide);
          _sign = Sign(ui, spec.Name);
          _sign.Show(spec.PartType, 0f);
          break;
        case StationKind.Dock:
          Shapes.Box(_bodyGroup, "Bay", new Vector3(0f, Height + 0.01f, 0f), new Vector3(size.x * 0.8f, 0.02f, size.y * 0.9f), Look.Darker(Look.Dock, 0.6f));
          _label = BackSideLabel(ui, text.Station(spec.Name), Look.TitleTextSize, _backSide);
          _sign = Sign(ui, spec.Name);
          _sign.ShowGlyph(Glyph.Truck, Look.Text);
          _sign.SetFrame(Look.Finished);
          _sign.SetTile(Look.Dock);
          break;
        case StationKind.Shelf:
          _label = ui.Text(ui.StationLabels, "Label " + spec.Name, Look.BodyTextSize, TextAnchor.UpperCenter, Look.Text, bold: true);
          _label.text = text["station.Shelf"];
          break;
        case StationKind.Machine:
          var machine = f.Get<Machine>(entity);
          var reading = MachineReading.Read(f, entity, ShiftAssets.Shift(f));
          _tooling = Shapes.Box(_bodyGroup, "Tooling", new Vector3(0f, Height + 0.04f, size.y / 2f - 0.12f), new Vector3(size.x * 0.5f, 0.08f, 0.14f),
            Look.Darker(Look.PartType(machine.SetUpFor), 0.75f));
          _motion = new MachineMotion(_bodyGroup, spec.Name, size, Height);
          _light = new StackLight(_bodyGroup, new Vector3(size.x / 2f - 0.12f, Height, -size.y / 2f + 0.12f));
          _panel = new MachinePanel(ui, text, spec.Name, reading, panelValues);
          _badge = new MachineBadge(ui, spec.Name);
          _hum = sounds.CreateLoop("Hum " + spec.Name);
          _humPitch = Look.HumPitch(machine.MachineIndex);
          break;
      }
    }

    PartTile Sign(UiKit ui, string name) {
      var sign = new PartTile(ui, ui.StationLabels, "Sign " + name, SignSize);
      sign.Rect.pivot = new Vector2(0.5f - _backSide / 2f, 0f);
      return sign;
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
      StationKind.Shelf => Look.ShelfHeight,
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

    Renderer AddBench(Vector2 size, float toteSize) {
      const float topThickness = 0.08f;
      const float leg = 0.08f;
      const float legInset = 0.06f;
      const float lowerBoardHeight = 0.18f;
      const float spotLine = 0.035f;
      var top = Shapes.Box(_bodyGroup, "Top", new Vector3(0f, Height - topThickness / 2f, 0f), new Vector3(size.x, topThickness, size.y), Look.Shelf);
      var legX = size.x / 2f - legInset - leg / 2f;
      var legZ = size.y / 2f - legInset - leg / 2f;
      var legHeight = Height - topThickness;
      foreach (var x in new[] { -legX, legX }) {
        foreach (var z in new[] { -legZ, legZ }) {
          Shapes.Box(_bodyGroup, "Leg", new Vector3(x, legHeight / 2f, z), new Vector3(leg, legHeight, leg), Look.Darker(Look.Shelf, 0.7f));
        }
      }
      Shapes.Box(_bodyGroup, "Lower board", new Vector3(0f, lowerBoardHeight, 0f), new Vector3(size.x - 2f * legInset, 0.04f, size.y - 2f * legInset),
        Look.Darker(Look.Shelf, 0.8f));
      var spot = Shapes.Group(_bodyGroup, "Tote spot");
      spot.localPosition = new Vector3(0f, Height + 0.004f, 0f);
      var half = toteSize / 2f + spotLine;
      foreach (var side in new[] { -1f, 1f }) {
        Shapes.Box(spot, "Spot edge", new Vector3(0f, 0f, side * (half - spotLine / 2f)), new Vector3(half * 2f, 0.008f, spotLine), Look.ShelfSpot);
        Shapes.Box(spot, "Spot edge", new Vector3(side * (half - spotLine / 2f), 0f, 0f), new Vector3(spotLine, 0.008f, half * 2f), Look.ShelfSpot);
      }
      return top;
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

    public void UpdateLabel(Camera camera, UiKit ui, bool clean) {
      if (_label != null) {
        UiKit.Show(_label, !clean);
        if (!clean) {
          ui.PinToWorld(_label.rectTransform, camera, _labelAnchor, _labelLift);
        }
      }
      if (_sign != null) {
        UiKit.Show(_sign.Rect, clean);
        if (clean) {
          ui.PinToWorld(_sign.Rect, camera, _labelAnchor, new Vector2(0f, SignLiftPixels));
        }
      }
    }

    public Vector2 PanelScreenAnchor(Camera camera, UiKit ui) => ui.ToCanvas(camera.WorldToScreenPoint(_labelAnchor)) + new Vector2(0f, 6f);

    public Vector2 BadgeScreenAnchor(Camera camera, UiKit ui) => ui.ToCanvas(camera.WorldToScreenPoint(_badgeAnchor));

    public void PlacePanel(Vector2 canvasBottomCenter, UiKit ui) {
      _panel.Rect.position = new Vector3(canvasBottomCenter.x * ui.Scale, canvasBottomCenter.y * ui.Scale, 0f);
      UiKit.Show(_panel.Rect, true);
    }

    public void UpdateStation(float deltaTime) {
      var punch = _punch.Update(deltaTime);
      _bodyGroup.localScale = new Vector3(1f + punch * 0.06f, 1f - punch * 0.08f, 1f + punch * 0.06f);
    }

    public void UpdateMachine(MachineReading reading, ShiftConfig shift, bool running, bool clean, float time, float deltaTime) {
      var mood = reading.Mood;
      Cue(reading, running, time);

      var toolingColor = Look.PartType(reading.SetUpFor);
      if (mood == MachineMood.SettingUp || (mood == MachineMood.NeedsSetup && reading.SetupHeadsForTote)) {
        toolingColor = Color.Lerp(toolingColor, Look.PartType(reading.TotePartType), reading.SetupProgress);
      }
      Shapes.Paint(_tooling, Look.Darker(toolingColor, 0.8f));

      var flash = Mathf.Clamp01((_flashUntil - time) / FinishFlashSeconds);
      Shapes.Paint(_body, Color.Lerp(BodyColor(mood, time), Color.white, flash * 0.6f));
      _light.Show(mood, time);
      _motion.Update(mood == MachineMood.Running, mood == MachineMood.SettingUp, deltaTime, time);
      UpdateStation(deltaTime);
      UpdateHum(mood == MachineMood.Running, deltaTime);
      if (clean) {
        _panel.Hide();
        _badge.Show(reading, time, deltaTime);
      } else {
        _badge.Hide();
        _panel.Show(reading, shift, time, deltaTime);
      }
    }

    void Cue(MachineReading reading, bool running, float time) {
      var mood = reading.Mood;
      var partsDone = mood == MachineMood.Running || mood == MachineMood.Paused ? reading.PartsDone : 0;
      if (!_known) {
        _known = true;
        _mood = mood;
        _setUpFor = reading.SetUpFor;
        _partsDone = partsDone;
        return;
      }
      var x = Center.x;
      if (running) {
        if (mood == MachineMood.Running && _mood != MachineMood.Running) {
          _sounds.PlayAt(Sound.RunStart, x);
          Kick(2f, 2f);
        }
        if (mood == MachineMood.Running && partsDone > _partsDone) {
          _sounds.PlayAt(Sound.PartDone, x, 1f + 0.08f * partsDone);
          _punch.Kick(0.8f);
          _badge.Kick(1.2f);
        }
        if (mood == MachineMood.Blocked && _mood != MachineMood.Blocked) {
          _sounds.PlayAt(Sound.RunDone, x);
          Kick(3.5f, 3f);
          _flashUntil = time + FinishFlashSeconds;
          _blockedSince = time;
          _reminded = false;
        }
        if (mood == MachineMood.Blocked && !_reminded && time - _blockedSince >= BlockedReminderSeconds) {
          _reminded = true;
          _sounds.PlayAt(Sound.BlockedReminder, x);
          _panel.Kick(2f);
          _badge.Kick(2f);
        }
        if (mood == MachineMood.SettingUp && time >= _setupTickAt) {
          _setupTickAt = time + SetupTickSeconds;
          _sounds.PlayAt(Sound.SetupTick, x);
        }
        if (reading.SetUpFor != _setUpFor) {
          _sounds.PlayAt(Sound.SetupDone, x);
          Kick(2.5f, 3f);
        }
      }
      _mood = mood;
      _setUpFor = reading.SetUpFor;
      _partsDone = partsDone;
    }

    void Kick(float body, float panel) {
      _punch.Kick(body);
      _panel.Kick(panel);
      _badge.Kick(panel);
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

    public void Destroy() {
      Object.Destroy(_root.gameObject);
      if (_label != null) {
        Object.Destroy(_label.gameObject);
      }
      _sign?.Destroy();
      _panel?.Destroy();
      _badge?.Destroy();
      if (_hum != null) {
        Object.Destroy(_hum.gameObject);
      }
    }
  }
}
