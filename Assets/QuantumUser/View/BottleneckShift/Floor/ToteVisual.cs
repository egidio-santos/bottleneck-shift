namespace BottleneckShift.View {
  using Quantum;
  using UnityEngine;
  using UnityEngine.UI;

  public struct ToteChange {
    public int PartsAdded;
    public bool PickedUp;
    public bool SetDown;
    public bool Loaded;
    public bool StepDone;
  }

  public sealed class ToteVisual {
    const int Columns = 3;
    const float Spacing = 0.175f;
    const float HoleSize = 0.05f;
    const float SpinDegreesPerSecond = 420f;
    const float ShadowShrinkPerMetre = 0.35f;

    readonly Transform _root;
    readonly Transform _body;
    readonly Renderer[] _pieces;
    readonly Transform[] _holes;
    readonly Transform _finishedMark;
    readonly GameObject _partIcon;
    readonly Transform _shadow;
    readonly float _size;
    readonly Text _label;
    readonly int _routeLength;
    readonly Color _partColor;
    int _shownCount = -1;
    int _shownStage = -1;
    int _shownDone = -1;
    bool _known;
    int _partCount;
    TotePlace _place;
    int _steps;
    int _labelCount = -1;
    int _labelSteps = -1;
    float _spin;
    Punch _punch;

    public Vector3 Position => _root.position;

    public ToteVisual(Transform parent, UiKit ui, float size, int partType, int routeLength, int toteLimit) {
      _routeLength = routeLength;
      _partColor = Look.PartType(partType);
      _size = size;
      _root = Shapes.Group(parent, "Tote");
      _shadow = Shapes.Primitive(PrimitiveType.Cylinder, parent, "Tote shadow", Vector3.zero, new Vector3(size, 0.005f, size), Look.TargetBacking).transform;
      _shadow.gameObject.SetActive(false);
      _body = Shapes.Group(_root, "Body");
      Shapes.Box(_body, "Shell", new Vector3(0f, Look.ToteHeight / 2f, 0f), new Vector3(size, Look.ToteHeight, size), _partColor);
      Shapes.Box(_body, "Inside", new Vector3(0f, Look.ToteHeight + 0.002f, 0f), new Vector3(size * 0.84f, 0.01f, size * 0.84f), Look.Darker(_partColor, 0.4f));
      _finishedMark = Shapes.Group(_body, "Finished mark");
      Shapes.Box(_finishedMark, "Band", new Vector3(0f, Look.ToteHeight * 0.5f, 0f), new Vector3(size + 0.04f, 0.1f, size + 0.04f), Look.Finished);
      Shapes.Box(_finishedMark, "Pole", new Vector3(size * 0.42f, Look.ToteHeight + 0.18f, size * 0.42f), new Vector3(0.03f, 0.36f, 0.03f), Look.PipDone);
      Shapes.Box(_finishedMark, "Flag", new Vector3(size * 0.42f - 0.09f, Look.ToteHeight + 0.3f, size * 0.42f), new Vector3(0.18f, 0.12f, 0.02f), Look.Finished);
      _finishedMark.gameObject.SetActive(false);
      _partIcon = Shapes.Group(_body, "Part icon").gameObject;
      var tile = Shapes.Box(_partIcon.transform, "Tile", Vector3.zero, Vector3.one, Look.IconTile);
      Meshes.Use(tile, ToteIconMeshes.Tile(partType, size));
      var icon = Shapes.Box(_partIcon.transform, "Icon", Vector3.zero, Vector3.one, _partColor);
      Meshes.Use(icon, ToteIconMeshes.Solid(partType, size));
      _partIcon.SetActive(false);

      _pieces = new Renderer[toteLimit];
      _holes = new Transform[toteLimit];
      var rows = Mathf.CeilToInt(toteLimit / (float)Columns);
      for (int i = 0; i < toteLimit; i++) {
        var column = i % Columns;
        var row = i / Columns;
        var x = (column - (Columns - 1) / 2f) * Spacing;
        var z = ((rows - 1) / 2f - row) * Spacing;
        _pieces[i] = Shapes.Box(_body, "Part", new Vector3(x, Look.ToteHeight, z), Vector3.one * 0.1f, Look.RawSteel);
        _holes[i] = Shapes.Primitive(PrimitiveType.Cylinder, _pieces[i].transform.parent, "Hole", new Vector3(x, Look.ToteHeight, z),
          new Vector3(HoleSize, 0.01f, HoleSize), Look.PipOpen).transform;
        _pieces[i].gameObject.SetActive(false);
        _holes[i].gameObject.SetActive(false);
      }
      _label = ui.Text(ui.ToteLabels, "Tote label", Look.BodyTextSize, TextAnchor.LowerCenter, Look.Text, bold: true);
    }

    public ToteChange Update(Tote tote, Vector3 position, float yaw, int partsDoneInRun, bool showLabel, float groundHeight, Camera camera,
      UiKit ui, bool running, float deltaTime) {
      var change = Detect(tote, running);
      if (change.PartsAdded > 0 || change.PickedUp || change.SetDown || change.Loaded) {
        _punch.Kick(change.PartsAdded > 0 ? 2.2f : 3f);
      }
      if (change.StepDone) {
        _punch.Kick(4f);
      }

      _root.position = position;
      var flying = tote.Place == TotePlace.Flying;
      _spin = flying ? _spin + SpinDegreesPerSecond * deltaTime : 0f;
      _body.rotation = Quaternion.Euler(0f, yaw + _spin, 0f);
      ShowShadow(flying, position, groundHeight);
      var punch = _punch.Update(deltaTime);
      _body.localScale = new Vector3(1f + punch * 0.5f, 1f - punch * 0.6f, 1f + punch * 0.5f);
      ShowPieces(tote.PartCount, tote.RouteStepsDone, partsDoneInRun);

      UiKit.Show(_label, showLabel);
      if (showLabel) {
        var below = tote.Place == TotePlace.Carried;
        _label.alignment = below ? TextAnchor.UpperCenter : TextAnchor.LowerCenter;
        var anchor = below ? position : position + Vector3.up * (Look.ToteHeight + 0.15f);
        ui.PinToWorld(_label.rectTransform, camera, anchor, new Vector2(0f, below ? -4f : 2f));
      }
      return change;
    }

    void ShowShadow(bool flying, Vector3 position, float groundHeight) {
      if (_shadow.gameObject.activeSelf != flying) {
        _shadow.gameObject.SetActive(flying);
      }
      if (flying) {
        var scale = _size * Mathf.Max(0.4f, 1.2f - (position.y - groundHeight) * ShadowShrinkPerMetre);
        _shadow.position = new Vector3(position.x, groundHeight + 0.012f, position.z);
        _shadow.localScale = new Vector3(scale, 0.005f, scale);
      }
    }

    public Rect LabelArea {
      get {
        var rect = _label.rectTransform;
        var scale = rect.lossyScale.y;
        var width = _label.preferredWidth * scale;
        return new Rect(rect.position.x - width / 2f, rect.position.y + rect.rect.yMin * scale, width, _label.preferredHeight * scale);
      }
    }

    public void LiftLabel(float pixels) => _label.rectTransform.position += Vector3.up * pixels;

    public void Kick(float strength) => _punch.Kick(strength);

    public void ShowPartIcon(bool visible) {
      if (_partIcon.activeSelf != visible) {
        _partIcon.SetActive(visible);
      }
    }

    public bool LabelStale(int partCount, int steps) => partCount != _labelCount || steps != _labelSteps;

    public void SetLabel(int partCount, int steps, string label) {
      _labelCount = partCount;
      _labelSteps = steps;
      _label.text = label;
    }

    ToteChange Detect(Tote tote, bool running) {
      var change = default(ToteChange);
      if (!_known) {
        _known = true;
        if (running && tote.Place == TotePlace.Carried && tote.RouteStepsDone == 0) {
          change.PartsAdded = tote.PartCount;
        }
      } else {
        change.PartsAdded = Mathf.Max(0, tote.PartCount - _partCount);
        change.PickedUp = tote.Place == TotePlace.Carried && _place != TotePlace.Carried && _place != TotePlace.Flying;
        change.SetDown = tote.Place == TotePlace.Floor && _place != TotePlace.Floor;
        change.Loaded = IsOnStation(tote.Place) && !IsOnStation(_place) && _place != TotePlace.Flying;
        change.StepDone = tote.RouteStepsDone > _steps;
      }
      _partCount = tote.PartCount;
      _place = tote.Place;
      _steps = tote.RouteStepsDone;
      return change;
    }

    static bool IsOnStation(TotePlace place) => place == TotePlace.OnMachine || place == TotePlace.OnShelf;

    void ShowPieces(int count, int steps, int partsDoneInRun) {
      count = Mathf.Min(count, _pieces.Length);
      if (count == _shownCount && steps == _shownStage && partsDoneInRun == _shownDone) {
        return;
      }
      _shownCount = count;
      _shownStage = steps;
      _shownDone = partsDoneInRun;
      for (int i = 0; i < _pieces.Length; i++) {
        var visible = i < count;
        _pieces[i].gameObject.SetActive(visible);
        if (!visible) {
          _holes[i].gameObject.SetActive(false);
          continue;
        }
        var stage = Mathf.Min(_routeLength, i < partsDoneInRun ? steps + 1 : steps);
        ShapePiece(i, stage);
      }
      _finishedMark.gameObject.SetActive(steps >= _routeLength);
    }

    void ShapePiece(int index, int stage) {
      var piece = _pieces[index];
      var t = piece.transform;
      var basePosition = t.localPosition;
      var finished = stage >= _routeLength;
      var shape = finished ? 3 : Mathf.Min(stage, 2);
      Vector3 size;
      Color color;
      switch (shape) {
        case 0:
          size = new Vector3(0.12f, 0.12f, 0.12f);
          color = Look.RawSteel;
          t.localRotation = Quaternion.Euler(0f, 17f + index * 23f, 0f);
          break;
        case 1:
          size = new Vector3(0.15f, 0.05f, 0.15f);
          color = Look.SawnSteel;
          t.localRotation = Quaternion.identity;
          break;
        case 2:
          size = new Vector3(0.15f, 0.06f, 0.15f);
          color = Look.MilledSteel;
          t.localRotation = Quaternion.Euler(0f, 45f, 0f);
          break;
        default:
          size = new Vector3(0.155f, 0.07f, 0.155f);
          color = Color.Lerp(_partColor, Color.white, 0.3f);
          t.localRotation = Quaternion.Euler(0f, 45f, 0f);
          break;
      }
      Meshes.Use(piece, shape >= 2 ? Meshes.Cylinder : Meshes.Cube);
      t.localScale = shape >= 2 ? new Vector3(size.x, size.y / 2f, size.z) : size;
      t.localPosition = new Vector3(basePosition.x, Look.ToteHeight + size.y / 2f, basePosition.z);
      Shapes.Paint(piece, color);
      var hole = _holes[index];
      hole.gameObject.SetActive(shape >= 2);
      hole.localPosition = new Vector3(basePosition.x, Look.ToteHeight + size.y + 0.002f, basePosition.z);
    }

    public void Destroy() {
      Object.Destroy(_root.gameObject);
      Object.Destroy(_shadow.gameObject);
      Object.Destroy(_label.gameObject);
    }
  }
}
