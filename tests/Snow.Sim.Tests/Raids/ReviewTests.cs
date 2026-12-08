// qa-lead review of W2-06 (Sim/Raids): adversarial checks for BUGS C1, C2, H2 (AI-08), H3 (G-04),
// H4 (G-05), the RaidsEnabled flag over many days, money safety, the heat-after-repelled ruling, and A1/A2.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Snow.Sim.Police;

namespace Snow.Sim.Tests.Raids
{
  public class RaidReviewTests
  {
    const string P = "street_cut";
    static readonly V3 Door = new V3(0, 0, 0);
    static readonly V3 MotelPos = new V3(50, 0, 0);

    static GameClock At(int day, int hour, int minute = 0) =>
      GameClock.FromSave(GameClock.AbsoluteSeconds(day, hour * 60 + minute), 0);

    static List<SimEvent> Drain(EventQueue q) { var l = new List<SimEvent>(); q.Drain(l); return l; }

    sealed class Rig
    {
      public WorldState World = new WorldState();
      public PoliceState Police = new PoliceState();
      public RaidsState State = new RaidsState();
      public RaidRules Rules = RaidRules.Legacy();
      public RaidSystem Raids;
      public EventQueue Events = new EventQueue();
      public StashState Motel;

      public Rig(bool enabled = true, double heat = 100)
      {
        Rules.RaidsEnabled = enabled;
        Raids = new RaidSystem(State, Rules);
        Motel = new StashState { Id = StashState.MotelId, Owned = true, Heat = heat };
        Restock();
        World.Stashes.Add(Motel);
      }

      public void Restock()
      {
        Motel.LooseCans.Clear(); Motel.Packs.Clear();
        Motel.LooseCans.Add(new CanStack { ProductId = P, Count = 5 });
        Motel.Packs.Add(new PackStack { ProductId = P, Mix = 3, Count = 2 });
        Motel.Packs.Add(new PackStack { ProductId = P, Mix = 0, Count = 1 });
      }

      public RaidTickResult Tick(GameClock c, double dt = 0.05) => Raids.Tick(dt, c, World, Police, Events);

      public List<int> Start(int day = 1)
      {
        Assert.That(Tick(At(day, 10)).Scheduled, Is.True);
        Assert.That(Tick(At(day, 11, 30)).SpawnSquad, Is.True);
        return Raids.SpawnSquad(World, Police, Door, MotelPos, Events).ToList();
      }

      public void Arrive(IEnumerable<int> ids)
      {
        foreach (int id in ids) Police.Cop(id).Pos = State.Active.Targets[State.Active.Squad.IndexOf(id)];
      }

      public bool HasProduct => new Stash(Motel).HasProduct;
    }

    // ---- C1 / TD-01 -------------------------------------------------------------------------------

    [TestCase(true)]
    [TestCase(false)]
    public void C1_HitOnSquadCopWithNoOtherWitnessMakesPlayerWantedAndTurnsWholeSquad(bool legacyPolice)
    {
      var rig = new Rig();
      var squad = rig.Start();
      var police = new PoliceRules(new PoliceTuning(), new PerceptionTuning(), new FixedRng(), 0) { LegacyRules = legacyPolice };
      var victim = rig.Police.Cop(squad[1]);
      victim.ClearLine = true; // only the victim can see the player
      var player = new PolicePlayerInput { Pos = victim.Pos + new V3(3, 0, 0) };
      bool wanted = rig.Raids.SquadCopHit(squad[1], police, rig.Police, player, CrimeKind.HitCop, rig.Events);
      Assert.That(wanted, Is.True, "hitting a raid cop must make the player wanted");
      Assert.That(squad.Select(id => rig.Police.Cop(id).Mode), Is.All.EqualTo(CopMode.Hostile));
      // The raid itself cannot then quietly seize while every cop is chasing: nothing in Raid mode, so only the timeout resolves it.
      Assert.That(rig.Tick(At(1, 12)).Outcome, Is.EqualTo(RaidOutcome.None));
    }

