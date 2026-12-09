// Review of M1-06 street deals (commit 398f64c) by systems-designer. Adversarial checks only; the builder's
// own cases are in StreetDealTests.cs. Independent seeds for every bench. Tests marked
// [Ignore("M1-06 Fx ...")] describe required fixes in docs/studio/wave3/M1-06.md; remove the Ignore once fixed.
using System;
using System.Collections.Generic;
using NUnit.Framework;
using Snow.Sim.Customers;
using Snow.Sim.Police;
using Snow.Sim.Tests.Core;

namespace Snow.Sim.Tests.StreetReviewSuite
{
  public class StreetReviewTests
  {
    GameDefs D;
    StreetTuning T;
    StreetDeal Deal;
    Pedestrians Peds;
    EconomyRules Econ;

    [SetUp]
    public void SetUp()
    {
      D = DefsLoader.Load(TuningTests.ReadData);
      T = StreetTuning.FromDefs(D);
      Deal = new StreetDeal(T);
      Peds = new Pedestrians(T);
      Econ = EconomyRules.FromDefs(D);
    }

    /// <summary>Plays back fixed draws, then repeats the last one.</summary>
    sealed class Seq : IRandom
    {
      readonly float[] _v; int _i;
      public Seq(params float[] v) { _v = v; }
      public float Next01() => _v[Math.Min(_i++, _v.Length - 1)];
      public int Range(int a, int b) => b <= a ? a : a + (int)(Next01() * (b - a));
    }

    static StreetCustomer C(StreetType t) => new StreetCustomer { Type = t };
    static StreetRollContext Ctx(double sec = 900, string zone = null, bool night = false, bool pistol = false, bool known = false) =>
      new StreetRollContext { PlaySec = sec, ZoneId = zone, Night = night, PistolVisible = pistol, Known = known };

    static double Logistic(double r, double off = 0) => 1.0 / (1.0 + Math.Exp(12.8 * (r - (1.19 + off))));

    // ---------------------------------------------------------------- data (my files) ------------------

    [Test]
    public void EveryTypeHasExactlyTellsPerBuyerTellsAndNoTellIsShared()
    {
      Assert.That(T.TellsPerBuyer, Is.EqualTo(2));
      var seen = new HashSet<string>();
      double shares = 0;
      foreach (var def in T.Types)
      {
        Assert.That(def.Tells.Length, Is.EqualTo(T.TellsPerBuyer), def.Id);
        foreach (var tell in def.Tells) Assert.That(seen.Add(tell), Is.True, $"tell '{tell}' used by two types");
        shares += def.Share;
      }
      Assert.That(shares, Is.EqualTo(1.0).Within(1e-9));
      Assert.That(new[] { T.Types[0].Share, T.Types[1].Share, T.Types[2].Share, T.Types[3].Share },
        Is.EqualTo(new[] { 0.65, 0.20, 0.08, 0.07 }));
    }

    [Test]
    public void RiskyZonesHaveMoreRobbersAndCallersFromData()
    {
      Assert.That(T.RiskyRiskTypeMul, Is.GreaterThan(1.0)); // GAME_PLAN 8.1 "more robbers/callers"
      var w = new double[4]; var r = new double[4];
      Peds.Weights(Ctx(zone: "sunrise_row"), 10, w);
      Peds.Weights(Ctx(zone: "depot_flats"), 10, r);
      Assert.That(r[2], Is.EqualTo(w[2] * T.RiskyRiskTypeMul).Within(1e-12));
      Assert.That(r[3], Is.EqualTo(w[3] * T.RiskyRiskTypeMul).Within(1e-12));
      Assert.That((r[0], r[1]), Is.EqualTo((w[0], w[1])));
    }

    [Test]
    public void BusyAndRiskyZonesAreRealM1Zones()
    {
      Assert.That(T.BusyZones, Is.Not.Empty); Assert.That(T.RiskyZones, Is.Not.Empty);
      foreach (string z in T.BusyZones) Assert.That(Econ.SaturationZones, Does.Contain(z), "busy " + z);
      foreach (string z in T.RiskyZones) Assert.That(Econ.SaturationZones, Does.Contain(z), "risky " + z);
    }

