namespace BottleneckShift.View {
  using UnityEngine;
  using UnityEngine.UI;

  public sealed class MachineBadge {
    public const float DialSize = 132f;
    const float PointerHeight = 18f;
    const float PointerWidth = 30f;
    const float IconSize = 74f;
    const float ChipSize = 58f;
    const float ChipGlyphSize = 38f;
    const float HandSize = 52f;
    const float TileSize = 54f;
    const float TickWidth = 6f;
    const float RingWidthShare = 1f - Icons.RingInnerRadius;
    const int MaxTicks = 12;
    const float TurnSeconds = 0.3f;
    const float BlinkPerSecond = 1.1f;
    const float PulsePerSecond = 1.4f;

    public static readonly float Width = DialSize + 2f * (HandSize + 8f);
    public static readonly float Height = DialSize + PointerHeight;

    readonly Icons _icons;
    readonly RectTransform _root;
    readonly RectTransform _body;
    readonly Image _pointer;
    readonly Image _track;
    readonly Image _fill;
    readonly Image[] _ticks = new Image[MaxTicks];
    readonly Image _icon;
    readonly Image _chip;
    readonly Image _chipGlyph;
    readonly PartTile _toteTile;
    readonly Image[] _hands = new Image[MachineReading.MaxHands];
    readonly Image[] _handBacks = new Image[MachineReading.MaxHands];
    int _ticksShown = -1;
    int _iconShown = -1;
    int _turnTo = -1;
    float _turnStarted;
    Punch _punch;

    public RectTransform Rect => _root;

    public MachineBadge(UiKit ui, string name) {
      _icons = ui.Icons;
      _root = UiKit.Place(UiKit.Rect(ui.StationLabels, "Machine badge " + name), Vector2.zero, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(Width, Height));
      _body = UiKit.Place(UiKit.Rect(_root, "Body"), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(Width, Height));
      _pointer = Shape(_body, "Pointer", Glyph.Pointer, new Vector2(0f, PointerHeight / 2f), new Vector2(PointerWidth, PointerHeight), Look.PanelSolid);
      var dialCentre = new Vector2(0f, PointerHeight + DialSize / 2f);
      Shape(_body, "Dial", Glyph.Disc, dialCentre, Vector2.one * DialSize, Look.PanelSolid);
      _track = Shape(_body, "Track", Glyph.Ring, dialCentre, Vector2.one * DialSize, Look.BarBack);
      _fill = Shape(_body, "Fill", Glyph.Ring, dialCentre, Vector2.one * DialSize, Look.MachineRun);
      _fill.type = Image.Type.Filled;
      _fill.fillMethod = Image.FillMethod.Radial360;
      _fill.fillOrigin = (int)Image.Origin360.Top;
      _fill.fillClockwise = true;
      var tickLength = DialSize / 2f * RingWidthShare + 4f;
      var tickRadius = DialSize / 2f * (1f - RingWidthShare / 2f);
      for (int i = 0; i < MaxTicks; i++) {
        var tick = UiKit.Box(_body, "Tick", Look.PanelSolid);
        var pivot = UiKit.Place(tick.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), dialCentre, new Vector2(TickWidth, tickLength));
        pivot.pivot = new Vector2(0.5f, 0.5f - tickRadius / tickLength);
        _ticks[i] = tick;
        UiKit.Show(tick, false);
      }
      _icon = Shape(_body, "Set for", Glyph.Disc, dialCentre, Vector2.one * IconSize, Color.white);

      var chipCentre = dialCentre + new Vector2(DialSize / 2f + 4f, DialSize / 2f - ChipSize / 2f + 6f);
      _chip = Shape(_body, "Action", Glyph.Disc, chipCentre, Vector2.one * ChipSize, Look.MachineRun);
      _chipGlyph = UiKit.Box(_chip.rectTransform, "Glyph", Look.Text, _icons[Glyph.Play]);
      UiKit.Place(_chipGlyph.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * ChipGlyphSize);

      _toteTile = new PartTile(ui, _body, "Tote parts", TileSize);
      UiKit.Place(_toteTile.Rect, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f),
        dialCentre + new Vector2(DialSize / 2f + 6f, -DialSize / 2f + TileSize / 2f), Vector2.one * TileSize);

