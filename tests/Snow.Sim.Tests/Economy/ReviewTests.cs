// W2-04 review (gameplay-programmer): parity sweeps against today's float formulas, overflow edges,
// tick-rate independence and repeat-run determinism for the packing timer. Reviewer-owned file.
using System.Collections.Generic;
using NUnit.Framework;

namespace Snow.Sim.Tests.Economy
{
  public class W204ReviewTests
  {
    // ---- parity with today's float maths (SnowGame.cs / SnowGame.Play.cs) ------------------------------

    [Test]
    public void LaunderMatchesTodaysFloatFormulaForEveryAmountUpToTheCap()
    {
      for (long dirty = 1; dirty <= 450; dirty++)
      {
        var w = Fx.Wallet(dirty);
        LaunderResult r = w.Launder("v1", 1);
        float legacy = (float)System.Math.Floor(dirty * 0.8f); // Mathf.Floor(amt * C.launderRate)
        Assert.That(r.DirtyIn, Is.EqualTo(dirty));
        Assert.That(r.CleanOut, Is.EqualTo((long)legacy), "dirty " + dirty);
      }
    }

    [Test]
    public void BlackoutLossMatchesTodaysFloatFormula()
    {
      for (long dirty = 0; dirty <= 20000; dirty += 7)
      {
        var w = Fx.Wallet(dirty);
        long lost = w.LoseDirtyShare(EconomyRules.Legacy().BlackoutDirtyLossBp);
        Assert.That(lost, Is.EqualTo((long)System.Math.Floor(dirty * 0.3f)), "dirty " + dirty);
        Assert.That(w.Dirty, Is.EqualTo(dirty - lost));
      }
    }

    [Test]
    public void DealerPayoutMatchesTodaysFloatFormulaForEveryMix()
    {
      var r = EconomyRules.Legacy();
      for (int mix = 0; mix <= 6; mix++)
      {
        float value = 10f + 42f * mix;
        int legacy = (int)System.Math.Floor(value * (1 - 0.25f)); // Mathf.FloorToInt(PackValue(s) * (1 - C.dealerCut))
        Assert.That(Prices.DealerPayout(r, mix), Is.EqualTo((long)legacy), "mix " + mix);
      }
    }

    [Test]
    public void CapCountsDirtyInSoAFullDayYields360CleanPerMachine()
    {
      var w = Fx.Wallet(5000);
      long clean = 0;
      foreach (string m in new[] { "v1", "v2", "v3" }) clean += w.Launder(m, 1).CleanOut;
      Assert.That(clean, Is.EqualTo(3 * 360));
      Assert.That(w.Dirty, Is.EqualTo(5000 - 3 * 450));
      Assert.That(w.Launder("v2", 1).Result, Is.EqualTo(MoneyResult.CapReached));
      Assert.That(w.Launder("v2", 2).CleanOut, Is.EqualTo(360));
    }

    // ---- overflow and negative paths --------------------------------------------------------------------

    [Test]
    public void LaunderIntoNearlyFullCleanRefusesAndChangesNothing()
    {
      var w = Fx.Wallet(1000, long.MaxValue - 10);
      LaunderResult r = w.Launder("v1", 1);
      Assert.That(r.Result, Is.EqualTo(MoneyResult.Overflow));
      Assert.That((w.Dirty, w.Clean, w.LaunderedToday("v1")), Is.EqualTo((1000L, long.MaxValue - 10, 0L)));
    }

    [Test]
    public void SpendingEverythingAtMaxBalancesNeverGoesNegative()
    {
      var w = Fx.Wallet(long.MaxValue, long.MaxValue);
      Assert.That(w.TrySpend(long.MaxValue), Is.EqualTo(MoneyResult.Ok));
      Assert.That((w.Dirty, w.Clean), Is.EqualTo((0L, long.MaxValue)));
      Assert.That(w.TrySpend(long.MaxValue), Is.EqualTo(MoneyResult.Ok));
      Assert.That((w.Dirty, w.Clean), Is.EqualTo((0L, 0L)));
      Assert.That(w.TrySpend(1), Is.EqualTo(MoneyResult.Insufficient));
    }

    [Test]
    public void CorruptNegativeDirtyNeitherLaundersNorLosesMore()
    {
      var w = new Wallet(new WalletState { Dirty = -50, LimitsDay = 1 }, EconomyRules.Legacy());
      Assert.That(w.Launder("v1", 1).Result, Is.EqualTo(MoneyResult.NoDirtyCash));
      Assert.That(w.LoseDirtyShare(3000), Is.EqualTo(0));
      Assert.That(Wallet.IsValid(w.State), Is.False);
    }

    // ---- supplier boundary -------------------------------------------------------------------------------

