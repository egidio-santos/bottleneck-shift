namespace BottleneckShift.View {
  using UnityEngine;
  using UnityEngine.UI;

  public sealed class PartTile {
    const float FrameShare = 0.08f;
    const float IconShare = 0.74f;

    readonly Icons _icons;
    readonly Image _frame;
    readonly Image _tile;
    readonly Image _icon;
    int _partType = -1;

    public RectTransform Rect => _frame.rectTransform;
    public Image Icon => _icon;

    public PartTile(UiKit ui, Transform parent, string name, float size) {
      _icons = ui.Icons;
      _frame = ui.Rounded(parent, name, Look.IconTile);
      _frame.rectTransform.sizeDelta = Vector2.one * size;
      _tile = ui.Rounded(_frame.rectTransform, "Tile", Look.IconTile);
      UiKit.Stretch(_tile.rectTransform);
      _tile.rectTransform.offsetMin = Vector2.one * (size * FrameShare);
      _tile.rectTransform.offsetMax = -Vector2.one * (size * FrameShare);
      _icon = UiKit.Box(_frame.rectTransform, "Icon", Color.white, _icons.Part(0));
      UiKit.Place(_icon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * (size * IconShare));
    }

    public void Show(int partType, float dim) {
      if (partType != _partType) {
        _partType = partType;
        _icon.sprite = _icons.Part(partType);
      }
      _icon.color = Color.Lerp(Look.PartType(partType), Look.IconDim, dim);
    }

    public void ShowGlyph(Glyph glyph, Color color) {
      _partType = -1;
      var sprite = _icons[glyph];
      if (_icon.sprite != sprite) {
        _icon.sprite = sprite;
      }
      _icon.color = color;
    }

    public void SetFrame(Color color) => _frame.color = color;

    public void SetTile(Color color) => _tile.color = color;

    public void Destroy() => Object.Destroy(_frame.gameObject);
  }
}
