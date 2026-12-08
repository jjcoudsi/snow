// Snow.Sim customers: trust rules for regulars (M1-07, GAME_PLAN 8.2; customers.json trust, tiers, snitch,
// winBack). Pure arithmetic over an int trust 0..100; no state lives here. Fractions round half away from 0.
using System;
using System.Collections.Generic;

namespace Snow.Sim
{
  /// <summary>One trust tier (customers.tiers). Missing numbers inherit from the tier below.</summary>
  public sealed class TrustTier
  {
    public string Id;
    public int MinTrust;
    /// <summary>Most packs an order may ask for at this tier (int.MaxValue = no tier cap).</summary>
    public int MaxPacks = int.MaxValue;
    public bool MaySnitch;
    /// <summary>Deal multiplier on the pack price, basis points (10,000 = 1.0).</summary>
    public int PriceMulBp = EconomyRules.BasisPoints;
    /// <summary>Order packs = PacksBase + floor(Tr / PacksPerTrust); 0 = use the regular's minimum.</summary>
    public int PacksBase, PacksPerTrust;
  }

  public sealed class TrustRules
  {
    public int Start = 20, Max = 100, PipSize = 20, Pips = 5;
    public int OnTimeGain = 8, GainScale = 150, PerExtraCanGain = 2, ExtraCanGainMax = 6;
    public int LateWindowMinutes = 60, LateGain = 2;
    public int RefusedLoss = -6, MissedLoss = -15, CopSeenLoss = -5;
    public int IdleAfterDays = 2, IdleLossPerDay = -3, IdleFloor = 30, LeaveAt = 0;

    // Snitch (probabilities in basis points; Known floor in basis points of 1.0).
    public int SnitchBelowTrust = 20, SnitchBaseBp = 500, SnitchPerPointBp = 100, SnitchPerSnitchyBp = 1000, SnitchMaxBp = 5000;
    public int SnitchKnownFloorBp = 6000;

    // Win-back.
    public int WinBackAfterDays = 2, WinBackTrust = 20;
    public bool WinBackOncePerRegular;

    /// <summary>Enabled tiers, ascending MinTrust. Values already inherited.</summary>
    public readonly List<TrustTier> Tiers = new List<TrustTier>();

    /// <summary>The GAME_PLAN 8.2 numbers (same as customers.json), with the M1 tiers.</summary>
    public static TrustRules Default()
    {
      var r = new TrustRules();
      r.Tiers.Add(new TrustTier { Id = "cold", MinTrust = 0, MaxPacks = 1, MaySnitch = true });
      r.Tiers.Add(new TrustTier { Id = "customer", MinTrust = 20 });
      r.Tiers.Add(new TrustTier { Id = "regular", MinTrust = 40, MaxPacks = 3, PriceMulBp = 10500, PacksBase = 1, PacksPerTrust = 30 });
      r.Tiers.Add(new TrustTier { Id = "trusted", MinTrust = 60, MaxPacks = 3, PriceMulBp = 10500, PacksBase = 1, PacksPerTrust = 30 });
      return r;
    }

    /// <summary>From customers.json. Disabled tiers (loyal, M2) are left out; bad data falls back to defaults.</summary>
    public static TrustRules FromDefs(GameDefs defs)
    {
      var r = Default();
      if (defs == null || !defs.Data.HasFile("customers")) return r;
      Tuning t = defs.Data;
      r.Start = t.Int("customers.trust.start", r.Start);
      r.Max = t.Int("customers.trust.max", r.Max);
      r.PipSize = Math.Max(1, t.Int("customers.trust.pipSize", r.PipSize));
      r.Pips = t.Int("customers.trust.pips", r.Pips);
      r.OnTimeGain = t.Int("customers.trust.onTimeGain", r.OnTimeGain);
      r.GainScale = Math.Max(1, t.Int("customers.trust.gainScale", r.GainScale));
      r.PerExtraCanGain = t.Int("customers.trust.perExtraCanGain", r.PerExtraCanGain);
      r.ExtraCanGainMax = t.Int("customers.trust.extraCanGainMax", r.ExtraCanGainMax);
      r.LateWindowMinutes = (int)Math.Round(t.Double("customers.trust.lateWindowGameHours", 1) * 60);
      r.LateGain = t.Int("customers.trust.lateGain", r.LateGain);
      r.RefusedLoss = t.Int("customers.trust.refusedLoss", r.RefusedLoss);
      r.MissedLoss = t.Int("customers.trust.missedLoss", r.MissedLoss);
      r.CopSeenLoss = t.Int("customers.trust.copSeenLoss", r.CopSeenLoss);
      r.IdleAfterDays = Math.Max(1, t.Int("customers.trust.idleAfterGameDays", r.IdleAfterDays));
      r.IdleLossPerDay = t.Int("customers.trust.idleLossPerDay", r.IdleLossPerDay);
      r.IdleFloor = t.Int("customers.trust.idleFloor", r.IdleFloor);
      r.LeaveAt = t.Int("customers.trust.leaveAt", r.LeaveAt);

      r.SnitchBelowTrust = t.Int("customers.snitch.belowTrust", r.SnitchBelowTrust);
      r.SnitchBaseBp = Bp(t.Double("customers.snitch.base", 0.05));
      r.SnitchPerPointBp = Bp(t.Double("customers.snitch.perPointBelow", 0.01));
      r.SnitchPerSnitchyBp = Bp(t.Double("customers.snitch.perSnitchy", 0.10));
      r.SnitchMaxBp = Bp(t.Double("customers.snitch.max", 0.5));
      r.SnitchKnownFloorBp = Bp(t.Double("customers.snitch.knownFloor", 0.6));

      r.WinBackAfterDays = Math.Max(1, t.Int("customers.winBack.afterGameDays", r.WinBackAfterDays));
      r.WinBackTrust = t.Int("customers.winBack.returnTrust", r.WinBackTrust);
      r.WinBackOncePerRegular = t.Bool("customers.winBack.oncePerRegular", false);

      JsonNode tiers = t.Get("customers.tiers");
      if (tiers.IsArray && tiers.Count > 0)
      {
        var list = new List<TrustTier>();
        TrustTier below = null;
        for (int i = 0; i < tiers.Count; i++)
        {
          JsonNode n = tiers[i];
          if (!n["enabled"].AsBool(true)) continue;
          var tier = new TrustTier
          {
            Id = n["id"].AsString(),
            MinTrust = n["minTrust"].AsInt(0),
            MaxPacks = n.Has("maxPacks") ? n["maxPacks"].AsInt(int.MaxValue) : below?.MaxPacks ?? int.MaxValue,
            MaySnitch = n["maySnitch"].AsBool(false),
            PriceMulBp = n.Has("priceMul") ? Bp(n["priceMul"].AsDouble(1)) : below?.PriceMulBp ?? EconomyRules.BasisPoints,
            PacksBase = n.Has("packsBase") ? n["packsBase"].AsInt(0) : below?.PacksBase ?? 0,
            PacksPerTrust = n.Has("packsPerTrust") ? n["packsPerTrust"].AsInt(0) : below?.PacksPerTrust ?? 0,
          };
          // Cold's one-pack cap is Cold's alone: a higher tier without maxPacks has no tier cap.
          if (!n.Has("maxPacks") && below != null && below.MaySnitch) tier.MaxPacks = int.MaxValue;
          list.Add(tier);
          below = tier;
        }
        list.Sort((a, b) => a.MinTrust.CompareTo(b.MinTrust));
        if (list.Count > 0) { r.Tiers.Clear(); r.Tiers.AddRange(list); }
      }
      return r;
    }