    [Test]
    public void SupplierOpenAt1959ClosedAt2000()
    {
      var r = EconomyRules.Legacy();
      Assert.That(Supply.TryBuyBag(Fx.Wallet(1000), Fx.Bag(r), r, 20 * 60 - 1), Is.EqualTo(SupplyResult.Bought));
      Assert.That(Supply.TryBuyBag(Fx.Wallet(1000), Fx.Bag(r), r, 20 * 60), Is.EqualTo(SupplyResult.Closed));
      var bag = Fx.Bag(r); bag.TryAddCans(Fx.P, 13); // 13 + 12 > 24: today's "bag is full"
      Assert.That(Supply.TryBuyBag(Fx.Wallet(1000), bag, r, 600), Is.EqualTo(SupplyResult.BagFull));
    }

    // ---- packing timer: tick rates and determinism ----------------------------------------------------------

    static int PackedOver(double seconds, int hz, int repeatSeed = 0)
    {
      var r = EconomyRules.Legacy();
      var bag = Fx.Bag(r); bag.TryAddCans(Fx.P, 24);
      var stash = Fx.Motel();
      var st = new PackingStation(r);
      var p = new PlayerState { PackMix = 1 };
      var w = Fx.Wallet(100000);
      var ticker = new FixedTicker(hz);
      int packed = 0;
      int ticks = (int)System.Math.Round(seconds * hz);
      for (int i = 0; i < ticks; i++)
        if (st.Tick(ticker.TickDt, true, p, bag, w, stash).Outcome == PackOutcome.Packed) packed++;
      return packed;
    }

    // 20 Hz and 10 Hz divide 1.3 s exactly. 30 Hz does not: FixedTicker's TickDt is 33,333 us, so
    // 39 ticks = 1.299987 s (just short) and a pack takes 40 ticks (1.333 s). Documents the quantization.
    [TestCase(20, 26, 10)]
    [TestCase(10, 13, 10)]
    [TestCase(30, 40, 9)]
    public void OnePackEveryPackSecondsAtCommonTickRates(int hz, int ticksPerPack, int packsIn13s)
    {
      Assert.That(PackedOver(ticksPerPack / (double)hz, hz), Is.EqualTo(1));
      Assert.That(PackedOver((ticksPerPack - 1) / (double)hz, hz), Is.EqualTo(0));
      Assert.That(PackedOver(13.0, hz), Is.EqualTo(packsIn13s));
    }

    [Test]
    public void PackingTimerIsRepeatable()
    {
      // Flake probe: the same inputs 500 times must give the same count (no wall time, no shared state).
      int first = PackedOver(13.0, 20);
      for (int i = 0; i < 500; i++) Assert.That(PackedOver(13.0, 20), Is.EqualTo(first));
    }

    [Test]
    public void LegacyRulesInstancesAreIndependent()
    {
      var a = EconomyRules.Legacy();
      a.PackSeconds = 99; a.LaunderMachines.Clear();
      var b = EconomyRules.Legacy();
      Assert.That(b.PackSeconds, Is.EqualTo(1.3));
      Assert.That(b.IsLaunderMachine("v1"), Is.True);
    }

    [Test]
    public void HugeFrameStillPacksOnlyOne()
    {
      var r = EconomyRules.Legacy();
      var bag = Fx.Bag(r); bag.TryAddCans(Fx.P, 24);
      var st = new PackingStation(r);
      var p = new PlayerState { PackMix = 1 };
      Assert.That(st.Tick(10.0, true, p, bag, Fx.Wallet(100), Fx.Motel()).Outcome, Is.EqualTo(PackOutcome.Packed));
      Assert.That(bag.PackCount, Is.EqualTo(1));
    }

    [Test]
    public void StashTakeBackFromEmptyBagMatchesToday()
    {
      // Today: cans = min(stash cans, carryCans); packs sorted high-first until carryPacks.
      var r = EconomyRules.Legacy();
      var stash = Fx.Motel();
      stash.State.LooseCans.Add(new CanStack { ProductId = Fx.P, Count = 30 });
      foreach (int m in new[] { 0, 6, 2, 5, 1, 3, 4, 6 }) stash.AddPack(new PackItem(Fx.P, m));
      var bag = Fx.Bag(r);
      StashResult res = stash.Interact(bag, Fx.Wallet(0), r);
      Assert.That(res.Action, Is.EqualTo(StashAction.Took));
      Assert.That((res.Cans, res.Packs), Is.EqualTo((24, 6)));
      var mixes = new List<int>(); foreach (var it in bag.Items) mixes.Add(it.Mix);
      Assert.That(mixes, Is.EqualTo(new[] { 2, 3, 4, 5, 6, 6 }));
      Assert.That(stash.LooseCans, Is.EqualTo(6));
      Assert.That(stash.PackCount, Is.EqualTo(2));
    }
  }
}