    [Test]
    public void PoliceM108KeysAreInData()
    {
      Assert.That(D.Data.Double("police.stop.reachM", -1), Is.EqualTo(1.9));
      Assert.That(D.Data.Double("police.stop.searcherLoseSec", -1), Is.EqualTo(6));
      Assert.That(D.Data.Double("police.stop.fleeGraceSec", -1), Is.EqualTo(0.5));
      Assert.That(D.Data.Double("police.hearing.investigateLookSec", -1), Is.EqualTo(5));
      Assert.That(D.Data.Double("police.hearing.investigateArriveM", -1), Is.EqualTo(1.5));
      Assert.That(D.Data.Double("police.hearing.investigateMaxSec", -1), Is.EqualTo(20));
      Assert.That(D.Data.Double("police.stop.reachM", -1), Is.EqualTo(D.Data.Double("police.stars.arrest.rangeM", -2)));
    }

    // ---------------------------------------------------------------- tells ----------------------------

    [Test]
    public void EveryRolledCustomerShowsTwoDistinctTellsOfItsOwnType()
    {
      var rng = new SimRandom(424242).Street;
      var st = new StreetState { Approaches = 50 };
      var hits = new Dictionary<string, int>();
      for (int i = 0; i < 20000; i++)
      {
        var c = Peds.Roll(st, Ctx(), rng);
        string[] tells = T.Def(c.Type).Tells;
        Assert.That(c.Tell1, Is.Not.Null); Assert.That(c.Tell2, Is.Not.Null);
        Assert.That(c.Tell1, Is.Not.EqualTo(c.Tell2));
        Assert.That(tells, Does.Contain(c.Tell1)); Assert.That(tells, Does.Contain(c.Tell2));
        hits[c.Tell1] = hits.TryGetValue(c.Tell1, out int n) ? n + 1 : 1;
      }
      foreach (var def in T.Types) foreach (var t in def.Tells) Assert.That(hits.ContainsKey(t), Is.True, $"{t} never leads");
    }

    // ---------------------------------------------------------------- HaggleBench (own seeds) -----------

    [TestCase(50L, 2027UL)]
    [TestCase(100L, 31337UL)]
    [TestCase(200L, 99173UL)]
    public void HaggleBenchPlanStepsOwnSeeds(long p0, ulong seed)
    {
      double[] ratios = { 1.0, 1.1, 1.2, 1.3 };
      double[] target = { 0.92, 0.76, 0.47, 0.20 };
      var rng = new SimRandom(seed).Street;
      const int N = 40000;
      for (int k = 0; k < 4; k++)
      {
        long ask = (long)Math.Round(p0 * ratios[k]);
        Assert.That(ask % T.AskStep, Is.EqualTo(0), "plan step must sit on the $5 grid");
        int sold = 0;
        for (int i = 0; i < N; i++)
        {
          var s = Deal.Open(C(StreetType.Buyer), "street_cut", 3, null, p0, V3.Zero);
          if (Deal.Ask(s, ask, rng) == StreetDealPhase.Sold) sold++;
        }
        double rate = sold / (double)N;
        TestContext.WriteLine($"P0 {p0} seed {seed} ask {ratios[k]:0.0}x: {rate:P1} (plan {target[k]:P0})");
        Assert.That(rate, Is.EqualTo(target[k]).Within(0.03));
      }
    }

    [Test]
    public void HaggleBenchStreetCutRealGrid()
    {
      // P0 66 (Street Cut mix 3): the $5 grid gives 65/70/75/80/85/90 -> r 0.985..1.364; 90 is over 1.35x.
      var rng = new SimRandom(77001).Street;
      const int N = 40000;
      foreach (long ask in new long[] { 65, 70, 75, 80, 85, 90 })
      {
        int sold = 0;
        for (int i = 0; i < N; i++)
        {
          var s = Deal.Open(C(StreetType.Buyer), "street_cut", 3, null, 66, V3.Zero);
          if (Deal.Ask(s, ask, rng) == StreetDealPhase.Sold) sold++;
        }
        double r = ask / 66.0, want = r > 1.35 ? 0 : Logistic(r), got = sold / (double)N;
        TestContext.WriteLine($"P0 66 ask {ask} (r {r:0.000}): {got:P1} (curve {want:P1})");
        Assert.That(got, Is.EqualTo(want).Within(0.02));
      }
    }

