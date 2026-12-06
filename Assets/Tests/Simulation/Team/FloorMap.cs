namespace BottleneckShift.Simulation.Tests {
  using System.Collections.Generic;
  using System.Linq;
  using Quantum;
  using UnityEngine;

  public sealed class StationInfo {
    public EntityRef Entity;
    public string Name;
    public StationKind Kind;
    public int MachineIndex = -1;
    public int PartType;
    public SolidBox Box;
    public Vector2 Front;
    public Vector2[] Slots;

    public Vector2 Center => Box.Center;
  }

  public sealed unsafe class FloorMap {
    public const float SlotSpacing = 0.8f;
    public const float ToteSpotSpacing = 0.9f;
    public const float SlotKeepClear = 1.0f;

    public readonly Vector2 FloorSize;
    public readonly float WorkerRadius;
    public readonly float ToteHalf;
    public readonly float SetDownDistance;
    public readonly float PickUpDistance;
    public readonly float Reach;
    public readonly List<StationInfo> Stations = new List<StationInfo>();
    public readonly List<SolidBox> Solids = new List<SolidBox>();
    public readonly StationInfo[] Machines;
    public readonly StationInfo[] Racks;
    public readonly StationInfo Dock;
    public readonly List<StationInfo> Shelves = new List<StationInfo>();
    public readonly List<Vector2> ToteSpots = new List<Vector2>();
    public readonly FloorGrid Grid;

    public FloorMap(ShiftDriver driver) {
      var f = driver.Frame;
      FloorSize = driver.Floor.Size.ToVector2();
      WorkerRadius = driver.Worker.Radius.AsFloat;
      ToteHalf = driver.Floor.ToteSize.AsFloat / 2f;
      SetDownDistance = WorkerActions.SetDownSpot(f, Photon.Deterministic.FPVector2.Zero, Photon.Deterministic.FPVector2.Right).X.AsFloat;
      PickUpDistance = ToteHalf + WorkerRadius + 0.2f;
      Reach = driver.Worker.Reach.AsFloat;

      foreach (var pair in f.GetComponentIterator<PhysicsCollider2D>()) {
        if (f.Has<Worker>(pair.Entity) || f.Has<Tote>(pair.Entity) || pair.Component.Shape.Type != Shape2DType.Box) {
          continue;
        }
        var center = f.Get<Transform2D>(pair.Entity).Position.ToVector2();
        Solids.Add(new SolidBox(center, pair.Component.Shape.Box.Extents.ToVector2()));
      }

      var machineCount = 0;
      foreach (var pair in f.GetComponentIterator<Station>()) {
        var spec = driver.Floor.Stations[pair.Component.SpecIndex];
        var info = new StationInfo {
          Entity = pair.Entity,
          Name = spec.Name,
          Kind = pair.Component.Kind,
          PartType = spec.PartType,
          Box = new SolidBox(f.Get<Transform2D>(pair.Entity).Position.ToVector2(), pair.Component.HalfSize.ToVector2()),
          Front = pair.Component.Front.ToVector2(),
        };
        if (f.TryGet<Machine>(pair.Entity, out var machine)) {
          info.MachineIndex = machine.MachineIndex;
          machineCount = Mathf.Max(machineCount, machine.MachineIndex + 1);
        }
        if (info.Kind == StationKind.Shelf) {
          info.Slots = new[] { SlotsOf(info, WorkerRadius)[0], SlotsOf(Reversed(info), WorkerRadius)[0] };
          Shelves.Add(info);
          continue;
        }
        info.Slots = SlotsOf(info, WorkerRadius);
        Stations.Add(info);
      }
      Machines = new StationInfo[machineCount];
      Racks = new StationInfo[driver.Shift.PartTypes.Length];
      foreach (var station in Stations) {
        switch (station.Kind) {
          case StationKind.Machine: Machines[station.MachineIndex] = station; break;
          case StationKind.Rack: Racks[station.PartType] = station; break;
          case StationKind.Dock: Dock = station; break;
        }
      }

      Grid = new FloorGrid(FloorSize, Solids, WorkerRadius + 0.05f);
      Stations.ForEach(s => s.Slots = s.Slots.Where(Grid.IsStaticFree).DefaultIfEmpty(s.Slots[0]).ToArray());
      Shelves.ForEach(s => s.Slots = s.Slots.Where(Grid.IsStaticFree).DefaultIfEmpty(s.Slots[0]).ToArray());
      BuildToteSpots();
    }

    static StationInfo Reversed(StationInfo station) => new StationInfo { Box = station.Box, Front = -station.Front };

    static Vector2[] SlotsOf(StationInfo station, float radius) {
      var front = station.Front;
      var along = new Vector2(Mathf.Abs(front.y), Mathf.Abs(front.x));
      var depth = Mathf.Abs(front.x) * station.Box.Half.x + Mathf.Abs(front.y) * station.Box.Half.y;
      var width = Mathf.Abs(along.x) * station.Box.Half.x + Mathf.Abs(along.y) * station.Box.Half.y;
      var middle = station.Center + front * (depth + radius + 0.1f);
      var slots = new List<Vector2> { middle };
      for (var offset = SlotSpacing; offset <= width + 0.15f; offset += SlotSpacing) {
        slots.Add(middle + along * offset);
        slots.Add(middle - along * offset);
      }
      return slots.ToArray();
    }

    void BuildToteSpots() {
      var half = FloorSize / 2f;
      var toteBox = Vector2.one * (ToteHalf + 0.05f);
      var countX = Mathf.FloorToInt((FloorSize.x - 2f * ToteHalf) / ToteSpotSpacing);
      var countY = Mathf.FloorToInt((FloorSize.y - 2f * ToteHalf) / ToteSpotSpacing);
      var start = new Vector2(-(countX - 1) * ToteSpotSpacing / 2f, -(countY - 1) * ToteSpotSpacing / 2f);
      for (int y = 0; y < countY; y++) {
        for (int x = 0; x < countX; x++) {
          var spot = start + new Vector2(x, y) * ToteSpotSpacing;
          if (Mathf.Abs(spot.x) + toteBox.x > half.x || Mathf.Abs(spot.y) + toteBox.y > half.y) {
            continue;
          }
          var box = new SolidBox(spot, toteBox);
          if (Solids.Any(s => s.Overlaps(box))) {
            continue;
          }
          if (Stations.Any(s => s.Slots.Any(slot => (slot - spot).magnitude < SlotKeepClear))) {
            continue;
          }
          ToteSpots.Add(spot);
        }
      }
    }

    public IEnumerable<Vector2> WaitingSpotsFor(StationInfo machine) {
      var slot = machine.Slots[0];
      return ToteSpots.OrderBy(s => (s - slot).magnitude);
    }

    public bool WithinReachOfAShelf(Vector2 point) => Shelves.Any(s => s.Box.DistanceTo(point) <= Reach);

    public StationInfo StationOf(EntityRef entity) => Stations.Concat(Shelves).First(s => s.Entity == entity);
  }

  public static class VectorConversions {
    public static Vector2 ToVector2(this Photon.Deterministic.FPVector2 v) => new Vector2(v.X.AsFloat, v.Y.AsFloat);

    public static Photon.Deterministic.FPVector2 ToFP(this Vector2 v) =>
      new Photon.Deterministic.FPVector2(Photon.Deterministic.FP.FromFloat_UNSAFE(v.x), Photon.Deterministic.FP.FromFloat_UNSAFE(v.y));
  }
}
