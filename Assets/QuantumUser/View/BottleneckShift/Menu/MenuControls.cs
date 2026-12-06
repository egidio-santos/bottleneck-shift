namespace BottleneckShift.View {
  using Quantum;
  using UnityEngine;
  using UnityEngine.InputSystem;

  public readonly struct MenuSteer {
    public readonly bool MenuButton;
    public readonly bool Back;
    public readonly bool Confirm;
    public readonly int Step;
    public readonly Vector2 Pointer;
    public readonly bool PointerMoved;
    public readonly bool Click;

    public MenuSteer(bool menuButton, bool back, bool confirm, int step, Vector2 pointer, bool pointerMoved, bool click) {
      MenuButton = menuButton;
      Back = back;
      Confirm = confirm;
      Step = step;
      Pointer = pointer;
      PointerMoved = pointerMoved;
      Click = click;
    }
  }

  public sealed class MenuControls {
    const float StickThreshold = 0.5f;
    const float FirstRepeatSeconds = 0.4f;
    const float RepeatSeconds = 0.13f;

    int _heldStep;
    float _repeatAt;
    Vector2 _lastPointer;

    public MenuSteer Read(LocalPlayerSeats seats, ShiftPhase phase) {
      var menuButton = SeatedPadPressedMenuButton(seats, phase);
      var back = false;
      var confirm = false;
      var step = 0;
      foreach (var device in InputSystem.devices) {
        switch (device) {
          case Gamepad pad:
            Collect(SeatKind.Gamepad, pad, ref back, ref confirm, ref step);
            break;
          case Keyboard keyboard:
            Collect(SeatKind.KeyboardLeft, keyboard, ref back, ref confirm, ref step);
            Collect(SeatKind.KeyboardRight, keyboard, ref back, ref confirm, ref step);
            menuButton |= keyboard.escapeKey.wasPressedThisFrame;
            confirm |= (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame) && !SeatControls.IsAltHeld(keyboard);
            break;
        }
      }

      var pointer = _lastPointer;
      var click = false;
      var mouse = Mouse.current;
      if (mouse != null) {
        pointer = mouse.position.ReadValue();
        click = mouse.leftButton.wasPressedThisFrame;
      }
      var pointerMoved = (pointer - _lastPointer).sqrMagnitude > 1f;
      _lastPointer = pointer;
      return new MenuSteer(menuButton, back, confirm, Repeat(step), pointer, pointerMoved, click);
    }

    static bool SeatedPadPressedMenuButton(LocalPlayerSeats seats, ShiftPhase phase) {
      for (int slot = 0; slot < LocalPlayerSeats.MaxSeats; slot++) {
        var seat = seats[slot];
        if (seat == null || seat.IsDeviceLost || !(seat.Device is Gamepad pad)) {
          continue;
        }
        var button = phase == ShiftPhase.Running ? pad.startButton : pad.buttonNorth;
        if (button.wasPressedThisFrame) {
          return true;
        }
      }
      return false;
    }

    static void Collect(SeatKind kind, InputDevice device, ref bool back, ref bool confirm, ref int step) {
      back |= SeatControls.WasPressed(kind, device, SeatAction.Dash);
      confirm |= SeatControls.WasPressed(kind, device, SeatAction.Carry);
      if (step == 0) {
        var y = SeatControls.Move(kind, device).y;
        step = y > StickThreshold ? -1 : y < -StickThreshold ? 1 : 0;
      }
    }

    int Repeat(int step) {
      var now = Time.unscaledTime;
      if (step == 0) {
        _heldStep = 0;
        return 0;
      }
      if (step != _heldStep) {
        _heldStep = step;
        _repeatAt = now + FirstRepeatSeconds;
        return step;
      }
      if (now < _repeatAt) {
        return 0;
      }
      _repeatAt = now + RepeatSeconds;
      return step;
    }
  }
}
