namespace BottleneckShift.View {
  using UnityEngine;
  using UnityEngine.InputSystem;

  public enum ViewMode {
    Debug,
    Clean
  }

  public sealed class ViewModeSwitch {
    public const string PreferenceKey = "BottleneckShift.ViewMode";

    public ViewMode Mode { get; private set; }

    public bool Clean => Mode == ViewMode.Clean;

    public ViewModeSwitch() {
      Mode = PlayerPrefs.GetInt(PreferenceKey, (int)ViewMode.Debug) == (int)ViewMode.Clean ? ViewMode.Clean : ViewMode.Debug;
    }

    public bool Update() {
      if (!PressedThisFrame()) {
        return false;
      }
      Toggle();
      return true;
    }

    public void Toggle() {
      Mode = Clean ? ViewMode.Debug : ViewMode.Clean;
      PlayerPrefs.SetInt(PreferenceKey, (int)Mode);
      PlayerPrefs.Save();
    }

    static bool PressedThisFrame() {
      foreach (var device in InputSystem.devices) {
        if (device is Keyboard keyboard && keyboard.f1Key.wasPressedThisFrame) {
          return true;
        }
        if (device is Gamepad pad && pad.selectButton.wasPressedThisFrame) {
          return true;
        }
      }
      return false;
    }
  }
}
