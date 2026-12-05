namespace BottleneckShift.View {
  using Quantum;
  using UnityEngine;

  public sealed class Hud {
    readonly ScreenText _text;
    readonly TopBar _topBar;
    readonly OrdersStrip _orders;
    readonly Banner _orderBanner;
    readonly Banner _seatNotice;
    readonly LobbyPanel _lobby;
    readonly ShiftReportPanel _report;

    public Hud(UiKit ui, ScreenText text) {
      _text = text;
      _topBar = new TopBar(ui, text);
      _orders = new OrdersStrip(ui, text);
      _orderBanner = new Banner(ui, new Vector2(0.5f, 0f), new Vector2(0f, 130f));
      _lobby = new LobbyPanel(ui, text);
      _report = new ShiftReportPanel(ui, text);
      _seatNotice = new Banner(ui, new Vector2(0.5f, 0f), new Vector2(0f, 45f));
    }

    public void Update(Frame f, QuantumGame game, LocalPlayerSeats seats) {
      var phase = ShiftGlobals.Read(f).Phase;
      _topBar.Update(f);
      _orders.Update(f);
      _orderBanner.Update();
      _lobby.Update(f, game, seats, phase == ShiftPhase.Lobby);
      _report.Update(f, phase == ShiftPhase.Ended);
      UpdateSeatNotice(game, seats);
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

    public void ShowOrderPaid(long amountCents, bool late) {
      _orderBanner.Flash(_text.Format(late ? "banner.paidLate" : "banner.paid", _text.Euros(amountCents)), late ? Look.Warn : Look.Good);
    }

    public void ShowOrderCancelled(Frame f, Order order) {
      var partName = _text.PartType(ShiftAssets.Shift(f).PartTypes[order.PartType].Name);
      _orderBanner.Flash(_text.Format("banner.cancelled", order.Quantity, partName), Look.Bad);
    }
  }
}
