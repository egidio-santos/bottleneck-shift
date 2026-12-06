namespace BottleneckShift.View {
  using UnityEngine;
  using UnityEngine.UI;

  public sealed class CashGauge {
    const float Inset = 18f;
    const float BarHeight = 22f;
    const float BarBottom = 16f;
    const float FlagSize = 34f;
    const float FlagGap = 4f;
    const int CashTextSize = 56;
    const float FigureHeight = 64f;

    readonly ScreenText _text;
    readonly Image _panel;
    readonly Text _cash;
    readonly Text _target;
    readonly Image _flag;
    readonly Image _bar;
    Punch _punch;
    long _eurosShown = long.MinValue;
    long _targetShown = long.MinValue;
    int _landingsSeen;

    public CashGauge(UiKit ui, ScreenText text) {
      _text = text;
      _panel = ui.Rounded(ui.Hud, "Cash", Look.Panel);
      var panel = UiKit.Place(_panel.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-HudLayout.SafeX, -HudLayout.SafeY),
        new Vector2(HudLayout.CashWidth, HudLayout.RowHeight));
      var innerWidth = HudLayout.CashWidth - Inset * 2f;
      var figureTop = -(HudLayout.RowHeight - BarBottom - BarHeight - FigureHeight) / 2f + 2f;
      _cash = ui.Text(panel, "Figure", CashTextSize, TextAnchor.MiddleLeft, Look.Text, bold: true);
      UiKit.Place(_cash.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(Inset, figureTop), new Vector2(innerWidth, FigureHeight));
      _target = ui.Text(panel, "Target", HudLayout.SmallTextSize, TextAnchor.MiddleRight, Look.TextDim, bold: true);
      UiKit.Place(_target.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-Inset - FlagSize - FlagGap, figureTop),
        new Vector2(innerWidth / 2f, FigureHeight));
      _flag = UiKit.Box(panel, "Flag", Look.TextDim, ui.Icons[Glyph.Flag]);
      UiKit.Place(_flag.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-Inset, figureTop - FigureHeight / 2f),
        Vector2.one * FlagSize);

      var barBack = ui.Rounded(panel, "Bar", Look.BarBack);
      UiKit.Place(barBack.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, BarBottom), new Vector2(innerWidth, BarHeight));
      _bar = UiKit.Box(barBack.rectTransform, "Fill", Look.Good);
      var fill = UiKit.Stretch(_bar.rectTransform);
      fill.pivot = new Vector2(0f, 0.5f);
      fill.anchorMax = new Vector2(0f, 1f);
    }

    public Vector3 CashScreenPoint {
      get {
        var rect = _cash.rectTransform.rect;
        return _cash.rectTransform.TransformPoint(new Vector3(rect.xMin + rect.width * 0.3f, rect.center.y, 0f));
      }
    }

    public void Show(bool visible) => UiKit.Show(_panel, visible);

    public void Update(CashCount cash, float time, float deltaTime) {
      if (cash.Landings != _landingsSeen) {
        _landingsSeen = cash.Landings;
        _punch.Kick(4f);
      }
      var shown = cash.ShownCents;
      var euros = (shown + (shown >= 0 ? 50 : -50)) / 100;
      if (euros != _eurosShown) {
        _eurosShown = euros;
        _cash.text = _text.Euros(shown);
      }
      if (cash.TargetCents != _targetShown) {
        _targetShown = cash.TargetCents;
        _target.text = _text.Euros(cash.TargetCents);
      }
      var negative = shown <= -50;
      var reached = cash.TargetReached && shown >= cash.TargetCents;
      var share = cash.TargetCents > 0 ? Mathf.Clamp01(Mathf.Abs(shown) / (float)cash.TargetCents) : 0f;
      var baseColor = negative ? Look.Bad : reached ? Look.Gold : Look.Text;
      _cash.color = Color.Lerp(baseColor, Look.Good, cash.Flash);
      _cash.rectTransform.localScale = Vector3.one * (1f + _punch.Update(deltaTime) * 0.25f);

      Color barColor;
      if (negative) {
        barColor = Color.Lerp(Look.MachineBlocked, Look.Bad, StationVisual.Wave(time, 0.8f));
      } else if (reached) {
        barColor = Color.Lerp(Look.Gold, Color.white, 0.35f * StationVisual.Wave(time, 1.2f));
      } else {
        barColor = Look.Good;
      }
      _bar.rectTransform.anchorMax = new Vector2(share, 1f);
      _bar.color = barColor;
      _flag.color = reached ? Look.Gold : Look.TextDim;
      _target.color = reached ? Look.Gold : Look.TextDim;
      _flag.rectTransform.localRotation = Quaternion.Euler(0f, 0f, reached ? Mathf.Sin(time * 6f) * 10f : 0f);
    }
  }
}
