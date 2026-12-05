namespace BottleneckShift.View {
  using System.Collections.Generic;
  using Photon.Deterministic;
  using Quantum;
  using UnityEngine;
  using UnityEngine.InputSystem;

  public sealed class LocalPlayerSeats {
    public const int MaxSeats = 4;
    const float StartLockSeconds = 1f;

    readonly Seat[] _bySlot = new Seat[MaxSeats];
    readonly List<(SeatKind Kind, InputDevice Device)> _candidates = new List<(SeatKind, InputDevice)>();
    ShiftPhase _phase;
    float _startLockedUntil;

    public Seat this[int slot] => _bySlot[slot];

    public void Update(QuantumGame game, ShiftPhase phase) {
      if (phase != _phase) {
        _phase = phase;
        _startLockedUntil = Time.unscaledTime + StartLockSeconds;
      }
      CollectCandidates();
      foreach (var (kind, device) in _candidates) {
        if (!IsSeated(kind, device) && SeatControls.AnyButtonPressedThisFrame(kind, device)) {
          Claim(game, phase, kind, device);
        }
      }
      foreach (var seat in _bySlot) {
        if (seat == null || seat.IsDeviceLost) {
          continue;
        }
        if (IsStartLocked && SeatControls.IsHeld(seat, SeatAction.Start)) {
          seat.ButtonsArmed = false;
        } else if (!seat.ButtonsArmed && !SeatControls.AnyButtonHeld(seat)) {
          seat.ButtonsArmed = true;
        }
      }
    }

    bool IsStartLocked => Time.unscaledTime < _startLockedUntil;

    public bool AnyCarryOrUsePressed() {
      foreach (var seat in _bySlot) {
        if (seat != null && !seat.IsDeviceLost && (SeatControls.WasPressed(seat, SeatAction.Carry) || SeatControls.WasPressed(seat, SeatAction.Use))) {
          return true;
        }
      }
      return false;
    }

    public void PollInput(CallbackPollInput callback) {
      var seat = callback.PlayerSlot < MaxSeats ? _bySlot[callback.PlayerSlot] : null;
      var input = seat == null ? default : SeatControls.Read(seat);
      if (IsStartLocked) {
        input.Start = false;
      }
      callback.SetInput(input, DeterministicInputFlags.Repeatable);
    }

    public void OnAddFailed(int slot, string message) {
      Debug.LogWarning($"Local player slot {slot} could not join: {message}");
      if (slot < MaxSeats) {
        _bySlot[slot] = null;
      }
    }

    public static bool TryGetPlayer(QuantumGame game, int slot, out PlayerRef player) {
      player = default;
      return game?.Session != null && game.Session.TryGetLocalPlayer(slot, out player);
    }

    void Claim(QuantumGame game, ShiftPhase phase, SeatKind kind, InputDevice device) {
      foreach (var seat in _bySlot) {
        if (seat != null && seat.IsDeviceLost) {
          seat.TakeOver(kind, device);
          return;
        }
      }
      if (phase != ShiftPhase.Lobby) {
        return;
      }
      for (int slot = 0; slot < MaxSeats; slot++) {
        if (_bySlot[slot] == null && !game.Session.IsPlayerSlotLocal(slot)) {
          _bySlot[slot] = new Seat(slot, kind, device);
          game.AddPlayer(slot, new RuntimePlayer());
          return;
        }
      }
    }

    bool IsSeated(SeatKind kind, InputDevice device) {
      foreach (var seat in _bySlot) {
        if (seat != null && seat.Uses(kind, device)) {
          return true;
        }
      }
      return false;
    }

    void CollectCandidates() {
      _candidates.Clear();
      foreach (var device in InputSystem.devices) {
        switch (device) {
          case Gamepad:
            _candidates.Add((SeatKind.Gamepad, device));
            break;
          case Keyboard:
            _candidates.Add((SeatKind.KeyboardLeft, device));
            _candidates.Add((SeatKind.KeyboardRight, device));
            break;
        }
      }
    }
  }
}
