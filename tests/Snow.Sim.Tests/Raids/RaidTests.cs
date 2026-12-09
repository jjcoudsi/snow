using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Snow.Sim.Police;

namespace Snow.Sim.Tests.Raids
{
  public class RaidTests
  {
    const string P = "street_cut";
    static readonly V3 Door = new V3(0, 0, 0);
    static readonly V3 MotelPos = new V3(50, 0, 0);

    static GameClock At(int day, int hour, int minute = 0) =>
      GameClock.FromSave(GameClock.AbsoluteSeconds(day, hour * 60 + minute), 0);

    sealed class Rig
    {
      public WorldState World = new WorldState();
      public PoliceState Police = new PoliceState();
      public RaidsState State = new RaidsState();
      public RaidRules Rules = RaidRules.Legacy();
      public RaidSystem Raids;
      public EventQueue Events = new EventQueue();
      public StashState Motel;

      public Rig(bool enabled = true, bool product = true, double heat = 100)
      {
        Rules.RaidsEnabled = enabled;
        Raids = new RaidSystem(State, Rules);
        Motel = new StashState { Id = StashState.MotelId, Owned = true, Heat = heat };
        if (product) { Motel.LooseCans.Add(new CanStack { ProductId = P, Count = 5 }); Motel.Packs.Add(new PackStack { ProductId = P, Mix = 3, Count = 2 }); }
        Motel.Packs.Add(new PackStack { ProductId = P, Mix = 0, Count = 1 });
        World.Stashes.Add(Motel);
        World.Stashes.Add(new StashState { Id = StashState.GarageId, Owned = false, Heat = 500 });
      }

      public RaidTickResult Tick(GameClock c, double dt = 0.05) => Raids.Tick(dt, c, World, Police, Events);

      /// <summary>Schedule at 10:00 (raid 12:00) and send the squad at 11:30.</summary>
      public IReadOnlyList<int> Start()
      {
        Assert.That(Tick(At(1, 10)).Scheduled, Is.True);
        Assert.That(Tick(At(1, 11, 30)).SpawnSquad, Is.True);
        return Raids.SpawnSquad(World, Police, Door, MotelPos, Events).ToList();
      }

      public void Arrive(IEnumerable<int> ids)
      {
        foreach (int id in ids)
        {
          int k = State.Active.Squad.IndexOf(id);
          Police.Cop(id).Pos = State.Active.Targets[k];
        }
      }
    }

    // ---- flag and scheduling ----------------------------------------------------------------------

    [Test]
    public void RaidsAreOffByDefault()
    {
      Assert.That(RaidRules.Legacy().RaidsEnabled, Is.False);
      var rig = new Rig(enabled: false, heat: 1000);
      for (int h = 8; h < 22; h++) Assert.That(rig.Tick(At(1, h)).Scheduled, Is.False);
      Assert.That(rig.Raids.Active, Is.Null);
    }

    [Test]
    public void HeatAtTheLineSchedulesARaidTwoHoursLaterOnOwnedStashOnly()
    {
      var rig = new Rig(heat: 99.9);
      Assert.That(rig.Tick(At(1, 10)).Scheduled, Is.False);
      rig.Motel.Heat = 100;
      RaidTickResult r = rig.Tick(At(1, 10));
      Assert.That(r.Scheduled, Is.True);
      Assert.That(rig.Raids.Active.StashId, Is.EqualTo("motel"));
      Assert.That(rig.Raids.Active.At, Is.EqualTo(GameClock.AbsoluteSeconds(1, 12 * 60)));
      var l = new List<SimEvent>(); rig.Events.Drain(l);
      Assert.That(l.Single().Text, Is.EqualTo(RaidText.Warning));
    }

    [Test]
    public void G04_RaidTimeClampedBeforeDayEnd()
    {
      var rig = new Rig();
      rig.Tick(At(1, 20, 45));
      Assert.That(rig.Raids.Active.At, Is.EqualTo(GameClock.AbsoluteSeconds(1, 21 * 60 + 30)));
    }

    [Test]
    public void G04_HeatAfterTheLatestRaidTimeWaitsForTomorrow()
    {
      var rig = new Rig();
      Assert.That(rig.Tick(At(1, 21, 40)).Scheduled, Is.False);
      Assert.That(rig.Raids.Active, Is.Null);
      Assert.That(rig.Tick(At(2, 8)).Scheduled, Is.True);
      Assert.That(rig.Raids.Active.At, Is.EqualTo(GameClock.AbsoluteSeconds(2, 10 * 60)));
    }

