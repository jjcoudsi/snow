// M1-02: M1 economy rules (GAME_PLAN 5.2, 5.3, 7.1, 7.2) from the real data files, LegacyRules = false.
using System.Collections.Generic;
using NUnit.Framework;

namespace Snow.Sim.Tests.Economy
{
  static class M1
  {
    public const string SC = "street_cut", BP = "beach_powder";
    public static GameDefs Defs => DefsLoader.Load(Snow.Sim.Tests.Core.TuningTests.ReadData);
    public static EconomyRules R() => EconomyRules.FromDefs(Defs);
    public static Wallet Wallet(long dirty, long clean = 0, EconomyRules r = null) =>
      new Wallet(new WalletState { Dirty = dirty, Clean = clean, LimitsDay = 1 }, r ?? R());
    public static Inventory Bag(EconomyRules r) =>
      new Inventory(new InventoryState { PackCapacity = r.CarryPacks, LooseCanCapacity = r.CarryCans });
    public static Stash Motel() => new Stash(new StashState { Id = StashState.MotelId, Owned = true });
  }

  public class M1RulesTests
  {
    [Test]
    public void DataLoadsCleanAndRulesAreM1()
    {
      Assert.That(M1.Defs.Errors, Is.Empty);
      var r = M1.R();
      Assert.That(r.LegacyRules, Is.False);
      Assert.That((r.MixMin, r.MixMax, r.MixDefault), Is.EqualTo((1, 6, 3)));
      Assert.That(r.PackCost, Is.EqualTo(0));
      Assert.That(r.PackSeconds, Is.EqualTo(1.3));
      Assert.That((r.CarryPacks, r.CarryCans), Is.EqualTo((6, 24)));
      Assert.That((r.StartDirty, r.StartClean), Is.EqualTo((200L, 0L)));
      Assert.That(r.MixKeysBenchOnly, Is.True);
      Assert.That(r.HasGarage, Is.False);
      Assert.That(r.ProductId, Is.EqualTo(M1.SC));
      Assert.That(r.Products.ConvertAll(p => p.Id), Is.EqualTo(new[] { M1.SC, M1.BP }));
    }

    [Test]
    public void LaunderingNumbersFromData()
    {
      var r = M1.R();
      Assert.That(r.LaunderRateBp, Is.EqualTo(8500));
      Assert.That(r.LaunderCapPerMachinePerDay, Is.EqualTo(200));
      Assert.That(r.LaunderMinDirty, Is.EqualTo(2));
      Assert.That(r.LaunderMachines, Is.EqualTo(new[] { "snowcap_v1", "snowcap_v2", "snowcap_v3" }));
      Assert.That(r.LimitsResetMinute, Is.EqualTo(6 * 60));
    }

    [Test]
    public void SaturationNumbersFromData()
    {
      var r = M1.R();
      Assert.That(r.SaturationEnabled, Is.True);
      Assert.That((r.SatPerSalePpm, r.SatRecoverPpmPerRealMinute, r.SatFloorPpm), Is.EqualTo((960_000, 20_000, 600_000)));
      Assert.That(r.SaturationZones, Is.EqualTo(new[] { "sunrise_row", "fountain_square", "boardwalk", "depot_flats" }));
      Assert.That(r.GameSecondsPerRealMinute, Is.EqualTo(5760));
    }

    [Test]
    public void LegacyStaysReachableAndUnchanged()
    {
      var r = EconomyRules.Legacy();
      Assert.That(r.LegacyRules, Is.True);
      Assert.That(r.MixMin, Is.EqualTo(0));
      Assert.That(r.PackCost, Is.EqualTo(3));
      Assert.That(r.SaturationEnabled, Is.False);
      Assert.That(Prices.PackValue(r, 3), Is.EqualTo(136));
      Assert.That(Prices.PackPrice(r, "anything", 3, 600_000, 5000), Is.EqualTo(136));
    }
  }

