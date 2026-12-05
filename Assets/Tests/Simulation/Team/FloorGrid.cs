namespace BottleneckShift.Simulation.Tests {
  using System;
  using System.Collections.Generic;
  using UnityEngine;

  public readonly struct SolidBox {
    public readonly Vector2 Center;
    public readonly Vector2 Half;

    public SolidBox(Vector2 center, Vector2 half) {
      Center = center;
      Half = half;
    }

    public float DistanceTo(Vector2 point) {
      var dx = Mathf.Max(0f, Mathf.Abs(point.x - Center.x) - Half.x);
      var dy = Mathf.Max(0f, Mathf.Abs(point.y - Center.y) - Half.y);
      return Mathf.Sqrt(dx * dx + dy * dy);
    }

    public Vector2 NearestPoint(Vector2 point) {
      return new Vector2(
        Mathf.Clamp(point.x, Center.x - Half.x, Center.x + Half.x),
        Mathf.Clamp(point.y, Center.y - Half.y, Center.y + Half.y));
    }

    public bool Overlaps(SolidBox other, float margin = 0f) {
      return Mathf.Abs(Center.x - other.Center.x) < Half.x + other.Half.x + margin
        && Mathf.Abs(Center.y - other.Center.y) < Half.y + other.Half.y + margin;
    }
  }

  public sealed class FloorGrid {
    public const float CellSize = 0.2f;

    static readonly (int dx, int dy, float cost)[] Steps = {
      (1, 0, 1f), (-1, 0, 1f), (0, 1, 1f), (0, -1, 1f),
      (1, 1, 1.4142f), (1, -1, 1.4142f), (-1, 1, 1.4142f), (-1, -1, 1.4142f),
    };

    readonly int _width;
    readonly int _height;
    readonly Vector2 _origin;
    readonly float _clearance;
    readonly bool[] _static;
    readonly bool[] _blocked;
    readonly float[] _cost;
    readonly int[] _from;
    readonly int[] _visit;
    int _visitStamp;
    readonly List<(float f, int cell)> _open = new List<(float f, int cell)>();

    public FloorGrid(Vector2 floorSize, IEnumerable<SolidBox> solids, float clearance) {
      _clearance = clearance;
      _width = Mathf.CeilToInt(floorSize.x / CellSize);
      _height = Mathf.CeilToInt(floorSize.y / CellSize);
      _origin = -floorSize / 2f;
      var count = _width * _height;
      _static = new bool[count];
      _blocked = new bool[count];
      _cost = new float[count];
      _from = new int[count];
      _visit = new int[count];
      var half = floorSize / 2f;
      var solidList = new List<SolidBox>(solids);
      for (int i = 0; i < count; i++) {
        var p = CenterOf(i);
        var blocked = Mathf.Abs(p.x) > half.x - clearance || Mathf.Abs(p.y) > half.y - clearance;
        foreach (var solid in solidList) {
          if (blocked) {
            break;
          }
          blocked = solid.DistanceTo(p) < clearance;
        }
        _static[i] = blocked;
      }
      ClearDynamic();
    }

    public void ClearDynamic() {
      Array.Copy(_static, _blocked, _static.Length);
    }

    public void AddBox(SolidBox box) {
      MarkAround(box.Center, Mathf.Max(box.Half.x, box.Half.y) + _clearance, p => box.DistanceTo(p) < _clearance);
    }

    public void AddCircle(Vector2 center, float radius) {
      var reach = radius + _clearance;
      MarkAround(center, reach, p => (p - center).sqrMagnitude < reach * reach);
    }

    void MarkAround(Vector2 center, float extent, Func<Vector2, bool> covers) {
      var min = CellCoords(center - Vector2.one * extent);
      var max = CellCoords(center + Vector2.one * extent);
      for (int y = Math.Max(0, min.y); y <= Math.Min(_height - 1, max.y); y++) {
        for (int x = Math.Max(0, min.x); x <= Math.Min(_width - 1, max.x); x++) {
          var i = y * _width + x;
          if (covers(CenterOf(i))) {
            _blocked[i] = true;
          }
        }
      }
    }

    public bool IsFree(Vector2 point) {
      var c = CellCoords(point);
      return InGrid(c.x, c.y) && !_blocked[c.y * _width + c.x];
    }

    public bool IsStaticFree(Vector2 point) {
      var c = CellCoords(point);
      return InGrid(c.x, c.y) && !_static[c.y * _width + c.x];
    }

    public bool LineIsFree(Vector2 from, Vector2 to) {
      var length = (to - from).magnitude;
      var samples = Mathf.CeilToInt(length / (CellSize * 0.5f));
      for (int s = 1; s <= samples; s++) {
        if (!IsFree(Vector2.Lerp(from, to, (float)s / samples))) {
          return false;
        }
      }
      return true;
    }

    public List<Vector2> FindPath(Vector2 from, Vector2 to) {
      var start = NearestFreeCell(CellIndex(from));
      var goal = NearestFreeCell(CellIndex(to));
      if (start < 0 || goal < 0) {
        return null;
      }
      _visitStamp++;
      _open.Clear();
      Visit(start, 0f, -1);
      Push(start, Heuristic(start, goal));
      var reached = -1;
      while (_open.Count > 0) {
        var cell = Pop();
        if (cell == goal) {
          reached = cell;
          break;
        }
        var cx = cell % _width;
        var cy = cell / _width;
        foreach (var (dx, dy, stepCost) in Steps) {
          var nx = cx + dx;
          var ny = cy + dy;
          if (!InGrid(nx, ny)) {
            continue;
          }
          var next = ny * _width + nx;
          if (_blocked[next]) {
            continue;
          }
          if (dx != 0 && dy != 0 && (_blocked[cy * _width + nx] || _blocked[ny * _width + cx])) {
            continue;
          }
          var cost = _cost[cell] + stepCost;
          if (_visit[next] == _visitStamp && cost >= _cost[next]) {
            continue;
          }
          Visit(next, cost, cell);
          Push(next, cost + Heuristic(next, goal));
        }
      }
      if (reached < 0) {
        return null;
      }
      var path = new List<Vector2>();
      for (var c = reached; c >= 0 && c != start; c = _from[c]) {
        path.Add(CenterOf(c));
      }
      path.Reverse();
      if (path.Count > 0) {
        path[path.Count - 1] = IsFree(to) ? to : path[path.Count - 1];
      } else {
        path.Add(IsFree(to) ? to : CenterOf(goal));
      }
      return path;
    }

    void Visit(int cell, float cost, int from) {
      _visit[cell] = _visitStamp;
      _cost[cell] = cost;
      _from[cell] = from;
    }

    float Heuristic(int a, int b) {
      var dx = Mathf.Abs(a % _width - b % _width);
      var dy = Mathf.Abs(a / _width - b / _width);
      return Mathf.Max(dx, dy) + 0.4142f * Mathf.Min(dx, dy);
    }

    void Push(int cell, float f) {
      _open.Add((f, cell));
      var i = _open.Count - 1;
      while (i > 0) {
        var parent = (i - 1) / 2;
        if (_open[parent].f <= _open[i].f) {
          break;
        }
        (_open[parent], _open[i]) = (_open[i], _open[parent]);
        i = parent;
      }
    }

    int Pop() {
      var top = _open[0].cell;
      var last = _open.Count - 1;
      _open[0] = _open[last];
      _open.RemoveAt(last);
      var i = 0;
      while (true) {
        var left = 2 * i + 1;
        var right = left + 1;
        var smallest = i;
        if (left < _open.Count && _open[left].f < _open[smallest].f) {
          smallest = left;
        }
        if (right < _open.Count && _open[right].f < _open[smallest].f) {
          smallest = right;
        }
        if (smallest == i) {
          break;
        }
        (_open[smallest], _open[i]) = (_open[i], _open[smallest]);
        i = smallest;
      }
      return top;
    }

    int NearestFreeCell(int cell) {
      if (cell < 0) {
        return -1;
      }
      if (!_blocked[cell]) {
        return cell;
      }
      var cx = cell % _width;
      var cy = cell / _width;
      for (int ring = 1; ring < Math.Max(_width, _height); ring++) {
        var best = -1;
        var bestDistance = float.MaxValue;
        for (int y = cy - ring; y <= cy + ring; y++) {
          for (int x = cx - ring; x <= cx + ring; x++) {
            if (Math.Max(Math.Abs(x - cx), Math.Abs(y - cy)) != ring || !InGrid(x, y) || _blocked[y * _width + x]) {
              continue;
            }
            var d = (x - cx) * (x - cx) + (y - cy) * (y - cy);
            if (d < bestDistance) {
              bestDistance = d;
              best = y * _width + x;
            }
          }
        }
        if (best >= 0) {
          return best;
        }
      }
      return -1;
    }

    bool InGrid(int x, int y) => x >= 0 && y >= 0 && x < _width && y < _height;

    Vector2Int CellCoords(Vector2 point) {
      var local = (point - _origin) / CellSize;
      return new Vector2Int(Mathf.FloorToInt(local.x), Mathf.FloorToInt(local.y));
    }

    int CellIndex(Vector2 point) {
      var c = CellCoords(point);
      c.x = Mathf.Clamp(c.x, 0, _width - 1);
      c.y = Mathf.Clamp(c.y, 0, _height - 1);
      return c.y * _width + c.x;
    }

    Vector2 CenterOf(int cell) {
      return _origin + new Vector2(cell % _width + 0.5f, cell / _width + 0.5f) * CellSize;
    }
  }
}
