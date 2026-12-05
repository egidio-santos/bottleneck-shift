namespace Quantum {
  using System;

  public static unsafe class OrderBook {
    public static void CreateSchedule(Frame f, ShiftConfig shift) {
      var fallTicks = ShiftAssets.ToTicks(f, shift.OrderPriceFallSeconds);
      for (int i = 0; i < shift.OrderSchedule.Length; i++) {
        var spec = shift.OrderSchedule[i];
        var dueTick = ShiftAssets.ToTicks(f, spec.DueSeconds);
        var e = f.Create();
        f.Add(e, new Order {
          ScheduleIndex = i,
          PartType = spec.PartType,
          BaseQuantity = spec.Quantity,
          Quantity = spec.Quantity,
          ArrivalTick = ShiftAssets.ToTicks(f, spec.ArrivalSeconds),
          DueTick = dueTick,
          CancelTick = dueTick + Math.Max(1, fallTicks),
          PricePerPartCents = spec.PricePerPartCents,
          Status = OrderStatus.Upcoming,
          ClosedTick = -1,
        });
      }
    }

    public static void ScaleToWorkerCount(Frame f, int workerCount) {
      var percent = ShiftAssets.Shift(f).OrderQuantityPercent(workerCount);
      foreach (var pair in f.Unsafe.GetComponentBlockIterator<Order>()) {
        if (pair.Component->Status == OrderStatus.Upcoming) {
          pair.Component->Quantity = ShiftConfig.ScaleQuantity(pair.Component->BaseQuantity, percent);
        }
      }
    }

    public static void Update(Frame f) {
      var clock = f.Global->ClockTicks;
      foreach (var pair in f.Unsafe.GetComponentBlockIterator<Order>()) {
        var order = pair.Component;
        if (order->Status == OrderStatus.Upcoming && clock >= order->ArrivalTick) {
          order->Status = OrderStatus.Open;
        }
        if (order->Status == OrderStatus.Open && clock >= order->CancelTick) {
          Cancel(f, pair.Entity, order);
        }
      }
      SettleDock(f);
    }

    public static void Ship(Frame f, int partType, int partCount) {
      f.Global->DockSurplus[partType] += partCount;
      f.Global->Tally.PartsShipped += partCount;
      SettleDock(f);
    }

    public static void SettleDock(Frame f) {
      for (int partType = 0; partType < Constants.MaxPartTypes; partType++) {
        while (f.Global->DockSurplus[partType] > 0) {
          var target = OldestUnfilledOpenOrder(f, partType);
          if (target == EntityRef.None) {
            break;
          }
          var order = f.Unsafe.GetPointer<Order>(target);
          var moved = Math.Min(f.Global->DockSurplus[partType], order->Quantity - order->Filled);
          order->Filled += moved;
          f.Global->DockSurplus[partType] -= moved;
          if (order->Filled >= order->Quantity) {
            Pay(f, target, order);
          }
        }
      }
    }

    static EntityRef OldestUnfilledOpenOrder(Frame f, int partType) {
      var best = EntityRef.None;
      var bestArrival = int.MaxValue;
      var bestIndex = int.MaxValue;
      foreach (var pair in f.Unsafe.GetComponentBlockIterator<Order>()) {
        var order = pair.Component;
        if (order->Status != OrderStatus.Open || order->PartType != partType || order->Filled >= order->Quantity) {
          continue;
        }
        if (order->ArrivalTick < bestArrival || (order->ArrivalTick == bestArrival && order->ScheduleIndex < bestIndex)) {
          best = pair.Entity;
          bestArrival = order->ArrivalTick;
          bestIndex = order->ScheduleIndex;
        }
      }
      return best;
    }

    static void Pay(Frame f, EntityRef entity, Order* order) {
      var clock = f.Global->ClockTicks;
      var amount = order->PricePerPartAt(clock) * order->Quantity;
      var late = clock > order->DueTick;
      order->Status = OrderStatus.Paid;
      order->ClosedTick = clock;
      order->PaidCents = amount;
      order->PaidLate = late;

      var rawMaterialCost = ShiftAssets.Shift(f).PartTypes[order->PartType].RawMaterialCostCents;
      f.Global->Money.SalesCents += amount;
      f.Global->Money.RawMaterialSoldCents += rawMaterialCost * order->Quantity;
      f.Global->Tally.PartsSold += order->Quantity;
      f.Global->Tally.OrdersCompleted += 1;
      if (late) {
        f.Global->Tally.OrdersCompletedLate += 1;
      }
      f.Events.OrderPaid(entity, amount, late);
    }

    static void Cancel(Frame f, EntityRef entity, Order* order) {
      order->Status = OrderStatus.Cancelled;
      order->ClosedTick = f.Global->ClockTicks;
      f.Global->DockSurplus[order->PartType] += order->Filled;
      f.Global->Tally.OrdersCancelled += 1;
      f.Events.OrderCancelled(entity);
    }
  }
}
