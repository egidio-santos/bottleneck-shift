namespace BottleneckShift.View {
  using System.Collections.Generic;
  using Quantum;
  using UnityEngine;

  public enum OrderState {
    Upcoming,
    Open,
    Urgent,
    Late,
    Paid,
    PaidLate,
    Cancelled
  }

  public struct OrderReading {
    public Order Order;
    public OrderState State;
    public float TimeShare;
    public long PriceCents;
    public int TicksToDue;
    public int TicksToArrival;
    public int TicksPerSecond;
    public float ArrivedAt;
    public float ClosedSeconds;

    public int ScheduleIndex => Order.ScheduleIndex;
    public int PartType => Order.PartType;
    public bool IsLate => State == OrderState.Late;
    public bool IsClosed => State == OrderState.Paid || State == OrderState.PaidLate || State == OrderState.Cancelled;
  }

  public sealed class OrderBoard {
    public const float UrgentSeconds = 20f;
    public const float ClosedShownSeconds = 1.6f;

    readonly Sounds _sounds;
    readonly List<OrderReading> _open = new List<OrderReading>();
    readonly List<OrderReading> _recentlyClosed = new List<OrderReading>();
    readonly List<OrderReading> _upcoming = new List<OrderReading>();
    readonly Dictionary<int, OrderStatus> _statusSeen = new Dictionary<int, OrderStatus>();
    readonly Dictionary<int, float> _arrivedAt = new Dictionary<int, float>();

    static readonly IComparer<OrderReading> ArrivalOrder = Comparer<OrderReading>.Create(ByArrival);

    public OrderBoard(Sounds sounds) {
      _sounds = sounds;
    }

    public IReadOnlyList<OrderReading> Open => _open;
    public IReadOnlyList<OrderReading> RecentlyClosed => _recentlyClosed;
    public IReadOnlyList<OrderReading> Upcoming => _upcoming;

    public void Update(Frame f, float time) {
      var g = ShiftGlobals.Read(f);
      var clock = g.ClockTicks;
      var rate = f.UpdateRate;
      var running = g.Phase == ShiftPhase.Running;
      _open.Clear();
      _recentlyClosed.Clear();
      _upcoming.Clear();
      foreach (var pair in f.GetComponentIterator<Order>()) {
        var order = pair.Component;
        CueArrival(order, running, time);
        var reading = Read(order, clock, rate);
        reading.ArrivedAt = _arrivedAt.TryGetValue(order.ScheduleIndex, out var arrived) ? arrived : float.NegativeInfinity;
        switch (reading.State) {
          case OrderState.Upcoming:
            _upcoming.Add(reading);
            break;
          case OrderState.Paid:
          case OrderState.PaidLate:
          case OrderState.Cancelled:
            if (reading.ClosedSeconds < ClosedShownSeconds) {
              _recentlyClosed.Add(reading);
            }
            break;
          default:
            _open.Add(reading);
            break;
        }
      }
      _open.Sort(ArrivalOrder);
      _recentlyClosed.Sort(ArrivalOrder);
      _upcoming.Sort(ArrivalOrder);
    }

    static OrderReading Read(Order order, int clock, int rate) {
      var reading = new OrderReading {
        Order = order,
        TicksPerSecond = rate,
        TicksToDue = order.DueTick - clock,
        TicksToArrival = order.ArrivalTick - clock,
        PriceCents = order.PricePerPartAt(clock),
      };
      switch (order.Status) {
        case OrderStatus.Upcoming:
          reading.State = OrderState.Upcoming;
          reading.PriceCents = order.PricePerPartCents;
          break;
        case OrderStatus.Paid:
          reading.State = order.PaidLate ? OrderState.PaidLate : OrderState.Paid;
          reading.ClosedSeconds = (float)(clock - order.ClosedTick) / rate;
          reading.PriceCents = order.Quantity > 0 ? order.PaidCents / order.Quantity : 0;
          break;
        case OrderStatus.Cancelled:
          reading.State = OrderState.Cancelled;
          reading.ClosedSeconds = (float)(clock - order.ClosedTick) / rate;
          reading.PriceCents = 0;
          break;
        default:
          if (order.IsLateAt(clock)) {
            reading.State = OrderState.Late;
            reading.TimeShare = Mathf.Clamp01((float)(order.CancelTick - clock) / Mathf.Max(1, order.CancelTick - order.DueTick));
          } else {
            reading.State = reading.TicksToDue <= UrgentSeconds * rate ? OrderState.Urgent : OrderState.Open;
            reading.TimeShare = Mathf.Clamp01((float)reading.TicksToDue / Mathf.Max(1, order.DueTick - order.ArrivalTick));
          }
          break;
      }
      return reading;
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

    static int ByArrival(OrderReading a, OrderReading b) {
      var byTick = a.Order.ArrivalTick.CompareTo(b.Order.ArrivalTick);
      return byTick != 0 ? byTick : a.ScheduleIndex.CompareTo(b.ScheduleIndex);
    }

    public void Reset() => _arrivedAt.Clear();
  }
}
