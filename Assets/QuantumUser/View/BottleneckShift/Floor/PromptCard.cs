namespace BottleneckShift.View {
  using UnityEngine;
  using UnityEngine.UI;

  public struct PromptLine {
    public SeatAction Button;
    public bool ShowButton;
    public bool Hold;
    public string Label;
    public bool IsRefusal;

    public static PromptLine Action(SeatAction button, string label, bool hold = false) =>
      new PromptLine { Button = button, ShowButton = true, Hold = hold, Label = label };

    public static PromptLine Refusal(SeatAction button, bool showButton, string label) =>
      new PromptLine { Button = button, ShowButton = showButton, Label = label, IsRefusal = true };

    public bool SameAs(PromptLine other) =>
      Button == other.Button && ShowButton == other.ShowButton && Hold == other.Hold && IsRefusal == other.IsRefusal &&
      ReferenceEquals(Label, other.Label);
  }

  public readonly struct ButtonFace {
    public readonly string Text;
    public readonly bool Round;
    public readonly Color Color;

    public ButtonFace(string text, bool round, Color color) {
      Text = text;
      Round = round;
      Color = color;
    }
  }

  public sealed class PromptCard {
    public const int MaxLines = 2;
    const float Padding = 8f;
    const float LineHeight = 54f;
    const float GlyphSize = 48f;
    const float Gap = 10f;
    const int TagTextSize = 40;
    const int LineTextSize = 38;
    const int GlyphTextSize = 36;
    const int PunctuationGlyphTextSize = 56;

    sealed class Line {
      public RectTransform Root;
      public Text Hold;
      public Image Glyph;
      public Text GlyphText;
      public Outline GlyphOutline;
      public Text Label;
      public PromptLine Shown;
      public ButtonFace Face;
    }

    readonly RectTransform _root;
    readonly Image _background;
    readonly RectTransform _tag;
    readonly Text _tagText;
    readonly Line[] _lines = new Line[MaxLines];
    readonly Sprite _round;
    readonly Sprite _rounded;
    int _lineCount = -1;
    bool _dirty = true;
    Punch _punch;

    public Vector2 Size { get; private set; }
    public Vector2 Smoothed;
    public bool Placed;

    public RectTransform Rect => _root;

    public PromptCard(UiKit ui, string tag, Color color, string holdWord) {
      _round = ui.Sprites.Circle;
      _rounded = ui.Sprites.Rounded;
      _background = ui.Rounded(ui.PromptLabels, "Prompt " + tag, Look.PanelSolid);
      _root = _background.rectTransform;
      _root.anchorMin = Vector2.zero;
      _root.anchorMax = Vector2.zero;
      _root.pivot = new Vector2(0.5f, 1f);

      var tagBox = ui.Rounded(_root, "Tag", color);
      _tag = tagBox.rectTransform;
      _tagText = ui.Text(_tag, "Text", TagTextSize, TextAnchor.MiddleCenter, Look.Text, bold: true);
      _tagText.text = tag;
      UiKit.Stretch(_tagText.rectTransform);

      for (int i = 0; i < MaxLines; i++) {
        var line = new Line { Root = UiKit.Rect(_root, "Line") };
        line.Hold = ui.Text(line.Root, "Hold", LineTextSize, TextAnchor.MiddleLeft, Look.Text, bold: true);
        line.Hold.text = holdWord;
        line.Glyph = UiKit.Box(line.Root, "Button", Color.white, _round);
        line.GlyphText = ui.Text(line.Glyph.rectTransform, "Letter", GlyphTextSize, TextAnchor.MiddleCenter, Look.Text, bold: true);
        UiKit.Stretch(line.GlyphText.rectTransform);
        line.GlyphOutline = line.GlyphText.GetComponent<Outline>();
        line.Label = ui.Text(line.Root, "Label", LineTextSize, TextAnchor.MiddleLeft, Look.Text, bold: true);
        _lines[i] = line;
      }
    }

    public void Show(int count, PromptLine first, PromptLine second, ButtonFace carry, ButtonFace use, ButtonFace dash) {
      if (count != _lineCount) {
        _lineCount = count;
        _dirty = true;
        if (count > 0) {
          _punch.Kick(2.5f);
        }
      }
      SetLine(0, count > 0, first, carry, use, dash);
      SetLine(1, count > 1, second, carry, use, dash);
      if (_dirty) {
        Layout();
        _dirty = false;
      }
    }

    void SetLine(int index, bool visible, PromptLine content, ButtonFace carry, ButtonFace use, ButtonFace dash) {
      var line = _lines[index];
      UiKit.Show(line.Root, visible);
      if (!visible) {
        return;
      }
      var face = content.Button switch {
        SeatAction.Carry => carry,
        SeatAction.Dash => dash,
        _ => use,
      };
      if (content.SameAs(line.Shown) && ReferenceEquals(face.Text, line.Face.Text) && face.Round == line.Face.Round && face.Color == line.Face.Color) {
        return;
      }
      if (!content.SameAs(line.Shown)) {
        _punch.Kick(1.5f);
      }
      line.Shown = content;
      line.Face = face;
      _dirty = true;
    }

    void Layout() {
      var tagWidth = _tagText.preferredWidth + 20f;
      var height = _lineCount > 0 ? _lineCount * LineHeight + Padding * 2f : LineHeight;
      if (_lineCount == 0) {
        UiKit.Place(_tag, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(Padding * 0.5f, 0f), new Vector2(tagWidth, LineHeight - Padding));
        Size = new Vector2(tagWidth + Padding, LineHeight);
        _root.sizeDelta = Size;
        return;
      }
      UiKit.Place(_tag, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(Padding, -Padding), new Vector2(tagWidth, height - Padding * 2f));
      var x = Padding + tagWidth + Gap;
      var width = x;
      for (int i = 0; i < _lineCount; i++) {
        width = Mathf.Max(width, x + LayoutLine(_lines[i], -Padding - i * LineHeight, x) + Padding + 4f);
      }
      Size = new Vector2(width, height);
      _root.sizeDelta = Size;
    }

    float LayoutLine(Line line, float y, float left) {
      var content = line.Shown;
      UiKit.Place(line.Root, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(left, y), new Vector2(10f, LineHeight));
      var x = 0f;
      UiKit.Show(line.Hold, content.Hold);
      if (content.Hold) {
        var holdWidth = line.Hold.preferredWidth;
        UiKit.Place(line.Hold.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(x, 0f), new Vector2(holdWidth, LineHeight));
        x += holdWidth + 8f;
      }
      UiKit.Show(line.Glyph, content.ShowButton);
      if (content.ShowButton) {
        line.GlyphText.text = line.Face.Text;
        line.GlyphText.fontSize = IsPunctuationKey(line.Face.Text) ? PunctuationGlyphTextSize : GlyphTextSize;
        line.GlyphOutline.enabled = line.Face.Round;
        line.Glyph.sprite = line.Face.Round ? _round : _rounded;
        line.Glyph.type = line.Face.Round ? Image.Type.Simple : Image.Type.Sliced;
        var glyphColor = content.IsRefusal ? Look.Darker(line.Face.Color, 0.45f) : line.Face.Color;
        line.Glyph.color = glyphColor;
        line.GlyphText.color = line.Face.Round ? Look.Text : Look.KeyText;
        if (content.IsRefusal) {
          line.GlyphText.color = Look.TextDim;
        }
        var glyphWidth = line.Face.Round ? GlyphSize : Mathf.Max(GlyphSize, line.GlyphText.preferredWidth + 20f);
        UiKit.Place(line.Glyph.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(x, 0f), new Vector2(glyphWidth, GlyphSize));
        x += glyphWidth + 10f;
      }
      line.Label.text = content.Label;
      line.Label.color = content.IsRefusal ? Look.RefusalText : Look.Text;
      var labelWidth = line.Label.preferredWidth;
      UiKit.Place(line.Label.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(x, 0f), new Vector2(labelWidth, LineHeight));
      return x + labelWidth;
    }

    static bool IsPunctuationKey(string text) => text != null && text.Length == 1 && !char.IsLetterOrDigit(text[0]);

    public void PlaceAt(Vector2 canvasTopCenter, float scale, float deltaTime) {
      var punch = _punch.Update(deltaTime);
      _root.localScale = Vector3.one * (1f + punch * 0.25f);
      _root.position = new Vector3(canvasTopCenter.x * scale, canvasTopCenter.y * scale, 0f);
    }

    public void SetVisible(bool visible) => UiKit.Show(_root, visible);

    public void Destroy() => Object.Destroy(_root.gameObject);
  }
}
