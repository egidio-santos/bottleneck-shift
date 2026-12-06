namespace Quantum {
  public static unsafe class MachineRuns {
    public const int HandsAtMost = 2;

    public static void Start(Frame f, Machine* machine) {
      machine->InRun = true;
      machine->RunElapsedTicks = 0;
      machine->RunLengthTicks = f.Unsafe.GetPointer<Tote>(machine->Tote)->PartCount * machine->ProcessTimeTicks;
    }

    public static void AdvanceOneTick(Frame f, Machine* machine) {
      machine->RunElapsedTicks++;
      if (machine->RunElapsedTicks >= machine->RunLengthTicks) {
        Finish(f, machine);
      }
    }

    public static bool HasHandFree(Frame f, Machine* machine, EntityRef worker) => HandFor(f, machine, worker) >= 0;

    public static void WorkByHand(Frame f, Machine* machine, EntityRef worker) {
      var hand = HandFor(f, machine, worker);
      if (hand < 0 || machine->HandsWorkedOnTick[hand] == f.Number) {
        return;
      }
      if (!machine->InRun) {
        Start(f, machine);
      }
      machine->Hands[hand] = worker;
      machine->HandsWorkedOnTick[hand] = f.Number;
      machine->RunAdvancedOnTick = f.Number;
      AdvanceOneTick(f, machine);
    }

    static int HandFor(Frame f, Machine* machine, EntityRef worker) {
      var free = -1;
      for (int hand = 0; hand < HandsAtMost; hand++) {
        if (machine->Hands[hand] == worker) {
          return hand;
        }
        if (free < 0 && !IsHandHeld(f, machine, hand)) {
          free = hand;
        }
      }
      return free;
    }

    static bool IsHandHeld(Frame f, Machine* machine, int hand) {
      return machine->HandsWorkedOnTick[hand] >= f.Number - 1 && f.Exists(machine->Hands[hand]);
    }

    static void Finish(Frame f, Machine* machine) {
      machine->InRun = false;
      machine->Blocked = true;
      f.Unsafe.GetPointer<Tote>(machine->Tote)->RouteStepsDone += 1;
    }
  }
}
