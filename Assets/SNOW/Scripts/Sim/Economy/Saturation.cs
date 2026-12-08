// Snow.Sim economy: demand saturation per zone and product (M1-02, GAME_PLAN 5.3).
// Each sale multiplies that product's price in that zone by 0.96; it recovers 2% (of full price) per real
// minute; floor 60%. Integer ppm values with a game-second stamp: the value is recovered lazily on read,
// so nothing ticks and a save/load gives the same answer. Legacy rules: always full price.
using System;
using System.Collections.Generic;

namespace Snow.Sim
{
  /// <summary>Saved saturation (needs a GameState home: see M1-02 report). Entries sorted by zone, product.</summary>
  [Serializable]
  public sealed class SaturationState
  {
    public List<SatEntry> Entries = new List<SatEntry>();
  }

  [Serializable]
  public struct SatEntry
  {
    public string ZoneId;
    public string ProductId;
    /// <summary>Value at <see cref="AtSec"/>, parts per million of full price.</summary>
    public int Ppm;
    /// <summary>Game clock TotalSeconds when Ppm was written.</summary>
    public long AtSec;
  }

  /// <summary>Rules over one <see cref="SaturationState"/>. Holds no state of its own.</summary>
  public sealed class Saturation
  {
    public readonly SaturationState State;
    public readonly EconomyRules Rules;

    public Saturation(SaturationState state, EconomyRules rules)
    {
      State = state ?? throw new ArgumentNullException(nameof(state));
      Rules = rules ?? throw new ArgumentNullException(nameof(rules));
    }

    /// <summary>Shared bucket for any zone id outside the tuning zones (typo, other case, null, the ground
    /// between zones): saturated together, never free full price (M1-02 review RF-1).</summary>
    public const string OtherZone = "_other";

    bool Tracks(string productId) => Rules.SaturationEnabled && productId != null;

    /// <summary>The bucket a zone id saturates in: itself when it is a tuning zone, else <see cref="OtherZone"/>.</summary>
    public string BucketOf(string zoneId) =>
      zoneId != null && Rules.SaturationZones.Contains(zoneId) ? zoneId : OtherZone;

    /// <summary>Current multiplier in ppm (1,000,000 = full price) at game time <paramref name="nowSec"/>.</summary>
    public int Ppm(string zoneId, string productId, long nowSec)
    {
      if (!Tracks(productId)) return EconomyRules.FullPpm;
      zoneId = BucketOf(zoneId);
      int i = Find(zoneId, productId, out _);
      return i < 0 ? EconomyRules.FullPpm : Recovered(State.Entries[i], nowSec);
    }

    /// <summary>
    /// Records one sale (call after pricing it with <see cref="Ppm"/>). Returns the new value in ppm.
    /// Unknown zones share the <see cref="OtherZone"/> bucket. A null product, and legacy rules, change
    /// nothing and return full price.
    /// </summary>
    public int RecordSale(string zoneId, string productId, long nowSec)
    {
      if (!Tracks(productId)) return EconomyRules.FullPpm;
      zoneId = BucketOf(zoneId);
      int i = Find(zoneId, productId, out int insertAt);
      int cur = i < 0 ? EconomyRules.FullPpm : Recovered(State.Entries[i], nowSec);
      long next = (long)cur * Rules.SatPerSalePpm / EconomyRules.FullPpm;
      int ppm = (int)Math.Max(Rules.SatFloorPpm, Math.Min(EconomyRules.FullPpm, next));
      var e = new SatEntry { ZoneId = zoneId, ProductId = productId, Ppm = ppm, AtSec = nowSec };
      if (i >= 0) State.Entries[i] = e; else State.Entries.Insert(insertAt, e);
      return ppm;
    }

    /// <summary>Drops entries that are back at full price (keeps saves small). Order is kept.</summary>
    public void Prune(long nowSec)
    {
      for (int i = State.Entries.Count - 1; i >= 0; i--)
        if (Recovered(State.Entries[i], nowSec) >= EconomyRules.FullPpm) State.Entries.RemoveAt(i);
    }

    int Recovered(SatEntry e, long nowSec)
    {
      int ppm = Math.Max(0, Math.Min(EconomyRules.FullPpm, e.Ppm));
      long elapsed = nowSec - e.AtSec;
      long rate = Rules.SatRecoverPpmPerRealMinute;
      long perMin = Rules.GameSecondsPerRealMinute > 0 ? Rules.GameSecondsPerRealMinute : 1;
      if (elapsed <= 0 || rate <= 0) return ppm;
      long missing = EconomyRules.FullPpm - ppm;
      // Time to full recovery in game seconds; past it, skip the multiply (no overflow on long gaps).
      long fullAfter = (missing * perMin + rate - 1) / rate;
      if (elapsed >= fullAfter) return EconomyRules.FullPpm;
      return (int)(ppm + elapsed * rate / perMin);
    }

    int Find(string zoneId, string productId, out int insertAt)
    {
      List<SatEntry> list = State.Entries;
      for (int i = 0; i < list.Count; i++)
      {
        int c = string.CompareOrdinal(list[i].ZoneId, zoneId);
        if (c == 0) c = string.CompareOrdinal(list[i].ProductId, productId);
        if (c == 0) { insertAt = i; return i; }
        if (c > 0) { insertAt = i; return -1; }
      }
      insertAt = list.Count;
      return -1;
    }

    /// <summary>True when the state could have come from these rules (save validator).</summary>
    public static bool IsValid(SaturationState s, EconomyRules r)
    {
      if (s == null || s.Entries == null) return false;
      for (int i = 0; i < s.Entries.Count; i++)
      {
        SatEntry e = s.Entries[i];
        if (e.ZoneId == null || e.ProductId == null || e.Ppm > EconomyRules.FullPpm) return false;
        if (r != null && e.Ppm < r.SatFloorPpm) return false;
        if (i > 0)
        {
          SatEntry p = s.Entries[i - 1];
          int c = string.CompareOrdinal(p.ZoneId, e.ZoneId);
          if (c == 0) c = string.CompareOrdinal(p.ProductId, e.ProductId);
          if (c >= 0) return false;
        }
      }
      return true;
    }
  }
}
