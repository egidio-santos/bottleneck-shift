namespace BottleneckShift.View {
  using UnityEngine;

  public sealed class ShiftPause {
    public bool Paused { get; private set; }

    public void Set(bool paused) {
      if (Paused == paused) {
        return;
      }
      Paused = paused;
      Time.timeScale = paused ? 0f : 1f;
      AudioListener.pause = paused;
    }
  }
}
