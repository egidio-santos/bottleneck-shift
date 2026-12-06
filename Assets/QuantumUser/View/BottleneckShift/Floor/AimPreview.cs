namespace BottleneckShift.View {
  using UnityEngine;

  public enum AimMark {
    Lands,
    Caught,
    Breaks
  }

  public sealed class AimPreview {
    public const int DotCount = 10;
    const float DotSize = 0.24f;
    const float RingDiameter = 1.0f;
    const float RingWidth = 0.14f;
    const float CentreDiameter = 0.3f;
    const float CatchRingDiameter = 1.5f;
    const float CatchRingWidth = 0.16f;
    const float CatchPointerSize = 0.34f;
    const float CatchPointerAboveHead = 0.45f;
    const float CatchPointerBobMetres = 0.08f;
    const float CrossLength = 1.0f;
    const float CrossWidth = 0.18f;
    const float Backing = 0.1f;
    const float Layer = 0.012f;
    const float PulsePerSecond = 6f;

    readonly Transform _root;
    readonly Transform[] _dots = new Transform[DotCount];
    readonly Transform _safe;
    readonly Transform _caught;
    readonly Transform _pointer;
    readonly Transform _breaks;
    Transform _shown;

    public bool Visible => _root.gameObject.activeSelf;
    public Vector3 Dot(int index) => _dots[index].position;
    public Vector3 Marker => _shown.position;
    public Vector3 Pointer => _pointer.position;
    public bool PointerShown => _shown == _caught;

    public AimPreview(Transform parent, Color playerColor) {
      _root = Shapes.Group(parent, "Aim");
      for (int i = 0; i < DotCount; i++) {
        _dots[i] = Shapes.Primitive(PrimitiveType.Sphere, _root, "Dot", Vector3.zero, Vector3.one * DotSize, playerColor).transform;
      }
      _safe = Shapes.Group(_root, "Safe landing");
      Ring(_safe, RingDiameter, RingWidth);
      Disc(_safe, "Centre", CentreDiameter, 3, Look.Good);
      _caught = Shapes.Group(_root, "Caught");
      Ring(_caught, CatchRingDiameter, CatchRingWidth);
      _pointer = Shapes.Group(_root, "Catcher pointer");
      var backing = Shapes.Box(_pointer, "Backing", Vector3.zero, new Vector3(CatchPointerSize + Backing, CatchPointerSize + Backing, 0.04f), Look.TargetBacking);
      backing.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
      var face = Shapes.Box(_pointer, "Face", new Vector3(0f, 0f, -0.03f), new Vector3(CatchPointerSize, CatchPointerSize, 0.04f), Look.Good);
      face.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
      _breaks = Shapes.Group(_root, "Breaks here");
      foreach (var angle in new[] { 45f, -45f }) {
        Bar(_breaks, "Backing", angle, CrossLength + Backing, CrossWidth + Backing, 0, Look.TargetBacking);
        Bar(_breaks, "Bar", angle, CrossLength, CrossWidth, 1, Look.Bad);
      }
      _shown = _safe;
      _caught.gameObject.SetActive(false);
      _pointer.gameObject.SetActive(false);
      _breaks.gameObject.SetActive(false);
      _root.gameObject.SetActive(false);
    }

    static void Ring(Transform parent, float diameter, float width) {
      Disc(parent, "Backing", diameter + Backing, 0, Look.TargetBacking);
      Disc(parent, "Ring", diameter, 1, Look.Good);
      Disc(parent, "Inside", diameter - width * 2f, 2, Look.TargetBacking);
    }

    static void Disc(Transform parent, string name, float diameter, int layer, Color color) {
      Shapes.Primitive(PrimitiveType.Cylinder, parent, name, new Vector3(0f, layer * Layer, 0f), new Vector3(diameter, Layer / 2f, diameter), color);
    }

    static void Bar(Transform parent, string name, float angle, float length, float width, int layer, Color color) {
      var bar = Shapes.Box(parent, name, new Vector3(0f, layer * Layer, 0f), new Vector3(length, Layer, width), color);
      bar.transform.localRotation = Quaternion.Euler(0f, angle, 0f);
    }

    public void Show(Vector3 from, Vector3 arcEnd, Vector3 marker, AimMark mark, float time) {
      if (!_root.gameObject.activeSelf) {
        _root.gameObject.SetActive(true);
      }
      for (int i = 0; i < DotCount; i++) {
        _dots[i].position = ThrowArc.Point(from, arcEnd, (i + 1f) / (DotCount + 1f));
      }
      var shown = mark switch {
        AimMark.Caught => _caught,
        AimMark.Breaks => _breaks,
        _ => _safe,
      };
      if (shown != _shown) {
        _shown.gameObject.SetActive(false);
        shown.gameObject.SetActive(true);
        _pointer.gameObject.SetActive(mark == AimMark.Caught);
        _shown = shown;
      }
      var pulse = Mathf.Sin(time * PulsePerSecond);
      shown.position = marker;
      shown.localScale = Vector3.one * (1f + 0.08f * pulse);
      if (mark == AimMark.Caught) {
        _pointer.position = marker + Vector3.up * (Look.WorkerHeight + CatchPointerAboveHead + CatchPointerBobMetres * pulse);
      }
    }

    public void Hide() {
      if (_root.gameObject.activeSelf) {
        _root.gameObject.SetActive(false);
      }
    }

    public void Destroy() => Object.Destroy(_root.gameObject);
  }
}