  public class M1PriceTests
  {
    // GAME_PLAN 5.2 reference table (Sat 1.0, Deal 1.0).
    [TestCase(1, 29, 48)]
    [TestCase(2, 47, 86)]
    [TestCase(3, 66, 124)]
    [TestCase(4, 85, 162)]
    [TestCase(6, 122, 238)]
    public void PackPriceMatchesTheTable(int mix, long streetCut, long beachPowder)
    {
      var r = M1.R();
      Assert.That(Prices.PackPrice(r, M1.SC, mix), Is.EqualTo(streetCut));
      Assert.That(Prices.PackPrice(r, M1.BP, mix), Is.EqualTo(beachPowder));
    }

    [Test]
    public void MixFivePricesAndDefaultProductValue()
    {
      var r = M1.R();
      Assert.That(Prices.PackPrice(r, M1.SC, 5), Is.EqualTo(104)); // 10 + 93.5 → 103.5 rounds half away
      Assert.That(Prices.PackPrice(r, M1.BP, 5), Is.EqualTo(200));
      Assert.That(Prices.PackValue(r, 3), Is.EqualTo(66));
      Assert.That(Prices.PackValue(r, new PackItem(M1.BP, 3)), Is.EqualTo(124));
    }

    [Test]
    public void SaturationAndDealScaleTheVariablePartOnly()
    {
      var r = M1.R();
      Assert.That(Prices.PackPrice(r, M1.BP, 3, satPpm: 600_000), Is.EqualTo(10 + 68)); // 114 × 0.6 = 68.4
      Assert.That(Prices.PackPrice(r, M1.BP, 3, dealBp: 5000), Is.EqualTo(10 + 57));
      Assert.That(Prices.PackPrice(r, M1.BP, 3, satPpm: 0, dealBp: 0), Is.EqualTo(10));
      Assert.That(Prices.PackPrice(r, M1.BP, 3, satPpm: -5, dealBp: -5), Is.EqualTo(10));
    }

    [Test]
    public void MixZeroAndUnknownProductHaveNoPrice()
    {
      var r = M1.R();
      Assert.That(Prices.PackPrice(r, M1.SC, 0), Is.EqualTo(0));
      Assert.That(Prices.PackPrice(r, M1.SC, 7), Is.EqualTo(0));
      Assert.That(Prices.PackPrice(r, "rock", 3), Is.EqualTo(0)); // disabled in M1
      Assert.That(Prices.PackPrice(r, null, 3), Is.EqualTo(0));
    }

    [Test]
    public void BagCostsFromData()
    {
      var r = M1.R();
      Assert.That(Supply.BagCost(r, M1.SC), Is.EqualTo(130));
      Assert.That(Supply.BagCost(r, M1.BP), Is.EqualTo(300));
      Assert.That(Supply.BagCost(r, "fishscale"), Is.EqualTo(-1));
      Assert.That(Supply.BagCost(EconomyRules.Legacy()), Is.EqualTo(180));
    }

    [Test]
    public void DeliveryPaysEachPacksOwnProductPrice()
    {
      var r = M1.R();
      var bag = M1.Bag(r);
      bag.TryAdd(new PackItem(M1.SC, 3));
      bag.TryAdd(new PackItem(M1.BP, 3));
      Assert.That(bag.TryDeliver(r, 2, 1), Is.EqualTo(66 + 124));
    }
  }

  public class M1WalletTests
  {
    [Test]
    public void StreetSpendingTakesDirtyOnlyAndNeverTouchesClean()
    {
      var w = M1.Wallet(100, 500);
      Assert.That(w.TrySpend(130), Is.EqualTo(MoneyResult.Insufficient));
      Assert.That((w.Dirty, w.Clean), Is.EqualTo((100L, 500L)));
      Assert.That(w.CanAfford(130), Is.False);
      Assert.That(w.TrySpend(100), Is.EqualTo(MoneyResult.Ok));
      Assert.That((w.Dirty, w.Clean), Is.EqualTo((0L, 500L)));
      Assert.That(w.TrySpend(150, cleanOnly: true), Is.EqualTo(MoneyResult.Ok));
      Assert.That((w.Dirty, w.Clean), Is.EqualTo((0L, 350L)));
    }

