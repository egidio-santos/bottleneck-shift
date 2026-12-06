namespace BottleneckShift.View {
  using Quantum;
  using UnityEngine;
  using UnityEngine.UI;

  public sealed class TopBar {
    public const float Margin = 16f;
    public const float ClockWidth = 200f;
    public const float CashWidth = 360f;
    const float PanelHeight = 150f;
    const int ClockTextSize = 80;

    readonly ScreenText _text;
    readonly Image _clockPanel;
    readonly Text _clock;
    readonly RectTransform _cashPanel;
    readonly Text _cash;
    readonly Text _target;
    Punch _clockPunch;
    Punch _cashPunch;
    int _secondsShown = -1;
    long _eurosShown = long.MinValue;
    bool _reachedShown;
    bool _targetShown;
    long _targetCentsShown;
    int _landingsSeen;

    public TopBar(UiKit ui, ScreenText text) {
      _text = text;
      _clockPanel = Panel(ui, "Clock panel", 0f, ClockWidth);
      var left = _clockPanel.rectTransform;
      Line(ui, left, text["hud.timeLeft"], Look.BodyTextSize, Look.TextDim, false, -6f, 42f);
      _clock = Line(ui, left, "", ClockTextSize, Look.Text, true, -46f, 96f);

      var right = Panel(ui, "Cash panel", 1f, CashWidth).rectTransform;
      _cashPanel = right;
      Line(ui, right, text["hud.cash"], Look.BodyTextSize, Look.TextDim, false, -6f, 42f);
      _cash = Line(ui, right, "", 60, Look.Text, true, -44f, 64f);
      _target = Line(ui, right, "", Look.BodyTextSize, Look.Text, false, -106f, 42f);
    }

    static Image Panel(UiKit ui, string name, float side, float width) {
      var margin = side < 0.5f ? Margin : -Margin;
      var panel = ui.Rounded(ui.Hud, name, Look.Panel);
      UiKit.Place(panel.rectTransform, new Vector2(side, 1f), new Vector2(side, 1f), new Vector2(margin, -16f), new Vector2(width, PanelHeight));
      return panel;
    }

    static Text Line(UiKit ui, RectTransform parent, string value, int size, Color color, bool bold, float y, float height) {
      var text = ui.Text(parent, "Line", size, TextAnchor.MiddleCenter, color, bold);
      UiKit.Place(text.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(parent.sizeDelta.x, height));
      text.text = value;
      return text;
    }

    public Vector3 CashScreenPoint => _cash.rectTransform.position;

    public void Show(bool visible) {
      UiKit.Show(_clockPanel, visible);
      UiKit.Show(_cashPanel, visible);
    }

    public void Update(ClockReading clock, CashCount cash, float time, float deltaTime) {
      if (clock.Seconds != _secondsShown) {
        if (clock.Final && _secondsShown > clock.Seconds) {
          _clockPunch.Kick(5f);
        }
        _secondsShown = clock.Seconds;
        _clock.text = _text.Clock(clock.RemainingTicks, clock.TicksPerSecond);
      }
      _clock.color = clock.Final ? Look.Bad : clock.Urgent ? Look.Warn : Look.Text;
      var pulse = clock.Urgent ? StationVisual.Wave(time, clock.Final ? 2f : 1f) : 0f;
      _clockPanel.color = Color.Lerp(Look.Panel, clock.Final ? Look.UrgentPanelFinal : Look.UrgentPanel, pulse);
      _clock.rectTransform.localScale = Vector3.one * (1f + _clockPunch.Update(deltaTime) * 0.3f);

      if (cash.Landings != _landingsSeen) {
        _landingsSeen = cash.Landings;
        _cashPunch.Kick(4f);
      }
      var shown = cash.ShownCents;
      var euros = (shown + (shown >= 0 ? 50 : -50)) / 100;
      if (euros != _eurosShown) {
        _eurosShown = euros;
        _cash.text = _text.Euros(shown);
      }
      var baseColor = shown <= -50 ? Look.Bad : Look.Text;
      _cash.color = Color.Lerp(baseColor, Look.Good, cash.Flash);
      _cash.rectTransform.localScale = Vector3.one * (1f + _cashPunch.Update(deltaTime) * 0.25f);

      var reached = cash.TargetReached;
      if (!_targetShown || reached != _reachedShown || cash.TargetCents != _targetCentsShown) {
        _targetShown = true;
        _reachedShown = reached;
        _targetCentsShown = cash.TargetCents;
        _target.text = _text.Format(reached ? "hud.targetReached" : "hud.target", _text.Euros(cash.TargetCents));
        _target.color = reached ? Look.Good : Look.Text;
      }
    }
  }
}