    [Test]
    public void G04_OpenRaidIsResolvedAtDayEndNotDropped()
    {
      var rig = new Rig();
      var squad = rig.Start();
      rig.Arrive(squad.Take(1));
      Assert.That(rig.Raids.ResolveNow(rig.World, rig.Police, rig.Events), Is.EqualTo(RaidOutcome.Seized));
      Assert.That(rig.Raids.Active, Is.Null);
    }

    // ---- outcomes ---------------------------------------------------------------------------------

    [Test]
    public void SquadThatArrivesSeizesProductButNotSoda()
    {
      var rig = new Rig();
      var squad = rig.Start();
      rig.Arrive(squad);
      Assert.That(rig.Tick(At(1, 11, 59)).Outcome, Is.EqualTo(RaidOutcome.None));
      RaidTickResult r = rig.Tick(At(1, 12));
      Assert.That(r.Outcome, Is.EqualTo(RaidOutcome.Seized));
      Assert.That((r.SeizedPacks, r.SeizedCans), Is.EqualTo((2, 5)));
      Assert.That(rig.Motel.LooseCans, Is.Empty);
      Assert.That(rig.Motel.Packs.Single().Mix, Is.EqualTo(0));
      Assert.That(rig.Motel.Heat, Is.EqualTo(30));
    }

    [Test]
    public void NothingFoundSetsHeatTwenty()
    {
      var rig = new Rig(product: false);
      rig.Arrive(rig.Start());
      Assert.That(rig.Tick(At(1, 12)).Outcome, Is.EqualTo(RaidOutcome.NothingFound));
      Assert.That(rig.Motel.Heat, Is.EqualTo(20));
    }

    [Test]
    public void TD02_WipedSquadIsRepelledWithNoSeizure()
    {
      var rig = new Rig();
      var squad = rig.Start();
      rig.Arrive(squad); // even standing at the stash, down cops don't count
      foreach (int id in squad) rig.Police.Cop(id).Mode = CopMode.Down;
      RaidTickResult r = rig.Tick(At(1, 11, 45)); // before raid time
      Assert.That(r.Outcome, Is.EqualTo(RaidOutcome.Repelled));
      Assert.That(r.SeizedPacks + r.SeizedCans, Is.EqualTo(0));
      Assert.That(rig.Motel.LooseCans.Single().Count, Is.EqualTo(5));
      Assert.That(rig.Raids.Active, Is.Null);
      Assert.That(rig.Tick(At(1, 12)).Outcome, Is.EqualTo(RaidOutcome.None));
    }

    [Test]
    public void TD02_RemovedSquadCopsCountAsGone()
    {
      var rig = new Rig();
      foreach (int id in rig.Start()) rig.Police.RemoveCop(id);
      Assert.That(rig.Tick(At(1, 12)).Outcome, Is.EqualTo(RaidOutcome.Repelled));
    }

    [Test]
    public void TD01_HitOnOneSquadCopTurnsTheWholeSquadHostile()
    {
      var rig = new Rig();
      var squad = rig.Start();
      var rules = new PoliceRules(new PoliceTuning());
      rig.Police.Cop(squad[0]).ClearLine = true; // the victim sees who shot him
      var player = new PolicePlayerInput { Pos = new V3(10, 0, 0) };
      bool wanted = rig.Raids.SquadCopHit(squad[0], rules, rig.Police, player, CrimeKind.HitCop, rig.Events);
      Assert.That(wanted, Is.True);
      Assert.That(rig.Police.Wanted, Is.True);
      foreach (int id in squad) Assert.That(rig.Police.Cop(id).Mode, Is.EqualTo(CopMode.Hostile));
    }

    [Test]
    public void TD01_SquadCopMadeHostileByPoliceSpreadsToTheSquad()
    {
      var rig = new Rig();
      var squad = rig.Start();
      rig.Police.Cop(squad[2]).Mode = CopMode.Hostile; // e.g. Sim/Police GoHostile within its radius
      rig.Tick(At(1, 11, 40));
      foreach (int id in squad) Assert.That(rig.Police.Cop(id).Mode, Is.EqualTo(CopMode.Hostile));
    }

    [Test]
    public void AI08_StuckCopTimesOutAfterNinetySecondsWithWhoeverArrived()
    {
      var rig = new Rig();
      var squad = rig.Start();
      rig.Arrive(squad.Take(2)); // third cop is stuck at the door
      var c = At(1, 12);
      int ticks = 0;
      RaidTickResult r;
      do { r = rig.Tick(c, 0.05); ticks++; } while (r.Outcome == RaidOutcome.None && ticks < 10000);
      Assert.That(r.Outcome, Is.EqualTo(RaidOutcome.Seized));
      Assert.That(ticks * 0.05, Is.EqualTo(90).Within(0.06));
    }