    [Test]
    public void LaunderCapCountsDirtyIn()
    {
      var w = M1.Wallet(1000);
      LaunderResult r = w.Launder("snowcap_v1", 1);
      Assert.That((r.DirtyIn, r.CleanOut), Is.EqualTo((200L, 170L)));
      Assert.That(w.Launder("snowcap_v1", 1).Result, Is.EqualTo(MoneyResult.CapReached));
      long clean = 170 + w.Launder("snowcap_v2", 1).CleanOut + w.Launder("snowcap_v3", 1).CleanOut;
      Assert.That(clean, Is.EqualTo(510));
      Assert.That(w.Dirty, Is.EqualTo(400));
      Assert.That(w.Launder("v1", 1).Result, Is.EqualTo(MoneyResult.UnknownMachine));
    }

    [Test]
    public void LaunderRefusesBelowTwoDollars()
    {
      var w = M1.Wallet(1);
      Assert.That(w.Launder("snowcap_v1", 1).Result, Is.EqualTo(MoneyResult.BelowMinimum));
      Assert.That(w.Dirty, Is.EqualTo(1));
      var w2 = M1.Wallet(1000);
      w2.Launder("snowcap_v1", 1, 199);
      Assert.That(w2.Launder("snowcap_v1", 1).Result, Is.EqualTo(MoneyResult.BelowMinimum)); // $1 room left
      Assert.That(M1.Wallet(3).Launder("snowcap_v1", 1).CleanOut, Is.EqualTo(2)); // floor(3 × 0.85)
    }

    [Test]
    public void LimitsRollOverAtSixInTheMorning()
    {
      var r = M1.R();
      long S(int day, int h) => (day - 1) * GameClock.SecondsPerDay + h * GameClock.SecondsPerHour;
      Assert.That(r.LimitsDayAt(S(1, 8)), Is.EqualTo(1));
      Assert.That(r.LimitsDayAt(S(2, 5)), Is.EqualTo(1));
      Assert.That(r.LimitsDayAt(S(2, 6)), Is.EqualTo(2));
      Assert.That(r.LimitsDayAt(S(1, 0)), Is.EqualTo(0));
      Assert.That(EconomyRules.Legacy().LimitsDayAt(S(2, 5)), Is.EqualTo(2));

      var w = M1.Wallet(2000, 0, r);
      Assert.That(w.LaunderAt("snowcap_v1", S(1, 23)).DirtyIn, Is.EqualTo(200));
      Assert.That(w.LaunderAt("snowcap_v1", S(2, 3)).Result, Is.EqualTo(MoneyResult.CapReached)); // same limits day
      Assert.That(w.LaunderAt("snowcap_v1", S(2, 6)).DirtyIn, Is.EqualTo(200));
    }

    [Test]
    public void LossKeepsTheCashFloor()
    {
      var w = M1.Wallet(60);
      Assert.That(w.LoseDirtyShare(3000, 50), Is.EqualTo(10)); // 30% would be 18; floor $50
      Assert.That(w.Dirty, Is.EqualTo(50));
      Assert.That(w.LoseDirtyShare(3000, 50), Is.EqualTo(0));
      var poor = M1.Wallet(30);
      Assert.That(poor.LoseDirtyShare(3000, 50), Is.EqualTo(0));
      var rich = M1.Wallet(1000);
      Assert.That(rich.LoseDirtyShare(3000, 50), Is.EqualTo(300));
    }
  }

  public class M1PackingTests
  {
    static (PackingStation st, PlayerState p, Inventory bag, Wallet w, Stash stash, EconomyRules r) Setup(int mix, long dirty = 0)
    {
      var r = M1.R();
      return (new PackingStation(r), new PlayerState { PackMix = mix }, M1.Bag(r), M1.Wallet(dirty, 0, r), M1.Motel(), r);
    }

