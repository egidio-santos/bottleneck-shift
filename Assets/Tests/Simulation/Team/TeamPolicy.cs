namespace BottleneckShift.Simulation.Tests {
  public enum ReleaseRule {
    PacedToTheOven,
    WheneverNothingWaitsForTheSaw,
    ForEveryOrderShown,
  }

  public sealed class TeamPolicy {
    public string Name;
    public ReleaseRule Release;
    public bool FullTotesOnly;
    public bool QueueByDueTimeAndSetup;
    public float RopeSecondsOfOvenWork = 35f;
    public bool StopReleasingInTime;
    public int UpcomingOrdersSeen = 2;
    public float HelpAfterSeconds = 1.5f;
    public bool UseToteSwap = true;
    public float StageForTheOvenSeconds = 5f;
    public float MaxOvenSecondsPerTote = float.MaxValue;
    public bool ThrowWhenClear;

    public static TeamPolicy Paced => new TeamPolicy {
      Name = "paced",
      Release = ReleaseRule.PacedToTheOven,
      QueueByDueTimeAndSetup = true,
      StopReleasingInTime = true,
      MaxOvenSecondsPerTote = 16f,
    };

    public static TeamPolicy PacedThrowing {
      get {
        var policy = Paced;
        policy.Name = "paced, throws";
        policy.ThrowWhenClear = true;
        return policy;
      }
    }

    public static TeamPolicy EveryMachineBusy => new TeamPolicy {
      Name = "every machine busy",
      Release = ReleaseRule.WheneverNothingWaitsForTheSaw,
      FullTotesOnly = true,
    };

    public static TeamPolicy ScheduleOrder => new TeamPolicy {
      Name = "schedule order",
      Release = ReleaseRule.ForEveryOrderShown,
      UpcomingOrdersSeen = 0,
      FullTotesOnly = true,
    };

    public static TeamPolicy[] All => new[] { Paced, ScheduleOrder, EveryMachineBusy };
  }
}
