// QA review of M1-07 (regulars Jo, Brenda, Walt: trust, tiers, refusals, misses, snitch, leave, win-back).
// Story type: Logic. Gate: BLOCKING. Adversarial checks only; the builder's cases are in M1RegularsTests.cs.
// Rulings applied (orchestrator): trust gains round half away from zero; a refusal costs trust once per
// order and the order stays open; regulars pay the tier rate at saturation 1.0.
using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Snow.Sim.Tests.Customers
{
  public class RegularsReviewTests
  {
    const long Day = GameClock.SecondsPerDay, Min = GameClock.SecondsPerMinute;
    static long Abs(int day, int hour, int minute = 0) => GameClock.AbsoluteSeconds(day, hour * 60 + minute);
    static GameClock AtAbs(long s) => GameClock.FromSave(s, 0);

    // ---- trust arithmetic at the boundaries ----------------------------------------------------

    [Test]
    public void OnTimeGainRoundsHalfAwayFromZeroForEveryTrust()
    {
      var t = TrustRules.FromDefs(Reg.Defs());
      for (int tr = 0; tr <= 100; tr++)
      {
        int expect = (int)Math.Round(5.0 * (1 - tr / 150.0), MidpointRounding.AwayFromZero); // M1-24 tuning
        Assert.That(t.OnTimeGainFor(tr, 0), Is.EqualTo(expect), "Tr " + tr);
        for (int extra = 0; extra <= 5; extra++) Assert.That(t.OnTimeGainFor(tr, extra), Is.EqualTo(expect + Math.Min(3, extra)));
      }
      // Real halves only appear with other tuning: +0.5 → 1, −0.5 → −1 (away from zero, not banker's).
      var h = TrustRules.Default();
      h.OnTimeGain = 1; h.GainScale = 16;
      Assert.That(h.OnTimeGainFor(8, 0), Is.EqualTo(1));   // 0.5
      Assert.That(h.OnTimeGainFor(24, 0), Is.EqualTo(-1)); // −0.5
      h.OnTimeGain = 3; h.GainScale = 4;
      Assert.That(h.OnTimeGainFor(2, 0), Is.EqualTo(2));   // 1.5
      Assert.That(h.OnTimeGainFor(2 + 4 * 0, 0), Is.EqualTo(2));
      h.OnTimeGain = 5; h.GainScale = 2;
      Assert.That(h.OnTimeGainFor(1, 0), Is.EqualTo(3));   // 2.5 → 3 (banker's would give 2)
    }

    [TestCase(19, "cold", 0, 1, 1, 1, 10000)]
    [TestCase(20, "customer", 1, 1, 2, 1, 10000)]
    [TestCase(39, "customer", 1, 1, 2, 1, 10000)]
    [TestCase(40, "regular", 2, 2, 2, 1, 10500)]
    [TestCase(59, "regular", 2, 2, 2, 1, 10500)]
    [TestCase(60, "trusted", 3, 2, 2, 1, 10500)]
    [TestCase(79, "trusted", 3, 2, 2, 1, 10500)]
    [TestCase(80, "trusted", 4, 2, 2, 1, 10500)] // loyal is M2 (disabled)
    [TestCase(100, "trusted", 5, 2, 2, 1, 10500)]
    public void TierTableAtEveryBoundary(int tr, string tier, int pips, int jo, int brenda, int walt, int rateBp)
    {
      var r = RegularsRules.FromDefs(Reg.Defs());
      var t = r.Trust;
      Assert.That(t.TierOf(tr).Id, Is.EqualTo(tier));
      Assert.That(t.PipsOf(tr), Is.EqualTo(pips));
      int P(string id) => t.PacksFor(tr, r.Def(id).PacksMin, r.Def(id).PacksMax);
      Assert.That((P(Reg.Jo), P(Reg.Brenda), P(Reg.Walt)), Is.EqualTo((jo, brenda, walt)), "Jo 1-2, Brenda 2 (1 when Cold), Walt 1");
      Assert.That(t.PriceMulBpOf(tr), Is.EqualTo(rateBp));
      Assert.That(t.SnitchChanceBp(tr, 3), Is.EqualTo(tr < 20 ? Math.Min(5000, 500 + 100 * (20 - tr) + 3000) : 0));
    }

    [Test]
    public void DataTiersEqualTheBuiltInDefaults()
    {
      var a = TrustRules.FromDefs(Reg.Defs());
      var b = TrustRules.Default();
      Assert.That(a.Tiers.Select(x => (x.Id, x.MinTrust, x.MaxPacks, x.MaySnitch, x.PriceMulBp, x.PacksBase, x.PacksPerTrust)),
        Is.EqualTo(b.Tiers.Select(x => (x.Id, x.MinTrust, x.MaxPacks, x.MaySnitch, x.PriceMulBp, x.PacksBase, x.PacksPerTrust))));
      Assert.That((a.Start, a.Max, a.RefusedLoss, a.MissedLoss, a.CopSeenLoss, a.LateGain, a.LateWindowMinutes, a.IdleFloor, a.WinBackTrust, a.WinBackAfterDays),
        Is.EqualTo((20, 100, -6, -15, -5, 2, 60, 30, 20, 2)));
    }

    [TestCase(99, 3, 100)]
    [TestCase(100, 3, 100)]
    public void GainClampsAtOneHundred(int tr, int mix, int expect)
    {
      var g = Reg.Make();
      g.Regs.Unlock(Reg.Jo, Abs(1, 12));
      g.S(Reg.Jo).Trust = tr;
      g.Tick(AtAbs(Abs(1, 13)));
      g.Give(Reg.SC, mix, 2);
      var r = g.Deliver(Reg.Jo, AtAbs(Abs(1, 13, 5)));
      Assert.That(r.Outcome, Is.EqualTo(DealOutcome.Delivered));
      Assert.That(g.S(Reg.Jo).Trust, Is.EqualTo(expect));
      Assert.That(r.TrustDelta, Is.EqualTo(expect - tr));
    }

    [TestCase(32, 30)]
    [TestCase(31, 30)]
    [TestCase(30, 30)]
    [TestCase(29, 29)]
    [TestCase(5, 5)]
    public void IdleNeverTakesTrustBelowThirtyNorTouchesTrustAlreadyBelow(int tr, int after)
    {
      var g = Reg.Make();
      g.Regs.Unlock(Reg.Walt, Abs(1, 8));
      g.S(Reg.Walt).Trust = tr;
      g.Regs.SupplyAvailable = false; // no orders: pure idling
      for (int d = 1; d <= 12; d++) g.Tick(AtAbs(Abs(d, 8, 1)));
      Assert.That(g.S(Reg.Walt).Trust, Is.EqualTo(after));
      Assert.That(g.S(Reg.Walt).Left, Is.False, "idling never makes anyone leave");
      Assert.That(g.Drain().Any(e => e.Cue == Regulars.CueSnitch), Is.False, "idling never snitches");
    }

    [Test]
    public void IdleStepsStartAfterTwoWholeDaysAndCatchUpAfterASkip()
    {
      var g = Reg.Make();
      g.Regs.Unlock(Reg.Walt, Abs(1, 8));
      g.S(Reg.Walt).Trust = 60;
      g.Regs.SupplyAvailable = false;
      g.Tick(AtAbs(Abs(3, 7, 59))); // 1 d 23:59 idle
      Assert.That(g.S(Reg.Walt).Trust, Is.EqualTo(60));
      g.Tick(AtAbs(Abs(3, 8))); // 2 days idle: first −3
      Assert.That(g.S(Reg.Walt).Trust, Is.EqualTo(57));
      g.Tick(AtAbs(Abs(3, 20)));
      Assert.That(g.S(Reg.Walt).Trust, Is.EqualTo(57), "once per day");
      g.Tick(AtAbs(Abs(7, 8))); // a long skip: 6 idle days = 5 steps in all, 4 more owed
      Assert.That(g.S(Reg.Walt).Trust, Is.EqualTo(57 - 12));
    }

    // ---- refusals, late, misses, cop seen ------------------------------------------------------

    [Test]
    public void RefusalCostsSixOncePerOrderOrderStaysOpenThenAFillStillCounts()
    {
      var g = Reg.Make();
      g.Regs.Unlock(Reg.Brenda, Abs(1, 8));
      g.S(Reg.Brenda).Trust = 40;
      g.Tick(AtAbs(Abs(1, 18)));
      Order o = g.OrderOf(Reg.Brenda);
      Assert.That(o.Packs, Is.EqualTo(2));
      // Short (1 pack), wrong product, under-mix: each refused; only the first costs trust.
      g.Give(Reg.BP, 6, 1);
      var r1 = g.Deliver(Reg.Brenda, AtAbs(Abs(1, 18, 10)));
      g.Bag.Clear(out _, out _); g.Give(Reg.SC, 6, 2);
      var r2 = g.Deliver(Reg.Brenda, AtAbs(Abs(1, 18, 20)));
      g.Bag.Clear(out _, out _); g.Give(Reg.BP, 1, 2);
      var r3 = g.Deliver(Reg.Brenda, AtAbs(Abs(1, 18, 30)));
      Assert.That(new[] { r1.Outcome, r2.Outcome, r3.Outcome }, Is.All.EqualTo(DealOutcome.Refused));
      Assert.That(new[] { r1.TrustDelta, r2.TrustDelta, r3.TrustDelta }, Is.EqualTo(new[] { -6, 0, 0 }));
      Assert.That(g.S(Reg.Brenda).Trust, Is.EqualTo(34));
      Assert.That(g.Bag.PackCount, Is.EqualTo(2), "nothing taken on a refusal");
      Assert.That(g.Board.Find(o.Id), Is.Not.Null);
      Assert.That(g.Wallet.State.Dirty, Is.EqualTo(0));
      // Tier dropped regular → customer: the order keeps its 2 packs.
      g.Bag.Clear(out _, out _); g.Give(Reg.BP, 3, 2);
      var ok = g.Deliver(Reg.Brenda, AtAbs(Abs(1, 18, 40)));
      Assert.That(ok.Outcome, Is.EqualTo(DealOutcome.Delivered));
      Assert.That(ok.TrustDelta, Is.EqualTo(g.Regs.Rules.Trust.OnTimeGainFor(34, 1)));
      Assert.That(ok.Pay, Is.EqualTo(2 * Prices.PackPrice(g.Econ, Reg.BP, 3, EconomyRules.FullPpm, 10000)), "rate from trust at hand-over (34: customer)");
    }

    [Test]
    public void RefusedThenMissedCostsBoth()
    {
      var g = Reg.Make();
      g.Regs.Unlock(Reg.Jo, Abs(1, 8));
      g.Tick(AtAbs(Abs(1, 13)));
      g.Deliver(Reg.Jo, AtAbs(Abs(1, 13, 1))); // empty bag
      Assert.That(g.S(Reg.Jo).Trust, Is.EqualTo(14));
      g.Tick(AtAbs(Abs(1, 17) + 1)); // due 16:00; deliverable through 17:00, missed one second later
      Assert.That(g.S(Reg.Jo).Trust, Is.EqualTo(0));
      Assert.That(g.S(Reg.Jo).Left, Is.True);
      Assert.That(g.Board.Open, Is.Empty);
    }

    [Test]
    public void LateUpToAndIncludingTheGraceEdgeGivesTwoThenOneSecondMoreIsAMiss()
    {
      var g = Reg.Make();
      g.Regs.Unlock(Reg.Jo, Abs(1, 8));
      g.S(Reg.Jo).Trust = 50;
      g.Tick(AtAbs(Abs(1, 13)));
      Order o = g.OrderOf(Reg.Jo);
      Assert.That((o.DueAt, o.ExpiresAt), Is.EqualTo((Abs(1, 16), Abs(1, 17))));
      g.Give(Reg.SC, 6, o.Packs);
      var onDue = g.Board.Deliver(o.Id, g.Bag, g.Wallet, g.Econ, o.DueAt, false, g.Events);
      Assert.That(onDue.Outcome, Is.EqualTo(DealOutcome.Delivered), "at DueAt is on time");

      g.Tick(AtAbs(Abs(2, 13)));
      o = g.OrderOf(Reg.Jo);
      g.Give(Reg.SC, 6, o.Packs);
      int before = g.S(Reg.Jo).Trust;
      var late = g.Board.Deliver(o.Id, g.Bag, g.Wallet, g.Econ, o.ExpiresAt - 1, false, g.Events);
      Assert.That(late.Outcome, Is.EqualTo(DealOutcome.DeliveredLate));
      Assert.That(g.S(Reg.Jo).Trust - before, Is.EqualTo(2), "late: +2 flat, no extra-can bonus");

      g.Tick(AtAbs(Abs(3, 13)));
      o = g.OrderOf(Reg.Jo);
      before = g.S(Reg.Jo).Trust;
      g.Tick(AtAbs(o.ExpiresAt));
      Assert.That(g.OrderOf(Reg.Jo), Is.Not.Null, "exactly 1 h late is still open (plan: late ≤ 1 h)");
      g.Give(Reg.SC, 6, o.Packs);
      var edge = g.Board.Deliver(o.Id, g.Bag, g.Wallet, g.Econ, o.ExpiresAt, false, g.Events);
      Assert.That(edge.Outcome, Is.EqualTo(DealOutcome.DeliveredLate), "exactly 1 h late is late (+2)");
      Assert.That(g.S(Reg.Jo).Trust - before, Is.EqualTo(2));

      g.Tick(AtAbs(Abs(4, 13)));
      o = g.OrderOf(Reg.Jo);
      before = g.S(Reg.Jo).Trust;
      Assert.That(g.Board.Deliver(o.Id, g.Bag, g.Wallet, g.Econ, o.ExpiresAt + 1, false, g.Events).Outcome, Is.EqualTo(DealOutcome.NoSuchOrder));
      g.Tick(AtAbs(o.ExpiresAt + 1));
      Assert.That(g.S(Reg.Jo).Trust, Is.EqualTo(before - 15));
    }

    [Test]
    public void CopSeenCostsFiveAfterTheGainAndCanDropATierAndSnitch()
    {
      // Late hand-over at Tr 22 seen by a cop: 22 + 2 − 5 = 19 → Cold, a snitch roll happens.
      int snitches = 0, rolls = 0;
      for (ulong seed = 1; seed <= 200; seed++)
      {
        var g = Reg.Make(seed);
        g.Regs.Unlock(Reg.Walt, Abs(1, 8));
        g.S(Reg.Walt).Trust = 22;
        g.Tick(AtAbs(Abs(1, 20)));
        Order o = g.OrderOf(Reg.Walt);
        g.Give(Reg.BP, 3, 1);
        var r = g.Board.Deliver(o.Id, g.Bag, g.Wallet, g.Econ, Abs(2, 10, 30), true, g.Events);
        Assert.That(r.Outcome, Is.EqualTo(DealOutcome.DeliveredLate));
        Assert.That(r.TrustDelta, Is.EqualTo(-3));
        Assert.That(g.S(Reg.Walt).Trust, Is.EqualTo(19));
        var ev = g.Drain();
        Assert.That(ev.Any(e => e.Text == "walt.cold"));
        rolls++;
        if (r.Snitched)
        {
          snitches++;
          var n = ev.Single(e => e.Cue == Regulars.CueSnitch);
          Assert.That(n.Value, Is.EqualTo(6000), "Known floor 0.6");
        }
        else Assert.That(ev.Any(e => e.Cue == Regulars.CueSnitch), Is.False);
      }
      // Walt at 19: p = 0.05 + 0.01 + 0.30 = 0.36.
      Assert.That(snitches / (double)rolls, Is.EqualTo(0.36).Within(0.1));
    }

    [Test]
    public void RegularsPayTheTierRateAtFullSaturation()
    {
      var g = Reg.Make();
      g.Regs.Unlock(Reg.Jo, Abs(1, 8));
      int day = 0;
      foreach (var (tr, bp) in new[] { (39, 10000), (40, 10500), (60, 10500) })
      {
        day++;
        g.S(Reg.Jo).Trust = tr;
        g.Tick(AtAbs(Abs(day, 13)));
        Order o = g.OrderOf(Reg.Jo);
        g.Bag.Clear(out _, out _);
        g.Give(Reg.SC, 4, o.Packs);
        long before = g.Wallet.State.Dirty;
        var r = g.Deliver(Reg.Jo, AtAbs(Abs(day, 13, 1)));
        Assert.That(r.Pay, Is.EqualTo(o.Packs * Prices.PackPrice(g.Econ, Reg.SC, 4, EconomyRules.FullPpm, bp)), "Tr " + tr);
        Assert.That(g.Wallet.State.Dirty - before, Is.EqualTo(r.Pay), "paid dirty");
      }
    }

    [Test]
    public void WaltBeforeNineIsNotYetEvenWithTheWrongBagAndCostsNothing()
    {
      var g = Reg.Make();
      g.Regs.Unlock(Reg.Walt, Abs(1, 8));
      g.Tick(AtAbs(Abs(1, 19, 59)));
      Assert.That(g.OrderOf(Reg.Walt), Is.Null, "texts at 20:00, not before");
      g.Tick(AtAbs(Abs(1, 20)));
      Order o = g.OrderOf(Reg.Walt);
      Assert.That((o.OpenAt, o.DueAt, o.ExpiresAt, o.Packs, o.MinMix, o.ProductId), Is.EqualTo((Abs(2, 9), Abs(2, 10), Abs(2, 11), 1, 3, Reg.BP)));
      Assert.That(o.DropId, Is.EqualTo("park_bench_fountain"));
      g.Give(Reg.SC, 1, 1);
      var r = g.Deliver(Reg.Walt, AtAbs(Abs(2, 8, 59)));
      Assert.That(r.Outcome, Is.EqualTo(DealOutcome.NotYet));
      Assert.That(o.Refused, Is.False);
      Assert.That(g.S(Reg.Walt).Trust, Is.EqualTo(20));
      g.Tick(AtAbs(Abs(2, 9)));
      Assert.That(g.Board.Open.Count(x => x.CustomerId == Reg.Walt), Is.EqualTo(1), "no second Walt order in the morning");
      g.Bag.Clear(out _, out _); g.Give(Reg.BP, 3, 1);
      Assert.That(g.Deliver(Reg.Walt, AtAbs(Abs(2, 9))).Outcome, Is.EqualTo(DealOutcome.Delivered));
      g.Tick(AtAbs(Abs(2, 19, 59)));
      Assert.That(g.OrderOf(Reg.Walt), Is.Null);
      g.Tick(AtAbs(Abs(2, 20)));
      Assert.That(g.OrderOf(Reg.Walt).OpenAt, Is.EqualTo(Abs(3, 9)), "next evening: the order for day 3");
    }

    // ---- everyone lost, then win-back, repeatedly ----------------------------------------------

    [Test]
    public void AllThreeLostThenWonBackThreeTimesThenTheGateIsReached()
    {
      var g = Reg.Make(4);
      g.Regs.Unlock(Reg.Jo, Abs(1, 8));
      g.Regs.UnlockByRule("dex_repaid", Abs(1, 8));
      int day = 1;
      for (int round = 1; round <= 3; round++)
      {
        foreach (var s in g.Regs.State.List) s.Trust = 15;
        // Ignore every order until all three have left (one miss each: 15 − 15 = 0).
        var clock = AtAbs(Math.Max(Abs(day, 8), g.Board.Open.Count > 0 ? 0 : Abs(day, 8)));
        for (int guard = 0; guard < 4 * 24 * 12 && !g.Regs.State.List.All(s => s.Left); guard++)
        {
          clock.Skip(5 * Min);
          g.Tick(clock);
          Assert.That(g.Board.Open.Count, Is.LessThanOrEqualTo(3));
        }
        Assert.That(g.Regs.State.List.All(s => s.Left && s.Trust == 0), "round " + round);
        Assert.That(g.Board.Open, Is.Empty, "nobody who left keeps an order");
        Assert.That(g.Regs.StageGateTrustMet(), Is.False);
        g.Drain();
        // Two days later Dex smooths it over, for each of them, every time.
        long leftLast = g.Regs.State.List.Max(s => s.LeftAtSec);
        for (int guard = 0; guard < 3 * 24 * 12 && g.Regs.State.List.Any(s => s.Left); guard++) { clock.Skip(5 * Min); g.Tick(clock); }
        Assert.That(clock.TotalSeconds - leftLast, Is.LessThanOrEqualTo(2 * Day + 5 * Min));
        Assert.That(g.Regs.State.List.All(s => !s.Left && s.WinBacks == round));
        var ev = g.Drain();
        Assert.That(ev.Count(e => e.From == "dex" && e.Text == "dex.winback"), Is.EqualTo(3));
        foreach (var s in g.Regs.State.List)
          Assert.That(s.Trust, Is.EqualTo(20).Or.LessThan(20), "back at 20 (an order may already have lapsed)");
        day = clock.Day + 1;
      }

      // Then fill Jo on time, no extras: 20 → 24 → 28 → 32 → 36 → 40 (gate).
      foreach (var s in g.Regs.State.List) { s.Trust = 20; }
      int fills = 0;
      var c = AtAbs(Abs(day, 8));
      for (int guard = 0; guard < 10 * 24 * 12 && !g.Regs.StageGateTrustMet(); guard++)
      {
        c.Skip(5 * Min);
        g.Tick(c);
        Order o = g.OrderOf(Reg.Jo);
        if (o != null && c.TotalSeconds >= o.OpenAt)
        {
          g.Bag.Clear(out _, out _);
          g.Give(Reg.SC, 1, o.Packs);
          Assert.That(g.Board.Deliver(o.Id, g.Bag, g.Wallet, g.Econ, c.TotalSeconds, false, g.Events).Ok);
          fills++;
        }
      }
      Assert.That(g.Regs.StageGateTrustMet());
      Assert.That(fills, Is.EqualTo(5));
      Assert.That(g.S(Reg.Jo).Trust, Is.EqualTo(40));
    }

    [Test]
    public void RefusalThatHitsZeroLeavesClosesTheOrderAndWinBackStillComes()
    {
      var g = Reg.Make();
      g.Regs.Unlock(Reg.Brenda, Abs(1, 8));
      g.S(Reg.Brenda).Trust = 6;
      g.Tick(AtAbs(Abs(1, 18)));
      Order o = g.OrderOf(Reg.Brenda);
      Assert.That(o.Packs, Is.EqualTo(1), "Cold: 1-pack order even from Brenda");
      var r = g.Deliver(Reg.Brenda, AtAbs(Abs(1, 18, 1)));
      Assert.That(r.Outcome, Is.EqualTo(DealOutcome.Refused));
      Assert.That(g.S(Reg.Brenda).Left, Is.True);
      Assert.That(g.Board.Find(o.Id), Is.Null);
      var ev = g.Drain();
      Assert.That(ev.Count(e => e.Kind == SimEventKind.OrderClosed && e.Cue == Regulars.CueLeft && e.Value == o.Id), Is.EqualTo(1));
      Assert.That(ev.Any(e => e.Text == "brenda.leave"));
      Assert.That(g.Board.Deliver(o.Id, g.Bag, g.Wallet, g.Econ, Abs(1, 18, 2), false, g.Events).Outcome, Is.EqualTo(DealOutcome.NoSuchOrder));
      g.Tick(AtAbs(Abs(3, 18, 0) - 1));
      Assert.That(g.S(Reg.Brenda).Left, Is.True);
      g.Tick(AtAbs(Abs(3, 18, 1)));
      Assert.That((g.S(Reg.Brenda).Left, g.S(Reg.Brenda).Trust), Is.EqualTo((false, 20)));
    }

    // ---- multi-day randomized play -------------------------------------------------------------

    sealed class SimResult { public List<string> Trace = new List<string>(); public bool GateEver; public int Fills, Refusals, Misses, Leaves, WinBacks, Snitches; }

    /// <summary>
    /// <paramref name="days"/> of 20 Hz play on a 900 s day. Jo unlocks on day 1 through boardwalk sales,
    /// Brenda and Walt on day 2 (Dex repaid). The player hands over at random moments: 65% right, 15% wrong,
    /// 20% right but seen by a cop; some orders are never touched. Supply goes off 01:00-07:00 every day.
    /// Every trust change is checked against what caused it; every order against its regular's rules.
    /// </summary>
    static SimResult Simulate(ulong seed, int days, bool harsh = false)
    {
      var res = new SimResult();
      var g = Reg.Make(seed);
      var rnd = new Random((int)seed * 7919);
      var t = g.Regs.Rules.Trust;
      var clock = GameClock.StartAt(1, 8 * 60);
      var windowsSeen = new HashSet<(string, int)>();
      var prevTrust = new Dictionary<string, int>();
      var prevPen = new Dictionary<string, int>();
      var prevLeft = new Dictionary<string, bool>();
      double play = 0;
      var ids = new List<int>();

      while (clock.Day <= days)
      {
        clock.Tick();
        play += 0.05;
        long now = clock.TotalSeconds;
        int minute = clock.MinuteOfDay;
        if (clock.Day == 1 && minute == 10 * 60 && clock.Second < 5) for (int i = 0; i < 3; i++) g.Regs.OnStreetSale("boardwalk", 400, now);
        if (clock.Day == 2 && minute == 8 * 60 && clock.Second < 5) g.Regs.UnlockByRule("dex_repaid", now);
        bool supply = !(minute >= 60 && minute < 7 * 60);
        g.Regs.SupplyAvailable = supply;

        foreach (var s in g.Regs.State.List) { prevTrust[s.Id] = s.Trust; prevPen[s.Id] = s.IdlePenalties; prevLeft[s.Id] = s.Left; }
        int openBefore = g.Board.Open.Count;
        g.Tick(clock);
        var ev = g.Drain();

        // Trust ledger for the board tick: miss, then idle steps, or a win-back.
        foreach (var s in g.Regs.State.List)
        {
          int x = prevTrust[s.Id];
          bool missed = ev.Any(e => e.Kind == SimEventKind.OrderClosed && e.Cue == OrderBoard.CueMissed && e.From == s.Id);
          bool winBack = ev.Any(e => e.Text == "dex.winback" && e.Cue == s.Id);
          if (winBack) { Assert.That(prevLeft[s.Id] && s.Trust == 20 && !s.Left); res.WinBacks++; continue; }
          if (missed) { x = Math.Max(0, x - 15); res.Misses++; }
          int steps = s.IdlePenalties - prevPen[s.Id];
          if (steps < 0) steps = 0;
          for (int k = 0; k < steps; k++) if (x > 30) x = Math.Max(30, x - 3);
          Assert.That(s.Trust, Is.EqualTo(x), $"{s.Id} trust ledger at {clock}");
          if (s.Left && !prevLeft[s.Id]) { Assert.That(s.Trust, Is.EqualTo(0)); res.Leaves++; }
        }

        foreach (var e in ev)
        {
          if (e.Cue == Regulars.CueSnitch)
          {
            res.Snitches++;
            Assert.That(g.Regs.TrustOf(e.From), Is.LessThan(20));
          }
          if (e.Kind != SimEventKind.OrderAdded) continue;
          Order o = g.Board.Find(e.Value);
          var d = g.Regs.Rules.Def(o.CustomerId);
          var st = g.S(o.CustomerId);
          Assert.That(supply, "no orders without supply");
          Assert.That(st.Unlocked && !st.Left);
          Assert.That(o.ProductId, Is.EqualTo(d.ProductId));
          Assert.That(o.MinMix, Is.EqualTo(d.MinMix));
          Assert.That(d.Places, Does.Contain(o.DropId));
          Assert.That(o.Packs, Is.EqualTo(t.PacksFor(st.Trust, d.PacksMin, d.PacksMax)));
          Assert.That(o.Packs, Is.InRange(1, d.PacksMax));
          if (st.Trust < 20) Assert.That(o.Packs, Is.EqualTo(1));
          Assert.That(o.ExpiresAt, Is.EqualTo(o.DueAt + 60 * Min));
          var w = d.Windows[0];
          int wday;
          if (d.OrderEveningBefore)
          {
            Assert.That(minute, Is.GreaterThanOrEqualTo(20 * 60));
            wday = clock.Day + 1;
            Assert.That((o.OpenAt, o.DueAt), Is.EqualTo((GameClock.AbsoluteSeconds(wday, w.From), GameClock.AbsoluteSeconds(wday, w.To))));
          }
          else
          {
            Assert.That(minute, Is.InRange(w.From, w.To - 1), o.CustomerId + " outside the window");
            wday = clock.Day;
            Assert.That(o.DueAt, Is.EqualTo(Math.Min(now + 180 * Min, GameClock.AbsoluteSeconds(wday, w.To))));
          }
          Assert.That(windowsSeen.Add((o.CustomerId, wday)), "one order per window");
          res.Trace.Add($"{now} add {o.CustomerId} {o.DropId} {o.Packs}");
        }
        Assert.That(g.Board.Open.Count, Is.LessThanOrEqualTo(3));
        Assert.That(g.Board.Open.GroupBy(o => o.CustomerId).All(x => x.Count() == 1), "one open order per customer");
        Assert.That(g.Board.Open.All(o => !g.S(o.CustomerId).Left));

        // Player.
        ids.Clear();
        foreach (var o in g.Board.Open) ids.Add(o.Id);
        foreach (int id in ids)
        {
          Order o = g.Board.Find(id);
          if (o == null || now < o.OpenAt || rnd.NextDouble() > 0.003) continue;
          if (o.Id % (harsh ? 2 : 5) == 0) continue; // never touched: becomes a miss
          var d = g.Regs.Rules.Def(o.CustomerId);
          var st = g.S(o.CustomerId);
          int roll = rnd.Next(100);
          bool wrong = roll < (harsh ? 45 : 15), cop = roll >= (harsh ? 60 : 80);
          g.Bag.Clear(out _, out _);
          int mix = o.MinMix + rnd.Next(7 - o.MinMix);
          if (wrong) { if (rnd.Next(2) == 0) g.Give(o.ProductId, mix, o.Packs - 1); else g.Give(o.ProductId == Reg.SC ? Reg.BP : Reg.SC, mix, o.Packs); }
          else g.Give(o.ProductId, mix, o.Packs);
          int before = st.Trust, rate = t.PriceMulBpOf(before);
          bool wasRefused = o.Refused;
          var r = g.Board.Deliver(o.Id, g.Bag, g.Wallet, g.Econ, now, cop, g.Events);
          var dev = g.Drain();
          if (wrong)
          {
            Assert.That(r.Outcome, Is.EqualTo(DealOutcome.Refused));
            int x = wasRefused ? before : Math.Max(0, before - 6);
            Assert.That(st.Trust, Is.EqualTo(x));
            Assert.That(r.TrustDelta, Is.EqualTo(x - before));
            if (x <= 0) { Assert.That(st.Left && g.Board.Find(o.Id) == null); res.Leaves++; }
            else Assert.That(g.Board.Find(o.Id), Is.Not.Null, "refused order stays open");
            res.Refusals++;
          }
          else
          {
            Assert.That(r.Ok, $"{o.CustomerId} {r.Outcome}");
            bool late = now > o.DueAt;
            int x = Math.Min(100, before + (late ? 2 : t.OnTimeGainFor(before, mix - o.MinMix)));
            if (cop) x = Math.Max(0, x - 5);
            Assert.That(st.Trust, Is.EqualTo(x), "deal ledger");
            Assert.That(r.Pay, Is.EqualTo(o.Packs * Prices.PackPrice(g.Econ, o.ProductId, mix, EconomyRules.FullPpm, rate)));
            Assert.That(st.IdlePenalties, Is.EqualTo(0));
            res.Fills++;
          }
          if (r.Snitched) { res.Snitches++; Assert.That(st.Trust, Is.LessThan(20)); }
          Assert.That(dev.Count(e => e.Cue == Regulars.CueSnitch), Is.EqualTo(r.Snitched ? 1 : 0));
          res.Trace.Add($"{now} deal {o.CustomerId} {r.Outcome} {r.Pay} {st.Trust} {r.Snitched}");
        }
        foreach (var s in g.Regs.State.List) Assert.That(s.Trust, Is.InRange(0, 100));
        if (g.Regs.StageGateTrustMet()) res.GateEver = true;
      }
      res.Trace.Add(string.Join(",", g.Regs.State.List.Select(s => $"{s.Id}:{s.Trust}:{s.Left}:{s.WinBacks}")));
      return res;
    }

    [Test]
    public void TwelveDaysOfRandomPlayKeepEveryRule([Values(1UL, 2UL, 3UL, 4UL)] ulong seed)
    {
      var r = Simulate(seed, 16); // 16 days since the M1-24 trust tuning (gate needs ~5 on-time fills)
      Assert.That(r.Fills, Is.GreaterThan(10));
      Assert.That(r.Refusals, Is.GreaterThan(0));
      Assert.That(r.Misses, Is.GreaterThan(0));
      TestContext.WriteLine($"seed {seed}: fills {r.Fills} refusals {r.Refusals} misses {r.Misses} leaves {r.Leaves} winbacks {r.WinBacks} snitches {r.Snitches} gate {r.GateEver}");
    }

    [Test]
    public void MostlyGoodPlayUsuallyReachesTheGate()
    {
      // Since the M1-24 trust tuning (+5/+1/+3) this policy (1 order in 5 ignored, 15% wrong, 20% cop-seen)
      // has a slightly negative trust drift, so not every seed reaches Regular (40) in 16 days. Most must.
      int gates = 0;
      for (ulong seed = 1; seed <= 8; seed++)
      {
        bool g = Simulate(seed, 16).GateEver;
        TestContext.WriteLine($"seed {seed}: gate {g}");
        if (g) gates++;
      }
      Assert.That(gates, Is.GreaterThanOrEqualTo(6), "stage gate reached in 16 days of mostly good play");
    }

    [Test]
    public void HarshPlayLosesRegularsSnitchesAndDexWinsThemBack()
    {
      int leaves = 0, winBacks = 0, snitches = 0;
      for (ulong seed = 21; seed <= 26; seed++)
      {
        var r = Simulate(seed, 14, harsh: true);
        leaves += r.Leaves; winBacks += r.WinBacks; snitches += r.Snitches;
        TestContext.WriteLine($"harsh seed {seed}: fills {r.Fills} refusals {r.Refusals} misses {r.Misses} leaves {r.Leaves} winbacks {r.WinBacks} snitches {r.Snitches} gate {r.GateEver}");
      }
      Assert.That(leaves, Is.GreaterThan(0));
      Assert.That(winBacks, Is.GreaterThan(0));
      Assert.That(snitches, Is.GreaterThan(0));
    }

    [Test]
    public void SameSeedSamePlay()
    {
      var a = Simulate(9, 6);
      var b = Simulate(9, 6);
      Assert.That(b.Trace, Is.EqualTo(a.Trace));
      Assert.That(Simulate(10, 6).Trace, Is.Not.EqualTo(a.Trace));
    }
  }
}