    [Test]
    public void PackingIsFree()
    {
      var (st, p, bag, w, stash, _) = Setup(3, dirty: 0);
      bag.TryAddCans(M1.SC, 12);
      PackResult res = st.PackOne(p, bag, w, stash);
      Assert.That(res.Outcome, Is.EqualTo(PackOutcome.Packed));
      Assert.That(w.Dirty, Is.EqualTo(0));
      Assert.That(bag.LooseCans, Is.EqualTo(9));
    }

    [Test]
    public void MixZeroIsImpossible()
    {
      var (st, p, bag, w, stash, r) = Setup(0);
      Assert.That(r.ClampMix(0), Is.EqualTo(1));
      Assert.That(st.MixDown(p), Is.EqualTo(1));
      Assert.That(st.MixDown(p), Is.EqualTo(1));
      p.PackMix = 0; // a bad save
      PackResult res = st.PackOne(p, bag, w, stash);
      Assert.That(res.Mix, Is.EqualTo(1));
      Assert.That(res.Outcome, Is.EqualTo(PackOutcome.NotEnoughCans)); // no cans: no soda-only pack either
      Assert.That(bag.PackCount, Is.EqualTo(0));
      Assert.That(r.IsValidPack(new PackItem(M1.SC, 0)), Is.False);
    }

    [Test]
    public void MixKeysOnlyAtTheBench()
    {
      var (st, p, _, _, _, _) = Setup(3);
      Assert.That(st.MixUp(p, atBench: false), Is.EqualTo(3));
      Assert.That(st.MixUp(p, atBench: true), Is.EqualTo(4));
      for (int i = 0; i < 5; i++) st.MixUp(p);
      Assert.That(p.PackMix, Is.EqualTo(6));
    }

    [Test]
    public void PacksTheChosenProductFromItsOwnCans()
    {
      var (st, p, bag, w, stash, _) = Setup(3);
      bag.TryAddCans(M1.SC, 12);
      stash.State.LooseCans.Add(new CanStack { ProductId = M1.BP, Count = 2 });
      Assert.That(st.PackOne(p, bag, w, stash, M1.BP).Outcome, Is.EqualTo(PackOutcome.NotEnoughCans));
      stash.State.LooseCans.Clear();
      stash.State.LooseCans.Add(new CanStack { ProductId = M1.BP, Count = 3 });
      PackResult res = st.PackOne(p, bag, w, stash, M1.BP);
      Assert.That(res.Outcome, Is.EqualTo(PackOutcome.Packed));
      Assert.That(bag.Items, Is.EqualTo(new[] { new PackItem(M1.BP, 3) }));
      Assert.That(bag.LooseCansOf(M1.SC), Is.EqualTo(12));
      Assert.That(st.PackOne(p, bag, w, stash, "rock").Outcome, Is.EqualTo(PackOutcome.Invalid));
    }

    [Test]
    public void OneBagAtMixThreeIsFourPacks()
    {
      var (st, p, bag, w, stash, r) = Setup(3, dirty: 130);
      Assert.That(Supply.TryBuyBag(w, bag, r, 600, M1.SC), Is.EqualTo(SupplyResult.Bought));
      Assert.That(w.Dirty, Is.EqualTo(0));
      int packed = 0;
      for (int i = 0; i < 26 * 6; i++)
        if (st.Tick(0.05, true, p, bag, w, stash).Outcome == PackOutcome.Packed) packed++;
      Assert.That(packed, Is.EqualTo(4));
      Assert.That(bag.LooseCans, Is.EqualTo(0));
      Assert.That(bag.TryDeliver(r, 4, 3), Is.EqualTo(4 * 66));
    }
  }

