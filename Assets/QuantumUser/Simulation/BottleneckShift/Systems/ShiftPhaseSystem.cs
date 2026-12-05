namespace Quantum {
  public unsafe class ShiftPhaseSystem : SystemMainThread, ISignalOnPlayerAdded, ISignalOnPlayerRemoved {
    public override void OnInit(Frame f) {
      FloorBuilder.BuildLobby(f);
    }

    public override void Update(Frame f) {
      switch (f.Global->Phase) {
        case ShiftPhase.Lobby:
          if (AnyJoinedPlayerPressedStart(f) && WorkerRoster.Count(f) > 0) {
            StartShift(f);
          }
          break;
        case ShiftPhase.Ended:
          if (AnyJoinedPlayerPressedStart(f)) {
            FloorBuilder.BuildLobby(f);
            f.Events.ShiftPhaseChanged(ShiftPhase.Lobby);
          }
          break;
      }
    }

    public void OnPlayerAdded(Frame f, PlayerRef player, bool firstTime) {
      WorkerRoster.MarkJoined(f, player, true);
      if (f.Global->Phase == ShiftPhase.Lobby && WorkerRoster.Find(f, player) == EntityRef.None) {
        WorkerRoster.AddWorker(f, player);
        OrderBook.ScaleToWorkerCount(f, WorkerRoster.Count(f));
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
        OrderBook.ScaleToWorkerCount(f, WorkerRoster.Count(f));
      }
    }

    static void StartShift(Frame f) {
      var workers = WorkerRoster.Count(f);
      f.Global->WorkersAtStart = workers;
      OrderBook.ScaleToWorkerCount(f, workers);
      f.Global->Phase = ShiftPhase.Running;
      f.Events.ShiftPhaseChanged(ShiftPhase.Running);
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
