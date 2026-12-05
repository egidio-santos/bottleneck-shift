namespace Quantum {
  using Photon.Deterministic;

  public static unsafe class InteractionTargeting {
    public static EntityRef Find(Frame f, FPVector2 position, FPVector2 facing) {
      var config = ShiftAssets.Worker(f);
      var toteHalfSize = ToteRules.HalfSize(ShiftAssets.Floor(f));
      var best = EntityRef.None;
      var bestDistance = FP.UseableMax;

      foreach (var pair in f.Unsafe.GetComponentBlockIterator<Station>()) {
        var center = f.Get<Transform2D>(pair.Entity).Position;
        Consider(pair.Entity, center, pair.Component->HalfSize, position, facing, config, ref best, ref bestDistance);
      }
      foreach (var pair in f.Unsafe.GetComponentBlockIterator<Tote>()) {
        if (pair.Component->Place != TotePlace.Floor) {
          continue;
        }
        var center = f.Get<Transform2D>(pair.Entity).Position;
        Consider(pair.Entity, center, toteHalfSize, position, facing, config, ref best, ref bestDistance);
      }

      return best;
    }

    static void Consider(EntityRef entity, FPVector2 center, FPVector2 halfSize, FPVector2 position, FPVector2 facing,
      WorkerConfig config, ref EntityRef best, ref FP bestDistance) {
      var nearest = FPVector2.Clamp(position, center - halfSize, center + halfSize);
      var toNearest = nearest - position;
      var distance = toNearest.Magnitude;
      if (distance > config.Reach || distance >= bestDistance) {
        return;
      }
      var isFaced = distance <= FP.EN2 || FPVector2.Dot(toNearest / distance, facing) >= config.FacingConeCos;
      if (isFaced) {
        best = entity;
        bestDistance = distance;
      }
    }
  }
}
