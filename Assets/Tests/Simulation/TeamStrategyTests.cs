namespace BottleneckShift.Simulation.Tests {
  using NUnit.Framework;
  using Assert = NUnit.Framework.Assert;

  public class TeamStrategyTests {
    const int HandicapSeed = 1;

    [Test]
    public void PacedTeam_ReachesTheTarget_EveryMachineBusyMissesItByAWideMargin([Values(1, 2, 3, 4)] int workers) {
      var paced = TeamShift.Play(workers, TeamPolicy.Paced, HumanHandicap.Human(HandicapSeed));
      var busy = TeamShift.Play(workers, TeamPolicy.EveryMachineBusy, HumanHandicap.Human(HandicapSeed));
      var report = paced.TableRow + "\n" + busy.TableRow;

      Assert.That(paced.ReachedTarget, "paced misses the target\n" + report);
      Assert.That(!busy.ReachedTarget, "every Machine busy reaches the target\n" + report);
      Assert.That(paced.NetProfitCents - busy.NetProfitCents >= paced.ProfitTargetCents / 2, "paced wins by less than half the target\n" + report);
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
