namespace BottleneckShift.View {
  using Quantum;
  using UnityEngine;
  using UnityEngine.UI;

  public sealed class ShiftReportPanel {
    const float ColumnWidth = 820f;
    const float ColumnGap = 120f;
    const float RowHeight = 44f;
    const float SectionGap = 16f;
    const float TopOfColumns = -120f;
    const float FadeInSeconds = 0.25f;
    const float MinShareToNameTheBottleneck = 0.5f;

    readonly UiKit _ui;
    readonly ScreenText _text;
    readonly RectTransform _root;
    readonly CanvasGroup _fade;
    RectTransform _content;
    bool _filled;
    float _shownAt;

    public ShiftReportPanel(UiKit ui, ScreenText text) {
      _ui = ui;
      _text = text;
      _root = UiKit.Stretch(UiKit.Box(ui.Hud, "Shift report", Look.PanelSolid).rectTransform);
      var title = ui.Text(_root, "Title", 64, TextAnchor.MiddleCenter, Look.Text, bold: true);
      UiKit.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(1200f, 80f));
      title.text = text["report.title"];
      var footer = ui.Text(_root, "Footer", 54, TextAnchor.MiddleCenter, Look.Good, bold: true);
      UiKit.Place(footer.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(1200f, 70f));
      footer.text = text["report.again"];
      var menu = ui.Text(_root, "Menu", Look.BodyTextSize, TextAnchor.MiddleRight, Look.TextDim);
      UiKit.Place(menu.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-HudLayout.SafeX, 34f), new Vector2(600f, 50f));
      menu.text = text["report.menu"];
      _fade = _root.gameObject.AddComponent<CanvasGroup>();
      _fade.interactable = false;
      _fade.blocksRaycasts = false;
      UiKit.Show(_root, false);
    }

    public void Update(Frame f, bool visible) {
      UiKit.Show(_root, visible);
      if (!visible) {
        if (_filled) {
          Object.Destroy(_content.gameObject);
          _filled = false;
        }
        return;
      }
      if (!_filled) {
        Fill(f);
        _filled = true;
        _shownAt = Time.unscaledTime;
      }
      _fade.alpha = Mathf.Clamp01((Time.unscaledTime - _shownAt) / FadeInSeconds);
    }

    void Fill(Frame f) {
      _content = UiKit.Stretch(UiKit.Rect(_root, "Content"));
      var g = ShiftGlobals.Read(f);
      var money = g.Money;
      var tally = g.Tally;
      var rate = f.UpdateRate;

      var left = new Column(this, -ColumnGap / 2f - ColumnWidth);
      left.Header(_text["report.money"]);
      left.Row(_text["report.sales"], _text.EurosAndCents(money.ThroughputCents), Look.Text);
      left.Row(_text["report.wages"], _text.CostInEurosAndCents(money.WageCents), Look.Text);
      left.Row(_text["report.power"], _text.CostInEurosAndCents(money.PowerCents), Look.Text);
      left.Row(_text["report.carrying"], _text.CostInEurosAndCents(money.CarryingCostCents), Look.Text);
      left.Row(_text["report.materialLeft"], _text.CostInEurosAndCents(money.WriteOffCents), Look.Text);
      left.Row(_text["report.breakage"], _text.CostInEurosAndCents(money.BreakageCents), Look.Text);
      left.Gap();
      left.Row(_text["report.net"], _text.EurosAndCents(money.NetProfitCents), money.NetProfitCents < 0 ? Look.Bad : Look.Good, 52);
      left.Gap();
      left.Row(_text["report.target"], _text.EurosAndCents(g.ProfitTargetCents), Look.Text);
      left.Row("", g.ProfitTargetReached ? _text["report.targetReached"] : _text["report.targetMissed"],
        g.ProfitTargetReached ? Look.Good : Look.Bad, Look.TitleTextSize);
      left.Header(_text["report.orders"]);
      left.Row(_text["report.completed"], tally.OrdersCompleted.ToString(), Look.Text);
      left.Row(_text["report.late"], tally.OrdersCompletedLate.ToString(), Look.Text);
      left.Row(_text["report.cancelled"], tally.OrdersCancelled.ToString(), Look.Text);
      left.Row(_text["report.openAtEnd"], tally.OrdersOpen.ToString(), tally.OrdersOpen > 0 ? Look.Warn : Look.Text);
      if (tally.OrdersOpen > 0) {
        left.Line(OpenOrders(f), Look.Warn);
      }

      var floor = ShiftAssets.Floor(f);
      var right = new Column(this, ColumnGap / 2f);
      right.Header(_text["report.machines"]);
      var bottleneckName = "";
      var bottleneck = default(Machine);
      var bottleneckShare = 0f;
      var highestShare = 0f;
      foreach (var pair in f.GetComponentIterator<Machine>()) {
        var name = _text.Station(floor.Stations[f.Get<Station>(pair.Entity).SpecIndex].Name);
        var share = pair.Component.Utilization(g.ClockTicks).AsFloat;
        highestShare = Mathf.Max(highestShare, share);
        right.Row(name, _text.Format("report.machineShare", Mathf.RoundToInt(share * 100f)), Look.Text);
        if (pair.Entity == g.Bottleneck) {
          bottleneckName = name;
          bottleneck = pair.Component;
          bottleneckShare = share;
        }
      }
      right.Gap();
      if (bottleneckShare >= highestShare && bottleneckShare >= MinShareToNameTheBottleneck) {
        right.Row(_text["report.bottleneck"], bottleneckName, Look.Warn);
        right.Row(_text.Format("report.bottleneckIdle", bottleneckName), _text.Duration(bottleneck.TicksIdle, rate), Look.Text);
        right.Row(_text.Format("report.bottleneckBlocked", bottleneckName), _text.Duration(bottleneck.TicksBlocked, rate), Look.Text);
      } else {
        right.Row(_text["report.bottleneck"], _text["report.bottleneckUnclear"], Look.TextDim);
      }
      right.Header(_text["report.parts"]);
      right.Row(_text["report.released"], tally.PartsReleased.ToString(), Look.Text);
      right.Row(_text["report.shipped"], tally.PartsShipped.ToString(), Look.Text);
      right.Row(_text["report.leftOnFloor"], tally.PartsInTotes.ToString(), Look.Text);
      if (tally.PartsBroken > 0) {
        right.Row(_text["report.broken"], tally.PartsBroken.ToString(), Look.Text);
      }
      if (tally.PartsAtDock > 0) {
        right.Row(_text["report.atDock"], tally.PartsAtDock.ToString(), Look.Text);
      }
    }

    string OpenOrders(Frame f) {
      var shift = ShiftAssets.Shift(f);
      var line = "";
      foreach (var pair in f.GetComponentIterator<Order>()) {
        var order = pair.Component;
        if (order.Status != OrderStatus.Open) {
          continue;
        }
        var entry = _text.Format("report.openOrder", _text.PartType(shift.PartTypes[order.PartType].Name), order.Filled, order.Quantity);
        line = line.Length == 0 ? entry : _text.Format("report.openOrderAndNext", line, entry);
      }
      return line;
    }

    sealed class Column {
      readonly ShiftReportPanel _panel;
      readonly float _x;
      float _y = TopOfColumns;
      bool _first = true;

      public Column(ShiftReportPanel panel, float x) {
        _panel = panel;
        _x = x;
      }

      public void Header(string title) {
        if (!_first) {
          _y -= SectionGap;
        }
        _first = false;
        Cell(title, TextAnchor.MiddleLeft, Look.TextDim, Look.BodyTextSize, true);
        _y -= RowHeight;
      }

      public void Row(string label, string value, Color valueColor, int size = Look.BodyTextSize) {
        var height = Mathf.Max(RowHeight, size + 8f);
        Cell(label, TextAnchor.MiddleLeft, Look.Text, Look.BodyTextSize, false, height);
        Cell(value, TextAnchor.MiddleRight, valueColor, size, true, height);
        _y -= height;
      }

      public void Line(string value, Color color) {
        Cell(value, TextAnchor.MiddleLeft, color, Look.BodyTextSize, false);
        _y -= RowHeight;
      }

      public void Gap() => _y -= SectionGap;

      void Cell(string value, TextAnchor alignment, Color color, int size, bool bold, float height = RowHeight) {
        var text = _panel._ui.Text(_panel._content, "Cell", size, alignment, color, bold);
        UiKit.Place(text.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, 1f), new Vector2(_x, _y), new Vector2(ColumnWidth, height));
        text.text = value;
      }
    }
  }
}
