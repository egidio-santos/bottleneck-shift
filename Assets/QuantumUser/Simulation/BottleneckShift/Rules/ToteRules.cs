namespace Quantum {
  using Photon.Deterministic;

  public static unsafe class ToteRules {
    public static EntityRef CreateCarried(Frame f, EntityRef worker, int partType) {
      var floor = ShiftAssets.Floor(f);
      var shift = ShiftAssets.Shift(f);
      var e = f.Create();
      f.Add(e, Transform2D.Create(f.Get<Transform2D>(worker).Position));
      var collider = PhysicsCollider2D.Create(f, Shape2D.CreateBox(HalfSize(floor)));
      collider.Enabled = false;
      f.Add(e, collider);
      f.Add(e, new Tote { PartType = partType, Place = TotePlace.Carried, Holder = worker });
      if (shift.ToteView.IsValid) {
        f.Add(e, new View { Current = shift.ToteView });
      }
      return e;
    }

    public static FPVector2 HalfSize(FloorConfig floor) => new FPVector2(floor.ToteSize / 2, floor.ToteSize / 2);

    public static int[] Route(ShiftConfig shift, int partType) => shift.PartTypes[partType].Route;

    public static bool IsFinished(ShiftConfig shift, Tote* tote) {
      return tote->RouteStepsDone >= Route(shift, tote->PartType).Length;
    }

    public static bool IsAtStepOf(ShiftConfig shift, Tote* tote, int machineIndex) {
      var route = Route(shift, tote->PartType);
      return tote->RouteStepsDone < route.Length && route[tote->RouteStepsDone] == machineIndex;
    }

    public static void LoadOnMachine(Frame f, EntityRef tote, EntityRef machineEntity) {
      var machine = f.Unsafe.GetPointer<Machine>(machineEntity);
      machine->Tote = tote;
      machine->Blocked = false;
      Place(f, tote, TotePlace.OnMachine, machineEntity);
    }

    public static void SetOnShelf(Frame f, EntityRef tote, EntityRef shelfEntity) {
      f.Unsafe.GetPointer<Shelf>(shelfEntity)->Tote = tote;
      Place(f, tote, TotePlace.OnShelf, shelfEntity);
    }

    public static void Ship(Frame f, EntityRef toteEntity) {
      var tote = f.Unsafe.GetPointer<Tote>(toteEntity);
      var partType = tote->PartType;
      var partCount = tote->PartCount;
      f.Destroy(toteEntity);
      OrderBook.Ship(f, partType, partCount);
    }

    public static void Place(Frame f, EntityRef tote, TotePlace place, EntityRef holder) {
      var t = f.Unsafe.GetPointer<Tote>(tote);
      t->Place = place;
      t->Holder = place == TotePlace.Floor ? EntityRef.None : holder;
      f.Unsafe.GetPointer<PhysicsCollider2D>(tote)->Enabled = place == TotePlace.Floor;
    }
  }
}
