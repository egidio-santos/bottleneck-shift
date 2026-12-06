namespace BottleneckShift.View {
  using System.Collections.Generic;
  using UnityEngine;
  using UnityEngine.UI;

  public sealed class OrderCards {
    const int CardCount = 5;
    const int MaxUpcomingCards = 2;
    const int MaxPips = 8;
    const float CardWidth = (HudLayout.OrdersWidth - (CardCount - 1) * HudLayout.CardGap) / CardCount;
    const float CardHeight = HudLayout.RowHeight;
    const float Pad = 8f;
    const float TileSize = 62f;
    const float PipSize = 22f;
    const float SmallPipSize = 16f;
    const float PipGap = 6f;
    const float BarHeight = 12f;
    const float AlertSize = 40f;
    const float StampSize = 64f;
    const float OutlineWidth = 5f;
    const float ArrivalFlashSeconds = 1.2f;
    const float FadeSeconds = 0.5f;
    const float ClosedEndScale = 0.7f;
    const float UpcomingScale = 0.92f;
    const float ArrivalGlyphSize = 26f;

    sealed class Card {
      public RectTransform Root;
      public RectTransform Body;
      public CanvasGroup Fade;
      public Image Outline;
      public Image Background;
      public PartTile Tile;
      public Text Price;
      public RectTransform PipRow;
      public Image[] Pips;
      public Image BarBack;
      public Image Bar;
      public Image ArrivalGlyph;
      public Text Arrival;
      public Image Alert;
      public Image Stamp;
      public Image StampGlyph;
      public int Order = -1;
      public OrderState StateShown = (OrderState)(-1);
      public long PriceShown = long.MinValue;
      public int FilledShown = -1;
      public int QuantityShown = -1;
      public int ArrivalShown = int.MinValue;
      public Punch Punch;
    }

    readonly ScreenText _text;
    readonly Icons _icons;
    readonly RectTransform _strip;
    readonly Card[] _cards = new Card[CardCount];
    readonly List<OrderReading> _onBoard = new List<OrderReading>();
    readonly HashSet<int> _kicked = new HashSet<int>();

    static readonly IComparer<OrderReading> ArrivalOrder =
      Comparer<OrderReading>.Create((a, b) => a.Order.ArrivalTick != b.Order.ArrivalTick ? a.Order.ArrivalTick.CompareTo(b.Order.ArrivalTick)
        : a.ScheduleIndex.CompareTo(b.ScheduleIndex));

    public OrderCards(UiKit ui, ScreenText text) {
      _text = text;
      _icons = ui.Icons;
      _strip = UiKit.Place(UiKit.Rect(ui.Hud, "Order cards"), new Vector2(0f, 1f), new Vector2(0f, 1f),
        new Vector2(HudLayout.OrdersLeft, -HudLayout.SafeY), new Vector2(HudLayout.OrdersWidth, CardHeight));
      for (int i = 0; i < CardCount; i++) {
        _cards[i] = CreateCard(ui, i);
      }
    }

    Card CreateCard(UiKit ui, int index) {
      var card = new Card();
      card.Root = UiKit.Place(UiKit.Rect(_strip, "Order slot"), new Vector2(0f, 1f), new Vector2(0.5f, 1f),
        new Vector2(index * (CardWidth + HudLayout.CardGap) + CardWidth / 2f, 0f), new Vector2(CardWidth, CardHeight));
      card.Body = UiKit.Stretch(UiKit.Rect(card.Root, "Body"));
      card.Fade = card.Body.gameObject.AddComponent<CanvasGroup>();
      card.Fade.interactable = false;
      card.Fade.blocksRaycasts = false;
      card.Outline = ui.Rounded(card.Body, "Outline", Look.Warn);
      UiKit.Stretch(card.Outline.rectTransform);
      card.Outline.rectTransform.offsetMin = -Vector2.one * OutlineWidth;
      card.Outline.rectTransform.offsetMax = Vector2.one * OutlineWidth;
      card.Background = ui.Rounded(card.Body, "Background", Look.Panel);
      UiKit.Stretch(card.Background.rectTransform);

      card.Tile = new PartTile(ui, card.Body, "Part", TileSize);
      TopLeft(card.Tile.Rect, Pad, Pad, TileSize, TileSize);
      card.Price = ui.Text(card.Body, "Price", HudLayout.ValueTextSize + 4, TextAnchor.MiddleCenter, Look.Text, bold: true);
      var priceLeft = Pad + TileSize + 4f;
      TopLeft(card.Price.rectTransform, priceLeft, Pad, CardWidth - priceLeft - Pad, TileSize);

      var pipTop = Pad + TileSize + 6f;
      card.PipRow = TopLeft(UiKit.Rect(card.Body, "Pips"), Pad, pipTop, CardWidth - Pad * 2f, PipSize);
      card.Pips = new Image[MaxPips];
      for (int i = 0; i < MaxPips; i++) {
        card.Pips[i] = UiKit.Box(card.PipRow, "Pip", Look.Text, _icons[Glyph.Disc]);
      }
      card.ArrivalGlyph = UiKit.Box(card.Body, "Arrives", Look.TextDim, _icons[Glyph.Clock]);
      card.Arrival = ui.Text(card.Body, "Arrives in", HudLayout.SmallTextSize, TextAnchor.MiddleRight, Look.TextDim, bold: true);
      TopLeft(card.Arrival.rectTransform, CardWidth / 2f, pipTop - 6f, CardWidth / 2f - Pad, PipSize + 12f);

      card.BarBack = UiKit.Box(card.Body, "Bar back", Look.BarBack);
      UiKit.Place(card.BarBack.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, Pad), new Vector2(CardWidth - Pad * 2f, BarHeight));
      card.Bar = UiKit.Box(card.BarBack.rectTransform, "Bar", Look.Good);
      var bar = UiKit.Stretch(card.Bar.rectTransform);
      bar.pivot = new Vector2(0f, 0.5f);

      card.Alert = UiKit.Box(card.Body, "Late", Look.MachineBlocked, _icons[Glyph.Disc]);
      UiKit.Place(card.Alert.rectTransform, new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-AlertSize * 0.3f, -AlertSize * 0.5f),
        Vector2.one * AlertSize);
      var alertGlyph = UiKit.Box(card.Alert.rectTransform, "Glyph", Look.Text, _icons[Glyph.Alert]);
      UiKit.Place(alertGlyph.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * (AlertSize * 0.62f));

      card.Stamp = UiKit.Box(card.Body, "Closed", Look.Good, _icons[Glyph.Disc]);
      UiKit.Place(card.Stamp.rectTransform, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(Pad + TileSize / 2f, -Pad - TileSize / 2f),
        Vector2.one * StampSize);
      card.StampGlyph = UiKit.Box(card.Stamp.rectTransform, "Glyph", Look.Text, _icons[Glyph.Check]);
      UiKit.Place(card.StampGlyph.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * (StampSize * 0.6f));
      return card;
    }

    static RectTransform TopLeft(RectTransform rect, float left, float top, float width, float height) =>
      UiKit.Place(rect, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(left, -top), new Vector2(width, height));

    public void Show(bool visible) => UiKit.Show(_strip, visible);

    public void Update(OrderBoard board, float time, float deltaTime) {
      _onBoard.Clear();
      for (int i = 0; i < board.Open.Count; i++) {
        _onBoard.Add(board.Open[i]);
      }
      for (int i = 0; i < board.RecentlyClosed.Count; i++) {
        _onBoard.Add(board.RecentlyClosed[i]);
      }
      _onBoard.Sort(ArrivalOrder);
      var upcoming = board.Upcoming;
      var keptForUpcoming = upcoming.Count > 0 && _onBoard.Count < CardCount ? 1 : 0;
      var shown = 0;
      for (int i = 0; i < _onBoard.Count && shown < CardCount - keptForUpcoming; i++) {
        ShowCard(_cards[shown++], _onBoard[i], time, deltaTime);
      }
      for (int i = 0; i < upcoming.Count && i < MaxUpcomingCards && shown < CardCount; i++) {
        ShowCard(_cards[shown++], upcoming[i], time, deltaTime);
      }
      for (int i = shown; i < CardCount; i++) {
        UiKit.Show(_cards[i].Root, false);
        _cards[i].Order = -1;
      }
    }

    void ShowCard(Card card, OrderReading reading, float time, float deltaTime) {
      UiKit.Show(card.Root, true);
      var order = reading.Order;
      if (card.Order != order.ScheduleIndex) {
        card.Order = order.ScheduleIndex;
        card.StateShown = (OrderState)(-1);
        card.PriceShown = long.MinValue;
        card.FilledShown = -1;
        card.QuantityShown = -1;
        card.ArrivalShown = int.MinValue;
      }
      var state = reading.State;
      var upcoming = state == OrderState.Upcoming;
      var closed = reading.IsClosed;
      var late = state == OrderState.Late;
      var urgent = state == OrderState.Urgent;
      if (state != card.StateShown) {
        if (card.StateShown == OrderState.Late || card.StateShown == OrderState.Urgent || card.StateShown == OrderState.Open) {
          card.Punch.Kick(closed ? 4f : 1.5f);
        }
        card.StateShown = state;
        card.PriceShown = long.MinValue;
        card.FilledShown = -1;
      }

      card.Tile.Show(order.PartType, upcoming ? 0.55f : 0f);
      ShowPrice(card, reading, upcoming, late);
      ShowPips(card, order.Quantity, closed && state != OrderState.Cancelled ? order.Quantity : order.Filled, upcoming);
      ShowArrival(card, reading, upcoming);

      UiKit.Show(card.BarBack, !upcoming && !closed);
      card.Bar.rectTransform.anchorMax = new Vector2(reading.TimeShare, 1f);
      card.Bar.color = late ? Look.Bad : urgent ? Look.Warn : Look.Good;

      UiKit.Show(card.Alert, late);
      if (late) {
        card.Alert.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(time * 22f) * 12f);
      }
      ShowStamp(card, state, closed);

      var outlineVisible = urgent || late;
      UiKit.Show(card.Outline, outlineVisible);
      if (outlineVisible) {
        var outline = late ? Look.Bad : Look.Warn;
        outline.a = late ? 1f : 0.35f + 0.65f * StationVisual.Wave(time, 1.2f);
        card.Outline.color = outline;
      }
      card.Background.color = BackgroundOf(state, time);

      var arrival = 1f - (time - reading.ArrivedAt) / ArrivalFlashSeconds;
      if (!upcoming && arrival > 0f) {
        card.Background.color = Color.Lerp(card.Background.color, Look.ArrivalFlash, arrival * StationVisual.Wave(time, 3f));
        if (_kicked.Add(order.ScheduleIndex)) {
          card.Punch.Kick(3f);
        }
      }
      var fade = closed ? Mathf.Clamp01((OrderBoard.ClosedShownSeconds - reading.ClosedSeconds) / FadeSeconds) : 1f;
      card.Fade.alpha = fade;
      var rest = upcoming ? UpcomingScale : closed ? Mathf.Lerp(ClosedEndScale, 1f, fade) : 1f;
      card.Root.localScale = Vector3.one * (rest + card.Punch.Update(deltaTime) * 0.12f);
    }

    void ShowPrice(Card card, OrderReading reading, bool upcoming, bool late) {
      UiKit.Show(card.Price, true);
      var euros = (reading.PriceCents + 50) / 100;
      if (euros != card.PriceShown) {
        if (late && card.PriceShown > euros && card.PriceShown != long.MinValue) {
          card.Punch.Kick(0.6f);
        }
        card.PriceShown = euros;
        card.Price.text = late ? _text.Format("order.priceNowFalling", _text.Euros(reading.PriceCents)) : _text.Euros(reading.PriceCents);
      }
      card.Price.color = upcoming ? Look.TextDim : late ? Look.Bad : Look.Text;
      card.Price.fontSize = late ? HudLayout.ValueTextSize : HudLayout.ValueTextSize + 4;
      card.Price.alignment = late ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter;
    }

    void ShowPips(Card card, int quantity, int filled, bool upcoming) {
      quantity = Mathf.Min(quantity, MaxPips);
      if (filled == card.FilledShown && quantity == card.QuantityShown) {
        return;
      }
      if (card.FilledShown >= 0 && filled > card.FilledShown) {
        card.Punch.Kick(2f);
      }
      card.FilledShown = filled;
      card.QuantityShown = quantity;
      var size = upcoming ? SmallPipSize : PipSize;
      var available = CardWidth - Pad * 2f;
      size = Mathf.Min(size, (available - (quantity - 1) * PipGap) / Mathf.Max(1, quantity));
      var rowWidth = quantity * size + (quantity - 1) * PipGap;
      var left = upcoming ? 0f : (available - rowWidth) / 2f;
      for (int i = 0; i < MaxPips; i++) {
        var pip = card.Pips[i];
        var visible = i < quantity;
        UiKit.Show(pip, visible);
        if (!visible) {
          continue;
        }
        var done = i < filled;
        pip.sprite = _icons[done ? Glyph.Disc : Glyph.PipOpen];
        pip.color = upcoming ? Look.IconDim : done ? Look.Text : Look.TextDim;
        UiKit.Place(pip.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(left + i * (size + PipGap), 0f), Vector2.one * size);
      }
    }

    void ShowArrival(Card card, OrderReading reading, bool upcoming) {
      var visible = upcoming && reading.TicksToArrival > 0;
      UiKit.Show(card.Arrival, visible);
      UiKit.Show(card.ArrivalGlyph, visible);
      if (!visible) {
        return;
      }
      var rate = reading.TicksPerSecond;
      var seconds = (reading.TicksToArrival + rate - 1) / rate;
      if (seconds != card.ArrivalShown) {
        card.ArrivalShown = seconds;
        card.Arrival.text = _text.Clock(reading.TicksToArrival, rate);
        var width = card.Arrival.preferredWidth;
        UiKit.Place(card.ArrivalGlyph.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 0.5f),
          new Vector2(-Pad - width - 6f, -(Pad + TileSize + 6f + PipSize / 2f)), Vector2.one * ArrivalGlyphSize);
      }
    }

    void ShowStamp(Card card, OrderState state, bool closed) {
      UiKit.Show(card.Stamp, closed);
      if (!closed) {
        return;
      }
      var cancelled = state == OrderState.Cancelled;
      card.Stamp.color = cancelled ? Look.MachineBlocked : state == OrderState.PaidLate ? Look.Warn : Look.MachineRun;
      var glyph = _icons[cancelled ? Glyph.Cross : Glyph.Check];
      if (card.StampGlyph.sprite != glyph) {
        card.StampGlyph.sprite = glyph;
      }
    }

    static Color BackgroundOf(OrderState state, float time) => state switch {
      OrderState.Upcoming => Look.PanelGhost,
      OrderState.Urgent => Color.Lerp(Look.Panel, Look.UrgentPanel, StationVisual.Wave(time, 1.2f)),
      OrderState.Late => Color.Lerp(Look.Panel, Look.UrgentPanelFinal, 0.4f + 0.6f * StationVisual.Wave(time, 0.8f)),
      OrderState.Paid => Color.Lerp(Look.Panel, Look.Darker(Look.MachineRun, 0.6f), 0.8f),
      OrderState.PaidLate => Color.Lerp(Look.Panel, Look.UrgentPanel, 0.8f),
      OrderState.Cancelled => Color.Lerp(Look.Panel, Look.UrgentPanelFinal, 0.8f),
      _ => Look.Panel,
    };

    public void Reset() => _kicked.Clear();
  }
}
