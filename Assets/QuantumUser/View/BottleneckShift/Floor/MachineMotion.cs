namespace BottleneckShift.View {
  using UnityEngine;

  public sealed class MachineMotion {
    const float SpinDegreesPerSecond = 900f;
    const float SpinUpPerSecond = 2.5f;
    const float ShakeMetres = 0.007f;
    const int PuffCount = 3;
    const float PuffSeconds = 1.2f;

    readonly Transform _group;
    readonly Transform _spinner;
    readonly Quaternion _spinnerBase;
    readonly Vector3 _spinnerHome;
    readonly bool _spinnerBobs;
    readonly Renderer _door;
    readonly Transform[] _puffs;
    readonly Vector3 _puffOrigin;
    float _speed;
    float _angle;

    public MachineMotion(Transform group, string name, Vector2 size, float height) {
      _group = group;
      switch (name) {
        case "Saw":
          Shapes.Box(group, "Hood", new Vector3(-size.x / 2f + 0.3f, height + 0.16f, size.y / 4f), new Vector3(0.5f, 0.3f, 0.12f), Look.MachineTrim);
          _spinner = Shapes.Primitive(PrimitiveType.Cylinder, group, "Blade", new Vector3(-size.x / 2f + 0.3f, height + 0.18f, size.y / 4f - 0.08f),
            new Vector3(0.42f, 0.012f, 0.42f), Look.Blade).transform;
          Shapes.Box(_spinner, "Tooth", new Vector3(0.45f, 0f, 0f), new Vector3(0.12f, 1.5f, 0.12f), Look.MachineTrim);
          _spinnerBase = Quaternion.Euler(90f, 0f, 0f);
          break;
        case "Mill":
          Shapes.Box(group, "Column", new Vector3(-size.x / 2f + 0.18f, height + 0.35f, size.y / 4f), new Vector3(0.22f, 0.7f, 0.22f), Look.MachineTrim);
          Shapes.Box(group, "Head", new Vector3(-size.x / 2f + 0.34f, height + 0.66f, size.y / 4f), new Vector3(0.42f, 0.16f, 0.22f), Look.MachineTrim);
          _spinner = Shapes.Primitive(PrimitiveType.Cylinder, group, "Spindle", new Vector3(-size.x / 2f + 0.46f, height + 0.46f, size.y / 4f),
            new Vector3(0.12f, 0.12f, 0.12f), Look.Blade).transform;
          Shapes.Box(_spinner, "Flute", new Vector3(0.4f, 0f, 0f), new Vector3(0.4f, 1.6f, 0.3f), Look.MachineTrim);
          _spinnerBase = Quaternion.identity;
          _spinnerBobs = true;
          break;
        case "Oven":
          _door = Shapes.Box(group, "Door", new Vector3(0f, height * 0.45f, -size.y / 2f - 0.02f), new Vector3(size.x * 0.5f, height * 0.55f, 0.04f),
            Look.OvenDoor);
          Shapes.Box(group, "Chimney", new Vector3(size.x / 2f - 0.3f, height + 0.25f, size.y / 2f - 0.3f), new Vector3(0.22f, 0.5f, 0.22f), Look.MachineTrim);
          _puffOrigin = new Vector3(size.x / 2f - 0.3f, height + 0.55f, size.y / 2f - 0.3f);
          _puffs = new Transform[PuffCount];
          for (int i = 0; i < PuffCount; i++) {
            _puffs[i] = Shapes.Box(group, "Puff", _puffOrigin, Vector3.one * 0.15f, Look.Puff).transform;
            _puffs[i].gameObject.SetActive(false);
          }
          break;
        default:
          _spinner = Shapes.Box(group, "Spinner", new Vector3(-size.x / 2f + 0.3f, height + 0.15f, size.y / 4f), new Vector3(0.3f, 0.1f, 0.06f),
            Look.MachineTrim).transform;
          _spinnerBase = Quaternion.identity;
          break;
      }
      if (_spinner != null) {
        _spinnerHome = _spinner.localPosition;
        _spinner.localRotation = _spinnerBase;
      }
    }

    public void Update(bool running, bool settingUp, float deltaTime, float time) {
      _speed = Mathf.MoveTowards(_speed, running ? 1f : 0f, SpinUpPerSecond * deltaTime);
      if (_spinner != null && _speed > 0f) {
        _angle = Mathf.Repeat(_angle + SpinDegreesPerSecond * _speed * deltaTime, 360f);
        _spinner.localRotation = _spinnerBase * Quaternion.Euler(0f, _angle, 0f);
        if (_spinnerBobs) {
          _spinner.localPosition = _spinnerHome + Vector3.down * (0.06f * _speed * (0.6f + 0.4f * Mathf.Sin(time * 3f)));
        }
      }
      if (_door != null) {
        var glow = _speed * (0.75f + 0.25f * Mathf.Sin(time * 4f));
        Shapes.Paint(_door, Color.Lerp(Look.OvenDoor, Look.OvenGlow, glow));
      }
      if (_puffs != null) {
        for (int i = 0; i < _puffs.Length; i++) {
          var age = Mathf.Repeat(time / PuffSeconds + i / (float)_puffs.Length, 1f);
          var show = _speed > 0.5f;
          if (_puffs[i].gameObject.activeSelf != show) {
            _puffs[i].gameObject.SetActive(show);
          }
          if (show) {
            _puffs[i].localPosition = _puffOrigin + new Vector3(0.1f * age, age * 0.7f, 0f);
            _puffs[i].localScale = Vector3.one * Mathf.Lerp(0.12f, 0.3f, age) * (1f - age * age);
          }
        }
      }
      var shake = running ? ShakeMetres : settingUp ? ShakeMetres * 0.5f : 0f;
      _group.localPosition = shake > 0f ? new Vector3(Mathf.Sin(time * 53f) * shake, 0f, Mathf.Cos(time * 47f) * shake) : Vector3.zero;
    }
  }
}
