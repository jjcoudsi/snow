// M1-06: street deals (GAME_PLAN 8.1, D18, D19). HaggleBench, type shares, first-3-safe, counters,
// patience, robber, caller -> police investigate. Street RNG stream only.
using System.Collections.Generic;
using NUnit.Framework;
using Snow.Sim.Customers;
using Snow.Sim.Police;
using Snow.Sim.Tests.Core;

namespace Snow.Sim.Tests.StreetDealSuite
{
  public class StreetDealTests
  {
    GameDefs D;
    StreetTuning T;
    StreetDeal Deal;
    Pedestrians Peds;

    [SetUp]
    public void SetUp()
    {
      D = DefsLoader.Load(TuningTests.ReadData);
      T = StreetTuning.FromDefs(D);
      Deal = new StreetDeal(T);
      Peds = new Pedestrians(T);
    }

    static StreetCustomer C(StreetType t) => new StreetCustomer { Type = t };
    static readonly StreetRollContext Normal = new StreetRollContext { PlaySec = 600 };

    [Test]
    public void TuningFromCustomersJson()
    {
      Assert.That((T.K, T.R50, T.MaxRatio), Is.EqualTo((12.8, 1.19, 1.35)));
      Assert.That((T.PatienceRounds, T.RefusalsToWalk, T.AskStep), Is.EqualTo((3, 2, 5L)));
      Assert.That(T.Def(StreetType.Haggler).R50Offset, Is.EqualTo(-0.1).Within(1e-9));
      Assert.That(T.Def(StreetType.Haggler).Counters, Is.True);
      Assert.That(T.Def(StreetType.Buyer).Counters, Is.False);
      Assert.That(T.Def(StreetType.Robber).Tells, Is.EqualTo(new[] { "hands_in_pockets", "nervous_glance" }));
      Assert.That(T.CallerTalkDownCost, Is.EqualTo(10));
    }

    // ---- HaggleBench: GAME_PLAN price steps 1.0/1.1/1.2/1.3 x P0 -> 92/76/47/20 % (+-3) ----
    [TestCase(100L, 0.92)]
    [TestCase(110L, 0.76)]
    [TestCase(120L, 0.47)]
    [TestCase(130L, 0.20)]
    public void HaggleBench(long ask, double target)
    {
      Assert.That(Deal.AcceptChance(ask / 100.0), Is.EqualTo(target).Within(0.01));
      var rng = new SimRandom(42).Street;
      int n = 20000, sold = 0;
      for (int i = 0; i < n; i++)
      {
        var s = Deal.Open(C(StreetType.Buyer), "street_cut", 3, "boardwalk", 100, V3.Zero);
        if (Deal.Ask(s, ask, rng) == StreetDealPhase.Sold) sold++;
      }
      double rate = sold / (double)n;
      TestContext.WriteLine($"HaggleBench ask {ask / 100.0:0.00}x: {rate:P1} (target {target:P0})");
      Assert.That(rate, Is.EqualTo(target).Within(0.03));
    }

    [Test]
    public void AboveMaxRatioAlwaysRefusedWithoutARoll()
    {
      var rng = new SimRandom(1).Street;
      var before = rng.State;
      var s = Deal.Open(C(StreetType.Buyer), "street_cut", 3, null, 100, V3.Zero);
      Assert.That(Deal.Ask(s, 140, rng), Is.EqualTo(StreetDealPhase.Open));
      Assert.That(rng.State, Is.EqualTo(before));
      Assert.That(Deal.AcceptChance(1.36), Is.EqualTo(0));
      Assert.That(Deal.AcceptChance(1.35), Is.GreaterThan(0));
    }

    [Test]
    public void HagglerAcceptsLessOften()
    {
      Assert.That(Deal.AcceptChance(1.1, -0.1), Is.LessThan(Deal.AcceptChance(1.1)));
      Assert.That(Deal.AcceptChance(1.09, -0.1), Is.EqualTo(0.5).Within(1e-9));
    }

