namespace BottleneckShift.View {
  using Quantum;
  using UnityEngine;
  using UnityEngine.UI;

  public sealed class TopBar {
    public const float Margin = 16f;
    public const float ClockWidth = 200f;
    public const float CashWidth = 360f;
    const float PanelHeight = 150f;

    readonly ScreenText _text;
    readonly Text _clock;
    readonly Text _cash;
    readonly Text _target;

    public TopBar(UiKit ui, ScreenText text) {
      _text = text;
      var left = Panel(ui, "Clock panel", 0f, ClockWidth);
      Line(ui, left, text["hud.timeLeft"], Look.BodyTextSize, Look.TextDim, false, -6f, 42f);
      _clock = Line(ui, left, "", 80, Look.Text, true, -46f, 96f);

      var right = Panel(ui, "Cash panel", 1f, CashWidth);
      Line(ui, right, text["hud.cash"], Look.BodyTextSize, Look.TextDim, false, -6f, 42f);
      _cash = Line(ui, right, "", 60, Look.Text, true, -44f, 64f);
      _target = Line(ui, right, "", Look.BodyTextSize, Look.Text, false, -106f, 42f);
    }

    static RectTransform Panel(UiKit ui, string name, float side, float width) {
      var margin = side < 0.5f ? Margin : -Margin;
      return UiKit.Place(UiKit.Box(ui.Hud, name, Look.Panel).rectTransform, new Vector2(side, 1f), new Vector2(side, 1f),
        new Vector2(margin, -16f), new Vector2(width, PanelHeight));
    }

    static Text Line(UiKit ui, RectTransform parent, string value, int size, Color color, bool bold, float y, float height) {
      var text = ui.Text(parent, "Line", size, TextAnchor.MiddleCenter, color, bold);
      UiKit.Place(text.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(parent.sizeDelta.x, height));
      text.text = value;
      return text;
    }

    public void Update(Frame f) {
      var g = ShiftGlobals.Read(f);
      UiKit.Set(_clock, _text.Clock(g.ShiftLengthTicks - g.ClockTicks, f.UpdateRate));
      var cash = g.Money.NetProfitCents;
      UiKit.Set(_cash, _text.Euros(cash));
      _cash.color = cash <= -50 ? Look.Bad : Look.Text;
      var reached = g.ProfitTargetReached && g.Phase != ShiftPhase.Lobby;
      UiKit.Set(_target, _text.Format(reached ? "hud.targetReached" : "hud.target", _text.Euros(g.ProfitTargetCents)));
      _target.color = reached ? Look.Good : Look.Text;
    }
  }
}
