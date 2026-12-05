namespace BottleneckShift.View {
  using UnityEngine;
  using UnityEngine.UI;

  public sealed class MachinePanel {
    const float Width = 280f;
    const float RowHeight = 40f;
    const float Padding = 6f;
    const float BarHeight = 44f;

    readonly RectTransform _root;
    readonly Text _setFor;
    readonly Image _setForBackground;
    readonly Image _barFill;
    readonly Text _state;

    public MachinePanel(UiKit ui, ScreenText text, string name, int processTicks, int setupTicks, int ticksPerSecond) {
      _root = UiKit.Rect(ui.StationLabels, "Machine panel " + name);
      var height = Padding * 2f + RowHeight * 4f + BarHeight;
      UiKit.Place(_root, Vector2.zero, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(Width, height));
      UiKit.Stretch(UiKit.Box(_root, "Background", Look.Panel).rectTransform);

      var y = -Padding;
      Row(ui, "Name", text.Station(name), Look.TitleTextSize, Look.Text, true, ref y);
      Row(ui, "Process", text.Format("machine.process", text.Seconds(processTicks, ticksPerSecond)), Look.BodyTextSize, Look.Text, false, ref y);
      Row(ui, "Setup", text.Format("machine.setup", text.Seconds(setupTicks, ticksPerSecond)), Look.BodyTextSize, Look.TextDim, false, ref y);
      _setForBackground = UiKit.Box(_root, "Set for background", Look.BarBack);
      UiKit.Place(_setForBackground.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(Width - Padding * 2f, RowHeight));
      _setFor = Row(ui, "Set for", "", Look.BodyTextSize, Look.Text, true, ref y);

      var bar = UiKit.Place(UiKit.Box(_root, "Bar", Look.BarBack).rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
        new Vector2(0f, y - 2f), new Vector2(Width - Padding * 2f, BarHeight));
      _barFill = UiKit.Box(bar, "Fill", Look.MachineRun);
      _barFill.rectTransform.anchorMin = Vector2.zero;
      _barFill.rectTransform.anchorMax = new Vector2(0f, 1f);
      _barFill.rectTransform.pivot = new Vector2(0f, 0.5f);
      _barFill.rectTransform.offsetMin = Vector2.zero;
      _barFill.rectTransform.offsetMax = Vector2.zero;
      _state = ui.Text(bar, "State", Look.BodyTextSize, TextAnchor.MiddleCenter, Look.Text, bold: true);
      UiKit.Stretch(_state.rectTransform);
    }

    Text Row(UiKit ui, string name, string value, int size, Color color, bool bold, ref float y) {
      var text = ui.Text(_root, name, size, TextAnchor.MiddleCenter, color, bold);
      UiKit.Place(text.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(Width, RowHeight));
      text.text = value;
      y -= RowHeight;
      return text;
    }

    public void Update(string setForText, Color setForColor, string stateText, float barFill, Color barColor) {
      UiKit.Set(_setFor, setForText);
      _setForBackground.color = Look.Darker(setForColor, 0.75f);
      UiKit.Set(_state, stateText);
      _barFill.color = barColor;
      _barFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(barFill), 1f);
    }

    public RectTransform Rect => _root;

    public void Destroy() => Object.Destroy(_root.gameObject);
  }
}
