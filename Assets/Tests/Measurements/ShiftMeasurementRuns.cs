namespace BottleneckShift.Simulation.Tests {
  using System.Collections.Generic;
  using System.Linq;
  using NUnit.Framework;

  [Category("Measurement")]
  public class ShiftMeasurementRuns {
    public static List<ShiftMeasurement> MeasureEveryTeam(HumanHandicap handicap) {
      var runs = new List<ShiftMeasurement>();
      for (int workers = 1; workers <= ShiftDriver.MaxPlayers; workers++) {
        foreach (var policy in TeamPolicy.All) {
          runs.Add(TeamShift.Play(workers, policy, handicap));
        }
      }
      return runs;
    }

    [Test]
    public void PacedTeam_ThrowingWhenTheLineIsClear_AgainstPlainPaced([Values(1, 2, 3)] int seed) {
      var runs = new List<ShiftMeasurement>();
      for (int workers = 1; workers <= ShiftDriver.MaxPlayers; workers++) {
        runs.Add(TeamShift.Play(workers, TeamPolicy.Paced, HumanHandicap.Human(seed)));
        runs.Add(TeamShift.Play(workers, TeamPolicy.PacedThrowing, HumanHandicap.Human(seed)));
      }
      ShiftMeasurement.Write($"paced-throwing-human-seed{seed}.md", runs);
      var summary = runs.Select(r => $"| {r.Label} | {r.Money.NetProfitCents / 100.0:0.00} | {r.MeanPurposefulShare * 100f:0}% | {r.Money.BreakageCents / 100.0:0.00} | {r.Tally.TotesThrown} | {r.Tally.TotesBroken} |");
      System.IO.File.WriteAllLines(System.IO.Path.Combine(ShiftMeasurement.ReportFolder, $"paced-throwing-summary-seed{seed}.md"),
        new[] { "| Run | Net profit | Purposeful mean | Breakage | Totes thrown | Totes broken |", "| --- | --- | --- | --- | --- | --- |" }.Concat(summary));
      Assert.That(runs.All(r => r.ShiftTicks > 0));
    }

    [Test]
    public void EveryMachineBusyTeam_ParkingOnShelves_AgainstPlainEveryMachineBusy([Values(1, 2, 3)] int seed) {
      var runs = new List<ShiftMeasurement>();
      for (int workers = 1; workers <= ShiftDriver.MaxPlayers; workers++) {
        runs.Add(TeamShift.Play(workers, TeamPolicy.EveryMachineBusy, HumanHandicap.Human(seed)));
        runs.Add(TeamShift.Play(workers, TeamPolicy.EveryMachineBusyParkingOnShelves, HumanHandicap.Human(seed)));
      }
      ShiftMeasurement.Write($"busy-parking-human-seed{seed}.md", runs);
      var summary = runs.Select(r => $"| {r.Label} | {r.Money.NetProfitCents / 100.0:0.00} | {r.Tally.PartsInTotes} | {r.Money.WriteOffCents / 100.0:0.00} | " +
                                     $"{r.Money.CarryingCostCents / 100.0:0.00} | {r.MostTotesOnFloor} | {r.Tally.OrdersCompletedLate} / {r.Tally.OrdersCancelled} |");
      System.IO.File.WriteAllLines(System.IO.Path.Combine(ShiftMeasurement.ReportFolder, $"busy-parking-summary-seed{seed}.md"),
        new[] { "| Run | Net profit | Parts in Totes at end | Write-off | Carrying cost | Most Totes on the floor | Late / cancelled |", "| --- | --- | --- | --- | --- | --- | --- |" }
          .Concat(summary));
      Assert.That(runs.All(r => r.ShiftTicks > 0));
    }

    [Test]
    public void EveryTeam_WithoutHandicap() {
      var runs = MeasureEveryTeam(HumanHandicap.None);
      ShiftMeasurement.Write("every-team-scripted.md", runs);
      Assert.That(runs.All(r => r.ShiftTicks > 0));
    }

    [Test]
    public void EveryTeam_WithHumanHandicap([Values(1, 2, 3)] int seed) {
      var runs = MeasureEveryTeam(HumanHandicap.Human(seed));
      ShiftMeasurement.Write($"every-team-human-seed{seed}.md", runs);
      Assert.That(runs.All(r => r.ShiftTicks > 0));
    }
  }
}