    [Test]
    public void C1_DownSquadCopIsNotRevivedByTheSpread()
    {
      var rig = new Rig();
      var squad = rig.Start();
      rig.Police.Cop(squad[0]).Mode = CopMode.Down;
      rig.Police.Cop(squad[2]).Mode = CopMode.Hostile;
      rig.Tick(At(1, 11, 40));
      Assert.That(rig.Police.Cop(squad[0]).Mode, Is.EqualTo(CopMode.Down));
      Assert.That(rig.Police.Cop(squad[1]).Mode, Is.EqualTo(CopMode.Hostile));
    }

    // ---- C2 / TD-02 -------------------------------------------------------------------------------

    [Test]
    public void C2_SquadWipedAtTheStashOnRaidTimeIsRepelledNotSeized()
    {
      var rig = new Rig();
      var squad = rig.Start();
      rig.Arrive(squad);
      foreach (int id in squad) rig.Police.Cop(id).Mode = CopMode.Down; // KO'd on the doorstep
      Drain(rig.Events);
      RaidTickResult r = rig.Tick(At(1, 12));
      Assert.That(r.Outcome, Is.EqualTo(RaidOutcome.Repelled));
      Assert.That(r.SeizedPacks + r.SeizedCans, Is.EqualTo(0));
      Assert.That(rig.HasProduct, Is.True);
      Assert.That(Drain(rig.Events).Select(e => e.Text), Has.None.EqualTo(RaidText.Seized));
    }

    [Test]
    public void C2_WipedSquadAtDayEndIsRepelledNotSeized()
    {
      var rig = new Rig();
      var squad = rig.Start();
      rig.Arrive(squad);
      foreach (int id in squad) rig.Police.Cop(id).Mode = CopMode.Down;
      Assert.That(rig.Raids.ResolveNow(rig.World, rig.Police, rig.Events), Is.EqualTo(RaidOutcome.Repelled));
      Assert.That(rig.HasProduct, Is.True);
    }

    [Test]
    public void C2_MixOfDownAndDespawnedCopsIsRepelled()
    {
      var rig = new Rig();
      var squad = rig.Start();
      rig.Police.Cop(squad[0]).Mode = CopMode.Down;
      rig.Police.RemoveCop(squad[1]);
      rig.Police.RemoveCop(squad[2]);
      Assert.That(rig.Tick(At(1, 11, 45)).Outcome, Is.EqualTo(RaidOutcome.Repelled));
      Assert.That(rig.HasProduct, Is.True);
      Assert.That(rig.Raids.Active, Is.Null);
    }

    // ---- AI-08 / H2 -------------------------------------------------------------------------------

    [Test]
    public void AI08_TimeoutIsNinetyRealSecondsNotGameTime()
    {
      var rig = new Rig();
      var squad = rig.Start();
      rig.Arrive(squad.Take(2)); // third cop stuck at the door
      var clock = At(1, 12);
      int ticks = 0; RaidTickResult r = default;
      while (r.Outcome == RaidOutcome.None && ticks < 5000) { r = rig.Tick(clock, 0.05); ticks++; }
      Assert.That(ticks, Is.InRange(1799, 1802)); // 90 s at 20 Hz
      Assert.That(r.Outcome, Is.EqualTo(RaidOutcome.Seized));
    }

    [Test]
    public void AI08_ClockJumpDoesNotSkipTheTimeout()
    {
      var rig = new Rig();
      var squad = rig.Start();
      rig.Arrive(squad.Take(1));
      Assert.That(rig.Tick(At(1, 18), 0.05).Outcome, Is.EqualTo(RaidOutcome.None)); // 6 game hours later, 0.05 real s
      Assert.That(rig.Tick(At(1, 18), 89.9).Outcome, Is.EqualTo(RaidOutcome.None));
      Assert.That(rig.Tick(At(1, 18), 0.1).Outcome, Is.EqualTo(RaidOutcome.Seized));
    }

