namespace BottleneckShift.View {
  using System.Collections.Generic;
  using Quantum;
  using UnityEngine;
  using UnityEngine.UI;

  public sealed class OrdersStrip {
    const int CardCount = 5;
    const int MaxUpcomingCards = 2;
    public const float CardHeight = 136f;
    const float Gap = 10f;
    const float HeaderHeight = 44f;
    const float HeaderInset = 10f;
    const float LineInset = 4f;
    const float BarHeight = 10f;
    const float StripLeft = TopBar.Margin + TopBar.ClockWidth + Gap;
    const float StripWidth = UiKit.ReferenceWidth - StripLeft - TopBar.CashWidth - TopBar.Margin - Gap;
    const float CardWidth = (StripWidth - (CardCount - 1) * Gap) / CardCount;
    const float UrgentSeconds = 20f;
    const float ArrivalFlashSeconds = 1.2f;
    const float SlideInPixels = 60f;

    sealed class Card {
      public RectTransform Root;
      public RectTransform Body;
      public Image Background;
      public Image Header;
      public Text Title;
      public Text Count;
      public Text Due;
      public Text Price;
      public Image BarBack;
      public Image Bar;
      public int Order = -1;
      public int DueSecondsShown = int.MinValue;
      public long PriceShown = -1;
      public int FilledShown = -1;
      public bool OpenShown;
      public Punch Punch;
    }

    readonly ScreenText _text;
    readonly Sounds _sounds;
    readonly Card[] _cards = new Card[CardCount];
    readonly List<Order> _open = new List<Order>();
    readonly List<Order> _upcoming = new List<Order>();
    readonly Dictionary<int, OrderStatus> _statusSeen = new Dictionary<int, OrderStatus>();
    readonly Dictionary<int, float> _arrivedAt = new Dictionary<int, float>();
    readonly HashSet<int> _kicked = new HashSet<int>();

    public OrdersStrip(UiKit ui, ScreenText text, Sounds sounds) {
      _text = text;
      _sounds = sounds;
      var strip = UiKit.Place(UiKit.Rect(ui.Hud, "Orders"), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(StripLeft, -TopBar.Margin),
        new Vector2(StripWidth, CardHeight));
      for (int i = 0; i < CardCount; i++) {
        _cards[i] = CreateCard(ui, strip, i);
      }
    }

    static Card CreateCard(UiKit ui, RectTransform strip, int index) {
      var card = new Card();
      card.Root = UiKit.Place(UiKit.Rect(strip, "Order slot"), new Vector2(0f, 1f), new Vector2(0.5f, 1f),
        new Vector2(index * (CardWidth + Gap) + CardWidth / 2f, 0f), new Vector2(CardWidth, CardHeight));
      card.Background = ui.Rounded(card.Root, "Order card", Look.Panel);
      card.Body = UiKit.Stretch(card.Background.rectTransform);
      card.Header = ui.Rounded(card.Body, "Header", Color.white);
      UiKit.Place(card.Header.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(CardWidth, HeaderHeight));
      card.Title = Line(ui, card.Body, "Title", Look.BodyTextSize, true, 0f, HeaderHeight, HeaderInset, TextAnchor.MiddleLeft);
      card.Count = Line(ui, card.Body, "Count", Look.BodyTextSize, true, 0f, HeaderHeight, HeaderInset, TextAnchor.MiddleRight);
      card.Due = Line(ui, card.Body, "Due", Look.BodyTextSize, false, -HeaderHeight, 38f, LineInset, TextAnchor.MiddleCenter);
      card.Price = Line(ui, card.Body, "Price", Look.BodyTextSize, false, -HeaderHeight - 38f, 38f, LineInset, TextAnchor.MiddleCenter);
      card.BarBack = UiKit.Box(card.Body, "Bar back", Look.BarBack);
      UiKit.Place(card.BarBack.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(CardWidth - 16f, BarHeight));
      card.Bar = UiKit.Box(card.BarBack.rectTransform, "Bar", Look.Good);
      card.Bar.rectTransform.anchorMin = Vector2.zero;
      card.Bar.rectTransform.anchorMax = new Vector2(1f, 1f);
      card.Bar.rectTransform.pivot = new Vector2(0f, 0.5f);
      card.Bar.rectTransform.offsetMin = Vector2.zero;
      card.Bar.rectTransform.offsetMax = Vector2.zero;
      return card;
    }

