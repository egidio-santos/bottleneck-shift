namespace BottleneckShift.View {
  using System;

  public static class SoundSynth {
    public const int SampleRate = 44100;
    const float TwoPi = (float)(Math.PI * 2.0);
    const float EdgeFadeSeconds = 0.004f;
    const float PeakLimit = 0.89f;

    public static float[] Buffer(float seconds) => new float[Math.Max(1, (int)(seconds * SampleRate))];

    public static void Tone(float[] buffer, float start, float seconds, float fromHz, float toHz, float[] partials, float attack, float decay,
      float gain = 1f) {
      var first = (int)(start * SampleRate);
      var count = Math.Min((int)(seconds * SampleRate), buffer.Length - first);
      var phase = 0.0;
      for (int i = 0; i < count; i++) {
        var t = (float)i / SampleRate;
        var progress = (float)i / Math.Max(1, count - 1);
        var hz = fromHz * (float)Math.Pow(toHz / fromHz, progress);
        phase += hz / SampleRate;
        var sample = 0f;
        for (int p = 0; p < partials.Length; p++) {
          sample += partials[p] * (float)Math.Sin(TwoPi * phase * (p + 1));
        }
        buffer[first + i] += gain * sample * Envelope(t, seconds, attack, decay);
      }
    }

    public static void Bell(float[] buffer, float start, float hz, float seconds, float gain = 1f) {
      var first = (int)(start * SampleRate);
      var count = Math.Min((int)(seconds * SampleRate), buffer.Length - first);
      for (int i = 0; i < count; i++) {
        var t = (float)i / SampleRate;
        var sample = (float)(Math.Sin(TwoPi * hz * t) + 0.22 * Math.Sin(TwoPi * hz * 2.76 * t) * Math.Exp(-t * 9.0) +
                             0.10 * Math.Sin(TwoPi * hz * 5.4 * t) * Math.Exp(-t * 18.0));
        buffer[first + i] += gain * sample * Envelope(t, seconds, 0.004f, seconds * 0.35f);
      }
    }

    public static void Noise(float[] buffer, float start, float seconds, float fromHz, float toHz, float attack, float decay, float gain, int seed) {
      var first = (int)(start * SampleRate);
      var count = Math.Min((int)(seconds * SampleRate), buffer.Length - first);
      var random = new Random(seed);
      float low = 0f, band = 0f;
      for (int i = 0; i < count; i++) {
        var t = (float)i / SampleRate;
        var progress = (float)i / Math.Max(1, count - 1);
        var hz = fromHz * (float)Math.Pow(toHz / fromHz, progress);
        var f = 2f * (float)Math.Sin(Math.PI * Math.Min(hz, SampleRate / 6f) / SampleRate);
        var input = (float)(random.NextDouble() * 2.0 - 1.0);
        low += f * band;
        var high = input - low - 0.9f * band;
        band += f * high;
        buffer[first + i] += gain * band * Envelope(t, seconds, attack, decay);
      }
    }

    static float Envelope(float t, float seconds, float attack, float decay) {
      var rise = t < attack ? 0.5f - 0.5f * (float)Math.Cos(Math.PI * t / attack) : 1f;
      var fall = decay > 0f ? (float)Math.Exp(-t / decay) : 1f;
      var releaseStart = seconds * 0.8f;
      var release = t > releaseStart ? 0.5f + 0.5f * (float)Math.Cos(Math.PI * (t - releaseStart) / (seconds - releaseStart)) : 1f;
      return rise * fall * release;
    }

    public static void LowPass(float[] buffer, float hz) {
      var a = 1f - (float)Math.Exp(-TwoPi * hz / SampleRate);
      var state = 0f;
      for (int i = 0; i < buffer.Length; i++) {
        state += a * (buffer[i] - state);
        buffer[i] = state;
      }
    }

    public static void Finish(float[] buffer, float targetRms) {
      RemoveDc(buffer);
      FadeEdges(buffer);
      var rms = Rms(buffer);
      var gain = rms > 0f ? targetRms / rms : 0f;
      var peak = Peak(buffer);
      if (peak * gain > PeakLimit) {
        gain = PeakLimit / peak;
      }
      for (int i = 0; i < buffer.Length; i++) {
        buffer[i] *= gain;
      }
    }

    static void RemoveDc(float[] buffer) {
      var r = 1f - TwoPi * 20f / SampleRate;
      float previousIn = 0f, previousOut = 0f;
      for (int i = 0; i < buffer.Length; i++) {
        var output = buffer[i] - previousIn + r * previousOut;
        previousIn = buffer[i];
        previousOut = output;
        buffer[i] = output;
      }
      var mean = Mean(buffer);
      for (int i = 0; i < buffer.Length; i++) {
        buffer[i] -= mean;
      }
    }

    static void FadeEdges(float[] buffer) {
      var fade = Math.Min(buffer.Length / 2, (int)(EdgeFadeSeconds * SampleRate));
      for (int i = 0; i < fade; i++) {
        var gain = 0.5f - 0.5f * (float)Math.Cos(Math.PI * i / fade);
        buffer[i] *= gain;
        buffer[buffer.Length - 1 - i] *= gain;
      }
    }

    public static float Rms(float[] buffer) {
      var sum = 0.0;
      foreach (var s in buffer) {
        sum += s * s;
      }
      return (float)Math.Sqrt(sum / buffer.Length);
    }

    public static float Peak(float[] buffer) {
      var peak = 0f;
      foreach (var s in buffer) {
        peak = Math.Max(peak, Math.Abs(s));
      }
      return peak;
    }

    public static float Mean(float[] buffer) {
      var sum = 0.0;
      foreach (var s in buffer) {
        sum += s;
      }
      return (float)(sum / buffer.Length);
    }

    public static float[] Loop(int hz, float wobbleHz, float[] partials, float targetRms) {
      var buffer = new float[SampleRate];
      for (int i = 0; i < buffer.Length; i++) {
        var t = (float)i / SampleRate;
        var sample = 0f;
        for (int p = 0; p < partials.Length; p++) {
          sample += partials[p] * (float)Math.Sin(TwoPi * hz * (p + 1) * t);
        }
        buffer[i] = sample * (0.85f + 0.15f * (float)Math.Sin(TwoPi * wobbleHz * t));
      }
      var gain = targetRms / Rms(buffer);
      for (int i = 0; i < buffer.Length; i++) {
        buffer[i] *= gain;
      }
      return buffer;
    }
  }
}
