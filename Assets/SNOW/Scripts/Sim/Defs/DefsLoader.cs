// Snow.Sim defs: loads the content JSON (Resources/Data/*.json) into Tuning + typed defs.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Snow.Sim
{
  /// <summary>Everything loaded from the data files. Read-only definitions, never game state.</summary>
  public sealed class GameDefs
  {
    /// <summary>Generic path access to every file, e.g. Data.Int("police.stars.capM1").</summary>
    public readonly Tuning Data = new Tuning();
    public readonly ProductCatalog Products = new ProductCatalog();
    public readonly StartDefs Start = new StartDefs();
    public readonly ClockDefs Clock = new ClockDefs();
    public readonly RestDefs Rest = new RestDefs();
    public readonly EconomyDefs Economy = new EconomyDefs();
    public readonly OrderDefs Orders = new OrderDefs();
    public readonly PoliceDefs Police = new PoliceDefs();

    /// <summary>Every problem found while loading (parse errors, missing or bad keys).</summary>
    public readonly List<string> Errors = new List<string>();

    public bool Ok => Errors.Count == 0;
  }

  /// <summary>
  /// Builds <see cref="GameDefs"/> from file texts. The Runtime passes TextAsset.text
  /// (Resources/Data/&lt;name&gt;); tests read the same files from disk. Never throws: problems go to
  /// <see cref="GameDefs.Errors"/> and the affected values keep safe defaults.
  /// </summary>
  public static class DefsLoader
  {
    /// <summary>The content files, without ".json". strings/ belongs to Loc and is not loaded here.</summary>
    public static readonly IReadOnlyList<string> FileNames =
      Array.AsReadOnly(new[] { "tuning", "products", "customers", "police", "weapons", "events", "dex" });

    /// <summary>Loads every file in <see cref="FileNames"/>; <paramref name="readText"/> returns the text or null if missing.</summary>
    public static GameDefs Load(Func<string, string> readText)
    {
      var defs = new GameDefs();
      foreach (string name in FileNames)
      {
        string text = null;
        try { text = readText?.Invoke(name); }
        catch (Exception e) { defs.Errors.Add(name + ".json: read failed (" + e.GetType().Name + ")"); continue; }
        if (text == null) { defs.Errors.Add(name + ".json: missing"); continue; }
        if (!defs.Data.TryAddFile(name, text, out string error)) defs.Errors.Add(error);
      }
      Build(defs);
      return defs;
    }

    /// <summary>Fills the typed blocks from defs.Data (call again after replacing files).</summary>
    public static void Build(GameDefs defs)
    {
      try
      {
        var r = new Tuning.Reader(defs.Data, defs.Errors);
        if (defs.Data.HasFile("tuning")) { ReadStart(r, defs.Start); ReadClock(r, defs.Clock); ReadRest(r, defs.Rest); ReadEconomy(r, defs.Economy); }
        if (defs.Data.HasFile("products")) ReadProducts(r, defs.Products);
        if (defs.Data.HasFile("customers")) ReadOrders(r, defs.Orders);
        if (defs.Data.HasFile("police")) ReadPolice(r, defs.Police);
      }
      catch (Exception e)
      {
        defs.Errors.Add("defs build failed: " + e.GetType().Name + ": " + e.Message);
      }
    }

    static void ReadStart(Tuning.Reader r, StartDefs d)
    {
      d.Dirty = r.Long("tuning.start.dirty");
      d.Clean = r.Long("tuning.start.clean");
      d.Day = r.Int("tuning.start.day", 1);
      d.TimeMinute = r.ClockMinutes("tuning.start.time", 8 * 60);
      d.Spawn = r.String("tuning.start.spawn");
      if (d.Dirty < 0 || d.Clean < 0) r.Errors.Add("tuning.start: money must be >= 0");
      if (d.Day < 1) { r.Errors.Add("tuning.start.day: must be >= 1"); d.Day = 1; }
    }

    static void ReadClock(Tuning.Reader r, ClockDefs d)
    {
      d.DaySec = r.InRange("tuning.clock.daySec", r.Double("tuning.clock.daySec", GameClock.DefaultRealSecondsPerDay), 1, 86400);
      if (d.DaySec <= 0) d.DaySec = GameClock.DefaultRealSecondsPerDay;
      d.ResetMinute = r.ClockMinutes("tuning.clock.resetTime", 6 * 60);
      d.LightsOutFrom = r.ClockMinutes("tuning.clock.lightsOutFrom");
      d.LightsOutTo = r.ClockMinutes("tuning.clock.lightsOutTo", 6 * 60);
      d.NightFrom = r.ClockMinutes("tuning.clock.nightFrom", 20 * 60);
      d.NightTo = r.ClockMinutes("tuning.clock.nightTo", 6 * 60);
    }

    static void ReadRest(Tuning.Reader r, RestDefs d)
    {
      d.SleepFrom = r.ClockMinutes("tuning.sleep.from", 20 * 60);
      d.SleepTo = r.ClockMinutes("tuning.sleep.to", 4 * 60);
      d.SleepWakeMinute = r.ClockMinutes("tuning.sleep.wakeTime", 8 * 60);
      d.SleepHealFull = r.Bool("tuning.sleep.healFull", true);
      d.SleepAutosave = r.Bool("tuning.sleep.autosave", true);
      d.PassOutAt = r.ClockMinutes("tuning.passOut.at", 4 * 60);
      d.PassOutWakeMinute = r.ClockMinutes("tuning.passOut.wakeTime", 11 * 60);
      d.PassOutWakeAt = r.String("tuning.passOut.wakeAt");
      d.PassOutDirtyLossFrac = r.InRange("tuning.passOut.dirtyLossFrac", r.Double("tuning.passOut.dirtyLossFrac"), 0, 1);
      d.PassOutCashFloor = r.Long("tuning.passOut.cashFloor");
    }

    static void ReadEconomy(Tuning.Reader r, EconomyDefs d)
    {
      d.CarryPacks = r.Int("tuning.carry.packs");
      d.CarryLooseCans = r.Int("tuning.carry.looseCans");
      d.PackingCost = r.Long("tuning.packing.cost");
      d.PackingSecPerPack = r.Double("tuning.packing.secPerPack");
      d.MixMin = r.Int("tuning.packing.mixMin", 1);
      d.MixMax = r.Int("tuning.packing.mixMax", 6);
      d.MixDefault = r.Int("tuning.packing.mixDefault", 3);
      d.PackingBenchOnly = r.Bool("tuning.packing.benchOnly", true);
      if (d.MixMin < 1 || d.MixMax < d.MixMin || d.MixDefault < d.MixMin || d.MixDefault > d.MixMax)
        r.Errors.Add("tuning.packing: need 1 <= mixMin <= mixDefault <= mixMax");
      d.LaunderMachines.Clear();
      d.LaunderMachines.AddRange(r.Tuning.StringList("tuning.laundering.machines"));
      if (d.LaunderMachines.Count == 0) r.Errors.Add("tuning.laundering.machines: at least one id expected");
      d.CleanPerDirty = r.InRange("tuning.laundering.cleanPerDirty", r.Double("tuning.laundering.cleanPerDirty"), 0, 1);
      d.LaunderCapPerMachinePerDay = r.Long("tuning.laundering.capPerMachinePerDay");
      d.LaunderMinDirty = r.Long("tuning.laundering.minDirty");
    }

    static void ReadProducts(Tuning.Reader r, ProductCatalog cat)
    {
      cat.PackBase = r.Long("products.pricing.packBase");
      for (int q = 1; q <= 5; q++)
        cat.SetQualityMul(q, r.Double("products.pricing.qualityMul." + q.ToString(CultureInfo.InvariantCulture)));
      JsonNode list = r.Tuning.Get("products.products");
      if (!list.IsArray) { r.Errors.Add("products.products: array expected"); return; }
      for (int i = 0; i < list.Count; i++)
      {
        string p = "products.products." + i.ToString(CultureInfo.InvariantCulture) + ".";
        var def = new ProductDef
        {
          Id = r.String(p + "id"),
          NameKey = r.String(p + "nameKey"),
          Milestone = r.Int(p + "milestone", 1),
          Enabled = r.Bool(p + "enabled"),
          Stage = r.Int(p + "stage", 1),
          Supplier = r.Tuning.String(p + "supplier"),
          Unlock = r.Tuning.String(p + "unlock"),
          BagCost = r.OptLong(p + "bagCost", -1),
          CansPerBag = r.Int(p + "cansPerBag"),
          PricePerCan = r.Long(p + "pricePerCan"),
          Quality = r.Int(p + "quality", 1),
          StreetDemand = r.Tuning.Double(p + "streetDemand"),
          HeatMul = r.Tuning.Double(p + "heatMul", 1),
          SellSpeedMul = r.Tuning.Double(p + "sellSpeedMul", 1),
          OrdersOnly = r.Tuning.Bool(p + "ordersOnly"),
          BandColor = r.Tuning.String(p + "bandColor"),
        };
        if (def.Quality < 1 || def.Quality > 5) r.Errors.Add(p + "quality: 1-5 expected");
        if (def.Enabled && def.PricePerCan <= 0) r.Errors.Add(p + "pricePerCan: must be > 0 on an enabled product");
        if (!cat.Add(def)) r.Errors.Add(p + "id: empty or duplicate '" + def.Id + "'");
      }
    }

    static void ReadOrders(Tuning.Reader r, OrderDefs d)
    {
      d.MaxOpenTotal = r.Int("customers.orders.maxOpenTotal", 3);
      d.MaxOpenPerCustomer = r.Int("customers.orders.maxOpenPerCustomer", 1);
      d.DueGameHours = r.Double("customers.orders.dueGameHours", 3);
      d.NeedsSupply = r.Bool("customers.orders.needsSupply", true);
      d.TrustStart = r.Int("customers.trust.start");
      d.TrustMax = r.Int("customers.trust.max", 100);
      d.TrustOnTimeGain = r.Int("customers.trust.onTimeGain");
      d.TrustGainScale = r.Int("customers.trust.gainScale", 150);
      d.TrustLateWindowGameHours = r.Double("customers.trust.lateWindowGameHours");
      d.TrustLateGain = r.Int("customers.trust.lateGain");
      d.TrustRefusedLoss = r.Int("customers.trust.refusedLoss");
      d.TrustMissedLoss = r.Int("customers.trust.missedLoss");
    }

    static void ReadPolice(Tuning.Reader r, PoliceDefs d)
    {
      d.StarsCap = r.Int("police.stars.capM1", 3);
      d.StarsMax = r.Int("police.stars.max", 5);
      if (d.StarsMax < 1 || d.StarsMax > 10) { r.Errors.Add("police.stars.max: 1-10 expected"); d.StarsMax = 5; }
      d.SightRangeM = r.Double("police.sight.rangeM");
      d.SightHalfAngleDeg = r.Double("police.sight.halfAngleDeg");
      d.SightNearRadiusM = r.Double("police.sight.nearRadiusM");
      d.StopSearchSec = r.Double("police.stop.searchSec");
      d.StopFleeDistanceM = r.Double("police.stop.fleeDistanceM");
      d.FindBase = r.Double("police.stop.findBase");
      d.FindPerSpecial = r.Double("police.stop.findPerSpecial");
      d.FindMax = r.Double("police.stop.findMax");
      d.LostSightSec = r.Double("police.escape.lostSightSec");
      d.HideSec = new double[d.StarsMax + 1];
      for (int s = 1; s <= d.StarsMax; s++)
      {
        string path = "police.escape.hideSec." + s.ToString(CultureInfo.InvariantCulture);
        d.HideSec[s] = s <= d.StarsCap ? r.Double(path) : r.Tuning.Double(path);
      }
      d.PikeBribeCost = r.Long("police.pikeBribe.cost");
    }
  }
}
