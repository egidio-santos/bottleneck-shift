namespace Quantum {
  public partial struct Worker {
    public readonly bool IsAiming => AimTicks > 0;
  }
}
