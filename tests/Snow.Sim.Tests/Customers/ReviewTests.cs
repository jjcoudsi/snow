// QA review of W2-05 (customers port, OJ-01 and G-08 fixes). Story type: Logic. Gate: BLOCKING.
// Adversarial checks only; the builder's own cases are in OrderBoardTests.cs.
using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Snow.Sim.Tests.Customers
{
  public class ReviewTests
  {
    const string P = "street_cut";
    const long Hour = 3600;

    static long Abs(int day, int hour, int minute = 0) => GameClock.AbsoluteSeconds(day, hour * 60 + minute);
    static GameClock AtAbs(long s) => GameClock.FromSave(s, 0);
    static GameClock At(int day, int hour, int minute = 0) => AtAbs(Abs(day, hour, minute));

    static OrderBoard Board(OrderRules r = null, ulong seed = 1) =>
      new OrderBoard(new CustomersState(), r ?? new OrderRules(), new SimRandom(seed).Street, new WorldState());

    static List<SimEvent> Drain(EventQueue q) { var l = new List<SimEvent>(); q.Drain(l); return l; }

    static (Inventory bag, Wallet w, EconomyRules econ) Bag(long dirty, params int[] mixes)
    {
      var econ = EconomyRules.FromDefs(DefsLoader.Load(Snow.Sim.Tests.Core.TuningTests.ReadData));
      var bag = new Inventory(new InventoryState { PackCapacity = 6, LooseCanCapacity = 24 });
      foreach (int m in mixes) bag.TryAdd(new PackItem(P, m));
      return (bag, new Wallet(new WalletState { Dirty = dirty, LimitsDay = 1 }, econ), econ);
    }

    // ---- due time and the 22:00 cap ---------------------------------------------------------------

    [TestCase(18, 29, 21 * 60 + 59)]
    [TestCase(18, 30, 22 * 60)]
    [TestCase(18, 31, 22 * 60)]
    [TestCase(20, 29, 22 * 60)]
    [TestCase(8, 0, 11 * 60 + 30)]
    public void DueIsPlacedPlusThreeAndAHalfCappedAtTen(int h, int m, int dueMinute)
    {
      var b = Board();
      Order o = b.TrySpawn(At(3, h, m));
      Assert.That(o.DueAt, Is.EqualTo(GameClock.AbsoluteSeconds(3, dueMinute)));
      Assert.That(o.ExpiresAt - o.DueAt, Is.EqualTo(2 * Hour));
      Assert.That(o.PlacedAt, Is.EqualTo(Abs(3, h, m)));
    }

    [Test]
    public void OrderDueExactlyAtTenExpiresAtMidnightNotBefore()
    {
      var b = Board(); var q = new EventQueue();
      b.State.Rep = 5;
      Order o = b.TrySpawn(At(1, 18, 30), q); Drain(q);
      Assert.That(o.DueAt, Is.EqualTo(Abs(1, 22)));
      b.Tick(0, At(1, 22), q);
      b.Tick(0, AtAbs(Abs(2, 0) - 1), q);
      Assert.That(b.Find(o.Id), Is.Not.Null, "must survive until due + 2 h");
      Assert.That(b.Rep, Is.EqualTo(5));
      b.Tick(0, AtAbs(Abs(2, 0)), q); // midnight rollover
      Assert.That(b.Find(o.Id), Is.Null);
      Assert.That(b.Rep, Is.EqualTo(4));
      Assert.That(Drain(q).Count(e => e.Kind == SimEventKind.OrderClosed && e.Cue == OrderBoard.CueMissed), Is.EqualTo(1));
    }

    [Test]
    public void UncappedRulesCarryAnOrderPastMidnight()
    {
      var r = new OrderRules(); r.DueCapMinute = -1; // FromDefs shape (24 h clock)
      var b = Board(r); var q = new EventQueue();
      Order o = b.TrySpawn(At(1, 20, 29), q); Drain(q);
      Assert.That(o.DueAt, Is.EqualTo(Abs(1, 23, 59)));
      Assert.That(o.ExpiresAt, Is.EqualTo(Abs(2, 1, 59)));
      b.Tick(0, At(2, 1, 58), q);
      Assert.That(b.Find(o.Id), Is.Not.Null);
      var (bag, w, econ) = Bag(0, 4);
      Assert.That(b.Deliver(o.Id, bag, w, econ, Abs(2, 1, 58)).Outcome, Is.EqualTo(DealOutcome.DeliveredLate));
    }

    [Test]
    public void SpawnAfterTenUnderTheCapIsDueImmediatelyNeverInThePast()
    {
      // Tick never spawns after 20:30, but TrySpawn is public: due must never precede PlacedAt.
      var b = Board();
      Order o = b.TrySpawn(At(1, 23, 15));
      Assert.That(o.DueAt, Is.EqualTo(o.PlacedAt));
      Assert.That(OrderBoard.IsValid(b.State, b.Rules), Is.True);
    }

    // ---- delivery boundaries ------------------------------------------------------------------------

    [Test]
    public void DeliverAtDueIsOnTimeOneSecondLaterIsLate()
    {
      var b = Board();
      Order a = b.TrySpawn(At(1, 10));
      Order c = b.TrySpawn(At(1, 10));
      var (bag, w, econ) = Bag(0, 3, 3);
      Assert.That(b.Deliver(a.Id, bag, w, econ, a.DueAt).Outcome, Is.EqualTo(DealOutcome.Delivered));
      Assert.That(b.Deliver(c.Id, bag, w, econ, c.DueAt + 1).Outcome, Is.EqualTo(DealOutcome.DeliveredLate));
      Assert.That(b.Rep, Is.EqualTo(2));
    }

    [Test]
    public void DeliverAtExpiryBoundary()
    {
      var b = Board(); var q = new EventQueue();
      b.State.Rep = 3;
      Order o = b.TrySpawn(At(1, 10), q);
      Order o2 = b.TrySpawn(At(1, 10), q);
      o.Packs = 1; o.MinMix = 1; o2.Packs = 1; o2.MinMix = 1;
      Drain(q);

      // one second before expiry: late but paid
      var (bag, w, econ) = Bag(0, 2, 2);
      DealResult ok = b.Deliver(o.Id, bag, w, econ, o.ExpiresAt - 1, q);
      Assert.That(ok.Outcome, Is.EqualTo(DealOutcome.DeliveredLate));
      Assert.That(b.Rep, Is.EqualTo(4));

      // exactly at expiry: refused, nothing taken, order not removed by Deliver
      DealResult late = b.Deliver(o2.Id, bag, w, econ, o2.ExpiresAt, q);
      Assert.That(late.Outcome, Is.EqualTo(DealOutcome.NoSuchOrder));
      Assert.That(bag.PackCount, Is.EqualTo(1));
      Assert.That(b.Find(o2.Id), Is.Not.Null);
      Assert.That(b.Rep, Is.EqualTo(4));

      // the next tick expires it exactly once; the delivered one is never penalised
      b.Tick(0, AtAbs(o2.ExpiresAt), q);
      b.Tick(0, AtAbs(o2.ExpiresAt + Hour), q);
      Assert.That(b.Rep, Is.EqualTo(3));
      List<SimEvent> ev = Drain(q).Where(e => e.Kind == SimEventKind.OrderClosed).ToList();
      Assert.That(ev.Select(e => (e.Value, e.Cue)), Is.EqualTo(new[] { (o.Id, OrderBoard.CueDelivered), (o2.Id, OrderBoard.CueMissed) }));
    }

    [Test]
    public void DeliveredOrderCannotBeDeliveredTwice()
    {
      var b = Board();
      Order o = b.TrySpawn(At(1, 10)); o.Packs = 1; o.MinMix = 1;
      var (bag, w, econ) = Bag(0, 2, 2);
      Assert.That(b.Deliver(o.Id, bag, w, econ, Abs(1, 11)).Ok, Is.True);
      Assert.That(b.Deliver(o.Id, bag, w, econ, Abs(1, 11)).Outcome, Is.EqualTo(DealOutcome.NoSuchOrder));
      Assert.That(bag.PackCount, Is.EqualTo(1));
      Assert.That(b.Rep, Is.EqualTo(1));
    }

    [Test]
    public void CheapestValidPacksAreTakenExactlyTheRestStay()
    {
      var b = Board();
      Order o = b.TrySpawn(At(1, 10)); o.Packs = 3; o.MinMix = 2;
      var (bag, w, econ) = Bag(0, 0, 1, 6, 2, 5, 2);
      DealResult r = b.Deliver(o.Id, bag, w, econ, Abs(1, 11));
      Assert.That(r.Ok, Is.True);
      Assert.That(r.Pay, Is.EqualTo(Prices.PackValue(econ, 2) * 2 + Prices.PackValue(econ, 5)));
      Assert.That(bag.Items.Select(p => p.Mix).OrderBy(x => x), Is.EqualTo(new[] { 0, 1, 6 }));
    }

    [Test]
    public void WalletOverflowRefusesTheDealAndRestoresEverything()
    {
      var b = Board();
      Order o = b.TrySpawn(At(1, 10)); o.Packs = 2; o.MinMix = 1;
      var (bag, w, econ) = Bag(long.MaxValue - 5, 3, 4);
      DealResult r = b.Deliver(o.Id, bag, w, econ, Abs(1, 11));
      Assert.That(r.Outcome, Is.EqualTo(DealOutcome.Invalid));
      Assert.That(bag.Items.Select(p => p.Mix).OrderBy(x => x), Is.EqualTo(new[] { 3, 4 }));
      Assert.That(b.Find(o.Id), Is.Not.Null);
      Assert.That(b.Rep, Is.EqualTo(0));
    }

    // ---- StartDay with leftovers (OJ-01) ------------------------------------------------------------

    [Test]
    public void StartDayExpiresEveryLeftoverOncePenaltyFloorsAtZero()
    {
      var b = Board(); var q = new EventQueue();
      b.State.Rep = 2;
      var ids = new[] { b.TrySpawn(At(1, 17), q).Id, b.TrySpawn(At(1, 18, 45), q).Id, b.TrySpawn(At(1, 20, 29), q).Id };
      Drain(q);
      b.StartDay(Abs(2, 8), q);
      Assert.That(b.Open, Is.Empty);
      Assert.That(b.Rep, Is.EqualTo(0));
      List<SimEvent> ev = Drain(q);
      Assert.That(ev.Where(e => e.Kind == SimEventKind.OrderClosed).Select(e => e.Value), Is.EquivalentTo(ids));
      Assert.That(ev.Count(e => e.Kind == SimEventKind.Text && e.Text == "cust.leave"), Is.EqualTo(3));

      b.StartDay(Abs(2, 8), q); // calling twice is harmless
      Assert.That(Drain(q), Is.Empty);
      Assert.That(b.State.NextOrderSec, Is.EqualTo(3));
    }

    [Test]
    public void StartDayKeepsOrdersStillInsideTheirGrace()
    {
      // If the runtime calls StartDay before skipping the night, orders must not vanish silently.
      var b = Board(); var q = new EventQueue();
      b.State.Rep = 1;
      Order o = b.TrySpawn(At(1, 19), q); Drain(q);
      b.StartDay(Abs(1, 22), q);
      Assert.That(b.Find(o.Id), Is.Not.Null);
      Assert.That(Drain(q), Is.Empty);
      Assert.That(b.Rep, Is.EqualTo(1));
    }

    [Test]
    public void CustomerAndDropAreFreeAgainAfterTheirOrderExpires()
    {
      var r = new OrderRules();
      r.Customers.RemoveRange(1, r.Customers.Count - 1);
      r.Drops.RemoveRange(1, r.Drops.Count - 1);
      var b = Board(r);
      Order o = b.TrySpawn(At(1, 19));
      Assert.That(b.TrySpawn(At(1, 19)), Is.Null);
      b.StartDay(Abs(2, 8));
      Order n = b.TrySpawn(At(2, 9));
      Assert.That(n, Is.Not.Null);
      Assert.That((n.CustomerId, n.DropId), Is.EqualTo((o.CustomerId, o.DropId)));
      Assert.That(n.Id, Is.Not.EqualTo(o.Id));
    }

    // ---- spawn timer --------------------------------------------------------------------------------

    [Test]
    public void TimerNeverSpawnsAtOrAfterHalfPastEightButStillRollsTheGap()
    {
      var b = Board(); b.Reset(); b.NotifyPacked();
      foreach (int minute in new[] { 20 * 60 + 30, 21 * 60, 23 * 60 + 59 })
      {
        b.State.NextOrderSec = 0;
        b.Tick(0, AtAbs(GameClock.AbsoluteSeconds(1, minute)));
        Assert.That(b.Open, Is.Empty);
        Assert.That(b.State.NextOrderSec, Is.InRange(10.0, 20.0));
      }
      b.State.NextOrderSec = 0;
      b.Tick(0, AtAbs(Abs(2, 0))); // past midnight, the legacy clock would never be here, but the rule is by minute of day
      Assert.That(b.Open.Count, Is.EqualTo(1));
    }

    [TestCase(0, 10.0, 20.0)]
    [TestCase(10, 7.0, 14.0)]
    [TestCase(16, 5.2, 10.4)]
    [TestCase(17, 5.0, 10.0)]
    [TestCase(1000, 5.0, 10.0)]
    public void GapScalesWithRepToAHalfFloor(int rep, double lo, double hi)
    {
      var b = Board(seed: 9); b.Reset(); b.NotifyPacked();
      b.State.Rep = rep;
      double min = double.MaxValue, max = 0;
      for (int i = 0; i < 2000; i++)
      {
        b.State.Orders.Clear();
        b.State.NextOrderSec = 0;
        b.Tick(0, At(1, 9));
        min = Math.Min(min, b.State.NextOrderSec); max = Math.Max(max, b.State.NextOrderSec);
      }
      Assert.That(min, Is.GreaterThanOrEqualTo(lo - 1e-9));
      Assert.That(max, Is.LessThan(hi + 1e-9));
      Assert.That(max - min, Is.GreaterThan((hi - lo) * 0.9), "gap should cover its range");
    }

    [Test]
    public void NegativeOrNullTickDoesNothing()
    {
      var b = Board(); b.Reset(); b.NotifyPacked();
      b.Tick(-50, At(1, 9));
      Assert.That(b.State.NextOrderSec, Is.EqualTo(1));
      b.Tick(5, null);
      Assert.That(b.State.NextOrderSec, Is.EqualTo(1));
      Assert.That(b.Open, Is.Empty);
    }

    // ---- size and min-mix formulas against an independent replay ----------------------------------

    [Test]
    public void SizeAndMinMixMatchTheFormulaExactly([Values(1UL, 2UL, 77UL, 123456789UL)] ulong seed)
    {
      var b = Board(seed: seed);
      Pcg32 shadow = new SimRandom(seed).Street;
      var r = b.Rules;
      for (int day = 1; day <= 8; day++)
        for (int rep = 0; rep <= 40; rep += 3)
        {
          b.State.Rep = rep;
          Order o = b.TrySpawn(At(day, 9));
          string drop = r.Drops[Math.Min(7, (int)(shadow.Next01() * 8))];
          string cust = r.Customers[Math.Min(7, (int)(shadow.Next01() * 8))];
          int packs = 1 + (int)(shadow.Next01() * Math.Min(3.0, 1 + rep / 5.0 + (day - 1) / 3.0));
          int min = Math.Min(6, 1 + (int)(shadow.Next01() * (2 + rep / 4.0)));
          Assert.That((o.DropId, o.CustomerId, o.Packs, o.MinMix), Is.EqualTo((drop, cust, packs, min)), $"day {day} rep {rep}");
          b.State.Orders.Clear();
        }
    }

    // ---- many seeds, whole days ---------------------------------------------------------------------

    [Test]
    public void FiveDaysManySeedsInvariantsHold([Range(1, 30)] int seed)
    {
      var b = Board(seed: (ulong)seed); var q = new EventQueue();
      var act = new SimRandom((ulong)seed + 5000).World;
      var clock = GameClock.StartAt(1, 8 * 60);
      b.Reset(); b.NotifyPacked();
      var added = new Dictionary<int, long>(); // id -> placing day start
      var closed = new HashSet<int>();
      var events = new List<SimEvent>();
      int expectRep = 0, delivered = 0, missed = 0, ticks = 0;

      void Check()
      {
        events.Clear(); q.Drain(events);
        foreach (var e in events)
        {
          if (e.Kind == SimEventKind.OrderAdded)
          {
            Assert.That(clock.MinuteOfDay, Is.LessThan(20 * 60 + 30), "spawned after 20:30");
            Assert.That(added.ContainsKey(e.Value), Is.False, "id reused");
            added[e.Value] = clock.TotalSeconds - clock.SecondOfDay;
          }
          else if (e.Kind == SimEventKind.OrderClosed)
          {
            Assert.That(added.ContainsKey(e.Value), Is.True);
            Assert.That(closed.Add(e.Value), Is.True, "closed twice");
            if (e.Cue == OrderBoard.CueMissed) { missed++; expectRep = Math.Max(0, expectRep - 1); }
            else { delivered++; expectRep++; }
          }
        }
        Assert.That(b.Rep, Is.EqualTo(expectRep));
        Assert.That(b.Open.Count, Is.LessThanOrEqualTo(3));
        Assert.That(b.Open.Select(o => o.CustomerId).Distinct().Count(), Is.EqualTo(b.Open.Count));
        Assert.That(b.Open.Select(o => o.DropId).Distinct().Count(), Is.EqualTo(b.Open.Count));
        foreach (Order o in b.Open)
        {
          Assert.That(clock.TotalSeconds, Is.LessThan(o.ExpiresAt), "expired order still open");
          Assert.That(o.DueAt, Is.LessThanOrEqualTo(added[o.Id] + 22 * Hour));
          Assert.That(o.DueAt - o.PlacedAt, Is.InRange(0, 210 * 60));
          Assert.That(o.ExpiresAt - o.DueAt, Is.EqualTo(2 * Hour));
          Assert.That(o.Packs, Is.InRange(1, 3));
          Assert.That(o.MinMix, Is.InRange(1, 6));
        }
        if (ticks % 50 == 0) Assert.That(OrderBoard.IsValid(b.State, b.Rules), Is.True);
      }

      for (int day = 1; day <= 5; day++)
      {
        while (clock.Day == day && clock.MinuteOfDay < 22 * 60)
        {
          clock.Tick(); ticks++;
          b.Tick(1.0 / clock.TickHz, clock, q);
          if (b.Open.Count > 0 && act.Next01() < 0.002f)
          {
            Order o = b.Open[act.NextInt(b.Open.Count)];
            var (bag, w, econ) = Bag(0, 6, 6, 6);
            b.Deliver(o.Id, bag, w, econ, clock.TotalSeconds, q);
          }
          Check();
        }
        clock.SkipTo(8 * 60);
        b.StartDay(clock.TotalSeconds, q);
        Check();
        Assert.That(b.Open.All(o => o.ExpiresAt > clock.TotalSeconds), Is.True);
      }
      Assert.That(added.Count, Is.EqualTo(closed.Count + b.Open.Count), "every order closes exactly once");
      Assert.That(delivered, Is.GreaterThan(0));
      Assert.That(missed, Is.GreaterThan(0));
    }
  }
}
