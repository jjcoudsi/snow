// M1-03: Dex (GAME_PLAN 4.2, 7.4; dex.json; M1-03-inputs.md): opening front, payback, deadline / vig /
// lost supply / take cut, mercy front (softlock guard, $450 cap, one-per-day while clean >= $130), Bond,
// stage-2 gate hook and beat flags.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Snow.Sim.Story;

namespace Snow.Sim.Tests.Story
{
  static class DexRig
  {
    public const string SC = "street_cut", BP = "beach_powder";
    static GameDefs _defs;
    public static GameDefs Defs() => _defs ??= DefsLoader.Load(Snow.Sim.Tests.Core.TuningTests.ReadData);

    public static GameClock At(int day, int hour, int minute = 0) =>
      GameClock.FromSave(GameClock.AbsoluteSeconds(day, hour * 60 + minute), 0);

    public sealed class Rig
    {
      public Dex Dex;
      public DexState S => Dex.State;
      public Wallet Wallet;
      public Inventory Bag;
      public WorldState World = new WorldState();
      public EventQueue Events = new EventQueue();
      public List<StashState> Stashes => World.Stashes;
      public List<SimEvent> Drain() { var l = new List<SimEvent>(); Events.Drain(l); return l; }
      public void EmptyBag() { Bag.State.Packs.Clear(); Bag.State.LooseCans.Clear(); }
      public DexResult Mercy(GameClock c) => Dex.TakeMercyFront(Wallet, Bag, Stashes, c, Events);
      public DexResult Eligible(GameClock c) => Dex.MercyEligibility(Wallet.State, Bag.State, Stashes, c.TotalSeconds);
    }

    /// <summary>Fresh rig; the opening front is given on Day 1 at 08:30 unless front is false.</summary>
    /// <summary>Payment-mechanics rigs pay on Day 1; the M1-24 "no payback before Day 2 13:00" window has its
    /// own tests (DexTests.PaybackWindow*, M1RunTests.DexRefusesPaymentBeforePaybackTime).</summary>
    public static DexRules PayAnyTime(DexRules r) { r.PaybackFromDay = 0; r.PaybackFromMinute = 0; return r; }

    public static Rig Make(long dirty = 200, long clean = 0, bool front = true, DexRules rules = null)
    {
      var defs = Defs();
      var econ = EconomyRules.FromDefs(defs);
      var r = rules ?? PayAnyTime(DexRules.FromDefs(defs));
      var rig = new Rig
      {
        Dex = new Dex(Dex.NewState(r), r, econ),
        Wallet = new Wallet(new WalletState { Dirty = dirty, Clean = clean, LimitsDay = 1 }, econ),
        Bag = new Inventory(new InventoryState { PackCapacity = 6, LooseCanCapacity = 24 }),
      };
      rig.World.Stashes.Add(new StashState { Id = StashState.MotelId, Owned = true });
      if (front) Assert.That(rig.Dex.GiveFront(rig.Bag, At(1, 8, 30), rig.Events), Is.EqualTo(DexResult.Ok));
      return rig;
    }
  }

  public class DexDataTests
  {
    [Test]
    public void RulesComeFromDexJson()
    {
      Assert.That(DexRig.Defs().Ok, Is.True, string.Join("\n", DexRig.Defs().Errors));
      var r = DexRules.FromDefs(DexRig.Defs());
      Assert.That((r.OpenMinute, r.CloseMinute, r.ResetMinute), Is.EqualTo((7 * 60, 23 * 60, 6 * 60)));
      Assert.That((r.FrontProduct, r.FrontPacks, r.FrontMix, r.FrontOwed), Is.EqualTo((DexRig.SC, 4, 3, 150L)));
      Assert.That((r.DueDay, r.DueMinute, r.Remind1Bp, r.Remind2Bp), Is.EqualTo((2, 22 * 60, 5000, 9000)));
      Assert.That((r.LateBond, r.VigPerReset, r.VigOwedCap, r.TakeCutFromReset, r.TakeCutBp), Is.EqualTo((-10, 25L, 225L, 2, 5000)));
      Assert.That(r.OnTimeBond, Is.EqualTo(10));
      Assert.That(r.Unlocks, Is.EquivalentTo(new[] { "beach_powder", "brenda", "old_walt", "lefty" }));
      Assert.That((r.MercyNetWorthBelow, r.MercyCountsClean, r.MercyOwedAdd, r.MercyOwedCap), Is.EqualTo((130L, false, 150L, 450L)));
      Assert.That((r.MercyBondLossFromNth, r.MercyBondLoss), Is.EqualTo((2, -5)));
      Assert.That(r.MercyOncePerDayCleanAtLeast, Is.EqualTo(130), "data key or the code default");
      Assert.That((r.BondStart, r.BondMin, r.BondMax), Is.EqualTo((50, 0, 100)));
    }

