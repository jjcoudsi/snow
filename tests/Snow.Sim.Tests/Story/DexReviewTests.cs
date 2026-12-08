// M1-03 Dex review (qa-tester, test owner). Story type: Logic. Gate: BLOCKING.
// Adversarial tests for Sim/Story/Dex.cs (commit f3759c9) against GAME_PLAN 4.2 / 7.1 / 7.4, dex.json,
// docs/studio/wave3/M1-03-inputs.md and M1-01 (R1, A5, A6, G14, G16). Findings: docs/studio/wave3/M1-03.md.
// Tests [Ignore]d with an F-id are the required fixes; remove the Ignore when the fix lands.
using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Snow.Sim.Story;

namespace Snow.Sim.Tests.Story
{
  static class DexReviewRig
  {
    public static DexRig.Rig LegacyWallet(DexRig.Rig g)
    {
      g.Wallet = new Wallet(g.Wallet.State, EconomyRules.Legacy());
      return g;
    }

    public static void AssertInvariants(DexRig.Rig g, string at)
    {
      Assert.That(g.S.Owed, Is.InRange(0L, 450L), "owed cap " + at);
      Assert.That(g.S.Bond, Is.InRange(0, 100), "bond bounds " + at);
      Assert.That(g.S.PaidTotal, Is.GreaterThanOrEqualTo(0L), at);
      Assert.That(Dex.IsValid(g.S, g.Dex.Rules), Is.True, "IsValid " + at);
    }
  }

  // ---- every money path: dirty only, clean never counted or spent ------------------------------------

  public class DexReviewMoneyTests
  {
    [Test]
    public void Pay_CleanOnly_IsNoCashAndCleanUntouched()
    {
      var g = DexRig.Make(dirty: 0, clean: 10_000);
      var r = g.Dex.Pay(g.Wallet, 150, DexRig.At(1, 12), g.World, g.Events);
      Assert.That(r.Result, Is.EqualTo(DexResult.NoCash));
      Assert.That((g.Wallet.Dirty, g.Wallet.Clean, g.S.Owed, g.S.PaidTotal), Is.EqualTo((0L, 10_000L, 150L, 0L)));
    }

    [Test]
    public void Pay_PartialFromDirty_CapsAtDirtyAndNeverDipsIntoClean()
    {
      var g = DexRig.Make(dirty: 60, clean: 1000);
      var r = g.Dex.Pay(g.Wallet, 150, DexRig.At(1, 12), g.World, g.Events);
      Assert.That((r.Result, r.Paid, r.OwedAfter, r.FirstRepaid), Is.EqualTo((DexResult.Ok, 60L, 90L, false)));
      Assert.That((g.Wallet.Dirty, g.Wallet.Clean), Is.EqualTo((0L, 1000L)));
      Assert.That(g.World.HasFlag("dex_repaid"), Is.False, "a partial payment does not unlock");
    }

    [Test]
    public void Pay_WithLegacyEconomyWallet_StillNeverSpendsClean()
    {
      var g = DexReviewRig.LegacyWallet(DexRig.Make(dirty: 40, clean: 500));
      var r = g.Dex.Pay(g.Wallet, 150, DexRig.At(1, 12), g.World, g.Events);
      Assert.That((r.Paid, g.Wallet.Dirty, g.Wallet.Clean, g.S.Owed), Is.EqualTo((40L, 0L, 500L, 110L)));
      Assert.That(g.Dex.Pay(g.Wallet, 150, DexRig.At(1, 12)).Result, Is.EqualTo(DexResult.NoCash));
      Assert.That(g.Wallet.Clean, Is.EqualTo(500));
    }

    [Test]
    public void Pay_OverpayTakesOnlyWhatIsOwed()
    {
      var g = DexRig.Make(dirty: 1000);
      var r = g.Dex.Pay(g.Wallet, long.MaxValue, DexRig.At(1, 12), g.World, g.Events);
      Assert.That((r.Paid, r.OwedAfter, r.FirstRepaid), Is.EqualTo((150L, 0L, true)));
      Assert.That(g.Wallet.Dirty, Is.EqualTo(850));
      Assert.That(g.Dex.Pay(g.Wallet, 10, DexRig.At(1, 12)).Result, Is.EqualTo(DexResult.NothingOwed));
      Assert.That(g.Wallet.Dirty, Is.EqualTo(850));
    }

