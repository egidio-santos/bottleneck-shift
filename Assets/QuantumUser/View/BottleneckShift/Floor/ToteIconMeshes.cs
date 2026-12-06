namespace BottleneckShift.View {
  using System.Collections.Generic;
  using UnityEngine;

  public static class ToteIconMeshes {
    const float IconHalfMetres = 0.12f;
    const float TileHalfMetres = 0.165f;
    const float TileDepth = 0.1f;
    const float SolidDepth = 0.2f;
    const float CutDepth = 0.3f;
    const int MaxPartTypes = 8;

    static readonly Mesh[] Tiles = new Mesh[MaxPartTypes];
    static readonly Mesh[] Solids = new Mesh[MaxPartTypes];
    static readonly List<CombineInstance> Pieces = new List<CombineInstance>();
    static float _builtForSize;

    public static Mesh Tile(int partType, float toteSize) => Get(Tiles, partType, toteSize);

    public static Mesh Solid(int partType, float toteSize) => Get(Solids, partType, toteSize);

    static Mesh Get(Mesh[] meshes, int partType, float toteSize) {
      if (!Mathf.Approximately(_builtForSize, toteSize)) {
        _builtForSize = toteSize;
        System.Array.Clear(Tiles, 0, MaxPartTypes);
        System.Array.Clear(Solids, 0, MaxPartTypes);
      }
      var index = Mathf.Abs(partType) % MaxPartTypes;
      if (meshes[index] == null) {
        Build(index, toteSize);
      }
      return meshes[index];
    }

    static void Build(int index, float toteSize) {
      var shape = Icons.PartShape(index);
      var tileHalf = TileHalfMetres / IconHalfMetres;
      Pieces.Clear();
      for (int side = 0; side < 4; side++) {
        var face = Face(side, toteSize);
        var tile = Matrix4x4.TRS(new Vector3(0f, 0f, -TileDepth / 2f), Quaternion.identity, new Vector3(tileHalf * 2f, tileHalf * 2f, TileDepth));
        Pieces.Add(new CombineInstance { mesh = Meshes.Cube, transform = face * tile });
        shape.AddCuts(Pieces, face, CutDepth);
      }
      Tiles[index] = Combine("Tote icon tile");
      Pieces.Clear();
      for (int side = 0; side < 4; side++) {
        shape.AddSolids(Pieces, Face(side, toteSize), SolidDepth);
      }
      Solids[index] = Combine("Tote icon");
    }

    static Matrix4x4 Face(int side, float toteSize) {
      var yaw = side * 90f;
      var rotation = Quaternion.Euler(0f, yaw, 0f);
      var outward = rotation * Vector3.back;
      var position = outward * (toteSize / 2f) + Vector3.up * (Look.ToteHeight / 2f);
      return Matrix4x4.TRS(position, rotation, Vector3.one * IconHalfMetres);
    }

    static Mesh Combine(string name) {
      var mesh = new Mesh { name = name };
      mesh.CombineMeshes(Pieces.ToArray(), true, true);
      return mesh;
    }
  }
}
