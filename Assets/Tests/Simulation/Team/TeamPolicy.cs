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
    public bool WorkMachinesTogether;
    public bool ParkOnShelves;
    public float ReleaseHandlingSeconds = 8f;
    public float HandlingBetweenMachinesSeconds = 4f;
    public float CarryToDockSeconds = 5f;

    public static TeamPolicy Paced => new TeamPolicy {
      Name = "paced",
      Release = ReleaseRule.PacedToTheOven,
      QueueByDueTimeAndSetup = true,
      StopReleasingInTime = true,
      MaxOvenSecondsPerTote = 16f,
      ReleaseHandlingSeconds = 5f,
      HandlingBetweenMachinesSeconds = 3f,
      CarryToDockSeconds = 3f,
      WorkMachinesTogether = true,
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
      WorkMachinesTogether = true,
    };

    public static TeamPolicy EveryMachineBusyParkingOnShelves {
      get {
        var policy = EveryMachineBusy;
        policy.Name = "every machine busy, parks on shelves";
        policy.ParkOnShelves = true;
        return policy;
      }
    }

    public static TeamPolicy OrdersAsTheyArrive => new TeamPolicy {
      Name = "orders as they arrive",
      Release = ReleaseRule.ForEveryOrderShown,
      UpcomingOrdersSeen = 0,
      MaxOvenSecondsPerTote = 0f,
    };

    public static TeamPolicy[] All => new[] { Paced, OrdersAsTheyArrive, EveryMachineBusy };
  }
}
