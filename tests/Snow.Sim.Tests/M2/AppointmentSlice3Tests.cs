// M2a appointments slice 3 (docs/studio/wave8/M2A_APPOINTMENTS.md §3.4 decline, §3.5 vouch, §3.7 Bond and
// "Dex covers", §4.5-4.8): vouch losses on a referred regular's no-show, Dex's Bond writes (Dex-introduced
// no-shows, daily cap, clean-day gain), the Decline and DexCover phone actions. Flag-on data is the M2Fixture.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Snow.Sim.Story;
using Snow.Sim.Tests.Customers;

namespace Snow.Sim.Tests.M2
{
  public class AppointmentSlice3Tests
  {
    const string A = "fx_a", B = "fx_b";
    const string DexRepaid = "{\"rule\":\"dex_repaid\"}";

    static Reg.Rig Rig(IEnumerable<string> regulars, IEnumerable<string> unlock)
    {
      var rig = Reg.Make(3, RegularsRules.FromDefs(M2Fixture.Defs(true, regulars, dropM1: true)));
      foreach (string id in unlock) Assert.That(rig.Regs.Unlock(id, GameClock.AbsoluteSeconds(1, 6 * 60)), Is.True, id);
      rig.Drain();
      return rig;
    }

    static Dex NewDex(Reg.Rig rig)
    {
      DexRules r = DexRules.FromDefs(rig.Defs);
      return new Dex(Dex.NewState(r), r, rig.Econ);
    }

    static Order PlaceOn(Reg.Rig rig, string id, int day)
    {
      rig.Tick(Reg.At(day, 10));
      Order o = rig.OrderOf(id);
      Assert.That(o, Is.Not.Null, id + " order on day " + day);
      return o;
    }

    /// <summary>Lets every open order of the day expire (window 10-12 plus the late window).</summary>
    static void NoShowDay(Reg.Rig rig, int day) => rig.Tick(Reg.At(day, 20));

    static long Value(Reg.Rig rig, Order o, int trust) =>
      o.Packs * Prices.PackPrice(rig.Econ, o.ProductId, o.MinMix, EconomyRules.FullPpm, rig.Regs.Rules.Trust.PriceMulBpOf(trust));

    // ---- 1. vouch ------------------------------------------------------------------------------------

    static Reg.Rig VouchRig()
    {
      var rig = Rig(new[]
      {
        M2Fixture.Regular(A),
        M2Fixture.Regular(B, unlockJson: "{\"rule\":\"referral\",\"from\":\"" + A + "\"}"),
      }, new[] { A, B });
      rig.S(A).Trust = 70;
      return rig;
    }

    [Test]
    public void Vouch_ReferredNoShowBelow40_CostsReferrer()
    {
      var rig = VouchRig();
      rig.S(B).Trust = 30;
      PlaceOn(rig, B, 1);
      var ap = rig.Regs.Appointments;
      Order a = rig.OrderOf(A);
      if (a != null) rig.Board.State.Orders.Remove(a);
      NoShowDay(rig, 1);
      Assert.That(rig.S(A).Trust, Is.EqualTo(70 + ap.VouchLoss));
    }

    [Test]
    public void Vouch_UsesReferredTrustBeforeTheLoss_45IsNotVouched()
    {
      var rig = VouchRig();
      rig.S(B).Trust = 45; // after the −15 it is 30 (< 40), but before it is 45: no vouch
      PlaceOn(rig, B, 1);
      Order a = rig.OrderOf(A);
      if (a != null) rig.Board.State.Orders.Remove(a);
      NoShowDay(rig, 1);
      Assert.That(rig.S(B).Trust, Is.EqualTo(30));
      Assert.That(rig.S(A).Trust, Is.EqualTo(70));
    }

    [Test]
    public void Vouch_DexFallbackIntroduction_DoesNotCostTheNamedReferrer()
    {
      var rig = Rig(new[]
      {
        M2Fixture.Regular(A),
        M2Fixture.Regular(B, unlockJson: "{\"rule\":\"referral\",\"from\":\"" + A + "\"}"),
      }, new[] { A });
      rig.Tick(Reg.At(1, 7));
      rig.Tick(Reg.At(7, 7)); // fallback: A never reached Trusted, Dex introduces B
      Assert.That(rig.S(B).Unlocked, Is.True);
      Assert.That(rig.S(B).IntroducedByDex, Is.True);
      rig.Board.State.Orders.Clear();
      PlaceOn(rig, B, 8);
      Order a = rig.OrderOf(A);
      if (a != null) rig.Board.State.Orders.Remove(a);
      rig.S(A).Trust = 70; // after the Tick, so A's own idle decay over days 1-7 is not in the sum
      NoShowDay(rig, 8);
      Assert.That(rig.S(A).Trust, Is.EqualTo(70));
    }

    // ---- 2. Dex Bond -----------------------------------------------------------------------------------