    static int Bp(double v) => (int)Math.Round(v * EconomyRules.BasisPoints);

    // ---- queries ----------------------------------------------------------------------------------

    public int Clamp(int tr) => tr < 0 ? 0 : tr > Max ? Max : tr;

    /// <summary>Pips shown on the phone: floor(Tr / 20), 0..5.</summary>
    public int PipsOf(int tr) => Math.Min(Pips, Clamp(tr) / PipSize);

    /// <summary>Highest enabled tier with MinTrust ≤ Tr.</summary>
    public TrustTier TierOf(int tr)
    {
      TrustTier best = Tiers.Count > 0 ? Tiers[0] : null;
      foreach (var t in Tiers) if (t.MinTrust <= tr) best = t;
      return best;
    }

    public int TierIndex(int tr)
    {
      int idx = 0;
      for (int i = 0; i < Tiers.Count; i++) if (Tiers[i].MinTrust <= tr) idx = i;
      return idx;
    }

    /// <summary>
    /// Packs a regular asks for at Tr: PacksBase + floor(Tr / PacksPerTrust) where the tier defines it, else
    /// the regular's minimum; then clamped to [packsMin, min(tier cap, packsMax)]. A cap below the minimum
    /// wins (Cold asks for 1 pack even from Brenda). Always ≥ 1.
    /// </summary>
    public int PacksFor(int tr, int packsMin, int packsMax)
    {
      TrustTier tier = TierOf(tr);
      int want = tier != null && tier.PacksPerTrust > 0 ? tier.PacksBase + Clamp(tr) / tier.PacksPerTrust : packsMin;
      int hi = Math.Min(packsMax, tier?.MaxPacks ?? int.MaxValue);
      int n = Math.Max(packsMin, want);
      if (n > hi) n = hi;
      return Math.Max(1, n);
    }

    public int PriceMulBpOf(int tr) => TierOf(tr)?.PriceMulBp ?? EconomyRules.BasisPoints;

    /// <summary>On time, right product, mix ≥ asked: round(8 × (1 − Tr/150)) + min(6, 2 × extra cans).</summary>
    public int OnTimeGainFor(int tr, int extraCans)
    {
      int num = OnTimeGain * (GainScale - Clamp(tr));
      int baseGain = num >= 0 ? (2 * num + GainScale) / (2 * GainScale) : -((-2 * num + GainScale) / (2 * GainScale));
      int extra = Math.Min(ExtraCanGainMax, PerExtraCanGain * Math.Max(0, extraCans));
      return baseGain + extra;
    }

    /// <summary>Snitch chance in basis points after a loss leaves Tr (0 when Tr ≥ belowTrust).</summary>
    public int SnitchChanceBp(int tr, int snitchy)
    {
      if (tr >= SnitchBelowTrust) return 0;
      int p = SnitchBaseBp + SnitchPerPointBp * (SnitchBelowTrust - tr) + SnitchPerSnitchyBp * snitchy;
      return p < 0 ? 0 : p > SnitchMaxBp ? SnitchMaxBp : p;
    }

    /// <summary>Trust after <paramref name="idleDays"/> whole game days without a filled order: from day
    /// IdleAfterDays on, −3 per day, never taking Tr below IdleFloor (a Tr already below stays).</summary>
    public int AfterIdle(int tr, int idleDays)
    {
      int days = idleDays - IdleAfterDays + 1;
      if (days <= 0 || tr <= IdleFloor) return tr;
      return Math.Max(IdleFloor, tr + IdleLossPerDay * days);
    }
  }
}
