namespace BottleneckShift.View {
  using System.Collections.Generic;
  using Quantum;
  using UnityEngine;
  using UnityEngine.UI;

  public enum MenuEntry {
    Resume,
    RestartShift,
    BackToLobby,
    ScreenMode,
    ViewMode,
    Sound,
    Quit,
    KeepPlaying
  }

  public readonly struct MenuSettings {
    public readonly bool Fullscreen;
    public readonly ViewMode View;
    public readonly bool SoundOn;

    public MenuSettings(bool fullscreen, ViewMode view, bool soundOn) {
      Fullscreen = fullscreen;
      View = view;
      SoundOn = soundOn;
    }
  }

  public sealed class GameMenu {
    const float Width = 900f;
    const float Padding = 28f;
    const float TitleHeight = 84f;
    const float NoteHeight = 52f;
    const float RowHeight = 70f;
    const float RowGap = 12f;
    const float HintHeight = 58f;
    const float FocusScale = 1.05f;
    const int MaxRows = 7;

    sealed class Row {
      public Image Background;
      public Text Label;
      public Outline LabelOutline;
    }

    readonly ScreenText _text;
    readonly RectTransform _root;
    readonly RectTransform _panel;
    readonly Text _title;
    readonly Text _note;
    readonly Text _hint;
    readonly Row[] _rows = new Row[MaxRows];
    readonly List<MenuEntry> _entries = new List<MenuEntry>(MaxRows);
    MenuEntry? _confirming;
    int _focus;

    public bool IsOpen { get; private set; }

