namespace BottleneckShift.View {
  using System;
  using Quantum;
  using UnityEngine;

  public sealed class Prompts {
    const float GapBelowFeet = 30f;
    const float GapAboveHead = 16f;
    const float CardGap = 6f;
    const float ScreenMargin = 8f;
    const float SmoothingPerSecond = 16f;
    const float SnapDistance = 220f;
    const float HorizontalMoveCost = 1.5f;

    readonly string[] _carry;
    readonly string[] _use;
    readonly string[] _refusals;
    readonly ButtonFace[,] _faces;
    const string NothingName = "Nothing";

    readonly Rect[] _placed = new Rect[LocalPlayerSeats.MaxSeats];
    int _placedCount;

    public string HoldWord { get; }

    public Prompts(ScreenText text) {
      HoldWord = text["prompt.hold"];
      _carry = Words<CarryAction>(text, "prompt.carry.");
      _use = Words<UseAction>(text, "prompt.use.");
      _refusals = Words<RefusalReason>(text, "refusal.");
      var kinds = Enum.GetValues(typeof(SeatKind)).Length;
      _faces = new ButtonFace[kinds, 2];
      for (int k = 0; k < kinds; k++) {
        var kind = (SeatKind)k;
        _faces[k, 0] = Face(text, kind, SeatAction.Carry);
        _faces[k, 1] = Face(text, kind, SeatAction.Use);
      }
    }

    static string[] Words<T>(ScreenText text, string prefix) where T : Enum {
      var values = (T[])Enum.GetValues(typeof(T));
      var words = new string[values.Length];
      foreach (var value in values) {
        if (value.ToString() != NothingName) {
          words[Convert.ToInt32(value)] = text[prefix + value];
        }
      }
      return words;
    }

    static ButtonFace Face(ScreenText text, SeatKind kind, SeatAction action) {
      if (kind == SeatKind.Gamepad) {
        var letter = text[action == SeatAction.Carry ? "lobby.pad.carry" : "lobby.pad.use"];
        return new ButtonFace(letter, true, action == SeatAction.Carry ? Look.PadCarry : Look.PadUse);
      }
      return new ButtonFace(SeatControls.KeyName(kind, action, text), false, Look.KeyCap);
    }

    public ButtonFace CarryFace(SeatKind kind) => _faces[(int)kind, 0];

    public ButtonFace UseFace(SeatKind kind) => _faces[(int)kind, 1];

    public int Build(CarryPreview carry, UsePreview use, string workVerb, out PromptLine first, out PromptLine second) {
      first = default;
      second = default;
      if (carry.Refusal.HasValue && use.Refusal.HasValue && carry.Refusal.Value == use.Refusal.Value) {
        first = PromptLine.Refusal(SeatAction.Carry, false, _refusals[(int)carry.Refusal.Value]);
        return 1;
      }
      var count = 0;
      if (carry.Refusal.HasValue) {
        Put(ref count, ref first, ref second, PromptLine.Refusal(SeatAction.Carry, true, _refusals[(int)carry.Refusal.Value]));
      } else if (carry.Action != CarryAction.Nothing) {
        Put(ref count, ref first, ref second, PromptLine.Action(SeatAction.Carry, _carry[(int)carry.Action]));
      }
      if (use.Refusal.HasValue) {
        Put(ref count, ref first, ref second, PromptLine.Refusal(SeatAction.Use, true, _refusals[(int)use.Refusal.Value]));
      } else if (use.Action != UseAction.Nothing) {
        Put(ref count, ref first, ref second, PromptLine.Action(SeatAction.Use, UseWord(use.Action, workVerb), IsHeld(use.Action)));
      }
      return count;
    }

    string UseWord(UseAction action, string workVerb) => action == UseAction.WorkParts && workVerb != null ? workVerb : _use[(int)action];

    static bool IsHeld(UseAction action) => action == UseAction.SetUp || action == UseAction.WorkParts || action == UseAction.Throw;

    static void Put(ref int count, ref PromptLine first, ref PromptLine second, PromptLine line) {
      if (count == 0) {
        first = line;
      } else {
        second = line;
      }
      count++;
    }

    public void BeginLayout() {
      _placedCount = 0;
    }

    public Vector2 Place(Vector2 feet, Vector2 head, Vector2 size, Vector2 canvasSize) {
      var top = feet.y - GapBelowFeet;
      if (top - size.y < ScreenMargin) {
        top = head.y + GapAboveHead + size.y;
      }
      var preferred = new Vector2(Mathf.Clamp(feet.x - size.x / 2f, ScreenMargin, canvasSize.x - ScreenMargin - size.x), top - size.y);
      var rect = new Rect(preferred, size);
      var bestCost = float.PositiveInfinity;
      var candidates = 1 + 2 * _placedCount;
      for (int xi = 0; xi < candidates; xi++) {
        var x = CandidateX(xi, preferred.x, size.x);
        for (int yi = 0; yi < candidates; yi++) {
          var y = CandidateY(yi, preferred.y, size.y);
          var candidate = new Rect(x, y, size.x, size.y);
          var dx = x - preferred.x;
          var dy = y - preferred.y;
          var cost = dx * dx * HorizontalMoveCost + dy * dy;
          if (cost < bestCost && Fits(candidate, canvasSize)) {
            bestCost = cost;
            rect = candidate;
          }
        }
      }
      if (_placedCount < _placed.Length) {
        _placed[_placedCount++] = rect;
      }
      return new Vector2(rect.center.x, rect.yMax);
    }

    float CandidateX(int index, float preferred, float width) {
      if (index == 0) {
        return preferred;
      }
      var other = _placed[(index - 1) / 2];
      return index % 2 == 1 ? other.xMin - CardGap - width : other.xMax + CardGap;
    }

    float CandidateY(int index, float preferred, float height) {
      if (index == 0) {
        return preferred;
      }
      var other = _placed[(index - 1) / 2];
      return index % 2 == 1 ? other.yMin - CardGap - height : other.yMax + CardGap;
    }

    bool Fits(Rect rect, Vector2 canvasSize) {
      if (rect.xMin < ScreenMargin || rect.yMin < ScreenMargin || rect.xMax > canvasSize.x - ScreenMargin || rect.yMax > canvasSize.y - ScreenMargin) {
        return false;
      }
      for (int i = 0; i < _placedCount; i++) {
        if (rect.Overlaps(_placed[i])) {
          return false;
        }
      }
      return true;
    }

    public static Vector2 Smooth(Vector2 current, Vector2 target, bool placed, float deltaTime) {
      if (!placed || (target - current).magnitude > SnapDistance) {
        return target;
      }
      return Vector2.Lerp(current, target, 1f - Mathf.Exp(-SmoothingPerSecond * deltaTime));
    }
  }
}
