namespace Quantum {
  using Photon.Deterministic;

  public static unsafe class FloorBuilder {
    public static void BuildLobby(Frame f) {
      ClearFloor(f);
      ResetGlobals(f);

      var shift = ShiftAssets.Shift(f);
      var floor = ShiftAssets.Floor(f);
      BuildEdges(f, floor);
      BuildStations(f, shift, floor);
      OrderBook.CreateSchedule(f, shift);
      WorkerRoster.AddWorkersForJoinedPlayers(f);
      OrderBook.ScaleToWorkerCount(f, WorkerRoster.Count(f));
    }

    static void ClearFloor(Frame f) {
      foreach (var pair in f.GetComponentIterator<Worker>()) f.Destroy(pair.Entity);
      foreach (var pair in f.GetComponentIterator<Tote>()) f.Destroy(pair.Entity);
      foreach (var pair in f.GetComponentIterator<Station>()) f.Destroy(pair.Entity);
      foreach (var pair in f.GetComponentIterator<Order>()) f.Destroy(pair.Entity);
      foreach (var pair in f.GetComponentIterator<FloorEdge>()) f.Destroy(pair.Entity);
    }

    static void ResetGlobals(Frame f) {
      var shift = ShiftAssets.Shift(f);
      var g = f.Global;
      g->Phase = ShiftPhase.Lobby;
      g->ClockTicks = 0;
      g->ShiftLengthTicks = ShiftAssets.ToTicks(f, shift.ShiftLengthSeconds);
      g->WorkersAtStart = 0;
      g->Money = default;
      g->Tally = default;
      for (int i = 0; i < Constants.MaxPartTypes; i++) {
        g->DockSurplus[i] = 0;
      }
      g->ProfitTargetCents = shift.ProfitTargetCents;
      g->ProfitTargetReached = false;
      g->Bottleneck = default;
    }

    static void BuildEdges(Frame f, FloorConfig floor) {
      var half = floor.Size / 2;
      var t = floor.EdgeThickness;
      var halfT = t / 2;
      CreateEdge(f, new FPVector2(0, half.Y + halfT), new FPVector2(half.X + t, halfT));
      CreateEdge(f, new FPVector2(0, -half.Y - halfT), new FPVector2(half.X + t, halfT));
      CreateEdge(f, new FPVector2(-half.X - halfT, 0), new FPVector2(halfT, half.Y + t));
      CreateEdge(f, new FPVector2(half.X + halfT, 0), new FPVector2(halfT, half.Y + t));
    }

    static void CreateEdge(Frame f, FPVector2 center, FPVector2 halfSize) {
      var e = f.Create();
      f.Add(e, Transform2D.Create(center));
      f.Add(e, PhysicsCollider2D.Create(f, Shape2D.CreateBox(halfSize)));
      f.Add(e, new FloorEdge());
    }

    static void BuildStations(Frame f, ShiftConfig shift, FloorConfig floor) {
      var machineIndex = 0;
      var slowestProcessTicks = -1;
      for (int i = 0; i < floor.Stations.Length; i++) {
        var spec = floor.Stations[i];
        var halfSize = spec.Size / 2;
        var e = f.Create();
        f.Add(e, Transform2D.Create(spec.Position));
        f.Add(e, PhysicsCollider2D.Create(f, Shape2D.CreateBox(halfSize)));
        f.Add(e, new Station { Kind = spec.Kind, SpecIndex = i, HalfSize = halfSize, Front = spec.Front });
        if (spec.View.IsValid) {
          f.Add(e, new View { Current = spec.View });
        }

        switch (spec.Kind) {
          case StationKind.Rack:
            f.Add(e, new Rack { PartType = spec.PartType });
            break;
          case StationKind.Dock:
            f.Add(e, new Dock());
            break;
          case StationKind.Machine:
            var machine = new Machine {
              MachineIndex = machineIndex,
              ProcessTimeTicks = ShiftAssets.ToTicks(f, spec.ProcessSeconds),
              SetupTimeTicks = ShiftAssets.ToTicks(f, spec.SetupSeconds),
              SetUpFor = machineIndex < shift.InitialSetUpFor.Length ? shift.InitialSetUpFor[machineIndex] : 0,
              SetupTowards = -1,
              SetupAdvancedOnTick = -1,
            };
            f.Add(e, machine);
            if (machine.ProcessTimeTicks > slowestProcessTicks) {
              slowestProcessTicks = machine.ProcessTimeTicks;
              f.Global->Bottleneck = e;
            }
            machineIndex++;
            break;
        }
      }
    }
  }
}
