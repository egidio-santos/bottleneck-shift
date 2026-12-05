namespace BottleneckShift.View {
  using System.Collections.Generic;
  using UnityEngine;
  using UnityEngine.UI;

  public sealed class Popups {
    const float DefaultRisePixels = 70f;
    const float PopInSeconds = 0.12f;

    sealed class Popup {
      public Text Text;
      public Vector3 World;
      public float Born;
      public float Seconds;
      public float Rise;
      public float Lift;
      public Color Color;
    }

    readonly UiKit _ui;
    readonly List<Popup> _live = new List<Popup>();
    readonly Stack<Popup> _free = new Stack<Popup>();

    public Popups(UiKit ui) {
      _ui = ui;
    }

    public void Show(Vector3 world, string message, Color color, float seconds, int size, float rise = DefaultRisePixels, float lift = 0f) {
      var popup = _free.Count > 0 ? _free.Pop() : new Popup { Text = _ui.Text(_ui.PopupLabels, "Popup", size, TextAnchor.LowerCenter, color, bold: true) };
      UiKit.Show(popup.Text, true);
      popup.Text.fontSize = size;
      popup.Text.text = message;
      popup.World = world;
      popup.Born = Time.time;
      popup.Seconds = seconds;
      popup.Rise = rise;
      popup.Lift = lift;
      popup.Color = color;
      _live.Add(popup);
    }

    public void Update(Camera camera) {
      for (int i = _live.Count - 1; i >= 0; i--) {
        var popup = _live[i];
        var lived = Time.time - popup.Born;
        var age = lived / popup.Seconds;
        if (age >= 1f) {
          UiKit.Show(popup.Text, false);
          _live.RemoveAt(i);
          _free.Push(popup);
          continue;
        }
        _ui.PinToWorld(popup.Text.rectTransform, camera, popup.World, new Vector2(0f, popup.Lift + popup.Rise * Mathf.Sqrt(age)));
        var pop = lived < PopInSeconds ? Mathf.Lerp(0.6f, 1.15f, lived / PopInSeconds) : Mathf.Lerp(1.15f, 1f, Mathf.Clamp01((lived - PopInSeconds) / 0.1f));
        popup.Text.rectTransform.localScale = Vector3.one * pop;
        var alpha = age < 0.7f ? 1f : 1f - (age - 0.7f) / 0.3f;
        popup.Text.color = new Color(popup.Color.r, popup.Color.g, popup.Color.b, alpha);
      }
    }
  }
}