      for (int i = 0; i < MachineReading.MaxHands; i++) {
        var centre = dialCentre + new Vector2(-DialSize / 2f - HandSize / 2f, (i == 0 ? -1f : 1f) * (HandSize / 2f + 2f));
        _handBacks[i] = Shape(_body, "Hand back", Glyph.Disc, centre, Vector2.one * HandSize, Look.PanelSolid);
        _hands[i] = UiKit.Box(_handBacks[i].rectTransform, "Hand", Look.Text, _icons[Glyph.Hand]);
        UiKit.Place(_hands[i].rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.3f), new Vector2(0f, -HandSize * 0.14f), Vector2.one * (HandSize * 0.7f));
      }
    }

    Image Shape(RectTransform parent, string name, Glyph glyph, Vector2 centre, Vector2 size, Color color) {
      var image = UiKit.Box(parent, name, color, _icons[glyph]);
      UiKit.Place(image.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), centre, size);
      return image;
    }

    public void Kick(float strength) => _punch.Kick(strength);

    public void Hide() => UiKit.Show(_root, false);

    public void Place(Vector2 canvasBottomCentre, float scale) {
      UiKit.Show(_root, true);
      _root.position = new Vector3(canvasBottomCentre.x * scale, canvasBottomCentre.y * scale, 0f);
    }

    public void Show(MachineReading reading, float time, float deltaTime) {
      var blink = StationVisual.Blink(time, BlinkPerSecond);
      var pulse = StationVisual.Wave(time, PulsePerSecond);
      ShowRing(reading, time, blink);
      ShowIcons(reading, time);
      ShowChip(reading, time, blink, pulse);
      ShowToteTile(reading, blink);
      ShowHands(reading, time, blink);
      var punch = _punch.Update(deltaTime);
      var rest = reading.Mood == MachineMood.Empty ? 0.86f : 1f;
      _body.localScale = Vector3.one * (rest + punch * 0.14f);
      var bounce = reading.Mood == MachineMood.Blocked ? Mathf.Abs(Mathf.Sin(time * Mathf.PI * 1.6f)) * 10f : 0f;
      _body.anchoredPosition = new Vector2(0f, bounce);
    }

    void ShowRing(MachineReading reading, float time, bool blink) {
      var fill = 0f;
      Color fillColor = Look.MachineRun;
      Color trackColor;
      var ticks = 0;
      switch (reading.Mood) {
        case MachineMood.Ready:
          trackColor = Look.Darker(Look.MachineRun, blink ? 0.75f : 0.5f);
          ticks = reading.Parts;
          break;
        case MachineMood.Running:
          trackColor = Look.Darker(Look.MachineRun, 0.4f);
          fill = reading.RunProgress;
          fillColor = Look.LampGreen;
          ticks = reading.Parts;
          break;
        case MachineMood.Paused:
          trackColor = Look.Darker(Look.MachineSetup, blink ? 0.55f : 0.35f);
          fill = reading.RunProgress;
          fillColor = Look.Darker(Look.LampGreen, 0.7f);
          ticks = reading.Parts;
          break;
        case MachineMood.NeedsSetup:
          trackColor = Look.Darker(Look.MachineSetup, blink ? 0.7f : 0.4f);
          fill = reading.SetupHeadsForTote ? reading.SetupProgress : 0f;
          fillColor = Look.MachineSetup;
          break;
        case MachineMood.SettingUp:
          trackColor = Look.Darker(Look.MachineSetup, 0.4f);
          fill = reading.SetupProgress;
          fillColor = Look.LampAmber;
          break;
        case MachineMood.Blocked:
          trackColor = Look.MachineBlocked;
          fill = 1f;
          fillColor = Color.Lerp(Look.LampRed, Color.white, 0.55f * StationVisual.Wave(time, 1.6f));
          ticks = reading.Parts;
          break;
        case MachineMood.WrongParts:
          trackColor = Look.MachineBlocked;
          break;
        default:
          trackColor = Look.EmptyTrack;
          break;
      }
      _track.color = trackColor;
      _fill.color = fillColor;
      _fill.fillAmount = fill;
      UiKit.Show(_fill, fill > 0f);
      _pointer.color = reading.Mood == MachineMood.Empty ? Look.PanelSolid : trackColor;
      ShowTicks(ticks > 1 ? Mathf.Min(ticks, MaxTicks) : 0);
    }

    void ShowTicks(int segments) {
      if (segments == _ticksShown) {
        return;
      }
      _ticksShown = segments;
      for (int i = 0; i < MaxTicks; i++) {
        var visible = i < segments;
        UiKit.Show(_ticks[i], visible);
        if (visible) {
          _ticks[i].rectTransform.localRotation = Quaternion.Euler(0f, 0f, -360f * i / segments);
        }
      }
    }

    void ShowIcons(MachineReading reading, float time) {
      var changing = reading.HasTote && (reading.Mood == MachineMood.SettingUp || (reading.Mood == MachineMood.NeedsSetup && reading.SetupHeadsForTote));
      var wanted = changing && reading.SetupProgress >= 0.5f ? reading.TotePartType : reading.SetUpFor;
      if (_iconShown < 0) {
        SetPart(_icon, ref _iconShown, wanted);
      }
      var heading = _turnTo >= 0 ? _turnTo : _iconShown;
      if (wanted != heading) {
        _turnTo = wanted == _iconShown ? -1 : wanted;
        _turnStarted = time;
      }
      var faceOn = 1f;
      if (_turnTo >= 0) {
        var turned = Mathf.Clamp01((time - _turnStarted) / TurnSeconds);
        if (turned >= 0.5f) {
          SetPart(_icon, ref _iconShown, _turnTo);
        }
        faceOn = Mathf.Abs(1f - 2f * turned);
        if (turned >= 1f) {
          _turnTo = -1;
        }
      }
      var alpha = reading.Mood == MachineMood.Empty ? 0.5f : 1f;
      _icon.color = WithAlpha(Look.PartType(_iconShown), alpha);
      _icon.rectTransform.localScale = new Vector3(Mathf.Max(0.06f, faceOn), 1f, 1f);
    }

    void SetPart(Image image, ref int shown, int partType) {
      if (shown == partType) {
        return;
      }
      shown = partType;
      image.sprite = _icons.Part(partType);
    }

    void ShowChip(MachineReading reading, float time, bool blink, float pulse) {
      var glyph = Glyph.Play;
      Color back = Look.MachineRun;
      Color front = Look.Text;
      var scale = 1f;
      var angle = 0f;
      var offset = Vector2.zero;
      var visible = true;
      switch (reading.Mood) {
        case MachineMood.Ready:
          glyph = reading.HandOperated ? Glyph.Hand : Glyph.Play;
          scale = 1f + 0.18f * pulse;
          break;
        case MachineMood.Running:
          visible = !reading.HandOperated;
          glyph = Glyph.Gear;
          angle = -time * 220f;
          break;
        case MachineMood.Paused:
          glyph = Glyph.Hand;
          back = blink ? Look.MachineSetup : Look.Darker(Look.MachineSetup, 0.6f);
          front = Look.KeyText;
          scale = 1f + 0.18f * pulse;
          break;
        case MachineMood.NeedsSetup:
          glyph = Glyph.Wrench;
          back = blink ? Look.MachineSetup : Look.Darker(Look.MachineSetup, 0.6f);
          front = Look.KeyText;
          angle = Mathf.Sin(time * Mathf.PI * 2f * 1.6f) * 28f;
          scale = 1f + 0.12f * pulse;
          break;
        case MachineMood.SettingUp:
          glyph = Glyph.Wrench;
          back = Look.MachineSetup;
          front = Look.KeyText;
          angle = Mathf.Sin(time * 16f) * 40f;
          break;
        case MachineMood.Blocked:
          glyph = Glyph.Lift;
          back = Look.MachineBlocked;
          scale = 1.08f;
          offset = new Vector2(0f, Mathf.Abs(Mathf.Sin(time * Mathf.PI * 1.6f)) * 6f);
          break;
        case MachineMood.WrongParts:
          glyph = Glyph.Cross;
          back = Look.MachineBlocked;
          offset = new Vector2(Mathf.Sin(time * 40f) * 3f, 0f);
          break;
        default:
          visible = false;
          break;
      }
      UiKit.Show(_chip, visible);
      if (!visible) {
        return;
      }
      var sprite = _icons[glyph];
      if (_chipGlyph.sprite != sprite) {
        _chipGlyph.sprite = sprite;
      }
      _chip.color = back;
      _chipGlyph.color = front;
      _chip.rectTransform.localScale = Vector3.one * scale;
      _chipGlyph.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
      _chipGlyph.rectTransform.anchoredPosition = offset;
    }

    void ShowToteTile(MachineReading reading, bool blink) {
      var visible = reading.HasTote && (reading.Mood == MachineMood.NeedsSetup || reading.Mood == MachineMood.SettingUp);
      UiKit.Show(_toteTile.Rect, visible);
      if (visible) {
        _toteTile.Show(reading.TotePartType, 0f);
        _toteTile.SetFrame(reading.Mood == MachineMood.NeedsSetup && blink ? Look.MachineSetup : Look.IconTile);
      }
    }

    void ShowHands(MachineReading reading, float time, bool blink) {
      for (int i = 0; i < MachineReading.MaxHands; i++) {
        var held = i < reading.HandsHeld;
        var visible = reading.HandOperated && (i == 0 || held);
        UiKit.Show(_handBacks[i], visible);
        if (!visible) {
          continue;
        }
        var hand = _hands[i];
        if (held) {
          var player = Look.Player(reading.Hand(i));
          hand.color = player;
          _handBacks[i].color = Look.Darker(player, 0.35f);
          var pump = Mathf.Sin(time * 18f + i * 1.7f);
          hand.rectTransform.localScale = new Vector3(1f + 0.08f * pump, 1f - 0.14f * pump, 1f);
          continue;
        }
        var waiting = reading.Mood == MachineMood.Paused || reading.Mood == MachineMood.Ready;
        hand.color = waiting && blink ? Look.Text : Look.HandIdle;
        _handBacks[i].color = Look.PanelSolid;
        hand.rectTransform.localScale = Vector3.one;
      }
    }

    static Color WithAlpha(Color color, float alpha) => new Color(color.r, color.g, color.b, alpha);

    public void Destroy() => Object.Destroy(_root.gameObject);
  }
}
