namespace BottleneckShift.View {
  using System.Collections.Generic;
  using UnityEngine;
  using UnityEngine.UI;

  public sealed class CashFlyers {
    const float FlightSeconds = 0.85f;
    const float ArcPixels = 220f;

    sealed class Flyer {
      public Text Text;
      public Vector2 From;
      public float Born;
      public long Cents;
    }

    readonly UiKit _ui;
    readonly List<Flyer> _live = new List<Flyer>();
    readonly Stack<Flyer> _free = new Stack<Flyer>();

    public CashFlyers(UiKit ui) {
      _ui = ui;
    }

    public int InFlight => _live.Count;

    public void Launch(Vector3 fromScreen, string label, Color color, long cents) {
      var flyer = _free.Count > 0 ? _free.Pop() : new Flyer { Text = _ui.Text(_ui.Hud, "Cash flyer", Look.BigTextSize, TextAnchor.MiddleCenter, color, bold: true) };
      flyer.Text.text = label;
      flyer.Text.color = color;
      flyer.From = fromScreen;
      flyer.Born = Time.unscaledTime;
      flyer.Cents = cents;
      UiKit.Show(flyer.Text, true);
      _live.Add(flyer);
    }

    public void Update(Vector3 toScreen, System.Action<long> landed) {
      for (int i = _live.Count - 1; i >= 0; i--) {
        var flyer = _live[i];
        var t = (Time.unscaledTime - flyer.Born) / FlightSeconds;
        if (t >= 1f) {
          UiKit.Show(flyer.Text, false);
          _live.RemoveAt(i);
          _free.Push(flyer);
          landed(flyer.Cents);
          continue;
        }
        var eased = t * t * (3f - 2f * t);
        var to = (Vector2)toScreen;
        var position = Vector2.Lerp(flyer.From, to, eased) + Vector2.up * (Mathf.Sin(eased * Mathf.PI) * ArcPixels * _ui.Scale);
        flyer.Text.rectTransform.position = position;
        flyer.Text.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.3f, 0.7f, eased);
      }
    }

    public void LandAll(System.Action<long> landed) {
      foreach (var flyer in _live) {
        UiKit.Show(flyer.Text, false);
        _free.Push(flyer);
        landed(flyer.Cents);
      }
      _live.Clear();
    }
  }
}
