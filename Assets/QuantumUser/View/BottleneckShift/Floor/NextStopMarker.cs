namespace BottleneckShift.View {
  using UnityEngine;

  public sealed class NextStopMarker {
    const int ChevronCount = 3;
    const float ChevronSpacing = 0.3f;
    const float ArmLength = 0.38f;
    const float ArmWidth = 0.1f;
    const float FlowPerSecond = 1.4f;
    const float FirstGap = 0.25f;
    const float SideStepPerPlayer = 0.35f;

    readonly Transform _root;
    readonly Renderer[] _arms = new Renderer[ChevronCount * 2];
    readonly Color _color;
    float _fade;

    public NextStopMarker(Transform parent, Color color) {
      _color = color;
      _root = Shapes.Group(parent, "Next stop");
      for (int i = 0; i < ChevronCount; i++) {
        var chevron = Shapes.Group(_root, "Chevron");
        chevron.localPosition = new Vector3(0f, 0.015f, -(FirstGap + i * ChevronSpacing));
        for (int side = 0; side < 2; side++) {
          var sign = side == 0 ? -1f : 1f;
          var arm = Shapes.Box(chevron, "Arm", new Vector3(sign * ArmLength * 0.33f, 0f, -ArmLength * 0.33f), new Vector3(ArmWidth, 0.01f, ArmLength), color);
          arm.transform.localRotation = Quaternion.Euler(0f, -sign * 45f, 0f);
          _arms[i * 2 + side] = arm;
        }
      }
      _root.gameObject.SetActive(false);
    }

    public void Show(bool visible, Vector2 frontEdge, Vector2 front, int playerIndex, float time, float deltaTime) {
      _fade = Mathf.MoveTowards(_fade, visible ? 1f : 0f, deltaTime * 5f);
      var active = _fade > 0f;
      if (_root.gameObject.activeSelf != active) {
        _root.gameObject.SetActive(active);
      }
      if (!active) {
        return;
      }
      if (visible) {
        var side = new Vector2(-front.y, front.x) * ((playerIndex - 1.5f) * SideStepPerPlayer);
        var origin = frontEdge + side;
        _root.position = new Vector3(origin.x, 0f, origin.y);
        _root.rotation = Quaternion.LookRotation(new Vector3(-front.x, 0f, -front.y));
      }
      for (int i = 0; i < ChevronCount; i++) {
        var wave = Mathf.Repeat(time * FlowPerSecond - (ChevronCount - 1 - i) / (float)ChevronCount, 1f);
        var level = (0.35f + 0.65f * Mathf.Pow(1f - wave, 2f)) * _fade;
        var color = Color.Lerp(Look.Floor, _color, level);
        Shapes.Paint(_arms[i * 2], color);
        Shapes.Paint(_arms[i * 2 + 1], color);
      }
    }

    public void Destroy() => Object.Destroy(_root.gameObject);
  }
}