    [Test]
    public void TwoRefusalsAndTheyWalk()
    {
      var rng = new SimRandom(3).Street;
      var s = Deal.Open(C(StreetType.Buyer), "street_cut", 3, null, 100, V3.Zero);
      Deal.Ask(s, 200, rng);
      Assert.That(s.Phase, Is.EqualTo(StreetDealPhase.Open));
      Deal.Ask(s, 200, rng);
      Assert.That(s.Phase, Is.EqualTo(StreetDealPhase.Walked));
      Assert.That(s.Walk, Is.EqualTo(WalkReason.TooHigh));
      Assert.That(Deal.Ask(s, 50, rng), Is.EqualTo(StreetDealPhase.Walked));
    }

    [Test]
    public void HagglerCountersWithinRangeAndCounterCanBeTaken()
    {
      var rng = new SimRandom(5).Street;
      for (int i = 0; i < 500; i++)
      {
        var s = Deal.Open(C(StreetType.Haggler), "street_cut", 3, null, 100, V3.Zero);
        Deal.Ask(s, 200, rng);
        Assert.That(s.Phase, Is.EqualTo(StreetDealPhase.Countered));
        Assert.That(s.Counter, Is.InRange(85L, 105L));
        Assert.That(Deal.AcceptCounter(s), Is.True);
        Assert.That(s.Price, Is.EqualTo(s.Counter));
      }
    }

    [Test]
    public void BuyerDoesNotCounter()
    {
      var s = Deal.Open(C(StreetType.Buyer), "street_cut", 3, null, 100, V3.Zero);
      Deal.Ask(s, 200, new SimRandom(5).Street);
      Assert.That(s.Phase, Is.EqualTo(StreetDealPhase.Open));
      Assert.That(Deal.AcceptCounter(s), Is.False);
    }

    [Test]
    public void PatienceIsThreeRounds()
    {
      T.RefusalsToWalk = 99; // isolate patience
      var rng = new SimRandom(5).Street;
      var s = Deal.Open(C(StreetType.Buyer), "street_cut", 3, null, 100, V3.Zero);
      Deal.Ask(s, 200, rng); Deal.Ask(s, 200, rng);
      Assert.That(s.Phase, Is.EqualTo(StreetDealPhase.Open));
      Deal.Ask(s, 200, rng);
      Assert.That(s.Phase, Is.EqualTo(StreetDealPhase.Walked));
      Assert.That(s.Walk, Is.EqualTo(WalkReason.Patience));
    }

    [Test]
    public void SnapAskUsesFiveDollarSteps()
    {
      Assert.That(Deal.SnapAsk(66), Is.EqualTo(65));
      Assert.That(Deal.SnapAsk(68), Is.EqualTo(70));
      Assert.That(Deal.SnapAsk(1), Is.EqualTo(5));
    }

    [Test]
    public void BasePriceUsesM1PricesSaturationAndRiskyBonus()
    {
      var econ = EconomyRules.FromDefs(D);
      var sat = new Saturation(new SaturationState(), econ);
      long full = StreetDeal.BasePrice(econ, sat, "boardwalk", "street_cut", 3, 0);
      Assert.That(full, Is.EqualTo(Prices.PackPrice(econ, "street_cut", 3)));
      Assert.That(full, Is.EqualTo(66));
      Assert.That(StreetDeal.BasePrice(econ, sat, "boardwalk", "street_cut", 3, 0, 0.5), Is.EqualTo(99));
      string zone = econ.SaturationZones.Count > 0 ? econ.SaturationZones[0] : "boardwalk";
      sat.RecordSale(zone, "street_cut", 0);
      Assert.That(StreetDeal.BasePrice(econ, sat, zone, "street_cut", 3, 0), Is.LessThan(full));
    }

