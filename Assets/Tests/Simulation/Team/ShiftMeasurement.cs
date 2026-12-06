namespace BottleneckShift.Simulation.Tests {
  using System;
  using System.Collections.Generic;
  using System.IO;
  using System.Linq;
  using System.Text;
  using Quantum;
  using UnityEngine;

  public enum BlockedBy {
    Tote,
    Worker,
    StationOrWall,
  }

  public sealed class WorkerMeasurement {
    public int Player;
    public readonly int[] ActivityTicks = new int[Enum.GetValues(typeof(WorkerActivity)).Length];
    public readonly int[] BlockedTicks = new int[Enum.GetValues(typeof(BlockedBy)).Length];
    public int LongestIdleTicks;
    public int CurrentIdleTicks;
    public int IdleStretchesOverLimit;
    public Vector2 LastPosition;
    public float MetresWalked;

    public int Ticks => ActivityTicks.Sum();

    public int PurposefulTicks => Ticks - ActivityTicks[(int)WorkerActivity.Idle] - ActivityTicks[(int)WorkerActivity.Waiting] - ActivityTicks[(int)WorkerActivity.WastedTrip];

    public float PurposefulShare => Ticks > 0 ? (float)PurposefulTicks / Ticks : 0f;

    public float WorkShare => Ticks > 0 ? (float)(PurposefulTicks - ActivityTicks[(int)WorkerActivity.Thinking]) / Ticks : 0f;

    public static bool IsPurposeful(WorkerActivity a) => a != WorkerActivity.Idle && a != WorkerActivity.Waiting && a != WorkerActivity.WastedTrip;
  }

  public sealed class MachineMeasurement {
    public string Name;
    public float RunShare;
    public float SetupShare;
    public float BlockedShare;
    public float IdleShare;
    public int LongestIdleTicks;
    public int CurrentIdleTicks;
    public int FirstRunTick = -1;
    public int TwoHandTicks;
  }

  public sealed class PaymentRecord {
    public int Tick;
    public long AmountCents;
    public bool Late;
    public string What;
  }

  public sealed class TimelineBucket {
    public int StartSecond;
    public long CashAtEndCents;
    public int OvenRunTicks;
    public int Ticks;
    public int MostTotesOnFloor;
    public int PurposefulWorkerTicks;
    public int WorkerTicks;
    public int Payments;
  }

  public sealed unsafe class ShiftMeasurement {
    const int Tps = ShiftDriver.TicksPerSecond;
    const int BucketSeconds = 30;
    public const int IdleStretchLimitTicks = 5 * Tps;

    readonly TeamShift _team;
    int _paidSeen;

    public string Label;
    public string Policy;
    public string Handicap;
    public int Workers;
    public ShiftMoney Money;
    public ShiftTally Tally;
    public long ProfitTargetCents;
    public int OrdersInSchedule;
    public readonly List<PaymentRecord> Payments = new List<PaymentRecord>();
    public readonly List<WorkerMeasurement> PerWorker = new List<WorkerMeasurement>();
    public readonly List<MachineMeasurement> PerMachine = new List<MachineMeasurement>();
    public readonly List<TimelineBucket> Timeline = new List<TimelineBucket>();
    public readonly List<ReleaseRecord> Releases = new List<ReleaseRecord>();
    public int MostTotesOnFloor;
    public int MostTotesInPlay;
    public int LongestTeamIdleTicks;
    public int LongestTeamIdleEndTick;
    int _currentTeamIdleTicks;
    public long LowestCashCents;
    public int TicksBelowZero;
    public int ShiftTicks;
    public string OrderSizes;
    public int LastDueTick;
    public int MiddleTicks;
    public int MiddleOpenOrderTicks;
    public int MiddleOpenOrdersMin = int.MaxValue;
    public int MiddleOpenOrdersMax;
    public int MiddleTicksWithTwoToFourOpen;

    public ShiftMeasurement(TeamShift team) {
      _team = team;
      Workers = team.Workers.Length;
      Policy = team.Plan.Policy.Name;
      Handicap = team.Handicap.IsOn ? $"{team.Handicap.Name} seed {team.Handicap.Seed}" : "none";
      Label = $"{Workers}W {Policy} ({Handicap})";
      foreach (var w in team.Workers) {
        PerWorker.Add(new WorkerMeasurement { Player = w.Player, LastPosition = w.Position });
      }
      foreach (var m in team.Map.Machines) {
        PerMachine.Add(new MachineMeasurement { Name = m.Name });
      }
    }

    public long NetProfitCents => Money.NetProfitCents;
    public bool ReachedTarget => Money.NetProfitCents >= ProfitTargetCents;
    public float FirstPaymentSeconds => Payments.Count > 0 ? (float)Payments[0].Tick / Tps : float.NaN;
    public float OvenIdleShare => PerMachine.Count > 0 ? PerMachine[PerMachine.Count - 1].IdleShare : 0f;
    public float MeanPurposefulShare => PerWorker.Average(w => w.PurposefulShare);
    public float MinPurposefulShare => PerWorker.Min(w => w.PurposefulShare);
    public float MaxPurposefulShare => PerWorker.Max(w => w.PurposefulShare);
    public int BlockedByToteTicks => PerWorker.Sum(w => w.BlockedTicks[(int)BlockedBy.Tote]);
    public int BlockedByWorkerTicks => PerWorker.Sum(w => w.BlockedTicks[(int)BlockedBy.Worker]);

    public void Sample() {
      var driver = _team.Driver;
      var f = driver.Frame;
      var clock = f.Global->ClockTicks;
      var money = f.Global->Money;

      var bucketIndex = Math.Max(0, (clock - 1) / (BucketSeconds * Tps));
      while (Timeline.Count <= bucketIndex) {
        Timeline.Add(new TimelineBucket { StartSecond = Timeline.Count * BucketSeconds });
      }
      var bucket = Timeline[bucketIndex];
      bucket.Ticks++;
      bucket.CashAtEndCents = money.NetProfitCents;

      while (_paidSeen < driver.OrdersPaid.Count) {
        var paid = driver.OrdersPaid[_paidSeen++];
        var order = f.Get<Order>(paid.Order);
        Payments.Add(new PaymentRecord {
          Tick = clock,
          AmountCents = paid.AmountCents,
          Late = paid.Late,
          What = $"{order.Quantity} {driver.Shift.PartTypes[order.PartType].Name}",
        });
        bucket.Payments++;
      }

      LowestCashCents = Math.Min(LowestCashCents, money.NetProfitCents);
      if (money.NetProfitCents < 0) {
        TicksBelowZero++;
      }

      var floorTotes = new List<Vector2>();
      var totes = 0;
      foreach (var pair in f.GetComponentIterator<Tote>()) {
        totes++;
        if (pair.Component.Place == TotePlace.Floor) {
          floorTotes.Add(f.Get<Transform2D>(pair.Entity).Position.ToVector2());
        }
      }
      MostTotesOnFloor = Math.Max(MostTotesOnFloor, floorTotes.Count);
      MostTotesInPlay = Math.Max(MostTotesInPlay, totes);
      bucket.MostTotesOnFloor = Math.Max(bucket.MostTotesOnFloor, floorTotes.Count);

      var anyPurposeful = false;
      var expectedStep = driver.Worker.Speed.AsFloat / Tps;
      for (int i = 0; i < _team.Workers.Length; i++) {
        var script = _team.Workers[i];
        var m = PerWorker[i];
        var activity = script.Activity;
        m.ActivityTicks[(int)activity]++;
        var purposeful = WorkerMeasurement.IsPurposeful(activity);
        bucket.WorkerTicks++;
        if (purposeful) {
          anyPurposeful = true;
          bucket.PurposefulWorkerTicks++;
          m.CurrentIdleTicks = 0;
        } else {
          m.CurrentIdleTicks++;
          m.LongestIdleTicks = Math.Max(m.LongestIdleTicks, m.CurrentIdleTicks);
          if (m.CurrentIdleTicks == IdleStretchLimitTicks + 1) {
            m.IdleStretchesOverLimit++;
          }
        }
        var position = script.Position;
        var moved = (position - m.LastPosition).magnitude;
        m.MetresWalked += moved;
        var command = script.CommandedMove;
        if (command.magnitude >= 0.5f && moved < 0.25f * expectedStep * command.magnitude) {
          m.BlockedTicks[(int)Cause(script, position, command.normalized, floorTotes)]++;
        }
        m.LastPosition = position;
      }
      if (anyPurposeful) {
        _currentTeamIdleTicks = 0;
      } else {
        _currentTeamIdleTicks++;
        if (_currentTeamIdleTicks > LongestTeamIdleTicks) {
          LongestTeamIdleTicks = _currentTeamIdleTicks;
          LongestTeamIdleEndTick = clock;
        }
      }

      SampleOpenOrders(f.Global->Tally.OrdersOpen, clock, f.Global->ShiftLengthTicks);

      for (int i = 0; i < _team.Map.Machines.Length; i++) {
        var machine = f.Get<Machine>(_team.Map.Machines[i].Entity);
        var mm = PerMachine[i];
        if (machine.Activity == MachineActivity.Idle) {
          mm.CurrentIdleTicks++;
          mm.LongestIdleTicks = Math.Max(mm.LongestIdleTicks, mm.CurrentIdleTicks);
        } else {
          mm.CurrentIdleTicks = 0;
        }
        if (machine.Activity == MachineActivity.Run) {
          if (mm.FirstRunTick < 0) {
            mm.FirstRunTick = clock;
          }
          if (i == _team.Map.Machines.Length - 1) {
            bucket.OvenRunTicks++;
          }
        }
        var hands = f.Unsafe.GetPointer<Machine>(_team.Map.Machines[i].Entity);
        if (hands->HandOperated && hands->HandsWorkedOnTick[0] == f.Number && hands->HandsWorkedOnTick[1] == f.Number) {
          mm.TwoHandTicks++;
        }
      }
    }

    void SampleOpenOrders(int open, int clock, int shiftTicks) {
      if (clock * 4 < shiftTicks || clock * 4 > shiftTicks * 3) {
        return;
      }
      MiddleTicks++;
      MiddleOpenOrderTicks += open;
      MiddleOpenOrdersMin = Math.Min(MiddleOpenOrdersMin, open);
      MiddleOpenOrdersMax = Math.Max(MiddleOpenOrdersMax, open);
      if (open >= 2 && open <= 4) {
        MiddleTicksWithTwoToFourOpen++;
      }
    }

    BlockedBy Cause(WorkerScript script, Vector2 position, Vector2 direction, List<Vector2> floorTotes) {
      var map = _team.Map;
      foreach (var tote in floorTotes) {
        var box = new SolidBox(tote, Vector2.one * map.ToteHalf);
        if (box.DistanceTo(position) < map.WorkerRadius + 0.12f && Vector2.Dot(tote - position, direction) > 0f) {
          return BlockedBy.Tote;
        }
      }
      foreach (var other in _team.Workers) {
        if (other == script) {
          continue;
        }
        var offset = other.Position - position;
        if (offset.magnitude < map.WorkerRadius * 2f + 0.12f && Vector2.Dot(offset, direction) > 0f) {
          return BlockedBy.Worker;
        }
      }
      return BlockedBy.StationOrWall;
    }

    public void Finish() {
      var driver = _team.Driver;
      var f = driver.Frame;
      Money = f.Global->Money;
      Tally = f.Global->Tally;
      ProfitTargetCents = f.Global->ProfitTargetCents;
      ShiftTicks = f.Global->ClockTicks;
      OrdersInSchedule = f.ComponentCount<Order>();
      Releases.AddRange(_team.Plan.Releases);
      var sizes = new List<(int index, string text)>();
      foreach (var pair in f.GetComponentIterator<Order>()) {
        var o = pair.Component;
        sizes.Add((o.ScheduleIndex, $"{o.Quantity}{driver.Shift.PartTypes[o.PartType].Name[0]}"));
        LastDueTick = Math.Max(LastDueTick, o.DueTick);
      }
      OrderSizes = string.Join(" ", sizes.OrderBy(s => s.index).Select(s => s.text));
      for (int i = 0; i < _team.Map.Machines.Length; i++) {
        var machine = f.Get<Machine>(_team.Map.Machines[i].Entity);
        var total = (float)Math.Max(1, ShiftTicks);
        PerMachine[i].RunShare = machine.TicksInRun / total;
        PerMachine[i].SetupShare = machine.TicksInSetup / total;
        PerMachine[i].BlockedShare = machine.TicksBlocked / total;
        PerMachine[i].IdleShare = machine.TicksIdle / total;
      }
    }

    public float OvenUtilization => PerMachine.Count > 0 ? PerMachine[PerMachine.Count - 1].RunShare : 0f;
    public bool OvenBusiestMachine => PerMachine.Count > 0 && PerMachine.All(m => m.RunShare <= OvenUtilization);
    public int IdleStretchesOverLimit => PerWorker.Sum(w => w.IdleStretchesOverLimit);
    public int LongestWorkerIdleTicks => PerWorker.Max(w => w.LongestIdleTicks);
    public float NetAgainstTarget => ProfitTargetCents != 0 ? (float)(Money.NetProfitCents - ProfitTargetCents) / ProfitTargetCents : 0f;
    public float MiddleOpenOrdersMean => MiddleTicks > 0 ? (float)MiddleOpenOrderTicks / MiddleTicks : 0f;
    public float MiddleShareTwoToFourOpen => MiddleTicks > 0 ? (float)MiddleTicksWithTwoToFourOpen / MiddleTicks : 0f;
    public float LastDueBeforeEndSeconds => (float)(ShiftTicks - LastDueTick) / Tps;
    public float LastReleaseSeconds => Releases.Count > 0 ? (float)Releases.Max(r => r.Tick) / Tps : float.NaN;
    public float LastPaymentSeconds => Payments.Count > 0 ? (float)Payments[Payments.Count - 1].Tick / Tps : float.NaN;
    public int OrdersOpenAtEnd => Tally.OrdersOpen;
    public float CrewAgainstLabour => MeanPurposefulShare > 0f ? OvenUtilization / MeanPurposefulShare : 0f;
    public float MeanWorkShare => PerWorker.Average(w => w.WorkShare);
    public float CrewAgainstWork => MeanWorkShare > 0f ? OvenUtilization / MeanWorkShare : 0f;
    public float TwoHandShare => PerMachine.Sum(m => m.TwoHandTicks) / (float)Math.Max(1, ShiftTicks);
    public TimelineBucket LastBucket => Timeline.Count > 0 ? Timeline[Timeline.Count - 1] : new TimelineBucket();
    public float LastBucketBusyShare => (float)LastBucket.PurposefulWorkerTicks / Math.Max(1, LastBucket.WorkerTicks);
    public bool LastBucketBusiest => Timeline.All(b => (float)b.PurposefulWorkerTicks / Math.Max(1, b.WorkerTicks) <= LastBucketBusyShare + 0.005f);

    public static string AcceptanceHeader =>
      "| Run | Purposeful mean (min) | Idle >5 s count / longest | First pay | Oven run (busiest) | Net | vs target | Late / cancelled / open at end | Last release / last pay | Last 30 s busy (busiest), paid | Crew / labour (without reaction time) | Two hands |\n" +
      "|---|---|---|---|---|---|---|---|---|---|---|---|";

    public string AcceptanceRow =>
      $"| {Label} | {Pct(MeanPurposefulShare)} ({Pct(MinPurposefulShare)}) | {IdleStretchesOverLimit} / {Sec(LongestWorkerIdleTicks)} | " +
      $"{(Payments.Count > 0 ? FirstPaymentSeconds.ToString("0") + "s" : "-")} | {Pct(OvenUtilization)} ({(OvenBusiestMachine ? "yes" : "no")}) | " +
      $"{Euros(Money.NetProfitCents)} | {(NetAgainstTarget >= 0 ? "+" : "")}{Pct(NetAgainstTarget)} | {Tally.OrdersCompletedLate} / {Tally.OrdersCancelled} / {OrdersOpenAtEnd} | " +
      $"{LastReleaseSeconds:0}s / {LastPaymentSeconds:0}s | {Pct(LastBucketBusyShare)} ({(LastBucketBusiest ? "yes" : "no")}), {LastBucket.Payments} | {CrewAgainstLabour:0.00} ({CrewAgainstWork:0.00}) | {Pct(TwoHandShare)} |";

    static string Euros(long cents) => (cents / 100.0).ToString("0");

    static string Pct(float share) => (share * 100f).ToString("0") + "%";

    static string Sec(int ticks) => ((float)ticks / Tps).ToString("0.0") + "s";

    public static string TableHeader =>
      "| Run | Net | Target | Throughput | Wage | Power | Carrying | Write-off | Paid / late / cancelled | First pay | Oven idle | Purposeful mean (min-max) | Totes on floor max | Blocked by Tote / Worker | Team idle max | Cash min | Below zero |\n" +
      "|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|";

    public string TableRow =>
      $"| {Label} | {Euros(Money.NetProfitCents)} | {(ReachedTarget ? "yes" : "no")} | {Euros(Money.ThroughputCents)} | {Euros(Money.WageCents)} | {Euros(Money.PowerCents)} | " +
      $"{Euros(Money.CarryingCostCents)} | {Euros(Money.WriteOffCents)} | {Tally.OrdersCompleted} / {Tally.OrdersCompletedLate} / {Tally.OrdersCancelled} of {OrdersInSchedule} | " +
      $"{(Payments.Count > 0 ? FirstPaymentSeconds.ToString("0") + "s" : "-")} | {Pct(OvenIdleShare)} | {Pct(MeanPurposefulShare)} ({Pct(MinPurposefulShare)}-{Pct(MaxPurposefulShare)}) | " +
      $"{MostTotesOnFloor} | {Sec(BlockedByToteTicks)} / {Sec(BlockedByWorkerTicks)} | {Sec(LongestTeamIdleTicks)} | {Euros(LowestCashCents)} | {Pct((float)TicksBelowZero / Math.Max(1, ShiftTicks))} |";

    public override string ToString() {
      var s = new StringBuilder();
      s.AppendLine($"== {Label}");
      s.AppendLine($"Orders: {OrderSizes}");
      s.AppendLine($"Net profit {Euros(Money.NetProfitCents)} (target {Euros(ProfitTargetCents)}, {(ReachedTarget ? "reached" : "missed")}) = " +
        $"Throughput {Euros(Money.ThroughputCents)} (sales {Euros(Money.SalesCents)} - raw sold {Euros(Money.RawMaterialSoldCents)}) " +
        $"- Operating expense {Euros(Money.OperatingExpenseCents)} (wage {Euros(Money.WageCents)}, power {Euros(Money.PowerCents)}, carrying {Euros(Money.CarryingCostCents)}) " +
        $"- Write-off {Euros(Money.WriteOffCents)}");
      s.AppendLine($"Parts released {Tally.PartsReleased}, sold {Tally.PartsSold}, left in Totes {Tally.PartsInTotes}, at dock {Tally.PartsAtDock}");
      s.AppendLine($"Orders paid {Tally.OrdersCompleted} (late {Tally.OrdersCompletedLate}), cancelled {Tally.OrdersCancelled}, of {OrdersInSchedule}");
      s.AppendLine("Payments: " + string.Join(", ", Payments.Select(p => $"{Sec(p.Tick)} {p.What} {Euros(p.AmountCents)}{(p.Late ? " late" : "")}")));
      s.AppendLine("Releases: " + string.Join(", ", Releases.Select(r => $"{Sec(r.Tick)} {r.Parts}{_team.Driver.Shift.PartTypes[r.PartType].Name[0]}")));
      foreach (var m in PerMachine) {
        s.AppendLine($"  {m.Name}: run {Pct(m.RunShare)} setup {Pct(m.SetupShare)} blocked {Pct(m.BlockedShare)} idle {Pct(m.IdleShare)}, longest idle {Sec(m.LongestIdleTicks)}, first run {Sec(Math.Max(0, m.FirstRunTick))}, two hands {Sec(m.TwoHandTicks)}");
      }
      foreach (var w in PerWorker) {
        var shares = string.Join(" ", Enum.GetValues(typeof(WorkerActivity)).Cast<WorkerActivity>()
          .Where(a => w.ActivityTicks[(int)a] > 0)
          .Select(a => $"{a} {Pct((float)w.ActivityTicks[(int)a] / Math.Max(1, w.Ticks))}"));
        s.AppendLine($"  Worker {w.Player + 1}: purposeful {Pct(w.PurposefulShare)}, longest idle {Sec(w.LongestIdleTicks)}, idle over 5 s {w.IdleStretchesOverLimit} times, walked {w.MetresWalked:0} m, " +
          $"blocked by Tote {Sec(w.BlockedTicks[0])} Worker {Sec(w.BlockedTicks[1])} Station/wall {Sec(w.BlockedTicks[2])}; {shares}");
      }
      s.AppendLine($"Most Totes on floor {MostTotesOnFloor}, in play {MostTotesInPlay}; longest whole-team idle {Sec(LongestTeamIdleTicks)} ending at {Sec(LongestTeamIdleEndTick)}; lowest cash {Euros(LowestCashCents)}, below zero {Pct((float)TicksBelowZero / Math.Max(1, ShiftTicks))}");
      s.AppendLine("Timeline (30 s): " + string.Join(" | ", Timeline.Select(b =>
        $"{b.StartSecond}s cash {Euros(b.CashAtEndCents)} oven {Pct((float)b.OvenRunTicks / Math.Max(1, b.Ticks))} busy {Pct((float)b.PurposefulWorkerTicks / Math.Max(1, b.WorkerTicks))} totes {b.MostTotesOnFloor} paid {b.Payments}")));
      return s.ToString();
    }

    public static string ReportFolder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "ShiftRuns"));

    public static void Write(string fileName, IEnumerable<ShiftMeasurement> runs) {
      Directory.CreateDirectory(ReportFolder);
      var list = runs.ToList();
      var s = new StringBuilder();
      s.AppendLine(AcceptanceHeader);
      foreach (var run in list) {
        s.AppendLine(run.AcceptanceRow);
      }
      s.AppendLine();
      s.AppendLine(TableHeader);
      foreach (var run in list) {
        s.AppendLine(run.TableRow);
      }
      s.AppendLine();
      foreach (var run in list) {
        s.AppendLine(run.ToString());
      }
      File.WriteAllText(Path.Combine(ReportFolder, fileName), s.ToString());
    }
  }
}