    [Test]
    public void Dex_ImplementsBondSink_ClampedThroughAddBond()
    {
      var rig = Rig(new[] { M2Fixture.Regular(A) }, new[] { A });
      IBondSink sink = NewDex(rig);
      int b = sink.Bond;
      sink.AddBond(-3);
      Assert.That(sink.Bond, Is.EqualTo(b - 3));
      sink.AddBond(-1000);
      Assert.That(sink.Bond, Is.EqualTo(0));
      Assert.That(sink.SellingBags, Is.True);
    }

    [Test]
    public void Bond_DexRegularNoShow_Minus2_CappedMinus6PerDay_ThenCleanDayGain()
    {
      string[] ids = M2Fixture.Ids(4);
      var rig = Rig(ids.Select(id => M2Fixture.Regular(id, unlockJson: DexRepaid)), ids);
      Dex dex = NewDex(rig);
      rig.Regs.BondSink = dex;
      var ap = rig.Regs.Appointments;
      int start = dex.State.Bond;

      rig.Tick(Reg.At(1, 10));
      Assert.That(rig.Board.Open.Count, Is.EqualTo(4));
      NoShowDay(rig, 1);
      Assert.That(dex.State.Bond, Is.EqualTo(start + ap.BondDailyLossCap), "4 × −2 capped at −6");
      Assert.That(rig.Board.State.Appointments.NoShowsToday, Is.EqualTo(4));

      // Day 2: every order delivered on time (≥ 3 deliveries, 0 no-shows). Day 1 had no-shows: no gain.
      rig.Tick(Reg.At(2, 10));
      Assert.That(dex.State.Bond, Is.EqualTo(start + ap.BondDailyLossCap));
      foreach (Order o in rig.Board.Open.ToList())
      {
        rig.Give(o.ProductId, o.MinMix, o.Packs);
        Assert.That(rig.Board.Deliver(o.Id, rig.Bag, rig.Wallet, rig.Econ, Reg.At(2, 10, 1).TotalSeconds, false, rig.Events).Ok, Is.True);
      }
      Assert.That(rig.Board.State.Appointments.DeliveriesToday, Is.EqualTo(4));
      rig.Tick(Reg.At(3, 7));
      Assert.That(dex.State.Bond, Is.EqualTo(start + ap.BondDailyLossCap + ap.BondCleanDayGain), "clean day 2: +1");
      Assert.That(rig.Board.State.Appointments.DeliveriesToday, Is.EqualTo(0), "counters reset on day start");
      Assert.That(rig.Board.State.Appointments.BondLossToday, Is.EqualTo(0));
    }

    [Test]
    public void Bond_NonDexRegularNoShow_NoBondChange()
    {
      var rig = Rig(new[] { M2Fixture.Regular(A) }, new[] { A });
      Dex dex = NewDex(rig);
      rig.Regs.BondSink = dex;
      int start = dex.State.Bond;
      PlaceOn(rig, A, 1);
      NoShowDay(rig, 1);
      Assert.That(dex.State.Bond, Is.EqualTo(start));
    }

    // ---- 3. decline -------------------------------------------------------------------------------------

    [Test]
    public void Decline_EarlyIsMinus2_LateIsMinus6_NoStreak_IdleClockNotReset()
    {
      var rig = Rig(new[] { M2Fixture.Regular(A) }, new[] { A });
      var ap = rig.Regs.Appointments;
      Order o = PlaceOn(rig, A, 1);
      RegularState s = rig.S(A);
      s.Trust = 50; s.NoShowStreak = 1;
      long idle = s.IdleSinceSec;
      DealResult r = rig.Regs.Decline(o.Id, Reg.At(1, 10, 30).TotalSeconds, rig.Events); // 90 min to DueAt
      Assert.That(r.Outcome, Is.EqualTo(DealOutcome.Declined));
      Assert.That(r.TrustDelta, Is.EqualTo(ap.DeclineLoss));
      Assert.That(s.Trust, Is.EqualTo(50 + ap.DeclineLoss));
      Assert.That(rig.Board.Find(o.Id), Is.Null);
      Assert.That(s.NoShowStreak, Is.EqualTo(1));
      Assert.That(s.IdleSinceSec, Is.EqualTo(idle));
      Assert.That(rig.Drain().Any(e => e.Kind == SimEventKind.OrderClosed && e.Cue == OrderBoard.CueDeclined), Is.True);

      Order o2 = PlaceOn(rig, A, 2);
      s.Trust = 50;
      r = rig.Regs.Decline(o2.Id, Reg.At(2, 11, 30).TotalSeconds, rig.Events); // 30 min to DueAt
      Assert.That(r.TrustDelta, Is.EqualTo(ap.LateDeclineLoss));
      Assert.That(s.Trust, Is.EqualTo(50 + ap.LateDeclineLoss));
    }

    [Test]
    public void Decline_EveningBeforeOrder_NoticeRunsToOpenAt()
    {
      var rig = Rig(new[] { M2Fixture.Regular(A) }, new[] { A });
      var ap = rig.Regs.Appointments;
      Order o = PlaceOn(rig, A, 1);
      o.PlacedAt = o.OpenAt - 14 * 3600; // texted the evening before
      rig.S(A).Trust = 50;
      // 30 min before OpenAt: short notice (to DueAt it would be 150 min).
      DealResult r = rig.Regs.Decline(o.Id, o.OpenAt - 30 * 60, rig.Events);
      Assert.That(r.TrustDelta, Is.EqualTo(ap.LateDeclineLoss));
    }