    [Test]
    public void HagglerBenchUsesShiftedMidpoint()
    {
      var rng = new SimRandom(55511).Street;
      const int N = 40000;
      foreach (double ratio in new[] { 1.0, 1.1, 1.2 })
      {
        int sold = 0;
        for (int i = 0; i < N; i++)
        {
          var s = Deal.Open(C(StreetType.Haggler), "street_cut", 3, null, 100, V3.Zero);
          if (Deal.Ask(s, (long)Math.Round(100 * ratio), rng) == StreetDealPhase.Sold) sold++;
        }
        Assert.That(sold / (double)N, Is.EqualTo(Logistic(ratio, -0.10)).Within(0.02), $"haggler {ratio}x");
      }
    }

    [Test]
    public void CurveIsMonotoneAndCapIsExact()
    {
      double prev = 1;
      for (double r = 0.5; r <= 1.35; r += 0.01) { double p = Deal.AcceptChance(r); Assert.That(p, Is.LessThanOrEqualTo(prev)); prev = p; }
      Assert.That(Deal.AcceptChance(1.35), Is.EqualTo(Logistic(1.35)).Within(1e-12));
      Assert.That(Deal.AcceptChance(1.3501), Is.EqualTo(0));
      Assert.That(Deal.AcceptChance(double.NaN), Is.EqualTo(0));
      Assert.That(Deal.AcceptChance(double.PositiveInfinity), Is.EqualTo(0));
    }

    [Test]
    public void OverTheCapNeverSellsEvenWithALuckyDraw()
    {
      var s = Deal.Open(C(StreetType.Buyer), "street_cut", 3, null, 66, V3.Zero);
      Assert.That(Deal.Ask(s, 90, new Seq(0f)), Is.Not.EqualTo(StreetDealPhase.Sold)); // 1.364x
      Assert.That(Deal.Ask(s, 90, new Seq(0f)), Is.EqualTo(StreetDealPhase.Walked));
      Assert.That(s.Walk, Is.EqualTo(WalkReason.TooHigh));
    }

    // ---------------------------------------------------------------- refusals, counters, patience -----

    [Test]
    public void BuyerWalksOnTheSecondRefusalWhateverTheAsk()
    {
      var s = Deal.Open(C(StreetType.Buyer), "street_cut", 3, null, 100, V3.Zero);
      Assert.That(Deal.Ask(s, 100, new Seq(0.99f)), Is.EqualTo(StreetDealPhase.Open));
      Assert.That(Deal.Ask(s, 95, new Seq(0.99f)), Is.EqualTo(StreetDealPhase.Walked));
      Assert.That(s.Walk, Is.EqualTo(WalkReason.Refusals));
      Assert.That(s.Rounds, Is.EqualTo(2));
      Assert.That(Deal.AcceptCounter(s), Is.False);
    }

    [Test]
    public void HagglerCounterRangeOverManyDraws()
    {
      var rng = new SimRandom(60606).Street;
      long lo = long.MaxValue, hi = 0;
      for (int i = 0; i < 20000; i++)
      {
        var s = Deal.Open(C(StreetType.Haggler), "street_cut", 3, null, 66, V3.Zero);
        Deal.Ask(s, 90, rng);
        Assert.That(s.Phase, Is.EqualTo(StreetDealPhase.Countered));
        lo = Math.Min(lo, s.Counter); hi = Math.Max(hi, s.Counter);
      }
      Assert.That(lo, Is.EqualTo((long)Math.Round(66 * 0.85, MidpointRounding.AwayFromZero)));
      Assert.That(hi, Is.InRange(68L, 69L)); // 66 x 1.05 = 69.3, u < 1
    }

