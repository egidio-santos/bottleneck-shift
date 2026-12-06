namespace BottleneckShift.View {
  using UnityEngine;
  using UnityEngine.UI;

  public sealed class UiKit {
    public const float ReferenceWidth = 1920f;
    public const float ReferenceHeight = 1080f;

    public readonly RectTransform StationLabels;
    public readonly RectTransform ToteLabels;
    public readonly RectTransform WorkerLabels;
    public readonly RectTransform PopupLabels;
    public readonly RectTransform PromptLabels;
    public readonly RectTransform Hud;
    public readonly Font Font;
    public readonly UiSprites Sprites;
    public readonly Icons Icons;

    readonly RectTransform _canvas;
    readonly GameObject _worldLabels;

    public UiKit(Transform parent) {
      Font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
      Sprites = new UiSprites();
      Icons = new Icons();
      var canvasObject = new GameObject("Screen", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
      canvasObject.transform.SetParent(parent, false);
      var canvas = canvasObject.GetComponent<Canvas>();
      canvas.renderMode = RenderMode.ScreenSpaceOverlay;
      canvas.sortingOrder = 10;
      var scaler = canvasObject.GetComponent<CanvasScaler>();
      scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
      scaler.referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);
      scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Shrink;
      _canvas = (RectTransform)canvasObject.transform;
      var worldLabels = Stretch(Rect(_canvas, "World labels"));
      StationLabels = Stretch(Rect(worldLabels, "Station labels"));
      ToteLabels = Stretch(Rect(worldLabels, "Tote labels"));
      WorkerLabels = Stretch(Rect(worldLabels, "Worker labels"));
      PromptLabels = Stretch(Rect(worldLabels, "Prompts"));
      PopupLabels = Stretch(Rect(worldLabels, "Popups"));
      Hud = Stretch(Rect(_canvas, "HUD"));
      _worldLabels = worldLabels.gameObject;
    }

    public float Scale => _canvas.localScale.y;

    public void ShowWorldLabels(bool visible) {
      if (_worldLabels.activeSelf != visible) {
        _worldLabels.SetActive(visible);
      }
    }

    public static RectTransform Rect(Transform parent, string name) {
      var go = new GameObject(name, typeof(RectTransform));
      go.transform.SetParent(parent, false);
      return (RectTransform)go.transform;
    }

    public static RectTransform Stretch(RectTransform rect) {
      rect.anchorMin = Vector2.zero;
      rect.anchorMax = Vector2.one;
      rect.offsetMin = Vector2.zero;
      rect.offsetMax = Vector2.zero;
      return rect;
    }

    public static RectTransform Place(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size) {
      rect.anchorMin = anchor;
      rect.anchorMax = anchor;
      rect.pivot = pivot;
      rect.anchoredPosition = position;
      rect.sizeDelta = size;
      return rect;
    }

    public Text Text(Transform parent, string name, int size, TextAnchor alignment, Color color, bool bold = false) {
      var rect = Rect(parent, name);
      var text = rect.gameObject.AddComponent<Text>();
      text.font = Font;
      text.fontSize = size;
      text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
      text.alignment = alignment;
      text.color = color;
      text.horizontalOverflow = HorizontalWrapMode.Overflow;
      text.verticalOverflow = VerticalWrapMode.Overflow;
      text.raycastTarget = false;
      text.supportRichText = false;
      var outline = rect.gameObject.AddComponent<Outline>();
      outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
      outline.effectDistance = new Vector2(2f, -2f);
      return text;
    }

    public static Image Box(Transform parent, string name, Color color, Sprite sprite = null) {
      var rect = Rect(parent, name);
      var image = rect.gameObject.AddComponent<Image>();
      image.color = color;
      image.raycastTarget = false;
      if (sprite != null) {
        image.sprite = sprite;
        image.type = sprite.border == Vector4.zero ? Image.Type.Simple : Image.Type.Sliced;
      }
      return image;
    }

    public Image Rounded(Transform parent, string name, Color color) => Box(parent, name, color, Sprites.Rounded);

    public Image Circle(Transform parent, string name, Color color) => Box(parent, name, color, Sprites.Circle);

    public void Destroy() {
      Object.Destroy(_canvas.gameObject);
      Sprites.Destroy();
      Icons.Destroy();
    }

    public float ReferenceScreenHeight => _canvas.rect.height;

    public float ReferenceScreenWidth => _canvas.rect.width;

    public Vector2 ToCanvas(Vector3 screenPoint) => new Vector2(screenPoint.x, screenPoint.y) / Scale;

    public static void Set(Text text, string value) {
      if (text.text != value) {
        text.text = value;
      }
    }

    public static void Show(Component component, bool visible) {
      if (component.gameObject.activeSelf != visible) {
        component.gameObject.SetActive(visible);
      }
    }

    public void PinToWorld(RectTransform rect, Camera camera, Vector3 world, Vector2 offset) {
      var screen = camera.WorldToScreenPoint(world);
      Show(rect, screen.z > 0f);
      rect.position = new Vector3(screen.x, screen.y, 0f) + (Vector3)(offset * Scale);
    }
  }
}
