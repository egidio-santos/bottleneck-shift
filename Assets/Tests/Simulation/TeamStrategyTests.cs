namespace BottleneckShift.Simulation.Tests {
  using NUnit.Framework;
  using Assert = NUnit.Framework.Assert;

  public class TeamStrategyTests {
    const int HandicapSeed = 1;

    [Test]
    public void PacedTeam_BeatsTheTargetBy15Percent_FirstTimeTeamLandsNearIt_EveryMachineBusyMissesItBy30Percent([Values(1, 2, 3, 4)] int workers) {
      var paced = TeamShift.Play(workers, TeamPolicy.Paced, HumanHandicap.Human(HandicapSeed));
      var firstTime = TeamShift.Play(workers, TeamPolicy.OrdersAsTheyArrive, HumanHandicap.Human(HandicapSeed));
      var busy = TeamShift.Play(workers, TeamPolicy.EveryMachineBusy, HumanHandicap.Human(HandicapSeed));
      var report = ShiftMeasurement.AcceptanceHeader + "\n" + paced.AcceptanceRow + "\n" + firstTime.AcceptanceRow + "\n" + busy.AcceptanceRow;

      Assert.That(paced.NetAgainstTarget, Is.InRange(0.15f, 0.4f), "paced is not 15 to 40 % above the target\n" + report);
      Assert.That(firstTime.NetAgainstTarget, Is.InRange(-0.15f, 0.15f), "orders as they arrive is not within 15 % of the target\n" + report);
      Assert.That(busy.NetAgainstTarget, Is.AtMost(-0.3f), "every Machine busy misses the target by less than 30 %\n" + report);
      Assert.That(paced.Tally.OrdersCompletedLate + paced.Tally.OrdersCancelled, Is.AtMost(2), "paced is late on more than 2 Orders\n" + report);
      Assert.That(paced.OvenBusiestMachine, "the Oven is not the busiest Machine in paced play\n" + report);
    }

    [Test]
    public void PacedTeam_KeepsEveryWorkerBusy_AndPaysTheLastOrderInTheLast10Seconds([Values(1, 2, 3, 4)] int workers) {
      var paced = TeamShift.Play(workers, TeamPolicy.Paced, HumanHandicap.Human(HandicapSeed));
      var report = ShiftMeasurement.AcceptanceHeader + "\n" + paced.AcceptanceRow;

      Assert.That(paced.MeanPurposefulShare, Is.InRange(0.6f, 0.8f), "a paced Worker's purposeful share is outside 60 to 80 %\n" + report);
      Assert.That(paced.LastPaymentSeconds, Is.AtLeast(230f), "the last payment lands before the last 10 s\n" + report);
      Assert.That(paced.OrdersOpenAtEnd, Is.Zero, "paced leaves an Order open\n" + report);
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