  public class M1SupplyTests
  {
    [Test]
    public void BagsCostDirtyOnlyAndNeverClose()
    {
      var r = M1.R();
      var bag = M1.Bag(r);
      var w = M1.Wallet(129, 1000, r);
      Assert.That(Supply.TryBuyBag(w, bag, r, 23 * 60 + 59, M1.SC), Is.EqualTo(SupplyResult.Insufficient));
      Assert.That(w.Clean, Is.EqualTo(1000));
      w.Earn(301);
      Assert.That(Supply.TryBuyBag(w, bag, r, 23 * 60 + 59, M1.BP), Is.EqualTo(SupplyResult.Bought));
      Assert.That(Supply.TryBuyBag(w, bag, r, 600, M1.SC), Is.EqualTo(SupplyResult.Bought));
      Assert.That(w.Dirty, Is.EqualTo(0));
      Assert.That(bag.LooseCansOf(M1.BP), Is.EqualTo(12));
      Assert.That(Supply.TryBuyBag(M1.Wallet(1000, 0, r), bag, r, 600, M1.SC), Is.EqualTo(SupplyResult.BagFull));
      Assert.That(Supply.TryBuyBag(M1.Wallet(1000, 0, r), M1.Bag(r), r, 600, "glacier"), Is.EqualTo(SupplyResult.Invalid));
    }

    [Test]
    public void CarryLimitsAreSixPacksAndTwentyFourCans()
    {
      var r = M1.R();
      var bag = M1.Bag(r);
      for (int i = 0; i < 6; i++) Assert.That(bag.TryAdd(new PackItem(M1.SC, 1)), Is.True);
      Assert.That(bag.TryAdd(new PackItem(M1.SC, 1)), Is.False);
      Assert.That(bag.TryAddCans(M1.SC, 12) && bag.TryAddCans(M1.BP, 12), Is.True);
      Assert.That(bag.TryAddCans(M1.SC, 1), Is.False);
    }

    [Test]
    public void InventoryValidatorRejectsMixZeroAndUnknownProducts()
    {
      var r = M1.R();
      var ok = new InventoryState { PackCapacity = 6, LooseCanCapacity = 24 };
      ok.Packs.Add(new PackStack { ProductId = M1.BP, Mix = 2, Count = 1 });
      ok.Packs.Add(new PackStack { ProductId = M1.SC, Mix = 3, Count = 2 });
      ok.LooseCans.Add(new CanStack { ProductId = M1.SC, Count = 5 });
      Assert.That(Inventory.IsValid(ok, r), Is.True);
      var zero = new InventoryState { PackCapacity = 6, LooseCanCapacity = 24 };
      zero.Packs.Add(new PackStack { ProductId = M1.SC, Mix = 0, Count = 1 });
      Assert.That(Inventory.IsValid(zero, r), Is.False);
      Assert.That(Inventory.IsValid(zero, EconomyRules.Legacy()), Is.True);
      var rock = new InventoryState { PackCapacity = 6, LooseCanCapacity = 24 };
      rock.LooseCans.Add(new CanStack { ProductId = "rock", Count = 1 });
      Assert.That(Inventory.IsValid(rock, r), Is.False);
      var over = new InventoryState { PackCapacity = 6, LooseCanCapacity = 24 };
      over.Packs.Add(new PackStack { ProductId = M1.SC, Mix = 3, Count = 7 });
      Assert.That(Inventory.IsValid(over, r), Is.False);
    }
  }

  public class M1SaturationTests
  {
    const string Zone = "boardwalk";
    static Saturation Sat(EconomyRules r = null) => new Saturation(new SaturationState(), r ?? M1.R());

    [Test]
    public void EachSaleTimesPointNineSixDownToTheFloor()
    {
      var s = Sat();
      Assert.That(s.Ppm(Zone, M1.SC, 0), Is.EqualTo(1_000_000));
      Assert.That(s.RecordSale(Zone, M1.SC, 0), Is.EqualTo(960_000));
      Assert.That(s.RecordSale(Zone, M1.SC, 0), Is.EqualTo(921_600));
      for (int i = 0; i < 30; i++) s.RecordSale(Zone, M1.SC, 0);
      Assert.That(s.Ppm(Zone, M1.SC, 0), Is.EqualTo(600_000));
    }

