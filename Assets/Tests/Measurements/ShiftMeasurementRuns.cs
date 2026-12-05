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