    [Test]
    public void AI08_TimeoutWithNobodyThereIsAbandonedWithoutSeizure()
    {
      var rig = new Rig();
      rig.Start(); // nobody moves
      RaidTickResult r = default;
      for (int i = 0; i < 20 * 91 && r.Outcome == RaidOutcome.None; i++) r = rig.Tick(At(1, 12));
      Assert.That(r.Outcome, Is.EqualTo(RaidOutcome.Abandoned));
      Assert.That(rig.Motel.LooseCans.Single().Count, Is.EqualTo(5));
      Assert.That(rig.Raids.Active, Is.Null);
    }

    [Test]
    public void F3_UnsentSquadStillTimesOut()
    {
      var rig = new Rig();
      Assert.That(rig.Tick(At(1, 10)).Scheduled, Is.True);
      RaidTickResult r = default;
      int ticks = 0;
      while (r.Outcome == RaidOutcome.None && ticks < 5000) { r = rig.Tick(At(1, 12), 0.05); ticks++; }
      Assert.That(r.Outcome, Is.EqualTo(RaidOutcome.Abandoned));
      Assert.That(ticks * 0.05, Is.EqualTo(90).Within(0.06));
      Assert.That(rig.Motel.Heat, Is.EqualTo(rig.Rules.HeatAfterRepelled));
      Assert.That(rig.Motel.LooseCans.Single().Count, Is.EqualTo(5));
    }

    [Test]
    public void G05_SquadDespawnsAfterTheRaid()
    {
      var rig = new Rig();
      var squad = rig.Start();
      rig.Arrive(squad);
      RaidTickResult r = rig.Tick(At(1, 12));
      Assert.That(r.Outcome, Is.EqualTo(RaidOutcome.Seized));
      Assert.That(rig.Raids.Despawned, Is.EquivalentTo(squad));
      foreach (int id in squad) Assert.That(rig.Police.Cop(id), Is.Null);
    }

    [Test]
    public void G05_HostileSquadCopsDespawnOnceTheyStandDown()
    {
      var rig = new Rig();
      var squad = rig.Start();
      rig.Arrive(squad);
      rig.Police.Cop(squad[0]).Mode = CopMode.Hostile;
      rig.Tick(At(1, 11, 50)); // whole squad hostile now
      foreach (int id in squad.Skip(1)) rig.Police.Cop(id).Mode = CopMode.Down;
      Assert.That(rig.Raids.ResolveNow(rig.World, rig.Police), Is.EqualTo(RaidOutcome.Seized));
      Assert.That(rig.Raids.Active, Is.Null);
      Assert.That(rig.State.Leftover, Is.EqualTo(new[] { squad[0] }));
      rig.Tick(At(1, 12, 30));
      Assert.That(rig.Police.Cop(squad[0]), Is.Not.Null); // still chasing
      rig.Police.Cop(squad[0]).Mode = CopMode.Patrol;    // stars cleared, stood down
      rig.Tick(At(1, 12, 31));
      Assert.That(rig.Police.Cop(squad[0]), Is.Null);
      Assert.That(rig.Raids.Despawned, Is.EqualTo(new[] { squad[0] }));
      Assert.That(rig.State.Leftover, Is.Empty);
    }

    [Test]
    public void OnlyOneRaidAtATime()
    {
      var rig = new Rig();
      rig.World.Stashes[1].Owned = true;
      rig.Tick(At(1, 10));
      rig.Tick(At(1, 10, 5));
      Assert.That(rig.Raids.Active.StashId, Is.EqualTo("motel"));
    }

    // ---- heat -------------------------------------------------------------------------------------

    [Test]
    public void StoredProductHeatsOwnedStashesPerGameHour()
    {
      var rig = new Rig(heat: 0);
      RaidSystem.AddStoredHeat(rig.World, rig.Rules, 2.0);
      Assert.That(rig.Motel.Heat, Is.EqualTo((5 + 6) * 0.12 * 2).Within(1e-9)); // 5 loose + 2 packs × 3
      Assert.That(rig.World.Stashes[1].Heat, Is.EqualTo(500));                // garage not owned
    }

    [Test]
    public void NightBribeAndSearchHeatChanges()
    {
      var rig = new Rig(heat: 40);
      RaidSystem.NightCooldown(rig.World, rig.Rules);
      Assert.That(rig.Motel.Heat, Is.EqualTo(10));
      RaidSystem.BribeCooldown(rig.World, rig.Rules);
      Assert.That(rig.Motel.Heat, Is.EqualTo(0));
      RaidSystem.SearchSeizureHeat(rig.World, rig.Rules);
      Assert.That(rig.Motel.Heat, Is.EqualTo(15));
    }
  }

