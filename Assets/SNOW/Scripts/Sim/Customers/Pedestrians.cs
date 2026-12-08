// Snow.Sim customers (M1-06): who a street pedestrian really is (GAME_PLAN 8.1, D19).
// Hidden type with visible tells; shares 65/20/8/7 with robber x0.3 while the pistol is visible and
// x1.5 at night, caller x2 while Known; the first 3 approaches of a new game are forced Buyer/Haggler
// and no Robber/Caller rolls before minute 5. Zone multipliers for spawning and price come from
// customers.json street. All rolls use the street RNG stream. Movement and the 16-ped pool are Runtime.
using System;
using System.Collections.Generic;

namespace Snow.Sim.Customers
{
  /// <summary>Hidden street type. Append only (saved).</summary>
  public enum StreetType { Buyer, Haggler, Robber, Caller }

  /// <summary>One buyerTypes row.</summary>
  [Serializable]
  public sealed class StreetTypeDef
  {
    public StreetType Type;
    public string Id;
    public double Share;
    public string[] Tells = Array.Empty<string>();
    /// <summary>Haggle midpoint offset (haggler -0.10).</summary>
    public double R50Offset;
    public bool Counters;
  }

  /// <summary>Street selling and haggle tuning (customers.json street, haggle, buyerTypes).</summary>
  [Serializable]
  public sealed class StreetTuning
  {
    public int PedestrianPool = 16, MaxActive = 12;
    public double ActiveRadiusM = 50, BuyIconRangeM = 15;
    public int TellsPerBuyer = 2;
    public int ForcedSafeApproaches = 3;
    public double NoRiskTypesBeforeSec = 300;
    public readonly List<string> BusyZones = new List<string> { "park_west", "boardwalk" };
    public double BusyBuyerMulMin = 2.0, BusyBuyerMulMax = 3.0;
    public readonly List<string> RiskyZones = new List<string> { "depot_yard", "north_road_night" };
    public double RiskyBuyerMul = 0.5, RiskyPriceBonusMin = 0.3, RiskyPriceBonusMax = 0.5;
    /// <summary>Not in data yet (gap): robber/caller weight multiplier in risky zones ("more robbers/callers").</summary>
    public double RiskyRiskTypeMul = 1.0;

    // haggle
    public long AskStep = 5;
    public double K = 12.8, R50 = 1.19, MaxRatio = 1.35;
    public double CounterBase = 0.85, CounterSpread = 0.2;
    public int PatienceRounds = 3, RefusalsToWalk = 2, UsualPriceAfterSales = 3;

    // robber / caller
    public double RobberPistolVisibleMul = 0.3, RobberNightMul = 1.5;
    public int RobberHp = 60, RobberPacksGrabbed = 1;
    public double RobberRunSpeedMps = 4.5;
    public double CallerKnownMul = 2.0, CallerDialSec = 3.0;
    public long CallerTalkDownCost = 10;

    /// <summary>Indexed by <see cref="StreetType"/>.</summary>
    public StreetTypeDef[] Types =
    {
      new StreetTypeDef { Type = StreetType.Buyer, Id = "buyer", Share = 0.65, Tells = new[] { "relaxed" } },
      new StreetTypeDef { Type = StreetType.Haggler, Id = "haggler", Share = 0.20, Tells = new[] { "counting_coins" }, R50Offset = -0.10, Counters = true },
      new StreetTypeDef { Type = StreetType.Robber, Id = "robber", Share = 0.08, Tells = new[] { "hands_in_pockets", "nervous_glance" } },
      new StreetTypeDef { Type = StreetType.Caller, Id = "caller", Share = 0.07, Tells = new[] { "phone_out" } },
    };

    public StreetTypeDef Def(StreetType t) => Types[(int)t];