    [Test]
    public void HagglerSecondRefusalWalksInsteadOfCountering()
    {
      var s = Deal.Open(C(StreetType.Haggler), "street_cut", 3, null, 100, V3.Zero);
      Deal.Ask(s, 130, new Seq(0.99f, 0.5f));
      Assert.That(s.Phase, Is.EqualTo(StreetDealPhase.Countered));
      Assert.That(Deal.Ask(s, 120, new Seq(0.99f)), Is.EqualTo(StreetDealPhase.Walked));
      Assert.That(Deal.AcceptCounter(s), Is.False, "a stale counter can't be taken after they walk");
    }

    [Test]
    public void PatienceNeverBindsBeforeTwoRefusals()
    {
      // Every unsold round is a refusal, so with refusalsToWalk 2 < patienceRounds 3 the walk always
      // comes from refusals (design note in M1-06.md, not a fix).
      var rng = new SimRandom(8080).Street;
      for (int i = 0; i < 5000; i++)
      {
        var s = Deal.Open(C(i % 2 == 0 ? StreetType.Buyer : StreetType.Haggler), "street_cut", 3, null, 100, V3.Zero);
        while (!s.Closed) Deal.Ask(s, 125, rng);
        Assert.That(s.Rounds, Is.LessThanOrEqualTo(T.RefusalsToWalk));
        if (s.Phase == StreetDealPhase.Walked) Assert.That(s.Walk, Is.EqualTo(WalkReason.Refusals));
      }
    }

    [Test]
    public void CounterIsNeverAboveTheRefusedAsk()
    {
      var s = Deal.Open(C(StreetType.Haggler), "street_cut", 3, null, 100, V3.Zero);
      Deal.Ask(s, 90, new Seq(0.999f, 0.99f)); // refuses $90 (p 0.92), counter draw u 0.99 -> $105
      Assert.That(s.Phase, Is.EqualTo(StreetDealPhase.Countered));
      Assert.That(s.Counter, Is.LessThan(90));
    }

    // ---------------------------------------------------------------- bad asks / zero product ----------

    [Test]
    public void NonPositiveAskNeverSells()
    {
      foreach (long ask in new long[] { 0, -5, long.MinValue })
      {
        var s = Deal.Open(C(StreetType.Buyer), "street_cut", 3, null, 66, V3.Zero);
        Assert.That(Deal.Ask(s, ask, new Seq(0f)), Is.Not.EqualTo(StreetDealPhase.Sold), $"ask {ask}");
      }
    }

    [Test]
    public void ZeroProductGivesZeroBasePrice()
    {
      var sat = new Saturation(new SaturationState(), Econ);
      Assert.That(StreetDeal.BasePrice(Econ, sat, "boardwalk", "street_cut", 0, 0), Is.EqualTo(0)); // mix 0 not allowed
      Assert.That(StreetDeal.BasePrice(Econ, sat, "boardwalk", "no_such_product", 3, 0), Is.EqualTo(0));
      Assert.That(StreetDeal.BasePrice(Econ, sat, "boardwalk", null, 3, 0), Is.EqualTo(0));
      var s = Deal.Open(C(StreetType.Buyer), "street_cut", 0, null, 0, V3.Zero);
      Assert.That(Deal.Ask(s, 5, new Seq(0f)), Is.EqualTo(StreetDealPhase.Open));
    }

    [Test]
    public void ZeroProductCanNeverBeSold()
    {
      var s = Deal.Open(C(StreetType.Haggler), "street_cut", 0, null, 0, V3.Zero);
      Deal.Ask(s, 5, new Seq(0.5f));
      Assert.That(Deal.AcceptCounter(s), Is.False);
      Assert.That(s.Phase, Is.Not.EqualTo(StreetDealPhase.Sold));
    }

    [Test]
    public void SettleIsOncePerPanel()
    {
      var wallet = new Wallet(new WalletState { Dirty = 0, LimitsDay = 1 }, Econ);
      var street = new StreetState();
      var s = Deal.Open(C(StreetType.Buyer), "street_cut", 3, null, 66, V3.Zero);
      Assert.That(Deal.Ask(s, 65, new Seq(0f)), Is.EqualTo(StreetDealPhase.Sold));
      Deal.Settle(s, wallet, null, street, 0, null, null, default, null);
      Deal.Settle(s, wallet, null, street, 0, null, null, default, null);
      Assert.That(wallet.Dirty, Is.EqualTo(65));
      Assert.That(street.SalesOf("street_cut"), Is.EqualTo(1));
    }

