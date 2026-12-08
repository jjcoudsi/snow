// M1-07: regulars Jo, Brenda, Walt (GAME_PLAN 8.2, customers.json): trust table, tiers, orders and windows,
// refusals, misses, snitching, leaving, win-back, idle decay, stage gate reachability.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Snow.Sim.Tests.Customers
{
  static class Reg
  {
    public const string Jo = "skater_jo", Brenda = "brenda", Walt = "old_walt", SC = "street_cut", BP = "beach_powder";
    public static GameDefs Defs() => DefsLoader.Load(Snow.Sim.Tests.Core.TuningTests.ReadData);

    public static GameClock At(int day, int hour, int minute = 0) =>
      GameClock.FromSave(GameClock.AbsoluteSeconds(day, hour * 60 + minute), 0);

    public sealed class Rig
    {
      public GameDefs Defs;
      public OrderBoard Board;
      public Regulars Regs;
      public EconomyRules Econ;
      public Inventory Bag;
      public Wallet Wallet;
      public EventQueue Events = new EventQueue();
      public List<SimEvent> Drain() { var l = new List<SimEvent>(); Events.Drain(l); return l; }
      public RegularState S(string id) => Regs.Get(id);
      public void Give(string product, int mix, int n = 1) { for (int i = 0; i < n; i++) Bag.TryAdd(new PackItem(product, mix)); }
      public void Tick(GameClock c) => Board.Tick(0.05, c, Events);
      public Order OrderOf(string id) => Board.Open.FirstOrDefault(o => o.CustomerId == id);
      public DealResult Deliver(string id, GameClock c, bool copSaw = false) =>
        Board.Deliver(OrderOf(id).Id, Bag, Wallet, Econ, c.TotalSeconds, copSaw, Events);
    }

    public static Rig Make(ulong seed = 1, RegularsRules rules = null)
    {
      var defs = Defs();
      var rng = new SimRandom(seed).Street;
      var regs = new Regulars(new RegularsState(), rules ?? RegularsRules.FromDefs(defs), rng);
      var econ = EconomyRules.FromDefs(defs);
      return new Rig
      {
        Defs = defs,
        Regs = regs,
        Econ = econ,
        Board = new OrderBoard(new CustomersState(), OrderRules.FromDefs(defs), rng, new WorldState(), regs) { Econ = econ },
        Bag = new Inventory(new InventoryState { PackCapacity = 6, LooseCanCapacity = 24 }),
        Wallet = new Wallet(new WalletState { LimitsDay = 1 }, econ),
      };
    }
  }

  public class M1TrustTableTests
  {
    static TrustRules T() => TrustRules.FromDefs(Reg.Defs());

    [Test]
    public void DataGivesTheThreeRegularsAndUnlimitedWinBack()
    {
      var defs = Reg.Defs();
      Assert.That(defs.Errors, Is.Empty);
      var r = RegularsRules.FromDefs(defs);
      Assert.That(r.Regulars.Select(d => d.Id), Is.EqualTo(new[] { Reg.Jo, Reg.Brenda, Reg.Walt }));
      Assert.That(r.Regulars.Select(d => (d.ProductId, d.MinMix, d.PacksMin, d.PacksMax, d.Snitchy)), Is.EqualTo(new[]
        { (Reg.SC, 1, 1, 2, 0), (Reg.BP, 2, 2, 2, 0), (Reg.BP, 3, 1, 1, 3) }));
      Assert.That(r.Regulars.Select(d => d.TextPrefix), Is.EqualTo(new[] { "jo", "brenda", "walt" }));
      Assert.That(r.Def(Reg.Walt).OrderEveningBefore, Is.True);
      Assert.That(r.Def(Reg.Walt).OrderTextMinute, Is.EqualTo(20 * 60));
      Assert.That((r.Def(Reg.Jo).Windows[0].From, r.Def(Reg.Jo).Windows[0].To), Is.EqualTo((13 * 60, 18 * 60)));
      Assert.That(r.Trust.WinBackOncePerRegular, Is.False);
      Assert.That((r.MaxOpenTotal, r.DueMinutes, r.StageGateTrust), Is.EqualTo((3, 180, 40)));
      Assert.That(r.Trust.Tiers.Select(t => t.Id), Is.EqualTo(new[] { "cold", "customer", "regular", "trusted" }));
    }

    [TestCase(0, 0, 8)]
    [TestCase(20, 0, 7)]   // 8 × 130/150 = 6.93
    [TestCase(34, 0, 6)]   // 6.19
    [TestCase(75, 0, 4)]
    [TestCase(100, 0, 3)]  // 2.67
    [TestCase(20, 1, 9)]
    [TestCase(20, 3, 13)]  // extra capped at +6
    [TestCase(20, 5, 13)]
    [TestCase(20, -2, 7)]
    public void OnTimeGain(int tr, int extraCans, int gain) => Assert.That(T().OnTimeGainFor(tr, extraCans), Is.EqualTo(gain));

    [TestCase(0, 0, "cold")]
    [TestCase(19, 0, "cold")]
    [TestCase(20, 1, "customer")]
    [TestCase(39, 1, "customer")]
    [TestCase(40, 2, "regular")]
    [TestCase(59, 2, "regular")]
    [TestCase(60, 3, "trusted")]
    [TestCase(99, 4, "trusted")]  // loyal (80) is M2
    [TestCase(100, 5, "trusted")]
    public void PipsAndTiers(int tr, int pips, string tier)
    {
      var t = T();
      Assert.That(t.PipsOf(tr), Is.EqualTo(pips));
      Assert.That(t.TierOf(tr).Id, Is.EqualTo(tier));
    }

    [TestCase(10, 1, 2, 1)]  // Jo: cold asks 1
    [TestCase(20, 1, 2, 1)]
    [TestCase(39, 1, 2, 1)]
    [TestCase(40, 1, 2, 2)]  // 1 + floor(40/30)
    [TestCase(90, 1, 2, 2)]  // Jo caps at 2
    [TestCase(10, 2, 2, 1)]  // Brenda cold: one pack
    [TestCase(20, 2, 2, 2)]
    [TestCase(90, 2, 2, 2)]
    [TestCase(90, 1, 1, 1)]  // Walt always 1
    [TestCase(60, 1, 5, 3)]  // generic: 1 + 2
    [TestCase(95, 1, 5, 3)]  // M1 max 3
    public void PacksPerOrder(int tr, int min, int max, int packs) => Assert.That(T().PacksFor(tr, min, max), Is.EqualTo(packs));

    [Test]
    public void PriceRateAndSnitchChance()
    {
      var t = T();
      Assert.That((t.PriceMulBpOf(39), t.PriceMulBpOf(40), t.PriceMulBpOf(70)), Is.EqualTo((10000, 10500, 10500)));
      Assert.That(t.SnitchChanceBp(20, 3), Is.EqualTo(0));
      Assert.That(t.SnitchChanceBp(10, 0), Is.EqualTo(1500));
      Assert.That(t.SnitchChanceBp(10, 3), Is.EqualTo(4500));
      Assert.That(t.SnitchChanceBp(0, 3), Is.EqualTo(5000)); // capped at 0.5
      Assert.That(t.SnitchKnownFloorBp, Is.EqualTo(6000));
    }

    [Test]
    public void IdleTable()
    {
      var t = T();
      Assert.That(t.AfterIdle(50, 1), Is.EqualTo(50));
      Assert.That(t.AfterIdle(50, 2), Is.EqualTo(47));
      Assert.That(t.AfterIdle(50, 3), Is.EqualTo(44));
      Assert.That(t.AfterIdle(50, 20), Is.EqualTo(30));
      Assert.That(t.AfterIdle(25, 20), Is.EqualTo(25));
    }
  }

  public class M1RegularOrderTests
  {
    [Test]
    public void JoOrdersAtWindowStartWithDueThreeHoursLater()
    {
      var g = Reg.Make();
      g.Regs.Unlock(Reg.Jo, Reg.At(1, 9).TotalSeconds);
      g.Tick(Reg.At(1, 12, 59));
      Assert.That(g.Board.Open, Is.Empty);
      g.Tick(Reg.At(1, 13));
      Order o = g.OrderOf(Reg.Jo);
      Assert.That(o, Is.Not.Null);
      Assert.That((o.ProductId, o.MinMix, o.Packs), Is.EqualTo((Reg.SC, 1, 1)));
      Assert.That(new[] { "arcade_front", "boardwalk_billboard" }, Does.Contain(o.DropId));
      Assert.That(o.DueAt, Is.EqualTo(Reg.At(1, 16).TotalSeconds));
      Assert.That(o.ExpiresAt, Is.EqualTo(Reg.At(1, 17).TotalSeconds));
      Assert.That(g.Drain().Any(e => e.Kind == SimEventKind.Text && e.Text.StartsWith("jo.order.") && e.Value == o.Id), Is.True);
      g.Tick(Reg.At(1, 13, 30));
      Assert.That(g.Board.Open.Count, Is.EqualTo(1));
    }

    [Test]
    public void LateInTheWindowDueIsTheWindowEnd()
    {
      var g = Reg.Make();
      g.Regs.Unlock(Reg.Jo, 0);
      g.Tick(Reg.At(1, 17, 1));
      Assert.That(g.OrderOf(Reg.Jo).DueAt, Is.EqualTo(Reg.At(1, 18).TotalSeconds));
    }

    [Test]
    public void OneOrderPerWindowPerDay()
    {
      var g = Reg.Make();
      g.Regs.Unlock(Reg.Jo, 0);
      g.Tick(Reg.At(1, 13));
      g.Give(Reg.SC, 1);
      Assert.That(g.Deliver(Reg.Jo, Reg.At(1, 14)).Ok, Is.True);
      g.Tick(Reg.At(1, 15));
      Assert.That(g.Board.Open, Is.Empty);
      g.Tick(Reg.At(2, 13));
      Assert.That(g.Board.Open.Count, Is.EqualTo(1));
    }

    [Test]
    public void NoOrdersWithoutSupply()
    {
      var g = Reg.Make();
      g.Regs.Unlock(Reg.Jo, 0);
      g.Regs.SupplyAvailable = false;
      g.Tick(Reg.At(1, 13));
      Assert.That(g.Board.Open, Is.Empty);
      g.Regs.SupplyAvailable = true;
      g.Tick(Reg.At(1, 13, 1));
      Assert.That(g.Board.Open.Count, Is.EqualTo(1));
    }

    [Test]
    public void OnePerCustomerMaxThreeOverManyDays([Range(1, 10)] int seed)
    {
      var g = Reg.Make((ulong)seed);
      foreach (var id in new[] { Reg.Jo, Reg.Brenda, Reg.Walt }) g.Regs.Unlock(id, 0);
      for (int day = 1; day <= 12; day++)
        for (int m = 0; m < 24 * 60; m += 10)
        {
          g.Tick(Reg.At(day, m / 60, m % 60));
          Assert.That(g.Board.Open.Count, Is.LessThanOrEqualTo(3));
          Assert.That(g.Board.Open.Select(o => o.CustomerId).Distinct().Count(), Is.EqualTo(g.Board.Open.Count));
        }
      Assert.That(Regulars.IsValid(g.Regs.State, g.Regs.Rules), Is.True);
    }

    [Test]
    public void WaltTextsTheEveningBeforeAndOpensAtNine()
    {
      var g = Reg.Make();
      g.Regs.Unlock(Reg.Walt, Reg.At(1, 19).TotalSeconds);
      g.Tick(Reg.At(1, 19, 50));
      Assert.That(g.Board.Open, Is.Empty);
      g.Tick(Reg.At(1, 20));
      Order o = g.OrderOf(Reg.Walt);
      Assert.That((o.OpenAt, o.DueAt), Is.EqualTo((Reg.At(2, 9).TotalSeconds, Reg.At(2, 10).TotalSeconds)));
      Assert.That((o.ProductId, o.MinMix, o.Packs, o.DropId), Is.EqualTo((Reg.BP, 3, 1, "park_bench_fountain")));
      g.Give(Reg.BP, 3);
      Assert.That(g.Deliver(Reg.Walt, Reg.At(2, 8)).Outcome, Is.EqualTo(DealOutcome.NotYet));
      Assert.That(g.Bag.PackCount, Is.EqualTo(1));
      DealResult r = g.Deliver(Reg.Walt, Reg.At(2, 9, 30));
      Assert.That(r.Outcome, Is.EqualTo(DealOutcome.Delivered));
      Assert.That(r.Pay, Is.EqualTo(124));
      Assert.That(g.S(Reg.Walt).Trust, Is.EqualTo(27));
    }

    [Test]
    public void LateDeliveryGivesTwoThenExpiryIsAMiss()
    {
      var g = Reg.Make();
      g.Regs.Unlock(Reg.Jo, 0);
      g.Tick(Reg.At(1, 13));
      g.Give(Reg.SC, 3);
      DealResult r = g.Deliver(Reg.Jo, Reg.At(1, 16, 30));
      Assert.That((r.Outcome, r.TrustDelta), Is.EqualTo((DealOutcome.DeliveredLate, 2)));
      g.Tick(Reg.At(2, 13));
      g.Tick(Reg.At(2, 17, 1));
      Assert.That(g.Board.Open, Is.Empty);
      Assert.That(g.S(Reg.Jo).Trust, Is.EqualTo(22 - 15));
      Assert.That(g.Drain().Any(e => e.Text == "jo.missed"), Is.True);
    }

    [Test]
    public void RefusedTakesNothingCostsSixOnceAndKeepsTheOrder()
    {
      var g = Reg.Make();
      g.Regs.Unlock(Reg.Brenda, 0);
      g.Tick(Reg.At(1, 18));
      g.Give(Reg.SC, 3, 2);  // wrong product
      g.Give(Reg.BP, 1, 2);  // under-mix
      Assert.That(g.Deliver(Reg.Brenda, Reg.At(1, 18, 30)).Outcome, Is.EqualTo(DealOutcome.Refused));
      Assert.That(g.S(Reg.Brenda).Trust, Is.EqualTo(14));
      Assert.That(g.Deliver(Reg.Brenda, Reg.At(1, 18, 40)).Outcome, Is.EqualTo(DealOutcome.Refused));
      Assert.That(g.S(Reg.Brenda).Trust, Is.EqualTo(14));
      Assert.That(g.Bag.PackCount, Is.EqualTo(4));
      Assert.That(g.OrderOf(Reg.Brenda), Is.Not.Null);
      g.Give(Reg.BP, 2, 1); // still short (needs 2 at mix ≥ 2)
      Assert.That(g.Deliver(Reg.Brenda, Reg.At(1, 18, 50)).Outcome, Is.EqualTo(DealOutcome.Refused));
    }

    [Test]
    public void PayUsesTheTierRate()
    {
      var g = Reg.Make();
      g.Regs.Unlock(Reg.Brenda, 0);
      g.S(Reg.Brenda).Trust = 40;
      g.Tick(Reg.At(1, 18));
      g.Give(Reg.BP, 2, 2);
      DealResult r = g.Deliver(Reg.Brenda, Reg.At(1, 19));
      Assert.That(r.Pay, Is.EqualTo(2 * 90)); // 10 + 2 × 38 × 1.05 = 89.8
      Assert.That(g.Wallet.Dirty, Is.EqualTo(180));
      Assert.That(r.TrustDelta, Is.EqualTo(6)); // round(8 × 110/150 = 5.87)
    }

    [Test]
    public void CopSeenHandoverCostsFive()
    {
      var g = Reg.Make();
      g.Regs.Unlock(Reg.Jo, 0);
      g.Tick(Reg.At(1, 13));
      g.Give(Reg.SC, 1);
      DealResult r = g.Deliver(Reg.Jo, Reg.At(1, 14), copSaw: true);
      Assert.That(r.TrustDelta, Is.EqualTo(7 - 5));
      Assert.That(g.Drain().Any(e => e.Text == "jo.copSaw"), Is.True);
    }

    [Test]
    public void InterfaceView()
    {
      var g = Reg.Make();
      ICustomerService svc = g.Board;
      g.Regs.Unlock(Reg.Jo, 0);
      svc.Tick(0.05f, Reg.At(1, 13));
      Assert.That(svc.Open.Count, Is.EqualTo(1));
      Assert.That((svc.TrustOf(Reg.Jo), svc.TrustOf("nobody")), Is.EqualTo((20, -1)));
      g.Give(Reg.SC, 2);
      DealResult r = svc.Deliver(svc.Open[0].Id, g.Bag, g.Wallet, copSaw: true);
      Assert.That((r.Ok, r.TrustDelta), Is.EqualTo((true, 9 - 5))); // mix 2 vs min 1: 7 + 2 extra, then cop −5
    }
  }

  public class M1TimeSkipTests
  {
    static Snow.Sim.Story.DayFlow Flow() => new Snow.Sim.Story.DayFlow(Snow.Sim.Story.DayRules.FromDefs(Reg.Defs()));

    [Test]
    public void WaltsEveningTextIsSentOnWakeWhenTwentyHundredWasSkipped()
    {
      var g = Reg.Make();
      g.Regs.Unlock(Reg.Walt, 0);
      var clock = Reg.At(1, 18);
      g.Tick(clock);
      Assert.That(g.Board.Open, Is.Empty);
      var skip = Flow().SkipFor(clock, 6 * GameClock.SecondsPerHour, Snow.Sim.Story.SkipCause.Caught,
        new Snow.Sim.Story.ITimeSkipListener[] { g.Regs }, g.Events);
      Assert.That(skip.Crossed(20 * 60), Is.True);
      Order o = g.OrderOf(Reg.Walt);
      Assert.That(o, Is.Not.Null, "no silent skip of the 20:00 text");
      Assert.That((o.OpenAt, o.DueAt), Is.EqualTo((Reg.At(2, 9).TotalSeconds, Reg.At(2, 10).TotalSeconds)));
      Assert.That(g.Drain().Any(e => e.Kind == SimEventKind.Text && e.Text.StartsWith("walt.order.") && e.Value == o.Id), Is.True);
      g.Tick(clock);
      Assert.That(g.Board.Open.Count, Is.EqualTo(1));
    }

    [Test]
    public void SkipPastTheWholeWindowPlacesNothingAndChargesNothing()
    {
      var g = Reg.Make();
      g.Regs.Unlock(Reg.Walt, 0);
      var clock = Reg.At(1, 19);
      Flow().SkipTo(clock, Reg.At(2, 10, 30).TotalSeconds, Snow.Sim.Story.SkipCause.Other,
        new Snow.Sim.Story.ITimeSkipListener[] { g.Regs }, g.Events);
      g.Tick(clock);
      Assert.That(g.Board.Open, Is.Empty);
      Assert.That(g.S(Reg.Walt).Trust, Is.EqualTo(20));
    }

    [Test]
    public void SkipWithoutTwentyHundredDoesNothing()
    {
      var g = Reg.Make();
      g.Regs.Unlock(Reg.Walt, 0);
      var clock = Reg.At(1, 9);
      Flow().SkipFor(clock, 2 * GameClock.SecondsPerHour, Snow.Sim.Story.SkipCause.Busted,
        new Snow.Sim.Story.ITimeSkipListener[] { g.Regs }, g.Events);
      Assert.That(g.Board.Open, Is.Empty);
    }
  }

  public class M1SnitchLeaveWinBackTests
  {
    [Test]
    public void SnitchRateMatchesTheFormula()
    {
      // Walt at 20 misses: Tr 5, p = 0.05 + 0.15 + 0.30 = 0.50.
      int hits = 0, n = 400;
      for (int seed = 1; seed <= n; seed++)
      {
        var g = Reg.Make((ulong)seed);
        g.Regs.Unlock(Reg.Walt, 0);
        g.Tick(Reg.At(1, 20));
        g.Tick(Reg.At(2, 11, 1));
        var ev = g.Drain();
        Assert.That(g.S(Reg.Walt).Trust, Is.EqualTo(5));
        if (ev.Any(e => e.Cue == Regulars.CueSnitch && e.Value == 6000)) hits++;
      }
      Assert.That(hits / (double)n, Is.InRange(0.42, 0.58));
    }

    [Test]
    public void NoSnitchRollWhileTrustStaysAtTwentyOrMore()
    {
      var g = Reg.Make();
      g.Regs.Unlock(Reg.Walt, 0);
      g.S(Reg.Walt).Trust = 40;
      g.Tick(Reg.At(1, 20));
      g.Tick(Reg.At(2, 11, 1));
      Assert.That(g.S(Reg.Walt).Trust, Is.EqualTo(25));
      Assert.That(g.Drain().Any(e => e.Cue == Regulars.CueSnitch), Is.False);
    }

    [Test]
    public void TrustZeroLeavesAndWinBackIsUnlimited()
    {
      var g = Reg.Make();
      g.Regs.Unlock(Reg.Jo, 0);
      for (int round = 0; round < 3; round++)
      {
        RegularState s = g.S(Reg.Jo);
        s.Trust = 10;
        int day = 1 + round * 4;
        g.Tick(Reg.At(day, 13));
        Assert.That(g.OrderOf(Reg.Jo), Is.Not.Null, "round " + round);
        g.Tick(Reg.At(day, 17, 1));
        Assert.That((s.Left, s.Trust), Is.EqualTo((true, 0)));
        Assert.That(g.Board.Open, Is.Empty);
        Assert.That(g.Regs.TrustOf(Reg.Jo), Is.EqualTo(0));
        g.Tick(Reg.At(day + 2, 17));
        Assert.That(s.Left, Is.True);
        g.Drain();
        g.Tick(Reg.At(day + 2, 17, 1));
        Assert.That((s.Left, s.Trust, s.WinBacks), Is.EqualTo((false, 20, round + 1)));
        Assert.That(g.Drain().Any(e => e.From == "dex" && e.Text == "dex.winback" && e.Cue == Reg.Jo), Is.True);
        g.Tick(Reg.At(day + 2, 20)); // the order Jo placed on her return lapses (−15, she stays)
        Assert.That(s.Left, Is.False);
      }
    }

    [Test]
    public void OncePerRegularStopsTheSecondWinBack()
    {
      var rules = RegularsRules.FromDefs(Reg.Defs());
      rules.Trust.WinBackOncePerRegular = true;
      var g = Reg.Make(1, rules);
      g.Regs.Unlock(Reg.Jo, 0);
      for (int round = 0; round < 2; round++)
      {
        g.S(Reg.Jo).Trust = 10;
        int day = 1 + round * 4;
        g.Tick(Reg.At(day, 13));
        g.Tick(Reg.At(day, 17, 1));
        g.Tick(Reg.At(day + 3, 9));
      }
      Assert.That(g.S(Reg.Jo).Left, Is.True);
    }

    [Test]
    public void RefusalToZeroClosesTheOrder()
    {
      var g = Reg.Make();
      g.Regs.Unlock(Reg.Brenda, 0);
      g.S(Reg.Brenda).Trust = 5;
      g.Tick(Reg.At(1, 18));
      Assert.That(g.Deliver(Reg.Brenda, Reg.At(1, 18, 10)).Outcome, Is.EqualTo(DealOutcome.Refused));
      Assert.That(g.S(Reg.Brenda).Left, Is.True);
      Assert.That(g.Board.Open, Is.Empty);
    }

    [Test]
    public void IdleDecayStopsAtThirty()
    {
      var g = Reg.Make();
      g.Regs.Unlock(Reg.Walt, 0);
      g.Regs.SupplyAvailable = false; // no orders, only idling
      g.S(Reg.Walt).Trust = 40;
      g.Tick(Reg.At(2, 23, 59));
      Assert.That(g.S(Reg.Walt).Trust, Is.EqualTo(40));
      g.Tick(Reg.At(3, 0, 1)); // 2 whole days since unlock at Day 1 00:00
      Assert.That(g.S(Reg.Walt).Trust, Is.EqualTo(37));
      g.Tick(Reg.At(4, 0, 1));
      Assert.That(g.S(Reg.Walt).Trust, Is.EqualTo(34));
      g.Tick(Reg.At(9, 0, 1));
      Assert.That(g.S(Reg.Walt).Trust, Is.EqualTo(30));
    }
  }

  public class M1StageGateTests
  {
    [Test]
    public void JoConversionGuaranteedByTheThirdBoardwalkSaleAfterMinuteSix()
    {
      for (int seed = 1; seed <= 50; seed++)
      {
        var g = Reg.Make((ulong)seed);
        Assert.That(g.Regs.OnStreetSale("boardwalk", 300, 0), Is.Null);
        Assert.That(g.Regs.OnStreetSale("depot_flats", 400, 0), Is.Null);
        string got = null;
        for (int k = 0; k < 3 && got == null; k++) got = g.Regs.OnStreetSale("boardwalk", 400, 0);
        Assert.That(got, Is.EqualTo(Reg.Jo), "seed " + seed);
        Assert.That(g.Regs.IsActive(Reg.Jo), Is.True);
      }
    }

    [Test]
    public void DexRepaidUnlocksBrendaAndWalt()
    {
      var g = Reg.Make();
      Assert.That(g.Regs.UnlockByRule("dex_repaid", 0), Is.EqualTo(new[] { Reg.Brenda, Reg.Walt }));
      Assert.That(g.Regs.UnlockByRule("dex_repaid", 0), Is.Empty);
      Assert.That(g.Regs.TrustOf(Reg.Brenda), Is.EqualTo(20));
    }

    [Test]
    public void GateReachableEvenAfterJoLeaves()
    {
      // Worst case: Jo walks out at Tr 0. Win-back after 2 days brings her back at 20; on-time deliveries
      // then reach the Regular tier (40) in a handful of orders.
      var g = Reg.Make();
      g.Regs.Unlock(Reg.Jo, 0);
      g.S(Reg.Jo).Trust = 10;
      g.Tick(Reg.At(1, 13));
      g.Tick(Reg.At(1, 17, 1));
      Assert.That(g.S(Reg.Jo).Left, Is.True);
      int day = 4, orders = 0;
      g.Tick(Reg.At(day, 12));
      Assert.That(g.S(Reg.Jo).Left, Is.False);
      while (!g.Regs.StageGateTrustMet() && orders < 10)
      {
        g.Tick(Reg.At(day, 13));
        g.Give(Reg.SC, 1, g.OrderOf(Reg.Jo).Packs);
        Assert.That(g.Deliver(Reg.Jo, Reg.At(day, 14)).Ok, Is.True);
        orders++;
        day++;
      }
      Assert.That(g.Regs.StageGateTrustMet(), Is.True);
      Assert.That(orders, Is.LessThanOrEqualTo(4));
    }

    [Test]
    public void LegacyBoardIgnoresRegulars()
    {
      var defs = Reg.Defs();
      var rng = new SimRandom(1).Street;
      var regs = new Regulars(new RegularsState(), RegularsRules.FromDefs(defs), rng);
      var b = new OrderBoard(new CustomersState(), OrderRules.Legacy(), rng, new WorldState(), regs);
      regs.Unlock(Reg.Jo, 0);
      Assert.That(b.M1, Is.False);
      b.Tick(0.05, Reg.At(1, 13));
      Assert.That(b.Open, Is.Empty); // legacy waits for the first pack
    }
  }
}
