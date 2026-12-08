// M1-13 review (economy-designer, not the author): adversarial tests for the M1 day flow and caught/busted
// outcomes against GAME_PLAN 6.1 and 7.5 and tuning.json. Money edges ($0, $49, $50, $51), repeated catches,
// skips across 06:00 and midnight, a monotonic clock. See docs/studio/wave3/M1-13.md.
using System;
using System.Collections.Generic;
using NUnit.Framework;
using Snow.Sim.Story;

namespace Snow.Sim.Tests.Story
{
  static class Dr
  {
    public const string SC = "street_cut", BP = "beach_powder";
    static GameDefs _defs;
    public static GameDefs Defs => _defs ??= DayRig.Defs();
    public static DayFlow Flow() => new DayFlow(DayRules.FromDefs(Defs));
    public static Caught Caught() => new Caught(CaughtRules.FromDefs(Defs), Flow());
    public static GameClock At(int day, int hh, int mm = 0, int ss = 0) =>
      GameClock.FromSave(GameClock.AbsoluteSeconds(day, hh * 60 + mm) + ss, 0);
    public static long Abs(int day, int hh, int mm = 0) => GameClock.AbsoluteSeconds(day, hh * 60 + mm);
    public static Wallet Wallet(long dirty, long clean = 0) =>
      new Wallet(new WalletState { Dirty = dirty, Clean = clean, LimitsDay = 1 }, EconomyRules.FromDefs(Defs));
    public static Inventory Bag()
    {
      var b = new Inventory(new InventoryState { PackCapacity = 6, LooseCanCapacity = 24 });
      b.TryAdd(new PackItem(SC, 1)); b.TryAdd(new PackItem(SC, 3)); b.TryAdd(new PackItem(BP, 6));
      b.TryAddCans(SC, 5); b.TryAddCans(BP, 2);
      return b;
    }
  }

  // ---- money edges -------------------------------------------------------------------------------

  public class M1ReviewCaughtMoneyTests
  {
    // 30% of dirty, never leaving under $50, never adding money.
    [TestCase(0, 0)] [TestCase(49, 49)] [TestCase(50, 50)] [TestCase(51, 50)] [TestCase(71, 50)]
    [TestCase(72, 51)] [TestCase(100, 70)] [TestCase(1000, 700)] [TestCase(1001, 701)]
    public void ArrestAndKoLoseThirtyPercentWithTheFloor(long dirty, long after)
    {
      foreach (var kind in new[] { CaughtKind.Arrest, CaughtKind.KnockedOut })
      {
        var w = Dr.Wallet(dirty, 333);
        var res = Dr.Caught().Apply(kind, w, Dr.Bag(), Dr.At(1, 14), 0.1f);
        Assert.That(w.Dirty, Is.EqualTo(after), kind + " $" + dirty);
        Assert.That(res.DirtyLost, Is.EqualTo(dirty - after));
        Assert.That(w.Clean, Is.EqualTo(333), "clean untouched");
      }
    }

    [TestCase(0, 0)] [TestCase(49, 49)] [TestCase(50, 50)] [TestCase(51, 50)] [TestCase(500, 350)]
    public void BustedFineHasTheSameFloor(long dirty, long after)
    {
      var w = Dr.Wallet(dirty, 10);
      var res = Dr.Caught().Busted(w, Dr.Bag(), null, Dr.At(1, 14), 0f);
      Assert.That((w.Dirty, res.DirtyLost, w.Clean), Is.EqualTo((after, dirty - after, 10L)));
    }

    [TestCase(0, 0)] [TestCase(49, 49)] [TestCase(50, 50)] [TestCase(51, 50)] [TestCase(55, 50)]
    [TestCase(56, 51)] [TestCase(100, 90)] [TestCase(1000, 900)]
    public void PassOutLosesTenPercentWithTheFloor(long dirty, long after)
    {
      var w = Dr.Wallet(dirty, 44);
      var clock = Dr.At(2, 4);
      var res = Dr.Flow().PassOut(clock, w);
      Assert.That((w.Dirty, res.DirtyLost, w.Clean), Is.EqualTo((after, dirty - after, 44L)));
      Assert.That(res.WakeAt, Is.EqualTo("motel_room_7"));
    }

