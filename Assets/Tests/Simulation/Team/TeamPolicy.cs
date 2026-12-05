namespace BottleneckShift.Simulation.Tests {
  public enum ReleaseRule {
    PacedToTheOven,
    WheneverTheSawIsFree,
    ForEveryOrderShown,
  }

  public sealed class TeamPolicy {
    public string Name;
    public ReleaseRule Release;
    public bool FullTotesOnly;
    public bool QueueByDueTimeAndSetup;
    public float RopeSecondsOfOvenWork = 80f;
    public bool StopReleasingInTime;
    public int UpcomingOrdersSeen = 2;
    public float HelpAfterSeconds = 1.5f;

    public static TeamPolicy Paced => new TeamPolicy {
      Name = "paced",
      Release = ReleaseRule.PacedToTheOven,
      QueueByDueTimeAndSetup = true,
      StopReleasingInTime = true,
    };

    public static TeamPolicy EveryMachineBusy => new TeamPolicy {
      Name = "every machine busy",
      Release = ReleaseRule.WheneverTheSawIsFree,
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
