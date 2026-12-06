namespace BottleneckShift.View {
  using System.Collections.Generic;
  using UnityEngine;

  public enum IconPrimitive {
    Circle,
    Box,
    Capsule,
    Triangle
  }

  public readonly struct IconPiece {
    public readonly IconPrimitive Primitive;
    public readonly bool Cut;
    public readonly Vector2 A;
    public readonly Vector2 B;
    public readonly Vector2 C;
    public readonly float Radius;

    public IconPiece(IconPrimitive primitive, bool cut, Vector2 a, Vector2 b, Vector2 c, float radius) {
      Primitive = primitive;
      Cut = cut;
      A = a;
      B = b;
      C = c;
      Radius = radius;
    }

    public float Distance(Vector2 p) => Primitive switch {
      IconPrimitive.Circle => (p - A).magnitude - Radius,
      IconPrimitive.Box => BoxDistance(p - A, B),
      IconPrimitive.Capsule => SegmentDistance(p, A, B) - Radius,
      _ => TriangleDistance(p, A, B, C),
    };

    static float BoxDistance(Vector2 p, Vector2 half) {
      var q = new Vector2(Mathf.Abs(p.x) - half.x, Mathf.Abs(p.y) - half.y);
      return Vector2.Max(q, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f);
    }

    static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b) {
      var ab = b - a;
      var t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
      return (p - (a + ab * t)).magnitude;
    }

    static float TriangleDistance(Vector2 p, Vector2 a, Vector2 b, Vector2 c) {
      var edge = Mathf.Min(SegmentDistance(p, a, b), Mathf.Min(SegmentDistance(p, b, c), SegmentDistance(p, c, a)));
      var inside = Side(p, a, b) == Side(p, b, c) && Side(p, b, c) == Side(p, c, a);
      return inside ? -edge : edge;
    }

    static bool Side(Vector2 p, Vector2 a, Vector2 b) => (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x) >= 0f;
  }

  public sealed class IconShape {
    readonly List<IconPiece> _pieces = new List<IconPiece>();

    public IReadOnlyList<IconPiece> Pieces => _pieces;

    public IconShape Circle(float x, float y, float radius, bool cut = false) =>
      Add(new IconPiece(IconPrimitive.Circle, cut, new Vector2(x, y), default, default, radius));

    public IconShape Box(float x, float y, float halfWidth, float halfHeight, bool cut = false) =>
      Add(new IconPiece(IconPrimitive.Box, cut, new Vector2(x, y), new Vector2(halfWidth, halfHeight), default, 0f));

    public IconShape Capsule(float ax, float ay, float bx, float by, float radius, bool cut = false) =>
      Add(new IconPiece(IconPrimitive.Capsule, cut, new Vector2(ax, ay), new Vector2(bx, by), default, radius));

    public IconShape Triangle(float ax, float ay, float bx, float by, float cx, float cy, bool cut = false) =>
      Add(new IconPiece(IconPrimitive.Triangle, cut, new Vector2(ax, ay), new Vector2(bx, by), new Vector2(cx, cy), 0f));

    IconShape Add(IconPiece piece) {
      _pieces.Add(piece);
      return this;
    }

    public float Distance(Vector2 p) {
      var distance = float.PositiveInfinity;
      foreach (var piece in _pieces) {
        var d = piece.Distance(p);
        distance = piece.Cut ? Mathf.Max(distance, -d) : Mathf.Min(distance, d);
      }
      return distance;
    }

    public Texture2D Rasterise(int size) {
      var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
      var pixels = new Color32[size * size];
      var unitsPerPixel = 2f / size;
      for (int y = 0; y < size; y++) {
        for (int x = 0; x < size; x++) {
          var p = new Vector2((x + 0.5f) * unitsPerPixel - 1f, (y + 0.5f) * unitsPerPixel - 1f);
          var coverage = Mathf.Clamp01(0.5f - Distance(p) / unitsPerPixel);
          pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(coverage * 255f));
        }
      }
      texture.SetPixels32(pixels);
      texture.Apply(false, true);
      return texture;
    }

    public void AddSolids(List<CombineInstance> into, Matrix4x4 face, float depth) => AddPieces(into, face, depth, false);

    public void AddCuts(List<CombineInstance> into, Matrix4x4 face, float depth) => AddPieces(into, face, depth, true);

    void AddPieces(List<CombineInstance> into, Matrix4x4 face, float depth, bool cuts) {
      foreach (var piece in _pieces) {
        if (piece.Cut != cuts) {
          continue;
        }
        switch (piece.Primitive) {
          case IconPrimitive.Circle:
            var disc = Matrix4x4.TRS(new Vector3(piece.A.x, piece.A.y, -depth / 2f), Quaternion.Euler(90f, 0f, 0f),
              new Vector3(piece.Radius * 2f, depth / 2f, piece.Radius * 2f));
            into.Add(new CombineInstance { mesh = Meshes.Cylinder, transform = face * disc });
            break;
          case IconPrimitive.Box:
            var box = Matrix4x4.TRS(new Vector3(piece.A.x, piece.A.y, -depth / 2f), Quaternion.identity, new Vector3(piece.B.x * 2f, piece.B.y * 2f, depth));
            into.Add(new CombineInstance { mesh = Meshes.Cube, transform = face * box });
            break;
        }
      }
    }
  }
}
