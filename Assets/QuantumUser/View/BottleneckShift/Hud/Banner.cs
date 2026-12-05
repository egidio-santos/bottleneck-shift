namespace BottleneckShift.View {
  using UnityEngine;
  using UnityEngine.UI;

  public sealed class Banner {
    const float Seconds = 3.5f;

    readonly Image _background;
    readonly Text _message;
    float _hideAt;

    public Banner(UiKit ui, Vector2 anchor, Vector2 position) {
      _background = UiKit.Box(ui.Hud, "Banner", Look.PanelSolid);
      UiKit.Place(_background.rectTransform, anchor, new Vector2(0.5f, 0.5f), position, new Vector2(900f, 70f));
      _message = ui.Text(_background.rectTransform, "Message", Look.TitleTextSize, TextAnchor.MiddleCenter, Look.Text, bold: true);
      UiKit.Stretch(_message.rectTransform);
      UiKit.Show(_background, false);
    }

    public void Flash(string message, Color color) {
      Hold(message, color);
      _hideAt = Time.time + Seconds;
    }

    public void Hold(string message, Color color) {
      UiKit.Set(_message, message);
      _message.color = color;
      var width = Mathf.Max(400f, _message.preferredWidth + 60f);
      _background.rectTransform.sizeDelta = new Vector2(width, 70f);
      _hideAt = float.MaxValue;
      UiKit.Show(_background, true);
    }

    public void Release() {
      if (_hideAt == float.MaxValue) {
        UiKit.Show(_background, false);
        _hideAt = 0f;
      }
    }

    public void Update() {
      if (Time.time >= _hideAt) {
        UiKit.Show(_background, false);
      }
    }
  }
}
