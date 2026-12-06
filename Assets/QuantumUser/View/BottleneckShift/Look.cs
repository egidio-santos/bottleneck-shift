namespace BottleneckShift.View {
  using Quantum;
  using UnityEngine;

  public static class Look {
    public const float EdgeThickness = 0.4f;
    public const float RackHeight = 1.3f;
    public const float MachineHeight = 1.0f;
    public const float DockHeight = 0.5f;
    public const float ShelfHeight = 0.75f;
    public const float ToteHeight = 0.4f;
    public const float CarryHeight = 0.55f;
    public const float WorkerHeight = 1.3f;

    public const int BodyTextSize = 38;
    public const int TitleTextSize = 46;
    public const int BigTextSize = 64;

    public static readonly Color Floor = new Color(0.42f, 0.44f, 0.46f);
    public static readonly Color FloorEdge = new Color(0.20f, 0.22f, 0.25f);
    public static readonly Color FloorLines = new Color(0.50f, 0.52f, 0.54f);
    public static readonly Color MachineIdle = new Color(0.55f, 0.60f, 0.66f);
    public static readonly Color MachineSetup = new Color(0.95f, 0.70f, 0.15f);
    public static readonly Color MachineRun = new Color(0.30f, 0.72f, 0.40f);
    public static readonly Color MachineBlocked = new Color(0.90f, 0.18f, 0.15f);
    public static readonly Color FrontMark = new Color(0.98f, 0.85f, 0.20f);
    public static readonly Color Dock = new Color(0.18f, 0.45f, 0.30f);
    public static readonly Color Shelf = new Color(0.56f, 0.40f, 0.24f);
    public static readonly Color ShelfSpot = new Color(0.93f, 0.86f, 0.70f);
    public static readonly Color PipDone = new Color(0.97f, 0.97f, 0.97f);
    public static readonly Color PipOpen = new Color(0.15f, 0.15f, 0.17f);
    public static readonly Color Finished = new Color(0.40f, 0.95f, 0.45f);
    public static readonly Color TargetBacking = new Color(0.04f, 0.04f, 0.05f);
    public static readonly Color RawSteel = new Color(0.30f, 0.31f, 0.34f);
    public static readonly Color SawnSteel = new Color(0.60f, 0.62f, 0.66f);
    public static readonly Color MilledSteel = new Color(0.88f, 0.90f, 0.94f);
    public static readonly Color MachineTrim = new Color(0.32f, 0.35f, 0.40f);
    public static readonly Color Blade = new Color(0.80f, 0.82f, 0.86f);
    public static readonly Color OvenDoor = new Color(0.18f, 0.16f, 0.16f);
    public static readonly Color OvenGlow = new Color(1.00f, 0.45f, 0.10f);
    public static readonly Color Puff = new Color(0.75f, 0.75f, 0.78f);
    public static readonly Color LampGreen = new Color(0.25f, 1.00f, 0.35f);
    public static readonly Color LampAmber = new Color(1.00f, 0.72f, 0.10f);
    public static readonly Color LampRed = new Color(1.00f, 0.22f, 0.18f);
    public static readonly Color PadCarry = new Color(0.30f, 0.68f, 0.22f);
    public static readonly Color PadUse = new Color(0.18f, 0.45f, 0.92f);
    public static readonly Color PadDash = new Color(0.85f, 0.22f, 0.2f);
    public static readonly Color KeyCap = new Color(0.88f, 0.89f, 0.92f);
    public static readonly Color KeyText = new Color(0.08f, 0.09f, 0.11f);

    public static readonly Color Text = new Color(0.97f, 0.97f, 0.97f);
    public static readonly Color TextDim = new Color(0.72f, 0.74f, 0.78f);
    public static readonly Color RefusalText = new Color(0.86f, 0.78f, 0.66f);
    public static readonly Color Good = new Color(0.45f, 0.95f, 0.50f);
    public static readonly Color Warn = new Color(1.00f, 0.75f, 0.25f);
    public static readonly Color Bad = new Color(1.00f, 0.40f, 0.35f);
    public static readonly Color Panel = new Color(0.07f, 0.08f, 0.10f, 0.92f);
    public static readonly Color PanelSolid = new Color(0.07f, 0.08f, 0.10f, 1f);
    public static readonly Color PanelDim = new Color(0.22f, 0.24f, 0.27f, 1f);
    public static readonly Color MenuShade = new Color(0f, 0f, 0f, 0.5f);
    public static readonly Color BarBack = new Color(0.15f, 0.16f, 0.18f, 1f);
    public static readonly Color UrgentPanel = new Color(0.42f, 0.27f, 0.04f, 0.95f);
    public static readonly Color UrgentPanelFinal = new Color(0.50f, 0.08f, 0.06f, 0.95f);
    public static readonly Color ArrivalFlash = new Color(0.85f, 0.85f, 0.90f, 1f);
    public static readonly Color IconTile = new Color(0.16f, 0.17f, 0.20f, 1f);
    public static readonly Color IconDim = new Color(0.45f, 0.47f, 0.50f, 1f);
    public static readonly Color EmptyTrack = new Color(0.30f, 0.32f, 0.36f, 1f);
    public static readonly Color HandIdle = new Color(0.55f, 0.57f, 0.62f, 1f);
    public static readonly Color Gold = new Color(1.00f, 0.82f, 0.20f);
    public static readonly Color PanelGhost = new Color(0.07f, 0.08f, 0.10f, 0.55f);

    static readonly Color[] PlayerColors = {
      new Color(0.95f, 0.26f, 0.21f),
      new Color(0.20f, 0.55f, 1.00f),
      new Color(0.25f, 0.85f, 0.30f),
      new Color(1.00f, 0.90f, 0.15f),
    };

    static readonly Color[] PartTypeColors = {
      new Color(1.00f, 0.55f, 0.10f),
      new Color(0.70f, 0.35f, 0.95f),
      new Color(0.10f, 0.80f, 0.80f),
      new Color(0.95f, 0.40f, 0.70f),
    };

    public static Color Player(PlayerRef player) => PlayerColors[PlayerIndex(player) % PlayerColors.Length];

    public static int PlayerIndex(PlayerRef player) => (int)player;

    public static int PlayerNumber(PlayerRef player) => PlayerIndex(player) + 1;

    public static Color PartType(int partType) => PartTypeColors[Mathf.Abs(partType) % PartTypeColors.Length];

    static readonly float[] HumPitches = { 1.26f, 1.0f, 0.79f, 1.12f };

    public static float HumPitch(int machineIndex) => HumPitches[Mathf.Abs(machineIndex) % HumPitches.Length];

    public static Color Darker(Color color, float factor) => new Color(color.r * factor, color.g * factor, color.b * factor, color.a);

    public static Vector3 World(Photon.Deterministic.FPVector2 position, float height) => new Vector3(position.X.AsFloat, height, position.Y.AsFloat);

    public static Vector2 Flat(Photon.Deterministic.FPVector2 position) => new Vector2(position.X.AsFloat, position.Y.AsFloat);

    public static float Yaw(Vector2 facing) => Mathf.Atan2(facing.x, facing.y) * Mathf.Rad2Deg;
  }
}