    [Test]
    public void ResetsBetweenCountsSixAmInstants()
    {
      var r = new DexRules();
      long due = GameClock.AbsoluteSeconds(2, 22 * 60);
      Assert.That(r.ResetsBetween(due, GameClock.AbsoluteSeconds(3, 6 * 60) - 1), Is.EqualTo(0));
      Assert.That(r.ResetsBetween(due, GameClock.AbsoluteSeconds(3, 6 * 60)), Is.EqualTo(1));
      Assert.That(r.ResetsBetween(due, GameClock.AbsoluteSeconds(5, 12 * 60)), Is.EqualTo(3));
      Assert.That(r.ResetsBetween(GameClock.AbsoluteSeconds(3, 6 * 60), GameClock.AbsoluteSeconds(3, 6 * 60)), Is.EqualTo(0));
      Assert.That(r.LimitsDayAt(GameClock.AbsoluteSeconds(3, 5 * 60 + 59)), Is.EqualTo(2));
      Assert.That(r.LimitsDayAt(GameClock.AbsoluteSeconds(3, 6 * 60)), Is.EqualTo(3));
    }
  }

  public class DexFrontTests
  {
    [Test]
    public void OpeningFrontGivesFourPrePackedPacksAndOwes150DueDay2At2200()
    {
      var g = DexRig.Make();
      Assert.That(g.Bag.Items.Count, Is.EqualTo(4));
      Assert.That(g.Bag.Items.All(p => p.ProductId == DexRig.SC && p.Mix == 3), Is.True);
      Assert.That(g.S.Owed, Is.EqualTo(150));
      Assert.That(g.S.DueAt, Is.EqualTo(GameClock.AbsoluteSeconds(2, 22 * 60)));
      Assert.That(g.Drain().Any(e => e.Kind == SimEventKind.Note && e.Text == "note.dex.front" && e.Value == 150), Is.True);
      Assert.That(g.Dex.GiveFront(g.Bag, DexRig.At(1, 9), g.Events), Is.EqualTo(DexResult.AlreadyGiven));
      Assert.That(g.S.Owed, Is.EqualTo(150), "a second opening front adds nothing");
    }

    [Test]
    public void FrontGivenLateStillGetsANextDayDeadline()
    {
      var g = DexRig.Make(front: false);
      Assert.That(g.Dex.GiveFront(g.Bag, DexRig.At(3, 9)), Is.EqualTo(DexResult.Ok));
      Assert.That(g.S.DueAt, Is.EqualTo(GameClock.AbsoluteSeconds(4, 22 * 60)));
    }

    [Test]
    public void FrontNeedsPackRoom()
    {
      var g = DexRig.Make(front: false);
      for (int i = 0; i < 3; i++) g.Bag.TryAdd(new PackItem(DexRig.SC, 1));
      Assert.That(g.Dex.GiveFront(g.Bag, DexRig.At(1, 9)), Is.EqualTo(DexResult.BagFull));
      Assert.That(g.S.FrontGiven, Is.False);
      Assert.That(g.S.Owed, Is.EqualTo(0));
    }
  }

