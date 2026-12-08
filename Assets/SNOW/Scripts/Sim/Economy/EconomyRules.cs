// Snow.Sim economy: the numbers the wallet, inventory, stash and packing bench run on (W2-04).
// Legacy() = today's prototype (SnowConfig defaults, SnowGame*.cs behaviour). FromDefs() = the M1 data
// numbers; the M1 rule changes (GAME_PLAN 5.2, 7.1) arrive in M1-02 behind LegacyRules == false.
using System.Collections.Generic;

namespace Snow.Sim
{
  /// <summary>Economy and product rules. Money is whole dollars; rates are basis points (1/10,000).</summary>
  public sealed class EconomyRules
  {
    public const int BasisPoints = 10000;

    /// <summary>True: today's prototype rules (mix 0 allowed, soda cost per pack, spending takes dirty then
    /// clean, laundering caps the dirty input). False: M1 rules (M1-02 adds the branches).</summary>
    public bool LegacyRules = true;

    /// <summary>The product the bench packs and the supplier sells (today there is only one).</summary>
    public string ProductId = "street_cut";

    // Start (SnowConfig.startCash).
    public long StartDirty = 400;
    public long StartClean = 0;

    // Carry (SnowConfig.carryPacks, carryCans).
    public int CarryPacks = 6;
    public int CarryCans = 24;

    // Supplier (SnowConfig.brickPrice, cansPerBrick; Marco closes at 20:00).
    public long BagCost = 180;
    public int CansPerBag = 12;
    public int SupplierClosesMinute = 20 * 60;

    // Packing (SnowConfig.sodaCost, packSecs, heatPerSpecial; mix keys clamp 0..6, new game 3).
    public long PackCost = 3;
    public double PackSeconds = 1.3;
    public int MixMin = 0, MixMax = 6, MixDefault = 3;
    public double StashHeatPerSpecial = 1.6;

    // Pack value (SnowConfig.priceBase + priceSpecial * mix) and the dealer's cut.
    public long PriceBase = 10;
    public long PricePerSpecial = 42;
    public int DealerCutBp = 2500;

    // Laundering (SnowConfig.launderRate, launderCap; machines v1-v3).
    public int LaunderRateBp = 8000;
    public long LaunderCapPerMachinePerDay = 450;
    /// <summary>Smallest dirty amount a machine takes (today: any positive amount).</summary>
    public long LaunderMinDirty = 1;
    public readonly List<string> LaunderMachines = new List<string> { "v1", "v2", "v3" };

    // Stashes and losses (SnowConfig.garagePrice, deathCashLoss).
    public bool HasGarage = true;
    public long GaragePrice = 900;
    public int BlackoutDirtyLossBp = 3000;

    /// <summary>Today's rules with SnowConfig's default values. W2-09 copies the live SnowConfig asset
    /// values over these (floats → whole dollars, rates → basis points) before building the Sim.</summary>
    public static EconomyRules Legacy() => new EconomyRules();

    /// <summary>The M1 numbers from tuning.json/products.json. Only the values move here; legacy-only
    /// behaviour stays until M1-02 branches on <see cref="LegacyRules"/>.</summary>
    public static EconomyRules FromDefs(GameDefs defs)
    {
      var r = new EconomyRules { LegacyRules = false };
      if (defs == null) return r;
      EconomyDefs e = defs.Economy;
      r.StartDirty = defs.Start.Dirty;
      r.StartClean = defs.Start.Clean;
      r.CarryPacks = e.CarryPacks;
      r.CarryCans = e.CarryLooseCans;
      r.PackCost = e.PackingCost;
      r.PackSeconds = e.PackingSecPerPack;
      r.MixMin = e.MixMin;
      r.MixMax = e.MixMax;
      r.MixDefault = e.MixDefault;
      r.LaunderRateBp = (int)System.Math.Round(e.CleanPerDirty * BasisPoints);
      r.LaunderCapPerMachinePerDay = e.LaunderCapPerMachinePerDay;
      r.LaunderMinDirty = System.Math.Max(1, e.LaunderMinDirty);
      r.LaunderMachines.Clear();
      r.LaunderMachines.AddRange(e.LaunderMachines);
      r.HasGarage = false; // GAME_PLAN 6.3: second stash is M2
      ProductDef p = defs.Products.Enabled.Count > 0 ? defs.Products.Enabled[0] : null;
      if (p != null)
      {
        r.ProductId = p.Id;
        if (p.BagCost >= 0) r.BagCost = p.BagCost;
        r.CansPerBag = p.CansPerBag;
        r.PriceBase = defs.Products.PackBase;
        r.PricePerSpecial = p.PricePerCan;
      }
      return r;
    }

    public int ClampMix(int mix) => mix < MixMin ? MixMin : mix > MixMax ? MixMax : mix;

    public bool IsLaunderMachine(string id) => id != null && LaunderMachines.Contains(id);
  }
}
