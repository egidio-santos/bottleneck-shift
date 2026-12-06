namespace BottleneckShift.View {
  using Quantum;
  using UnityEngine;

  public sealed class CashCount {
    const float CountUpPerSecond = 4f;
    const float FlashFadePerSecond = 1.5f;

    long _heldCents;
    float _countingCents;

    public long ShownCents { get; private set; }
    public long TargetCents { get; private set; }
    public bool TargetReached { get; private set; }
    public float Flash { get; private set; }
    public int Landings { get; private set; }

    public void Hold(long cents) => _heldCents += cents;

    public void Land(long cents) {
      _heldCents -= cents;
      _countingCents += cents;
      Flash = 1f;
      Landings++;
    }

    public void Reset() {
      _heldCents = 0;
      _countingCents = 0f;
    }

    public void Update(Frame f, float deltaTime) {
      var g = ShiftGlobals.Read(f);
      _countingCents = Mathf.MoveTowards(_countingCents, 0f, Mathf.Max(100f, _countingCents * CountUpPerSecond) * deltaTime);
      ShownCents = g.Money.NetProfitCents - _heldCents - (long)_countingCents;
      Flash = Mathf.MoveTowards(Flash, 0f, deltaTime * FlashFadePerSecond);
      TargetCents = g.ProfitTargetCents;
      TargetReached = g.ProfitTargetReached && g.Phase != ShiftPhase.Lobby;
    }
  }
}
