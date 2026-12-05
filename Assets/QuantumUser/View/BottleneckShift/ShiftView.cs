namespace BottleneckShift.View {
  using Quantum;
  using UnityEngine;

  public sealed class ShiftView : MonoBehaviour {
    [SerializeField] TextAsset _screenText;
    [SerializeField] Camera _camera;

    ScreenText _text;
    LocalPlayerSeats _seats;
    UiKit _ui;
    SharedCamera _sharedCamera;
    FloorView _floor;
    Hud _hud;

    void Awake() {
      _text = new ScreenText(_screenText);
      _seats = new LocalPlayerSeats();
      _ui = new UiKit(transform);
      _sharedCamera = new SharedCamera(_camera);
      _floor = new FloorView(transform, _ui, _text);
      _hud = new Hud(_ui, _text);

      QuantumCallback.Subscribe(this, (CallbackPollInput c) => _seats.PollInput(c));
      QuantumCallback.Subscribe(this, (CallbackLocalPlayerAddFailed c) => _seats.OnAddFailed(c.PlayerSlot, c.Message));
      QuantumEvent.Subscribe(this, (EventActionRefused e) => _floor.ShowRefusal(e));
      QuantumEvent.Subscribe(this, (EventOrderPaid e) => OnOrderPaid(e));
      QuantumEvent.Subscribe(this, (EventOrderCancelled e) => OnOrderCancelled(e));
    }

    void Update() {
      var game = QuantumRunner.DefaultGame;
      var f = game?.Frames.Predicted;
      if (f == null) {
        return;
      }
      _seats.Update(game, ShiftGlobals.Read(f).Phase);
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
      _floor.Sync(game, _camera);
      _hud.Update(f, game, _seats);
    }

    void OnOrderPaid(EventOrderPaid e) {
      _hud.ShowOrderPaid(e.AmountCents, e.Late);
      _floor.ShowAtDock(e.Game.Frames.Predicted, _text.Format("popup.paid", _text.Euros(e.AmountCents)), e.Late ? Look.Warn : Look.Good);
    }

    void OnOrderCancelled(EventOrderCancelled e) {
      var f = e.Game.Frames.Predicted;
      if (f.TryGet<Order>(e.Order, out var order)) {
        _hud.ShowOrderCancelled(f, order);
      }
      _floor.ShowAtDock(f, _text["popup.cancelled"], Look.Bad);
    }
  }
}
