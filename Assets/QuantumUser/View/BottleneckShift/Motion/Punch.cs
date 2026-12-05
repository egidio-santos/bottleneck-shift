namespace BottleneckShift.View {
  using UnityEngine;

  public struct Punch {
    const float Stiffness = 260f;
    const float Damping = 14f;
    const float RestEpsilon = 0.0005f;

    float _offset;
    float _velocity;

    public float Value => _offset;

    public bool IsResting => Mathf.Abs(_offset) < RestEpsilon && Mathf.Abs(_velocity) < RestEpsilon;

    public void Kick(float velocity) {
      _velocity += velocity;
    }

    public float Update(float deltaTime) {
      if (IsResting) {
        _offset = 0f;
        _velocity = 0f;
        return 0f;
      }
      var step = Mathf.Min(deltaTime, 1f / 30f);
      _velocity += (-Stiffness * _offset - Damping * _velocity) * step;
      _offset += _velocity * step;
      return _offset;
    }
  }
}
