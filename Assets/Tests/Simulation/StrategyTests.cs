namespace BottleneckShift.Simulation.Tests {
  using NUnit.Framework;
  using Quantum;
  using Assert = NUnit.Framework.Assert;

  public unsafe class StrategyTests {
    static ShiftMoney Play(System.Func<ShiftDriver, SoloStrategy> strategy, string label, out ShiftTally tally) {
      using var driver = ShiftDriver.Create();
      strategy(driver).PlayShift();
      var m = driver.Money;
      tally = driver.Tally;
      var machines = "";
      foreach (var name in new[] { "Saw", "Mill", "Oven" }) {
        var state = driver.MachineState(name);
        machines += $" {name} run {state.TicksInRun / 64}s setup {state.TicksInSetup / 64}s blocked {state.TicksBlocked / 64}s idle {state.TicksIdle / 64}s;";
      }
      UnityEngine.Debug.Log($"[{label}] net {m.NetProfitCents / 100} = T {m.ThroughputCents / 100} - OE {m.OperatingExpenseCents / 100} (wage {m.WageCents / 100}, power {m.PowerCents / 100}, carrying {m.CarryingCostCents / 100}) - write-off {m.WriteOffCents / 100}; " +
        $"released {tally.PartsReleased} sold {tally.PartsSold} left {tally.PartsInInventory}; orders paid {tally.OrdersCompleted} late {tally.OrdersCompletedLate} cancelled {tally.OrdersCancelled};{machines}");
      Assert.AreEqual(ShiftPhase.Ended, driver.Phase);
      return m;
    }

    [Test]
    public void PacedRelease_EarnsMoreThanKeepingEveryMachineBusy() {
      var paced = Play(SoloStrategy.Paced, "paced", out var pacedTally);
      var flooded = Play(SoloStrategy.KeepEveryMachineBusy, "every machine busy", out var floodedTally);

      Assert.That(paced.NetProfitCents > flooded.NetProfitCents, $"paced {paced.NetProfitCents} vs flooded {flooded.NetProfitCents}");
      Assert.That(floodedTally.PartsReleased > pacedTally.PartsReleased);
      Assert.That(flooded.CarryingCostCents > paced.CarryingCostCents);
      Assert.That(flooded.WriteOffCents > paced.WriteOffCents);
    }

    [Test]
    public void WholeShift_IsDeterministic() {
      ulong PlayAndChecksum() {
        using var driver = ShiftDriver.Create();
        SoloStrategy.Paced(driver).PlayShift();
        return driver.Frame.CalculateChecksum();
      }

      Assert.AreEqual(PlayAndChecksum(), PlayAndChecksum());
    }

    [Test]
    public void ProfitTarget_IsReachedByPacedReleaseButNotByKeepingEveryMachineBusy() {
      var target = UnityEditor.AssetDatabase.LoadAssetAtPath<ShiftConfig>(ShiftDriver.ConfigFolder + "FirstPrototypeShift.asset").ProfitTargetCents;

      var paced = Play(SoloStrategy.Paced, "paced", out _);
      var flooded = Play(SoloStrategy.KeepEveryMachineBusy, "every machine busy", out _);

      Assert.That(paced.NetProfitCents >= target, $"paced {paced.NetProfitCents} vs target {target}");
      Assert.That(flooded.NetProfitCents < target, $"flooded {flooded.NetProfitCents} vs target {target}");
    }
  }
}
