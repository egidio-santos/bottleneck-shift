namespace Quantum {
  using Photon.Deterministic;

  public readonly struct ThrowLine {
    public readonly FPVector2 Origin;
    public readonly FPVector2 Direction;
    public readonly FP Length;

    public ThrowLine(FPVector2 origin, FPVector2 direction, FP length) {
      Origin = origin;
      Direction = direction;
      Length = length;
    }

    public FPVector2 PointAt(FP distance) => Origin + Direction * distance;

    public bool HitsBox(FPVector2 center, FPVector2 halfSize, out FP entry) {
      entry = FP._0;
      var far = Length;
      return Slab(Origin.X, Direction.X, center.X - halfSize.X, center.X + halfSize.X, ref entry, ref far) &&
             Slab(Origin.Y, Direction.Y, center.Y - halfSize.Y, center.Y + halfSize.Y, ref entry, ref far);
    }

    public bool HitsCircle(FPVector2 center, FP radius, out FP entry) {
      var along = FPVector2.Dot(center - Origin, Direction);
      var closest = PointAt(FPMath.Clamp(along, FP._0, Length));
      var gap = (center - closest).Magnitude;
      entry = FPMath.Max(FP._0, along - radius);
      return gap <= radius && entry <= Length;
    }

    public FP DistanceToEdge(FPVector2 floorHalfSize) {
      return FPMath.Min(Length, FPMath.Min(ToEdge(Origin.X, Direction.X, floorHalfSize.X), ToEdge(Origin.Y, Direction.Y, floorHalfSize.Y)));
    }

    static FP ToEdge(FP origin, FP direction, FP half) {
      if (FPMath.Abs(direction) < FP.EN4) {
        return FP.UseableMax;
      }
      var edge = direction > 0 ? half : -half;
      return FPMath.Max(FP._0, (edge - origin) / direction);
    }

    static bool Slab(FP origin, FP direction, FP min, FP max, ref FP near, ref FP far) {
      if (FPMath.Abs(direction) < FP.EN4) {
        return origin >= min && origin <= max;
      }
      var a = (min - origin) / direction;
      var b = (max - origin) / direction;
      near = FPMath.Max(near, FPMath.Min(a, b));
      far = FPMath.Min(far, FPMath.Max(a, b));
      return near <= far;
    }
  }
}
