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
    public int Quantity;
    public FP ArrivalSeconds;
    public FP DueSeconds;
    public long PricePerPartCents;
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
    public int[] OrderQuantityPercentByWorkerCount = { 100, 100, 115, 130 };
    public long WageCentsPerWorkerMinute = 600;
    public long PowerCentsPerMinute = 600;
    public long CarryingCostCentsPerPartMinute = 300;
    public long ProfitTargetCents = 60000;
    public AssetRef<EntityView> ToteView;

    public int OrderQuantityPercent(int workerCount) {
      if (OrderQuantityPercentByWorkerCount.Length == 0) {
        return 100;
      }
      var index = Math.Clamp(workerCount, 1, OrderQuantityPercentByWorkerCount.Length) - 1;
      return OrderQuantityPercentByWorkerCount[index];
    }

    public static int ScaleQuantity(int baseQuantity, int percent) {
      return Math.Max(1, (baseQuantity * percent + 50) / 100);
    }
  }
}
