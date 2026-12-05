namespace Quantum {
  using System;
  using Photon.Deterministic;

  [Serializable]
  public class PartTypeSpec {
    public string Name;
    public long RawMaterialCostCents;
    public int[] Route;
  }

  [Serializable]
  public class OrderSpec {
    public int PartType;
    public int[] QuantityByWorkerCount = { 1 };
    public FP ArrivalSeconds;
    public FP DueSeconds;
    public long PricePerPartCents;

    public int QuantityFor(int workerCount) {
      if (QuantityByWorkerCount == null || QuantityByWorkerCount.Length == 0) {
        return 1;
      }
      return Math.Max(1, QuantityByWorkerCount[Math.Clamp(workerCount, 1, QuantityByWorkerCount.Length) - 1]);
    }
  }

  public partial class ShiftConfig : AssetObject {
    public AssetRef<FloorConfig> Floor;
    public AssetRef<WorkerConfig> Worker;
    public FP ShiftLengthSeconds = 300;
    public int ToteLimit = 6;
    public PartTypeSpec[] PartTypes = Array.Empty<PartTypeSpec>();
    public int[] InitialSetUpFor = Array.Empty<int>();
    public OrderSpec[] OrderSchedule = Array.Empty<OrderSpec>();
    public FP OrderPriceFallSeconds = 60;
    public long WageCentsPerWorkerMinute = 600;
    public long PowerCentsPerMinute = 600;
    public long CarryingCostCentsPerPartMinute = 300;
    public long ProfitTargetCents = 60000;
    public AssetRef<EntityView> ToteView;
  }
}
