namespace Quantum {
  public partial struct Order {
    public readonly long PricePerPartAt(int clockTicks) {
      if (clockTicks <= DueTick) {
        return PricePerPartCents;
      }
      if (clockTicks >= CancelTick) {
        return 0;
      }
      return PricePerPartCents * (CancelTick - clockTicks) / (CancelTick - DueTick);
    }

    public readonly bool IsLateAt(int clockTicks) => clockTicks > DueTick;
  }
}
