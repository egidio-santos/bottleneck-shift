namespace BottleneckShift.View {
  using UnityEngine;
  using UnityEngine.UI;

  public sealed class ToteVisual {
    const float PipSize = 0.13f;

    readonly Transform _root;
    readonly Renderer[] _pips;
    readonly Renderer _finishedBand;
    readonly Text _label;
    int _stepsShown = -1;

    public ToteVisual(Transform parent, UiKit ui, float size, int partType, int routeLength) {
      _root = Shapes.Group(parent, "Tote");
      var color = Look.PartType(partType);
      Shapes.Box(_root, "Body", new Vector3(0f, Look.ToteHeight / 2f, 0f), new Vector3(size, Look.ToteHeight, size), color);
      Shapes.Box(_root, "Rim", new Vector3(0f, Look.ToteHeight, 0f), new Vector3(size * 0.8f, 0.02f, size * 0.8f), Look.Darker(color, 0.5f));
      _finishedBand = Shapes.Box(_root, "Finished band", new Vector3(0f, Look.ToteHeight * 0.5f, 0f),
        new Vector3(size + 0.04f, 0.1f, size + 0.04f), Look.Finished);
      _pips = new Renderer[routeLength];
      var spacing = PipSize * 1.5f;
      for (int i = 0; i < routeLength; i++) {
        var x = (i - (routeLength - 1) / 2f) * spacing;
        _pips[i] = Shapes.Box(_root, "Step", new Vector3(x, Look.ToteHeight + PipSize / 2f, 0f), Vector3.one * PipSize, Look.PipOpen);
      }
      _label = ui.Text(ui.ToteLabels, "Tote label", Look.BodyTextSize, TextAnchor.LowerCenter, Look.Text, bold: true);
    }

    public void Update(Vector3 position, float yaw, int stepsDone, string label, bool labelBelow, Camera camera, UiKit ui) {
      _root.position = position;
      _root.rotation = Quaternion.Euler(0f, yaw, 0f);
      if (stepsDone != _stepsShown) {
        _stepsShown = stepsDone;
        for (int i = 0; i < _pips.Length; i++) {
          Shapes.Paint(_pips[i], i < stepsDone ? Look.PipDone : Look.PipOpen);
        }
        _finishedBand.gameObject.SetActive(stepsDone >= _pips.Length);
      }
      UiKit.Set(_label, label);
      _label.alignment = labelBelow ? TextAnchor.UpperCenter : TextAnchor.LowerCenter;
      var anchor = labelBelow ? position : position + Vector3.up * (Look.ToteHeight + PipSize);
      ui.PinToWorld(_label.rectTransform, camera, anchor, new Vector2(0f, labelBelow ? -4f : 2f));
    }

    public void Destroy() {
      Object.Destroy(_root.gameObject);
      Object.Destroy(_label.gameObject);
    }
  }
}
