namespace BottleneckShift.View {
  using UnityEngine;

  public sealed class TargetFrame {
    const float BarWidth = 0.14f;
    const float BarHeight = 0.08f;
    const float BackingWidth = 0.26f;
    const float BackingHeight = 0.06f;

    readonly Transform _root;
    readonly Transform[] _bars = new Transform[4];
    readonly Transform[] _backings = new Transform[4];

    public TargetFrame(Transform parent, Color color) {
      _root = Shapes.Group(parent, "Target frame");
      for (int i = 0; i < _bars.Length; i++) {
        _backings[i] = Shapes.Box(_root, "Backing", Vector3.zero, Vector3.one, Look.TargetBacking).transform;
        _bars[i] = Shapes.Box(_root, "Bar", Vector3.zero, Vector3.one, color).transform;
      }
      _root.gameObject.SetActive(false);
    }

    public void Hide() {
      if (_root.gameObject.activeSelf) {
        _root.gameObject.SetActive(false);
      }
    }

    public void Show(Vector2 center, Vector2 halfSize, float height, float margin) {
      if (!_root.gameObject.activeSelf) {
        _root.gameObject.SetActive(true);
      }
      var half = halfSize + Vector2.one * margin;
      _root.position = new Vector3(center.x, height, center.y);
      Side(0, new Vector3(0f, 0f, half.y), true, half.x * 2f);
      Side(1, new Vector3(0f, 0f, -half.y), true, half.x * 2f);
      Side(2, new Vector3(half.x, 0f, 0f), false, half.y * 2f);
      Side(3, new Vector3(-half.x, 0f, 0f), false, half.y * 2f);
    }

    void Side(int index, Vector3 middle, bool alongX, float length) {
      Place(_backings[index], middle, alongX, length + BackingWidth, BackingWidth, BackingHeight);
      Place(_bars[index], middle, alongX, length + BarWidth, BarWidth, BarHeight);
    }

    static void Place(Transform bar, Vector3 middle, bool alongX, float length, float width, float height) {
      bar.localPosition = middle + Vector3.up * (height / 2f);
      bar.localScale = alongX ? new Vector3(length, height, width) : new Vector3(width, height, length);
    }

    public void Destroy() => Object.Destroy(_root.gameObject);
  }
}