  public class DexPaybackTests
  {
    [Test]
    public void PartialThenFullPaymentOnTimeUnlocksAndGivesBond()
    {
      var g = DexRig.Make(dirty: 200, clean: 500);
      var c = DexRig.At(1, 14);
      var p1 = g.Dex.Pay(g.Wallet, 50, c, g.World, g.Events);
      Assert.That((p1.Result, p1.Paid, p1.OwedAfter, p1.FirstRepaid), Is.EqualTo((DexResult.Ok, 50L, 100L, false)));
      Assert.That(g.S.FirstFrontRepaid, Is.False);
      Assert.That(g.Dex.SellsBag(DexRig.BP), Is.False, "Beach Powder bags open on payback");
      var p2 = g.Dex.Pay(g.Wallet, 1000, c, g.World, g.Events);
      Assert.That((p2.Paid, p2.OwedAfter, p2.FirstRepaid), Is.EqualTo((100L, 0L, true)));
      Assert.That(g.Wallet.Dirty, Is.EqualTo(50));
      Assert.That(g.Wallet.Clean, Is.EqualTo(500), "Dex takes dirty only");
      Assert.That(g.S.RepaidOnTime, Is.True);
      Assert.That(g.S.Bond, Is.EqualTo(60), "on time +10");
      Assert.That(g.World.HasFlag("dex_repaid"), Is.True);
      Assert.That(g.Dex.ShopOpen, Is.True);
      Assert.That(g.Drain().Any(e => e.Text == "note.dex.paid"), Is.True);
      Assert.That(g.Dex.Pay(g.Wallet, 10, c).Result, Is.EqualTo(DexResult.NothingOwed));
    }

    [Test]
    public void PayNeedsDexHoursAndDirtyCash()
    {
      var g = DexRig.Make(dirty: 0, clean: 300);
      Assert.That(g.Dex.Pay(g.Wallet, 50, DexRig.At(1, 23, 30)).Result, Is.EqualTo(DexResult.Away));
      Assert.That(g.Dex.Pay(g.Wallet, 50, DexRig.At(2, 6, 59)).Result, Is.EqualTo(DexResult.Away));
      Assert.That(g.Dex.Pay(g.Wallet, 50, DexRig.At(2, 7)).Result, Is.EqualTo(DexResult.NoCash));
      Assert.That(g.Dex.Pay(g.Wallet, 0, DexRig.At(2, 7)).Result, Is.EqualTo(DexResult.InvalidAmount));
      Assert.That((g.S.Owed, g.Wallet.Clean), Is.EqualTo((150L, 300L)));
    }

    [Test]
    public void PaybackWindow_NothingBeforeDayTwoOnePm_StreetCutBagsFromTheFront()
    {
      var g = DexRig.Make(dirty: 600, rules: DexRules.FromDefs(DexRig.Defs()));
      Assert.That(g.Dex.Pay(g.Wallet, 50, DexRig.At(1, 14), g.World, g.Events).Result, Is.EqualTo(DexResult.TooEarly));
      Assert.That(g.Dex.Pay(g.Wallet, 50, DexRig.At(2, 6, 59), g.World, g.Events).Result, Is.EqualTo(DexResult.Away));
      Assert.That(g.Dex.Pay(g.Wallet, 50, DexRig.At(2, 12, 59), g.World, g.Events).Result, Is.EqualTo(DexResult.TooEarly));
      Assert.That(g.Dex.Pay(g.Wallet, 50, DexRig.At(2, 13), g.World, g.Events).Result, Is.EqualTo(DexResult.Ok));
      g.EmptyBag();
      Assert.That(g.Dex.BuyBag(DexRig.SC, g.Wallet, g.Bag, DexRig.At(2, 14)), Is.EqualTo(DexResult.Ok), "Street Cut: from the front");
      Assert.That(g.Dex.BuyBag(DexRig.BP, g.Wallet, g.Bag, DexRig.At(2, 14)), Is.EqualTo(DexResult.ShopLocked));
    }

    [Test]
    public void ShopSellsBagsAfterPaybackForWholesaleDirty()
    {
      var g = DexRig.Make(dirty: 600);
      var c = DexRig.At(1, 14);
      g.EmptyBag();
      Assert.That(g.Dex.BuyBag(DexRig.BP, g.Wallet, g.Bag, c), Is.EqualTo(DexResult.ShopLocked), "Beach Powder waits for payback");
      g.Dex.Pay(g.Wallet, 150, c, g.World);
      Assert.That(g.Dex.BuyBag(DexRig.BP, g.Wallet, g.Bag, c, g.Events), Is.EqualTo(DexResult.Ok));
      Assert.That(g.Wallet.Dirty, Is.EqualTo(600 - 150 - 300));
      Assert.That(g.Bag.LooseCansOf(DexRig.BP), Is.EqualTo(12));
      Assert.That(g.Dex.BuyBag(DexRig.SC, g.Wallet, g.Bag, DexRig.At(1, 23, 30)), Is.EqualTo(DexResult.Away));
      Assert.That(g.Dex.BuyBag("nope", g.Wallet, g.Bag, c), Is.EqualTo(DexResult.UnknownProduct));
    }
  }

