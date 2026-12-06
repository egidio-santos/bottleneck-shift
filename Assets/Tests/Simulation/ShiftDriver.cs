namespace BottleneckShift.Simulation.Tests {
  using System;
  using System.Collections.Generic;
  using System.Linq;
  using Photon.Deterministic;
  using Quantum;
  using Quantum.Testing;
  using UnityEditor;
  using Assert = NUnit.Framework.Assert;
  using Object = UnityEngine.Object;

  public readonly struct PaidOrder {
    public readonly EntityRef Order;
    public readonly long AmountCents;
    public readonly bool Late;

    public PaidOrder(EntityRef order, long amountCents, bool late) {
      Order = order;
      AmountCents = amountCents;
      Late = late;
    }
  }

  public enum DriverButton {
    Carry,
    Use,
    Dash,
    Start,
  }

  public sealed unsafe class ShiftDriver : IDisposable {
    public const string ConfigFolder = "Assets/QuantumUser/Resources/BottleneckShift/";
    public const int MaxPlayers = 4;
    public const int TicksPerSecond = 64;

    static readonly FP ArrivalTolerance = FP._0_05;

    readonly Input[] _inputs = new Input[MaxPlayers];
    Func<Frame> _liveFrame;

    public FrameEmulator Emulator { get; }
    public ShiftConfig Shift { get; }
    public FloorConfig Floor { get; }
    public WorkerConfig Worker { get; }
    public Frame Frame => _liveFrame != null ? _liveFrame() : Emulator.Frame;
    public bool IsLive => _liveFrame != null;
    public int ClockTicks => Frame.Global->ClockTicks;
    public ShiftPhase Phase => Frame.Global->Phase;
    public ShiftMoney Money => Frame.Global->Money;
    public ShiftTally Tally => Frame.Global->Tally;

    ShiftDriver(ShiftConfig shift, FloorConfig floor, WorkerConfig worker) {
      Shift = shift;
      Floor = floor;
      Worker = worker;
      var systemsConfig = AssetDatabase.LoadAssetAtPath<SystemsConfig>(ConfigFolder + "BottleneckShiftSystems.asset");
      var simulationConfig = FrameEmulator.CreateSimulationConfig();
      var runtimeConfig = new RuntimeConfig { ShiftConfig = shift };
      Emulator = new FrameEmulator(new FrameEmulator.Args {
        Systems = DeterministicSystemSetup.CreateSystems(runtimeConfig, simulationConfig, systemsConfig).ToArray(),
        SimulationConfig = simulationConfig,
        RuntimeConfig = runtimeConfig,
        SessionConfig = new DeterministicSessionConfig { PlayerCount = MaxPlayers, UpdateFPS = TicksPerSecond },
        Map = AssetObject.Create<Map>(),
        Assets = new AssetObject[] { shift, floor, worker },
      });
    }

    public static ShiftDriver Create(int players = 1, Action<ShiftConfig, FloorConfig, WorkerConfig> configure = null) {
      var shift = Object.Instantiate(AssetDatabase.LoadAssetAtPath<ShiftConfig>(ConfigFolder + "FirstPrototypeShift.asset"));
      var floor = Object.Instantiate(AssetDatabase.LoadAssetAtPath<FloorConfig>(ConfigFolder + "FirstPrototypeFloor.asset"));
      var worker = Object.Instantiate(AssetDatabase.LoadAssetAtPath<WorkerConfig>(ConfigFolder + "Workers.asset"));
      configure?.Invoke(shift, floor, worker);
      var driver = new ShiftDriver(shift, floor, worker);
      for (int p = 0; p < players; p++) {
        driver.Emulator.AddPlayer(p, new RuntimePlayer());
      }
      driver.Step();
      return driver;
    }

    public static ShiftDriver Live(Func<Frame> frame) {
      var driver = new ShiftDriver(AssetDatabase.LoadAssetAtPath<ShiftConfig>(ConfigFolder + "FirstPrototypeShift.asset"),
        AssetDatabase.LoadAssetAtPath<FloorConfig>(ConfigFolder + "FirstPrototypeFloor.asset"),
        AssetDatabase.LoadAssetAtPath<WorkerConfig>(ConfigFolder + "Workers.asset"));
      driver._liveFrame = frame;
      return driver;
    }

    public Input InputOf(int player) => _inputs[player];

    public void Dispose() {
      Emulator.Dispose();
    }

    public readonly List<RefusalReason> Refusals = new List<RefusalReason>();
    public readonly List<(EntityRef Worker, RefusalReason Reason)> RefusalsBy = new List<(EntityRef, RefusalReason)>();
    public readonly List<PaidOrder> OrdersPaid = new List<PaidOrder>();
    public readonly List<EntityRef> OrdersCancelled = new List<EntityRef>();
    public readonly List<ShiftPhase> PhaseChanges = new List<ShiftPhase>();
    public readonly List<(EntityRef Tote, EntityRef Worker, EntityRef Target, bool Safe)> Thrown = new List<(EntityRef, EntityRef, EntityRef, bool)>();
    public readonly List<(EntityRef Tote, EntityRef Worker, EntityRef Thrower)> Caught = new List<(EntityRef, EntityRef, EntityRef)>();
    public readonly List<(EntityRef Tote, EntityRef Station, bool Shipped)> Landed = new List<(EntityRef, EntityRef, bool)>();
    public readonly List<(EntityRef Struck, FPVector2 Position, int PartCount, long LostCents)> Broken = new List<(EntityRef, FPVector2, int, long)>();

    public void Step(int ticks = 1) {
      Emulator.Step(ticks);
      foreach (var e in Emulator.Events) {
        Record(e);
      }
    }

    public void Record(EventBase e) {
      switch (e) {
        case EventActionRefused refused:
          Refusals.Add(refused.Reason);
          RefusalsBy.Add((refused.Worker, refused.Reason));
          break;
        case EventOrderPaid paid: OrdersPaid.Add(new PaidOrder(paid.Order, paid.AmountCents, paid.Late)); break;
        case EventOrderCancelled cancelled: OrdersCancelled.Add(cancelled.Order); break;
        case EventShiftPhaseChanged changed: PhaseChanges.Add(changed.Phase); break;
        case EventToteThrown thrown: Thrown.Add((thrown.Tote, thrown.Worker, thrown.Target, thrown.Safe)); break;
        case EventToteCaught caught: Caught.Add((caught.Tote, caught.Worker, caught.Thrower)); break;
        case EventToteLanded landed: Landed.Add((landed.Tote, landed.Station, landed.Shipped)); break;
        case EventToteBroken broken: Broken.Add((broken.Struck, broken.Position, broken.PartCount, broken.LostCents)); break;
      }
    }

    public void StepSeconds(FP seconds) {
      Step(FPMath.RoundToInt(seconds * TicksPerSecond));
    }

    public void SetMove(int player, FPVector2 move) {
      _inputs[player].Move = move;
      Emulator.SetInput(player, _inputs[player]);
    }

    public void SetButton(int player, DriverButton button, bool down) {
      switch (button) {
        case DriverButton.Carry: _inputs[player].Carry = down; break;
        case DriverButton.Use: _inputs[player].Use = down; break;
        case DriverButton.Dash: _inputs[player].Dash = down; break;
        case DriverButton.Start: _inputs[player].Start = down; break;
      }
      Emulator.SetInput(player, _inputs[player]);
    }

    public void Press(int player, DriverButton button) {
      Hold(player, button, 1);
    }

    public void Hold(int player, DriverButton button, int ticks) {
      SetButton(player, button, true);
      Step(ticks);
      SetButton(player, button, false);
      Step();
    }

    public void Send(int player, DeterministicCommand command) {
      Emulator.AddCommand(player, command);
      Step();
    }

    public void StartShift(int player = 0) {
      Press(player, DriverButton.Start);
      Assert.AreEqual(ShiftPhase.Running, Phase, "the Shift started");
    }

    public void RunToEnd() {
      WaitUntil(() => Phase == ShiftPhase.Ended, Frame.Global->ShiftLengthTicks + 10, "the Shift ends");
    }

    public bool StopAtShiftEnd { get; set; }

    bool Stopped => StopAtShiftEnd && Phase == ShiftPhase.Ended;

    public bool WaitUntil(Func<bool> condition, int maxTicks, string what) {
      for (int i = 0; i < maxTicks; i++) {
        if (condition()) {
          return true;
        }
        if (Stopped) {
          return false;
        }
        Step();
      }
      Assert.IsTrue(condition(), $"timed out after {maxTicks} ticks until {what}");
      return true;
    }

    public EntityRef WorkerOf(int player) {
      var worker = WorkerRoster.Find(Frame, player);
      Assert.AreNotEqual(EntityRef.None, worker, $"player {player} has a Worker");
      return worker;
    }

    public Worker WorkerState(int player) => Frame.Get<Worker>(WorkerOf(player));

    public FPVector2 PositionOf(EntityRef entity) => Frame.Get<Transform2D>(entity).Position;

    public EntityRef CarriedTote(int player) => WorkerState(player).Tote;

    public Tote ToteState(EntityRef tote) => Frame.Get<Tote>(tote);

    public EntityRef Station(string name) {
      foreach (var pair in Frame.GetComponentIterator<Station>()) {
        if (Floor.Stations[pair.Component.SpecIndex].Name == name) {
          return pair.Entity;
        }
      }
      Assert.Fail($"no Station named '{name}'");
      return EntityRef.None;
    }

    public Machine MachineState(string name) => Frame.Get<Machine>(Station(name));

    public Order OrderState(int scheduleIndex) => Frame.Get<Order>(OrderEntity(scheduleIndex));

    public EntityRef OrderEntity(int scheduleIndex) {
      foreach (var pair in Frame.GetComponentIterator<Order>()) {
        if (pair.Component.ScheduleIndex == scheduleIndex) {
          return pair.Entity;
        }
      }
      Assert.Fail($"no Order with schedule index {scheduleIndex}");
      return EntityRef.None;
    }

    public FPVector2 StandingPointAt(string stationName) {
      var station = Frame.Get<Station>(Station(stationName));
      var center = PositionOf(Station(stationName));
      var front = station.Front;
      var reachToFace = FPMath.Abs(front.X) * station.HalfSize.X + FPMath.Abs(front.Y) * station.HalfSize.Y;
      return center + front * (reachToFace + Worker.Radius + FP._0_10);
    }

    public void TeleportTo(int player, string stationName) {
      var worker = WorkerOf(player);
      Frame.Unsafe.GetPointer<Transform2D>(worker)->Position = StandingPointAt(stationName);
      Frame.Unsafe.GetPointer<Worker>(worker)->Facing = -Frame.Get<Station>(Station(stationName)).Front;
      Step();
    }

    public void PlaceAt(int player, FPVector2 position, FPVector2 facing) {
      var worker = WorkerOf(player);
      Frame.Unsafe.GetPointer<Transform2D>(worker)->Position = position;
      Frame.Unsafe.GetPointer<Worker>(worker)->Facing = facing.Normalized;
      Step();
    }

    public void PlaceAtStation(int player, string stationName, FPVector2 facing) {
      PlaceAt(player, StandingPointAt(stationName), facing);
    }

    public FPVector2 DirectionFrom(FPVector2 from, string stationName) => (PositionOf(Station(stationName)) - from).Normalized;

    public EntityRef HandTote(int player, int partType, int parts, int routeStepsDone) {
      var worker = WorkerOf(player);
      var tote = ToteRules.CreateCarried(Frame, worker, partType);
      var t = Frame.Unsafe.GetPointer<Tote>(tote);
      t->PartCount = parts;
      t->RouteStepsDone = routeStepsDone;
      Frame.Unsafe.GetPointer<Worker>(worker)->Tote = tote;
      for (int i = 0; i < parts; i++) {
        Ledger.PayRelease(Frame, partType);
      }
      Step();
      return tote;
    }

    public EntityRef LoadDirectly(string machineName, int partType, int parts, int routeStepsDone) {
      var tote = ToteRules.CreateCarried(Frame, WorkerOf(0), partType);
      var t = Frame.Unsafe.GetPointer<Tote>(tote);
      t->PartCount = parts;
      t->RouteStepsDone = routeStepsDone;
      for (int i = 0; i < parts; i++) {
        Ledger.PayRelease(Frame, partType);
      }
      ToteRules.LoadOnMachine(Frame, tote, Station(machineName));
      Step();
      return tote;
    }

    public long RawCost(int partType) => Shift.PartTypes[partType].RawMaterialCostCents;

    public int AimTicksNeeded => ToteThrows.AimTicksNeeded(Frame);

    public bool AnyToteFlying() {
      foreach (var pair in Frame.GetComponentIterator<Tote>()) {
        if (pair.Component.Place == TotePlace.Flying) {
          return true;
        }
      }
      return false;
    }

    public void Throw(int player) {
      Hold(player, DriverButton.Use, AimTicksNeeded);
    }

    public void ThrowAndWait(int player) {
      Throw(player);
      WaitUntil(() => !AnyToteFlying(), 2 * TicksPerSecond, "the thrown Tote comes down");
    }

    public void WalkTo(int player, string stationName) {
      WalkVia(player, StandingPointAt(stationName), -Frame.Get<Station>(Station(stationName)).Front);
    }

    public void WalkVia(int player, FPVector2 goal, FPVector2 face, FP? aisleY = null) {
      var aisle = aisleY ?? -FP._1_50;
      var start = PositionOf(WorkerOf(player));
      WalkStraight(player, new FPVector2(start.X, aisle));
      WalkStraight(player, new FPVector2(goal.X, aisle));
      WalkStraight(player, goal);
      Face(player, face);
    }

    public void WalkStraight(int player, FPVector2 goal, int maxTicks = 20 * TicksPerSecond) {
      var worker = WorkerOf(player);
      var stepLength = Worker.Speed / TicksPerSecond;
      for (int i = 0; i < maxTicks; i++) {
        if (Stopped) {
          return;
        }
        var toGoal = goal - PositionOf(worker);
        var distance = toGoal.Magnitude;
        if (distance <= ArrivalTolerance) {
          SetMove(player, FPVector2.Zero);
          Step();
          return;
        }
        var move = distance >= stepLength ? toGoal / distance : toGoal / stepLength;
        SetMove(player, move);
        Step();
      }
      SetMove(player, FPVector2.Zero);
      Assert.Fail($"player {player} did not reach {goal} within {maxTicks} ticks, stopped at {PositionOf(worker)}");
    }

    public void Face(int player, FPVector2 direction) {
      SetMove(player, direction.Normalized * FP._0_20);
      Step();
      SetMove(player, FPVector2.Zero);
      Step();
    }

    public void ReleaseAt(int player, string rackName, int parts) {
      WalkTo(player, rackName);
      for (int i = 0; i < parts; i++) {
        Press(player, DriverButton.Carry);
      }
    }

    public Shelf ShelfState(string name) => Frame.Get<Shelf>(Station(name));

    public void PutOnMachine(int player, string machineName) {
      WalkTo(player, machineName);
      Press(player, DriverButton.Carry);
    }

    public void SetUp(int player, string machineName, int maxTicks = 60 * TicksPerSecond) {
      SetButton(player, DriverButton.Use, true);
      WaitUntil(() => !NeedsSetup(machineName), maxTicks, $"{machineName} is set up");
      SetButton(player, DriverButton.Use, false);
      Step();
    }

    public bool NeedsSetup(string machineName) {
      var machine = MachineState(machineName);
      return machine.Tote != EntityRef.None && Frame.Get<Tote>(machine.Tote).PartType != machine.SetUpFor;
    }

    public void WorkByHand(int player, string machineName, int maxTicks = 60 * TicksPerSecond) {
      SetButton(player, DriverButton.Use, true);
      WaitUntil(() => MachineState(machineName).Blocked, maxTicks, $"{machineName} finishes its Run by hand");
      SetButton(player, DriverButton.Use, false);
      Step();
    }

    public void SetUpAndRun(int player, string machineName) {
      if (MachineState(machineName).HandOperated) {
        WorkByHand(player, machineName);
        return;
      }
      if (NeedsSetup(machineName)) {
        SetUp(player, machineName);
      }
      Press(player, DriverButton.Use);
      Assert.IsTrue(Stopped || MachineState(machineName).InRun, $"{machineName} started a Run");
    }

    public void TakeWhenBlocked(int player, string machineName, int maxTicks = 120 * TicksPerSecond) {
      if (!WaitUntil(() => MachineState(machineName).Blocked, maxTicks, $"{machineName} finishes its Run")) {
        return;
      }
      Press(player, DriverButton.Carry);
      Assert.AreNotEqual(EntityRef.None, CarriedTote(player), $"player {player} took the Tote from {machineName}");
    }

    public void ShipAtDock(int player, string dockName = "Shipping dock") {
      WalkTo(player, dockName);
      Press(player, DriverButton.Carry);
    }

    public void CarryThroughRoute(int player, params string[] machineNames) {
      foreach (var machineName in machineNames) {
        PutOnMachine(player, machineName);
        SetUpAndRun(player, machineName);
        TakeWhenBlocked(player, machineName);
      }
    }
  }
}
