// Snow.Sim customers, M2a appointments (docs/studio/wave8/M2A_APPOINTMENTS.md §3.2, §4.1, §7.1): one recurring
// appointment of a regular. Fields an entry omits come from the regular. Only read when tuning.features.m2 is
// on; M1 keeps iterating RegularDef.Windows.
using System;
using System.Collections.Generic;

namespace Snow.Sim
{
  /// <summary>One recurring appointment: window, cadence, product, places, pack clamp and standards.</summary>
  public sealed class ScheduleEntry
  {
    /// <summary>Window in minutes after midnight; From &lt; To (no midnight crossing).</summary>
    public int From, To;
    /// <summary>Scheduled on day d when (d - 1) mod EveryDays == DayOffset. EveryDays ≥ 1, 0 ≤ DayOffset &lt; EveryDays.</summary>
    public int EveryDays = 1, DayOffset;
    public string ProductId;
    public readonly List<string> Places = new List<string>();
    public int PacksMin = 1, PacksMax = 1;
    public int MinMix = 1, MinQuality;
    public bool OrderEveningBefore;
    public int OrderTextMinute = 20 * 60;

    /// <summary>§4.1: <c>((day - 1) mod everyDays) == dayOffset</c>.</summary>
    public bool ScheduledOn(int day) => Scheduled(day, EveryDays, DayOffset);

    public static bool Scheduled(int day, int everyDays, int dayOffset)
    {
      if (everyDays <= 1) return true;
      int m = (day - 1) % everyDays;
      if (m < 0) m += everyDays;
      return m == dayOffset;
    }

    /// <summary>An M1 window as an every-day entry with the regular's own fields.</summary>
    public static ScheduleEntry FromWindow(RegularDef d, RegularWindow w)
    {
      var e = Inherit(d);
      e.From = w.From;
      e.To = w.To;
      return e;
    }

    static ScheduleEntry Inherit(RegularDef d)
    {
      var e = new ScheduleEntry
      {
        ProductId = d.ProductId, PacksMin = d.PacksMin, PacksMax = d.PacksMax, MinMix = d.MinMix,
        MinQuality = d.MinQuality, OrderEveningBefore = d.OrderEveningBefore, OrderTextMinute = d.OrderTextMinute,
      };
      e.Places.AddRange(d.Places);
      return e;
    }

    /// <summary>
    /// One customers.json <c>schedule[]</c> entry over regular <paramref name="d"/> (whose own fields are read
    /// first). Null when the window is missing or invalid. DayOffset is clamped into [0, everyDays).
    /// </summary>
    public static ScheduleEntry Read(JsonNode n, RegularDef d)
    {
      if (!GameClock.TryParseHhMm(n["from"].AsString(), out int f) || !GameClock.TryParseHhMm(n["to"].AsString(), out int to) || f >= to)
        return null;
      var e = Inherit(d);
      e.From = f;
      e.To = to;
      e.EveryDays = Math.Max(1, n["everyDays"].AsInt(1));
      e.DayOffset = Math.Max(0, Math.Min(e.EveryDays - 1, n["dayOffset"].AsInt(0)));
      e.ProductId = n["product"].AsString(e.ProductId);
      JsonNode places = n["places"];
      if (places.IsArray && places.Count > 0)
      {
        e.Places.Clear();
        for (int p = 0; p < places.Count; p++) if (places[p].TryGetString(out string s)) e.Places.Add(s);
      }
      e.PacksMin = Math.Max(1, n["packsMin"].AsInt(e.PacksMin));
      e.PacksMax = Math.Max(e.PacksMin, n["packsMax"].AsInt(Math.Max(e.PacksMin, e.PacksMax)));
      e.MinMix = Math.Max(1, n["minMix"].AsInt(e.MinMix));
      e.MinQuality = Math.Max(0, n["minQuality"].AsInt(e.MinQuality));
      string textAt = n["orderTextAt"].AsString();
      if (textAt != null) e.OrderEveningBefore = textAt == "evening_before";
      if (GameClock.TryParseHhMm(n["orderTextTime"].AsString(), out int otm)) e.OrderTextMinute = otm;
      return e.ProductId != null && e.Places.Count > 0 ? e : null;
    }
  }
}
