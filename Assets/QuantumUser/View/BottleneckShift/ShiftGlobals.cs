namespace BottleneckShift.View {
  using Quantum;

  public static unsafe class ShiftGlobals {
    public static _globals_ Read(Frame f) => *f.Global;
  }
}
