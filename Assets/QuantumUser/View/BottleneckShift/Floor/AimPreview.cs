namespace BottleneckShift.View {
  using UnityEngine;

  public sealed class AimPreview {
    const int DotCount = 12;
    const float DotSize = 0.14f;
    const float RingDiameter = 1.0f;
    const float RingWidth = 0.14f;
    const float CentreDiameter = 0.3f;
    const float CrossLength = 1.0f;
    const float CrossWidth = 0.18f;
    const float Backing = 0.1f;
    const float Layer = 0.012f;
    const float PulsePerSecond = 6f;

    readonly Transform _root;
    readonly Transform[] _dots = new Transform[DotCount];
    readonly Transform _safe;
    readonly Transform _breaks;

    public AimPreview(Transform parent, Color playerColor) {
      _root = Shapes.Group(parent, "Aim");
      for (int i = 0; i < DotCount; i++) {
        _dots[i] = Shapes.Primitive(PrimitiveType.Sphere, _root, "Dot", Vector3.zero, Vector3.one * DotSize, playerColor).transform;
      }
      _safe = Shapes.Group(_root, "Safe landing");
      Disc(_safe, "Backing", RingDiameter + Backing, 0, Look.TargetBacking);
      Disc(_safe, "Ring", RingDiameter, 1, Look.Good);
      Disc(_safe, "Inside", RingDiameter - RingWidth * 2f, 2, Look.TargetBacking);
      Disc(_safe, "Centre", CentreDiameter, 3, Look.Good);
      _breaks = Shapes.Group(_root, "Breaks here");
      foreach (var angle in new[] { 45f, -45f }) {
        Bar(_breaks, "Backing", angle, CrossLength + Backing, CrossWidth + Backing, 0, Look.TargetBacking);
        Bar(_breaks, "Bar", angle, CrossLength, CrossWidth, 1, Look.Bad);
      }
      _breaks.gameObject.SetActive(false);
      _root.gameObject.SetActive(false);
    }

    static void Disc(Transform parent, string name, float diameter, int layer, Color color) {
      Shapes.Primitive(PrimitiveType.Cylinder, parent, name, new Vector3(0f, layer * Layer, 0f), new Vector3(diameter, Layer / 2f, diameter), color);
    }

    static void Bar(Transform parent, string name, float angle, float length, float width, int layer, Color color) {
      var bar = Shapes.Box(parent, name, new Vector3(0f, layer * Layer, 0f), new Vector3(length, Layer, width), color);
      bar.transform.localRotation = Quaternion.Euler(0f, angle, 0f);
    }

    public void Show(Vector3 from, Vector3 arcEnd, Vector3 marker, bool safe, float time) {
      if (!_root.gameObject.activeSelf) {
        _root.gameObject.SetActive(true);
      }
      for (int i = 0; i < DotCount; i++) {
        _dots[i].position = ThrowArc.Point(from, arcEnd, (i + 1f) / (DotCount + 1f));
      }
      if (_safe.gameObject.activeSelf != safe) {
        _safe.gameObject.SetActive(safe);
        _breaks.gameObject.SetActive(!safe);
      }
      var shown = safe ? _safe : _breaks;
      shown.position = marker;
      shown.localScale = Vector3.one * (1f + 0.08f * Mathf.Sin(time * PulsePerSecond));
    }

    public void Hide() {
      if (_root.gameObject.activeSelf) {
        _root.gameObject.SetActive(false);
      }
    }

    public void Destroy() => Object.Destroy(_root.gameObject);
  }
}
