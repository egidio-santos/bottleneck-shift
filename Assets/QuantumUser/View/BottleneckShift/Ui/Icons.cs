namespace BottleneckShift.View {
  using System.Collections.Generic;
  using UnityEngine;

  public enum Glyph {
    Play,
    Hand,
    Wrench,
    Gear,
    Lift,
    Cross,
    Check,
    Truck,
    Flag,
    Clock,
    Alert,
    Ring,
    Disc,
    Pointer,
    PipOpen
  }

  public sealed class Icons {
    const int IconPixels = 128;
    const int RingPixels = 256;

    static readonly IconShape[] PartShapes = {
      Flange(),
      Bracket(),
      Plate(),
      Spool(),
    };

    readonly List<Texture2D> _textures = new List<Texture2D>();
    readonly List<Sprite> _sprites = new List<Sprite>();
    readonly Sprite[] _parts = new Sprite[PartShapes.Length];
    readonly Sprite[] _glyphs;

    public Icons() {
      for (int i = 0; i < PartShapes.Length; i++) {
        _parts[i] = Make(PartShapes[i], IconPixels);
      }
      var glyphs = (Glyph[])System.Enum.GetValues(typeof(Glyph));
      _glyphs = new Sprite[glyphs.Length];
      foreach (var glyph in glyphs) {
        _glyphs[(int)glyph] = Make(GlyphShape(glyph), glyph == Glyph.Ring ? RingPixels : IconPixels);
      }
    }

    public Sprite Part(int partType) => _parts[Mathf.Abs(partType) % _parts.Length];

    public Sprite this[Glyph glyph] => _glyphs[(int)glyph];

    public static IconShape PartShape(int partType) => PartShapes[Mathf.Abs(partType) % PartShapes.Length];

    public const float RingInnerRadius = 0.76f;

    Sprite Make(IconShape shape, int pixels) {
      var texture = shape.Rasterise(pixels);
      var sprite = Sprite.Create(texture, new Rect(0, 0, pixels, pixels), Vector2.one * 0.5f, 100f);
      _textures.Add(texture);
      _sprites.Add(sprite);
      return sprite;
    }

    static IconShape Flange() {
      var bolt = 0.445f;
      return new IconShape().Circle(0f, 0f, 0.92f).Circle(0f, 0f, 0.34f, true).Circle(bolt, bolt, 0.12f, true).Circle(-bolt, bolt, 0.12f, true)
        .Circle(-bolt, -bolt, 0.12f, true).Circle(bolt, -bolt, 0.12f, true);
    }

    static IconShape Bracket() =>
      new IconShape().Box(-0.5f, 0f, 0.32f, 0.88f).Box(0.03f, -0.56f, 0.85f, 0.32f).Circle(-0.5f, 0.42f, 0.14f, true).Circle(0.5f, -0.56f, 0.14f, true);

    static IconShape Plate() =>
      new IconShape().Box(0f, 0f, 0.88f, 0.62f).Circle(0.6f, 0.36f, 0.12f, true).Circle(-0.6f, 0.36f, 0.12f, true).Circle(0.6f, -0.36f, 0.12f, true)
        .Circle(-0.6f, -0.36f, 0.12f, true);

    static IconShape Spool() => new IconShape().Box(0f, 0f, 0.9f, 0.22f).Box(-0.55f, 0f, 0.14f, 0.6f).Box(0.55f, 0f, 0.14f, 0.6f);

    static IconShape GlyphShape(Glyph glyph) {
      var shape = new IconShape();
      switch (glyph) {
        case Glyph.Play:
          return shape.Triangle(-0.5f, -0.75f, -0.5f, 0.75f, 0.8f, 0f);
        case Glyph.Hand:
          return shape.Capsule(-0.39f, -0.1f, -0.39f, 0.5f, 0.13f).Capsule(-0.13f, -0.1f, -0.13f, 0.78f, 0.13f).Capsule(0.13f, -0.1f, 0.13f, 0.74f, 0.13f)
            .Capsule(0.39f, -0.1f, 0.39f, 0.5f, 0.13f).Box(0f, -0.4f, 0.52f, 0.42f).Capsule(-0.48f, -0.42f, -0.86f, 0.04f, 0.14f);
        case Glyph.Wrench:
          return shape.Capsule(-0.68f, -0.68f, 0.2f, 0.2f, 0.17f).Circle(0.4f, 0.4f, 0.44f).Circle(0.7f, 0.7f, 0.32f, true);
        case Glyph.Gear:
          shape.Circle(0f, 0f, 0.62f);
          for (int i = 0; i < 8; i++) {
            var angle = i * Mathf.PI / 4f;
            shape.Capsule(Mathf.Cos(angle) * 0.5f, Mathf.Sin(angle) * 0.5f, Mathf.Cos(angle) * 0.8f, Mathf.Sin(angle) * 0.8f, 0.15f);
          }
          return shape.Circle(0f, 0f, 0.26f, true);
        case Glyph.Lift:
          return shape.Capsule(0f, -0.25f, 0f, 0.4f, 0.15f).Triangle(-0.52f, 0.22f, 0.52f, 0.22f, 0f, 0.9f).Box(0f, -0.78f, 0.78f, 0.12f)
            .Box(-0.68f, -0.58f, 0.1f, 0.26f).Box(0.68f, -0.58f, 0.1f, 0.26f);
        case Glyph.Cross:
          return shape.Capsule(-0.6f, -0.6f, 0.6f, 0.6f, 0.18f).Capsule(-0.6f, 0.6f, 0.6f, -0.6f, 0.18f);
        case Glyph.Check:
          return shape.Capsule(-0.66f, 0.02f, -0.2f, -0.5f, 0.18f).Capsule(-0.2f, -0.5f, 0.7f, 0.56f, 0.18f);
        case Glyph.Truck:
          return shape.Box(-0.26f, 0.1f, 0.6f, 0.42f).Box(0.58f, -0.06f, 0.28f, 0.26f).Box(0.6f, 0.06f, 0.12f, 0.09f, true).Circle(-0.5f, -0.46f, 0.2f)
            .Circle(0.5f, -0.46f, 0.2f);
        case Glyph.Flag:
          return shape.Capsule(-0.55f, -0.88f, -0.55f, 0.82f, 0.1f).Triangle(-0.5f, 0.84f, -0.5f, -0.04f, 0.8f, 0.4f);
        case Glyph.Clock:
          return shape.Circle(0f, -0.08f, 0.84f).Circle(0f, -0.08f, 0.64f, true).Capsule(0f, -0.08f, 0f, 0.4f, 0.1f).Capsule(0f, -0.08f, 0.32f, -0.22f, 0.1f)
            .Box(0f, 0.86f, 0.18f, 0.11f);
        case Glyph.Alert:
          return shape.Capsule(0f, -0.06f, 0f, 0.62f, 0.17f).Circle(0f, -0.58f, 0.18f);
        case Glyph.Ring:
          return shape.Circle(0f, 0f, 0.98f).Circle(0f, 0f, RingInnerRadius, true);
        case Glyph.Disc:
          return shape.Circle(0f, 0f, 0.98f);
        case Glyph.Pointer:
          return shape.Triangle(-0.9f, 0.7f, 0.9f, 0.7f, 0f, -0.8f);
        default:
          return shape.Circle(0f, 0f, 0.92f).Circle(0f, 0f, 0.58f, true);
      }
    }

    public void Destroy() {
      foreach (var sprite in _sprites) {
        Object.Destroy(sprite);
      }
      foreach (var texture in _textures) {
        Object.Destroy(texture);
      }
    }
  }
}
