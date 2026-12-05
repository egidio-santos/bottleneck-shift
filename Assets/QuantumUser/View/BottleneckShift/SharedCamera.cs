namespace BottleneckShift.View {
  using UnityEngine;

  public sealed class SharedCamera {
    const float Pitch = 56f;
    const float FieldOfView = 32f;
    const float ViewportLeft = 0.015f;
    const float ViewportRight = 0.985f;
    const float ViewportBottom = 0.01f;
    const float ViewportTop = 0.67f;
    const int FitIterations = 60;

    readonly Camera _camera;
    readonly Vector3[] _corners = new Vector3[8];
    float _framedAspect;

    public SharedCamera(Camera camera) {
      _camera = camera;
    }

    public void Frame(Vector2 floorSize, float edgeThickness, float topHeight) {
      if (Mathf.Approximately(_framedAspect, _camera.aspect)) {
        return;
      }
      _framedAspect = _camera.aspect;
      var half = floorSize / 2f + Vector2.one * edgeThickness;
      for (int i = 0; i < 8; i++) {
        _corners[i] = new Vector3((i & 1) == 0 ? -half.x : half.x, (i & 4) == 0 ? 0f : topHeight, (i & 2) == 0 ? -half.y : half.y);
      }

      _camera.fieldOfView = FieldOfView;
      _camera.transform.rotation = Quaternion.Euler(Pitch, 0f, 0f);
      var lookAt = Vector3.zero;
      var distance = Mathf.Max(half.x, half.y) * 3f;
      var targetCenterY = (ViewportBottom + ViewportTop) / 2f;
      var targetWidth = ViewportRight - ViewportLeft;
      var targetHeight = ViewportTop - ViewportBottom;
      for (int i = 0; i < FitIterations; i++) {
        _camera.transform.position = lookAt - _camera.transform.forward * distance;
        var min = new Vector2(float.MaxValue, float.MaxValue);
        var max = new Vector2(float.MinValue, float.MinValue);
        foreach (var corner in _corners) {
          var point = (Vector2)_camera.WorldToViewportPoint(corner);
          min = Vector2.Min(min, point);
          max = Vector2.Max(max, point);
        }
        var fill = Mathf.Max((max.x - min.x) / targetWidth, (max.y - min.y) / targetHeight);
        distance *= Mathf.Lerp(1f, fill, 0.5f);
        var centerY = (min.y + max.y) / 2f;
        lookAt.z += (centerY - targetCenterY) * (half.y * 2f) / Mathf.Max(0.01f, max.y - min.y);
      }
    }
  }
}