    [TestCase(0L), TestCase(-1L), TestCase(long.MinValue)]
    public void Pay_NonPositiveAmount_ChangesNothing(long amount)
    {
      var g = DexRig.Make(dirty: 500, clean: 500);
      var r = g.Dex.Pay(g.Wallet, amount, DexRig.At(1, 12), g.World, g.Events);
      Assert.That(r.Result, Is.EqualTo(DexResult.InvalidAmount));
      Assert.That((g.Wallet.Dirty, g.Wallet.Clean, g.S.Owed, g.S.PaidTotal), Is.EqualTo((500L, 500L, 150L, 0L)));
    }

    [Test]
    public void Pay_HugeDirty_NoOverflow()
    {
      var g = DexRig.Make(dirty: long.MaxValue);
      var r = g.Dex.Pay(g.Wallet, long.MaxValue, DexRig.At(1, 12));
      Assert.That(r.Paid, Is.EqualTo(150));
      Assert.That(g.Wallet.Dirty, Is.EqualTo(long.MaxValue - 150));
    }

    [Test]
    public void Pay_BeforeTheFront_IsNothingOwed()
    {
      var g = DexRig.Make(dirty: 500, front: false);
      Assert.That(g.Dex.Pay(g.Wallet, 50, DexRig.At(1, 12)).Result, Is.EqualTo(DexResult.NothingOwed));
      Assert.That(g.Wallet.Dirty, Is.EqualTo(500));
    }

    [Test]
    public void Pay_PartialPaymentsOff_RefusesShortPaymentAndSpendsNothing()
    {
      var rules = DexRules.FromDefs(DexRig.Defs());
      rules.PartialPayments = false;
      var g = DexRig.Make(dirty: 149, rules: rules);
      Assert.That(g.Dex.Pay(g.Wallet, 149, DexRig.At(1, 12)).Ok, Is.False);
      Assert.That((g.Wallet.Dirty, g.S.Owed), Is.EqualTo((149L, 150L)));
      g.Wallet.State.Dirty = 150;
      Assert.That(g.Dex.Pay(g.Wallet, 150, DexRig.At(1, 12)).Ok, Is.True);
      Assert.That(g.S.Owed, Is.EqualTo(0));
    }

    [Test]
    public void Pay_ManyRandomPartials_LedgerBalancesToTheDollar()
    {
      var rng = new SimRandom(7).Street;
      for (int run = 0; run < 50; run++)
      {
        var g = DexRig.Make(dirty: 0, clean: 300);
        long dirtyIn = 0;
        int guard = 0;
        while (g.S.Owed > 0 && guard++ < 500)
        {
          long add = rng.Range(0, 40);
          if (add > 0) { g.Wallet.Earn(add); dirtyIn += add; }
          long before = g.Wallet.Dirty;
          var r = g.Dex.Pay(g.Wallet, rng.Range(-5, 60), DexRig.At(1, 12), g.World, g.Events);
          Assert.That(before - g.Wallet.Dirty, Is.EqualTo(r.Paid), "dirty drops by exactly Paid");
          Assert.That(g.Wallet.Clean, Is.EqualTo(300), "clean never used");
        }
        Assert.That(g.S.Owed, Is.EqualTo(0));
        Assert.That(g.S.PaidTotal, Is.EqualTo(150));
        Assert.That(dirtyIn - g.Wallet.Dirty, Is.EqualTo(150), "exactly $150 left the wallet");
      }
    }