    [Test]
    public void AI08_SquadThatStoodDownToPatrolStillEndsTheRaid()
    {
      var rig = new Rig();
      var squad = rig.Start();
      foreach (int id in squad) rig.Police.Cop(id).Mode = CopMode.Patrol; // stars cleared mid-raid
      var clock = At(1, 12);
      RaidTickResult r = default;
      for (int i = 0; i < 2000 && r.Outcome == RaidOutcome.None; i++) r = rig.Tick(clock, 0.05);
      Assert.That(r.Outcome, Is.EqualTo(RaidOutcome.Abandoned));
      Assert.That(rig.Raids.Active, Is.Null);
      Assert.That(squad.Select(id => rig.Police.Cop(id)), Is.All.Null);
    }

    // ---- G-04 / H3 --------------------------------------------------------------------------------

    [Test]
    public void G04_EveryScheduleMinuteOfTheDayLandsOnOrBefore2130SameDayAndNotInThePast()
    {
      for (int m = 0; m < GameClock.MinutesPerDay; m++)
      {
        var rig = new Rig();
        var clock = GameClock.FromSave(GameClock.AbsoluteSeconds(3, m), 0);
        RaidTickResult r = rig.Tick(clock);
        if (!r.Scheduled) { Assert.That(m, Is.GreaterThan(21 * 60 + 30), "only after 21:30 may it wait"); continue; }
        long at = rig.Raids.Active.At;
        Assert.That(at, Is.GreaterThanOrEqualTo(clock.TotalSeconds), "minute " + m);
        Assert.That(at, Is.LessThanOrEqualTo(GameClock.AbsoluteSeconds(3, 21 * 60 + 30)), "minute " + m);
      }
    }

    [Test]
    public void G04_OpenRaidWithNobodyThereIsAbandonedAtDayEndAndHeatDrops()
    {
      var rig = new Rig(heat: 400);
      rig.Start();
      Assert.That(rig.Raids.ResolveNow(rig.World, rig.Police, rig.Events), Is.EqualTo(RaidOutcome.Abandoned));
      Assert.That(rig.Motel.Heat, Is.EqualTo(30));
      Assert.That(rig.HasProduct, Is.True);
    }

    /// <summary>Finding F1: day end before the squad leaves (e.g. sleep at 20:00 with a 21:30 raid) returns
    /// Abandoned but leaves stash heat over the line and sends no text, unlike every other Abandoned.</summary>
    [Test]
    [Ignore("W2-06 finding F1: ResolveNow before SquadSent skips heat reset and scanner text (fix before raids on)")]
    public void F1_DayEndBeforeSquadLeavesAlsoResetsHeat()
    {
      var rig = new Rig(heat: 400);
      Assert.That(rig.Tick(At(1, 19, 30)).Scheduled, Is.True);
      Drain(rig.Events);
      Assert.That(rig.Raids.ResolveNow(rig.World, rig.Police, rig.Events), Is.EqualTo(RaidOutcome.Abandoned));
      Assert.That(rig.Motel.Heat, Is.EqualTo(rig.Rules.HeatAfterRepelled));
      Assert.That(Drain(rig.Events).Select(e => e.Text), Has.Some.EqualTo(RaidText.Abandoned));
    }

    [Test]
    public void F1_Evidence_DayEndBeforeSquadLeavesKeepsHeatToday()
    {
      var rig = new Rig(heat: 400);
      rig.Tick(At(1, 19, 30));
      rig.Raids.ResolveNow(rig.World, rig.Police, rig.Events);
      Assert.That(rig.Motel.Heat, Is.EqualTo(400)); // current behaviour; F1 wants 30
    }

    // ---- G-05 / H4 --------------------------------------------------------------------------------