    // ---------------------------------------------------------------- saturation / price --------------

    [Test]
    public void MaxSaturationFloorsTheVariablePartAt60Percent()
    {
      var sat = new Saturation(new SaturationState(), Econ);
      string zone = Econ.SaturationZones[0];
      long prev = StreetDeal.BasePrice(Econ, sat, zone, "street_cut", 3, 0);
      Assert.That(prev, Is.EqualTo(66));
      for (int i = 0; i < 200; i++)
      {
        sat.RecordSale(zone, "street_cut", 0);
        long p = StreetDeal.BasePrice(Econ, sat, zone, "street_cut", 3, 0);
        Assert.That(p, Is.LessThanOrEqualTo(prev)); prev = p;
      }
      // 10 + 3 x 22 x 0.85 x 0.60 = 43.66 -> 44; risky +50% on the whole pack -> 66
      Assert.That(prev, Is.EqualTo(44));
      Assert.That(StreetDeal.BasePrice(Econ, sat, zone, "street_cut", 3, 0, 0.5), Is.EqualTo(66));
      // other zones and products untouched
      string other = Econ.SaturationZones[1];
      Assert.That(StreetDeal.BasePrice(Econ, sat, other, "street_cut", 3, 0), Is.EqualTo(66));
      // 2% per real minute: back to full after 20 real minutes from the floor
      long fullAt = 20L * Econ.GameSecondsPerRealMinute;
      Assert.That(StreetDeal.BasePrice(Econ, sat, zone, "street_cut", 3, fullAt), Is.EqualTo(66));
      Assert.That(StreetDeal.BasePrice(Econ, sat, zone, "street_cut", 3, fullAt / 2), Is.InRange(45L, 65L));
    }

    [Test]
    public void SettledSalesFeedSaturation()
    {
      var sat = new Saturation(new SaturationState(), Econ);
      string zone = Econ.SaturationZones[0];
      var wallet = new Wallet(new WalletState { Dirty = 0, LimitsDay = 1 }, Econ);
      var street = new StreetState();
      var rng = new SimRandom(1212).Street;
      int sales = 0;
      for (int i = 0; i < 30; i++)
      {
        long p0 = StreetDeal.BasePrice(Econ, sat, zone, "street_cut", 3, 0);
        var s = Deal.Open(C(StreetType.Buyer), "street_cut", 3, zone, p0, V3.Zero);
        if (Deal.Ask(s, Deal.SnapAsk(p0), rng) != StreetDealPhase.Sold) continue;
        Deal.Settle(s, wallet, sat, street, 0, null, null, default, null);
        sales++;
      }
      Assert.That(street.SalesOf("street_cut"), Is.EqualTo(sales));
      int want = EconomyRules.FullPpm;
      for (int i = 0; i < sales; i++) want = Math.Max(Econ.SatFloorPpm, (int)((long)want * Econ.SatPerSalePpm / EconomyRules.FullPpm));
      Assert.That(sat.Ppm(zone, "street_cut", 0), Is.EqualTo(want));
    }

    // ---------------------------------------------------------------- type shares and the safe start ---

    [Test]
    public void SharesOwnSeedTight()
    {
      var rng = new SimRandom(271828).Street;
      var st = new StreetState { Approaches = 3 };
      var n = new int[4]; const int N = 100000;
      for (int i = 0; i < N; i++) n[(int)Peds.Roll(st, Ctx(300), rng).Type]++;
      double[] want = { 0.65, 0.20, 0.08, 0.07 };
      for (int k = 0; k < 4; k++) Assert.That(n[k] / (double)N, Is.EqualTo(want[k]).Within(0.006), ((StreetType)k).ToString());
    }

