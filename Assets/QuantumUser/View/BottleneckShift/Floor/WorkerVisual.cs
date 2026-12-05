namespace BottleneckShift.View {
  using UnityEngine;

  public sealed class WorkerVisual {
    const float TurnDegreesPerSecond = 900f;
    const float DashLookSeconds = 0.3f;
    const float BodyDiameter = 0.7f;
    const float LabelPadding = 10f;

    readonly Transform _root;
    readonly Transform _body;
    readonly Transform _streaks;
    readonly RectTransform _label;
    public readonly TargetFrame TargetFrame;
    float _dashLookUntil;
    bool _placed;

    public WorkerVisual(Transform parent, UiKit ui, Color color, string label) {
      _root = Shapes.Group(parent, "Worker " + label);
      Shapes.Primitive(PrimitiveType.Cylinder, _root, "Ring", new Vector3(0f, 0.01f, 0f), new Vector3(0.95f, 0.01f, 0.95f), color);
      _body = Shapes.Group(_root, "Body");
      Shapes.Primitive(PrimitiveType.Capsule, _body, "Capsule", new Vector3(0f, Look.WorkerHeight / 2f, 0f),
        new Vector3(BodyDiameter, Look.WorkerHeight / 2f, BodyDiameter), color);
      Shapes.Box(_body, "Nose", new Vector3(0f, Look.WorkerHeight * 0.72f, BodyDiameter * 0.45f), new Vector3(0.28f, 0.2f, 0.3f), Look.Darker(color, 0.45f));
      Shapes.Box(_body, "Visor", new Vector3(0f, Look.WorkerHeight * 0.85f, BodyDiameter * 0.38f), new Vector3(0.5f, 0.12f, 0.12f), Look.PipOpen);
      _streaks = Shapes.Group(_root, "Dash streaks");
      for (int i = 0; i < 3; i++) {
        var x = (i - 1) * 0.28f;
        Shapes.Box(_streaks, "Streak", new Vector3(x, 0.35f + 0.3f * (i % 2), -0.75f - 0.15f * (i % 2)), new Vector3(0.07f, 0.07f, 0.9f), Color.white);
      }
      _streaks.gameObject.SetActive(false);
      TargetFrame = new TargetFrame(parent, color);

      var chip = UiKit.Box(ui.WorkerLabels, "Label " + label, Look.PanelSolid);
      var text = ui.Text(chip.rectTransform, "Text", Look.TitleTextSize, TextAnchor.MiddleCenter, color, bold: true);
      text.text = label;
      UiKit.Stretch(text.rectTransform);
      var chipSize = new Vector2(text.preferredWidth + LabelPadding * 2f, Look.TitleTextSize + LabelPadding);
      _label = UiKit.Place(chip.rectTransform, Vector2.zero, new Vector2(0.5f, 0f), Vector2.zero, chipSize);
    }

    public void Update(Vector2 position, Vector2 facing, bool dashing, Camera camera, UiKit ui) {
      _root.position = new Vector3(position.x, 0f, position.y);
      var facingRotation = Quaternion.Euler(0f, Look.Yaw(facing), 0f);
      _root.rotation = _placed ? Quaternion.RotateTowards(_root.rotation, facingRotation, TurnDegreesPerSecond * Time.deltaTime) : facingRotation;
      _placed = true;

      if (dashing) {
        _dashLookUntil = Time.time + DashLookSeconds;
      }
      var dashLook = Time.time < _dashLookUntil;
      _streaks.gameObject.SetActive(dashLook);
      _body.localScale = dashLook ? new Vector3(0.8f, 0.9f, 1.3f) : Vector3.one;
      _body.localRotation = dashLook ? Quaternion.Euler(18f, 0f, 0f) : Quaternion.identity;

      ui.PinToWorld(_label, camera, _root.position + Vector3.up * Look.WorkerHeight, new Vector2(0f, 22f));
    }

    public void Destroy() {
      Object.Destroy(_root.gameObject);
      Object.Destroy(_label.gameObject);
      TargetFrame.Destroy();
    }
  }
}
