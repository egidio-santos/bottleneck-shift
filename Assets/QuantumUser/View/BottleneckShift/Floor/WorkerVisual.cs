namespace BottleneckShift.View {
  using UnityEngine;

  public sealed class WorkerVisual {
    const float TurnDegreesPerSecond = 900f;
    const float DashLookSeconds = 0.3f;
    const float BodyDiameter = 0.7f;
    const float StrideMetres = 0.55f;
    const float BobMetres = 0.07f;
    const float LeanDegrees = 9f;
    const float SpeedForFullStride = 3.5f;
    const float ShakeSeconds = 0.4f;
    const float ArmSeconds = 0.12f;
    const float ThrowSwingSeconds = 0.25f;
    const float WindUpDegrees = -160f;
    const float FollowThroughDegrees = -40f;

    readonly Transform _root;
    readonly Transform _body;
    readonly Transform _streaks;
    readonly Transform _leftArm;
    readonly Transform _rightArm;
    public readonly TargetFrame TargetFrame;
    float _dashLookUntil;
    bool _placed;
    Vector2 _lastPosition;
    float _speed;
    float _stride;
    float _arms;
    float _shakeUntil;
    float _threwAt = float.NegativeInfinity;
    Punch _punch;

    public Vector3 Position => _root.position;

    public WorkerVisual(Transform parent, Color color) {
      _root = Shapes.Group(parent, "Worker");
      Shapes.Primitive(PrimitiveType.Cylinder, _root, "Ring", new Vector3(0f, 0.01f, 0f), new Vector3(0.95f, 0.01f, 0.95f), color);
      _body = Shapes.Group(_root, "Body");
      Shapes.Primitive(PrimitiveType.Capsule, _body, "Capsule", new Vector3(0f, Look.WorkerHeight / 2f, 0f),
        new Vector3(BodyDiameter, Look.WorkerHeight / 2f, BodyDiameter), color);
      Shapes.Box(_body, "Nose", new Vector3(0f, Look.WorkerHeight * 0.72f, BodyDiameter * 0.45f), new Vector3(0.28f, 0.2f, 0.3f), Look.Darker(color, 0.45f));
      Shapes.Box(_body, "Visor", new Vector3(0f, Look.WorkerHeight * 0.85f, BodyDiameter * 0.38f), new Vector3(0.5f, 0.12f, 0.12f), Look.PipOpen);
      _leftArm = Arm(-1f, color);
      _rightArm = Arm(1f, color);
      _streaks = Shapes.Group(_root, "Dash streaks");
      for (int i = 0; i < 3; i++) {
        var x = (i - 1) * 0.28f;
        Shapes.Box(_streaks, "Streak", new Vector3(x, 0.35f + 0.3f * (i % 2), -0.75f - 0.15f * (i % 2)), new Vector3(0.07f, 0.07f, 0.9f), Color.white);
      }
      _streaks.gameObject.SetActive(false);
      TargetFrame = new TargetFrame(parent, color);
    }

    Transform Arm(float side, Color color) {
      var pivot = Shapes.Group(_body, "Arm");
      pivot.localPosition = new Vector3(side * BodyDiameter * 0.52f, Look.WorkerHeight * 0.62f, 0f);
      Shapes.Box(pivot, "Sleeve", new Vector3(0f, -0.2f, 0f), new Vector3(0.13f, 0.42f, 0.13f), Look.Darker(color, 0.8f));
      return pivot;
    }

    public void Refused() {
      _shakeUntil = Time.time + ShakeSeconds;
      _punch.Kick(1.5f);
    }

    public void Bump(float strength) => _punch.Kick(strength);

    public void Threw() {
      _threwAt = Time.time;
      _punch.Kick(2f);
    }

    public void Update(Vector2 position, Vector2 facing, bool dashing, bool carrying, bool aiming, bool settingUp, bool workingParts, float deltaTime) {
      var time = Time.time;
      _root.position = new Vector3(position.x, 0f, position.y);
      var facingRotation = Quaternion.Euler(0f, Look.Yaw(facing), 0f);
      _root.rotation = _placed ? Quaternion.RotateTowards(_root.rotation, facingRotation, TurnDegreesPerSecond * deltaTime) : facingRotation;

      var moved = _placed ? (position - _lastPosition).magnitude : 0f;
      _lastPosition = position;
      _placed = true;
      var instant = deltaTime > 0f ? moved / deltaTime : 0f;
      _speed = Mathf.Lerp(_speed, instant, 1f - Mathf.Exp(-deltaTime * 14f));
      var gait = Mathf.Clamp01(_speed / SpeedForFullStride);
      _stride += moved / StrideMetres * Mathf.PI;

      if (dashing) {
        _dashLookUntil = time + DashLookSeconds;
      }
      var dashLook = time < _dashLookUntil;
      if (_streaks.gameObject.activeSelf != dashLook) {
        _streaks.gameObject.SetActive(dashLook);
      }

      var bob = Mathf.Abs(Mathf.Sin(_stride)) * BobMetres * gait;
      var lean = LeanDegrees * gait;
      var yawWiggle = 0f;
      if (settingUp) {
        bob = Mathf.Abs(Mathf.Sin(time * 14f)) * 0.05f;
        lean = 14f;
      }
      if (workingParts) {
        bob = Mathf.Abs(Mathf.Sin(time * 9f)) * 0.03f;
        lean = 18f + Mathf.Sin(time * 18f) * 4f;
      }
      if (time < _shakeUntil) {
        var age = 1f - (_shakeUntil - time) / ShakeSeconds;
        yawWiggle = Mathf.Sin(age * Mathf.PI * 6f) * 18f * (1f - age);
      }
      var punch = _punch.Update(deltaTime);
      _body.localPosition = new Vector3(0f, bob, 0f);
      if (aiming) {
        lean = -10f;
      }
      _body.localRotation = Quaternion.Euler(dashLook ? 18f : lean, yawWiggle, 0f);
      _body.localScale = dashLook ? new Vector3(0.8f, 0.9f, 1.3f) : new Vector3(1f + punch * 0.1f, 1f - punch * 0.12f, 1f + punch * 0.1f);

      _arms = Mathf.MoveTowards(_arms, carrying ? 1f : 0f, deltaTime / ArmSeconds);
      var swing = Mathf.Sin(_stride) * 25f * gait * (1f - _arms);
      var hammer = settingUp ? Mathf.Sin(time * 14f) * 30f : 0f;
      var push = workingParts ? Mathf.Sin(time * 18f) * 22f : 0f;
      var reach = workingParts ? 1f : _arms;
      var left = Mathf.Lerp(swing, -80f, reach) + hammer + push;
      var right = Mathf.Lerp(-swing, -80f, reach) - hammer + push;
      var sinceThrow = (time - _threwAt) / ThrowSwingSeconds;
      if (aiming) {
        left = right = WindUpDegrees;
      } else if (sinceThrow < 1f) {
        left = right = Mathf.Lerp(WindUpDegrees, FollowThroughDegrees, Mathf.Sqrt(sinceThrow));
      }
      _leftArm.localRotation = Quaternion.Euler(left, 0f, 0f);
      _rightArm.localRotation = Quaternion.Euler(right, 0f, 0f);
    }

    public void Destroy() {
      Object.Destroy(_root.gameObject);
      TargetFrame.Destroy();
    }
  }
}
