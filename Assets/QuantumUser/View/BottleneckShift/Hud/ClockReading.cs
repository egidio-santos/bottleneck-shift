namespace BottleneckShift.View {
  using Quantum;
  using UnityEngine;

  public readonly struct ClockReading {
    public const int WarningSeconds = 30;
    public const int FinalSeconds = 10;

    public readonly int RemainingTicks;
    public readonly int Seconds;
    public readonly bool Running;
    public readonly float ShareLeft;
    public readonly int TicksPerSecond;

    ClockReading(int remainingTicks, int seconds, bool running, float shareLeft, int ticksPerSecond) {
      TicksPerSecond = ticksPerSecond;
      RemainingTicks = remainingTicks;
      Seconds = seconds;
      Running = running;
      ShareLeft = shareLeft;
    }

    public bool Urgent => Running && Seconds <= WarningSeconds;

    public bool Final => Running && Seconds <= FinalSeconds;

    public static ClockReading Read(Frame f) {
      var g = ShiftGlobals.Read(f);
      var remaining = g.ShiftLengthTicks - g.ClockTicks;
      var seconds = Mathf.Max(0, (remaining + f.UpdateRate - 1) / f.UpdateRate);
      var share = g.ShiftLengthTicks > 0 ? Mathf.Clamp01((float)remaining / g.ShiftLengthTicks) : 1f;
      return new ClockReading(remaining, seconds, g.Phase == ShiftPhase.Running, share, f.UpdateRate);
    }
  }
}