    [Test]
    public void G05_TwentyRaidsInARowNeverGrowTheCopCount()
    {
      var rig = new Rig();
      rig.Police.AddCop(900, new V3(5, 0, 5));
      rig.Police.AddCop(901, new V3(9, 0, 9));
      for (int day = 1; day <= 20; day++)
      {
        rig.Motel.Heat = 100; rig.Restock();
        var squad = rig.Start(day);
        if (day % 3 == 0) rig.Arrive(squad);                                       // seized
        else if (day % 3 == 1) foreach (int id in squad) rig.Police.Cop(id).Mode = CopMode.Down; // repelled
        RaidTickResult r = default; var c = At(day, 12);
        for (int i = 0; i < 2000 && rig.Raids.Active != null; i++) r = rig.Tick(c, 0.05);
        Assert.That(rig.Raids.Active, Is.Null, "day " + day);
        // Down cops are bodies the Runtime clears; nothing from the squad still patrols.
        Assert.That(rig.Police.Cops.Count(x => x.Mode != CopMode.Down), Is.EqualTo(2), "day " + day);
        rig.Police.Cops.RemoveAll(x => x.Mode == CopMode.Down);
      }
    }

    [Test]
    public void G05_LeftoverHostileGoesHomeAfterWantedSystemClearsStars()
    {
      var rig = new Rig();
      var squad = rig.Start();
      rig.Arrive(squad);
      foreach (int id in squad) rig.Police.Cop(id).Mode = CopMode.Hostile;
      Assert.That(rig.Raids.ResolveNow(rig.World, rig.Police), Is.EqualTo(RaidOutcome.Seized));
      Assert.That(rig.State.Leftover.Count, Is.EqualTo(3));
      new WantedSystem(new PerceptionTuning()).Clear(rig.Police, null);
      rig.Tick(At(1, 13));
      Assert.That(squad.Select(id => rig.Police.Cop(id)), Is.All.Null);
      Assert.That(rig.State.Leftover, Is.Empty);
    }

    // ---- flag -------------------------------------------------------------------------------------

    [Test]
    public void RaidsOff_SixtyDaysOfRisingHeatScheduleNothing()
    {
      var rig = new Rig(enabled: false, heat: 0);
      rig.Police.AddCop(900, new V3(5, 0, 5));
      for (int day = 1; day <= 60; day++)
      {
        rig.Motel.Heat += 48; // a morning of packing (10 packs at mix 3 x 1.6)
        for (int m = 8 * 60; m < 22 * 60; m++)
        {
          RaidSystem.AddStoredHeat(rig.World, rig.Rules, 1.0 / 60);
          RaidTickResult r = rig.Tick(GameClock.FromSave(GameClock.AbsoluteSeconds(day, m), 0), 2.5);
          Assert.That(r.Scheduled || r.SpawnSquad || r.Outcome != RaidOutcome.None, Is.False);
        }
        Assert.That(rig.Raids.ResolveNow(rig.World, rig.Police, rig.Events), Is.EqualTo(RaidOutcome.None));
        RaidSystem.NightCooldown(rig.World, rig.Rules);
      }
      Assert.That(rig.Motel.Heat, Is.GreaterThan(rig.Rules.RaidLine)); // heat really did cross the line
      Assert.That(rig.Raids.Active, Is.Null);
      Assert.That(rig.Raids.SpawnSquad(rig.World, rig.Police, Door, MotelPos), Is.Empty);
      Assert.That(rig.Police.Cops.Count, Is.EqualTo(1));
      Assert.That(Drain(rig.Events), Is.Empty);
      Assert.That(rig.HasProduct, Is.True);
    }

    // ---- ruling: heat after repelled / abandoned ---------------------------------------------------

    [Test]
    public void Ruling_RepelledAndAbandonedSetHeatThirtyAndDoNotRefireAtOnce()
    {
      var rig = new Rig(heat: 900);
      var squad = rig.Start();
      foreach (int id in squad) rig.Police.Cop(id).Mode = CopMode.Down;
      Assert.That(rig.Tick(At(1, 11, 40)).Outcome, Is.EqualTo(RaidOutcome.Repelled));
      Assert.That(rig.Motel.Heat, Is.EqualTo(30));
      Assert.That(rig.Tick(At(1, 11, 41)).Scheduled, Is.False);
      // Product still stored (11 specials): ~53 game hours to climb back to 100 without packing.
      RaidSystem.AddStoredHeat(rig.World, rig.Rules, 50);
      Assert.That(rig.Motel.Heat, Is.LessThan(rig.Rules.RaidLine));
    }

