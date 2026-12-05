namespace BottleneckShift.View {
  using System;
  using System.Collections.Generic;
  using System.Globalization;
  using UnityEngine;

  public sealed class ScreenText {
    const string Separator = " = ";
    const string CultureKey = "culture";

    readonly Dictionary<string, string> _texts = new Dictionary<string, string>();

    public CultureInfo Culture { get; }

    public ScreenText(TextAsset table) {
      var lines = table.text.Split('\n');
      foreach (var rawLine in lines) {
        var line = rawLine.TrimEnd('\r');
        var split = line.IndexOf(Separator, StringComparison.Ordinal);
        if (split <= 0) {
          continue;
        }
        _texts[line.Substring(0, split).Trim()] = line.Substring(split + Separator.Length).Replace("\\n", "\n");
      }
      Culture = _texts.TryGetValue(CultureKey, out var culture) ? CultureInfo.GetCultureInfo(culture) : CultureInfo.InvariantCulture;
    }

    public string this[string key] {
      get {
        if (_texts.TryGetValue(key, out var text)) {
          return text;
        }
        Debug.LogWarning($"Screen text has no entry for '{key}'.");
        _texts[key] = "#" + key;
        return _texts[key];
      }
    }

    public bool TryGet(string key, out string text) => _texts.TryGetValue(key, out text);

    public string Format(string key, params object[] args) => string.Format(Culture, this[key], args);

    public string Euros(long cents) => Money(Math.Round(Math.Abs(cents) / 100m, MidpointRounding.AwayFromZero), cents < 0, "N0");

    public string EurosAndCents(long cents) => Money(Math.Abs(cents) / 100m, cents < 0, "N2");

    public string CostInEurosAndCents(long cents) => EurosAndCents(-cents);

    string Money(decimal amount, bool negative, string format) {
      var text = amount.ToString(format, Culture);
      return amount > 0 && negative ? Format("money.negative", text) : Format("money.positive", text);
    }

    public string Clock(int ticks, int ticksPerSecond) {
      var seconds = Math.Max(0, (ticks + ticksPerSecond - 1) / ticksPerSecond);
      return Format("clock", seconds / 60, seconds % 60);
    }

    public string Duration(int ticks, int ticksPerSecond) {
      var seconds = Math.Max(0, (ticks + ticksPerSecond / 2) / ticksPerSecond);
      return Format("clock", seconds / 60, seconds % 60);
    }

    public string Seconds(int ticks, int ticksPerSecond) => ((float)ticks / ticksPerSecond).ToString("0.#", Culture);

    public string PartType(string name) => this["part." + name];

    public string Station(string name) => this["station." + name];
  }
}
