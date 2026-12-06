namespace Quantum {
  public unsafe class ToteFollowSystem : SystemMainThreadFilter<ToteFollowSystem.Filter> {
    public struct Filter {
      public EntityRef Entity;
      public Tote* Tote;
      public Transform2D* Transform;
    }

    public override void Update(Frame f, ref Filter filter) {
      var holder = filter.Tote->Holder;
      switch (filter.Tote->Place) {
        case TotePlace.Carried:
          var worker = f.Unsafe.GetPointer<Worker>(holder);
          var carryOffset = ShiftAssets.Worker(f).CarryOffset;
          filter.Transform->Position = f.Get<Transform2D>(holder).Position + worker->Facing * carryOffset;
          break;
        case TotePlace.OnMachine:
        case TotePlace.OnShelf:
          filter.Transform->Position = f.Get<Transform2D>(holder).Position;
          break;
      }
    }
  }
}
