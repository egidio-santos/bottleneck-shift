namespace BottleneckShift.View {
  using UnityEngine;

  public sealed class StackLight {
    const float LampSize = 0.17f;
    const float PoleHeight = 0.12f;
    const float SlowBlinkPerSecond = 1.1f;
    const float PulsePerSecond = 0.6f;

    readonly Renderer _green;
    readonly Renderer _amber;
    readonly Renderer _red;
    MachineMood _shown = (MachineMood)(-1);
    int _phase = -1;

    public StackLight(Transform parent, Vector3 basePosition) {
      var root = Shapes.Group(parent, "Stack light");
      root.localPosition = basePosition;
      Shapes.Box(root, "Pole", new Vector3(0f, PoleHeight / 2f, 0f), new Vector3(0.04f, PoleHeight, 0.04f), Look.MachineTrim);
      _green = Lamp(root, 0, Look.LampGreen);
      _amber = Lamp(root, 1, Look.LampAmber);
      _red = Lamp(root, 2, Look.LampRed);
    }

    static Renderer Lamp(Transform root, int level, Color color) {
      var y = PoleHeight + LampSize * (level + 0.5f);
      return Shapes.Box(root, "Lamp", new Vector3(0f, y, 0f), new Vector3(LampSize, LampSize * 0.95f, LampSize), Look.Darker(color, 0.25f));
    }

    public void Show(MachineMood mood, float time) {
      var blinkOn = StationVisual.Blink(time, SlowBlinkPerSecond);
      var pulse = StationVisual.Wave(time, PulsePerSecond);
      var animated = mood == MachineMood.Ready || mood == MachineMood.Paused || mood == MachineMood.NeedsSetup || mood == MachineMood.Blocked;
      var phase = mood == MachineMood.Blocked ? Mathf.RoundToInt(pulse * 12f) : blinkOn ? 1 : 0;
      if (mood == _shown && (!animated || phase == _phase)) {
        return;
      }
      _shown = mood;
      _phase = phase;
      Set(_green, Look.LampGreen, mood == MachineMood.Running ? 1f : (mood == MachineMood.Ready || mood == MachineMood.Paused) && blinkOn ? 1f : 0f);
      Set(_amber, Look.LampAmber, mood == MachineMood.SettingUp ? 1f : mood == MachineMood.NeedsSetup && blinkOn ? 1f : 0f);
      Set(_red, Look.LampRed, mood == MachineMood.Blocked ? 0.35f + 0.65f * phase / 12f : mood == MachineMood.WrongParts ? 0.7f : 0f);
    }

    static void Set(Renderer lamp, Color color, float level) {
      Shapes.Paint(lamp, Color.Lerp(Look.Darker(color, 0.25f), color, level));
    }
  }
}