  public class DexDeadlineTests
  {
    [Test]
    public void RemindersAtHalfAndNinetyPercentOfTheTimeLeft()
    {
      var g = DexRig.Make();
      g.Drain();
      long front = GameClock.AbsoluteSeconds(1, 8 * 60 + 30), due = GameClock.AbsoluteSeconds(2, 22 * 60);
      g.Dex.Tick(GameClock.FromSave(front + (due - front) / 2 - 1, 0), g.Events);
      Assert.That(g.Drain(), Is.Empty);
      g.Dex.Tick(GameClock.FromSave(front + (due - front) / 2, 0), g.Events);
      Assert.That(g.Drain().Select(e => e.Text), Is.EqualTo(new[] { "dex.debt.remind50" }));
      g.Dex.Tick(GameClock.FromSave(front + (due - front) * 9 / 10, 0), g.Events);
      Assert.That(g.Drain().Select(e => e.Text), Is.EqualTo(new[] { "dex.debt.remind90" }));
      g.Dex.Tick(GameClock.FromSave(due - 1, 0), g.Events);
      Assert.That(g.Drain(), Is.Empty);
    }

    [Test]
    public void DeadlineLocksBagsAndCostsBondOnce()
    {
      var g = DexRig.Make();
      g.Dex.Tick(DexRig.At(2, 21, 59), g.Events);
      Assert.That(g.S.Late, Is.False);
      g.Dex.Tick(DexRig.At(2, 22), g.Events);
      Assert.That(g.S.Late, Is.True);
      Assert.That(g.S.Bond, Is.EqualTo(40));
      Assert.That(g.Drain().Any(e => e.Text == "dex.debt.late"), Is.True);
      g.Dex.Tick(DexRig.At(2, 22, 30), g.Events);
      Assert.That(g.S.Bond, Is.EqualTo(40), "the deadline hits Bond once");
      Assert.That(g.Dex.ShopOpen, Is.False);
      Assert.That(g.Dex.IsSelling(DexRig.At(2, 22, 30)), Is.False, "lost supply");
    }

    [Test]
    public void VigEachSixAmCappedAt225AndTakeCutFromTheSecondReset()
    {
      var g = DexRig.Make();
      g.Dex.Tick(DexRig.At(2, 22), g.Events);
      Assert.That(g.S.Owed, Is.EqualTo(150));
      g.Dex.Tick(DexRig.At(3, 5, 59), g.Events);
      Assert.That(g.S.Owed, Is.EqualTo(150));
      g.Dex.Tick(DexRig.At(3, 6), g.Events);
      Assert.That(g.S.Owed, Is.EqualTo(175));
      Assert.That(g.Dex.TakeCutActive, Is.False);
      g.Dex.Tick(DexRig.At(4, 6), g.Events);
      Assert.That(g.S.Owed, Is.EqualTo(200));
      Assert.That(g.Dex.TakeCutActive, Is.True);
      Assert.That(g.Drain().Any(e => e.Text == "dex.debt.cut"), Is.True);
      g.Dex.Tick(DexRig.At(5, 6), g.Events);
      g.Dex.Tick(DexRig.At(6, 6), g.Events);
      g.Dex.Tick(DexRig.At(9, 12), g.Events);
      Assert.That(g.S.Owed, Is.EqualTo(225), "vig stops at $225");
    }

    [Test]
    public void ATimeSkipAppliesTheSameVigAsTickingThrough()
    {
      var a = DexRig.Make();
      var b = DexRig.Make();
      for (int d = 2; d <= 5; d++) for (int h = 0; h < 24; h++) a.Dex.Tick(DexRig.At(d, h), a.Events);
      b.Dex.Tick(DexRig.At(5, 23), b.Events);
      Assert.That((b.S.Owed, b.S.ResetsSinceDue, b.S.Bond, b.S.Late), Is.EqualTo((a.S.Owed, a.S.ResetsSinceDue, a.S.Bond, a.S.Late)));
      Assert.That(b.S.Owed, Is.EqualTo(225));
    }

