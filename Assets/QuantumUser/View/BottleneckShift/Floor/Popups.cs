namespace BottleneckShift.View {
  using System.Collections.Generic;
  using UnityEngine;
  using UnityEngine.UI;

  public sealed class Popups {
    const float RisePixels = 70f;

    sealed class Popup {
      public Text Text;
      public Vector3 World;
      public float Born;
      public float Seconds;
      public Color Color;
    }

    readonly UiKit _ui;
    readonly List<Popup> _live = new List<Popup>();

    public Popups(UiKit ui) {
      _ui = ui;
    }

    public void Show(Vector3 world, string message, Color color, float seconds, int size) {
      var text = _ui.Text(_ui.PopupLabels, "Popup", size, TextAnchor.LowerCenter, color, bold: true);
      text.text = message;
      _live.Add(new Popup { Text = text, World = world, Born = Time.time, Seconds = seconds, Color = color });
    }

    public void Update(Camera camera) {
      for (int i = _live.Count - 1; i >= 0; i--) {
        var popup = _live[i];
        var age = (Time.time - popup.Born) / popup.Seconds;
        if (age >= 1f) {
          Object.Destroy(popup.Text.gameObject);
          _live.RemoveAt(i);
          continue;
        }
        _ui.PinToWorld(popup.Text.rectTransform, camera, popup.World, new Vector2(0f, RisePixels * age));
        var alpha = age < 0.7f ? 1f : 1f - (age - 0.7f) / 0.3f;
        popup.Text.color = new Color(popup.Color.r, popup.Color.g, popup.Color.b, alpha);
      }
    }

    public void Clear() {
      foreach (var popup in _live) {
        Object.Destroy(popup.Text.gameObject);
      }
      _live.Clear();
    }
  }
}
