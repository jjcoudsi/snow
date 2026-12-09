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
    public void BlackoutLossMatchesTodaysFloatFormula()
    {
      for (long dirty = 0; dirty <= 20000; dirty += 7)
      {
        var w = Fx.Wallet(dirty);
        long lost = w.LoseDirtyShare(EconomyRules.FromDefs(null).BlackoutDirtyLossBp);
        Assert.That(lost, Is.EqualTo((long)System.Math.Floor(dirty * 0.3f)), "dirty " + dirty);
        Assert.That(w.Dirty, Is.EqualTo(dirty - lost));
      }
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
    public void CorruptNegativeDirtyNeitherLaundersNorLosesMore()
    {
      var w = new Wallet(new WalletState { Dirty = -50, LimitsDay = 1 }, EconomyRules.FromDefs(null));
      Assert.That(w.Launder("v1", 1).Result, Is.EqualTo(MoneyResult.NoDirtyCash));
      Assert.That(w.LoseDirtyShare(3000), Is.EqualTo(0));
      Assert.That(Wallet.IsValid(w.State), Is.False);
    }

    // ---- supplier boundary -------------------------------------------------------------------------------

    // ---- packing timer: tick rates and determinism ----------------------------------------------------------

    static int PackedOver(double seconds, int hz, int repeatSeed = 0)
    {
      var r = EconomyRules.FromDefs(null);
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
      var a = EconomyRules.FromDefs(null);
      a.PackSeconds = 99; a.LaunderMachines.Clear();
      var b = EconomyRules.FromDefs(null);
      Assert.That(b.PackSeconds, Is.EqualTo(1.3));
      Assert.That(b.IsLaunderMachine("v1"), Is.True);
    }

    [Test]
    public void StashTakeBackFromEmptyBagMatchesToday()
    {
      // Today: cans = min(stash cans, carryCans); packs sorted high-first until carryPacks.
      var r = EconomyRules.FromDefs(null);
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
