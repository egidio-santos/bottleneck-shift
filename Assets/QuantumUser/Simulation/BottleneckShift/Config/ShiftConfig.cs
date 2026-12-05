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

    public int QuantityFor(int workerCount) => Math.Max(0, ByWorkerCount.Pick(QuantityByWorkerCount, workerCount, 1));

    public bool IsInScheduleFor(int workerCount) => QuantityFor(workerCount) > 0;
  }

  public partial class ShiftConfig : AssetObject {
    public AssetRef<FloorConfig> Floor;
    public AssetRef<WorkerConfig> Worker;
    public FP ShiftLengthSeconds = 240;
    public int ToteLimit = 6;
    public PartTypeSpec[] PartTypes = Array.Empty<PartTypeSpec>();
    public int[] InitialSetUpFor = Array.Empty<int>();
    public OrderSpec[] OrderSchedule = Array.Empty<OrderSpec>();
    public FP OrderPriceFallSeconds = 20;
    public long WageCentsPerWorkerMinute = 600;
    public long PowerCentsPerMinute = 600;
    public long CarryingCostCentsPerPartMinute = 300;
    public long[] ProfitTargetCentsByWorkerCount = { 60000 };
    public AssetRef<EntityView> ToteView;

    public long ProfitTargetCentsFor(int workerCount) => ByWorkerCount.Pick(ProfitTargetCentsByWorkerCount, workerCount, 0L);
  }
}