    [Test]
    public void Decline_FlagOffOrUnknownOrder_Invalid()
    {
      var m1 = Reg.Make(1);
      Assert.That(m1.Regs.Decline(1, 0).Outcome, Is.EqualTo(DealOutcome.Invalid));
      var rig = Rig(new[] { M2Fixture.Regular(A) }, new[] { A });
      Assert.That(rig.Regs.Decline(9999, Reg.At(1, 10).TotalSeconds).Outcome, Is.EqualTo(DealOutcome.NoSuchOrder));
    }

    // ---- 4. Dex covers ----------------------------------------------------------------------------------

    [Test]
    public void DexCover_TakesNoPacks_PaysShare_CostsBond_OncePerDay()
    {
      var rig = Rig(new[] { M2Fixture.Regular(A), M2Fixture.Regular(B) }, new[] { A, B });
      Dex dex = NewDex(rig);
      rig.Regs.BondSink = dex;
      var ap = rig.Regs.Appointments;
      int bond = dex.State.Bond;
      Assert.That(bond, Is.GreaterThanOrEqualTo(ap.DexCoverMinBond));
      rig.Tick(Reg.At(1, 10));
      Order o = rig.OrderOf(A);
      RegularState s = rig.S(A);
      s.NoShowStreak = 1;
      int trust = s.Trust;
      long cash = rig.Wallet.Total;
      long pay = ap.DexCoverPay(Value(rig, o, trust));
      Assert.That(pay, Is.GreaterThan(0));

      DealResult r = rig.Regs.DexCover(o.Id, Reg.At(1, 10, 30).TotalSeconds, rig.Econ, rig.Wallet, rig.Events);
      Assert.That(r.Outcome, Is.EqualTo(DealOutcome.Covered));
      Assert.That(r.Pay, Is.EqualTo(pay));
      Assert.That(r.Packs, Is.EqualTo(0));
      Assert.That(rig.Wallet.Total, Is.EqualTo(cash + pay));
      Assert.That(dex.State.Bond, Is.EqualTo(bond + ap.DexCoverBondCost));
      Assert.That(s.Trust, Is.EqualTo(trust));
      Assert.That(s.NoShowStreak, Is.EqualTo(0));
      Assert.That(rig.Board.Find(o.Id), Is.Null);
      Assert.That(rig.Drain().Any(e => e.Kind == SimEventKind.OrderClosed && e.Cue == OrderBoard.CueCovered), Is.True);

      Order ob = rig.OrderOf(B);
      r = rig.Regs.DexCover(ob.Id, Reg.At(1, 10, 31).TotalSeconds, rig.Econ, rig.Wallet, rig.Events);
      Assert.That(r.Outcome, Is.EqualTo(DealOutcome.Invalid), "perGameDay 1");
      Assert.That(rig.Board.Find(ob.Id), Is.Not.Null);
      Assert.That(rig.Drain().Any(e => e.Text == "dex.cover.no"), Is.True, "always say why");

      rig.Board.State.Orders.Clear();
      rig.Tick(Reg.At(2, 10));
      Order o2 = rig.OrderOf(A);
      Assert.That(rig.Regs.DexCover(o2.Id, Reg.At(2, 10, 30).TotalSeconds, rig.Econ, rig.Wallet, rig.Events).Outcome,
        Is.EqualTo(DealOutcome.Covered), "a new day allows another cover");
    }

    [Test]
    public void DexCover_BlockedBelowMinBond_WhenLate_OrWithoutSink()
    {
      var rig = Rig(new[] { M2Fixture.Regular(A) }, new[] { A });
      var ap = rig.Regs.Appointments;
      Order o = PlaceOn(rig, A, 1);
      long now = Reg.At(1, 10, 30).TotalSeconds;
      Assert.That(rig.Regs.DexCover(o.Id, now, rig.Econ, rig.Wallet, rig.Events).Outcome, Is.EqualTo(DealOutcome.Invalid), "no sink");

      Dex dex = NewDex(rig);
      rig.Regs.BondSink = dex;
      dex.State.Bond = ap.DexCoverMinBond - 1;
      Assert.That(rig.Regs.DexCover(o.Id, now, rig.Econ, rig.Wallet, rig.Events).Outcome, Is.EqualTo(DealOutcome.Invalid));
      Assert.That(dex.State.Bond, Is.EqualTo(ap.DexCoverMinBond - 1));

      dex.State.Bond = 80;
      dex.State.Late = true;
      Assert.That(rig.Regs.DexCover(o.Id, now, rig.Econ, rig.Wallet, rig.Events).Outcome, Is.EqualTo(DealOutcome.Invalid), "no bags until paid");
      Assert.That(rig.Board.Find(o.Id), Is.Not.Null);
    }
  }
}
