namespace BottleneckShift.View {
  using UnityEngine;

  public sealed class UiSprites {
    const int CircleSize = 64;
    const int RoundedSize = 48;
    const int RoundedRadius = 14;

    public readonly Sprite Circle;
    public readonly Sprite Rounded;

    readonly Texture2D _circleTexture;
    readonly Texture2D _roundedTexture;

    public UiSprites() {
      _circleTexture = Draw(CircleSize, (x, y) => Coverage(Vector2.Distance(new Vector2(x, y), Vector2.one * (CircleSize / 2f)), CircleSize / 2f - 1f));
      Circle = Sprite.Create(_circleTexture, new Rect(0, 0, CircleSize, CircleSize), Vector2.one * 0.5f, 100f);
      _roundedTexture = Draw(RoundedSize, (x, y) => Coverage(RoundedDistance(x, y), RoundedRadius));
      var border = RoundedRadius + 1;
      Rounded = Sprite.Create(_roundedTexture, new Rect(0, 0, RoundedSize, RoundedSize), Vector2.one * 0.5f, 100f, 0, SpriteMeshType.FullRect,
        new Vector4(border, border, border, border));
    }

    static float RoundedDistance(float x, float y) {
      var inner = RoundedSize / 2f - RoundedRadius;
      var dx = Mathf.Max(0f, Mathf.Abs(x - RoundedSize / 2f) - inner);
      var dy = Mathf.Max(0f, Mathf.Abs(y - RoundedSize / 2f) - inner);
      return Mathf.Sqrt(dx * dx + dy * dy);
    }

    static float Coverage(float distance, float radius) => Mathf.Clamp01(radius - distance + 0.5f);

    static Texture2D Draw(int size, System.Func<float, float, float> alphaAt) {
      var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
      var pixels = new Color32[size * size];
      for (int y = 0; y < size; y++) {
        for (int x = 0; x < size; x++) {
          pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alphaAt(x + 0.5f, y + 0.5f) * 255f));
        }
      }
      texture.SetPixels32(pixels);
      texture.Apply(false, true);
      return texture;
    }

    public void Destroy() {
      Object.Destroy(Circle);
      Object.Destroy(Rounded);
      Object.Destroy(_circleTexture);
      Object.Destroy(_roundedTexture);
    }
  }
}