    [Test]
    public void ModifiersStackAndRenormalise()
    {
      // night + depot yard + Known: robber 0.08 x 1.5 x m, caller 0.07 x 2 x m
      double m = T.RiskyRiskTypeMul;
      double rob = 0.08 * 1.5 * m, call = 0.07 * 2 * m, sum = 0.85 + rob + call;
      var rng = new SimRandom(141421).Street;
      var st = new StreetState { Approaches = 3 };
      var n = new int[4]; const int N = 100000;
      for (int i = 0; i < N; i++) n[(int)Peds.Roll(st, Ctx(zone: "depot_flats", night: true, known: true), rng).Type]++;
      Assert.That(n[2] / (double)N, Is.EqualTo(rob / sum).Within(0.006));
      Assert.That(n[3] / (double)N, Is.EqualTo(call / sum).Within(0.006));
      // pistol visible beats night for robbers
      var w = new double[4];
      Peds.Weights(Ctx(night: true, pistol: true), 3, w);
      Assert.That(w[2], Is.EqualTo(0.08 * 0.3 * 1.5).Within(1e-12));
    }

    [Test]
    public void FirstThreeSafeEvenAfterMinuteFiveAndNoneBeforeMinuteFiveEvenAfterThree()
    {
      var rng = new SimRandom(1618).Street;
      for (int g = 0; g < 3000; g++)
      {
        var st = new StreetState();
        for (int i = 0; i < 3; i++)
          Assert.That(Peds.Roll(st, Ctx(3600, "depot_flats", night: true, known: true), rng).Type,
            Is.AnyOf(StreetType.Buyer, StreetType.Haggler));
      }
      var late = new StreetState { Approaches = 1000 };
      for (int i = 0; i < 20000; i++)
        Assert.That(Peds.Roll(late, Ctx(299.999, "depot_flats", night: true, known: true), rng).Type,
          Is.AnyOf(StreetType.Buyer, StreetType.Haggler));
      // the boundary: exactly minute 5 and the 4th approach allow both risk types
      var w = new double[4];
      Peds.Weights(Ctx(300), 3, w);
      Assert.That(w[2], Is.GreaterThan(0)); Assert.That(w[3], Is.GreaterThan(0));
      Peds.Weights(Ctx(300), 2, w);
      Assert.That(w[2] + w[3], Is.EqualTo(0));
    }

    [Test]
    public void SafeStartKeepsTheBuyerHagglerRatio()
    {
      var rng = new SimRandom(4040).Street;
      int hag = 0; const int N = 40000;
      for (int i = 0; i < N; i++) if (Peds.Roll(new StreetState(), Ctx(0), rng).Type == StreetType.Haggler) hag++;
      Assert.That(hag / (double)N, Is.EqualTo(0.20 / 0.85).Within(0.01));
    }

    [Test]
    public void ExtremeDrawsNeverPickAZeroWeightType()
    {
      foreach (float u in new[] { 0f, 0.9999999f })
      {
        var c = Peds.Roll(new StreetState(), Ctx(0), new Seq(u));
        Assert.That(c.Type, Is.AnyOf(StreetType.Buyer, StreetType.Haggler));
      }
    }

    // ---------------------------------------------------------------- robber ---------------------------

    [Test]
    public void RobberCannotBeHaggledOrTalkedDown()
    {
      var wallet = new Wallet(new WalletState { Dirty = 100, LimitsDay = 1 }, Econ);
      var s = Deal.Open(C(StreetType.Robber), "street_cut", 3, null, 66, V3.Zero);
      Assert.That(s.Phase, Is.EqualTo(StreetDealPhase.Robbed));
      Assert.That(Deal.Ask(s, 5, new Seq(0f)), Is.EqualTo(StreetDealPhase.Robbed));
      Assert.That(Deal.TalkDown(s, wallet), Is.False);
      Assert.That(Deal.Settle(s, wallet, null, null, 0, null, null, default, null), Is.False);
      Assert.That(wallet.Dirty, Is.EqualTo(100));
      Assert.That(Deal.WalkAway(s, WalkReason.PlayerLeft), Is.EqualTo(StreetDealPhase.Robbed));
    }

    // ---------------------------------------------------------------- caller ---------------------------

    PoliceRules Police(out PoliceState ps)
    {
      var police = PoliceRules.ForM1(D, new SimRandom(3).Police);
      ps = new PoliceState();
      ps.AddCop(1, new V3(40, 0, 0)).Facing = new V2(1, 0);
      ps.AddCop(2, new V3(-12, 0, 0)).Facing = new V2(-1, 0);
      return police;
    }

