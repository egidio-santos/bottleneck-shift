namespace BottleneckShift.View {
  using UnityEngine;
  using UnityEngine.UI;

  public sealed class ClockPanel {
    const float RingSize = 78f;
    const float GlyphSize = 42f;
    const float Inset = 14f;
    const float DigitsGap = 6f;
    const int DigitsTextSize = 60;

    readonly ScreenText _text;
    readonly Image _panel;
    readonly Image _track;
    readonly Image _fill;
    readonly Image _glyph;
    readonly Text _digits;
    Punch _punch;
    int _secondsShown = -1;

    public ClockPanel(UiKit ui, ScreenText text) {
      _text = text;
      _panel = ui.Rounded(ui.Hud, "Clock", Look.Panel);
      UiKit.Place(_panel.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(HudLayout.SafeX, -HudLayout.SafeY),
        new Vector2(HudLayout.ClockWidth, HudLayout.RowHeight));
      var ringCentre = new Vector2(Inset + RingSize / 2f, 0f);
      _track = Icon(ui, Glyph.Ring, ringCentre, RingSize, Look.BarBack);
      _fill = Icon(ui, Glyph.Ring, ringCentre, RingSize, Look.Text);
      _fill.type = Image.Type.Filled;
      _fill.fillMethod = Image.FillMethod.Radial360;
      _fill.fillOrigin = (int)Image.Origin360.Top;
      _fill.fillClockwise = false;
      _glyph = Icon(ui, Glyph.Clock, ringCentre, GlyphSize, Look.TextDim);
      _digits = ui.Text(_panel.rectTransform, "Digits", DigitsTextSize, TextAnchor.MiddleCenter, Look.Text, bold: true);
      var left = Inset + RingSize + DigitsGap;
      UiKit.Place(_digits.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(left, 0f),
        new Vector2(HudLayout.ClockWidth - left - Inset, HudLayout.RowHeight));
    }

    Image Icon(UiKit ui, Glyph glyph, Vector2 centre, float size, Color color) {
      var image = UiKit.Box(_panel.rectTransform, glyph.ToString(), color, ui.Icons[glyph]);
      UiKit.Place(image.rectTransform, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), centre, Vector2.one * size);
      return image;
    }

    public void Show(bool visible) => UiKit.Show(_panel, visible);

    public void Update(ClockReading clock, float time, float deltaTime) {
      if (clock.Seconds != _secondsShown) {
        if (clock.Final && _secondsShown > clock.Seconds) {
          _punch.Kick(5f);
        } else if (clock.Urgent && _secondsShown > clock.Seconds) {
          _punch.Kick(1.2f);
        }
        _secondsShown = clock.Seconds;
        _digits.text = _text.Clock(clock.RemainingTicks, clock.TicksPerSecond);
      }
      var color = clock.Final ? Look.Bad : clock.Urgent ? Look.Warn : Look.Text;
      _digits.color = color;
      _fill.color = color;
      _fill.fillAmount = clock.ShareLeft;
      _glyph.color = clock.Urgent ? color : Look.TextDim;
      var pulse = clock.Urgent ? StationVisual.Wave(time, clock.Final ? 2f : 1f) : 0f;
      _panel.color = Color.Lerp(Look.Panel, clock.Final ? Look.UrgentPanelFinal : Look.UrgentPanel, pulse);
      var punch = _punch.Update(deltaTime);
      _digits.rectTransform.localScale = Vector3.one * (1f + punch * 0.3f);
      _glyph.rectTransform.localRotation = Quaternion.Euler(0f, 0f, clock.Final ? Mathf.Sin(time * 40f) * 12f : 0f);
    }
  }
}
