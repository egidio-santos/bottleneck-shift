namespace BottleneckShift.View {
  using System;
  using UnityEngine;

  public enum Sound {
    PartAdded,
    ToteUp,
    ToteDown,
    Shipped,
    RunStart,
    PartDone,
    RunDone,
    BlockedReminder,
    SetupTick,
    SetupDone,
    OrderArrived,
    OrderPaid,
    OrderPaidLate,
    OrderCancelled,
    Refused,
    Dash,
    Join,
    ShiftStart,
    ThirtySeconds,
    CountdownTick,
    ShiftEnd,
    Throw,
    Catch,
    Land,
    Break,
  }

  public sealed class SoundBank {
    public const float QuietRms = 0.05f;
    public const float MediumRms = 0.08f;
    public const float LoudRms = 0.11f;
    public const float HumRms = 0.05f;
    public const int HumHz = 100;

    public static readonly int Count = Enum.GetValues(typeof(Sound)).Length;

    readonly AudioClip[] _clips = new AudioClip[Count];
    readonly float[][] _samples = new float[Count][];

    public AudioClip Hum { get; }
    public float[] HumSamples { get; }

    public SoundBank() {
      for (int i = 0; i < Count; i++) {
        var sound = (Sound)i;
        _samples[i] = Synthesize(sound);
        _clips[i] = Clip(sound.ToString(), _samples[i]);
      }
      HumSamples = SoundSynth.Loop(HumHz, 4f, new[] { 1f, 0.45f, 0.2f, 0.08f }, HumRms);
      Hum = Clip("Hum", HumSamples);
    }

    public AudioClip this[Sound sound] => _clips[(int)sound];

    public float[] SamplesOf(Sound sound) => _samples[(int)sound];

    static AudioClip Clip(string name, float[] samples) {
      var clip = AudioClip.Create(name, samples.Length, 1, SoundSynth.SampleRate, false);
      clip.hideFlags = HideFlags.DontSave;
      clip.SetData(samples, 0);
      return clip;
    }

    public void Destroy() {
      foreach (var clip in _clips) {
        UnityEngine.Object.Destroy(clip);
      }
      UnityEngine.Object.Destroy(Hum);
    }

    static float[] Synthesize(Sound sound) {
      switch (sound) {
        case Sound.PartAdded: {
          var b = SoundSynth.Buffer(0.14f);
          SoundSynth.Tone(b, 0f, 0.14f, 990f, 660f, new[] { 1f, 0.25f }, 0.003f, 0.045f);
          SoundSynth.Finish(b, QuietRms);
          return b;
        }
        case Sound.ToteUp: {
          var b = SoundSynth.Buffer(0.14f);
          SoundSynth.Tone(b, 0f, 0.14f, 260f, 560f, new[] { 1f, 0.3f, 0.1f }, 0.008f, 0.08f);
          SoundSynth.Finish(b, QuietRms);
          return b;
        }
        case Sound.ToteDown: {
          var b = SoundSynth.Buffer(0.16f);
          SoundSynth.Tone(b, 0f, 0.16f, 240f, 120f, new[] { 1f, 0.35f }, 0.005f, 0.06f);
          SoundSynth.Noise(b, 0f, 0.08f, 900f, 300f, 0.002f, 0.025f, 0.6f, 11);
          SoundSynth.Finish(b, QuietRms);
          return b;
        }
        case Sound.Shipped: {
          var b = SoundSynth.Buffer(0.3f);
          SoundSynth.Noise(b, 0f, 0.3f, 400f, 1600f, 0.03f, 0.15f, 1f, 12);
          SoundSynth.Tone(b, 0.05f, 0.2f, 330f, 495f, new[] { 1f, 0.2f }, 0.01f, 0.1f, 0.6f);
          SoundSynth.Finish(b, QuietRms);
          return b;
        }
        case Sound.RunStart: {
          var b = SoundSynth.Buffer(0.45f);
          SoundSynth.Tone(b, 0f, 0.45f, 70f, 150f, new[] { 1f, 0.5f, 0.33f, 0.25f, 0.2f }, 0.03f, 0.3f);
          SoundSynth.Tone(b, 0f, 0.06f, 1400f, 1200f, new[] { 1f }, 0.002f, 0.015f, 0.4f);
          SoundSynth.LowPass(b, 1800f);
          SoundSynth.Finish(b, MediumRms);
          return b;
        }
        case Sound.PartDone: {
          var b = SoundSynth.Buffer(0.08f);
          SoundSynth.Tone(b, 0f, 0.08f, 1760f, 1760f, new[] { 1f, 0f, 0.3f }, 0.002f, 0.014f);
          SoundSynth.Finish(b, QuietRms * 0.6f);
          return b;
        }
        case Sound.RunDone: {
          var b = SoundSynth.Buffer(0.75f);
          SoundSynth.Bell(b, 0f, 1046.5f, 0.6f);
          SoundSynth.Bell(b, 0.11f, 1318.5f, 0.64f);
          SoundSynth.Finish(b, MediumRms);
          return b;
        }
        case Sound.BlockedReminder: {
          var b = SoundSynth.Buffer(0.6f);
          SoundSynth.Bell(b, 0f, 784f, 0.3f);
          SoundSynth.Bell(b, 0.18f, 784f, 0.4f);
          SoundSynth.Finish(b, QuietRms);
          return b;
        }
        case Sound.SetupTick: {
          var b = SoundSynth.Buffer(0.06f);
          SoundSynth.Noise(b, 0f, 0.06f, 2500f, 1500f, 0.001f, 0.01f, 1f, 13);
          SoundSynth.Tone(b, 0f, 0.05f, 900f, 800f, new[] { 1f }, 0.001f, 0.012f, 0.5f);
          SoundSynth.Finish(b, QuietRms * 0.6f);
          return b;
        }
        case Sound.SetupDone: {
          var b = SoundSynth.Buffer(0.6f);
          SoundSynth.Tone(b, 0f, 0.3f, 784f, 784f, new[] { 1f, 0.3f, 0.1f }, 0.004f, 0.09f);
          SoundSynth.Tone(b, 0.08f, 0.3f, 988f, 988f, new[] { 1f, 0.3f, 0.1f }, 0.004f, 0.09f);
          SoundSynth.Tone(b, 0.16f, 0.44f, 1175f, 1175f, new[] { 1f, 0.3f, 0.1f }, 0.004f, 0.16f);
          SoundSynth.Finish(b, MediumRms);
          return b;
        }
        case Sound.OrderArrived: {
          var b = SoundSynth.Buffer(0.8f);
          SoundSynth.Bell(b, 0f, 880f, 0.45f);
          SoundSynth.Bell(b, 0.2f, 659.3f, 0.6f);
          SoundSynth.Finish(b, MediumRms);
          return b;
        }
        case Sound.OrderPaid: {
          var b = SoundSynth.Buffer(1.0f);
          var notes = new[] { 523.3f, 659.3f, 784f, 1046.5f };
          for (int i = 0; i < notes.Length; i++) {
            SoundSynth.Tone(b, i * 0.07f, i == notes.Length - 1 ? 0.75f : 0.3f, notes[i], notes[i], new[] { 1f, 0.35f, 0.15f, 0.05f }, 0.004f,
              i == notes.Length - 1 ? 0.25f : 0.1f);
          }
          SoundSynth.Noise(b, 0.2f, 0.6f, 6000f, 9000f, 0.05f, 0.2f, 0.25f, 14);
          SoundSynth.Finish(b, LoudRms);
          return b;
        }
        case Sound.OrderPaidLate: {
          var b = SoundSynth.Buffer(0.85f);
          var notes = new[] { 440f, 523.3f, 659.3f };
          for (int i = 0; i < notes.Length; i++) {
            SoundSynth.Tone(b, i * 0.1f, i == notes.Length - 1 ? 0.6f : 0.3f, notes[i], notes[i], new[] { 1f, 0.25f, 0.08f }, 0.006f,
              i == notes.Length - 1 ? 0.2f : 0.1f);
          }
          SoundSynth.Finish(b, MediumRms);
          return b;
        }
        case Sound.OrderCancelled: {
          var b = SoundSynth.Buffer(0.6f);
          SoundSynth.Tone(b, 0f, 0.25f, 311f, 300f, new[] { 1f, 0f, 0.33f, 0f, 0.2f }, 0.01f, 0.15f);
          SoundSynth.Tone(b, 0.22f, 0.38f, 233f, 220f, new[] { 1f, 0f, 0.33f, 0f, 0.2f }, 0.01f, 0.2f);
          SoundSynth.LowPass(b, 1500f);
          SoundSynth.Finish(b, MediumRms);
          return b;
        }
        case Sound.Refused: {
          var b = SoundSynth.Buffer(0.18f);
          SoundSynth.Tone(b, 0f, 0.18f, 190f, 150f, new[] { 1f, 0f, 0.3f, 0f, 0.12f }, 0.006f, 0.08f);
          SoundSynth.LowPass(b, 1200f);
          SoundSynth.Finish(b, QuietRms * 1.2f);
          return b;
        }
        case Sound.Dash: {
          var b = SoundSynth.Buffer(0.3f);
          SoundSynth.Noise(b, 0f, 0.3f, 350f, 3200f, 0.02f, 0.12f, 1f, 15);
          SoundSynth.Tone(b, 0f, 0.16f, 240f, 720f, new[] { 1f, 0.35f }, 0.004f, 0.08f, 0.45f);
          SoundSynth.Finish(b, MediumRms);
          return b;
        }
        case Sound.Join: {
          var b = SoundSynth.Buffer(0.3f);
          SoundSynth.Tone(b, 0f, 0.12f, 659.3f, 659.3f, new[] { 1f, 0.3f }, 0.004f, 0.05f);
          SoundSynth.Tone(b, 0.09f, 0.21f, 987.8f, 987.8f, new[] { 1f, 0.3f }, 0.004f, 0.08f);
          SoundSynth.Finish(b, MediumRms);
          return b;
        }
        case Sound.ShiftStart: {
          var b = SoundSynth.Buffer(1.0f);
          var square = new[] { 1f, 0f, 0.3f, 0f, 0.15f, 0f, 0.07f };
          SoundSynth.Tone(b, 0f, 0.14f, 523.3f, 523.3f, square, 0.006f, 0.08f);
          SoundSynth.Tone(b, 0.13f, 0.14f, 659.3f, 659.3f, square, 0.006f, 0.08f);
          SoundSynth.Tone(b, 0.26f, 0.14f, 784f, 784f, square, 0.006f, 0.08f);
          SoundSynth.Tone(b, 0.4f, 0.6f, 1046.5f, 1046.5f, square, 0.006f, 0.3f);
          SoundSynth.LowPass(b, 3500f);
          SoundSynth.Finish(b, LoudRms);
          return b;
        }
        case Sound.ThirtySeconds: {
          var b = SoundSynth.Buffer(0.7f);
          SoundSynth.Bell(b, 0f, 987.8f, 0.35f);
          SoundSynth.Bell(b, 0.16f, 1318.5f, 0.54f);
          SoundSynth.Finish(b, MediumRms);
          return b;
        }
        case Sound.CountdownTick: {
          var b = SoundSynth.Buffer(0.12f);
          SoundSynth.Tone(b, 0f, 0.12f, 1200f, 1150f, new[] { 1f, 0f, 0.4f }, 0.002f, 0.028f);
          SoundSynth.Finish(b, MediumRms);
          return b;
        }
        case Sound.ShiftEnd: {
          var b = SoundSynth.Buffer(1.2f);
          foreach (var hz in new[] { 220f, 277.2f, 329.6f }) {
            SoundSynth.Tone(b, 0f, 1.2f, hz, hz * 0.985f, new[] { 1f, 0.5f, 0.3f, 0.15f, 0.08f }, 0.03f, 0.7f, 0.5f);
          }
          SoundSynth.LowPass(b, 2200f);
          SoundSynth.Finish(b, LoudRms);
          return b;
        }
        case Sound.Throw: {
          var b = SoundSynth.Buffer(0.3f);
          SoundSynth.Noise(b, 0f, 0.3f, 500f, 2800f, 0.05f, 0.12f, 1f, 16);
          SoundSynth.Tone(b, 0f, 0.12f, 300f, 520f, new[] { 1f, 0.3f }, 0.004f, 0.05f, 0.35f);
          SoundSynth.Finish(b, QuietRms);
          return b;
        }
        case Sound.Catch: {
          var b = SoundSynth.Buffer(0.22f);
          SoundSynth.Tone(b, 0f, 0.12f, 220f, 140f, new[] { 1f, 0.4f, 0.15f }, 0.003f, 0.04f);
          SoundSynth.Noise(b, 0f, 0.05f, 1500f, 700f, 0.001f, 0.015f, 0.5f, 17);
          SoundSynth.Tone(b, 0.05f, 0.17f, 660f, 990f, new[] { 1f, 0.25f }, 0.004f, 0.06f, 0.55f);
          SoundSynth.Finish(b, QuietRms * 1.2f);
          return b;
        }
        case Sound.Land: {
          var b = SoundSynth.Buffer(0.3f);
          SoundSynth.Tone(b, 0f, 0.25f, 160f, 75f, new[] { 1f, 0.5f, 0.2f }, 0.002f, 0.07f);
          SoundSynth.Noise(b, 0f, 0.1f, 1400f, 400f, 0.001f, 0.03f, 0.7f, 18);
          SoundSynth.Tone(b, 0.01f, 0.12f, 1320f, 1250f, new[] { 1f, 0f, 0.4f }, 0.001f, 0.025f, 0.3f);
          SoundSynth.Finish(b, MediumRms);
          return b;
        }
        case Sound.Break: {
          var b = SoundSynth.Buffer(0.9f);
          SoundSynth.Noise(b, 0f, 0.7f, 3500f, 700f, 0.002f, 0.16f, 1f, 19);
          SoundSynth.Tone(b, 0f, 0.35f, 120f, 50f, new[] { 1f, 0.6f, 0.3f }, 0.002f, 0.1f, 0.9f);
          var clatter = new[] { 2310f, 1730f, 2890f, 1510f, 2460f, 1980f, 3150f };
          for (int i = 0; i < clatter.Length; i++) {
            SoundSynth.Tone(b, 0.04f + i * 0.07f + (i % 2) * 0.02f, 0.1f, clatter[i], clatter[i] * 0.97f, new[] { 1f, 0f, 0.5f, 0f, 0.25f }, 0.001f, 0.022f,
              0.5f - i * 0.05f);
          }
          SoundSynth.LowPass(b, 6000f);
          SoundSynth.Finish(b, LoudRms);
          return b;
        }
        default:
          throw new ArgumentOutOfRangeException(nameof(sound), sound, null);
      }
    }
  }
}