    static Text Line(UiKit ui, RectTransform parent, string name, int size, bool bold, float y, float height, float inset, TextAnchor alignment) {
      var text = ui.Text(parent, name, size, alignment, Look.Text, bold);
      UiKit.Place(text.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(CardWidth - inset * 2f, height));
      return text;
    }

    public void Update(Frame f, float time, float deltaTime) {
      var g = ShiftGlobals.Read(f);
      var clock = g.ClockTicks;
      var shift = ShiftAssets.Shift(f);
      _open.Clear();
      _upcoming.Clear();
      foreach (var pair in f.GetComponentIterator<Order>()) {
        var order = pair.Component;
        if (order.Status == OrderStatus.Open) {
          _open.Add(order);
        } else if (order.Status == OrderStatus.Upcoming) {
          _upcoming.Add(order);
        }
        CueArrival(order, g.Phase == ShiftPhase.Running, time);
      }
      _open.Sort(ArrivalOrder);
      _upcoming.Sort(ArrivalOrder);

      var keptForUpcoming = _upcoming.Count > 0 && _open.Count < CardCount ? 1 : 0;
      var shown = 0;
      for (int i = 0; i < _open.Count && shown < CardCount - keptForUpcoming; i++) {
        ShowOpen(_cards[shown++], _open[i], clock, f.UpdateRate, shift, time, deltaTime);
      }
      for (int i = 0; i < _upcoming.Count && i < MaxUpcomingCards && shown < CardCount; i++) {
        ShowUpcoming(_cards[shown++], _upcoming[i], clock, f.UpdateRate, shift, deltaTime);
      }
      for (int i = shown; i < CardCount; i++) {
        UiKit.Show(_cards[i].Root, false);
        _cards[i].Order = -1;
      }
    }

    void CueArrival(Order order, bool running, float time) {
      var known = _statusSeen.TryGetValue(order.ScheduleIndex, out var before);
      _statusSeen[order.ScheduleIndex] = order.Status;
      if (!known || before != OrderStatus.Upcoming || order.Status != OrderStatus.Open || !running) {
        return;
      }
      _arrivedAt[order.ScheduleIndex] = time;
      if (order.ArrivalTick > 0) {
        _sounds.Play(Sound.OrderArrived);
      }
    }

    static readonly IComparer<Order> ArrivalOrder = Comparer<Order>.Create(ByArrival);

    static int ByArrival(Order a, Order b) {
      var byTick = a.ArrivalTick.CompareTo(b.ArrivalTick);
      return byTick != 0 ? byTick : a.ScheduleIndex.CompareTo(b.ScheduleIndex);
    }

    void Bind(Card card, Order order, bool open) {
      UiKit.Show(card.Root, true);
      if (card.Order == order.ScheduleIndex && card.OpenShown == open) {
        return;
      }
      card.Order = order.ScheduleIndex;
      card.OpenShown = open;
      card.DueSecondsShown = int.MinValue;
      card.PriceShown = -1;
      card.FilledShown = -1;
    }