    [Test]
    public void RepeatedCatchesDecayToTheFloorAndStopThere()
    {
      var w = Dr.Wallet(1000, 250);
      var caught = Dr.Caught();
      var clock = Dr.At(1, 9);
      long[] expected = { 700, 490, 343, 241, 169, 119, 84, 59, 50, 50, 50 };
      long prevTime = clock.TotalSeconds;
      foreach (long want in expected)
      {
        var res = caught.Apply(CaughtKind.Arrest, w, Dr.Bag(), clock, 0.9f);
        Assert.That(w.Dirty, Is.EqualTo(want));
        Assert.That(clock.TotalSeconds - prevTime, Is.EqualTo(6 * GameClock.SecondsPerHour), "each catch is +6 h");
        Assert.That(res.KnownAfter, Is.EqualTo(0.9f), "Known never lowered by the floor");
        Assert.That(res.StarsAfter, Is.EqualTo(0));
        prevTime = clock.TotalSeconds;
      }
      Assert.That(w.Clean, Is.EqualTo(250));
    }

    [Test]
    public void MixedPenaltiesNeverGoBelowFiftyOrRaiseMoney()
    {
      var flow = Dr.Flow();
      var caught = new Caught(CaughtRules.FromDefs(Dr.Defs), flow);
      for (long start = 0; start <= 300; start++)
      {
        var w = Dr.Wallet(start);
        var clock = Dr.At(1, 10);
        long prev = start;
        for (int i = 0; i < 6; i++)
        {
          if (i % 3 == 0) caught.Apply(CaughtKind.KnockedOut, w, null, clock, 0f);
          else if (i % 3 == 1) caught.Busted(w, null, null, clock, 0f);
          else flow.PassOut(clock, w);
          Assert.That(w.Dirty, Is.LessThanOrEqualTo(prev), "never adds money");
          Assert.That(w.Dirty, Is.GreaterThanOrEqualTo(Math.Min(start, 50)), "floor $50 (or what you had)");
          prev = w.Dirty;
        }
      }
    }
  }

  // ---- what is taken and what is never touched ---------------------------------------------------

  public class M1ReviewCaughtGoodsTests
  {
    [Test]
    public void CaughtTakesAllCarriedProductOnlyAndNotTheStash()
    {
      var w = Dr.Wallet(400, 120);
      w.State.LaunderedToday.Add(new MachineUse { MachineId = "snowcap_v1", Amount = 80 });
      var bag = Dr.Bag();
      var stash = new Stash(new StashState { Id = StashState.MotelId, Owned = true });
      stash.AddPack(new PackItem(Dr.BP, 3));
      stash.State.LooseCans.Add(new CanStack { ProductId = Dr.SC, Count = 12 });
      var res = Dr.Caught().Apply(CaughtKind.Arrest, w, bag, Dr.At(1, 15), 0.2f);
      Assert.That((res.PacksLost, res.CansLost), Is.EqualTo((3, 7)));
      Assert.That(bag.IsEmpty, Is.True);
      Assert.That((stash.PackCount, stash.LooseCans), Is.EqualTo((1, 12)), "stash untouched");
      Assert.That(w.LaunderedToday("snowcap_v1"), Is.EqualTo(80), "laundering caps untouched");
      Assert.That(res.WakeAt, Is.EqualTo("police_station"));
      Assert.That(res.KnownAfter, Is.EqualTo(0.7f));
    }

    [Test]
    public void KoWakesAtTheMotel()
    {
      var res = Dr.Caught().Apply(CaughtKind.KnockedOut, Dr.Wallet(100), Dr.Bag(), Dr.At(1, 15), 0f);
      Assert.That(res.WakeAt, Is.EqualTo("motel_room_7"));
    }

    [Test]
    public void PlayerFieldsOutsideMoneyAndBagAreUntouched()
    {
      // Pistol and ammo have no Sim state yet; this pins that Caught only writes the wallet's dirty and the bag.
      var p = new PlayerState { Index = 0, SpawnId = "motel_room_7", Health = 55, Stars = 2, Known = 0.3f, PackMix = 5 };
      p.Wallet.Dirty = 900; p.Wallet.Clean = 70;
      p.Inventory.PackCapacity = 6; p.Inventory.LooseCanCapacity = 24;
      var bag = new Inventory(p.Inventory);
      bag.TryAddCans(Dr.SC, 3);
      var w = new Wallet(p.Wallet, EconomyRules.FromDefs(Dr.Defs));
      Dr.Caught().Apply(CaughtKind.Arrest, w, bag, Dr.At(1, 12), p.Known);
      Assert.That((p.SpawnId, p.Health, p.Stars, p.Known, p.PackMix), Is.EqualTo(("motel_room_7", 55, 2, 0.3f, 5)),
        "stars/known/wake are returned for Police and the caller, not written here");
      Assert.That((p.Wallet.Dirty, p.Wallet.Clean), Is.EqualTo((630L, 70L)));
      Assert.That((p.Inventory.PackCapacity, p.Inventory.LooseCanCapacity), Is.EqualTo((6, 24)));
    }

