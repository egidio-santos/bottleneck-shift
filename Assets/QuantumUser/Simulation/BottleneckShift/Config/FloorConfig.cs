namespace Quantum {
  using System;
  using Photon.Deterministic;

  [Serializable]
  public class StationSpec {
    public string Name;
    public StationKind Kind;
    public FPVector2 Position;
    public FPVector2 Size;
    public FPVector2 Front;
    public int PartType;
    public bool HandOperated;
    public FP[] ProcessSecondsByWorkerCount = Array.Empty<FP>();
    public FP[] SetupSecondsByWorkerCount = Array.Empty<FP>();
    public AssetRef<EntityView> View;

    public FP ProcessSecondsFor(int workerCount) => ByWorkerCount.Pick(ProcessSecondsByWorkerCount, workerCount, FP._0);

    public FP SetupSecondsFor(int workerCount) => ByWorkerCount.Pick(SetupSecondsByWorkerCount, workerCount, FP._0);
  }

  public partial class FloorConfig : AssetObject {
    public FPVector2 Size = new FPVector2(16, 9);
    public FP EdgeThickness = 1;
    public FP ToteSize = FP._0_50 + FP._0_10;
    public StationSpec[] Stations = Array.Empty<StationSpec>();
    public FPVector2[] WorkerStartPoints = Array.Empty<FPVector2>();
  }
}
