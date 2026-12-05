namespace BottleneckShift.Simulation.Tests {
  using NUnit.Framework;
  using Assert = NUnit.Framework.Assert;

  public class TeamStrategyTests {
    const int HandicapSeed = 1;

    [Test]
    public void PacedTeam_BeatsTheTargetBy15Percent_EveryMachineBusyMissesItBy30Percent([Values(1, 2, 3, 4)] int workers) {
      var paced = TeamShift.Play(workers, TeamPolicy.Paced, HumanHandicap.Human(HandicapSeed));
      var busy = TeamShift.Play(workers, TeamPolicy.EveryMachineBusy, HumanHandicap.Human(HandicapSeed));
      var report = ShiftMeasurement.AcceptanceHeader + "\n" + paced.AcceptanceRow + "\n" + busy.AcceptanceRow;

      Assert.That(paced.NetAgainstTarget, Is.AtLeast(0.15f), "paced beats the target by less than 15 %\n" + report);
      Assert.That(busy.NetAgainstTarget, Is.AtMost(-0.3f), "every Machine busy misses the target by less than 30 %\n" + report);
      Assert.That(paced.Tally.OrdersCompletedLate + paced.Tally.OrdersCancelled, Is.AtMost(2), "paced is late on more than 2 Orders\n" + report);
      Assert.That(paced.OvenBusiestMachine, "the Oven is not the busiest Machine in paced play\n" + report);
    }

    [Test]
    public void TeamShift_WithTheSameSeed_EndsInTheSameFrame() {
      long Checksum() {
        using var team = TeamShift.Create(2, TeamPolicy.Paced, HumanHandicap.Human(7));
        team.PlayShift();
        return (long)team.Driver.Frame.CalculateChecksum();
      }

      Assert.AreEqual(Checksum(), Checksum());
    }
  }
}