    public GameMenu(UiKit ui, ScreenText text) {
      _text = text;
      _root = UiKit.Stretch(UiKit.Box(ui.Hud, "Menu", Look.MenuShade).rectTransform);
      _panel = UiKit.Place(ui.Rounded(_root, "Panel", Look.PanelSolid).rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
        new Vector2(0f, -HudLayout.Bottom - 14f), new Vector2(Width, 0f));
      var inner = Width - 2f * Padding;
      _title = ui.Text(_panel, "Title", Look.BigTextSize, TextAnchor.MiddleCenter, Look.Text, bold: true);
      UiKit.Place(_title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -Padding), new Vector2(inner, TitleHeight));
      _note = ui.Text(_panel, "Note", Look.BodyTextSize, TextAnchor.MiddleCenter, Look.Warn);
      UiKit.Place(_note.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -Padding - TitleHeight), new Vector2(inner, NoteHeight));
      _note.text = text["menu.lost"];
      for (int i = 0; i < MaxRows; i++) {
        var background = ui.Rounded(_panel, "Entry", Look.PanelDim);
        UiKit.Place(background.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(inner, RowHeight));
        var label = ui.Text(background.rectTransform, "Label", Look.TitleTextSize, TextAnchor.MiddleCenter, Look.Text, bold: true);
        UiKit.Stretch(label.rectTransform);
        _rows[i] = new Row { Background = background, Label = label, LabelOutline = label.GetComponent<Outline>() };
      }
      _hint = ui.Text(_panel, "Hint", HudLayout.SmallTextSize, TextAnchor.MiddleCenter, Look.TextDim);
      UiKit.Place(_hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, Padding / 2f), new Vector2(inner, HintHeight));
      _hint.text = text["menu.hint"];
      UiKit.Show(_root, false);
    }

    public MenuEntry? Update(ShiftPhase phase, MenuSteer steer, MenuSettings settings) {
      var chosen = IsOpen ? Steer(phase, steer) : OpenOn(steer);
      if (IsOpen) {
        Render(phase, settings);
      }
      UiKit.Show(_root, IsOpen);
      return chosen;
    }

    void Close() {
      IsOpen = false;
      _confirming = null;
    }

    MenuEntry? OpenOn(MenuSteer steer) {
      if (steer.MenuButton) {
        IsOpen = true;
        _confirming = null;
        _focus = 0;
        _root.SetAsLastSibling();
      }
      return null;
    }

    MenuEntry? Steer(ShiftPhase phase, MenuSteer steer) {
      FillEntries(phase);
      if (steer.MenuButton || steer.Back) {
        if (_confirming.HasValue) {
          LeaveConfirmation(phase);
        } else {
          Close();
        }
        return null;
      }
      _focus = (_focus + steer.Step + _entries.Count) % _entries.Count;
      var confirm = steer.Confirm;
      for (int i = 0; i < _entries.Count; i++) {
        if (!RectTransformUtility.RectangleContainsScreenPoint(_rows[i].Background.rectTransform, steer.Pointer, null)) {
          continue;
        }
        if (steer.PointerMoved || steer.Click) {
          _focus = i;
        }
        confirm |= steer.Click;
      }
      return confirm ? Choose(phase, _entries[_focus]) : null;
    }

    MenuEntry? Choose(ShiftPhase phase, MenuEntry entry) {
      if (entry == MenuEntry.KeepPlaying) {
        LeaveConfirmation(phase);
        return null;
      }
      if (!_confirming.HasValue && NeedsConfirmation(phase, entry)) {
        _confirming = entry;
        _focus = 0;
        FillEntries(phase);
        return null;
      }
      if (entry == MenuEntry.Resume || entry == MenuEntry.RestartShift || entry == MenuEntry.BackToLobby) {
        Close();
      }
      return entry;
    }

    void LeaveConfirmation(ShiftPhase phase) {
      var entry = _confirming;
      _confirming = null;
      FillEntries(phase);
      _focus = entry.HasValue ? Mathf.Max(0, _entries.IndexOf(entry.Value)) : 0;
    }

    static bool NeedsConfirmation(ShiftPhase phase, MenuEntry entry) {
      return phase == ShiftPhase.Running && (entry == MenuEntry.RestartShift || entry == MenuEntry.BackToLobby || entry == MenuEntry.Quit);
    }

    void FillEntries(ShiftPhase phase) {
      _entries.Clear();
      if (_confirming.HasValue) {
        _entries.Add(MenuEntry.KeepPlaying);
        _entries.Add(_confirming.Value);
        return;
      }
      _entries.Add(MenuEntry.Resume);
      if (phase != ShiftPhase.Lobby) {
        _entries.Add(MenuEntry.RestartShift);
        _entries.Add(MenuEntry.BackToLobby);
      }
      _entries.Add(MenuEntry.ScreenMode);
      _entries.Add(MenuEntry.ViewMode);
      _entries.Add(MenuEntry.Sound);
      _entries.Add(MenuEntry.Quit);
    }

    void Render(ShiftPhase phase, MenuSettings settings) {
      FillEntries(phase);
      _focus = Mathf.Clamp(_focus, 0, _entries.Count - 1);
      UiKit.Set(_title, _text[TitleKey(phase)]);
      UiKit.Show(_note, _confirming.HasValue);
      var y = -Padding - TitleHeight - (_confirming.HasValue ? NoteHeight : 0f);
      for (int i = 0; i < MaxRows; i++) {
        var row = _rows[i];
        UiKit.Show(row.Background, i < _entries.Count);
        if (i >= _entries.Count) {
          continue;
        }
        var entry = _entries[i];
        var focused = i == _focus;
        row.Background.rectTransform.anchoredPosition = new Vector2(0f, y);
        row.Background.rectTransform.localScale = Vector3.one * (focused ? FocusScale : 1f);
        row.Background.color = focused ? Look.Warn : Look.PanelDim;
        row.Label.color = focused ? Look.KeyText : entry == _confirming ? Look.Bad : Look.Text;
        row.LabelOutline.enabled = !focused;
        UiKit.Set(row.Label, _text[LabelKey(entry, phase, settings)]);
        y -= RowHeight + RowGap;
      }
      _panel.sizeDelta = new Vector2(Width, -y - RowGap + HintHeight + Padding);
    }

    string TitleKey(ShiftPhase phase) {
      if (_confirming.HasValue) {
        return "menu.ask." + _confirming.Value;
      }
      return phase == ShiftPhase.Running ? "menu.paused" : "menu.title";
    }

    static string LabelKey(MenuEntry entry, ShiftPhase phase, MenuSettings settings) {
      return entry switch {
        MenuEntry.Resume => phase == ShiftPhase.Running ? "menu.resume" : "menu.close",
        MenuEntry.RestartShift => "menu.restart",
        MenuEntry.BackToLobby => "menu.lobby",
        MenuEntry.ScreenMode => settings.Fullscreen ? "menu.screen.fullscreen" : "menu.screen.window",
        MenuEntry.ViewMode => "menu.view." + settings.View,
        MenuEntry.Sound => settings.SoundOn ? "menu.sound.on" : "menu.sound.off",
        MenuEntry.Quit => "menu.quit",
        _ => "menu.keepPlaying",
      };
    }
  }
}
