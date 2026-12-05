namespace Quantum {
  public unsafe class ToteFlightSystem : SystemMainThread {
    public override void Update(Frame f) {
      if (f.Global->Phase != ShiftPhase.Running) {
        return;
      }
      var count = f.ComponentCount<Tote>();
      var flying = stackalloc EntityRef[count];
      var n = 0;
      foreach (var pair in f.Unsafe.GetComponentBlockIterator<Tote>()) {
        if (pair.Component->Place == TotePlace.Flying && n < count) {
          flying[n++] = pair.Entity;
        }
      }
      for (int i = 0; i < n; i++) {
        ToteThrows.Advance(f, flying[i]);
      }
    }
  }
}
