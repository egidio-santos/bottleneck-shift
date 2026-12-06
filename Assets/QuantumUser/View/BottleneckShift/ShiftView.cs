namespace BottleneckShift.View {
  using Quantum;
  using UnityEngine;
  using UnityEngine.InputSystem;

  public sealed class ShiftView : MonoBehaviour {
    [SerializeField] TextAsset _screenText;
    [SerializeField] Camera _camera;
    [SerializeField] Material _surface;
    [SerializeField, Range(0f, 1f)] float _masterVolume = 0.8f;
    [SerializeField] bool _muted;
    [SerializeField] Key _muteKey = Key.M;

    ScreenText _text;
    LocalPlayerSeats _seats;
    UiKit _ui;
    SharedCamera _sharedCamera;
    SoundBank _soundBank;
    Sounds _sounds;
    FloorView _floor;
    Hud _hud;
    ViewModeSwitch _viewMode;
    ScreenModeSwitch _screenMode;
    ShiftPause _pause;
    MenuControls _menuControls;
    GameMenu _menu;

    public Sounds Sounds => _sounds;
    public FloorView Floor => _floor;
    public ViewMode ViewMode => _viewMode.Mode;
    public GameMenu Menu => _menu;
    public bool Paused => _pause.Paused;
    public bool Fullscreen => _screenMode.Fullscreen;

    public float MasterVolume {
      get => _masterVolume;
      set => _masterVolume = Mathf.Clamp01(value);
    }

    public bool Muted {
      get => _muted;
      set => _muted = value;
    }

    void Awake() {
      Shapes.UseSurface(_surface);
      _text = new ScreenText(_screenText);
      _seats = new LocalPlayerSeats();
      _ui = new UiKit(transform);
      _sharedCamera = new SharedCamera(_camera);
      _soundBank = new SoundBank();
      _sounds = new Sounds(transform, _soundBank);
      _floor = new FloorView(transform, _ui, _text, _sounds);
      _hud = new Hud(_ui, _text, _sounds);
      _viewMode = new ViewModeSwitch();
      _screenMode = new ScreenModeSwitch();
      _pause = new ShiftPause();
      _menuControls = new MenuControls();
      _menu = new GameMenu(_ui, _text);

      QuantumCallback.Subscribe(this, (CallbackPollInput c) => _seats.PollInput(c));
      QuantumCallback.Subscribe(this, (CallbackLocalPlayerAddFailed c) => _seats.OnAddFailed(c.PlayerSlot, c.Message));
      QuantumEvent.Subscribe(this, (EventActionRefused e) => _floor.ShowRefusal(e));
      QuantumEvent.Subscribe(this, (EventOrderPaid e) => OnOrderPaid(e));
      QuantumEvent.Subscribe(this, (EventOrderCancelled e) => OnOrderCancelled(e));
      QuantumEvent.Subscribe(this, (EventShiftPhaseChanged e) => _hud.OnPhaseChanged(e.Phase));
      QuantumEvent.Subscribe(this, (EventToteThrown e) => _floor.ShowThrown(e));
      QuantumEvent.Subscribe(this, (EventToteCaught e) => _floor.ShowCaught(e));
      QuantumEvent.Subscribe(this, (EventToteLanded e) => _floor.ShowLanded(e));
      QuantumEvent.Subscribe(this, (EventToteBroken e) => _floor.ShowBroken(e));
    }

    void OnApplicationQuit() {
      _sounds?.StopAll();
      _pause?.Set(false);
      QuantumRunner.ShutdownAll();
    }

    void OnDestroy() {
      _pause?.Set(false);
      _ui?.Destroy();
      _soundBank?.Destroy();
    }

    void Update() {
      var game = QuantumRunner.DefaultGame;
      var f = game?.Frames.Predicted;
      var phase = f == null ? ShiftPhase.Lobby : ShiftGlobals.Read(f).Phase;
      UpdateShortcuts();
      UpdateMenu(game, phase);
      _sounds.MasterVolume = _masterVolume;
      _sounds.Muted = _muted;
      if (f != null) {
        _seats.Update(game, phase);
      }
    }

    void UpdateShortcuts() {
      var keyboard = Keyboard.current;
      if (keyboard != null && _muteKey != Key.None && keyboard[_muteKey].wasPressedThisFrame) {
        _muted = !_muted;
        _hud.ShowNotice(_text[_muted ? "hud.soundOff" : "hud.soundOn"]);
      }
      if (_viewMode.Update()) {
        _hud.ShowNotice(_text[_viewMode.Clean ? "view.Clean" : "view.Debug"]);
      }
      if (_screenMode.Update()) {
        _hud.ShowNotice(_text[_screenMode.Fullscreen ? "screen.fullscreen" : "screen.window"]);
      }
    }

    void UpdateMenu(QuantumGame game, ShiftPhase phase) {
      var steer = _menuControls.Read(_seats, phase);
      var chosen = _menu.Update(phase, steer, new MenuSettings(_screenMode.Fullscreen, _viewMode.Mode, !_muted));
      if (chosen.HasValue) {
        Do(chosen.Value, game);
      }
      _seats.Blocked = _menu.IsOpen;
      _pause.Set(_menu.IsOpen && phase == ShiftPhase.Running);
    }

    void Do(MenuEntry entry, QuantumGame game) {
      switch (entry) {
        case MenuEntry.RestartShift:
          _seats.TrySendCommand(game, new CommandRestartShift());
          break;
        case MenuEntry.BackToLobby:
          _seats.TrySendCommand(game, new CommandBackToLobby());
          break;
        case MenuEntry.ScreenMode:
          _screenMode.Toggle();
          break;
        case MenuEntry.ViewMode:
          _viewMode.Toggle();
          break;
        case MenuEntry.Sound:
          _muted = !_muted;
          break;
        case MenuEntry.Quit:
          QuitGame();
          break;
      }
    }

    static void QuitGame() {
#if UNITY_EDITOR
      UnityEditor.EditorApplication.ExitPlaymode();
#else
      Application.Quit();
#endif
    }

    void LateUpdate() {
      var game = QuantumRunner.DefaultGame;
      var f = game?.Frames.Predicted;
      if (f == null) {
        return;
      }
      var floor = ShiftAssets.Floor(f);
      _sharedCamera.Frame(Look.Flat(floor.Size), Look.EdgeThickness, Look.RackHeight);
      _ui.ShowWorldLabels(ShiftGlobals.Read(f).Phase != ShiftPhase.Lobby);
      _floor.Sync(game, _camera, _seats, _viewMode.Clean);
      _hud.Update(f, game, _seats, _seats.AnyCarryOrUsePressed(), _viewMode.Mode);
    }

    void OnOrderPaid(EventOrderPaid e) {
      var dockScreen = _camera.WorldToScreenPoint(_floor.DockWorldPoint);
      _hud.ShowOrderPaid(e.AmountCents, e.Late, dockScreen);
      _floor.ShowAtDock(_text[e.Late ? "popup.paidLate" : "popup.paidOnTime"], e.Late ? Look.Warn : Look.Good);
    }

    void OnOrderCancelled(EventOrderCancelled e) {
      var f = e.Game.Frames.Predicted;
      if (f.TryGet<Order>(e.Order, out var order)) {
        _hud.ShowOrderCancelled(f, order);
      }
      _floor.ShowAtDock(_text["popup.cancelled"], Look.Bad);
    }
  }
}
