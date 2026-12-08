using System.Collections.Generic;
using System.IO;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Snow.Sim.Tests.Economy
{
  static class Fx
  {
    public const string P = "street_cut";
    public static EconomyRules R() => EconomyRules.Legacy();
    public static Inventory Bag(EconomyRules r = null)
    {
      r ??= R();
      return new Inventory(new InventoryState { PackCapacity = r.CarryPacks, LooseCanCapacity = r.CarryCans });
    }
    public static Wallet Wallet(long dirty, long clean = 0) =>
      new Wallet(new WalletState { Dirty = dirty, Clean = clean, LimitsDay = 1 }, R());
    public static Stash Motel() => new Stash(new StashState { Id = StashState.MotelId, Owned = true });
  }

  public class InventoryTests
  {
    [Test]
    public void PackLimitIsSix()
    {
      var bag = Fx.Bag();
      for (int i = 0; i < 6; i++) Assert.That(bag.TryAdd(new PackItem(Fx.P, 3)), Is.True);
      Assert.That(bag.TryAdd(new PackItem(Fx.P, 3)), Is.False);
      Assert.That(bag.PackCount, Is.EqualTo(6));
    }

    [Test]
    public void CanLimitIsTwentyFour()
    {
      var bag = Fx.Bag();
      Assert.That(bag.TryAddCans(Fx.P, 12), Is.True);
      Assert.That(bag.TryAddCans(Fx.P, 12), Is.True);
      Assert.That(bag.TryAddCans(Fx.P, 1), Is.False);
      Assert.That(bag.LooseCans, Is.EqualTo(24));
      Assert.That(bag.TryAddCans(Fx.P, 0), Is.False);
      Assert.That(bag.TryAddCans(Fx.P, -3), Is.False);
    }

    [Test]
    public void CarryingProductIgnoresSodaPacks()
    {
      var bag = Fx.Bag();
      Assert.That(bag.CarryingProduct, Is.False);
      bag.TryAdd(new PackItem(Fx.P, 0));
      Assert.That(bag.CarryingProduct, Is.False);
      Assert.That(bag.IsEmpty, Is.False);
      bag.TryAdd(new PackItem(Fx.P, 1));
      Assert.That(bag.CarryingProduct, Is.True);
      var cans = Fx.Bag(); cans.TryAddCans(Fx.P, 1);
      Assert.That(cans.CarryingProduct, Is.True);
    }

    [Test]
    public void DeliveryTakesCheapestQualifyingPacksAndPaysTheirValue()
    {
      var r = Fx.R();
      var bag = Fx.Bag();
      foreach (int m in new[] { 6, 1, 4, 3, 2 }) bag.TryAdd(new PackItem(Fx.P, m));
      var taken = new List<PackItem>();
      long pay = bag.TryDeliver(r, count: 2, minMix: 3, taken);
      Assert.That(taken.Select(t => t.Mix), Is.EqualTo(new[] { 3, 4 }));
      Assert.That(pay, Is.EqualTo(136 + 178));
      Assert.That(bag.Items.Select(t => t.Mix), Is.EqualTo(new[] { 1, 2, 6 }));
    }

    [Test]
    public void DeliveryShortTakesNothing()
    {
      var bag = Fx.Bag();
      bag.TryAdd(new PackItem(Fx.P, 5)); bag.TryAdd(new PackItem(Fx.P, 1));
      Assert.That(bag.TryDeliver(Fx.R(), 2, 3), Is.EqualTo(-1));
      Assert.That(bag.PackCount, Is.EqualTo(2));
    }

    [Test]
    public void DealerRestockTakesLowestProductPacksFirstAndSkipsSoda()
    {
      var bag = Fx.Bag();
      foreach (int m in new[] { 0, 5, 2, 2, 6 }) bag.TryAdd(new PackItem(Fx.P, m));
      var taken = new List<PackItem>();
      int n = bag.TakeUpTo(p => p.IsProduct, 3, taken);
      Assert.That(n, Is.EqualTo(3));
      Assert.That(taken.Select(t => t.Mix), Is.EqualTo(new[] { 2, 2, 5 }));
      Assert.That(bag.Items.Select(t => t.Mix), Is.EqualTo(new[] { 0, 6 }));
    }

    [Test]
    public void SearchSeizesCansAndProductPacksButLeavesSoda()
    {
      var bag = Fx.Bag();
      bag.TryAddCans(Fx.P, 7);
      foreach (int m in new[] { 0, 0, 3, 6 }) bag.TryAdd(new PackItem(Fx.P, m));
      bag.SeizeProduct(out int packs, out int cans);
      Assert.That(packs, Is.EqualTo(2));
      Assert.That(cans, Is.EqualTo(7));
      Assert.That(bag.PackCount, Is.EqualTo(2));
      Assert.That(bag.CarryingProduct, Is.False);
    }

    [Test]
    public void BlackoutEmptiesTheBag()
    {
      var bag = Fx.Bag();
      bag.TryAddCans(Fx.P, 5); bag.TryAdd(new PackItem(Fx.P, 0)); bag.TryAdd(new PackItem(Fx.P, 2));
      bag.Clear(out int packs, out int cans);
      Assert.That((packs, cans), Is.EqualTo((2, 5)));
      Assert.That(bag.IsEmpty, Is.True);
    }

    [Test]
    public void StacksStaySortedAndCompact()
    {
      var bag = Fx.Bag();
      foreach (int m in new[] { 4, 1, 4, 2 }) bag.TryAdd(new PackItem(Fx.P, m));
      Assert.That(bag.State.Packs.Select(s => (s.Mix, s.Count)), Is.EqualTo(new[] { (1, 1), (2, 1), (4, 2) }));
      bag.TryTake(p => p.Mix == 1, 1, null);
      Assert.That(bag.State.Packs.Count, Is.EqualTo(2));
    }
  }

  public class StashAndSupplyTests
  {
    [Test]
    public void StoreAllThenTakeBackRespectsCarryLimits()
    {
      var r = Fx.R();
      var stash = Fx.Motel();
      stash.State.LooseCans.Add(new CanStack { ProductId = Fx.P, Count = 30 });
      foreach (int m in new[] { 1, 2, 3, 4, 5, 6, 6, 0 }) stash.AddPack(new PackItem(Fx.P, m));
      var bag = Fx.Bag();
      StashResult took = stash.Interact(bag, Fx.Wallet(0), r);
      Assert.That(took.Action, Is.EqualTo(StashAction.Took));
      Assert.That(took.Cans, Is.EqualTo(24));
      Assert.That(took.Packs, Is.EqualTo(6));
      Assert.That(bag.Items.Select(p => p.Mix), Is.EqualTo(new[] { 2, 3, 4, 5, 6, 6 })); // highest mix first
      Assert.That(stash.LooseCans, Is.EqualTo(6));
      Assert.That(stash.PackCount, Is.EqualTo(2));

      StashResult stored = stash.Interact(bag, Fx.Wallet(0), r);
      Assert.That(stored.Action, Is.EqualTo(StashAction.Stored));
      Assert.That((stored.Packs, stored.Cans), Is.EqualTo((6, 24)));
      Assert.That(bag.IsEmpty, Is.True);
      Assert.That(stash.LooseCans, Is.EqualTo(30));
      Assert.That(stash.PackCount, Is.EqualTo(8));
    }

    [Test]
    public void EmptyStashAndEmptyBagTakesNothing()
    {
      StashResult res = Fx.Motel().Interact(Fx.Bag(), Fx.Wallet(0), Fx.R());
      Assert.That((res.Action, res.Packs, res.Cans), Is.EqualTo((StashAction.Took, 0, 0)));
    }

    [Test]
    public void GarageNeedsCleanCash()
    {
      var garage = new Stash(new StashState { Id = StashState.GarageId });
      var rich = Fx.Wallet(5000, 899);
      Assert.That(garage.Interact(Fx.Bag(), rich, Fx.R()).Action, Is.EqualTo(StashAction.NeedClean));
      Assert.That(rich.Dirty, Is.EqualTo(5000));
      var w = Fx.Wallet(0, 900);
      Assert.That(garage.Interact(Fx.Bag(), w, Fx.R()).Action, Is.EqualTo(StashAction.Bought));
      Assert.That(garage.State.Owned, Is.True);
      Assert.That(w.Clean, Is.EqualTo(0));
    }

    [Test]
    public void SupplierSellsABagOfTwelveForAnyCash()
    {
      var r = Fx.R(); var bag = Fx.Bag(); var w = Fx.Wallet(100, 100);
      Assert.That(Supply.TryBuyBag(w, bag, r, 9 * 60), Is.EqualTo(SupplyResult.Bought));
      Assert.That(bag.LooseCans, Is.EqualTo(12));
      Assert.That((w.Dirty, w.Clean), Is.EqualTo((0L, 20L)));
      Assert.That(Supply.TryBuyBag(w, bag, r, 9 * 60), Is.EqualTo(SupplyResult.Insufficient));
      Assert.That(bag.LooseCans, Is.EqualTo(12));
    }

    [Test]
    public void SupplierClosedAtEightAndRefusesAnOverfullBag()
    {
      var r = Fx.R(); var w = Fx.Wallet(1000);
      Assert.That(Supply.TryBuyBag(w, Fx.Bag(), r, 20 * 60), Is.EqualTo(SupplyResult.Closed));
      var bag = Fx.Bag(); bag.TryAddCans(Fx.P, 13);
      Assert.That(Supply.TryBuyBag(w, bag, r, 10 * 60), Is.EqualTo(SupplyResult.BagFull));
      Assert.That(w.Dirty, Is.EqualTo(1000));
    }

    [Test]
    public void RaidSeizesProductLeavesSoda()
    {
      var s = Fx.Motel();
      s.State.LooseCans.Add(new CanStack { ProductId = Fx.P, Count = 4 });
      s.AddPack(new PackItem(Fx.P, 0)); s.AddPack(new PackItem(Fx.P, 3));
      Assert.That(s.Specials, Is.EqualTo(7));
      s.SeizeProduct(out int packs, out int cans);
      Assert.That((packs, cans), Is.EqualTo((1, 4)));
      Assert.That(s.HasProduct, Is.False);
      Assert.That(s.PackCount, Is.EqualTo(1));
    }
  }

  public class PackingTests
  {
    static (PackingStation st, PlayerState p, Inventory bag, Wallet w, Stash stash) Setup(int bagCans, int stashCans, long dirty = 100, int mix = 3)
    {
      var r = Fx.R();
      var bag = Fx.Bag(r);
      if (bagCans > 0) bag.TryAddCans(Fx.P, bagCans);
      var stash = Fx.Motel();
      if (stashCans > 0) stash.State.LooseCans.Add(new CanStack { ProductId = Fx.P, Count = stashCans });
      return (new PackingStation(r), new PlayerState { PackMix = mix }, bag, Fx.Wallet(dirty), stash);
    }

    [Test]
    public void TimerTakesPackSecondsAndResetsWhenReleased()
    {
      var (st, p, bag, w, stash) = Setup(12, 0);
      Assert.That(st.Tick(1.0, true, p, bag, w, stash).Outcome, Is.EqualTo(PackOutcome.None));
      Assert.That(st.Progress, Is.EqualTo(1.0 / 1.3).Within(1e-9));
      st.Tick(0.05, false, p, bag, w, stash);
      Assert.That(st.Progress, Is.EqualTo(0));
      Assert.That(st.Tick(1.0, true, p, bag, w, stash).Outcome, Is.EqualTo(PackOutcome.None));
      PackResult res = st.Tick(0.3, true, p, bag, w, stash);
      Assert.That(res.Outcome, Is.EqualTo(PackOutcome.Packed));
      Assert.That(st.Progress, Is.EqualTo(0));
    }

    [Test]
    public void FixedTicksPackAboutOnePerPackSeconds()
    {
      var (st, p, bag, w, stash) = Setup(24, 0, dirty: 1000, mix: 1);
      int packed = 0;
      for (int i = 0; i < 20 * 13; i++) // 13 s at 20 Hz
        if (st.Tick(0.05, true, p, bag, w, stash).Outcome == PackOutcome.Packed) packed++;
      Assert.That(packed, Is.EqualTo(10));
    }

    [Test]
    public void PackUsesBagCansFirstThenStashCostsSodaAndAddsHeat()
    {
      var (st, p, bag, w, stash) = Setup(2, 5, dirty: 100, mix: 3);
      PackResult res = st.PackOne(p, bag, w, stash);
      Assert.That(res.Outcome, Is.EqualTo(PackOutcome.Packed));
      Assert.That(res.Available, Is.EqualTo(7));
      Assert.That(bag.LooseCans, Is.EqualTo(0));
      Assert.That(stash.LooseCans, Is.EqualTo(4));
      Assert.That(bag.Items.Single(), Is.EqualTo(new PackItem(Fx.P, 3)));
      Assert.That(w.Dirty, Is.EqualTo(97));
      Assert.That(res.HeatAdded, Is.EqualTo(1.6 * 3).Within(1e-9));
      Assert.That(stash.State.Heat, Is.EqualTo(4.8).Within(1e-9));
    }

    [Test]
    public void FullBagSendsThePackToTheStash()
    {
      var (st, p, bag, w, stash) = Setup(12, 0);
      for (int i = 0; i < 6; i++) bag.TryAdd(new PackItem(Fx.P, 1));
      PackResult res = st.PackOne(p, bag, w, stash);
      Assert.That(res.ToStash, Is.True);
      Assert.That(bag.PackCount, Is.EqualTo(6));
      Assert.That(stash.PackCount, Is.EqualTo(1));
    }

    [Test]
    public void NotEnoughCansChangesNothing()
    {
      var (st, p, bag, w, stash) = Setup(1, 1, mix: 3);
      PackResult res = st.PackOne(p, bag, w, stash);
      Assert.That((res.Outcome, res.Available), Is.EqualTo((PackOutcome.NotEnoughCans, 2)));
      Assert.That(w.Dirty, Is.EqualTo(100));
      Assert.That(bag.LooseCans + stash.LooseCans, Is.EqualTo(2));
    }

    [Test]
    public void CantPayForSodaChangesNothing()
    {
      var (st, p, bag, w, stash) = Setup(6, 0, dirty: 2);
      Assert.That(st.PackOne(p, bag, w, stash).Outcome, Is.EqualTo(PackOutcome.CantPay));
      Assert.That(bag.LooseCans, Is.EqualTo(6));
      Assert.That(bag.PackCount, Is.EqualTo(0));
    }

    [Test]
    public void LegacyAllowsMixZeroSodaPack()
    {
      // Today's rule (fixed in M1-02): mix 0 with no cans still packs a soda-only six-pack for $3.
      var (st, p, bag, w, stash) = Setup(0, 0, mix: 3);
      for (int i = 0; i < 5; i++) st.MixDown(p);
      Assert.That(p.PackMix, Is.EqualTo(0));
      PackResult res = st.PackOne(p, bag, w, stash);
      Assert.That(res.Outcome, Is.EqualTo(PackOutcome.Packed));
      Assert.That(bag.CarryingProduct, Is.False);
      Assert.That(w.Dirty, Is.EqualTo(97));
    }

    [Test]
    public void MixClampsZeroToSix()
    {
      var st = new PackingStation(Fx.R());
      var p = new PlayerState { PackMix = 5 };
      st.MixUp(p); st.MixUp(p); st.MixUp(p);
      Assert.That(p.PackMix, Is.EqualTo(6));
    }

    [Test]
    public void UnownedStashDoesNotPack()
    {
      var (st, p, bag, w, _) = Setup(12, 0);
      var garage = new Stash(new StashState { Id = StashState.GarageId });
      for (int i = 0; i < 40; i++) Assert.That(st.Tick(0.05, true, p, bag, w, garage).Outcome, Is.EqualTo(PackOutcome.None));
    }

    [Test]
    public void MoneyLoopBrickPackDeliverLaunder()
    {
      // Start $400 dirty → buy a bag ($180) → 4 packs at mix 3 ($12 soda) → deliver 4 → launder at v1.
      var r = Fx.R();
      var s = GameState.NewGame(7UL, null, r);
      PlayerState p = s.Player(0);
      var w = new Wallet(p.Wallet, r); var bag = new Inventory(p.Inventory);
      var stash = new Stash(s.World.FindStash(StashState.MotelId));
      var st = new PackingStation(r);
      Assert.That(Supply.TryBuyBag(w, bag, r, 9 * 60), Is.EqualTo(SupplyResult.Bought));
      for (int i = 0; i < 4; i++) Assert.That(st.PackOne(p, bag, w, stash).Outcome, Is.EqualTo(PackOutcome.Packed));
      Assert.That(w.Dirty, Is.EqualTo(400 - 180 - 12));
      long pay = bag.TryDeliver(r, 4, 3);
      Assert.That(pay, Is.EqualTo(4 * 136));
      Assert.That(w.Earn(pay), Is.EqualTo(MoneyResult.Ok));
      Assert.That(w.Dirty, Is.EqualTo(752));
      Assert.That(w.Launder("v1", s.Clock.Day).CleanOut, Is.EqualTo(360));
      Assert.That((w.Dirty, w.Clean), Is.EqualTo((302L, 360L)));
    }
  }

  public class EconomyRulesTests
  {
    static string SnowConfigText()
    {
      var attr = typeof(EconomyRulesTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().First(a => a.Key == "SimSourceDir");
      return File.ReadAllText(Path.Combine(attr.Value, "..", "SnowConfig.cs"));
    }

    static double Default(string text, string field)
    {
      Match m = Regex.Match(text, @"\b" + field + @"\s*=\s*([0-9.]+)f?\s*;");
      Assert.That(m.Success, Is.True, "SnowConfig." + field + " not found");
      return double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
    }

    [Test]
    public void LegacyRulesMatchSnowConfigDefaults()
    {
      string t = SnowConfigText();
      var r = EconomyRules.Legacy();
      Assert.That(r.LegacyRules, Is.True);
      Assert.That(r.StartDirty, Is.EqualTo((long)Default(t, "startCash")));
      Assert.That(r.CarryPacks, Is.EqualTo((int)Default(t, "carryPacks")));
      Assert.That(r.CarryCans, Is.EqualTo((int)Default(t, "carryCans")));
      Assert.That(r.BagCost, Is.EqualTo((long)Default(t, "brickPrice")));
      Assert.That(r.CansPerBag, Is.EqualTo((int)Default(t, "cansPerBrick")));
      Assert.That(r.PackCost, Is.EqualTo((long)Default(t, "sodaCost")));
      Assert.That(r.PriceBase, Is.EqualTo((long)Default(t, "priceBase")));
      Assert.That(r.PricePerSpecial, Is.EqualTo((long)Default(t, "priceSpecial")));
      Assert.That(r.PackSeconds, Is.EqualTo(Default(t, "packSecs")));
      Assert.That(r.LaunderRateBp, Is.EqualTo((int)System.Math.Round(Default(t, "launderRate") * 10000)));
      Assert.That(r.LaunderCapPerMachinePerDay, Is.EqualTo((long)Default(t, "launderCap")));
      Assert.That(r.GaragePrice, Is.EqualTo((long)Default(t, "garagePrice")));
      Assert.That(r.DealerCutBp, Is.EqualTo((int)System.Math.Round(Default(t, "dealerCut") * 10000)));
      Assert.That(r.BlackoutDirtyLossBp, Is.EqualTo((int)System.Math.Round(Default(t, "deathCashLoss") * 10000)));
      Assert.That(r.StashHeatPerSpecial, Is.EqualTo(Default(t, "heatPerSpecial")));
    }

    [Test]
    public void LegacyNewGameIsTodaysStart()
    {
      var s = GameState.NewGame(1UL, null, EconomyRules.Legacy());
      PlayerState p = s.Player(0);
      Assert.That((p.Wallet.Dirty, p.Wallet.Clean), Is.EqualTo((400L, 0L)));
      Assert.That((p.Inventory.PackCapacity, p.Inventory.LooseCanCapacity), Is.EqualTo((6, 24)));
      Assert.That(p.PackMix, Is.EqualTo(3));
      Assert.That(p.Wallet.LimitsDay, Is.EqualTo(1));
      Assert.That(s.World.FindStash("motel").Owned, Is.True);
      Assert.That(s.World.FindStash("garage").Owned, Is.False);
    }

    [Test]
    public void FromDefsTakesTheM1Numbers()
    {
      GameDefs defs = DefsLoader.Load(Snow.Sim.Tests.Core.TuningTests.ReadData);
      var r = EconomyRules.FromDefs(defs);
      Assert.That(r.LegacyRules, Is.False);
      Assert.That(r.MixMin, Is.EqualTo(defs.Economy.MixMin));
      Assert.That(r.LaunderCapPerMachinePerDay, Is.EqualTo(defs.Economy.LaunderCapPerMachinePerDay));
      Assert.That(r.LaunderMachines, Is.EqualTo(defs.Economy.LaunderMachines));
      Assert.That(r.ProductId, Is.EqualTo(defs.Products.Enabled[0].Id));
      Assert.That(r.HasGarage, Is.False);
      var s = GameState.NewGame(1UL, defs, r);
      Assert.That(s.World.FindStash("garage"), Is.Null);
    }
  }
}