    [Test]
    public void BuyBag_CleanOnly_IsNoCash()
    {
      var g = DexRig.Make(dirty: 500, clean: 0);
      g.Dex.Pay(g.Wallet, 150, DexRig.At(1, 12), g.World);
      g.EmptyBag();
      g.Wallet.State.Dirty = 129; g.Wallet.State.Clean = 10_000;
      Assert.That(g.Dex.BuyBag(DexRig.SC, g.Wallet, g.Bag, DexRig.At(1, 12)), Is.EqualTo(DexResult.NoCash));
      Assert.That((g.Wallet.Dirty, g.Wallet.Clean, g.Bag.LooseCans), Is.EqualTo((129L, 10_000L, 0)));
      g.Wallet.State.Dirty = 130;
      Assert.That(g.Dex.BuyBag(DexRig.SC, g.Wallet, g.Bag, DexRig.At(1, 12)), Is.EqualTo(DexResult.Ok));
      Assert.That((g.Wallet.Dirty, g.Wallet.Clean, g.Bag.LooseCans), Is.EqualTo((0L, 10_000L, 12)));
    }

    /// <summary>F1: BuyBag spends through Wallet.TrySpend, which on a legacy-rules wallet takes the rest from
    /// clean. GAME_PLAN 7.1/7.2: Dex's bags are dirty only. Pay already caps at Dirty; BuyBag should too.</summary>
    [Test, Ignore("F1: BuyBag must check wallet.Dirty >= bagCost itself (dirty only, whatever the wallet mode)")]
    public void BuyBag_LegacyEconomyWallet_NeverSpendsClean()
    {
      var g = DexRig.Make(dirty: 500);
      g.Dex.Pay(g.Wallet, 150, DexRig.At(1, 12), g.World);
      g.EmptyBag();
      g.Wallet.State.Dirty = 50; g.Wallet.State.Clean = 500;
      DexReviewRig.LegacyWallet(g);
      Assert.That(g.Dex.BuyBag(DexRig.SC, g.Wallet, g.Bag, DexRig.At(1, 12)), Is.EqualTo(DexResult.NoCash));
      Assert.That((g.Wallet.Dirty, g.Wallet.Clean), Is.EqualTo((50L, 500L)));
    }

    [Test]
    public void TakeStreetCut_RandomPrices_SharesAreFloorHalfCappedAtOwedAndBalance()
    {
      var rng = new SimRandom(11).Street;
      var g = DexRig.Make(dirty: 0, clean: 999);
      g.Dex.Tick(DexRig.At(4, 6), g.Events);
      Assert.That(g.Dex.TakeCutActive, Is.True);
      long owed0 = g.S.Owed, shares = 0;
      long now = GameClock.AbsoluteSeconds(4, 9 * 60);
      while (g.S.Owed > 0)
      {
        long price = rng.Range(-10, 120);
        long owedBefore = g.S.Owed;
        long share = g.Dex.TakeStreetCut(price, now, g.World, g.Events);
        long expect = price <= 0 ? 0 : Math.Min(price / 2, owedBefore);
        Assert.That(share, Is.EqualTo(expect), "price " + price);
        Assert.That(share, Is.InRange(0L, Math.Max(0, price)));
        shares += share;
      }
      Assert.That(shares, Is.EqualTo(owed0));
      Assert.That(g.S.PaidTotal, Is.EqualTo(owed0));
      Assert.That((g.Wallet.Dirty, g.Wallet.Clean), Is.EqualTo((0L, 999L)), "the cut never touches the wallet");
      Assert.That(g.Dex.TakeStreetCut(1000, now), Is.EqualTo(0), "square: no more cut");
    }

    [Test]
    public void DexNeverAddsMoneyToTheWallet()
    {
      var g = DexRig.Make(dirty: 0, clean: 0);
      for (int d = 1; d <= 10; d++)
      {
        g.EmptyBag();
        var c = DexRig.At(d, 12);
        g.Dex.Tick(c, g.Events);
        g.Mercy(c);
        g.Dex.Pay(g.Wallet, 50, c, g.World, g.Events);
        g.Dex.TakeStreetCut(66, c.TotalSeconds, g.World, g.Events);
        Assert.That((g.Wallet.Dirty, g.Wallet.Clean), Is.EqualTo((0L, 0L)), "day " + d);
      }
    }
  }

  // ---- deadline: lock, Bond −10, on-time boundary ------------------------------------------------------

