namespace BottleneckShift.View {
  using UnityEngine;
  using UnityEngine.UI;

  public sealed class MachinePanel {
    const float RowHeight = 38f;
    const float TitleHeight = 46f;
    const float Padding = 6f;
    const float BarHeight = 44f;
    const float TextInset = 14f;
    const int DetailTextSize = 36;

    readonly RectTransform _root;
    readonly Text _setFor;
    readonly Text _process;
    readonly Text _setup;
    readonly Image _setForBackground;
    readonly Image _bar;
    readonly Image _barFill;
    readonly Text _state;
    Punch _punch;

    public float Width { get; }
    public float Height { get; }
    public RectTransform Rect => _root;

    public MachinePanel(UiKit ui, ScreenText text, string name, string process, string setup, string[] widestValues) {
      _root = UiKit.Rect(ui.StationLabels, "Machine panel " + name);
      var background = ui.Rounded(_root, "Background", Look.Panel);
      UiKit.Stretch(background.rectTransform);

      var y = -Padding;
      var title = Row(ui, "Name", text.Station(name), Look.TitleTextSize, Look.Text, true, ref y, TitleHeight);
      _process = Row(ui, "Process", process, DetailTextSize, Look.Text, false, ref y, RowHeight);
      _setup = Row(ui, "Setup", setup, DetailTextSize, Look.TextDim, false, ref y, RowHeight);
      y -= 2f;
      _setForBackground = ui.Rounded(_root, "Set for background", Look.BarBack);
      UiKit.Place(_setForBackground.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(10f, RowHeight + 2f));
      _setFor = Row(ui, "Set for", "", DetailTextSize, Look.Text, true, ref y, RowHeight + 2f);
      y -= 4f;

      _bar = ui.Rounded(_root, "Bar", Look.BarBack);
      UiKit.Place(_bar.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(10f, BarHeight));
      _barFill = UiKit.Box(_bar.rectTransform, "Fill", Look.MachineRun);
      _barFill.rectTransform.anchorMin = Vector2.zero;
      _barFill.rectTransform.anchorMax = new Vector2(0f, 1f);
      _barFill.rectTransform.pivot = new Vector2(0f, 0.5f);
      _barFill.rectTransform.offsetMin = Vector2.zero;
      _barFill.rectTransform.offsetMax = Vector2.zero;
      _state = ui.Text(_bar.rectTransform, "State", Look.BodyTextSize, TextAnchor.MiddleCenter, Look.Text, bold: true);
      UiKit.Stretch(_state.rectTransform);
      y -= BarHeight + Padding;

      var widest = Mathf.Max(title.preferredWidth, _process.preferredWidth, _setup.preferredWidth);
      foreach (var value in widestValues) {
        _state.text = value;
        widest = Mathf.Max(widest, _state.preferredWidth);
        _setFor.text = value;
        widest = Mathf.Max(widest, _setFor.preferredWidth);
      }
      _state.text = "";
      _setFor.text = "";
      Width = Mathf.Ceil(widest + TextInset * 2f + Padding * 2f);
      Height = -y;
      UiKit.Place(_root, Vector2.zero, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(Width, Height));
      foreach (Transform child in _root) {
        var rect = (RectTransform)child;
        if (rect != background.rectTransform) {
          rect.sizeDelta = new Vector2(Width - Padding * 2f, rect.sizeDelta.y);
        }
      }
    }

    Text Row(UiKit ui, string name, string value, int size, Color color, bool bold, ref float y, float height) {
      var text = ui.Text(_root, name, size, TextAnchor.MiddleCenter, color, bold);
      UiKit.Place(text.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(10f, height));
      text.text = value;
      y -= height;
      return text;
    }

    public void Kick(float strength) => _punch.Kick(strength);

    public void SetDetails(string process, string setup) {
      UiKit.Set(_process, process);
      UiKit.Set(_setup, setup);
    }

    public void Update(string setForText, Color setForColor, string stateText, Color stateColor, float barFill, Color barColor, Color barBack,
      float deltaTime) {
      UiKit.Set(_setFor, setForText);
      _setForBackground.color = Look.Darker(setForColor, 0.7f);
      UiKit.Set(_state, stateText);
      _state.color = stateColor;
      _bar.color = barBack;
      _barFill.color = barColor;
      _barFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(barFill), 1f);
      var punch = _punch.Update(deltaTime);
      _root.localScale = Vector3.one * (1f + punch * 0.12f);
    }

    public void Destroy() => Object.Destroy(_root.gameObject);
  }
}