  public class DealerTests
  {
    const string P = "street_cut";

    sealed class FixedRng : IRandom
    {
      public float Value;
      public float Next01() => Value;
      public int Range(int minIncl, int maxExcl) => minIncl;
    }

    static (Dealer d, Inventory bag, Wallet w) Make(long clean = 500, params int[] mixes)
    {
      var econ = EconomyRules.FromDefs(null);
      var bag = new Inventory(new InventoryState { PackCapacity = 20, LooseCanCapacity = 24 });
      foreach (int m in mixes) bag.TryAdd(new PackItem(P, m));
      return (new Dealer(new DealerState(), RaidRules.Legacy()), bag, new Wallet(new WalletState { Clean = clean, LimitsDay = 1 }, econ));
    }

    [Test]
    public void HireNeedsRepThenCleanCash()
    {
      var (d, bag, w) = Make(349);
      Assert.That(d.Visit(2, bag, w).Action, Is.EqualTo(DealerAction.NeedRep));
      Assert.That(d.Visit(3, bag, w).Action, Is.EqualTo(DealerAction.NeedClean));
      w.State.Clean = 350;
      var q = new EventQueue();
      Assert.That(d.Visit(3, bag, w, q).Action, Is.EqualTo(DealerAction.Hired));
      Assert.That(w.Clean, Is.EqualTo(0));
      var ev = new List<SimEvent>(); q.Drain(ev);
      Assert.That((ev.Single().From, ev.Single().Text), Is.EqualTo(("dealer", "dealer.hired")));
    }

    [Test]
    public void RestockTakesLowestProductPacksUpToTen()
    {
      var (d, bag, w) = Make(500, 0, 6, 1, 1, 2, 3, 3, 3, 4, 4, 5, 5, 6);
      d.State.Hired = true;
      DealerVisit v = d.Visit(3, bag, w);
      Assert.That(v.Given, Is.EqualTo(10));
      Assert.That(d.State.Stock.Select(s => s.Mix), Is.EqualTo(new[] { 1, 1, 2, 3, 3, 3, 4, 4, 5, 5 }));
      Assert.That(bag.Items.Select(p => p.Mix), Is.EqualTo(new[] { 0, 6, 6 }));
    }

    [Test]
    public void SellsOldestEveryTwelveSecondsAtValueMinusCutAndCollects()
    {
      var (d, bag, w) = Make(500, 2, 3);
      d.State.Hired = true;
      d.Visit(3, bag, w);
      var econ = EconomyRules.FromDefs(DefsLoader.Load(Snow.Sim.Tests.Core.TuningTests.ReadData)); var rng = new FixedRng { Value = 0 };
      DealerTickResult r = default; int ticks = 0;
      while (!r.Sold && ticks < 1000) { r = d.Tick(0.05, false, econ, rng); ticks++; }
      Assert.That(ticks, Is.EqualTo(240).Within(1));
      long value = Prices.DealerPayout(econ, 2); // the oldest pack (mix 2): value minus the dealer's cut
      Assert.That(value, Is.GreaterThan(0));
      Assert.That(r.Value, Is.EqualTo(value));
      DealerVisit v = d.Visit(3, bag, w);
      Assert.That(v.Collected, Is.EqualTo(value));
      Assert.That(w.Dirty, Is.EqualTo(value));
      Assert.That(d.State.Box, Is.EqualTo(0));
    }

    [Test]
    public void CopNearCanJailHimAndStockIsLostUntilTomorrow()
    {
      var (d, bag, w) = Make(500, 2, 3, 4);
      d.State.Hired = true; d.Visit(3, bag, w);
      var econ = EconomyRules.FromDefs(null);
      DealerTickResult r = d.Tick(12, true, econ, new FixedRng { Value = 0.29f });
      Assert.That(r.Arrested, Is.True);
      Assert.That(r.Lost, Is.EqualTo(3));
      Assert.That(d.StockCount, Is.EqualTo(0));
      Assert.That(d.Visit(3, bag, w).Action, Is.EqualTo(DealerAction.Jailed));
      d.NewDay();
      Assert.That(d.Visit(3, bag, w).Action, Is.EqualTo(DealerAction.Visited));
    }

    [Test]
    public void CopNearButLuckyStillSells()
    {
      var (d, bag, w) = Make(500, 2);
      d.State.Hired = true; d.Visit(3, bag, w);
      DealerTickResult r = d.Tick(12, true, EconomyRules.FromDefs(null), new FixedRng { Value = 0.3f });
      Assert.That(r.Sold, Is.True);
      Assert.That(d.State.Jailed, Is.False);
    }
  }
}
