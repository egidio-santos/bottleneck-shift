namespace Quantum {
  using Photon.Deterministic;

  public partial class WorkerConfig : AssetObject {
    public FP Radius = FP._0_25 + FP._0_10;
    public FP Mass = 1;
    public FP Speed = 4;
    public FP DashSpeed = 10;
    public FP DashSeconds = FP._0_10 + FP._0_05;
    public FP DashCooldownSeconds = FP._0_75;
    public FP Reach = FP._0_75 + FP._0_10;
    public FP FacingConeCos = FP._0_50;
    public FP CarryOffset = FP._0_50;
    public FP SetDownGap = FP._0_05;
    public FP ThrowAimSeconds = FP._0_20;
    public FP ThrowRange = 5;
    public FP ThrowSpeed = 9;
    public FP ThrowMinFlightSeconds = FP._0_10 + FP._0_05;
    public FP ThrowAssistConeDegrees = 25;
    public FP CatchRadius = FP._0_60;
    public AssetRef<EntityView> View;
  }
}
