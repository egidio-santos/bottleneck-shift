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
    const float CountUpPerSecond = 4f;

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
    long _heldCents;
    float _countingCents;
    float _cashFlash;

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

    public void HoldPayment(long cents) => _heldCents += cents;

    public void LandPayment(long cents) {
      _heldCents -= cents;
      _countingCents += cents;
      _cashPunch.Kick(4f);
      _cashFlash = 1f;
    }

    public void Reset() {
      _heldCents = 0;
      _countingCents = 0f;
    }

    public void Update(Frame f, float time, float deltaTime) {
      var g = ShiftGlobals.Read(f);
      var remainingTicks = g.ShiftLengthTicks - g.ClockTicks;
      var seconds = Mathf.Max(0, (remainingTicks + f.UpdateRate - 1) / f.UpdateRate);
      var running = g.Phase == ShiftPhase.Running;
      if (seconds != _secondsShown) {
        if (running && seconds <= 10 && _secondsShown > seconds) {
          _clockPunch.Kick(5f);
        }
        _secondsShown = seconds;
        _clock.text = _text.Clock(remainingTicks, f.UpdateRate);
      }
      var urgent = running && seconds <= 30;
      var final = running && seconds <= 10;
      _clock.color = final ? Look.Bad : urgent ? Look.Warn : Look.Text;
      var pulse = urgent ? StationVisual.Wave(time, final ? 2f : 1f) : 0f;
      _clockPanel.color = Color.Lerp(Look.Panel, final ? Look.UrgentPanelFinal : Look.UrgentPanel, pulse);
      _clock.rectTransform.localScale = Vector3.one * (1f + _clockPunch.Update(deltaTime) * 0.3f);

      _countingCents = Mathf.MoveTowards(_countingCents, 0f, Mathf.Max(100f, _countingCents * CountUpPerSecond) * deltaTime);
      var shown = g.Money.NetProfitCents - _heldCents - (long)_countingCents;
      var euros = (shown + (shown >= 0 ? 50 : -50)) / 100;
      if (euros != _eurosShown) {
        _eurosShown = euros;
        _cash.text = _text.Euros(shown);
      }
      _cashFlash = Mathf.MoveTowards(_cashFlash, 0f, deltaTime * 1.5f);
      var baseColor = shown <= -50 ? Look.Bad : Look.Text;
      _cash.color = Color.Lerp(baseColor, Look.Good, _cashFlash);
      _cash.rectTransform.localScale = Vector3.one * (1f + _cashPunch.Update(deltaTime) * 0.25f);

      var reached = g.ProfitTargetReached && g.Phase != ShiftPhase.Lobby;
      if (!_targetShown || reached != _reachedShown || g.ProfitTargetCents != _targetCentsShown) {
        _targetShown = true;
        _reachedShown = reached;
        _targetCentsShown = g.ProfitTargetCents;
        _target.text = _text.Format(reached ? "hud.targetReached" : "hud.target", _text.Euros(g.ProfitTargetCents));
        _target.color = reached ? Look.Good : Look.Text;
      }
    }
  }
}
