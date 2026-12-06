namespace BottleneckShift.View {
  using Quantum;
  using UnityEngine;
  using UnityEngine.InputSystem;
  using UnityEngine.InputSystem.Controls;

  public enum SeatAction {
    Carry,
    Use,
    Dash,
    Start
  }

  public static class SeatControls {
    readonly struct KeySet {
      public readonly Key Up, Left, Down, Right, Carry, Use, Dash, Start;

      public KeySet(Key up, Key left, Key down, Key right, Key carry, Key use, Key dash, Key start) {
        Up = up;
        Left = left;
        Down = down;
        Right = right;
        Carry = carry;
        Use = use;
        Dash = dash;
        Start = start;
      }

      public Key this[SeatAction action] => action switch {
        SeatAction.Carry => Carry,
        SeatAction.Use => Use,
        SeatAction.Dash => Dash,
        _ => Start,
      };
    }

    static readonly KeySet WasdKeys = new KeySet(Key.W, Key.A, Key.S, Key.D, Key.Space, Key.E, Key.LeftShift, Key.Tab);
    static readonly KeySet ArrowKeys = new KeySet(Key.UpArrow, Key.LeftArrow, Key.DownArrow, Key.RightArrow, Key.Period, Key.Slash, Key.RightShift, Key.Enter);

    public static Quantum.Input Read(Seat seat) {
      var input = default(Quantum.Input);
      if (seat.IsDeviceLost) {
        return input;
      }
      input.Move = Move(seat.Kind, seat.Device).ToFPVector2();
      if (seat.ButtonsArmed && !IsAltHeld(seat.Device)) {
        input.Carry = IsHeld(seat.Kind, seat.Device, SeatAction.Carry);
        input.Use = IsHeld(seat.Kind, seat.Device, SeatAction.Use);
        input.Dash = IsHeld(seat.Kind, seat.Device, SeatAction.Dash);
        input.Start = IsHeld(seat.Kind, seat.Device, SeatAction.Start);
      }
      return input;
    }

    public static bool AnyButtonPressedThisFrame(SeatKind kind, InputDevice device) {
      if (device is Gamepad pad) {
        return pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame || pad.buttonWest.wasPressedThisFrame ||
               pad.buttonNorth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame ||
               pad.leftShoulder.wasPressedThisFrame || pad.rightShoulder.wasPressedThisFrame;
      }
      if (device is Keyboard keyboard && !IsAltHeld(keyboard)) {
        var keys = KeysOf(kind);
        return keyboard[keys.Up].wasPressedThisFrame || keyboard[keys.Left].wasPressedThisFrame ||
               keyboard[keys.Down].wasPressedThisFrame || keyboard[keys.Right].wasPressedThisFrame ||
               keyboard[keys.Carry].wasPressedThisFrame || keyboard[keys.Use].wasPressedThisFrame ||
               keyboard[keys.Dash].wasPressedThisFrame || keyboard[keys.Start].wasPressedThisFrame;
      }
      return false;
    }

    public static bool AnyButtonHeld(Seat seat) {
      return IsHeld(seat, SeatAction.Carry) || IsHeld(seat, SeatAction.Use) || IsHeld(seat, SeatAction.Dash) || IsHeld(seat, SeatAction.Start);
    }

    public static bool IsHeld(Seat seat, SeatAction action) => IsHeld(seat.Kind, seat.Device, action);

    public static bool WasPressed(Seat seat, SeatAction action) => WasPressed(seat.Kind, seat.Device, action);

    public static bool WasPressed(SeatKind kind, InputDevice device, SeatAction action) {
      if (device is Gamepad pad) {
        return action switch {
          SeatAction.Carry => pad.buttonSouth.wasPressedThisFrame,
          SeatAction.Use => pad.buttonWest.wasPressedThisFrame,
          SeatAction.Dash => pad.buttonEast.wasPressedThisFrame || pad.rightShoulder.wasPressedThisFrame,
          _ => pad.startButton.wasPressedThisFrame,
        };
      }
      if (device is Keyboard keyboard && !IsAltHeld(keyboard)) {
        return keyboard[KeysOf(kind)[action]].wasPressedThisFrame;
      }
      return false;
    }

    public static bool IsAltHeld(InputDevice device) => device is Keyboard keyboard && (keyboard.leftAltKey.isPressed || keyboard.rightAltKey.isPressed);

    public static string KeyName(SeatKind kind, SeatAction action, ScreenText text) {
      var key = KeysOf(kind)[action];
      if (text.TryGet("key." + key, out var named)) {
        return named;
      }
      var keyboard = Keyboard.current;
      if (keyboard == null) {
        return key.ToString();
      }
      var name = keyboard[key].displayName;
      return string.IsNullOrWhiteSpace(name) ? key.ToString() : name;
    }

    static bool IsHeld(SeatKind kind, InputDevice device, SeatAction action) {
      if (device is Gamepad pad) {
        return action switch {
          SeatAction.Carry => pad.buttonSouth.isPressed,
          SeatAction.Use => pad.buttonWest.isPressed,
          SeatAction.Dash => pad.buttonEast.isPressed || pad.rightShoulder.isPressed,
          _ => pad.startButton.isPressed,
        };
      }
      if (device is Keyboard keyboard) {
        return keyboard[KeysOf(kind)[action]].isPressed;
      }
      return false;
    }

    public static Vector2 Move(SeatKind kind, InputDevice device) {
      if (device is Gamepad pad) {
        return Vector2.ClampMagnitude(pad.leftStick.ReadValue() + pad.dpad.ReadValue(), 1f);
      }
      if (device is Keyboard keyboard) {
        var keys = KeysOf(kind);
        var move = new Vector2(Axis(keyboard[keys.Left], keyboard[keys.Right]), Axis(keyboard[keys.Down], keyboard[keys.Up]));
        return move.normalized;
      }
      return Vector2.zero;
    }

    static float Axis(ButtonControl negative, ButtonControl positive) => (positive.isPressed ? 1f : 0f) - (negative.isPressed ? 1f : 0f);

    static KeySet KeysOf(SeatKind kind) => kind == SeatKind.KeyboardRight ? ArrowKeys : WasdKeys;
  }
}
