namespace Quantum {
  public unsafe class OrderSystem : SystemMainThread {
    public override void Update(Frame f) {
      if (f.Global->Phase == ShiftPhase.Running) {
        OrderBook.Update(f);
      }
    }
  }
}
