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
    public FP ProcessSeconds;
    public FP SetupSeconds;
    public AssetRef<EntityView> View;
  }

  public partial class FloorConfig : AssetObject {
    public FPVector2 Size = new FPVector2(16, 9);
    public FP EdgeThickness = 1;
    public FP ToteSize = FP._0_50 + FP._0_10;
    public StationSpec[] Stations = Array.Empty<StationSpec>();
    public FPVector2[] WorkerStartPoints = Array.Empty<FPVector2>();
  }
}
