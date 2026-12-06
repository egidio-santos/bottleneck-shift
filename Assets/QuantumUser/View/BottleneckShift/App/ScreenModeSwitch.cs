namespace BottleneckShift.View {
  using System;
  using UnityEngine;
  using UnityEngine.InputSystem;

  public sealed class ScreenModeSwitch {
    public const string FullscreenKey = "BottleneckShift.Fullscreen";
    public const string WindowWidthKey = "BottleneckShift.WindowWidth";
    public const string WindowHeightKey = "BottleneckShift.WindowHeight";
    public const string ScreenModeArgument = "-screen-fullscreen";
    const int DefaultWindowWidth = 1280;
    const int DefaultWindowHeight = 720;

    readonly bool _remembers;
    int _seenWidth;
    int _seenHeight;

    public bool Fullscreen { get; private set; }

    public ScreenModeSwitch() {
      _remembers = !Application.isEditor;
      Fullscreen = Screen.fullScreenMode != FullScreenMode.Windowed;
      if (_remembers && !CommandLineChoosesMode()) {
        var wanted = PlayerPrefs.GetInt(FullscreenKey, 1) == 1;
        if (wanted != Fullscreen || (wanted && !CoversDesktop())) {
          Apply(wanted);
        }
      }
    }

    public bool Update() {
      RememberWindowSize();
      if (!PressedThisFrame()) {
        return false;
      }
      Toggle();
      return true;
    }

    public void Toggle() {
      if (_remembers) {
        PlayerPrefs.SetInt(FullscreenKey, Fullscreen ? 0 : 1);
        PlayerPrefs.Save();
      }
      Apply(!Fullscreen);
    }

    void Apply(bool fullscreen) {
      Fullscreen = fullscreen;
      if (fullscreen) {
        Screen.SetResolution(Display.main.systemWidth, Display.main.systemHeight, FullScreenMode.FullScreenWindow);
      } else {
        Screen.SetResolution(PlayerPrefs.GetInt(WindowWidthKey, DefaultWindowWidth), PlayerPrefs.GetInt(WindowHeightKey, DefaultWindowHeight),
          FullScreenMode.Windowed);
      }
    }

    void RememberWindowSize() {
      if (!_remembers || Fullscreen || Screen.fullScreenMode != FullScreenMode.Windowed || CoversDesktop()) {
        return;
      }
      if (Screen.width == _seenWidth && Screen.height == _seenHeight) {
        return;
      }
      _seenWidth = Screen.width;
      _seenHeight = Screen.height;
      PlayerPrefs.SetInt(WindowWidthKey, _seenWidth);
      PlayerPrefs.SetInt(WindowHeightKey, _seenHeight);
    }

    static bool CoversDesktop() => Screen.width >= Display.main.systemWidth && Screen.height >= Display.main.systemHeight;

    static bool CommandLineChoosesMode() => Array.IndexOf(Environment.GetCommandLineArgs(), ScreenModeArgument) >= 0;

    static bool PressedThisFrame() {
      var keyboard = Keyboard.current;
      if (keyboard == null) {
        return false;
      }
      var enter = keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame;
      return keyboard.f11Key.wasPressedThisFrame || (enter && SeatControls.IsAltHeld(keyboard));
    }
  }
}