    [Test]
    public void TakeCutHalvesStreetSalesUntilSquareThenUnlocksWithoutOnTimeBond()
    {
      var g = DexRig.Make();
      g.Dex.Tick(DexRig.At(4, 6), g.Events); // late, 2 resets → owed 200, cut on
      Assert.That(g.S.Owed, Is.EqualTo(200));
      long now = GameClock.AbsoluteSeconds(4, 9 * 60);
      Assert.That(g.Dex.TakeStreetCut(66, now, g.World, g.Events), Is.EqualTo(33));
      Assert.That(g.Dex.TakeStreetCut(29, now, g.World, g.Events), Is.EqualTo(14), "floor of 50%");
      Assert.That(g.S.Owed, Is.EqualTo(153));
      while (g.S.Owed > 0) g.Dex.TakeStreetCut(400, now, g.World, g.Events);
      Assert.That(g.S.PaidTotal, Is.EqualTo(200));
      Assert.That(g.S.FirstFrontRepaid, Is.True, "late repayment still unlocks (G14)");
      Assert.That(g.S.RepaidOnTime, Is.False);
      Assert.That(g.S.Bond, Is.EqualTo(40), "−10 late, no +10");
      Assert.That(g.S.Late, Is.False);
      Assert.That(g.Dex.TakeCutActive, Is.False);
      Assert.That(g.Dex.TakeStreetCut(66, now), Is.EqualTo(0));
      Assert.That(g.World.HasFlag("dex_repaid"), Is.True);
      Assert.That(g.Dex.ShopOpen, Is.True);
      Assert.That(g.Drain().Any(e => e.Text == "dex.debt.square"), Is.True);
    }

    [Test]
    public void NoCutBeforeTheSecondResetOrWhenNotLate()
    {
      var g = DexRig.Make();
      Assert.That(g.Dex.TakeStreetCut(66, GameClock.AbsoluteSeconds(1, 12 * 60)), Is.EqualTo(0));
      g.Dex.Tick(DexRig.At(3, 6), g.Events);
      Assert.That(g.Dex.TakeStreetCut(66, GameClock.AbsoluteSeconds(3, 7 * 60)), Is.EqualTo(0));
    }

    [Test]
    public void D1_PayingTheOpening150ByTheDeadlineIsOnTimeEvenWithMercyDebt()
    {
      var g = DexRig.Make(dirty: 0);
      g.EmptyBag();
      Assert.That(g.Mercy(DexRig.At(1, 12)), Is.EqualTo(DexResult.Ok));
      Assert.That((g.S.Owed, g.S.OpeningOwed), Is.EqualTo((300L, 150L)));
      g.Wallet.State.Dirty = 150;
      var p = g.Dex.Pay(g.Wallet, 150, DexRig.At(2, 21), g.World, g.Events);
      Assert.That(p.FirstRepaid, Is.False, "the whole tab must reach $0 for the unlocks");
      Assert.That((g.S.RepaidOnTime, g.S.Bond, g.S.OpeningOwed), Is.EqualTo((true, 60, 0L)));
      g.Dex.Tick(DexRig.At(6, 12), g.Events);
      Assert.That((g.S.Late, g.S.Owed, g.Dex.TakeCutActive, g.S.Bond), Is.EqualTo((false, 150L, false, 60)), "mercy debt has no deadline, vig or cut");
      Assert.That(g.Dex.SellsBag(DexRig.BP), Is.False);
      g.Wallet.State.Dirty = 150;
      Assert.That(g.Dex.Pay(g.Wallet, 150, DexRig.At(6, 12), g.World).FirstRepaid, Is.True);
      Assert.That(g.S.Bond, Is.EqualTo(60), "on-time bonus once");
    }

    [Test]
    public void RepaidOnTimeStopsTheDeadline()
    {
      var g = DexRig.Make();
      g.Dex.Pay(g.Wallet, 150, DexRig.At(2, 21, 59), g.World);
      g.Dex.Tick(DexRig.At(6, 12), g.Events);
      Assert.That((g.S.Late, g.S.Owed, g.S.Bond), Is.EqualTo((false, 0L, 60)));
    }
  }

  public class DexMercyTests
  {
    static readonly int[] Hours = { 7, 12, 22 };

