// M1-02 review (economy-designer, not the author): adversarial tests for the M1 economy rules against
// GAME_PLAN 5.2, 5.3, 6.1, 7.1, 7.2, 7.5 and the real products.json / tuning.json.
// Covers: every price table row, saturation over a long day and across time skips, laundering across
// midnight and 06:00, a many-day greedy loop that must stay bounded and linear (no money from nowhere),
// and the economy half of "no softlock when broke". See docs/studio/wave3/M1-02.md.
using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Snow.Sim.Tests.Economy
{
  static class Rv
  {
    public const string SC = "street_cut", BP = "beach_powder";
    public static readonly string[] Zones = { "sunrise_row", "fountain_square", "boardwalk", "depot_flats" };
    public static readonly string[] Machines = { "snowcap_v1", "snowcap_v2", "snowcap_v3" };
    static GameDefs _defs;
    public static GameDefs Defs => _defs ??= DefsLoader.Load(Snow.Sim.Tests.Core.TuningTests.ReadData);
    public static EconomyRules R() => EconomyRules.FromDefs(Defs);
    public static long At(int day, int hh, int mm = 0, int ss = 0) => GameClock.AbsoluteSeconds(day, hh * 60 + mm) + ss;
    public static Wallet Wallet(EconomyRules r, long dirty, long clean = 0, int limitsDay = 1) =>
      new Wallet(new WalletState { Dirty = dirty, Clean = clean, LimitsDay = limitsDay }, r);
    public static Inventory Bag(EconomyRules r) =>
      new Inventory(new InventoryState { PackCapacity = r.CarryPacks, LooseCanCapacity = r.CarryCans });
    public static Stash Motel() => new Stash(new StashState { Id = StashState.MotelId, Owned = true });
    /// <summary>Game seconds in <paramref name="realSeconds"/> real seconds at 900 s days.</summary>
    public static long Real(double realSeconds) => (long)Math.Round(realSeconds * 96);
  }

  // ---- 5.1 / 5.2: every price table row, from data -------------------------------------------------

  public class M1ReviewPriceTableTests
  {
    // GAME_PLAN 5.2 table, plus mix 5 (not in the table; worked from the formula, half away from zero).
    [TestCase(Rv.SC, 1, 29)] [TestCase(Rv.SC, 2, 47)] [TestCase(Rv.SC, 3, 66)]
    [TestCase(Rv.SC, 4, 85)] [TestCase(Rv.SC, 5, 104)] [TestCase(Rv.SC, 6, 122)]
    [TestCase(Rv.BP, 1, 48)] [TestCase(Rv.BP, 2, 86)] [TestCase(Rv.BP, 3, 124)]
    [TestCase(Rv.BP, 4, 162)] [TestCase(Rv.BP, 5, 200)] [TestCase(Rv.BP, 6, 238)]
    public void EveryRowAtFullSaturation(string product, int mix, long price)
    {
      var r = Rv.R();
      Assert.That(Prices.PackPrice(r, product, mix), Is.EqualTo(price));
      Assert.That(Prices.PackValue(r, new PackItem(product, mix)), Is.EqualTo(price));
    }

    [TestCase(1, 12)] [TestCase(2, 6)] [TestCase(3, 4)] [TestCase(4, 3)] [TestCase(6, 2)]
    public void PacksPerBagColumnMatchesWhatTheBenchMakes(int mix, int packs)
    {
      var r = Rv.R();
      foreach (string product in new[] { Rv.SC, Rv.BP })
      {
        var bag = Rv.Bag(r);
        bag.State.PackCapacity = 100; // count packs, not the carry limit
        var w = Rv.Wallet(r, 1000);
        Assert.That(Supply.TryBuyBag(w, bag, r, 12 * 60, product), Is.EqualTo(SupplyResult.Bought));
        var p = new PlayerState { PackMix = mix };
        var bench = new PackingStation(r);
        int made = 0;
        while (bench.PackOne(p, bag, w, Rv.Motel(), product).Outcome == PackOutcome.Packed) made++;
        Assert.That(made, Is.EqualTo(packs), product + " mix " + mix);
        Assert.That(w.Dirty, Is.EqualTo(1000 - Supply.BagCost(r, product)), "packing is free");
      }
    }

    [Test]
    public void BagCostsAndStartCashFromData()
    {
      var r = Rv.R();
      Assert.That(Supply.BagCost(r, Rv.SC), Is.EqualTo(130));
      Assert.That(Supply.BagCost(r, Rv.BP), Is.EqualTo(300));
      Assert.That(Supply.BagCost(r, "rock"), Is.EqualTo(-1), "M2 product is not for sale in M1");
      Assert.That(Supply.BagCost(r, "glacier"), Is.EqualTo(-1));
      Assert.That((r.StartDirty, r.StartClean), Is.EqualTo((200L, 0L)));
    }

    [TestCase(0)] [TestCase(-1)] [TestCase(7)] [TestCase(int.MaxValue)] [TestCase(int.MinValue)]
    public void OutOfRangeMixHasNoPrice(int mix)
    {
      var r = Rv.R();
      Assert.That(Prices.PackPrice(r, Rv.SC, mix), Is.EqualTo(0));
      Assert.That(Prices.PackPrice(r, Rv.BP, mix), Is.EqualTo(0));
    }

    [Test]
    public void DisabledAndUnknownProductsHaveNoPrice()
    {
      var r = Rv.R();
      foreach (string id in new[] { "rock", "fishscale", "glacier", "blue_peak", "STREET_CUT", "", null })
        Assert.That(Prices.PackPrice(r, id, 3), Is.EqualTo(0), id ?? "null");
    }

    // Floor 60% and the haggle cap 1.35 (customers.json) bracket every street price.
    [TestCase(Rv.SC, 1, 600_000, 10000, 21)]   // 10 + 18.7 × 0.6 = 21.22
    [TestCase(Rv.SC, 3, 600_000, 10000, 44)]   // 10 + 56.1 × 0.6 = 43.66
    [TestCase(Rv.BP, 6, 600_000, 10000, 147)]  // 10 + 228 × 0.6 = 146.8
    [TestCase(Rv.BP, 6, 1_000_000, 13500, 318)] // 10 + 228 × 1.35 = 317.8
    [TestCase(Rv.SC, 1, 600_000, 0, 10)]        // deal 0: base only, never below packBase
    public void SaturationFloorAndDealCapBracketThePrice(string product, int mix, int satPpm, int dealBp, long price)
    {
      Assert.That(Prices.PackPrice(Rv.R(), product, mix, satPpm, dealBp), Is.EqualTo(price));
    }

    [Test]
    public void PriceIsMonotoneInMixSaturationAndDeal()
    {
      var r = Rv.R();
      foreach (string product in new[] { Rv.SC, Rv.BP })
        for (int mix = 1; mix <= 6; mix++)
          for (int sat = 600_000; sat <= 1_000_000; sat += 10_000)
          {
            long p = Prices.PackPrice(r, product, mix, sat);
            Assert.That(p, Is.GreaterThanOrEqualTo(r.PriceBase));
            if (mix > 1) Assert.That(p, Is.GreaterThan(Prices.PackPrice(r, product, mix - 1, sat)));
            if (sat > 600_000) Assert.That(p, Is.GreaterThanOrEqualTo(Prices.PackPrice(r, product, mix, sat - 10_000)));
          }
    }

    /// <summary>Design check, not a bug: revenue per bag falls as mix rises (packBase is paid per pack), while
    /// profit per sale rises. Both are inside the 5.2 trade-off ("low mix = more, safer packs").</summary>
    [Test]
    public void RevenuePerBagFallsWithMixButProfitPerSaleRises()
    {
      var r = Rv.R();
      foreach (string product in new[] { Rv.SC, Rv.BP })
      {
        long bag = Supply.BagCost(r, product);
        long prevBag = long.MaxValue; double prevSale = 0;
        foreach (int mix in new[] { 1, 2, 3, 4, 6 })
        {
          int packs = 12 / mix;
          long perBag = packs * Prices.PackPrice(r, product, mix);
          double perSale = (perBag - bag) / (double)packs;
          Assert.That(perBag, Is.LessThan(prevBag), product + " mix " + mix);
          Assert.That(perSale, Is.GreaterThan(prevSale), product + " mix " + mix);
          Assert.That(perBag, Is.GreaterThan(bag), "every mix makes money at full price");
          prevBag = perBag; prevSale = perSale;
        }
      }
    }
  }

  // ---- 5.3: saturation over a long day and across time skips ----------------------------------------

  public class M1ReviewSaturationTests
  {
    static Saturation New(EconomyRules r) => new Saturation(new SaturationState(), r);

    [Test]
    public void HammeringOneZoneAllDayHitsTheFloorAndNeverGoesUnder()
    {
      var r = Rv.R();
      var sat = New(r);
      long t = Rv.At(1, 8);
      int min = int.MaxValue;
      for (int i = 0; i < 45; i++) // one sale every 20 real seconds for a whole 15-minute day
      {
        int before = sat.Ppm("boardwalk", Rv.SC, t);
        int after = sat.RecordSale("boardwalk", Rv.SC, t);
        Assert.That(after, Is.LessThanOrEqualTo(before));
        Assert.That(after, Is.GreaterThanOrEqualTo(600_000));
        min = Math.Min(min, after);
        t += Rv.Real(20);
      }
      Assert.That(min, Is.EqualTo(600_000));
      Assert.That(Saturation.IsValid(sat.State, r), Is.True);
      // 60% → 100% takes 20 real minutes = 32 game hours.
      long floorAt = t - Rv.Real(20);
      Assert.That(sat.Ppm("boardwalk", Rv.SC, floorAt + Rv.Real(60 * 10)), Is.EqualTo(800_000));
      Assert.That(sat.Ppm("boardwalk", Rv.SC, floorAt + Rv.Real(60 * 20) - 1), Is.LessThan(1_000_000));
      Assert.That(sat.Ppm("boardwalk", Rv.SC, floorAt + Rv.Real(60 * 20)), Is.EqualTo(1_000_000));
    }

    [Test]
    public void SteadySellingConvergesToTheDesignEquilibrium()
    {
      // One sale per 90 real s: x = 0.96 (x + 0.03) → price at sale = 0.75.
      var r = Rv.R();
      var sat = New(r);
      long t = Rv.At(1, 8);
      int priceAtSale = 0;
      for (int i = 0; i < 200; i++)
      {
        priceAtSale = sat.Ppm("depot_flats", Rv.BP, t);
        sat.RecordSale("depot_flats", Rv.BP, t);
        t += Rv.Real(90);
      }
      Assert.That(priceAtSale, Is.InRange(745_000, 755_000));
    }

    [Test]
    public void RotatingZonesOrProductsDoesNotStackDiscountsOrBonuses()
    {
      var r = Rv.R();
      var sat = New(r);
      long t = Rv.At(1, 9);
      for (int i = 0; i < 10; i++) sat.RecordSale("sunrise_row", Rv.SC, t);
      Assert.That(sat.Ppm("sunrise_row", Rv.BP, t), Is.EqualTo(1_000_000), "per product");
      foreach (string z in Rv.Zones)
        if (z != "sunrise_row") Assert.That(sat.Ppm(z, Rv.SC, t), Is.EqualTo(1_000_000), "per zone");
      Assert.That(sat.Ppm("sunrise_row", Rv.SC, t), Is.EqualTo(664_830)); // 0.96^10 = 664,833 before truncating each step
    }

    // Ruling on the clock: recovery runs on game time, so a skip recovers in proportion.
    [TestCase(20, 150_000)] // sleep at 20:00 → 08:00: 12 game hours = 7.5 real minutes
    [TestCase(22, 125_000)] // sleep at 22:00 → 08:00: 10 game hours = 6.25 real minutes
    public void SleepRecoversInProportionToTheSkippedGameTime(int sleepHour, int gained)
    {
      var r = Rv.R();
      var sat = New(r);
      long t = Rv.At(1, sleepHour) - Rv.Real(60 * 20);
      for (int i = 0; i < 30; i++) sat.RecordSale("fountain_square", Rv.SC, t);
      t = Rv.At(1, sleepHour);
      int atBed = sat.Ppm("fountain_square", Rv.SC, t);
      Assert.That(atBed, Is.EqualTo(1_000_000), "20 real minutes heals the floor fully");

      // Hit the floor right at bedtime, then skip to 08:00.
      for (int i = 0; i < 30; i++) sat.RecordSale("fountain_square", Rv.SC, t);
      Assert.That(sat.Ppm("fountain_square", Rv.SC, t), Is.EqualTo(600_000));
      Assert.That(sat.Ppm("fountain_square", Rv.SC, Rv.At(2, 8)), Is.EqualTo(600_000 + gained));
    }

    [Test]
    public void CaughtSkipRecoversAFixedSmallAmount()
    {
      var r = Rv.R();
      var sat = New(r);
      long t = Rv.At(1, 14);
      for (int i = 0; i < 30; i++) sat.RecordSale("boardwalk", Rv.BP, t);
      Assert.That(sat.Ppm("boardwalk", Rv.BP, t + 6 * GameClock.SecondsPerHour), Is.EqualTo(675_000)); // +6 h = 3.75 min
    }

    [Test]
    public void SaveLoadMidDayGivesTheSameNumbers()
    {
      var r = Rv.R();
      var a = New(r);
      long t = Rv.At(1, 10);
      for (int i = 0; i < 12; i++) { a.RecordSale(Rv.Zones[i % 4], i % 3 == 0 ? Rv.BP : Rv.SC, t); t += Rv.Real(17); }
      var copy = new SaturationState { Entries = new List<SatEntry>(a.State.Entries) };
      var b = New(r);
      b.State.Entries.AddRange(copy.Entries);
      for (long dt = 0; dt < Rv.Real(60 * 25); dt += 777)
        foreach (string z in Rv.Zones)
          foreach (string p in new[] { Rv.SC, Rv.BP })
            Assert.That(b.Ppm(z, p, t + dt), Is.EqualTo(a.Ppm(z, p, t + dt)));
      a.Prune(t + Rv.Real(60 * 25));
      Assert.That(a.State.Entries, Is.Empty, "everything back at full price is pruned");
    }

    [Test]
    public void ClockReadsEarlierThanTheStampNeverRecoverOrThrow()
    {
      var r = Rv.R();
      var sat = New(r);
      long t = Rv.At(3, 12);
      sat.RecordSale("boardwalk", Rv.SC, t);
      Assert.That(sat.Ppm("boardwalk", Rv.SC, t - 10_000), Is.EqualTo(960_000));
      Assert.That(sat.Ppm("boardwalk", Rv.SC, GameClock.MaxSeconds), Is.EqualTo(1_000_000));
    }

    [Test]
    public void SaveValidatorRejectsBelowFloorAboveFullAndUnsorted()
    {
      var r = Rv.R();
      var s = new SaturationState();
      s.Entries.Add(new SatEntry { ZoneId = "boardwalk", ProductId = Rv.SC, Ppm = 599_999, AtSec = 0 });
      Assert.That(Saturation.IsValid(s, r), Is.False);
      s.Entries[0] = new SatEntry { ZoneId = "boardwalk", ProductId = Rv.SC, Ppm = 1_000_001, AtSec = 0 };
      Assert.That(Saturation.IsValid(s, r), Is.False);
      s.Entries[0] = new SatEntry { ZoneId = "sunrise_row", ProductId = Rv.SC, Ppm = 700_000 };
      s.Entries.Add(new SatEntry { ZoneId = "boardwalk", ProductId = Rv.SC, Ppm = 700_000 });
      Assert.That(Saturation.IsValid(s, r), Is.False);
    }

    /// <summary>RF-1. A sale in a zone id that is not one of the four (typo, case, null, an area between
    /// zones) is never saturated: unlimited full-price selling there. The rules must not hand out full
    /// price for an unknown zone.</summary>
    [Test]
    [Ignore("M1-02 review RF-1: open. Builder removes this Ignore with the fix.")]
    public void UnknownZoneIsStillSaturated()
    {
      var r = Rv.R();
      var sat = New(r);
      long t = Rv.At(1, 12);
      foreach (string zone in new[] { "Boardwalk", "park_west", "motel_lot", null })
      {
        for (int i = 0; i < 20; i++) sat.RecordSale(zone, Rv.SC, t);
        Assert.That(sat.Ppm(zone, Rv.SC, t), Is.LessThan(1_000_000), zone ?? "null");
      }
    }
  }

  // ---- 7.1: laundering across midnight and 06:00 ----------------------------------------------------

  public class M1ReviewLaunderingTests
  {
    [Test]
    public void CapHoldsThroughMidnightAndResetsExactlyAtSix()
    {
      var r = Rv.R();
      var w = Rv.Wallet(r, 10_000);
      foreach (string m in Rv.Machines)
      {
        var res = w.LaunderAt(m, Rv.At(1, 22));
        Assert.That((res.Result, res.DirtyIn, res.CleanOut), Is.EqualTo((MoneyResult.Ok, 200L, 170L)));
      }
      Assert.That((w.Dirty, w.Clean), Is.EqualTo((9_400L, 510L)), "$600 in, $510 out per day");
      foreach (long t in new[] { Rv.At(1, 23, 59, 59), Rv.At(2, 0), Rv.At(2, 3), Rv.At(2, 5, 59, 59) })
        foreach (string m in Rv.Machines)
          Assert.That(w.LaunderAt(m, t).Result, Is.EqualTo(MoneyResult.CapReached), GameClockText(t));
      foreach (string m in Rv.Machines)
        Assert.That(w.LaunderAt(m, Rv.At(2, 6)).CleanOut, Is.EqualTo(170));
      Assert.That(w.Clean, Is.EqualTo(1_020));
    }

    [Test]
    public void SmallHoursLaunderingCountsForTheDayBefore()
    {
      var r = Rv.R();
      var w = Rv.Wallet(r, 10_000);
      Assert.That(w.LaunderAt("snowcap_v1", Rv.At(2, 3), 120).DirtyIn, Is.EqualTo(120)); // limits day 1
      Assert.That(w.LaunderAt("snowcap_v1", Rv.At(2, 5)).DirtyIn, Is.EqualTo(80));
      Assert.That(w.LaunderAt("snowcap_v1", Rv.At(2, 7)).DirtyIn, Is.EqualTo(200)); // limits day 2
      Assert.That(w.LaunderAt("snowcap_v1", Rv.At(3, 1)).Result, Is.EqualTo(MoneyResult.CapReached));
    }

    [TestCase(21, 0, 2, 8, 0)]  // sleep 21:00 → 08:00
    [TestCase(2, 4, 0, 11, 0)]  // pass out 04:00 → 11:00 (day 2)
    [TestCase(1, 23, 1, 5, 0)]  // caught 23:00 + 6 h → 05:00: same limits day, still capped
    public void TimeSkipsResetOnlyIfTheyCrossSix(int fromDay, int fromHour, int toDayOffset, int toHour, int dummy)
    {
      var r = Rv.R();
      var w = Rv.Wallet(r, 10_000);
      int day = fromDay > 2 ? 1 : fromDay; // tests read day 1 or 2
      long from = Rv.At(day, fromHour);
      long to = Rv.At(day + toDayOffset, toHour);
      Assert.That(w.LaunderAt("snowcap_v2", from).Ok, Is.True);
      bool crossesSix = r.LimitsDayAt(to) > r.LimitsDayAt(from);
      var after = w.LaunderAt("snowcap_v2", to);
      Assert.That(after.Ok, Is.EqualTo(crossesSix));
      Assert.That(after.Result, Is.EqualTo(crossesSix ? MoneyResult.Ok : MoneyResult.CapReached));
    }

    [Test]
    public void AnOlderTimestampNeverResetsTheCap()
    {
      var r = Rv.R();
      var w = Rv.Wallet(r, 10_000);
      w.LaunderAt("snowcap_v3", Rv.At(5, 12));
      Assert.That(w.State.LimitsDay, Is.EqualTo(5));
      Assert.That(w.LaunderAt("snowcap_v3", Rv.At(4, 12)).Result, Is.EqualTo(MoneyResult.CapReached));
      Assert.That(w.State.LimitsDay, Is.EqualTo(5));
    }

    [Test]
    public void SplittingDepositsNeverBeatsOneDeposit()
    {
      var r = Rv.R();
      for (int chunk = 2; chunk <= 200; chunk++)
      {
        var w = Rv.Wallet(r, 200);
        long t = Rv.At(1, 12);
        while (w.Dirty >= 2 && w.LaunderRoom("snowcap_v1") >= 2)
          Assert.That(w.LaunderAt("snowcap_v1", t, chunk).Ok, Is.True);
        Assert.That(w.Clean, Is.LessThanOrEqualTo(170), "chunk " + chunk);
        Assert.That(w.Dirty + w.LaunderedToday("snowcap_v1"), Is.EqualTo(200), "dirty in is counted exactly");
      }
    }

    [Test]
    public void TwoDollarMinimumAndEdgeAmounts()
    {
      var r = Rv.R();
      long t = Rv.At(1, 12);
      Assert.That(Rv.Wallet(r, 1).LaunderAt("snowcap_v1", t).Result, Is.EqualTo(MoneyResult.BelowMinimum));
      Assert.That(Rv.Wallet(r, 0).LaunderAt("snowcap_v1", t).Result, Is.EqualTo(MoneyResult.NoDirtyCash));
      Assert.That(Rv.Wallet(r, 100).LaunderAt("snowcap_v1", t, 1).Result, Is.EqualTo(MoneyResult.BelowMinimum));
      Assert.That(Rv.Wallet(r, 100).LaunderAt("snowcap_v1", t, 0).Result, Is.EqualTo(MoneyResult.InvalidAmount));
      Assert.That(Rv.Wallet(r, 100).LaunderAt("snowcap_v1", t, -5).Result, Is.EqualTo(MoneyResult.InvalidAmount));
      Assert.That(Rv.Wallet(r, 100).LaunderAt("v1", t).Result, Is.EqualTo(MoneyResult.UnknownMachine), "legacy ids are gone");
      var two = Rv.Wallet(r, 2).LaunderAt("snowcap_v1", t);
      Assert.That((two.DirtyIn, two.CleanOut), Is.EqualTo((2L, 1L)), "floor(1.7)");
      // Last $1 of room is refused as below minimum; the money stays put.
      var w = Rv.Wallet(r, 500);
      w.LaunderAt("snowcap_v1", t, 199);
      var last = w.LaunderAt("snowcap_v1", t);
      Assert.That(last.Result, Is.EqualTo(MoneyResult.BelowMinimum));
      Assert.That(w.Dirty, Is.EqualTo(301));
    }

    static string GameClockText(long t) => "t=" + t;
  }

  // ---- 7.1, 7.2, 5.2: dirty-only street buys, carry limits, bags per product ------------------------

  public class M1ReviewWalletAndCarryTests
  {
    [Test]
    public void StreetBuysNeverTouchCleanEvenWhenCleanCouldCoverIt()
    {
      var r = Rv.R();
      var w = Rv.Wallet(r, 129, 10_000);
      var bag = Rv.Bag(r);
      Assert.That(Supply.TryBuyBag(w, bag, r, 12 * 60, Rv.SC), Is.EqualTo(SupplyResult.Insufficient));
      Assert.That(w.TrySpend(130), Is.EqualTo(MoneyResult.Insufficient));
      Assert.That((w.Dirty, w.Clean, bag.LooseCans), Is.EqualTo((129L, 10_000L, 0)));
      Assert.That(w.TrySpend(150, cleanOnly: true), Is.EqualTo(MoneyResult.Ok), "Pike's fee is clean-only");
      Assert.That((w.Dirty, w.Clean), Is.EqualTo((129L, 9_850L)));
    }

    [TestCase(0)] [TestCase(-1)] [TestCase(long.MinValue)]
    public void BadAmountsChangeNothing(long amount)
    {
      var r = Rv.R();
      var w = Rv.Wallet(r, 100, 100);
      Assert.That(w.TrySpend(amount), Is.EqualTo(MoneyResult.InvalidAmount));
      Assert.That(w.TrySpend(amount, cleanOnly: true), Is.EqualTo(MoneyResult.InvalidAmount));
      Assert.That(w.Earn(amount), Is.EqualTo(MoneyResult.InvalidAmount));
      Assert.That((w.Dirty, w.Clean), Is.EqualTo((100L, 100L)));
    }

    [Test]
    public void EarnRefusesOverflow()
    {
      var w = Rv.Wallet(Rv.R(), long.MaxValue - 5);
      Assert.That(w.Earn(6), Is.EqualTo(MoneyResult.Overflow));
      Assert.That(w.Dirty, Is.EqualTo(long.MaxValue - 5));
    }

    [Test]
    public void CarryLimitsTwoBagsOfCansAndSixPacksExtraPacksGoToTheStash()
    {
      var r = Rv.R();
      var w = Rv.Wallet(r, 2_000);
      var bag = Rv.Bag(r);
      var stash = Rv.Motel();
      Assert.That(Supply.TryBuyBag(w, bag, r, 600, Rv.SC), Is.EqualTo(SupplyResult.Bought));
      Assert.That(Supply.TryBuyBag(w, bag, r, 600, Rv.BP), Is.EqualTo(SupplyResult.Bought));
      Assert.That(Supply.TryBuyBag(w, bag, r, 600, Rv.SC), Is.EqualTo(SupplyResult.BagFull));
      Assert.That(w.Dirty, Is.EqualTo(2_000 - 130 - 300), "a refused bag costs nothing");
      var p = new PlayerState { PackMix = 1 };
      var bench = new PackingStation(r);
      int toStash = 0;
      for (int i = 0; i < 12; i++) if (bench.PackOne(p, bag, w, stash, Rv.SC).ToStash) toStash++;
      Assert.That(bag.PackCount, Is.EqualTo(6));
      Assert.That((toStash, stash.PackCount), Is.EqualTo((6, 6)));
      Assert.That(bag.LooseCansOf(Rv.BP), Is.EqualTo(12));
    }

    [Test]
    public void APackIsOneProductOnly()
    {
      var r = Rv.R();
      var w = Rv.Wallet(r, 0);
      var bag = Rv.Bag(r);
      bag.TryAddCans(Rv.SC, 2);
      bag.TryAddCans(Rv.BP, 1);
      var bench = new PackingStation(r);
      var p = new PlayerState { PackMix = 3 };
      Assert.That(bench.PackOne(p, bag, w, Rv.Motel(), Rv.SC).Outcome, Is.EqualTo(PackOutcome.NotEnoughCans));
      Assert.That(bench.PackOne(p, bag, w, Rv.Motel(), Rv.BP).Outcome, Is.EqualTo(PackOutcome.NotEnoughCans));
      Assert.That(bag.LooseCans, Is.EqualTo(3), "a failed pack takes nothing");
    }

    // GAME_PLAN 6.1 / 7.5: 10% (pass out) and 30% (caught, busted) of dirty, never leaving under $50,
    // never raising it (M1-01 A8).
    [TestCase(3000, 0, 0)] [TestCase(3000, 40, 40)] [TestCase(3000, 50, 50)] [TestCase(3000, 55, 50)]
    [TestCase(3000, 60, 50)] [TestCase(3000, 100, 70)] [TestCase(3000, 1000, 700)]
    [TestCase(1000, 55, 50)] [TestCase(1000, 51, 50)] [TestCase(1000, 1000, 900)] [TestCase(1000, 509, 459)]
    public void CashLossKeepsTheFiftyDollarFloor(int bp, long dirty, long left)
    {
      var w = Rv.Wallet(Rv.R(), dirty, 777);
      long lost = w.LoseDirtyShare(bp, 50);
      Assert.That(w.Dirty, Is.EqualTo(left));
      Assert.That(lost, Is.EqualTo(dirty - left));
      Assert.That(w.Clean, Is.EqualTo(777), "clean is never touched");
    }
  }

  // ---- No money from nowhere: a long greedy run -----------------------------------------------------

  public class M1ReviewLoopTests
  {
    /// <summary>
    /// Greedy player for many days: buys bags with dirty only, packs at a fixed mix, sells every pack at the
    /// best street deal (1.35×) in the least saturated zone, at a generous fixed customer rate, launders the
    /// full $600 a day. Checks, every day: exact money accounting (dirty and clean change only by sales, bags,
    /// laundering), dirty-only spending, the $510 clean cap, a per-day ceiling, and linear (not compounding)
    /// growth. Customer rate, not capital, is the only throttle once the first bags are bought.
    /// </summary>
    [TestCase(Rv.SC, 1)] [TestCase(Rv.SC, 3)] [TestCase(Rv.SC, 6)]
    [TestCase(Rv.BP, 1)] [TestCase(Rv.BP, 3)] [TestCase(Rv.BP, 6)]
    public void GreedyBuyPackSellLaunderStaysBoundedAndLinear(string product, int mix)
    {
      const int Days = 120;
      const int SalesPerDay = 40;          // one buyer every ~13 real s over 08:00-22:00: generous
      const int DealBp = 13500;            // best haggle every time
      var r = Rv.R();
      long bagCost = Supply.BagCost(r, product);
      // Beach Powder unlocks after Street Cut earnings, so start with one bag of cash at least.
      var w = Rv.Wallet(r, Math.Max(r.StartDirty, bagCost));
      var bag = Rv.Bag(r);
      var stash = Rv.Motel();
      var sat = new Saturation(new SaturationState(), r);
      var bench = new PackingStation(r);
      var player = new PlayerState { PackMix = mix };
      long ceilingPerSale = Prices.PackPrice(r, product, mix, EconomyRules.FullPpm, DealBp);
      var worth = new long[Days + 1];
      worth[0] = w.Total;

      for (int day = 1; day <= Days; day++)
      {
        long dirty0 = w.Dirty, clean0 = w.Clean, sales = 0, bags = 0, dirtyIn = 0, cleanOut = 0;
        long open = Rv.At(day, 8), close = Rv.At(day, 22);
        long step = (close - open) / SalesPerDay;
        for (int s = 0; s < SalesPerDay; s++)
        {
          long t = open + s * step;
          if (bag.PackCount == 0)
          {
            // restock: stash packs, else buy and pack (only at the motel, which this model treats as instant)
            stash.TakeInto(bag);
            while (bag.PackCount == 0)
            {
              if (bag.LooseCansOf(product) < mix)
              {
                long cleanBefore = w.Clean;
                var bought = Supply.TryBuyBag(w, bag, r, (int)((t / 60) % 1440), product);
                Assert.That(w.Clean, Is.EqualTo(cleanBefore), "bags never take clean");
                if (bought != SupplyResult.Bought) break;
                bags += bagCost;
              }
              while (bench.PackOne(player, bag, w, stash, product).Outcome == PackOutcome.Packed) { }
              stash.TakeInto(bag);
            }
            if (bag.PackCount == 0) continue; // broke: Story's mercy front would step in here
          }
          var taken = new List<PackItem>();
          Assert.That(bag.TryTake(null, 1, taken), Is.True);
          string zone = Rv.Zones[0];
          foreach (string z in Rv.Zones) if (sat.Ppm(z, product, t) > sat.Ppm(zone, product, t)) zone = z;
          long price = Prices.PackPrice(r, taken[0].ProductId, taken[0].Mix, sat.Ppm(zone, product, t), DealBp);
          sat.RecordSale(zone, product, t);
          Assert.That(price, Is.InRange(r.PriceBase, ceilingPerSale));
          Assert.That(w.Earn(price), Is.EqualTo(MoneyResult.Ok));
          sales += price;
        }
        // Launder what can go in, keeping two bags' worth of dirty for tomorrow.
        long keep = 2 * bagCost;
        foreach (string m in Rv.Machines)
        {
          long room = w.Dirty - keep;
          if (room < r.LaunderMinDirty) break;
          var res = w.LaunderAt(m, Rv.At(day, 23), room);
          if (!res.Ok) continue;
          dirtyIn += res.DirtyIn; cleanOut += res.CleanOut;
        }
        Assert.That(w.Dirty - dirty0, Is.EqualTo(sales - bags - dirtyIn), "day " + day + " dirty accounting");
        Assert.That(w.Clean - clean0, Is.EqualTo(cleanOut), "day " + day + " clean accounting");
        Assert.That(cleanOut, Is.LessThanOrEqualTo(510));
        Assert.That(dirtyIn, Is.LessThanOrEqualTo(600));
        Assert.That(cleanOut, Is.LessThanOrEqualTo(dirtyIn * 85 / 100));
        Assert.That(sales, Is.LessThanOrEqualTo(SalesPerDay * ceilingPerSale), "per-day sales ceiling");
        Assert.That(w.Dirty, Is.GreaterThanOrEqualTo(0));
        worth[day] = w.Total + Wholesale(bag, stash, r);
      }

      // Bounded: never more than the per-day ceiling × days.
      long ceiling = worth[0] + (long)Days * SalesPerDay * ceilingPerSale;
      Assert.That(worth[Days], Is.LessThanOrEqualTo(ceiling));
      Assert.That(worth[Days], Is.GreaterThan(worth[0]), "greedy play makes money");
      // Linear, not compounding: late days earn about what middle days earn.
      double mid = (worth[60] - worth[20]) / 40.0, late = (worth[120] - worth[80]) / 40.0;
      Assert.That(late / mid, Is.InRange(0.9, 1.1), "growth must not compound");
      TestContext.Progress.WriteLine(product + " mix " + mix + ": $" + (long)late + "/day steady, day 120 worth $" + worth[Days]);
    }

    static long Wholesale(Inventory bag, Stash stash, EconomyRules r)
    {
      long cans = 0;
      foreach (var s in bag.State.Packs) cans += (long)s.Count * s.Mix;
      foreach (var c in bag.State.LooseCans) cans += c.Count;
      foreach (var s in stash.State.Packs) cans += (long)s.Count * s.Mix;
      foreach (var c in stash.State.LooseCans) cans += c.Count;
      return cans * r.BagCost / Math.Max(1, r.CansPerBag);
    }

    [Test]
    public void CleanMoneyCannotBuyProductSoLaunderingIsAOneWayValve()
    {
      var r = Rv.R();
      var w = Rv.Wallet(r, 600);
      foreach (string m in Rv.Machines) w.LaunderAt(m, Rv.At(1, 12));
      Assert.That((w.Dirty, w.Clean), Is.EqualTo((0L, 510L)));
      Assert.That(Supply.TryBuyBag(w, Rv.Bag(r), r, 720, Rv.SC), Is.EqualTo(SupplyResult.Insufficient));
      Assert.That(w.Clean, Is.EqualTo(510));
    }

    [Test]
    public void RandomWalletOperationsNeverGoNegativeOrCreateMoney()
    {
      var r = Rv.R();
      var rng = SimRandom.Create(0xC0FFEEUL, "m102_review");
      var w = Rv.Wallet(r, 200);
      long earned = 0, spent = 0, lost = 0, dirtyIn = 0, cleanOut = 0, cleanSpent = 0;
      for (int i = 0; i < 20_000; i++)
      {
        long amt = rng.Range(-50, 700);
        long t = Rv.At(1 + i / 200, 6) + (i % 200) * 400;
        switch (rng.Range(0, 6))
        {
          case 0: if (w.Earn(amt) == MoneyResult.Ok) earned += amt; break;
          case 1: if (w.TrySpend(amt) == MoneyResult.Ok) spent += amt; break;
          case 2: if (w.TrySpend(amt, true) == MoneyResult.Ok) cleanSpent += amt; break;
          case 3: lost += w.LoseDirtyShare(rng.Range(0, 3001), 50); break;
          case 4:
            var res = w.LaunderAt(Rv.Machines[rng.Range(0, 3)], t, amt);
            dirtyIn += res.DirtyIn; cleanOut += res.CleanOut; break;
          default: if (w.Earn(1) == MoneyResult.Ok) earned += 1; break;
        }
        Assert.That(w.Dirty, Is.GreaterThanOrEqualTo(0));
        Assert.That(w.Clean, Is.GreaterThanOrEqualTo(0));
        Assert.That(Wallet.IsValid(w.State), Is.True);
      }
      Assert.That(w.Dirty, Is.EqualTo(200 + earned - spent - lost - dirtyIn));
      Assert.That(w.Clean, Is.EqualTo(cleanOut - cleanSpent));
    }
  }

  // ---- No softlock when broke (economy half; the mercy front itself is Sim/Story) -------------------

  public class M1ReviewBrokeTests
  {
    [TestCase(1)] [TestCase(2)] [TestCase(5)] [TestCase(7)] [TestCase(11)]
    public void LeftoverCansCanAlwaysBePackedWithNoMoney(int cans)
    {
      var r = Rv.R();
      var w = Rv.Wallet(r, 0);
      var bag = Rv.Bag(r);
      bag.TryAddCans(Rv.SC, cans);
      var bench = new PackingStation(r);
      var p = new PlayerState { PackMix = 6 };
      int packed = 0, guard = 0;
      while (bag.LooseCans > 0 && guard++ < 50)
      {
        var res = bench.PackOne(p, bag, w, Rv.Motel(), Rv.SC);
        if (res.Outcome == PackOutcome.NotEnoughCans) { bench.MixDown(p, atBench: true); continue; }
        Assert.That(res.Outcome, Is.EqualTo(PackOutcome.Packed));
        packed += res.Mix;
      }
      Assert.That(packed, Is.EqualTo(cans), "every leftover can ends up in a sellable pack");
      Assert.That(bag.LooseCans, Is.EqualTo(0));
    }

    [Test]
    public void EverySellablePackIsWorthAtLeastThePackBase()
    {
      var r = Rv.R();
      foreach (var p in r.Products)
        for (int mix = r.MixMin; mix <= r.MixMax; mix++)
          Assert.That(Prices.PackPrice(r, p.Id, mix, r.SatFloorPpm, 1), Is.GreaterThanOrEqualTo(r.PriceBase));
    }

    [Test]
    public void BrokeWithNoProductOnlyStoryCanRestartYou()
    {
      // Dirty under the cheapest bag, any amount of clean, nothing held: the economy has no path back,
      // so dex.json mercyFront (netWorthCountsClean false, < $130) must fire. Pinned so a data change that
      // raises the cheapest bag above the mercy line, or lets clean count, fails here.
      var r = Rv.R();
      long cheapest = long.MaxValue;
      foreach (var p in r.Products) if (p.CanBuyBag) cheapest = Math.Min(cheapest, p.BagCost);
      Assert.That(cheapest, Is.EqualTo(130));
      var mercy = Rv.Defs.Data.Double("dex.mercyFront.netWorthBelow", -1);
      if (mercy < 0) Assert.Ignore("dex.mercyFront not exposed through Tuning; checked by hand in M1-02.md");
      Assert.That((long)mercy, Is.GreaterThanOrEqualTo(cheapest), "anyone who can't buy the cheapest bag gets a front");
      var w = Rv.Wallet(r, cheapest - 1, 100_000);
      Assert.That(Supply.TryBuyBag(w, Rv.Bag(r), r, 720, Rv.SC), Is.EqualTo(SupplyResult.Insufficient));
    }
  }
}