    // ---- money ------------------------------------------------------------------------------------

    sealed class FixedRng : IRandom
    {
      public float Value = 0.99f;
      public float Next01() => Value;
      public int Range(int minIncl, int maxExcl) => minIncl;
    }

    [Test]
    public void Dealer_PaysExactlyOncePerPackNoMatterHowLongOrHowOftenYouVisit()
    {
      var econ = EconomyRules.Legacy();
      var bag = new Inventory(new InventoryState { PackCapacity = 20, LooseCanCapacity = 24 });
      int[] mixes = { 1, 2, 3, 4, 6, 0, 0 };
      foreach (int m in mixes) bag.TryAdd(new PackItem(P, m));
      var w = new Wallet(new WalletState { Clean = 350, LimitsDay = 1 }, econ);
      var d = new Dealer(new DealerState(), RaidRules.Legacy());
      Assert.That(d.Visit(3, bag, w).Action, Is.EqualTo(DealerAction.Hired));
      Assert.That(d.Visit(3, bag, w).Given, Is.EqualTo(5)); // soda stays in the bag
      long expected = mixes.Where(m => m > 0).Sum(m => Prices.DealerPayout(econ, m));
      var rng = new FixedRng();
      for (int i = 0; i < 100_000; i++) d.Tick(i % 7 == 0 ? 1000 : 0.05, false, econ, rng);
      for (int i = 0; i < 5; i++) d.Visit(3, bag, w);
      Assert.That(w.Dirty, Is.EqualTo(expected));
      Assert.That(w.Clean, Is.EqualTo(0)); // hired once, charged once
      Assert.That(d.State.Box, Is.EqualTo(0));
      Assert.That(d.StockCount, Is.EqualTo(0));
      Assert.That(bag.Items.Count(p => p.Mix == 0), Is.EqualTo(2));
    }

    [Test]
    public void Raids_NeverTouchMoneyAndSeizeOnlyProduct()
    {
      var rig = new Rig();
      var squad = rig.Start();
      rig.Arrive(squad);
      RaidTickResult r = rig.Tick(At(1, 12));
      Assert.That(r.Outcome, Is.EqualTo(RaidOutcome.Seized));
      Assert.That(r.SeizedCans, Is.EqualTo(5));
      Assert.That(r.SeizedPacks, Is.EqualTo(2));
      Assert.That(rig.Motel.Packs.Single().Mix, Is.EqualTo(0)); // soda pack stays
    }

    // ---- A1 / A2 ----------------------------------------------------------------------------------

    [Test]
    public void A1_CapHoldsForDirectSpawnsAndTicksAcrossTheDay()
    {
      var r = OrderRules.Legacy(); r.MaxOpenTotal = 1;
      var b = new OrderBoard(new CustomersState(), r, new SimRandom(9).Street, new WorldState());
      b.Reset(); b.NotifyPacked();
      for (int h = 8; h < 20; h++)
      {
        var c = At(1, h);
        for (int i = 0; i < 50; i++) { b.TrySpawn(c); b.Tick(0.5, c); Assert.That(b.Open.Count, Is.LessThanOrEqualTo(1)); }
      }
    }

    [Test]
    public void A2_FindLiveRejectsUnknownAndExpired()
    {
      var b = new OrderBoard(new CustomersState(), OrderRules.Legacy(), new SimRandom(2).Street, new WorldState());
      Assert.That(OrderBoard.IsLive(null, 0), Is.False);
      Assert.That(b.FindLive(12345, 0), Is.Null);
      Order o = b.TrySpawn(At(1, 9));
      Assert.That(o, Is.Not.Null);
      Assert.That(b.FindLive(o.Id, o.ExpiresAt + 1), Is.Null);
      Assert.That(b.FindLive(o.Id, o.PlacedAt), Is.SameAs(o));
    }
  }
}