  public class DexReviewDeadlineTests
  {
    [Test]
    public void LateBondMinusTenOnlyOnce_AcrossSkipsMercyAndPartials()
    {
      var g = DexRig.Make(dirty: 0);
      g.Dex.Tick(DexRig.At(2, 22), g.Events);
      Assert.That(g.S.Bond, Is.EqualTo(40));
      for (int d = 3; d <= 12; d++)
      {
        g.Dex.Tick(DexRig.At(d, 6), g.Events);
        g.Dex.Tick(DexRig.At(d, 6), g.Events);
        g.Wallet.State.Dirty = 10;
        g.Dex.Pay(g.Wallet, 10, DexRig.At(d, 8), g.World, g.Events);
      }
      Assert.That(g.S.Bond, Is.EqualTo(40), "no mercy taken: only the one −10");
      Assert.That(g.S.Late, Is.True);
      Assert.That(g.Dex.ShopOpen, Is.False);
      Assert.That(g.Dex.BuyBag(DexRig.SC, g.Wallet, g.Bag, DexRig.At(12, 12)), Is.EqualTo(DexResult.ShopLocked));
    }

    [Test]
    public void LatePartialPaymentsKeepTheLockUntilSquare()
    {
      var g = DexRig.Make(dirty: 0);
      g.Dex.Tick(DexRig.At(3, 6), g.Events); // late, owed 175
      g.Wallet.State.Dirty = 174;
      g.Dex.Pay(g.Wallet, 174, DexRig.At(3, 8), g.World, g.Events);
      Assert.That((g.S.Owed, g.S.Late, g.Dex.ShopOpen), Is.EqualTo((1L, true, false)));
      g.Wallet.State.Dirty = 1;
      var r = g.Dex.Pay(g.Wallet, 1, DexRig.At(3, 8), g.World, g.Events);
      Assert.That(r.FirstRepaid, Is.True);
      Assert.That((g.S.Late, g.Dex.ShopOpen, g.S.RepaidOnTime, g.S.Bond), Is.EqualTo((false, true, false, 40)));
      g.Dex.Tick(DexRig.At(8, 6), g.Events);
      Assert.That(g.S.Owed, Is.EqualTo(0), "no vig after square");
    }

    [Test]
    public void PayOneSecondBeforeDeadline_IsOnTime()
    {
      var g = DexRig.Make(dirty: 150);
      var c = GameClock.FromSave(GameClock.AbsoluteSeconds(2, 22 * 60) - 1, 0);
      g.Dex.Tick(c, g.Events);
      g.Dex.Pay(g.Wallet, 150, c, g.World, g.Events);
      Assert.That((g.S.RepaidOnTime, g.S.Bond), Is.EqualTo((true, 60)));
    }

    /// <summary>F2a: at exactly DueAt, Tick treats the tab as late (now &gt;= DueAt) while OnSquare treats it as
    /// on time (now &lt;= DueAt). The outcome depends on whether the Runtime ticks before the payment.</summary>
    [Test, Ignore("F2: one deadline comparison for Tick and OnSquare")]
    public void PayAtTheDeadlineInstant_SameOutcomeWhetherTickRunsFirst()
    {
      var c = DexRig.At(2, 22);
      var a = DexRig.Make(dirty: 150);
      a.Dex.Pay(a.Wallet, 150, c, a.World, a.Events);
      var b = DexRig.Make(dirty: 150);
      b.Dex.Tick(c, b.Events);
      b.Dex.Pay(b.Wallet, 150, c, b.World, b.Events);
      Assert.That((b.S.RepaidOnTime, b.S.Bond), Is.EqualTo((a.S.RepaidOnTime, a.S.Bond)));
    }

    /// <summary>F2b: a payment after the deadline with no Tick in between (same frame as a time skip, or a
    /// caller that forgets to tick) is "not on time" but never takes the −10, and Tick then returns early.</summary>
    [Test, Ignore("F2: OnSquare after DueAt should apply the late rule (Late/WasLate, Bond −10) if Tick has not")]
    public void PayAfterDeadlineWithoutATick_StillCostsTheLateBond()
    {
      var g = DexRig.Make(dirty: 150);
      g.Dex.Pay(g.Wallet, 150, DexRig.At(2, 22, 30), g.World, g.Events);
      g.Dex.Tick(DexRig.At(2, 22, 31), g.Events);
      Assert.That(g.S.RepaidOnTime, Is.False);
      Assert.That(g.S.Bond, Is.EqualTo(40), "late payback −10 (GAME_PLAN 4.2)");
    }
  }