    // ---- types ----
    [Test]
    public void TypeSharesOver10kRolls()
    {
      var rng = new SimRandom(7).Street;
      var st = new StreetState { Approaches = 10 };
      var n = new int[4];
      for (int i = 0; i < 10000; i++) n[(int)Peds.Roll(st, Normal, rng).Type]++;
      double[] want = { 0.65, 0.20, 0.08, 0.07 };
      for (int k = 0; k < 4; k++)
      {
        TestContext.WriteLine($"{(StreetType)k}: {n[k] / 10000.0:P1}");
        Assert.That(n[k] / 10000.0, Is.EqualTo(want[k]).Within(0.02), ((StreetType)k).ToString());
      }
    }

    [Test]
    public void FirstThreeApproachesAreSafe()
    {
      var rng = new SimRandom(8).Street;
      for (int g = 0; g < 2000; g++)
      {
        var st = new StreetState();
        for (int i = 0; i < 3; i++)
          Assert.That(Peds.Roll(st, Normal, rng).Type, Is.AnyOf(StreetType.Buyer, StreetType.Haggler));
        Assert.That(st.Approaches, Is.EqualTo(3));
      }
    }

    [Test]
    public void NoRobberOrCallerBeforeMinuteFive()
    {
      var rng = new SimRandom(9).Street;
      var st = new StreetState { Approaches = 10 };
      var early = new StreetRollContext { PlaySec = 299 };
      for (int i = 0; i < 5000; i++)
        Assert.That(Peds.Roll(st, early, rng).Type, Is.AnyOf(StreetType.Buyer, StreetType.Haggler));
    }

    [Test]
    public void RobberAndCallerModifiers()
    {
      var w = new double[4];
      Peds.Weights(new StreetRollContext { PlaySec = 600, PistolVisible = true }, 10, w);
      Assert.That(w[2], Is.EqualTo(0.08 * 0.3).Within(1e-9));
      Peds.Weights(new StreetRollContext { PlaySec = 600, Night = true }, 10, w);
      Assert.That(w[2], Is.EqualTo(0.08 * 1.5).Within(1e-9));
      Peds.Weights(new StreetRollContext { PlaySec = 600, Known = true }, 10, w);
      Assert.That(w[3], Is.EqualTo(0.07 * 2).Within(1e-9));
    }

    [Test]
    public void TellsComeFromTheType()
    {
      var rng = new SimRandom(10).Street;
      var st = new StreetState { Approaches = 10 };
      for (int i = 0; i < 2000; i++)
      {
        var c = Peds.Roll(st, Normal, rng);
        var tells = T.Def(c.Type).Tells;
        Assert.That(tells, Contains.Item(c.Tell1));
        if (c.Tell2 != null) { Assert.That(tells, Contains.Item(c.Tell2)); Assert.That(c.Tell2, Is.Not.EqualTo(c.Tell1)); }
        if (c.Type == StreetType.Robber) Assert.That(c.Tell2, Is.Not.Null);
      }
    }

    [Test]
    public void ZoneMultipliers()
    {
      var rng = new SimRandom(11).Street;
      Assert.That(Peds.BuyerRateMul("boardwalk", rng), Is.InRange(2.0, 3.0));
      Assert.That(Peds.BuyerRateMul("depot_flats", rng), Is.EqualTo(0.5));
      Assert.That(Peds.BuyerRateMul("sunrise_row", rng), Is.EqualTo(1.0));
      var st = new StreetState { Approaches = 10 };
      var c = Peds.Roll(st, new StreetRollContext { PlaySec = 600, ZoneId = "depot_flats" }, rng);
      Assert.That(c.PriceBonus, Is.InRange(0.3, 0.5));
      Assert.That(Peds.Roll(st, Normal, rng).PriceBonus, Is.EqualTo(0));
    }

    [Test]
    public void RollsAreDeterministicPerSeed()
    {
      var a = new SimRandom(12).Street; var b = new SimRandom(12).Street;
      var sa = new StreetState { Approaches = 10 }; var sb = new StreetState { Approaches = 10 };
      for (int i = 0; i < 200; i++) Assert.That(Peds.Roll(sa, Normal, a).Type, Is.EqualTo(Peds.Roll(sb, Normal, b).Type));
    }