    [Test]
    public void BrokePlayerCannotTalkDownAndTheCallLands()
    {
      var police = Police(out var ps);
      foreach (long cash in new long[] { 0, 9 })
      {
        var wallet = new Wallet(new WalletState { Dirty = cash, LimitsDay = 1 }, Econ);
        var s = Deal.Open(C(StreetType.Caller), "street_cut", 3, null, 66, new V3(1, 0, 0));
        Assert.That(Deal.Ask(s, 65, new Seq(0f)), Is.EqualTo(StreetDealPhase.Dialing), "a caller refuses even a sure sale");
        Assert.That(Deal.TalkDown(s, wallet), Is.False);
        Assert.That(wallet.Dirty, Is.EqualTo(cash));
        Assert.That(Deal.Tick(s, 3.0, police, ps, null), Is.EqualTo(2), "nearest cop (12 m) goes");
        Assert.That(s.Phase, Is.EqualTo(StreetDealPhase.Called));
      }
      Assert.That(ps.StarLevel, Is.EqualTo(0));
      Assert.That(ps.Cop(2).Awareness, Is.LessThan(100f), "two calls: +40 each, still no stop by itself");
    }

    [Test]
    public void TalkDownAtExactlyTenDollarsAndOnlyWhileDialling()
    {
      var police = Police(out var ps);
      var wallet = new Wallet(new WalletState { Dirty = 10, LimitsDay = 1 }, Econ);
      var s = Deal.Open(C(StreetType.Caller), "street_cut", 3, null, 66, V3.Zero);
      Assert.That(Deal.TalkDown(s, wallet), Is.False, "not dialling yet");
      Deal.Ask(s, 65, new Seq(0f));
      Assert.That(Deal.Tick(s, 1.5, police, ps, null), Is.EqualTo(-1));
      Assert.That(Deal.TalkDown(s, wallet), Is.True);
      Assert.That(wallet.Dirty, Is.EqualTo(0));
      Assert.That(Deal.TalkDown(s, wallet), Is.False, "pays once");
      Assert.That(Deal.Tick(s, 10, police, ps, null), Is.EqualTo(-1));
      Assert.That(ps.Cop(2).Mode, Is.EqualTo(CopMode.Patrol));
    }

    [Test]
    public void DialIsThreeSecondsAndSurvivesThePanelClosing()
    {
      var police = Police(out var ps);
      var s = Deal.Open(C(StreetType.Caller), "street_cut", 3, null, 66, V3.Zero);
      Deal.Ask(s, 65, new Seq(0f));
      Assert.That(Deal.CheckPolice(s, new PoliceState { StarLevel = 1 }), Is.False);
      Assert.That(Deal.WalkAway(s, WalkReason.Damage), Is.EqualTo(StreetDealPhase.Dialing));
      Assert.That(Deal.Tick(s, double.NaN, police, ps, null), Is.EqualTo(-1));
      Assert.That(Deal.Tick(s, -1, police, ps, null), Is.EqualTo(-1));
      Assert.That(Deal.Tick(s, 2.999, police, ps, null), Is.EqualTo(-1));
      Assert.That(s.Phase, Is.EqualTo(StreetDealPhase.Dialing));
      Assert.That(Deal.Tick(s, 0.001, police, ps, null), Is.EqualTo(2));
      Assert.That(Deal.Tick(s, 5, police, ps, null), Is.EqualTo(-1), "a call lands once");
    }

    [Test]
    public void CallWithNoCopsIsHarmless()
    {
      var police = PoliceRules.ForM1(D, new SimRandom(3).Police);
      var ps = new PoliceState();
      var s = Deal.Open(C(StreetType.Caller), "street_cut", 3, null, 66, V3.Zero);
      Deal.Ask(s, 65, new Seq(0f));
      Assert.That(Deal.Tick(s, 3, police, ps, new EventQueue()), Is.EqualTo(-1));
      Assert.That(s.Phase, Is.EqualTo(StreetDealPhase.Called));
      Assert.That(ps.StarLevel, Is.EqualTo(0));
    }
  }
}