    [Test]
    public void BustedTakesOnlyTheFoundPacksAndEveryLooseCan()
    {
      var bag = Dr.Bag(); // SC×1, SC×3, BP×6 packs; 7 loose cans
      var found = new List<PackItem> { new PackItem(Dr.SC, 3), new PackItem(Dr.SC, 3), new PackItem(Dr.SC, 4) };
      var clock = Dr.At(1, 13);
      var res = Dr.Caught().Busted(Dr.Wallet(200), bag, found, clock, 0.1f);
      Assert.That(res.PacksLost, Is.EqualTo(1), "a pack listed twice or not held is not invented");
      Assert.That(res.CansLost, Is.EqualTo(7));
      Assert.That(bag.PackCount, Is.EqualTo(2));
      Assert.That(bag.LooseCans, Is.EqualTo(0));
      Assert.That(res.StarsAfter, Is.EqualTo(-1), "stars stay as they are");
      Assert.That(res.KnownAfter, Is.EqualTo(0.5f));
      Assert.That(res.WakeAt, Is.Null);
      Assert.That(clock.TotalSeconds, Is.EqualTo(Dr.Abs(1, 15)), "+2 h");
    }

    [Test]
    public void ApplyWithBustedKindIsTheBustedPath()
    {
      var clock = Dr.At(1, 13);
      var res = Dr.Caught().Apply(CaughtKind.Busted, Dr.Wallet(200), Dr.Bag(), clock, 0f);
      Assert.That(res.Kind, Is.EqualTo(CaughtKind.Busted));
      Assert.That(clock.TotalSeconds, Is.EqualTo(Dr.Abs(1, 15)));
    }

    [Test]
    public void NullWalletAndBagAreSafe()
    {
      var res = Dr.Caught().Apply(CaughtKind.Arrest, null, null, Dr.At(1, 10), 0f);
      Assert.That((res.DirtyLost, res.PacksLost, res.CansLost), Is.EqualTo((0L, 0, 0)));
    }
  }

  // ---- clock: 900 s days, skips across 06:00 and midnight, monotonic ------------------------------

  public class M1ReviewDayClockTests
  {
    [Test]
    public void NineHundredRealSecondsIsOneFullDay()
    {
      var flow = Dr.Flow();
      var clock = flow.NewClock(1, 8 * 60);
      int ticks = (int)Math.Round(900.0 * FixedTicker.DefaultHz), resets = 0;
      long prev = clock.TotalSeconds;
      for (int i = 0; i < ticks; i++)
      {
        resets += flow.TickM1(clock).Resets;
        Assert.That(clock.TotalSeconds, Is.GreaterThanOrEqualTo(prev));
        prev = clock.TotalSeconds;
      }
      Assert.That(clock.TotalSeconds, Is.EqualTo(Dr.Abs(2, 8)));
      Assert.That(resets, Is.EqualTo(1));
    }

    [Test]
    public void TickingThroughTheNightReportsEachEdgeOnce()
    {
      var flow = Dr.Flow();
      var clock = GameClock.StartAt(1, 23 * 60 + 50, 900);
      int lightsOn = 0, lightsOff = 0, passOut = 0, resets = 0;
      while (clock.TotalSeconds < Dr.Abs(2, 7))
      {
        var t = flow.TickM1(clock);
        if (t.LightsOutStarted) lightsOn++;
        if (t.LightsOutEnded) lightsOff++;
        if (t.PassOutDue) passOut++;
        resets += t.Resets;
      }
      Assert.That((lightsOn, lightsOff, passOut, resets), Is.EqualTo((1, 1, 1, 1)));
    }

    [TestCase(23, 59, 59, 10000)] [TestCase(0, 0, 0, 15000)] [TestCase(3, 0, 0, 15000)]
    [TestCase(5, 59, 59, 15000)] [TestCase(6, 0, 0, 10000)] [TestCase(14, 0, 0, 10000)]
    public void LightsOutMultiplierEdges(int hh, int mm, int ss, int bp)
    {
      Assert.That(Dr.Flow().SuspicionMulBp(Dr.At(2, hh, mm, ss)), Is.EqualTo(bp));
    }

