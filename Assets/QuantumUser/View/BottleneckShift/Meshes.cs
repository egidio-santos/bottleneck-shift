namespace BottleneckShift.View {
  using UnityEngine;

  public static class Meshes {
    static Mesh _cube;
    static Mesh _cylinder;

    public static Mesh Cube => _cube != null ? _cube : _cube = BuiltIn(PrimitiveType.Cube);

    public static Mesh Cylinder => _cylinder != null ? _cylinder : _cylinder = BuiltIn(PrimitiveType.Cylinder);

    static Mesh BuiltIn(PrimitiveType type) {
      var go = GameObject.CreatePrimitive(type);
      var mesh = go.GetComponent<MeshFilter>().sharedMesh;
      Object.Destroy(go);
      return mesh;
    }

    public static void Use(Renderer renderer, Mesh mesh) {
      var filter = renderer.GetComponent<MeshFilter>();
      if (filter.sharedMesh != mesh) {
        filter.sharedMesh = mesh;
      }
    }
  }
}
