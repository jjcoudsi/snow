// Snow.Sim economy: the numbers the wallet, inventory, stash and packing bench run on (W2-04, M1-02).
// Legacy() = today's prototype (SnowConfig defaults, SnowGame*.cs behaviour). FromDefs() = M1 (GAME_PLAN
// 5.2, 5.3, 7.1, 7.2): mix 1-6, per-product pack price with quality and saturation, free packing, dirty-only
// street spending, laundering cap on dirty in with a 06:00 reset. Every branch tests LegacyRules.
using System.Collections.Generic;

namespace Snow.Sim
{
  /// <summary>One product's economy numbers (M1). Money whole dollars; product stays abstract.</summary>
  public sealed class ProductEconomy
  {
    public string Id;
    /// <summary>Bag price in dirty dollars; -1 = not sold as a bag (produced).</summary>
    public long BagCost = -1;
    public int CansPerBag = 12;
    /// <summary>P in the pack price formula, whole dollars per special can.</summary>
    public long PricePerCan;
    /// <summary>Base quality 1-5 (M1 quality = base quality).</summary>
    public int Quality = 3;

    public bool CanBuyBag => BagCost >= 0 && CansPerBag > 0;
  }

  /// <summary>Economy and product rules. Money is whole dollars; rates are basis points (1/10,000);
  /// saturation is parts per million (1,000,000 = full price).</summary>
  public sealed class EconomyRules
  {
    public const int BasisPoints = 10000;
    public const int FullPpm = 1_000_000;

    /// <summary>True: today's prototype rules (mix 0 allowed, soda cost per pack, spending takes dirty then
    /// clean, flat pack value, no saturation). False: M1 rules (GAME_PLAN 5.2-5.3, 7.1-7.2).</summary>
    public bool LegacyRules = true;

    /// <summary>The default product (legacy: the only one; M1: the first enabled product).</summary>
    public string ProductId = "street_cut";

    // Start (SnowConfig.startCash).
    public long StartDirty = 400;
    public long StartClean = 0;

    // Carry (SnowConfig.carryPacks, carryCans).
    public int CarryPacks = 6;
    public int CarryCans = 24;

    // Supplier, legacy (SnowConfig.brickPrice, cansPerBrick; Marco closes at 20:00). M1 uses Products.
    public long BagCost = 180;
    public int CansPerBag = 12;
    /// <summary>Minute of day the supplier closes; M1: never (Dex's hours belong to Sim/Story).</summary>
    public int SupplierClosesMinute = 20 * 60;

    // Packing (SnowConfig.sodaCost, packSecs, heatPerSpecial; mix keys clamp 0..6, new game 3).
    public long PackCost = 3;
    public double PackSeconds = 1.3;
    public int MixMin = 0, MixMax = 6, MixDefault = 3;
    /// <summary>M1: mix keys (and product cycle) work only at the bench.</summary>
    public bool MixKeysBenchOnly;
    public double StashHeatPerSpecial = 1.6;

    // Pack value, legacy (SnowConfig.priceBase + priceSpecial × mix) and the dealer's cut.
    // M1: PriceBase = pricing.packBase; P comes from the product.
    public long PriceBase = 10;
    public long PricePerSpecial = 42;
    public int DealerCutBp = 2500;

    // M1 products and quality multipliers (pricing.qualityMul, index 1..5, basis points).
    public readonly List<ProductEconomy> Products = new List<ProductEconomy>();
    public readonly int[] QualityMulBp = { 0, 7000, 8500, 10000, 12000, 14500 };

    // M1 saturation (GAME_PLAN 5.3). Off under legacy rules.
    public bool SaturationEnabled;
    public readonly List<string> SaturationZones = new List<string>();
    public int SatPerSalePpm = 960_000;
    public int SatRecoverPpmPerRealMinute = 20_000;
    public int SatFloorPpm = 600_000;
    /// <summary>Game seconds per real minute (60 × 86,400 / daySec; 5,760 at 900 s days).</summary>
    public long GameSecondsPerRealMinute = 5760;

    // Laundering (SnowConfig.launderRate, launderCap; machines v1-v3). The cap counts DIRTY IN (W2-04 ruling).
    public int LaunderRateBp = 8000;
    public long LaunderCapPerMachinePerDay = 450;
    /// <summary>Smallest dirty amount a machine takes (today: any positive amount).</summary>
    public long LaunderMinDirty = 1;
    public readonly List<string> LaunderMachines = new List<string> { "v1", "v2", "v3" };
    /// <summary>Minute of day the daily limits roll over (legacy: day change; M1: 06:00).</summary>
    public int LimitsResetMinute = 0;

    // Stashes and losses (SnowConfig.garagePrice, deathCashLoss).
    public bool HasGarage = true;
    public long GaragePrice = 900;
    public int BlackoutDirtyLossBp = 3000;

    /// <summary>Today's rules with SnowConfig's default values. W2-09 copies the live SnowConfig asset
    /// values over these (floats → whole dollars, rates → basis points) before building the Sim.</summary>
    public static EconomyRules Legacy() => new EconomyRules();

