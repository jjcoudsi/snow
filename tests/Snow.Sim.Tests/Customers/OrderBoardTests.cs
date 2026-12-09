using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Snow.Sim.Tests.Customers
{
  public class OrderBoardTests
  {
    const string P = "street_cut";

    static GameClock At(int day, int hour, int minute = 0) =>
      GameClock.FromSave(GameClock.AbsoluteSeconds(day, hour * 60 + minute), 0);

    static OrderBoard Board(OrderRules r = null, ulong seed = 1, CustomersState st = null) =>
      new OrderBoard(st ?? new CustomersState(), r ?? new OrderRules(), new SimRandom(seed).Street, new WorldState());

    static List<SimEvent> Drain(EventQueue q) { var l = new List<SimEvent>(); q.Drain(l); return l; }

    [Test]
    public void NoOrdersUntilTheFirstPackThenOneSecondLater()
    {
      var b = Board(); b.Reset();
      var clock = At(1, 9);
      for (int i = 0; i < 20 * 30; i++) b.Tick(0.05, clock);
      Assert.That(b.Open, Is.Empty);
      b.NotifyPacked();
      for (int i = 0; i < 19; i++) b.Tick(0.05, clock);
      Assert.That(b.Open, Is.Empty);
      b.Tick(0.05, clock);
      b.Tick(0.05, clock);
      Assert.That(b.Open.Count, Is.EqualTo(1));
      Assert.That(b.State.NextOrderSec, Is.InRange(9.9, 20.0));
    }

    [Test]
    public void AtMostThreeOpenAndNoDropTwice()
    {
      var b = Board(); b.Reset(); b.NotifyPacked();
      var clock = At(1, 9);
      for (int i = 0; i < 20 * 600; i++) b.Tick(0.05, clock);
      Assert.That(b.Open.Count, Is.EqualTo(3));
      Assert.That(b.Open.Select(o => o.DropId).Distinct().Count(), Is.EqualTo(3));
    }

    [Test]
    public void NeverTwoOpenOrdersForOneCustomer([Range(1, 40)] int seed)
    {
      // TC-07 / G-08: roll and close orders many times; no customer is ever doubled.
      var b = Board(seed: (ulong)seed);
      var clock = At(1, 9);
      var rng = new SimRandom((ulong)seed + 1000).World;
      for (int k = 0; k < 250; k++)
      {
        b.TrySpawn(clock);
        Assert.That(b.Open.Select(o => o.CustomerId).Distinct().Count(), Is.EqualTo(b.Open.Count));
        Assert.That(b.Open.Select(o => o.DropId).Distinct().Count(), Is.EqualTo(b.Open.Count));
        if (b.Open.Count >= 3) b.State.Orders.RemoveAt(rng.NextInt(b.Open.Count));
      }
    }

    [Test]
    public void SkipsWhenEveryCustomerIsBusy()
    {
      var r = new OrderRules();
      r.Customers.RemoveRange(2, r.Customers.Count - 2);
      var b = Board(r);
      var clock = At(1, 9);
      Assert.That(b.TrySpawn(clock), Is.Not.Null);
      Assert.That(b.TrySpawn(clock), Is.Not.Null);
      Assert.That(b.TrySpawn(clock), Is.Null);
      Assert.That(b.Open.Select(o => o.CustomerId), Is.EquivalentTo(r.Customers));
    }

    [Test]
    public void NoNewOrdersFromHalfPastEight()
    {
      var b = Board(); b.Reset(); b.NotifyPacked();
      var clock = At(1, 20, 30);
      for (int i = 0; i < 20 * 120; i++) b.Tick(0.05, clock);
      Assert.That(b.Open, Is.Empty);
      b.Tick(0, At(1, 20, 29)); // timer already ran down: the next roll at 20:29 spawns
      b.State.NextOrderSec = 0;
      b.Tick(0, At(1, 20, 29));
      Assert.That(b.Open.Count, Is.EqualTo(1));
    }

    [Test]
    public void DueIsThreeAndAHalfHoursCappedAtTenAndExpiryTwoHoursLater()
    {
      var b = Board();
      Order o = b.TrySpawn(At(2, 10));
      Assert.That(o.DueAt, Is.EqualTo(GameClock.AbsoluteSeconds(2, 13 * 60 + 30)));
      Assert.That(o.ExpiresAt, Is.EqualTo(GameClock.AbsoluteSeconds(2, 15 * 60 + 30)));
      Order late = b.TrySpawn(At(2, 20));
      Assert.That(late.DueAt, Is.EqualTo(GameClock.AbsoluteSeconds(2, 22 * 60)));
      Assert.That(late.ExpiresAt, Is.EqualTo(GameClock.AbsoluteSeconds(3, 0)));
    }

    [Test]
    public void OrderSurvivesDueAndExpiresTwoHoursLateWithOnePenalty()
    {
      var b = Board();
      var q = new EventQueue();
      b.State.Rep = 2;
      Order o = b.TrySpawn(At(1, 10), q);
      Drain(q);
      b.Tick(0, At(1, 13, 30), q);
      b.Tick(0, At(1, 15, 29), q);
      Assert.That(b.Find(o.Id), Is.Not.Null);
      b.Tick(0, At(1, 15, 30), q);
      b.Tick(0, At(1, 16), q);
      Assert.That(b.Find(o.Id), Is.Null);
      Assert.That(b.Rep, Is.EqualTo(1));
      List<SimEvent> ev = Drain(q);
      Assert.That(ev.Count, Is.EqualTo(2));
      Assert.That((ev[0].Kind, ev[0].Value, ev[0].Cue), Is.EqualTo((SimEventKind.OrderClosed, o.Id, OrderBoard.CueMissed)));
      Assert.That((ev[1].Kind, ev[1].From, ev[1].Text), Is.EqualTo((SimEventKind.Text, o.CustomerId, "cust.leave")));
    }

    [Test]
    public void RepNeverGoesBelowZero()
    {
      var b = Board();
      b.TrySpawn(At(1, 10)); b.TrySpawn(At(1, 10));
      b.Expire(GameClock.AbsoluteSeconds(2, 0));
      Assert.That(b.Rep, Is.EqualTo(0));
    }

    [Test]
    public void OJ01_OrderLeftOpenAtDayEndIsMissedNextMorningNotDeleted()
    {
      // Taken after 18:30 (due capped at 22:00), ignored; the day ends at 22:00, next day starts 08:00.
      var b = Board();
      var q = new EventQueue();
      b.State.Rep = 3;
      Order o = b.TrySpawn(At(1, 19), q);
      Drain(q);
      b.StartDay(GameClock.AbsoluteSeconds(2, 8 * 60), q);
      Assert.That(b.Find(o.Id), Is.Null);
      Assert.That(b.Rep, Is.EqualTo(2));
      Assert.That(Drain(q).Any(e => e.Kind == SimEventKind.Text && e.Text == "cust.leave"), Is.True);
      Assert.That(b.State.NextOrderSec, Is.EqualTo(3));
    }

    [Test]
    public void SizeFollowsTodaysFormula()
    {
      var b = Board(seed: 5);
      var packs = new HashSet<int>(); var mins = new HashSet<int>();
      for (int i = 0; i < 300; i++)
      {
        Order o = b.TrySpawn(At(1, 9));
        packs.Add(o.Packs); mins.Add(o.MinMix);
        b.State.Orders.Clear();
      }
      Assert.That(packs, Is.EquivalentTo(new[] { 1 }));        // day 1, rep 0: min(3, 1) → 1 pack
      Assert.That(mins, Is.EquivalentTo(new[] { 1, 2 }));     // 1 + floor(r × 2)

      b.State.Rep = 40;
      packs.Clear(); mins.Clear();
      for (int i = 0; i < 500; i++)
      {
        Order o = b.TrySpawn(At(7, 9));
        packs.Add(o.Packs); mins.Add(o.MinMix);
        b.State.Orders.Clear();
      }
      Assert.That(packs, Is.EquivalentTo(new[] { 1, 2, 3 }));
      Assert.That(mins.Max(), Is.EqualTo(6));
    }

    [Test]
    public void GapShrinksWithRepToHalf()
    {
      var b = Board(); b.Reset(); b.NotifyPacked();
      b.State.Rep = 50;
      b.State.NextOrderSec = 0;
      for (int i = 0; i < 200; i++)
      {
        b.State.Orders.Clear();
        b.State.NextOrderSec = 0;
        b.Tick(0, At(1, 9));
        Assert.That(b.State.NextOrderSec, Is.InRange(5.0, 10.0));
      }
    }

    [Test]
    public void SameSeedSameOrders()
    {
      string Run()
      {
        var b = Board(seed: 77); b.Reset(); b.NotifyPacked();
        var clock = At(1, 9);
        var log = new List<string>();
        for (int i = 0; i < 20 * 300; i++)
        {
          b.Tick(0.05, clock);
          if (i % 400 == 0 && b.Open.Count > 0) { var o = b.Open[0]; log.Add(o.Id + o.CustomerId + o.DropId + o.Packs + o.MinMix); b.State.Orders.RemoveAt(0); }
        }
        return string.Join("|", log);
      }
      Assert.That(Run(), Is.EqualTo(Run()));
      Assert.That(Run(), Is.Not.Empty);
    }

    // ---- delivery ---------------------------------------------------------------------------------

    static (Inventory bag, Wallet w, EconomyRules econ) Bag(params int[] mixes)
    {
      var econ = EconomyRules.FromDefs(DefsLoader.Load(Snow.Sim.Tests.Core.TuningTests.ReadData));
      var bag = new Inventory(new InventoryState { PackCapacity = 6, LooseCanCapacity = 24 });
      foreach (int m in mixes) bag.TryAdd(new PackItem(P, m));
      return (bag, new Wallet(new WalletState { Dirty = 10, LimitsDay = 1 }, econ), econ);
    }

    static Order Place(OrderBoard b, int packs, int min, int hour = 10)
    {
      Order o = b.TrySpawn(At(1, hour));
      o.Packs = packs; o.MinMix = min;
      return o;
    }

    [Test]
    public void DeliverPaysCheapestQualifyingPacksAndAddsRep()
    {
      var b = Board(); var q = new EventQueue();
      Order o = Place(b, 2, 3);
      var (bag, w, econ) = Bag(6, 1, 4, 3);
      DealResult r = b.Deliver(o.Id, bag, w, econ, GameClock.AbsoluteSeconds(1, 11 * 60), q);
      Assert.That(r.Outcome, Is.EqualTo(DealOutcome.Delivered));
      long pay = Prices.PackPrice(econ, P, 3) + Prices.PackPrice(econ, P, 4);
      Assert.That(pay, Is.GreaterThan(0));
      Assert.That(r.Pay, Is.EqualTo(pay));
      Assert.That(w.Dirty, Is.EqualTo(10 + pay));
      Assert.That(bag.Items.Select(p => p.Mix), Is.EqualTo(new[] { 1, 6 }));
      Assert.That(b.Rep, Is.EqualTo(1));
      Assert.That(b.Open, Is.Empty);
      Assert.That(Drain(q).Single(e => e.Kind == SimEventKind.OrderClosed).Cue, Is.EqualTo(OrderBoard.CueDelivered));
    }

    [Test]
    public void LateDeliveryWithinGraceStillPays()
    {
      var b = Board();
      Order o = Place(b, 1, 1);
      var (bag, w, econ) = Bag(2);
      DealResult r = b.Deliver(o.Id, bag, w, econ, o.DueAt + 3600);
      Assert.That(r.Outcome, Is.EqualTo(DealOutcome.DeliveredLate));
      Assert.That(r.Pay, Is.EqualTo(Prices.PackPrice(econ, P, 2)));
      Assert.That(r.Pay, Is.GreaterThan(0));
    }

    [Test]
    public void ShortExpiredOrUnknownChangesNothing()
    {
      var b = Board();
      Order o = Place(b, 2, 4);
      var (bag, w, econ) = Bag(5, 3);
      long now = GameClock.AbsoluteSeconds(1, 11 * 60);
      Assert.That(b.Deliver(o.Id, bag, w, econ, now).Outcome, Is.EqualTo(DealOutcome.NotEnoughPacks));
      Assert.That(b.Deliver(999, bag, w, econ, now).Outcome, Is.EqualTo(DealOutcome.NoSuchOrder));
      Assert.That(b.Deliver(o.Id, bag, w, econ, o.ExpiresAt).Outcome, Is.EqualTo(DealOutcome.NoSuchOrder));
      Assert.That(bag.PackCount, Is.EqualTo(2));
      Assert.That(w.Dirty, Is.EqualTo(10));
      Assert.That(b.Rep, Is.EqualTo(0));
      Assert.That(b.Open.Count, Is.EqualTo(1));
    }

    [Test]
    public void OrderIdsComeFromTheWorldCounterAndAreUnique()
    {
      var world = new WorldState();
      var b = new OrderBoard(new CustomersState(), new OrderRules(), new SimRandom(3).Street, world);
      int a = b.TrySpawn(At(1, 9)).Id, c = b.TrySpawn(At(1, 9)).Id;
      Assert.That(c, Is.EqualTo(a + 1));
      Assert.That(world.NextId, Is.EqualTo(c + 1));
    }

    [Test]
    public void ValidatorCatchesDuplicatesAndBadTimes()
    {
      var r = new OrderRules();
      var s = new CustomersState();
      s.Orders.Add(new Order { Id = 1, CustomerId = "gus", DropId = "diner", Packs = 1, PlacedAt = 0, DueAt = 10, ExpiresAt = 20 });
      Assert.That(OrderBoard.IsValid(s, r), Is.True);
      s.Orders.Add(new Order { Id = 2, CustomerId = "gus", DropId = "park", Packs = 1, PlacedAt = 0, DueAt = 10, ExpiresAt = 20 });
      Assert.That(OrderBoard.IsValid(s, r), Is.False);
      s.Orders[1].CustomerId = "chad";
      s.Orders[1].ExpiresAt = 5;
      Assert.That(OrderBoard.IsValid(s, r), Is.False);
    }

    [Test]
    public void A1_TrySpawnEnforcesMaxOpenItself()
    {
      var b = Board();
      for (int i = 0; i < 10; i++) b.TrySpawn(At(1, 9));
      Assert.That(b.Open.Count, Is.EqualTo(3));
    }

    [Test]
    public void A2_LiveListingAgreesWithDeliver()
    {
      var b = Board();
      Order o = Place(b, 1, 1);
      var (bag, w, econ) = Bag(2);
      Assert.That(b.FindLive(o.Id, o.ExpiresAt - 1), Is.SameAs(o));
      Assert.That(b.FindLive(o.Id, o.ExpiresAt), Is.Null);
      Assert.That(b.Deliver(o.Id, bag, w, econ, o.ExpiresAt).Outcome, Is.EqualTo(DealOutcome.NoSuchOrder));
      Assert.That(b.Open.Where(x => OrderBoard.IsLive(x, o.ExpiresAt)), Is.Empty);
    }

    [Test]
    public void NewGameHasAnEmptyBoard()
    {
      var s = GameState.NewGame(1UL, null);
      Assert.That(s.Customers.Orders, Is.Empty);
      Assert.That(s.Customers.Started, Is.False);
      Assert.That(s.Customers.NextOrderSec, Is.EqualTo(new OrderRules().FirstDelaySec));
    }
  }
}
