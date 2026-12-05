namespace Quantum {
  using Photon.Deterministic;

  public static class ShiftAssets {
    public static ShiftConfig Shift(Frame f) => f.FindAsset(f.RuntimeConfig.ShiftConfig);

    public static FloorConfig Floor(Frame f) => f.FindAsset(Shift(f).Floor);

    public static WorkerConfig Worker(Frame f) => f.FindAsset(Shift(f).Worker);

    public static int ToTicks(Frame f, FP seconds) => FPMath.RoundToInt(seconds * f.UpdateRate);
  }
}