    // ---- robber / caller ----
    [Test]
    public void RobberGrabsOnOpen()
    {
      var s = Deal.Open(C(StreetType.Robber), "street_cut", 3, null, 100, V3.Zero);
      Assert.That(s.Phase, Is.EqualTo(StreetDealPhase.Robbed));
      Assert.That(T.RobberPacksGrabbed, Is.EqualTo(1));
      Assert.That((T.RobberHp, T.RobberRunSpeedMps), Is.EqualTo((60, 4.5)));
    }

    PoliceRules M1Police(out PoliceState ps)
    {
      var police = PoliceRules.ForM1(D, new SimRandom(1).Police);
      ps = new PoliceState();
      var near = ps.AddCop(1, new V3(30, 0, 0)); near.Facing = new V2(1, 0);
      var far = ps.AddCop(2, new V3(90, 0, 0)); far.Facing = new V2(1, 0);
      return police;
    }

    [Test]
    public void CallerCompletesCallAndNearestCopInvestigates()
    {
      var police = M1Police(out var ps);
      var q = new EventQueue();
      var spot = new V3(5, 0, 0);
      var s = Deal.Open(C(StreetType.Caller), "street_cut", 3, null, 100, spot);
      Assert.That(Deal.Ask(s, 100, new SimRandom(1).Street), Is.EqualTo(StreetDealPhase.Dialing));
      Assert.That(Deal.Tick(s, 2.9, police, ps, q), Is.EqualTo(-1));
      Assert.That(Deal.Tick(s, 0.2, police, ps, q), Is.EqualTo(1));
      Assert.That(s.Phase, Is.EqualTo(StreetDealPhase.Called));
      var cop = ps.Cop(1);
      Assert.That(cop.Mode, Is.EqualTo(CopMode.Investigate));
      Assert.That(cop.InvestigatePos, Is.EqualTo(spot));
      Assert.That(cop.Awareness, Is.EqualTo(police.M1Tuning.CallerInvestigateGain));
      Assert.That(ps.StarLevel, Is.EqualTo(0));
      Assert.That(ps.Cop(2).Mode, Is.EqualTo(CopMode.Patrol));
    }

    [Test]
    public void CallerTalkDownCostsTenAndStopsTheCall()
    {
      var police = M1Police(out var ps);
      var econ = EconomyRules.FromDefs(D);
      var wallet = new Wallet(new WalletState { Dirty = 25, LimitsDay = 1 }, econ);
      var s = Deal.Open(C(StreetType.Caller), "street_cut", 3, null, 100, V3.Zero);
      Deal.Ask(s, 100, new SimRandom(1).Street);
      Assert.That(Deal.WalkAway(s, WalkReason.PlayerLeft), Is.EqualTo(StreetDealPhase.Dialing));
      Assert.That(Deal.TalkDown(s, wallet), Is.True);
      Assert.That(wallet.Dirty, Is.EqualTo(15));
      Assert.That(Deal.Tick(s, 5, police, ps, null), Is.EqualTo(-1));
      Assert.That(ps.Cop(1).Mode, Is.EqualTo(CopMode.Patrol));
    }

    [Test]
    public void TalkDownNeedsTheCash()
    {
      var econ = EconomyRules.FromDefs(D);
      var wallet = new Wallet(new WalletState { Dirty = 5, LimitsDay = 1 }, econ);
      var s = Deal.Open(C(StreetType.Caller), "street_cut", 3, null, 100, V3.Zero);
      Deal.Ask(s, 100, new SimRandom(1).Street);
      Assert.That(Deal.TalkDown(s, wallet), Is.False);
      Assert.That(s.Phase, Is.EqualTo(StreetDealPhase.Dialing));
    }

