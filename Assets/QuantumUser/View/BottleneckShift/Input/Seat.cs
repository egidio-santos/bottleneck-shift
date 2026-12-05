namespace BottleneckShift.View {
  using UnityEngine.InputSystem;

  public enum SeatKind {
    Gamepad,
    KeyboardLeft,
    KeyboardRight
  }

  public sealed class Seat {
    public readonly int Slot;
    public SeatKind Kind;
    public InputDevice Device;
    public bool ButtonsArmed;

    public Seat(int slot, SeatKind kind, InputDevice device) {
      Slot = slot;
      Kind = kind;
      Device = device;
    }

    public bool IsDeviceLost => Device == null || !Device.added;

    public bool Uses(SeatKind kind, InputDevice device) => Kind == kind && Device == device;

    public void TakeOver(SeatKind kind, InputDevice device) {
      Kind = kind;
      Device = device;
      ButtonsArmed = false;
    }
  }
}