    /// <summary>Done bar: broke (net worth &lt; $130 without clean) and no product → Dex always fronts again,
    /// whatever the tab, lateness, Bond, mercy count or time of day in his hours; clean below the limit line.</summary>
    [Test]
    public void SoftlockGuard_BrokeAndNoProduct_FrontAlwaysOffered()
    {
      var rng = new SimRandom(42).Street;
      var g = DexRig.Make(dirty: 0);
      int day = 1;
      for (int i = 0; i < 400; i++)
      {
        g.EmptyBag();
        g.Wallet.State.Dirty = rng.Range(0, 130);
        g.Wallet.State.Clean = rng.Range(0, 130);
        if (i % 7 == 0) day++;
        var c = DexRig.At(day, Hours[i % Hours.Length], rng.Range(0, 60));
        g.Dex.Tick(c, g.Events);
        Assert.That(g.Eligible(c), Is.EqualTo(DexResult.Ok), "iteration " + i);
        Assert.That(g.Mercy(c), Is.EqualTo(DexResult.Ok), "iteration " + i);
        Assert.That(g.Dex.Bag_HasProduct(g.Bag), Is.True);
        Assert.That(g.S.Owed, Is.LessThanOrEqualTo(450));
      }
      Assert.That(g.S.Late, Is.True, "covered the late tab too");
      Assert.That(g.S.Bond, Is.EqualTo(0), "Bond clamps at 0");
    }

    [Test]
    public void SoftlockGuard_WithCleanCashItIsOfferedAtLeastOncePerDay()
    {
      var g = DexRig.Make(dirty: 0, clean: 5000);
      for (int day = 1; day <= 30; day++)
      {
        g.EmptyBag();
        var c = DexRig.At(day, 7);
        Assert.That(g.Mercy(c), Is.EqualTo(DexResult.Ok), "day " + day);
        g.EmptyBag();
        Assert.That(g.Mercy(DexRig.At(day, 22, 59)), Is.EqualTo(DexResult.LimitToday), "day " + day);
      }
    }

    [Test]
    public void CleanCashIsLeftOutOfNetWorth()
    {
      var g = DexRig.Make(dirty: 100, clean: 10_000);
      g.EmptyBag();
      Assert.That(g.Dex.MercyNetWorth(g.Wallet.State, g.Bag.State, g.Stashes), Is.EqualTo(100));
      Assert.That(g.Eligible(DexRig.At(1, 12)), Is.EqualTo(DexResult.Ok));
    }

    [Test]
    public void NetWorthCountsWholesaleOfCarriedAndStashedProductFlooredOnce()
    {
      var g = DexRig.Make(dirty: 97);
      g.EmptyBag();
      g.Bag.TryAdd(new PackItem(DexRig.SC, 3));                         // 3 × 130/12 = 32.5
      g.Stashes[0].LooseCans.Add(new CanStack { ProductId = DexRig.SC, Count = 1 }); // 10.833
      Assert.That(g.Dex.MercyNetWorth(g.Wallet.State, g.Bag.State, g.Stashes), Is.EqualTo(97 + 43));
      Assert.That(g.Eligible(DexRig.At(1, 12)), Is.EqualTo(DexResult.HasProduct));
      g.EmptyBag();
      Assert.That(g.Eligible(DexRig.At(1, 12)), Is.EqualTo(DexResult.HasProduct), "stashed product counts as held");
      g.Stashes[0].LooseCans.Clear();
      Assert.That(g.Eligible(DexRig.At(1, 12)), Is.EqualTo(DexResult.Ok));
    }

    [Test]
    public void NotBrokeAt130DirtyButAPartialPaymentGetsYouOut()
    {
      var g = DexRig.Make(dirty: 140);
      g.EmptyBag();
      var c = DexRig.At(1, 12);
      Assert.That(g.Eligible(c), Is.EqualTo(DexResult.NotBroke));
      g.Wallet.State.Dirty = 130;
      Assert.That(g.Eligible(c), Is.EqualTo(DexResult.NotBroke));
      g.Dex.Pay(g.Wallet, 20, c, g.World);
      Assert.That(g.Eligible(c), Is.EqualTo(DexResult.Ok), "M1-01 A6");
    }

