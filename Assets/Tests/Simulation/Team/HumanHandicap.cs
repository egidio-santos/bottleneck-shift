namespace BottleneckShift.Simulation.Tests {
  using System;

  public sealed class HumanHandicap {
    public string Name = "none";
    public int Seed;
    public float ReactionSecondsMin;
    public float ReactionSecondsMax;
    public float PressGapSecondsMin;
    public float PressGapSecondsMax;
    public float StickMagnitudeMin = 1f;
    public float DetourChance;
    public float DetourMetres;
    public float WastedTripChance;
    public float LookAtOrdersChance;
    public float LookAtOrdersSeconds;
    public float HoldReactionSecondsMin;
    public float HoldReactionSecondsMax;
    public float LetGoEarlyChance;
    public float HoldOverrunSecondsMax;

    public static HumanHandicap None => new HumanHandicap();

    public static HumanHandicap Human(int seed = 1) => new HumanHandicap {
      Name = "human",
      Seed = seed,
      ReactionSecondsMin = 0.3f,
      ReactionSecondsMax = 0.8f,
      PressGapSecondsMin = 0.12f,
      PressGapSecondsMax = 0.25f,
      StickMagnitudeMin = 0.85f,
      DetourChance = 0.35f,
      DetourMetres = 0.8f,
      WastedTripChance = 0.06f,
      LookAtOrdersChance = 0.08f,
      LookAtOrdersSeconds = 1.5f,
      HoldReactionSecondsMin = 0.2f,
      HoldReactionSecondsMax = 0.5f,
      LetGoEarlyChance = 0.2f,
      HoldOverrunSecondsMax = 0.3f,
    };

    public bool IsOn => Name != "none";

    public Random RandomFor(int player) => new Random(Seed * 7919 + player * 104729 + 17);

    public static int Ticks(float seconds) => (int)Math.Round(seconds * ShiftDriver.TicksPerSecond);

    public static float Between(Random random, float min, float max) => min + (float)random.NextDouble() * (max - min);
  }
}
