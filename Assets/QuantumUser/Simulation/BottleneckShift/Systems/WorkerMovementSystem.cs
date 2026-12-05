namespace Quantum {
  using Photon.Deterministic;

  public unsafe class WorkerMovementSystem : SystemMainThreadFilter<WorkerMovementSystem.Filter> {
    public struct Filter {
      public EntityRef Entity;
      public Worker* Worker;
      public PhysicsBody2D* Body;
    }

    public override void Update(Frame f, ref Filter filter) {
      var worker = filter.Worker;
      var body = filter.Body;
      if (f.Global->Phase == ShiftPhase.Ended) {
        Stand(body);
        worker->DashTicksLeft = 0;
        return;
      }

      var config = ShiftAssets.Worker(f);
      var input = f.GetPlayerInput(worker->Player);
      var move = input->Move;
      if (move.SqrMagnitude > 1) {
        move = move.Normalized;
      }
      var hasDirection = move.SqrMagnitude > FP.EN2;

      if (worker->DashCooldownTicksLeft > 0) {
        worker->DashCooldownTicksLeft--;
      }
      if (worker->IsAiming) {
        TurnInPlace(worker, body, move, hasDirection);
        return;
      }
      if (input->Dash.WasPressed && worker->DashTicksLeft == 0 && worker->DashCooldownTicksLeft == 0) {
        if (hasDirection) {
          worker->Facing = move.Normalized;
        }
        worker->DashTicksLeft = ShiftAssets.ToTicks(f, config.DashSeconds);
        worker->DashCooldownTicksLeft = ShiftAssets.ToTicks(f, config.DashCooldownSeconds);
      }

      FPVector2 velocity;
      if (worker->DashTicksLeft > 0) {
        worker->DashTicksLeft--;
        velocity = worker->Facing * config.DashSpeed;
      } else {
        if (hasDirection) {
          worker->Facing = move.Normalized;
        }
        velocity = move * config.Speed;
      }

      if (velocity == FPVector2.Zero) {
        Stand(body);
      } else {
        body->IsKinematic = false;
        body->Velocity = velocity;
      }
    }

    static void TurnInPlace(Worker* worker, PhysicsBody2D* body, FPVector2 move, bool hasDirection) {
      if (hasDirection) {
        worker->Facing = move.Normalized;
      }
      worker->DashTicksLeft = 0;
      Stand(body);
    }

    static void Stand(PhysicsBody2D* body) {
      body->IsKinematic = true;
      body->Velocity = FPVector2.Zero;
    }
  }
}