    [Test]
    public void NoMercyBeforeTheOpeningFrontOrOutsideHours()
    {
      var g = DexRig.Make(dirty: 0, front: false);
      Assert.That(g.Eligible(DexRig.At(1, 12)), Is.EqualTo(DexResult.NotYet));
      var h = DexRig.Make(dirty: 0);
      h.EmptyBag();
      Assert.That(h.Mercy(DexRig.At(1, 23, 0)), Is.EqualTo(DexResult.Away));
      Assert.That(h.Mercy(DexRig.At(2, 3)), Is.EqualTo(DexResult.Away));
      Assert.That(h.Eligible(DexRig.At(2, 3)), Is.EqualTo(DexResult.Ok), "offered as soon as he is back at 07:00");
    }

    [Test]
    public void OwedNeverPasses450AndFrontsPastTheCapAreFree()
    {
      var g = DexRig.Make(dirty: 0);
      var c = DexRig.At(1, 12);
      var adds = new List<long>();
      for (int i = 0; i < 4; i++)
      {
        g.EmptyBag();
        long before = g.S.Owed;
        Assert.That(g.Mercy(c), Is.EqualTo(DexResult.Ok));
        adds.Add(g.S.Owed - before);
        Assert.That(g.Bag.PackCount, Is.EqualTo(4), "the bag is always handed over");
      }
      Assert.That(adds, Is.EqualTo(new long[] { 150, 150, 0, 0 }));
      Assert.That(g.S.Owed, Is.EqualTo(450));
      Assert.That(g.Drain().Where(e => e.Kind == SimEventKind.Text).Select(e => e.Text),
        Is.EqualTo(new[] { "dex.mercy.01", "dex.mercy.02", "dex.mercy.cap", "dex.mercy.cap" }));
    }

    [Test]
    public void PartialAddUpToTheCap()
    {
      var g = DexRig.Make(dirty: 0);
      g.Dex.Tick(DexRig.At(3, 6), g.Events); // late: 175
      g.EmptyBag();
      g.Mercy(DexRig.At(3, 7));                // 325
      g.EmptyBag();
      g.Mercy(DexRig.At(3, 8));                // 450 (+125)
      Assert.That(g.S.Owed, Is.EqualTo(450));
      g.Dex.Tick(DexRig.At(4, 6), g.Events);
      Assert.That(g.S.Owed, Is.EqualTo(450), "vig never adds above $225 and never past the cap");
    }

    [Test]
    public void OnePerDayOnlyWhileCleanIsAtLeast130()
    {
      var g = DexRig.Make(dirty: 0, clean: 129);
      var c = DexRig.At(1, 12);
      g.EmptyBag(); Assert.That(g.Mercy(c), Is.EqualTo(DexResult.Ok));
      g.EmptyBag(); Assert.That(g.Mercy(c), Is.EqualTo(DexResult.Ok), "clean $129: no limit");
      g.Wallet.State.Clean = 130;
      g.EmptyBag();
      Assert.That(g.Mercy(DexRig.At(1, 22)), Is.EqualTo(DexResult.LimitToday));
      Assert.That(g.Mercy(DexRig.At(2, 7)), Is.EqualTo(DexResult.Ok), "a new limits day after 06:00");
      g.EmptyBag();
      Assert.That(g.Mercy(DexRig.At(2, 7, 1)), Is.EqualTo(DexResult.LimitToday));
    }

    [Test]
    public void LimitUsesTheCodeDefaultWhenTheDataKeyIsMissing()
    {
      var r = new DexRules();
      Assert.That(r.MercyOncePerDayCleanAtLeast, Is.EqualTo(130));
    }

    [Test]
    public void MercyStillWorksWhileLate()
    {
      var g = DexRig.Make(dirty: 0);
      g.Dex.Tick(DexRig.At(4, 6), g.Events);
      Assert.That(g.Dex.ShopOpen, Is.False);
      g.EmptyBag();
      Assert.That(g.Mercy(DexRig.At(4, 8)), Is.EqualTo(DexResult.Ok));
    }
  }

