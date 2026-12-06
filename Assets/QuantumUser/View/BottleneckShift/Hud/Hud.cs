namespace BottleneckShift.View {
  using Quantum;
  using UnityEngine;

  public sealed class Hud {
    const int CountdownFrom = 10;
    const int WarningAt = 30;
    const float ReportDelaySeconds = 0.9f;

    readonly ScreenText _text;
    readonly Sounds _sounds;
    readonly TopBar _topBar;
    readonly OrdersStrip _orders;
    readonly ClockPanel _clock;
    readonly CashGauge _cashGauge;
    readonly OrderCards _orderCards;
    readonly OrderBoard _board;
    readonly CashCount _cash = new CashCount();
    readonly Banner _orderBanner;
    readonly Banner _seatNotice;
    readonly LobbyPanel _lobby;
    readonly ShiftReportPanel _report;
    readonly Callout _big;
    readonly Callout _countdown;
    readonly Callout _notice;
    readonly CashFlyers _flyers;
    readonly System.Action<long> _land;
    int _secondsSeen = -1;
    int _joinedSeen = -1;
    float _reportAt = float.PositiveInfinity;
    bool _clean;

    public Hud(UiKit ui, ScreenText text, Sounds sounds) {
      _text = text;
      _sounds = sounds;
      _topBar = new TopBar(ui, text);
      _orders = new OrdersStrip(ui, text);
      _clock = new ClockPanel(ui, text);
      _cashGauge = new CashGauge(ui, text);
      _orderCards = new OrderCards(ui, text);
      _board = new OrderBoard(sounds);
      _orderBanner = new Banner(ui, new Vector2(0.5f, 0f), new Vector2(0f, 130f));
      _big = new Callout(ui, "Big callout", 150, new Vector2(0f, -60f), 1f);
      _countdown = new Callout(ui, "Countdown", 260, new Vector2(0f, -40f), 0.55f);
      _notice = new Callout(ui, "Notice", 72, new Vector2(0f, -20f), 1f);
      _flyers = new CashFlyers(ui);
      _land = cents => _cash.Land(cents);
      _lobby = new LobbyPanel(ui, text);
      _report = new ShiftReportPanel(ui, text);
      _seatNotice = new Banner(ui, new Vector2(0.5f, 0f), new Vector2(0f, 45f));
    }

    public TopBar TopBar => _topBar;

    Vector3 CashScreenPoint => _clean ? _cashGauge.CashScreenPoint : _topBar.CashScreenPoint;

    public void Update(Frame f, QuantumGame game, LocalPlayerSeats seats, bool skipPressed, ViewMode mode) {
      var time = Time.time;
      var deltaTime = Time.deltaTime;
      var g = ShiftGlobals.Read(f);
      var phase = g.Phase;
      _clean = mode == ViewMode.Clean;
      CueJoins(g);
      CueClock(f, g);
      var clock = ClockReading.Read(f);
      _cash.Update(f, deltaTime);
      _board.Update(f, time);
      _topBar.Show(!_clean);
      _orders.Show(!_clean);
      _clock.Show(_clean);
      _cashGauge.Show(_clean);
      _orderCards.Show(_clean);
      if (_clean) {
        _clock.Update(clock, time, deltaTime);
        _cashGauge.Update(_cash, time, deltaTime);
        _orderCards.Update(_board, time, deltaTime);
      } else {
        _topBar.Update(clock, _cash, time, deltaTime);
        _orders.Update(_board, ShiftAssets.Shift(f), time, deltaTime);
      }
      _orderBanner.Update();
      _big.Update();
      _countdown.Update();
      _notice.Update();
      _flyers.Update(CashScreenPoint, _land);
      _lobby.Update(f, game, seats, phase == ShiftPhase.Lobby, mode);
      if (phase == ShiftPhase.Ended && skipPressed) {
        _reportAt = Mathf.Min(_reportAt, Time.unscaledTime);
      }
      _report.Update(f, phase == ShiftPhase.Ended && Time.unscaledTime >= _reportAt);
      UpdateSeatNotice(game, seats);
    }

    void CueJoins(_globals_ g) {
      var joined = CountBits(g.JoinedPlayers);
      if (_joinedSeen >= 0 && joined > _joinedSeen) {
        _sounds.Play(Sound.Join);
      }
      _joinedSeen = joined;
    }

    static int CountBits(int value) {
      var count = 0;
      for (; value != 0; value &= value - 1) {
        count++;
      }
      return count;
    }

    void CueClock(Frame f, _globals_ g) {
      var seconds = Mathf.Max(0, (g.ShiftLengthTicks - g.ClockTicks + f.UpdateRate - 1) / f.UpdateRate);
      var previous = _secondsSeen;
      _secondsSeen = seconds;
      if (g.Phase != ShiftPhase.Running || previous < 0 || seconds >= previous) {
        return;
      }
      if (seconds == WarningAt) {
        _sounds.Play(Sound.ThirtySeconds);
        _notice.Show(_text["banner.thirty"], Look.Warn, 2.2f);
      }
      if (seconds >= 1 && seconds <= CountdownFrom) {
        _sounds.Play(Sound.CountdownTick, seconds <= 3 ? 1.5f : 1f + (CountdownFrom - seconds) * 0.03f);
        _countdown.Show(seconds.ToString(), seconds <= 3 ? Look.Bad : Look.Warn, 0.95f);
      }
    }

    public void OnPhaseChanged(ShiftPhase phase) {
      switch (phase) {
        case ShiftPhase.Running:
          ResetCounts();
          _sounds.Play(Sound.ShiftStart);
          _big.Show(_text["banner.go"], Look.Good, 1.4f);
          _reportAt = float.PositiveInfinity;
          break;
        case ShiftPhase.Ended:
          _flyers.LandAll(_land);
          _countdown.Hide();
          _sounds.Play(Sound.ShiftEnd);
          _big.Show(_text["banner.timeUp"], Look.Text, ReportDelaySeconds + 0.4f);
          _reportAt = Time.unscaledTime + ReportDelaySeconds;
          break;
        default:
          _big.Hide();
          ResetCounts();
          _reportAt = float.PositiveInfinity;
          break;
      }
    }

    void ResetCounts() {
      _cash.Reset();
      _board.Reset();
      _orders.Reset();
      _orderCards.Reset();
    }

    void UpdateSeatNotice(QuantumGame game, LocalPlayerSeats seats) {
      for (int slot = 0; slot < LocalPlayerSeats.MaxSeats; slot++) {
        var seat = seats[slot];
        if (seat != null && seat.IsDeviceLost && LocalPlayerSeats.TryGetPlayer(game, slot, out var player)) {
          _seatNotice.Hold(_text.Format("hud.seatLost", Look.PlayerNumber(player)), Look.Warn);
          return;
        }
      }
      _seatNotice.Release();
    }

    public void ShowOrderPaid(long amountCents, bool late, Vector3 dockScreenPoint) {
      _sounds.Play(late ? Sound.OrderPaidLate : Sound.OrderPaid);
      _orderBanner.Flash(_text.Format(late ? "banner.paidLate" : "banner.paid", _text.Euros(amountCents)), late ? Look.Warn : Look.Good);
      _cash.Hold(amountCents);
      _flyers.Launch(dockScreenPoint, _text.Format("popup.paid", _text.Euros(amountCents)), late ? Look.Warn : Look.Good, amountCents);
    }

    public void ShowOrderCancelled(Frame f, Order order) {
      _sounds.Play(Sound.OrderCancelled);
      var partName = _text.PartType(ShiftAssets.Shift(f).PartTypes[order.PartType].Name);
      _orderBanner.Flash(_text.Format("banner.cancelled", order.Quantity, partName), Look.Bad);
    }

    public void ShowNotice(string message) => _notice.Show(message, Look.Text, 1.6f);
  }
}