  // ---- vig and take cut --------------------------------------------------------------------------------

  public class DexReviewVigTests
  {
    [Test]
    public void VigAfterAPartialPaymentClimbsBackOnlyTo225()
    {
      var g = DexRig.Make(dirty: 100);
      g.Dex.Pay(g.Wallet, 100, DexRig.At(1, 12), g.World, g.Events); // owed 50
      long expect = 50;
      for (int d = 3; d <= 14; d++)
      {
        g.Dex.Tick(DexRig.At(d, 6), g.Events);
        expect = Math.Min(225, expect + 25);
        Assert.That(g.S.Owed, Is.EqualTo(expect), "day " + d);
      }
    }

    [Test]
    public void VigTopsUpToTheCapExactly()
    {
      var g = DexRig.Make(dirty: 0);
      g.Dex.Tick(DexRig.At(5, 6), g.Events); // 150 → 225 over 3 resets
      Assert.That(g.S.Owed, Is.EqualTo(225));
      g.Wallet.State.Dirty = 15;
      g.Dex.Pay(g.Wallet, 15, DexRig.At(5, 8), g.World, g.Events); // 210
      g.Dex.Tick(DexRig.At(6, 6), g.Events);
      Assert.That(g.S.Owed, Is.EqualTo(225), "+15 only");
    }

    [Test]
    public void NoVigWhileMercyDebtHoldsOwedAbove225()
    {
      var g = DexRig.Make(dirty: 0);
      g.Dex.Tick(DexRig.At(5, 6), g.Events);
      g.EmptyBag();
      Assert.That(g.Mercy(DexRig.At(5, 8)), Is.EqualTo(DexResult.Ok));
      Assert.That(g.S.Owed, Is.EqualTo(375));
      for (int d = 6; d <= 20; d++) g.Dex.Tick(DexRig.At(d, 6), g.Events);
      Assert.That(g.S.Owed, Is.EqualTo(375));
    }

    [Test]
    public void TakeCutCollectsMercyDebtTooUntilTotalSquare()
    {
      var g = DexRig.Make(dirty: 0);
      g.Dex.Tick(DexRig.At(5, 6), g.Events); // 225, cut on
      g.EmptyBag();
      g.Mercy(DexRig.At(5, 8)); // 375
      long now = GameClock.AbsoluteSeconds(5, 9 * 60), shares = 0;
      while (g.Dex.TakeCutActive) shares += g.Dex.TakeStreetCut(66, now, g.World, g.Events);
      Assert.That(shares, Is.EqualTo(375));
      Assert.That((g.S.Owed, g.S.FirstFrontRepaid, g.S.Late), Is.EqualTo((0L, true, false)));
    }

    [Test]
    public void TakeCutIsExactlyFromTheSecondResetAfterDue()
    {
      var g = DexRig.Make(dirty: 0);
      g.Dex.Tick(DexRig.At(4, 5, 59), g.Events);
      Assert.That(g.Dex.TakeCutActive, Is.False);
      Assert.That(g.Dex.TakeStreetCut(66, GameClock.AbsoluteSeconds(4, 5 * 60 + 59)), Is.EqualTo(0));
      g.Dex.Tick(DexRig.At(4, 6), g.Events);
      Assert.That(g.Dex.TakeCutActive, Is.True);
    }

    [Test]
    public void MercyDebtAfterFirstRepaymentHasNoDeadlineVigOrCut()
    {
      var g = DexRig.Make(dirty: 150);
      g.Dex.Pay(g.Wallet, 150, DexRig.At(1, 12), g.World, g.Events);
      g.EmptyBag();
      g.Wallet.State.Dirty = 0;
      Assert.That(g.Mercy(DexRig.At(1, 13)), Is.EqualTo(DexResult.Ok));
      for (int d = 2; d <= 30; d++) g.Dex.Tick(DexRig.At(d, 6), g.Events);
      Assert.That((g.S.Owed, g.S.Late, g.Dex.TakeCutActive, g.Dex.ShopOpen), Is.EqualTo((150L, false, false, true)));
    }
  }