    [TestCase(19, 59, false)] [TestCase(20, 0, true)] [TestCase(23, 59, true)] [TestCase(0, 0, true)]
    [TestCase(3, 59, true)] [TestCase(4, 0, false)] [TestCase(8, 0, false)]
    public void SleepWindowEdges(int hh, int mm, bool can)
    {
      Assert.That(Dr.Flow().CanSleep(Dr.At(2, hh, mm)), Is.EqualTo(can));
    }

    [TestCase(1, 20, 0, 2, 1)]  // 20:00 → next day 08:00, crosses midnight and 06:00
    [TestCase(1, 23, 59, 2, 1)]
    [TestCase(2, 0, 0, 2, 1)]   // after midnight → same day 08:00
    [TestCase(2, 3, 59, 2, 1)]
    public void SleepAlwaysWakesAtTheNextEightWithOneReset(int day, int hh, int mm, int wakeDay, int resets)
    {
      var rec = new DayRig.Recorder();
      var clock = Dr.At(day, hh, mm);
      var res = Dr.Flow().Sleep(clock, new[] { rec });
      Assert.That(res.Ok, Is.True);
      Assert.That(clock.TotalSeconds, Is.EqualTo(Dr.Abs(wakeDay, 8)));
      Assert.That(res.Skip.Resets, Is.EqualTo(resets));
      Assert.That(res.KnownMulBp, Is.EqualTo(5000));
      Assert.That((res.HealFull, res.Autosave), Is.EqualTo((true, true)));
      Assert.That(rec.Skips.Count, Is.EqualTo(1));
    }

    [Test]
    public void SleepOutsideTheWindowDoesNothing()
    {
      var clock = Dr.At(2, 12);
      long before = clock.TotalSeconds;
      var rec = new DayRig.Recorder();
      Assert.That(Dr.Flow().Sleep(clock, new[] { rec }).Ok, Is.False);
      Assert.That(clock.TotalSeconds, Is.EqualTo(before));
      Assert.That(rec.Skips, Is.Empty);
    }

    [Test]
    public void PassOutAtFourWakesAtElevenSameDayWithOneReset()
    {
      var clock = Dr.At(3, 4);
      var res = Dr.Flow().PassOut(clock, Dr.Wallet(300));
      Assert.That(clock.TotalSeconds, Is.EqualTo(Dr.Abs(3, 11)));
      Assert.That(res.Skip.Resets, Is.EqualTo(1));
      Assert.That(res.Skip.Cause, Is.EqualTo(SkipCause.PassOut));
    }

    // Caught +6 h and busted +2 h from various times: resets counted only when 06:00 is crossed.
    [TestCase(1, 22, 0, 6, 0)]   // 22:00 → 04:00: crosses midnight, not 06:00
    [TestCase(1, 23, 0, 6, 0)]   // 23:00 → 05:00: still before 06:00
    [TestCase(2, 1, 0, 6, 1)]    // 01:00 → 07:00
    [TestCase(2, 0, 0, 6, 1)]    // 00:00 → 06:00 exactly: (from, to] includes 06:00
    [TestCase(2, 4, 0, 2, 1)]    // busted 04:00 → 06:00
    [TestCase(2, 3, 59, 2, 0)]   // busted 03:59 → 05:59
    [TestCase(2, 6, 0, 6, 0)]    // from 06:00 exactly → 12:00: the 06:00 at the start is not counted again
    public void SkipResetCountAcrossSixAndMidnight(int day, int hh, int mm, int hours, int resets)
    {
      var flow = Dr.Flow();
      var clock = Dr.At(day, hh, mm);
      long from = clock.TotalSeconds;
      var skip = flow.SkipFor(clock, hours * GameClock.SecondsPerHour, SkipCause.Caught);
      Assert.That(skip.Seconds, Is.EqualTo(hours * GameClock.SecondsPerHour));
      int expected = DayFlow.Crossings(from, clock.TotalSeconds, 6 * 60);
      Assert.That(skip.Resets, Is.EqualTo(expected));
      Assert.That(skip.Resets, Is.EqualTo(resets));
      bool crossesSix = flow.LimitsDayAt(clock.TotalSeconds) > flow.LimitsDayAt(from);
      Assert.That(skip.Resets > 0, Is.EqualTo(crossesSix), "reset count agrees with the limits day");
    }

