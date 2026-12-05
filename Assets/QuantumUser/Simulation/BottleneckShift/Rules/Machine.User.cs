namespace Quantum {
  using Photon.Deterministic;

  public partial struct Machine {
    public readonly int RunPartsDone => ProcessTimeTicks > 0 ? RunElapsedTicks / ProcessTimeTicks : 0;

    public readonly FP RunProgress => RunLengthTicks > 0 ? (FP)RunElapsedTicks / RunLengthTicks : FP._0;

    public readonly FP SetupProgress => SetupTimeTicks > 0 ? (FP)SetupProgressTicks / SetupTimeTicks : FP._0;

    public readonly FP Utilization(int clockTicks) => clockTicks > 0 ? (FP)TicksInRun / clockTicks : FP._0;
  }
}