  // ---- mercy front: daily limit at clean >= $130 across 06:00 ------------------------------------------

  public class DexReviewMercyLimitTests
  {
    [Test]
    public void CleanExactly130_IsLimited_129_IsNot()
    {
      var g = DexRig.Make(dirty: 0, clean: 129);
      for (int i = 0; i < 3; i++) { g.EmptyBag(); Assert.That(g.Mercy(DexRig.At(3, 8 + i)), Is.EqualTo(DexResult.Ok), "clean 129 #" + i); }
      var h = DexRig.Make(dirty: 0, clean: 130);
      h.EmptyBag();
      Assert.That(h.Mercy(DexRig.At(3, 8)), Is.EqualTo(DexResult.Ok));
      h.EmptyBag();
      Assert.That(h.Mercy(DexRig.At(3, 9)), Is.EqualTo(DexResult.LimitToday));
    }

    [Test]
    public void LimitRollsOverAt0600NotMidnight()
    {
      var g = DexRig.Make(dirty: 0, clean: 500);
      g.EmptyBag();
      Assert.That(g.Mercy(DexRig.At(3, 22, 59)), Is.EqualTo(DexResult.Ok));
      g.EmptyBag();
      Assert.That(g.Dex.MercyEligibility(g.Wallet.State, g.Bag.State, g.Stashes, GameClock.AbsoluteSeconds(4, 0)), Is.EqualTo(DexResult.LimitToday), "midnight is not the reset");
      Assert.That(g.Dex.MercyEligibility(g.Wallet.State, g.Bag.State, g.Stashes, GameClock.AbsoluteSeconds(4, 5 * 60 + 59)), Is.EqualTo(DexResult.LimitToday));
      Assert.That(g.Dex.MercyEligibility(g.Wallet.State, g.Bag.State, g.Stashes, GameClock.AbsoluteSeconds(4, 6 * 60)), Is.EqualTo(DexResult.Ok));
      Assert.That(g.Mercy(DexRig.At(4, 6, 30)), Is.EqualTo(DexResult.Away), "Dex opens 07:00");
      Assert.That(g.Mercy(DexRig.At(4, 7)), Is.EqualTo(DexResult.Ok));
    }

    [Test]
    public void FrontTakenWhileCleanLowStillCountsWhenCleanRisesSameDay()
    {
      var g = DexRig.Make(dirty: 0, clean: 0);
      g.EmptyBag();
      Assert.That(g.Mercy(DexRig.At(3, 8)), Is.EqualTo(DexResult.Ok));
      g.EmptyBag();
      g.Wallet.State.Clean = 200;
      Assert.That(g.Mercy(DexRig.At(3, 15)), Is.EqualTo(DexResult.LimitToday));
      g.Wallet.State.Clean = 129;
      Assert.That(g.Mercy(DexRig.At(3, 16)), Is.EqualTo(DexResult.Ok), "clean back under the line: no limit");
    }

    [Test]
    public void AfterAMultiDaySkipTheLimitIsFree()
    {
      var g = DexRig.Make(dirty: 0, clean: 500);
      g.EmptyBag();
      g.Mercy(DexRig.At(3, 8));
      g.EmptyBag();
      Assert.That(g.Mercy(DexRig.At(9, 8)), Is.EqualTo(DexResult.Ok));
    }

    [Test]
    public void EmptyPacksAreNotProduct_ButCanFillTheBag()
    {
      var g = DexRig.Make(dirty: 0);
      g.EmptyBag();
      for (int i = 0; i < 3; i++) g.Bag.TryAdd(new PackItem(DexRig.SC, 0));
      Assert.That(g.Eligible(DexRig.At(1, 12)), Is.EqualTo(DexResult.Ok), "mix-0 packs are not product");
      Assert.That(g.Mercy(DexRig.At(1, 12)), Is.EqualTo(DexResult.BagFull), "offered, but no room (advisory A2)");
    }

