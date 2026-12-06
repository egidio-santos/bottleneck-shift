namespace BottleneckShift.View {
  using Quantum;

  public enum MachineMood {
    Empty,
    Ready,
    WrongParts,
    NeedsSetup,
    SettingUp,
    Running,
    Paused,
    Blocked
  }

  public struct MachineReading {
    public const int MaxHands = MachineRuns.HandsAtMost;

    public MachineMood Mood;
    public int MachineIndex;
    public bool HandOperated;
    public int SetUpFor;
    public int TotePartType;
    public float SetupProgress;
    public bool SetupHeadsForTote;
    public int Parts;
    public int PartsDone;
    public float PartProgress;
    public float RunProgress;
    public int HandsHeld;
    public PlayerRef FirstHand;
    public PlayerRef SecondHand;
    public int ProcessTicks;
    public int SetupTicks;
    public int TicksPerSecond;

    public bool HasTote => TotePartType >= 0;

    public PlayerRef Hand(int index) => index == 0 ? FirstHand : SecondHand;

    public static unsafe MachineReading Read(Frame f, EntityRef entity, ShiftConfig shift) {
      var machine = f.Unsafe.GetPointer<Machine>(entity);
      var hasTote = f.TryGet<Tote>(machine->Tote, out var tote);
      var reading = new MachineReading {
        MachineIndex = machine->MachineIndex,
        HandOperated = machine->HandOperated,
        SetUpFor = machine->SetUpFor,
        TotePartType = hasTote ? tote.PartType : -1,
        SetupProgress = machine->SetupProgress.AsFloat,
        ProcessTicks = machine->ProcessTimeTicks,
        SetupTicks = machine->SetupTimeTicks,
        TicksPerSecond = f.UpdateRate,
      };
      reading.SetupHeadsForTote = hasTote && machine->SetupTowards == tote.PartType;
      reading.Mood = MoodOf(f, machine, shift, hasTote, tote);
      if (machine->InRun) {
        reading.Parts = machine->RunParts;
        reading.PartsDone = machine->RunPartsDone;
        reading.PartProgress = machine->PartProgress.AsFloat;
        reading.RunProgress = machine->RunProgress.AsFloat;
      } else if (hasTote) {
        reading.Parts = tote.PartCount;
        reading.PartsDone = machine->Blocked ? tote.PartCount : 0;
        reading.RunProgress = machine->Blocked ? 1f : 0f;
      }
      for (int hand = 0; hand < MaxHands; hand++) {
        var worker = machine->Hands[hand];
        if (machine->HandsWorkedOnTick[hand] < f.Number - 1 || !f.TryGet<Worker>(worker, out var holder)) {
          continue;
        }
        if (reading.HandsHeld == 0) {
          reading.FirstHand = holder.Player;
        } else {
          reading.SecondHand = holder.Player;
        }
        reading.HandsHeld++;
      }
      return reading;
    }

    static unsafe MachineMood MoodOf(Frame f, Machine* machine, ShiftConfig shift, bool hasTote, Tote tote) {
      if (machine->InRun) {
        return !machine->HandOperated || machine->RunAdvancedOnTick >= f.Number - 1 ? MachineMood.Running : MachineMood.Paused;
      }
      if (machine->Blocked) {
        return MachineMood.Blocked;
      }
      if (!hasTote) {
        return MachineMood.Empty;
      }
      var route = shift.PartTypes[tote.PartType].Route;
      var atThisStep = tote.RouteStepsDone < route.Length && route[tote.RouteStepsDone] == machine->MachineIndex;
      if (!atThisStep) {
        return MachineMood.WrongParts;
      }
      if (machine->SetUpFor != tote.PartType) {
        return machine->SetupAdvancedOnTick >= f.Number - 1 ? MachineMood.SettingUp : MachineMood.NeedsSetup;
      }
      return MachineMood.Ready;
    }
  }
}
