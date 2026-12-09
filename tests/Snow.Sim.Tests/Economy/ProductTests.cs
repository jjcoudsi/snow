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
    public static EconomyRules R() => EconomyRules.FromDefs(null);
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
    public void FromDefsTakesTheM1Numbers()
    {
      GameDefs defs = DefsLoader.Load(Snow.Sim.Tests.Core.TuningTests.ReadData);
      var r = EconomyRules.FromDefs(defs);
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
