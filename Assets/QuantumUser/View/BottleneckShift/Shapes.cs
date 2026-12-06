namespace BottleneckShift.View {
  using UnityEngine;

  public static class Shapes {
    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    static readonly MaterialPropertyBlock SharedBlock = new MaterialPropertyBlock();
    static Material _surface;

    public static void UseSurface(Material surface) => _surface = surface;

    public static Renderer Box(Transform parent, string name, Vector3 localPosition, Vector3 size, Color color) {
      return Primitive(PrimitiveType.Cube, parent, name, localPosition, size, color);
    }

    public static Renderer Primitive(PrimitiveType type, Transform parent, string name, Vector3 localPosition, Vector3 scale, Color color) {
      var go = GameObject.CreatePrimitive(type);
      go.name = name;
      Object.Destroy(go.GetComponent<Collider>());
      go.transform.SetParent(parent, false);
      go.transform.localPosition = localPosition;
      go.transform.localScale = scale;
      var renderer = go.GetComponent<Renderer>();
      renderer.sharedMaterial = _surface;
      Paint(renderer, color);
      return renderer;
    }

    public static void Paint(Renderer renderer, Color color) {
      SharedBlock.Clear();
      SharedBlock.SetColor(BaseColor, color);
      renderer.SetPropertyBlock(SharedBlock);
    }

    public static Transform Group(Transform parent, string name) {
      var go = new GameObject(name);
      go.transform.SetParent(parent, false);
      return go.transform;
    }
  }
}