    [Test]
    public void ProductInAnUnownedStashIsIgnoredForBothTests()
    {
      var g = DexRig.Make(dirty: 0);
      g.EmptyBag();
      var s = new StashState { Id = StashState.GarageId, Owned = false };
      s.LooseCans.Add(new CanStack { ProductId = DexRig.SC, Count = 120 });
      g.Stashes.Add(s);
      Assert.That(g.Dex.MercyNetWorth(g.Wallet.State, g.Bag.State, g.Stashes), Is.EqualTo(0));
      Assert.That(g.Eligible(DexRig.At(1, 12)), Is.EqualTo(DexResult.Ok));
    }
  }

  // ---- 30 days of broke cycles: never softlock, never mint money ---------------------------------------

  public class DexReviewSoakTests
  {
    [TestCase(1UL), TestCase(2UL), TestCase(3UL), TestCase(99UL), TestCase(2026UL)]
    public void ThirtyDaysOfBrokeCycles_NeverSoftlockNeverMintMoney(ulong seed)
    {
      var rng = new SimRandom(seed).Street;
      var g = DexRig.Make(dirty: 0, clean: 0);
      var r = g.Dex.Rules;
      long earned = 0, laundered = 0, launderLoss = 0, paid = 0, cut = 0, robbed = 0;
      int offers = 0, daysOffered = 0;

      for (int day = 1; day <= 30; day++)
      {
        bool offeredToday = false;
        for (int minute = 7 * 60; minute < 23 * 60; minute += rng.Range(15, 90))
        {
          var c = DexRig.At(day, minute / 60, minute % 60);
          string at = "seed " + seed + " day " + day + " " + minute / 60 + ":" + minute % 60;
          long d0 = g.Wallet.Dirty, c0 = g.Wallet.Clean;
          g.Dex.Tick(c, g.Events);
          Assert.That((g.Wallet.Dirty, g.Wallet.Clean), Is.EqualTo((d0, c0)), "Tick touches no money " + at);

          bool broke = g.Dex.MercyNetWorth(g.Wallet.State, g.Bag.State, g.Stashes) < r.MercyNetWorthBelow;
          bool holds = Dex.HoldsProduct(g.Bag.State, g.Stashes);
          bool limited = g.Wallet.Clean >= r.MercyOncePerDayCleanAtLeast && g.S.LastMercyLimitsDay == r.LimitsDayAt(c.TotalSeconds);
          if (broke && !holds)
          {
            Assert.That(g.Eligible(c), Is.EqualTo(limited ? DexResult.LimitToday : DexResult.Ok), "softlock guard " + at);
            if (!limited)
            {
              long owed0 = g.S.Owed;
              Assert.That(g.Mercy(c), Is.EqualTo(DexResult.Ok), at);
              Assert.That((g.Wallet.Dirty, g.Wallet.Clean), Is.EqualTo((d0, c0)), "mercy gives product, not cash " + at);
              Assert.That(g.S.Owed, Is.EqualTo(Math.Min(450, owed0 + 150)), at);
              offers++; offeredToday = true;
            }
          }

          switch (rng.Range(0, 6))
          {
            case 0: // sell everything carried: 22 per can, Dex's cut first while it is on
            case 1:
              int cans = g.Bag.LooseCans + g.Bag.Items.Sum(p => p.Mix);
              g.EmptyBag();
              for (int k = 0; k < cans; k++)
              {
                long share = g.Dex.TakeStreetCut(22, c.TotalSeconds, g.World, g.Events);
                Assert.That(share, Is.InRange(0L, 11L));
                cut += share;
                if (22 - share > 0) { g.Wallet.Earn(22 - share); earned += 22 - share; }
              }
              break;
            case 2: // pay Dex something
              long before = g.Wallet.Dirty;
              var pr = g.Dex.Pay(g.Wallet, rng.Range(1, 300), c, g.World, g.Events);
              Assert.That(before - g.Wallet.Dirty, Is.EqualTo(pr.Paid), at);
              Assert.That(g.Wallet.Clean, Is.EqualTo(c0), "pay never spends clean " + at);
              paid += pr.Paid;
              break;
            case 3: // launder some dirty at 0.8
              long lin = Math.Min(g.Wallet.Dirty, rng.Range(0, 200));
              long lout = lin * 8 / 10;
              g.Wallet.State.Dirty -= lin; g.Wallet.State.Clean += lout;
              laundered += lin; launderLoss += lin - lout;
              break;
            case 4: // robbed: lose carried product and dirty
              robbed += g.Wallet.Dirty;
              g.Wallet.State.Dirty = 0;
              g.EmptyBag();
              break;
            default: break; // idle
          }
          DexReviewRig.AssertInvariants(g, at);
          Assert.That(g.S.PaidTotal, Is.EqualTo(paid + cut), "PaidTotal = payments + cut " + at);
          Assert.That(g.Wallet.Dirty + g.Wallet.Clean, Is.EqualTo(earned - launderLoss - paid - robbed), "no money from nowhere " + at);
        }

        // whatever happened today, a broke player with nothing is offered a front at Dex's next opening
        g.EmptyBag();
        g.Wallet.State.Dirty = Math.Min(g.Wallet.Dirty, 129);
        robbed = earned - launderLoss - paid - g.Wallet.Dirty - g.Wallet.Clean; // re-anchor after the forced loss
        var morning = DexRig.At(day + 1, 7);
        g.Dex.Tick(morning, g.Events);
        Assert.That(g.Eligible(morning), Is.EqualTo(DexResult.Ok), "next morning offer, seed " + seed + " day " + day);
        if (offeredToday) daysOffered++;
      }
      Assert.That(offers, Is.GreaterThan(10), "the soak exercised the mercy path");
      Assert.That(daysOffered, Is.GreaterThan(5));
    }
  }

