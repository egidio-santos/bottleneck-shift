namespace BottleneckShift.View {
  using System;
  using System.Collections.Generic;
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
    const float OverlapCost = 100f;

    readonly string[] _carry;
    readonly string[] _use;
    readonly string[] _refusals;
    readonly ButtonFace[,] _faces;
    const string NothingName = "Nothing";

    readonly List<Rect> _anchors = new List<Rect>();
    readonly List<Rect> _blocked = new List<Rect>();

    public string HoldWord { get; }
    public PromptLine DashLine { get; }

    public Prompts(ScreenText text) {
      HoldWord = text["prompt.hold"];
      _carry = Words<CarryAction>(text, "prompt.carry.");
      _use = Words<UseAction>(text, "prompt.use.");
      _refusals = Words<RefusalReason>(text, "refusal.");
      var kinds = Enum.GetValues(typeof(SeatKind)).Length;
      _faces = new ButtonFace[kinds, 3];
      DashLine = PromptLine.Action(SeatAction.Dash, text["prompt.dash"]);
      for (int k = 0; k < kinds; k++) {
        var kind = (SeatKind)k;
        _faces[k, 0] = Face(text, kind, SeatAction.Carry);
        _faces[k, 1] = Face(text, kind, SeatAction.Use);
        _faces[k, 2] = Face(text, kind, SeatAction.Dash);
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
        return action switch {
          SeatAction.Carry => new ButtonFace(text["lobby.pad.carry"], true, Look.PadCarry),
          SeatAction.Dash => new ButtonFace(text["prompt.pad.dash"], true, Look.PadDash),
          _ => new ButtonFace(text["lobby.pad.use"], true, Look.PadUse),
        };
      }
      return new ButtonFace(SeatControls.KeyName(kind, action, text), false, Look.KeyCap);
    }

    public ButtonFace CarryFace(SeatKind kind) => _faces[(int)kind, 0];

    public ButtonFace UseFace(SeatKind kind) => _faces[(int)kind, 1];

    public ButtonFace DashFace(SeatKind kind) => _faces[(int)kind, 2];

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
      _anchors.Clear();
      _blocked.Clear();
    }

    public void Avoid(Rect area, Rect outline) {
      _anchors.Add(outline);
      _blocked.Add(area);
    }

    public Vector2 Place(Vector2 feet, Vector2 head, Vector2 size, Vector2 canvasSize) {
      var top = feet.y - GapBelowFeet;
      if (top - size.y < ScreenMargin) {
        top = head.y + GapAboveHead + size.y;
      }
      var preferred = new Vector2(Mathf.Clamp(feet.x - size.x / 2f, ScreenMargin, canvasSize.x - ScreenMargin - size.x), top - size.y);
      var aboveHead = head.y + GapAboveHead;
      var rect = new Rect(preferred, size);
      var bestCost = float.PositiveInfinity;
      var candidates = 1 + 2 * _anchors.Count;
      for (int xi = 0; xi < candidates; xi++) {
        var x = CandidateX(xi, preferred.x, size.x);
        for (int yi = 0; yi <= candidates; yi++) {
          var y = yi == candidates ? aboveHead : CandidateY(yi, preferred.y, size.y);
          var candidate = new Rect(x, y, size.x, size.y);
          if (!OnScreen(candidate, canvasSize)) {
            continue;
          }
          var dx = x - preferred.x;
          var dy = y - preferred.y;
          var cost = dx * dx * HorizontalMoveCost + dy * dy + OverlapCost * Overlap(candidate);
          if (cost < bestCost) {
            bestCost = cost;
            rect = candidate;
          }
        }
      }
      _anchors.Add(rect);
      _blocked.Add(rect);
      return new Vector2(rect.center.x, rect.yMax);
    }

    float CandidateX(int index, float preferred, float width) {
      if (index == 0) {
        return preferred;
      }
      var other = _anchors[(index - 1) / 2];
      return index % 2 == 1 ? other.xMin - CardGap - width : other.xMax + CardGap;
    }

    float CandidateY(int index, float preferred, float height) {
      if (index == 0) {
        return preferred;
      }
      var other = _anchors[(index - 1) / 2];
      return index % 2 == 1 ? other.yMin - CardGap - height : other.yMax + CardGap;
    }

    static bool OnScreen(Rect rect, Vector2 canvasSize) =>
      rect.xMin >= ScreenMargin && rect.yMin >= ScreenMargin && rect.xMax <= canvasSize.x - ScreenMargin && rect.yMax <= canvasSize.y - ScreenMargin;

    float Overlap(Rect rect) {
      var area = 0f;
      foreach (var other in _blocked) {
        var width = Mathf.Min(rect.xMax, other.xMax) - Mathf.Max(rect.xMin, other.xMin);
        var height = Mathf.Min(rect.yMax, other.yMax) - Mathf.Max(rect.yMin, other.yMin);
        if (width > 0f && height > 0f) {
          area += width * height;
        }
      }
      return area;
    }

    public static Vector2 Smooth(Vector2 current, Vector2 target, bool placed, float deltaTime) {
      if (!placed || (target - current).magnitude > SnapDistance) {
        return target;
      }
      return Vector2.Lerp(current, target, 1f - Mathf.Exp(-SmoothingPerSecond * deltaTime));
    }
  }
}
