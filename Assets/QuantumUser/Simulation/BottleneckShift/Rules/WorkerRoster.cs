namespace Quantum {
  using Photon.Deterministic;

  public static unsafe class WorkerRoster {
    public static bool IsJoined(Frame f, PlayerRef player) {
      return (f.Global->JoinedPlayers & (1 << (int)player)) != 0;
    }

    public static void MarkJoined(Frame f, PlayerRef player, bool joined) {
      var bit = 1 << (int)player;
      f.Global->JoinedPlayers = joined ? f.Global->JoinedPlayers | bit : f.Global->JoinedPlayers & ~bit;
    }

    public static int Count(Frame f) => f.ComponentCount<Worker>();

    public static EntityRef Find(Frame f, PlayerRef player) {
      foreach (var pair in f.GetComponentIterator<Worker>()) {
        if (pair.Component.Player == player) {
          return pair.Entity;
        }
      }
      return EntityRef.None;
    }

    public static void AddWorkersForJoinedPlayers(Frame f) {
      for (int p = 0; p < f.PlayerCount; p++) {
        if (IsJoined(f, p) && Find(f, p) == EntityRef.None) {
          AddWorker(f, p);
        }
      }
    }

    public static EntityRef AddWorker(Frame f, PlayerRef player) {
      var config = ShiftAssets.Worker(f);
      var floor = ShiftAssets.Floor(f);
      var position = StartPoint(floor, (int)player);

      var e = f.Create();
      f.Add(e, Transform2D.Create(position));
      f.Add(e, PhysicsCollider2D.Create(f, Shape2D.CreateCircle(config.Radius)));
      var body = PhysicsBody2D.CreateDynamic(config.Mass);
      body.GravityScale = 0;
      body.FreezeRotation = true;
      body.IsKinematic = true;
      f.Add(e, body);
      f.Add(e, new Worker { Player = player, Facing = FPVector2.Up });
      if (config.View.IsValid) {
        f.Add(e, new View { Current = config.View });
      }
      return e;
    }

    public static void RemoveWorker(Frame f, EntityRef worker) {
      var tote = f.Get<Worker>(worker).Tote;
      if (f.Exists(tote)) {
        f.Destroy(tote);
      }
      f.Destroy(worker);
    }

    static FPVector2 StartPoint(FloorConfig floor, int playerIndex) {
      if (floor.WorkerStartPoints.Length == 0) {
        return FPVector2.Zero;
      }
      return floor.WorkerStartPoints[playerIndex % floor.WorkerStartPoints.Length];
    }
  }
}
