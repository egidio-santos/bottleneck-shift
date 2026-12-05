namespace BottleneckShift.View {
  using System.Collections.Generic;
  using UnityEngine;

  public sealed class BreakBursts {
    const int ShellFragments = 8;
    const float Gravity = 14f;
    const float LifeSeconds = 1.6f;
    const float ShrinkSeconds = 0.4f;
    const float Bounce = 0.35f;
    const float Friction = 0.6f;
    const float RestHeight = 0.03f;
    const float FlashSeconds = 0.35f;
    const float FlashDiameter = 1.8f;

    sealed class Fragment {
      public Transform Body;
      public Vector3 Size;
      public Vector3 Velocity;
      public Vector3 Spin;
      public float Born;
    }

    sealed class Flash {
      public Transform Body;
      public float Born;
    }

    readonly Transform _root;
    readonly List<Fragment> _fragments = new List<Fragment>();
    readonly List<Flash> _flashes = new List<Flash>();
    readonly System.Random _random = new System.Random(5);

    public BreakBursts(Transform parent) {
      _root = Shapes.Group(parent, "Break bursts");
    }

    public void Burst(Vector3 at, Color toteColor, int partCount, float time) {
      for (int i = 0; i < ShellFragments; i++) {
        Add(at, new Vector3(0.2f, 0.05f, 0.15f), toteColor, time);
      }
      for (int i = 0; i < partCount; i++) {
        Add(at, Vector3.one * 0.12f, Look.SawnSteel, time);
      }
      var flash = Shapes.Primitive(PrimitiveType.Cylinder, _root, "Impact", new Vector3(at.x, at.y + 0.015f, at.z), Vector3.zero, Look.Bad).transform;
      _flashes.Add(new Flash { Body = flash, Born = time });
    }

    void Add(Vector3 at, Vector3 size, Color color, float time) {
      var angle = Between(0f, Mathf.PI * 2f);
      var outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * Between(1.5f, 3.6f);
      var body = Shapes.Box(_root, "Fragment", at + Vector3.up * 0.2f, size, color).transform;
      _fragments.Add(new Fragment {
        Body = body,
        Size = size,
        Velocity = outward + Vector3.up * Between(2.5f, 4.8f),
        Spin = new Vector3(Between(-720f, 720f), Between(-720f, 720f), Between(-720f, 720f)),
        Born = time,
      });
    }

    float Between(float min, float max) => min + (float)_random.NextDouble() * (max - min);

    public void Update(float time, float deltaTime) {
      for (int i = _fragments.Count - 1; i >= 0; i--) {
        var fragment = _fragments[i];
        var age = time - fragment.Born;
        if (age >= LifeSeconds) {
          Object.Destroy(fragment.Body.gameObject);
          _fragments.RemoveAt(i);
          continue;
        }
        Move(fragment, deltaTime);
        var left = LifeSeconds - age;
        fragment.Body.localScale = left < ShrinkSeconds ? fragment.Size * (left / ShrinkSeconds) : fragment.Size;
      }
      for (int i = _flashes.Count - 1; i >= 0; i--) {
        var flash = _flashes[i];
        var age = (time - flash.Born) / FlashSeconds;
        if (age >= 1f) {
          Object.Destroy(flash.Body.gameObject);
          _flashes.RemoveAt(i);
          continue;
        }
        var diameter = FlashDiameter * Mathf.Sin(age * Mathf.PI) * Mathf.Sqrt(age);
        flash.Body.localScale = new Vector3(diameter, 0.005f, diameter);
      }
    }

    static void Move(Fragment fragment, float deltaTime) {
      fragment.Velocity.y -= Gravity * deltaTime;
      var position = fragment.Body.position + fragment.Velocity * deltaTime;
      if (position.y < RestHeight) {
        position.y = RestHeight;
        fragment.Velocity = new Vector3(fragment.Velocity.x * Friction, -fragment.Velocity.y * Bounce, fragment.Velocity.z * Friction);
        fragment.Spin *= Friction;
      }
      fragment.Body.position = position;
      fragment.Body.Rotate(fragment.Spin * deltaTime, Space.Self);
    }
  }
}
