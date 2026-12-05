namespace Quantum {
  using Photon.Deterministic;

  public static unsafe class InteractionTargeting {
    struct Pick {
      public EntityRef Entity;
      public FP Distance;
    }

    public static EntityRef Find(Frame f, FPVector2 position, FPVector2 facing) {
      var config = ShiftAssets.Worker(f);
      var toteHalfSize = ToteRules.HalfSize(ShiftAssets.Floor(f));
      var faced = new Pick { Distance = FP.UseableMax };
      var any = new Pick { Distance = FP.UseableMax };

      foreach (var pair in f.Unsafe.GetComponentBlockIterator<Station>()) {
        var center = f.Get<Transform2D>(pair.Entity).Position;
        Consider(pair.Entity, center, pair.Component->HalfSize, position, facing, config, ref faced, ref any);
      }
      foreach (var pair in f.Unsafe.GetComponentBlockIterator<Tote>()) {
        if (pair.Component->Place != TotePlace.Floor) {
          continue;
        }
        var center = f.Get<Transform2D>(pair.Entity).Position;
        Consider(pair.Entity, center, toteHalfSize, position, facing, config, ref faced, ref any);
      }

      return faced.Entity != EntityRef.None ? faced.Entity : any.Entity;
    }

    static void Consider(EntityRef entity, FPVector2 center, FPVector2 halfSize, FPVector2 position, FPVector2 facing,
      WorkerConfig config, ref Pick faced, ref Pick any) {
      var nearest = FPVector2.Clamp(position, center - halfSize, center + halfSize);
      var toNearest = nearest - position;
      var distance = toNearest.Magnitude;
      if (distance > config.Reach) {
        return;
      }
      if (distance < any.Distance) {
        any = new Pick { Entity = entity, Distance = distance };
      }
      var isFaced = distance <= FP.EN2 || FPVector2.Dot(toNearest / distance, facing) >= config.FacingConeCos;
      if (isFaced && distance < faced.Distance) {
        faced = new Pick { Entity = entity, Distance = distance };
      }
    }
  }
}
