namespace BottleneckShift.View {
  using UnityEngine;

  public static class ThrowArc {
    const float PeakPerMetre = 0.3f;
    const float LowestPeak = 0.35f;
    const float HighestPeak = 1.4f;

    public static float Peak(float distance) => Mathf.Clamp(distance * PeakPerMetre, LowestPeak, HighestPeak);

    public static Vector3 Point(Vector3 from, Vector3 to, float progress) {
      var flat = new Vector2(to.x - from.x, to.z - from.z).magnitude;
      return Vector3.Lerp(from, to, progress) + Vector3.up * (4f * Peak(flat) * progress * (1f - progress));
    }

    public static float Progress(Vector2 from, Vector2 to, Vector2 at) {
      var path = to - from;
      var length = path.sqrMagnitude;
      return length > 1e-6f ? Mathf.Clamp01(Vector2.Dot(at - from, path) / length) : 1f;
    }
  }
}
