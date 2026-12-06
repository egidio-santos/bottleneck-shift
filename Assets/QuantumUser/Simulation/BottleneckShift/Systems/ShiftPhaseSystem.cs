namespace Quantum {
  using Photon.Deterministic;

  public unsafe class ShiftPhaseSystem : SystemMainThread, ISignalOnPlayerAdded, ISignalOnPlayerRemoved {
    public override void OnInit(Frame f) {
      FloorBuilder.BuildLobby(f);
    }

    public override void Update(Frame f) {
      if (f.Global->Phase != ShiftPhase.Lobby) {
        if (AnyJoinedPlayerSent<CommandRestartShift>(f)) {
          FloorBuilder.BuildLobby(f);
          StartShift(f);
          return;
        }
        if (AnyJoinedPlayerSent<CommandBackToLobby>(f)) {
          ReturnToLobby(f);
          return;
        }
      }
      switch (f.Global->Phase) {
        case ShiftPhase.Lobby:
          if (AnyJoinedPlayerPressedStart(f) && WorkerRoster.Count(f) > 0) {
            StartShift(f);
          }
          break;
        case ShiftPhase.Ended:
          if (AnyJoinedPlayerPressedStart(f)) {
            ReturnToLobby(f);
          }
          break;
      }
    }

    public void OnPlayerAdded(Frame f, PlayerRef player, bool firstTime) {
      WorkerRoster.MarkJoined(f, player, true);
      if (f.Global->Phase == ShiftPhase.Lobby && WorkerRoster.Find(f, player) == EntityRef.None) {
        WorkerRoster.AddWorker(f, player);
        WorkerCountScaling.Apply(f, WorkerRoster.Count(f));
      }
    }

    public void OnPlayerRemoved(Frame f, PlayerRef player) {
      WorkerRoster.MarkJoined(f, player, false);
      if (f.Global->Phase != ShiftPhase.Lobby) {
        return;
      }
      var worker = WorkerRoster.Find(f, player);
      if (worker != EntityRef.None) {
        WorkerRoster.RemoveWorker(f, worker);
        WorkerCountScaling.Apply(f, WorkerRoster.Count(f));
      }
    }

    static void StartShift(Frame f) {
      var workers = WorkerRoster.Count(f);
      f.Global->WorkersAtStart = workers;
      WorkerCountScaling.Apply(f, workers);
      f.Global->Phase = ShiftPhase.Running;
      f.Events.ShiftPhaseChanged(ShiftPhase.Running);
    }

    static void ReturnToLobby(Frame f) {
      FloorBuilder.BuildLobby(f);
      f.Events.ShiftPhaseChanged(ShiftPhase.Lobby);
    }

    static bool AnyJoinedPlayerSent<T>(Frame f) where T : DeterministicCommand {
      for (int p = 0; p < f.PlayerCount; p++) {
        if (!WorkerRoster.IsJoined(f, p)) {
          continue;
        }
        for (int i = 0; i < f.GetPlayerCommandCount(p); i++) {
          if (f.GetPlayerCommand(p, i) is T) {
            return true;
          }
        }
      }
      return false;
    }

    static bool AnyJoinedPlayerPressedStart(Frame f) {
      for (int p = 0; p < f.PlayerCount; p++) {
        if (WorkerRoster.IsJoined(f, p) && f.GetPlayerInput(p)->Start.WasPressed) {
          return true;
        }
      }
      return false;
    }
  }
}