    // ---- settle / panel closing ----
    [Test]
    public void SettleBooksCashSaturationUsualPriceAndSeenDealing()
    {
      var econ = EconomyRules.FromDefs(D);
      var wallet = new Wallet(new WalletState { Dirty = 0, LimitsDay = 1 }, econ);
      var sat = new Saturation(new SaturationState(), econ);
      string zone = econ.SaturationZones[0];
      var street = new StreetState();
      var police = M1Police(out var ps);
      var watcher = ps.AddCop(3, new V3(2, 0, 0)); watcher.Facing = new V2(-1, 0); watcher.ClearLine = true;
      var player = new PolicePlayerInput { Pos = V3.Zero, HasProduct = true };
      var q = new EventQueue();
      for (int i = 0; i < 3; i++)
      {
        Assert.That(Deal.ShowsUsualPrice(street, "street_cut"), Is.EqualTo(false));
        var s = Deal.Open(C(StreetType.Buyer), "street_cut", 3, zone, 66, V3.Zero);
        s.Phase = StreetDealPhase.Sold; s.Price = 66;
        Assert.That(Deal.Settle(s, wallet, sat, street, 0, police, ps, player, q), Is.True);
      }
      Assert.That(wallet.Dirty, Is.EqualTo(198));
      Assert.That(Deal.ShowsUsualPrice(street, "street_cut"), Is.True);
      Assert.That(sat.Ppm(zone, "street_cut", 0), Is.LessThan(EconomyRules.FullPpm));
      Assert.That(ps.StarLevel, Is.EqualTo(1)); // seen dealing close
    }

    [Test]
    public void SettleTakesDexStreetCutWhenActive()
    {
      var econ = EconomyRules.FromDefs(D);
      var rules = Snow.Sim.Story.DexRules.FromDefs(D);
      var state = Snow.Sim.Story.Dex.NewState(rules);
      state.Late = true; state.Owed = 300; state.ResetsSinceDue = rules.TakeCutFromReset;
      var dex = new Snow.Sim.Story.Dex(state, rules, econ);
      var wallet = new Wallet(new WalletState { Dirty = 0, LimitsDay = 1 }, econ);
      var s = Deal.Open(C(StreetType.Buyer), "street_cut", 3, null, 66, V3.Zero);
      s.Phase = StreetDealPhase.Sold; s.Price = 66;
      Deal.Settle(s, wallet, null, null, 0, null, null, default, null, dex);
      Assert.That(s.DexShare, Is.EqualTo(33));
      Assert.That(wallet.Dirty, Is.EqualTo(33));
      Assert.That(state.Owed, Is.EqualTo(267));
      // no Dex (or cut off): full price
      var s2 = Deal.Open(C(StreetType.Buyer), "street_cut", 3, null, 66, V3.Zero);
      s2.Phase = StreetDealPhase.Sold; s2.Price = 66;
      Deal.Settle(s2, wallet, null, null, 0, null, null, default, null);
      Assert.That(wallet.Dirty, Is.EqualTo(99));
    }

    [Test]
    public void PanelClosesOnSearchOrStars()
    {
      var s = Deal.Open(C(StreetType.Buyer), "street_cut", 3, null, 100, V3.Zero);
      var ps = new PoliceState();
      Assert.That(Deal.CheckPolice(s, ps), Is.False);
      ps.AddCop(1, V3.Zero, CopMode.Search);
      Assert.That(Deal.CheckPolice(s, ps), Is.True);
      Assert.That(s.Walk, Is.EqualTo(WalkReason.SearchStarted));
      var s2 = Deal.Open(C(StreetType.Buyer), "street_cut", 3, null, 100, V3.Zero);
      var ps2 = new PoliceState { StarLevel = 1 };
      Assert.That(Deal.CheckPolice(s2, ps2), Is.True);
      Assert.That(s2.Walk, Is.EqualTo(WalkReason.Stars));
    }
  }
}