    /// <summary>M1 rules from tuning.json/products.json.</summary>
    public static EconomyRules FromDefs(GameDefs defs)
    {
      var r = new EconomyRules
      {
        LegacyRules = false,
        MixMin = 1,
        MixMax = 6,
        MixDefault = 3,
        PackCost = 0,
        MixKeysBenchOnly = true,
        SaturationEnabled = true,
        SupplierClosesMinute = int.MaxValue,
        LaunderRateBp = 8500,
        LaunderCapPerMachinePerDay = 200,
        LaunderMinDirty = 2,
        LimitsResetMinute = 6 * 60,
        HasGarage = false, // GAME_PLAN 6.3: second stash is M2
        StartDirty = 200,
        BagCost = 130,
        PricePerSpecial = 22,
      };
      if (defs == null) return r;
      EconomyDefs e = defs.Economy;
      r.StartDirty = defs.Start.Dirty;
      r.StartClean = defs.Start.Clean;
      r.CarryPacks = e.CarryPacks;
      r.CarryCans = e.CarryLooseCans;
      r.PackCost = e.PackingCost;
      r.PackSeconds = e.PackingSecPerPack;
      r.MixMin = System.Math.Max(1, e.MixMin); // mix 0 is never allowed under M1 rules
      r.MixMax = System.Math.Max(r.MixMin, e.MixMax);
      r.MixDefault = e.MixDefault < r.MixMin ? r.MixMin : e.MixDefault > r.MixMax ? r.MixMax : e.MixDefault;
      r.MixKeysBenchOnly = e.PackingBenchOnly;
      r.LaunderRateBp = (int)System.Math.Round(e.CleanPerDirty * BasisPoints);
      r.LaunderCapPerMachinePerDay = e.LaunderCapPerMachinePerDay;
      r.LaunderMinDirty = System.Math.Max(1, e.LaunderMinDirty);
      r.LaunderMachines.Clear();
      r.LaunderMachines.AddRange(e.LaunderMachines);
      r.LimitsResetMinute = defs.Clock.ResetMinute;

      Tuning t = defs.Data;
      r.SatPerSalePpm = ToPpm(t.Double("tuning.saturation.perSaleMul", 0.96));
      r.SatRecoverPpmPerRealMinute = ToPpm(t.Double("tuning.saturation.recoverPerRealMin", 0.02));
      r.SatFloorPpm = ToPpm(t.Double("tuning.saturation.floor", 0.6));
      r.SaturationZones.AddRange(t.StringList("tuning.saturation.zones"));
      double daySec = defs.Clock.DaySec > 0 ? defs.Clock.DaySec : GameClock.DefaultRealSecondsPerDay;
      r.GameSecondsPerRealMinute = System.Math.Max(1, (long)System.Math.Round(60.0 * GameClock.SecondsPerDay / daySec));

      r.PriceBase = defs.Products.PackBase;
      for (int q = 1; q <= 5; q++) r.QualityMulBp[q] = (int)System.Math.Round(defs.Products.QualityMul(q) * BasisPoints);
      foreach (ProductDef p in defs.Products.Enabled)
      {
        r.Products.Add(new ProductEconomy
        {
          Id = p.Id, BagCost = p.BagCost, CansPerBag = p.CansPerBag, PricePerCan = p.PricePerCan, Quality = p.Quality,
        });
      }
      if (r.Products.Count > 0)
      {
        ProductEconomy first = r.Products[0];
        r.ProductId = first.Id;
        if (first.BagCost >= 0) r.BagCost = first.BagCost;
        r.CansPerBag = first.CansPerBag;
        r.PricePerSpecial = first.PricePerCan;
      }
      return r;
    }

    static int ToPpm(double v) => (int)System.Math.Round(System.Math.Max(0, System.Math.Min(1, v)) * FullPpm);

    public int ClampMix(int mix) => mix < MixMin ? MixMin : mix > MixMax ? MixMax : mix;

    public bool IsValidMix(int mix) => mix >= MixMin && mix <= MixMax;

    public bool IsLaunderMachine(string id) => id != null && LaunderMachines.Contains(id);

    /// <summary>M1 product by id, or null. Legacy rules have no product list (use the legacy fields).</summary>
    public ProductEconomy Product(string id)
    {
      if (id == null) return null;
      foreach (var p in Products) if (string.Equals(p.Id, id, System.StringComparison.Ordinal)) return p;
      return null;
    }

    /// <summary>True when a pack could have been made under these rules (save validator, deliveries).</summary>
    public bool IsValidPack(PackItem item)
    {
      if (item.ProductId == null || !IsValidMix(item.Mix)) return false;
      return LegacyRules || Product(item.ProductId) != null;
    }

    /// <summary>Q multiplier in basis points for a quality 1-5 (0 outside).</summary>
    public int QualityBp(int quality) => quality >= 1 && quality <= 5 ? QualityMulBp[quality] : 0;

    /// <summary>
    /// The "limits day" for a clock time: the day number, rolling over at <see cref="LimitsResetMinute"/>
    /// (M1: 06:00, so 02:00 on day 3 still counts as day 2). Pass it to Wallet.Launder / NewDay.
    /// </summary>
    public int LimitsDayAt(long totalGameSeconds)
    {
      long shifted = totalGameSeconds - (long)LimitsResetMinute * GameClock.SecondsPerMinute;
      long day = shifted >= 0 ? shifted / GameClock.SecondsPerDay : -((-shifted + GameClock.SecondsPerDay - 1) / GameClock.SecondsPerDay);
      return (int)(day + 1);
    }
  }
}
