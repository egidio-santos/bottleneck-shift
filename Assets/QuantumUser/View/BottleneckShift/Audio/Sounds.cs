namespace BottleneckShift.View {
  using UnityEngine;

  public sealed class Sounds {
    const int Voices = 8;
    const int MaxSameSound = 2;
    const float MinGapSeconds = 0.05f;
    const float PanPerMetre = 0.07f;
    const float MaxPan = 0.6f;

    readonly SoundBank _bank;
    readonly AudioSource[] _voices = new AudioSource[Voices];
    readonly Sound[] _voiceSound = new Sound[Voices];
    readonly float[] _lastPlayed = new float[SoundBank.Count];
    readonly Transform _root;

    public readonly int[] Plays = new int[SoundBank.Count];
    public int Skipped { get; private set; }

    public float MasterVolume { get; set; } = 1f;
    public bool Muted { get; set; }

    public float Level => Muted ? 0f : Mathf.Clamp01(MasterVolume);

    public SoundBank Bank => _bank;

    public Sounds(Transform parent, SoundBank bank) {
      _bank = bank;
      _root = Shapes.Group(parent, "Sounds");
      for (int i = 0; i < Voices; i++) {
        var source = _root.gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.loop = false;
        _voices[i] = source;
      }
      for (int i = 0; i < _lastPlayed.Length; i++) {
        _lastPlayed[i] = float.NegativeInfinity;
      }
    }

    public AudioSource CreateLoop(string name) {
      var go = new GameObject(name);
      go.transform.SetParent(_root, false);
      var source = go.AddComponent<AudioSource>();
      source.playOnAwake = false;
      source.spatialBlend = 0f;
      source.loop = true;
      source.clip = _bank.Hum;
      return source;
    }

    public void Play(Sound sound, float pitch = 1f, float volume = 1f) => PlayAt(sound, float.NaN, pitch, volume);

    public void PlayAt(Sound sound, float worldX, float pitch = 1f, float volume = 1f) {
      var now = Time.unscaledTime;
      var index = (int)sound;
      Plays[index]++;
      if (Level <= 0f || now - _lastPlayed[index] < MinGapSeconds || Playing(sound) >= MaxSameSound) {
        Skipped++;
        return;
      }
      var voice = FreeVoice();
      if (voice < 0) {
        Skipped++;
        return;
      }
      _lastPlayed[index] = now;
      var source = _voices[voice];
      source.clip = _bank[sound];
      source.pitch = pitch;
      source.volume = Mathf.Clamp01(volume) * Level;
      source.panStereo = float.IsNaN(worldX) ? 0f : Mathf.Clamp(worldX * PanPerMetre, -MaxPan, MaxPan);
      _voiceSound[voice] = sound;
      source.Play();
    }

    int Playing(Sound sound) {
      var count = 0;
      for (int i = 0; i < Voices; i++) {
        if (_voices[i].isPlaying && _voiceSound[i] == sound) {
          count++;
        }
      }
      return count;
    }

    int FreeVoice() {
      for (int i = 0; i < Voices; i++) {
        if (!_voices[i].isPlaying) {
          return i;
        }
      }
      return -1;
    }

    public int VoicesPlaying {
      get {
        var count = 0;
        foreach (var voice in _voices) {
          if (voice.isPlaying) {
            count++;
          }
        }
        return count;
      }
    }

    public void StopAll() {
      foreach (var source in _root.GetComponentsInChildren<AudioSource>(true)) {
        source.Stop();
      }
    }

    public void ResetCounts() {
      System.Array.Clear(Plays, 0, Plays.Length);
      Skipped = 0;
    }
  }
}
