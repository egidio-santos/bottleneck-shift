namespace BottleneckShift.View {
  using System.Collections.Generic;
  using Quantum;
  using UnityEngine;
  using UnityEngine.UI;

  public sealed class OrdersStrip {
    const int CardCount = 5;
    const int MaxUpcomingCards = 2;
    const float CardHeight = 128f;
    const float Gap = 10f;
    const float HeaderHeight = 46f;
    const float HeaderInset = 10f;
    const float LineInset = 4f;
    const float StripLeft = TopBar.Margin + TopBar.ClockWidth + Gap;
    const float StripWidth = UiKit.ReferenceWidth - StripLeft - TopBar.CashWidth - TopBar.Margin - Gap;
    const float CardWidth = (StripWidth - (CardCount - 1) * Gap) / CardCount;

    sealed class Card {
      public RectTransform Root;
      public Image Background;
      public Image Header;
      public Text Title;
      public Text Count;
      public Text Due;
      public Text Price;
    }

    readonly ScreenText _text;
    readonly Card[] _cards = new Card[CardCount];
    readonly List<Order> _open = new List<Order>();
    readonly List<Order> _upcoming = new List<Order>();

    public OrdersStrip(UiKit ui, ScreenText text) {
      _text = text;
      var strip = UiKit.Place(UiKit.Rect(ui.Hud, "Orders"), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(StripLeft, -TopBar.Margin),
        new Vector2(StripWidth, CardHeight));
      for (int i = 0; i < CardCount; i++) {
        _cards[i] = CreateCard(ui, strip, i);
      }
    }

    static Card CreateCard(UiKit ui, RectTransform strip, int index) {
      var card = new Card();
      card.Background = UiKit.Box(strip, "Order card", Look.Panel);
      card.Root = UiKit.Place(card.Background.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
        new Vector2(index * (CardWidth + Gap), 0f), new Vector2(CardWidth, CardHeight));
      card.Header = UiKit.Box(card.Root, "Header", Color.white);
      UiKit.Place(card.Header.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(CardWidth, HeaderHeight));
      card.Title = Line(ui, card.Root, "Title", Look.BodyTextSize, true, 0f, HeaderHeight, HeaderInset, TextAnchor.MiddleLeft);
      card.Count = Line(ui, card.Root, "Count", Look.BodyTextSize, true, 0f, HeaderHeight, HeaderInset, TextAnchor.MiddleRight);
      card.Due = Line(ui, card.Root, "Due", Look.BodyTextSize, false, -HeaderHeight, 40f, LineInset, TextAnchor.MiddleCenter);
      card.Price = Line(ui, card.Root, "Price", Look.BodyTextSize, false, -HeaderHeight - 40f, 40f, LineInset, TextAnchor.MiddleCenter);
      return card;
    }

    static Text Line(UiKit ui, RectTransform parent, string name, int size, bool bold, float y, float height, float inset, TextAnchor alignment) {
      var text = ui.Text(parent, name, size, alignment, Look.Text, bold);
      UiKit.Place(text.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(CardWidth - inset * 2f, height));
      return text;
    }

    public void Update(Frame f) {
      var clock = ShiftGlobals.Read(f).ClockTicks;
      var shift = ShiftAssets.Shift(f);
      _open.Clear();
      _upcoming.Clear();
      foreach (var pair in f.GetComponentIterator<Order>()) {
        if (pair.Component.Status == OrderStatus.Open) {
          _open.Add(pair.Component);
        } else if (pair.Component.Status == OrderStatus.Upcoming) {
          _upcoming.Add(pair.Component);
        }
      }
      _open.Sort(ByArrival);
      _upcoming.Sort(ByArrival);

      var keptForUpcoming = _upcoming.Count > 0 ? 1 : 0;
      var shown = 0;
      for (int i = 0; i < _open.Count && shown < CardCount - keptForUpcoming; i++) {
        ShowOpen(_cards[shown++], _open[i], clock, f.UpdateRate, shift);
      }
      for (int i = 0; i < _upcoming.Count && i < MaxUpcomingCards && shown < CardCount; i++) {
        ShowUpcoming(_cards[shown++], _upcoming[i], clock, f.UpdateRate, shift);
      }
      for (int i = shown; i < CardCount; i++) {
        UiKit.Show(_cards[i].Root, false);
      }
    }

    static int ByArrival(Order a, Order b) {
      var byTick = a.ArrivalTick.CompareTo(b.ArrivalTick);
      return byTick != 0 ? byTick : a.ScheduleIndex.CompareTo(b.ScheduleIndex);
    }

    void ShowOpen(Card card, Order order, int clock, int rate, ShiftConfig shift) {
      UiKit.Show(card.Root, true);
      var partColor = Look.PartType(order.PartType);
      card.Background.color = Look.Panel;
      card.Header.color = Look.Darker(partColor, 0.8f);
      UiKit.Set(card.Title, _text.PartType(shift.PartTypes[order.PartType].Name));
      card.Title.color = Look.Text;
      card.Title.fontStyle = FontStyle.Bold;
      UiKit.Set(card.Count, _text.Format("order.filled", order.Filled, order.Quantity));
      card.Count.color = Look.Text;
      var late = order.IsLateAt(clock);
      UiKit.Set(card.Due, late
        ? _text.Format("order.late", _text.Clock(clock - order.DueTick, rate))
        : _text.Format("order.due", _text.Clock(order.DueTick - clock, rate)));
      card.Due.color = late ? Look.Bad : Look.Text;
      UiKit.Set(card.Price, _text.Format("order.price", _text.Euros(order.PricePerPartAt(clock))));
      card.Price.color = late ? Look.Warn : Look.Text;
    }

    void ShowUpcoming(Card card, Order order, int clock, int rate, ShiftConfig shift) {
      UiKit.Show(card.Root, true);
      card.Background.color = Look.PanelDim;
      card.Header.color = Look.Darker(Look.PartType(order.PartType), 0.4f);
      UiKit.Set(card.Title, _text.PartType(shift.PartTypes[order.PartType].Name));
      card.Title.color = Look.TextDim;
      card.Title.fontStyle = FontStyle.Italic;
      UiKit.Set(card.Count, _text.Format("order.quantity", order.Quantity));
      card.Count.color = Look.TextDim;
      UiKit.Set(card.Due, order.ArrivalTick <= clock ? _text["order.arrivesAtStart"] : _text.Format("order.arrives", _text.Clock(order.ArrivalTick - clock, rate)));
      card.Due.color = Look.TextDim;
      UiKit.Set(card.Price, _text.Format("order.price", _text.Euros(order.PricePerPartCents)));
      card.Price.color = Look.TextDim;
    }
  }
}
