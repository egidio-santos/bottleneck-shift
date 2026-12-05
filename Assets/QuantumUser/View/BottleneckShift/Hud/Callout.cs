namespace BottleneckShift.View {
  using UnityEngine;
  using UnityEngine.UI;

  public sealed class Callout {
    const float PopSeconds = 0.18f;

    readonly Text _text;
    readonly float _maxAlpha;
    float _born = float.NegativeInfinity;
    float _seconds;
    Color _color;

    public Callout(UiKit ui, string name, int size, Vector2 position, float maxAlpha) {
      _maxAlpha = maxAlpha;
      _text = ui.Text(ui.Hud, name, size, TextAnchor.MiddleCenter, Look.Text, bold: true);
      UiKit.Place(_text.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), position, new Vector2(1600f, size * 1.3f));
      var outline = _text.GetComponent<Outline>();
      outline.effectDistance = new Vector2(4f, -4f);
      UiKit.Show(_text, false);
    }

    public bool Visible => _text.gameObject.activeSelf;

    public void Show(string message, Color color, float seconds) {
      _text.text = message;
      _color = color;
      _born = Time.unscaledTime;
      _seconds = seconds;
      UiKit.Show(_text, true);
    }

    public void Hide() => UiKit.Show(_text, false);

    public void Update() {
      if (!Visible) {
        return;
      }
      var lived = Time.unscaledTime - _born;
      if (lived >= _seconds) {
        UiKit.Show(_text, false);
        return;
      }
      var scale = lived < PopSeconds ? Mathf.Lerp(0.4f, 1.15f, lived / PopSeconds) : Mathf.Lerp(1.15f, 1f, Mathf.Clamp01((lived - PopSeconds) / 0.15f));
      _text.rectTransform.localScale = Vector3.one * scale;
      var fadeStart = _seconds * 0.6f;
      var alpha = lived < fadeStart ? 1f : 1f - (lived - fadeStart) / (_seconds - fadeStart);
      _text.color = new Color(_color.r, _color.g, _color.b, alpha * _maxAlpha);
    }
  }
}