    /// <summary>Reads customers.json through the loaded defs; missing keys keep the defaults.</summary>
    public static StreetTuning FromDefs(GameDefs defs)
    {
      var t = new StreetTuning();
      if (defs == null || !defs.Data.HasFile("customers")) return t;
      Tuning d = defs.Data;
      t.PedestrianPool = d.Int("customers.street.pedestrianPool", t.PedestrianPool);
      t.MaxActive = d.Int("customers.street.maxActive", t.MaxActive);
      t.ActiveRadiusM = d.Double("customers.street.activeRadiusM", t.ActiveRadiusM);
      t.BuyIconRangeM = d.Double("customers.street.buyIconRangeM", t.BuyIconRangeM);
      t.TellsPerBuyer = d.Int("customers.street.tellsPerBuyer", t.TellsPerBuyer);
      t.ForcedSafeApproaches = d.Int("customers.street.forcedSafeApproaches", t.ForcedSafeApproaches);
      t.NoRiskTypesBeforeSec = d.Double("customers.street.noRiskTypesBeforeSec", t.NoRiskTypesBeforeSec);
      ReadList(d, "customers.street.busyZones", t.BusyZones);
      ReadList(d, "customers.street.riskyZones", t.RiskyZones);
      t.BusyBuyerMulMin = d.Double("customers.street.busyBuyerMulMin", t.BusyBuyerMulMin);
      t.BusyBuyerMulMax = d.Double("customers.street.busyBuyerMulMax", t.BusyBuyerMulMax);
      t.RiskyBuyerMul = d.Double("customers.street.riskyBuyerMul", t.RiskyBuyerMul);
      t.RiskyPriceBonusMin = d.Double("customers.street.riskyPriceBonusMin", t.RiskyPriceBonusMin);
      t.RiskyPriceBonusMax = d.Double("customers.street.riskyPriceBonusMax", t.RiskyPriceBonusMax);
      t.RiskyRiskTypeMul = d.Double("customers.street.riskyRiskTypeMul", t.RiskyRiskTypeMul);

      t.AskStep = d.Long("customers.haggle.askStep", t.AskStep);
      t.K = d.Double("customers.haggle.k", t.K);
      t.R50 = d.Double("customers.haggle.r50", t.R50);
      t.MaxRatio = d.Double("customers.haggle.maxRatio", t.MaxRatio);
      t.CounterBase = d.Double("customers.haggle.counterBase", t.CounterBase);
      t.CounterSpread = d.Double("customers.haggle.counterSpread", t.CounterSpread);
      t.PatienceRounds = d.Int("customers.haggle.patienceRounds", t.PatienceRounds);
      t.RefusalsToWalk = d.Int("customers.haggle.refusalsToWalk", t.RefusalsToWalk);
      t.UsualPriceAfterSales = d.Int("customers.haggle.usualPriceAfterSales", t.UsualPriceAfterSales);

      JsonNode types = d.Get("customers.buyerTypes");
      for (int i = 0; i < types.Count; i++)
      {
        JsonNode n = types[i];
        int k = IndexOfId(t, n["id"].AsString());
        if (k < 0) continue;
        StreetTypeDef def = t.Types[k];
        def.Share = n["share"].AsDouble(def.Share);
        def.R50Offset = n["r50Offset"].AsDouble(def.R50Offset);
        def.Counters = n["counters"].AsBool(def.Counters);
        JsonNode tells = n["tells"];
        if (tells.IsArray)
        {
          var l = new List<string>();
          for (int j = 0; j < tells.Count; j++) { string s = tells[j].AsString(); if (s != null) l.Add(s); }
          def.Tells = l.ToArray();
        }
        switch (def.Type)
        {
          case StreetType.Robber:
            t.RobberPistolVisibleMul = n["pistolVisibleMul"].AsDouble(t.RobberPistolVisibleMul);
            t.RobberNightMul = n["nightMul"].AsDouble(t.RobberNightMul);
            t.RobberHp = n["hp"].AsInt(t.RobberHp);
            t.RobberRunSpeedMps = n["runSpeedMps"].AsDouble(t.RobberRunSpeedMps);
            t.RobberPacksGrabbed = n["packsGrabbed"].AsInt(t.RobberPacksGrabbed);
            break;
          case StreetType.Caller:
            t.CallerKnownMul = n["knownMul"].AsDouble(t.CallerKnownMul);
            t.CallerDialSec = n["dialSec"].AsDouble(t.CallerDialSec);
            t.CallerTalkDownCost = n["talkDownCost"].AsLong(t.CallerTalkDownCost);
            break;
        }
      }
      return t;
    }

    static int IndexOfId(StreetTuning t, string id)
    {
      for (int i = 0; i < t.Types.Length; i++) if (t.Types[i].Id == id) return i;
      return -1;
    }

    static void ReadList(Tuning d, string path, List<string> into)
    {
      JsonNode n = d.Get(path);
      if (!n.IsArray) return;
      into.Clear();
      for (int i = 0; i < n.Count; i++) { string s = n[i].AsString(); if (s != null) into.Add(s); }
    }
  }

  /// <summary>Saved street progress (needs a GameState home).</summary>
  [Serializable]
  public sealed class StreetState
  {
    /// <summary>Street approaches rolled this game (first-3-safe counts these).</summary>
    public int Approaches;
    /// <summary>Street sales per product id (the "usual price" range shows after N).</summary>
    public List<string> SoldProductIds = new List<string>();
    public List<int> SoldCounts = new List<int>();

    public int SalesOf(string productId)
    {
      int i = SoldProductIds.IndexOf(productId);
      return i >= 0 ? SoldCounts[i] : 0;
    }