  // ---- Bond bounds ---------------------------------------------------------------------------------------

  public class DexReviewBondTests
  {
    [Test]
    public void AddBondExtremesClampWithoutOverflow()
    {
      var g = DexRig.Make();
      g.Dex.AddBond(int.MaxValue);
      Assert.That(g.S.Bond, Is.EqualTo(100));
      g.Dex.AddBond(int.MinValue);
      Assert.That(g.S.Bond, Is.EqualTo(0));
      g.Dex.AddBond(0);
      Assert.That(g.S.Bond, Is.EqualTo(0));
    }

    [Test]
    public void OnTimeBonusAt95CapsAt100()
    {
      var g = DexRig.Make(dirty: 150);
      g.S.Bond = 95;
      g.Dex.Pay(g.Wallet, 150, DexRig.At(1, 12), g.World, g.Events);
      Assert.That(g.S.Bond, Is.EqualTo(100));
    }

    [Test]
    public void LateAndManyMercyFrontsFloorAtZero()
    {
      var g = DexRig.Make(dirty: 0);
      g.S.Bond = 12;
      g.Dex.Tick(DexRig.At(2, 22), g.Events);
      Assert.That(g.S.Bond, Is.EqualTo(2));
      for (int i = 0; i < 5; i++) { g.EmptyBag(); g.Mercy(DexRig.At(3, 8 + i)); }
      Assert.That(g.S.Bond, Is.EqualTo(0));
      Assert.That(g.S.MercyCount, Is.EqualTo(5));
    }

    [Test]
    public void FirstMercyIsFreeOfBondThenMinusFiveEach()
    {
      var g = DexRig.Make(dirty: 0);
      var seen = new List<int>();
      for (int i = 0; i < 4; i++) { g.EmptyBag(); g.Mercy(DexRig.At(1, 9 + i)); seen.Add(g.S.Bond); }
      Assert.That(seen, Is.EqualTo(new[] { 50, 45, 40, 35 }));
    }

    [TestCase(-1), TestCase(101), TestCase(int.MinValue), TestCase(int.MaxValue)]
    public void IsValidRejectsBondOutOfRange(int bond)
    {
      var g = DexRig.Make();
      g.S.Bond = bond;
      Assert.That(Dex.IsValid(g.S, g.Dex.Rules), Is.False);
    }

    [Test]
    public void IsValidRejectsOwedAboveCapOrNegative()
    {
      var g = DexRig.Make();
      g.S.Owed = 451;
      Assert.That(Dex.IsValid(g.S, g.Dex.Rules), Is.False);
      g.S.Owed = -1;
      Assert.That(Dex.IsValid(g.S, g.Dex.Rules), Is.False);
    }
  }
}