  public class DexBondTests
  {
    [Test]
    public void BondPerGamePlan42()
    {
      var g = DexRig.Make(dirty: 0);
      Assert.That(g.S.Bond, Is.EqualTo(50), "start 50");
      var c = DexRig.At(1, 12);
      g.EmptyBag(); g.Mercy(c);
      Assert.That(g.S.Bond, Is.EqualTo(50), "first mercy front is free");
      g.EmptyBag(); g.Mercy(c);
      Assert.That(g.S.Bond, Is.EqualTo(45), "−5 from the second");
      g.EmptyBag(); g.Mercy(c);
      Assert.That(g.S.Bond, Is.EqualTo(40));
      g.Dex.Tick(DexRig.At(2, 22), g.Events);
      Assert.That(g.S.Bond, Is.EqualTo(30), "late −10");

      var onTime = DexRig.Make();
      onTime.Dex.Pay(onTime.Wallet, 150, DexRig.At(2, 21), onTime.World);
      Assert.That(onTime.S.Bond, Is.EqualTo(60), "repaid on time +10");
    }

    [Test]
    public void BondClampsToRange()
    {
      var g = DexRig.Make();
      g.Dex.AddBond(500);
      Assert.That(g.S.Bond, Is.EqualTo(100));
      g.Dex.AddBond(-500);
      Assert.That(g.S.Bond, Is.EqualTo(0));
      Assert.That(Dex.IsValid(g.S, g.Dex.Rules), Is.True);
    }

    [Test]
    public void OnTimeBonusOnlyOnceAndNotForMercyDebtLater()
    {
      var g = DexRig.Make(dirty: 150);
      var c = DexRig.At(1, 12);
      g.Dex.Pay(g.Wallet, 150, c, g.World);
      Assert.That(g.S.Bond, Is.EqualTo(60));
      g.EmptyBag();
      g.Mercy(c);
      g.Wallet.State.Dirty = 150;
      var p = g.Dex.Pay(g.Wallet, 150, c, g.World);
      Assert.That(p.FirstRepaid, Is.False);
      Assert.That(g.S.Bond, Is.EqualTo(60));
    }
  }

  public class StoryBeatsTests
  {
    [Test]
    public void EighteenBeatsFireOnceAsWorldFlags()
    {
      Assert.That(StoryBeats.Count, Is.EqualTo(18));
      Assert.That((int)Beat.StageGate, Is.EqualTo(17));
      var w = new WorldState();
      var q = new EventQueue();
      Assert.That(StoryBeats.Latest(w), Is.EqualTo(-1));
      Assert.That(StoryBeats.Fire(w, Beat.DexFront, q), Is.True);
      Assert.That(StoryBeats.Fire(w, Beat.DexFront, q), Is.False);
      Assert.That(StoryBeats.HasFired(w, Beat.DexFront), Is.True);
      Assert.That(StoryBeats.FlagId(Beat.DexFront), Is.EqualTo("beat.03"));
      Assert.That(StoryBeats.Latest(w), Is.EqualTo(3));
      Assert.That(q.Count, Is.EqualTo(1));
      Assert.That(q[0].Kind, Is.EqualTo(SimEventKind.BeatFired));
      Assert.That(StoryBeats.Fire(w, (Beat)18, q), Is.False);
    }

    [Test]
    public void Stage2GateNeedsRepaidRegularAndDay2()
    {
      var r = StageGateRules.FromDefs(DexRig.Defs());
      Assert.That((r.NeedsDexFirstFrontRepaid, r.NeedsRegularTrust, r.MinDay), Is.EqualTo((true, 40, 2)));
      var dex = new DexState { FrontGiven = true, FirstFrontRepaid = true };
      Assert.That(StoryBeats.Stage2GateOpen(r, dex, true, 2), Is.True);
      Assert.That(StoryBeats.Stage2GateOpen(r, dex, true, 1), Is.False);
      Assert.That(StoryBeats.Stage2GateOpen(r, dex, false, 3), Is.False);
      Assert.That(StoryBeats.Stage2GateOpen(r, new DexState { FrontGiven = true, Owed = 150 }, true, 3), Is.False);
      var mercyAfter = new DexState { FrontGiven = true, FirstFrontRepaid = true, Owed = 150 };
      Assert.That(StoryBeats.Stage2GateOpen(r, mercyAfter, true, 3), Is.True, "later mercy debt never closes the gate");
    }
  }

  static class DexTestExt
  {
    public static bool Bag_HasProduct(this Dex _, Inventory bag) => bag.CarryingProduct;
  }
}