    void ShowOpen(Card card, Order order, int clock, int rate, ShiftConfig shift, float time, float deltaTime) {
      var rebound = card.Order != order.ScheduleIndex || !card.OpenShown;
      Bind(card, order, true);
      var partColor = Look.PartType(order.PartType);
      card.Header.color = Look.Darker(partColor, 0.8f);
      if (rebound) {
        card.Title.text = _text.PartType(shift.PartTypes[order.PartType].Name);
        card.Title.color = Look.Text;
        card.Title.fontStyle = FontStyle.Bold;
        card.Count.color = Look.Text;
      }
      if (order.Filled != card.FilledShown) {
        if (card.FilledShown >= 0 && order.Filled > card.FilledShown) {
          card.Punch.Kick(2f);
        }
        card.FilledShown = order.Filled;
        card.Count.text = _text.Format("order.filled", order.Filled, order.Quantity);
      }

      var late = order.IsLateAt(clock);
      var toDue = order.DueTick - clock;
      var dueSeconds = late ? -((clock - order.DueTick + rate - 1) / rate) : (toDue + rate - 1) / rate;
      if (dueSeconds != card.DueSecondsShown) {
        card.DueSecondsShown = dueSeconds;
        card.Due.text = late ? _text.Format("order.late", _text.Clock(clock - order.DueTick, rate)) : _text.Format("order.due", _text.Clock(toDue, rate));
      }
      var price = order.PricePerPartAt(clock);
      var priceEuros = (price + 50) / 100;
      if (priceEuros != card.PriceShown) {
        if (late && card.PriceShown > priceEuros) {
          card.Punch.Kick(0.6f);
        }
        card.PriceShown = priceEuros;
        card.Price.text = _text.Format(late ? "order.priceFalling" : "order.price", _text.Euros(price));
      }

      var urgent = !late && toDue <= UrgentSeconds * rate;
      card.Due.color = late ? Look.Bad : urgent ? Look.Warn : Look.Text;
      card.Price.color = late ? Look.Bad : Look.Text;
      var background = Look.Panel;
      if (urgent) {
        background = Color.Lerp(Look.Panel, Look.UrgentPanel, StationVisual.Wave(time, 1.2f));
      } else if (late) {
        background = Color.Lerp(Look.Panel, Look.UrgentPanelFinal, 0.4f + 0.6f * StationVisual.Wave(time, 0.8f));
      }
      if (_arrivedAt.TryGetValue(order.ScheduleIndex, out var arrived)) {
        var flash = 1f - (time - arrived) / ArrivalFlashSeconds;
        if (flash > 0f) {
          background = Color.Lerp(background, Look.ArrivalFlash, flash * StationVisual.Wave(time, 3f));
          card.Body.anchoredPosition = new Vector2(0f, SlideInPixels * flash * flash);
          if (_kicked.Add(order.ScheduleIndex)) {
            card.Punch.Kick(3f);
          }
        } else {
          card.Body.anchoredPosition = Vector2.zero;
        }
      } else {
        card.Body.anchoredPosition = Vector2.zero;
      }
      card.Background.color = background;

      float fill;
      Color barColor;
      if (late) {
        fill = Mathf.Clamp01((float)(order.CancelTick - clock) / Mathf.Max(1, order.CancelTick - order.DueTick));
        barColor = Look.Bad;
      } else {
        fill = Mathf.Clamp01((float)toDue / Mathf.Max(1, order.DueTick - order.ArrivalTick));
        barColor = urgent ? Look.Warn : Look.Good;
      }
      card.Bar.rectTransform.anchorMax = new Vector2(fill, 1f);
      card.Bar.color = barColor;
      UiKit.Show(card.BarBack, true);
      card.Root.localScale = Vector3.one * (1f + card.Punch.Update(deltaTime) * 0.12f);
    }

    void ShowUpcoming(Card card, Order order, int clock, int rate, ShiftConfig shift, float deltaTime) {
      var rebound = card.Order != order.ScheduleIndex || card.OpenShown;
      Bind(card, order, false);
      card.Background.color = Look.PanelDim;
      card.Body.anchoredPosition = Vector2.zero;
      card.Header.color = Look.Darker(Look.PartType(order.PartType), 0.4f);
      if (rebound) {
        card.Title.text = _text.PartType(shift.PartTypes[order.PartType].Name);
        card.Title.color = Look.TextDim;
        card.Title.fontStyle = FontStyle.Italic;
        card.Count.color = Look.TextDim;
        card.Due.color = Look.TextDim;
        card.Price.color = Look.TextDim;
      }
      if (order.Quantity != card.FilledShown) {
        card.FilledShown = order.Quantity;
        card.Count.text = _text.Format("order.quantity", order.Quantity);
      }
      var toArrival = order.ArrivalTick - clock;
      var seconds = toArrival <= 0 ? 0 : (toArrival + rate - 1) / rate;
      if (seconds != card.DueSecondsShown) {
        card.DueSecondsShown = seconds;
        card.Due.text = toArrival <= 0 ? _text["order.arrivesAtStart"] : _text.Format("order.arrives", _text.Clock(toArrival, rate));
      }
      if (order.PricePerPartCents != card.PriceShown) {
        card.PriceShown = order.PricePerPartCents;
        card.Price.text = _text.Format("order.price", _text.Euros(order.PricePerPartCents));
      }
      UiKit.Show(card.BarBack, false);
      card.Root.localScale = Vector3.one * (1f + card.Punch.Update(deltaTime) * 0.12f);
    }

    public void Reset() {
      _arrivedAt.Clear();
      _kicked.Clear();
    }
  }
}