    [Test]
    public void LaunderCapResetsAfterAnArrestThatCrossesSix()
    {
      var w = Dr.Wallet(5000);
      var clock = Dr.At(2, 2);
      Assert.That(w.LaunderAt("snowcap_v1", clock.TotalSeconds).Ok, Is.True);
      Assert.That(w.LaunderAt("snowcap_v1", clock.TotalSeconds).Result, Is.EqualTo(MoneyResult.CapReached));
      Dr.Caught().Apply(CaughtKind.Arrest, w, null, clock, 0f); // 02:00 → 08:00
      Assert.That(w.LaunderAt("snowcap_v1", clock.TotalSeconds).Ok, Is.True);
    }

    [Test]
    public void ClockNeverMovesBackwards()
    {
      var flow = Dr.Flow();
      var clock = Dr.At(4, 12);
      long t0 = clock.TotalSeconds;
      Assert.That(flow.SkipTo(clock, t0 - 1, SkipCause.Other).Seconds, Is.EqualTo(0));
      Assert.That(flow.SkipTo(clock, long.MinValue, SkipCause.Other).Seconds, Is.EqualTo(0));
      Assert.That(flow.SkipFor(clock, -3600, SkipCause.Caught).Seconds, Is.EqualTo(0));
      Assert.That(flow.SkipFor(clock, long.MinValue, SkipCause.Caught).Seconds, Is.EqualTo(0));
      Assert.That(clock.TotalSeconds, Is.EqualTo(t0));
      Assert.That(clock.Skip(-1), Is.False);
      clock.Advance(-50);
      Assert.That(clock.TotalSeconds, Is.EqualTo(t0));
    }

    [Test]
    public void HugeSkipsSaturateAtTheClockLimitWithoutOverflow()
    {
      var flow = Dr.Flow();
      var clock = GameClock.FromSave(GameClock.MaxSeconds - 3600, 0);
      var skip = flow.SkipFor(clock, long.MaxValue, SkipCause.Caught);
      Assert.That(clock.TotalSeconds, Is.EqualTo(GameClock.MaxSeconds));
      Assert.That(skip.ToSeconds, Is.GreaterThanOrEqualTo(skip.FromSeconds));
      var again = flow.SkipFor(clock, 6 * GameClock.SecondsPerHour, SkipCause.Caught);
      Assert.That(again.Seconds, Is.EqualTo(0));
    }

    [Test]
    public void SkipsCrossingFourDoNotDoublePunish()
    {
      // Caught at 23:00 → 05:00 crosses 04:00 by skip, not by tick: no pass out on top of the arrest.
      var flow = Dr.Flow();
      var clock = Dr.At(1, 23);
      Dr.Caught().Apply(CaughtKind.Arrest, Dr.Wallet(100), null, clock, 0f);
      Assert.That(clock.TotalSeconds, Is.EqualTo(Dr.Abs(2, 5)));
      Assert.That(flow.TickM1(clock).PassOutDue, Is.False);
    }

    [Test]
    public void ManyDaysOfSleepAndCatchesStayMonotonicAndCountEveryReset()
    {
      var flow = Dr.Flow();
      var caught = new Caught(CaughtRules.FromDefs(Dr.Defs), flow);
      var clock = flow.NewClock(1, 8 * 60);
      var w = Dr.Wallet(2000);
      long start = clock.TotalSeconds, prev = start;
      int resets = 0;
      for (int i = 0; i < 2000; i++)
      {
        int step = i % 7;
        if (step == 0 && flow.CanSleep(clock)) resets += flow.Sleep(clock).Skip.Resets;
        else if (step == 3) resets += caught.Apply(CaughtKind.KnockedOut, w, null, clock, 0f).Skip.Resets;
        else if (step == 5) resets += caught.Busted(w, null, null, clock, 0f).Skip.Resets;
        else for (int k = 0; k < 900; k++) { var t = flow.TickM1(clock); resets += t.Resets; if (t.PassOutDue) resets += flow.PassOut(clock, w).Skip.Resets; }
        Assert.That(clock.TotalSeconds, Is.GreaterThanOrEqualTo(prev));
        prev = clock.TotalSeconds;
      }
      Assert.That(resets, Is.EqualTo(DayFlow.Crossings(start, clock.TotalSeconds, 6 * 60)), "no 06:00 lost or doubled");
      Assert.That(w.Dirty, Is.EqualTo(50));
    }
  }
}