    [Test]
    public void SeparatePerZoneAndProduct()
    {
      var s = Sat();
      s.RecordSale(Zone, M1.SC, 0);
      Assert.That(s.Ppm(Zone, M1.BP, 0), Is.EqualTo(1_000_000));
      Assert.That(s.Ppm("depot_flats", M1.SC, 0), Is.EqualTo(1_000_000));
      Assert.That(s.RecordSale("nowhere", M1.SC, 0), Is.EqualTo(960_000)); // RF-1: shared "_other" bucket
      Assert.That(s.Ppm(null, M1.SC, 0), Is.EqualTo(960_000));
      Assert.That(s.State.Entries.Count, Is.EqualTo(2));
    }

    [Test]
    public void RecoversTwoPercentPerRealMinute()
    {
      var r = M1.R();
      var s = Sat(r);
      for (int i = 0; i < 30; i++) s.RecordSale(Zone, M1.SC, 0); // at the 60% floor
      long min = r.GameSecondsPerRealMinute;
      Assert.That(s.Ppm(Zone, M1.SC, min), Is.EqualTo(620_000));
      Assert.That(s.Ppm(Zone, M1.SC, min / 2), Is.EqualTo(610_000));
      Assert.That(s.Ppm(Zone, M1.SC, 10 * min), Is.EqualTo(800_000));
      Assert.That(s.Ppm(Zone, M1.SC, 20 * min), Is.EqualTo(1_000_000));
      Assert.That(s.Ppm(Zone, M1.SC, long.MaxValue / 2), Is.EqualTo(1_000_000));
      Assert.That(s.RecordSale(Zone, M1.SC, 10 * min), Is.EqualTo(768_000)); // 0.8 × 0.96
      s.Prune(10 * min);
      Assert.That(s.State.Entries.Count, Is.EqualTo(1));
      s.Prune(40 * min);
      Assert.That(s.State.Entries, Is.Empty);
    }

    [Test]
    public void PricedSaleWithSaturation()
    {
      var r = M1.R();
      var s = Sat(r);
      long first = Prices.PackPrice(r, M1.SC, 3, s.Ppm(Zone, M1.SC, 0));
      s.RecordSale(Zone, M1.SC, 0);
      long second = Prices.PackPrice(r, M1.SC, 3, s.Ppm(Zone, M1.SC, 0));
      Assert.That((first, second), Is.EqualTo((66L, 64L))); // 10 + 56.1 × 0.96 = 63.86
    }

    [Test]
    public void StateStaysSortedValidAndDeterministic()
    {
      var r = M1.R();
      var a = Sat(r); var b = Sat(r);
      foreach (var s in new[] { a, b })
      {
        s.RecordSale("sunrise_row", M1.SC, 5);
        s.RecordSale("boardwalk", M1.BP, 9);
        s.RecordSale("boardwalk", M1.SC, 12);
      }
      Assert.That(Saturation.IsValid(a.State, r), Is.True);
      var ids = new List<string>();
      foreach (var e in a.State.Entries) ids.Add(e.ZoneId + "/" + e.ProductId);
      Assert.That(ids, Is.EqualTo(new[] { "boardwalk/beach_powder", "boardwalk/street_cut", "sunrise_row/street_cut" }));
      Assert.That(a.State.Entries, Is.EqualTo(b.State.Entries));
    }

    [Test]
    public void LegacyHasNoSaturation()
    {
      var s = new Saturation(new SaturationState(), EconomyRules.Legacy());
      Assert.That(s.RecordSale(Zone, "street_cut", 0), Is.EqualTo(1_000_000));
      Assert.That(s.State.Entries, Is.Empty);
    }
  }
}