    public void AddSale(string productId)
    {
      if (productId == null) return;
      int i = SoldProductIds.IndexOf(productId);
      if (i >= 0) SoldCounts[i]++;
      else { SoldProductIds.Add(productId); SoldCounts.Add(1); }
    }
  }

  /// <summary>What the type roll needs to know.</summary>
  public struct StreetRollContext
  {
    /// <summary>Real play seconds since the new game started.</summary>
    public double PlaySec;
    public bool PistolVisible;
    public bool Night;
    /// <summary>Known K &gt; 0.</summary>
    public bool Known;
    public string ZoneId;
  }

  /// <summary>A rolled street customer.</summary>
  public struct StreetCustomer
  {
    public StreetType Type;
    /// <summary>Visible tells (string ids "tell.&lt;id&gt;" in en.json); up to TellsPerBuyer.</summary>
    public string Tell1, Tell2;
    /// <summary>Risky-zone price bonus (0.3-0.5) or 0.</summary>
    public double PriceBonus;
  }

  /// <summary>Rules for rolling street customers. Holds tuning only.</summary>
  public sealed class Pedestrians
  {
    readonly StreetTuning _t;
    readonly double[] _w = new double[4];

    public Pedestrians(StreetTuning tuning) { _t = tuning ?? new StreetTuning(); }

    public StreetTuning Tuning => _t;

    public bool IsBusy(string zoneId) => zoneId != null && _t.BusyZones.Contains(zoneId);
    public bool IsRisky(string zoneId) => zoneId != null && _t.RiskyZones.Contains(zoneId);

    /// <summary>Buyer spawn multiplier for a zone: busy 2-3x (rolled), risky 0.5x, else 1.</summary>
    public double BuyerRateMul(string zoneId, IRandom street)
    {
      if (IsBusy(zoneId)) return _t.BusyBuyerMulMin + (_t.BusyBuyerMulMax - _t.BusyBuyerMulMin) * Draw(street);
      if (IsRisky(zoneId)) return _t.RiskyBuyerMul;
      return 1.0;
    }

    /// <summary>Type weights for this context (unnormalised). The first approaches and the first 5 minutes
    /// allow only Buyer/Haggler.</summary>
    public void Weights(in StreetRollContext ctx, int approachesSoFar, double[] into)
    {
      bool safe = approachesSoFar < _t.ForcedSafeApproaches || ctx.PlaySec < _t.NoRiskTypesBeforeSec;
      into[0] = _t.Def(StreetType.Buyer).Share;
      into[1] = _t.Def(StreetType.Haggler).Share;
      if (safe) { into[2] = 0; into[3] = 0; return; }
      double risky = IsRisky(ctx.ZoneId) ? _t.RiskyRiskTypeMul : 1.0;
      into[2] = _t.Def(StreetType.Robber).Share * (ctx.PistolVisible ? _t.RobberPistolVisibleMul : 1.0)
                * (ctx.Night ? _t.RobberNightMul : 1.0) * risky;
      into[3] = _t.Def(StreetType.Caller).Share * (ctx.Known ? _t.CallerKnownMul : 1.0) * risky;
    }

    /// <summary>Rolls one approach and counts it in <paramref name="state"/>. Street RNG stream only.</summary>
    public StreetCustomer Roll(StreetState state, in StreetRollContext ctx, IRandom street)
    {
      Weights(ctx, state != null ? state.Approaches : int.MaxValue, _w);
      if (state != null) state.Approaches++;
      double sum = _w[0] + _w[1] + _w[2] + _w[3];
      double u = Draw(street) * sum;
      int k = 0;
      for (; k < 3; k++) { if (u < _w[k]) break; u -= _w[k]; }
      while (k > 0 && _w[k] <= 0) k--; // float edge: never pick a zero-weight type
      var c = new StreetCustomer { Type = (StreetType)k };
      PickTells(_t.Def(c.Type).Tells, street, out c.Tell1, out c.Tell2);
      if (IsRisky(ctx.ZoneId))
        c.PriceBonus = _t.RiskyPriceBonusMin + (_t.RiskyPriceBonusMax - _t.RiskyPriceBonusMin) * Draw(street);
      return c;
    }

    void PickTells(string[] tells, IRandom street, out string a, out string b)
    {
      a = null; b = null;
      int n = tells?.Length ?? 0;
      if (n == 0 || _t.TellsPerBuyer <= 0) return;
      int i = n == 1 ? 0 : street.Range(0, n);
      a = tells[i];
      if (n < 2 || _t.TellsPerBuyer < 2) return;
      int j = street.Range(0, n - 1);
      if (j >= i) j++;
      b = tells[j];
    }

    static double Draw(IRandom r) => r != null ? r.Next01() : 0.5;
  }
}
