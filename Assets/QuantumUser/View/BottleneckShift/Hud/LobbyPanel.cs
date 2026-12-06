namespace BottleneckShift.View {
  using Quantum;
  using UnityEngine;
  using UnityEngine.UI;

  public sealed class LobbyPanel {
    const float Width = 1700f;
    const float RowHeight = 44f;
    const float ActionColumnWidth = 650f;
    const float DeviceColumnWidth = 340f;
    const float SeatBoxWidth = 330f;
    const float SeatBoxHeight = 98f;
    const float ViewPillWidth = 300f;
    const float ViewPillHeight = 52f;
    const float ViewPillGap = 16f;

    sealed class SeatBox {
      public Image Background;
      public Text Player;
      public Text Device;
    }

    readonly ScreenText _text;
    readonly RectTransform _root;
    readonly Text _goal;
    readonly Text _footer;
    readonly SeatBox[] _seatBoxes = new SeatBox[LocalPlayerSeats.MaxSeats];
    readonly Image[] _viewPills = new Image[2];
    readonly Text[] _viewWords = new Text[2];

    public LobbyPanel(UiKit ui, ScreenText text) {
      _text = text;
      var background = UiKit.Box(ui.Hud, "Lobby", Look.PanelSolid);
      _root = UiKit.Place(background.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -HudLayout.Bottom - 14f), new Vector2(Width, 700f));

      var y = -14f;
      Line(ui, text["lobby.title"], 60, Look.Text, true, ref y, 68f);
      _goal = Line(ui, "", Look.BodyTextSize, Look.Text, false, ref y, RowHeight);
      Line(ui, text["lobby.join"], Look.BodyTextSize, Look.Warn, true, ref y, RowHeight);
      y -= 10f;
      for (int i = 0; i < _seatBoxes.Length; i++) {
        _seatBoxes[i] = CreateSeatBox(ui, i, y);
      }
      y -= SeatBoxHeight + 12f;

      ControlsRow(ui, ref y, "", text["lobby.device.Gamepad"], text["lobby.device.KeyboardLeft"], text["lobby.device.KeyboardRight"], Look.TextDim);
      ControlsRow(ui, ref y, text["lobby.controls.move"], text["lobby.pad.move"], text["lobby.keys.wasd"], text["lobby.keys.arrows"], Look.Text);
      ActionRow(ui, ref y, "lobby.controls.carry", "lobby.pad.carry", SeatAction.Carry);
      ActionRow(ui, ref y, "lobby.controls.use", "lobby.pad.use", SeatAction.Use);
      ActionRow(ui, ref y, "lobby.controls.throw", "lobby.pad.use", SeatAction.Use);
      ActionRow(ui, ref y, "lobby.controls.dash", "lobby.pad.dash", SeatAction.Dash);
      ActionRow(ui, ref y, "lobby.controls.start", "lobby.pad.start", SeatAction.Start);
      ControlsRow(ui, ref y, text["lobby.controls.menu"], text["lobby.pad.menu"], text["lobby.keys.menu"], text["lobby.keys.menu"], Look.Text);
      y -= 18f;
      ViewRow(ui, ref y);
      y -= 8f;
      _footer = Line(ui, "", 54, Look.Good, true, ref y, 66f);
      _root.sizeDelta = new Vector2(Width, -y + 14f);
    }

    Text Line(UiKit ui, string value, int size, Color color, bool bold, ref float y, float height) {
      var text = ui.Text(_root, "Line", size, TextAnchor.MiddleCenter, color, bold);
      UiKit.Place(text.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(Width, height));
      text.text = value;
      y -= height;
      return text;
    }

    void ViewRow(UiKit ui, ref float y) {
      var x = -(ViewPillWidth * 2f + ViewPillGap * 2f + 640f) / 2f;
      for (int i = 0; i < _viewPills.Length; i++) {
        _viewPills[i] = ui.Rounded(_root, "View", Look.PanelDim);
        UiKit.Place(_viewPills[i].rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, 1f), new Vector2(x, y), new Vector2(ViewPillWidth, ViewPillHeight));
        _viewWords[i] = ui.Text(_viewPills[i].rectTransform, "Word", Look.BodyTextSize, TextAnchor.MiddleCenter, Look.TextDim, bold: true);
        UiKit.Stretch(_viewWords[i].rectTransform);
        _viewWords[i].text = _text[i == (int)ViewMode.Debug ? "view.Debug" : "view.Clean"];
        x += ViewPillWidth + ViewPillGap;
      }
      Cell(ui, _text["view.switch"], x + 8f, y, 640f, TextAnchor.MiddleLeft, Look.Text, ViewPillHeight);
      y -= ViewPillHeight;
    }

    SeatBox CreateSeatBox(UiKit ui, int index, float y) {
      var box = new SeatBox();
      var totalWidth = _seatBoxes.Length * SeatBoxWidth + (_seatBoxes.Length - 1) * 20f;
      box.Background = UiKit.Box(_root, "Seat", Look.PanelDim);
      var rect = UiKit.Place(box.Background.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, 1f),
        new Vector2(-totalWidth / 2f + index * (SeatBoxWidth + 20f), y), new Vector2(SeatBoxWidth, SeatBoxHeight));
      box.Player = ui.Text(rect, "Player", 50, TextAnchor.MiddleCenter, Look.Text, bold: true);
      UiKit.Place(box.Player.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(SeatBoxWidth, 56f));
      box.Device = ui.Text(rect, "Device", Look.BodyTextSize, TextAnchor.MiddleCenter, Look.Text);
      UiKit.Place(box.Device.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -58f), new Vector2(SeatBoxWidth, 42f));
      return box;
    }

    void ActionRow(UiKit ui, ref float y, string actionKey, string padKey, SeatAction action) {
      ControlsRow(ui, ref y, _text[actionKey], _text[padKey], SeatControls.KeyName(SeatKind.KeyboardLeft, action, _text),
        SeatControls.KeyName(SeatKind.KeyboardRight, action, _text), Look.Text);
    }

    void ControlsRow(UiKit ui, ref float y, string action, string pad, string left, string right, Color color) {
      var x = -(ActionColumnWidth + DeviceColumnWidth * 3f) / 2f;
      Cell(ui, action, x, y, ActionColumnWidth, TextAnchor.MiddleLeft, color);
      x += ActionColumnWidth;
      Cell(ui, pad, x, y, DeviceColumnWidth, TextAnchor.MiddleCenter, color);
      x += DeviceColumnWidth;
      Cell(ui, left, x, y, DeviceColumnWidth, TextAnchor.MiddleCenter, color);
      x += DeviceColumnWidth;
      Cell(ui, right, x, y, DeviceColumnWidth, TextAnchor.MiddleCenter, color);
      y -= RowHeight;
    }

    void Cell(UiKit ui, string value, float x, float y, float width, TextAnchor alignment, Color color, float height = RowHeight) {
      var text = ui.Text(_root, "Cell", Look.BodyTextSize, alignment, color);
      UiKit.Place(text.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, 1f), new Vector2(x, y), new Vector2(width, height));
      text.text = value;
    }

    public void Update(Frame f, QuantumGame game, LocalPlayerSeats seats, bool visible, ViewMode mode) {
      UiKit.Show(_root, visible);
      if (!visible) {
        return;
      }
      for (int i = 0; i < _viewPills.Length; i++) {
        var active = i == (int)mode;
        _viewPills[i].color = active ? Look.PadUse : Look.PanelDim;
        _viewWords[i].color = active ? Look.Text : Look.TextDim;
      }
      UiKit.Set(_goal, _text.Format("lobby.goal", _text.Euros(ShiftGlobals.Read(f).ProfitTargetCents), _text.Clock(ShiftGlobals.Read(f).ShiftLengthTicks, f.UpdateRate)));
      var anyJoined = false;
      for (int slot = 0; slot < _seatBoxes.Length; slot++) {
        var box = _seatBoxes[slot];
        var seat = seats[slot];
        if (seat == null) {
          box.Background.color = Look.PanelDim;
          UiKit.Set(box.Player, _text["lobby.free"]);
          box.Player.color = Look.TextDim;
          UiKit.Set(box.Device, "");
          continue;
        }
        if (!LocalPlayerSeats.TryGetPlayer(game, slot, out var player)) {
          box.Background.color = Look.PanelDim;
          UiKit.Set(box.Player, _text["lobby.joining"]);
          box.Player.color = Look.Text;
          UiKit.Set(box.Device, _text["lobby.device." + seat.Kind]);
          continue;
        }
        anyJoined = true;
        box.Background.color = Look.Darker(Look.Player(player), 0.45f);
        UiKit.Set(box.Player, _text.Format("worker.label", Look.PlayerNumber(player)));
        box.Player.color = Look.Player(player);
        UiKit.Set(box.Device, seat.IsDeviceLost ? _text["lobby.device.lost"] : _text["lobby.device." + seat.Kind]);
      }
      UiKit.Set(_footer, anyJoined ? _text["lobby.begin"] : _text["lobby.waiting"]);
      _footer.color = anyJoined ? Look.Good : Look.TextDim;
    }
  }
}
