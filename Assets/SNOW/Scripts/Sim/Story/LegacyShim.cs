// SHORT-LIVED SHIM (M1 legacy removal, docs/studio/wave3/M1-legacy-removal.md). The 7-day debt run is gone:
// no strikes, no debt days, no Vince game over, no blackout, no legacy clock. These types keep only what Game/*
// still compiles against, so HEAD builds while unity-specialist removes the legacy callers. What M1 mode still
// reads from them (the inbox, the day stats, the job-board owner) keeps working; every legacy-run entry point is
// a no-op. Delete this file once Game/* no longer names LegacyRun, LegacyRules or LegacyText.
using System;
using System.Collections.Generic;

namespace Snow.Sim.Story
{
  /// <summary>Shim: legacy numbers Game/* still assigns or reads. Nothing in Sim uses them.</summary>
  public sealed class LegacyRules
  {
    public int Days = 7;
    public double DaySeconds = 180;
    public long[] DebtByDay = new long[8];
    public int Strikes = 3;
    public int DealerRep = 3;
    public long DealerPrice = 350;
    public long BrickPrice = 180;
    public int InboxKeep = 20;

    public static LegacyRules Legacy() => new LegacyRules();

    /// <summary>Shim: an ordinary M1-rate clock, Day 1 08:00.</summary>
    public GameClock NewClock(int tickHz = FixedTicker.DefaultHz) => GameClock.StartAt(1, 8 * 60, GameClock.DefaultRealSecondsPerDay, tickHz);

    /// <summary>Shim: there is no debt schedule any more.</summary>
    public long DebtTotal() => 0;

    /// <summary>Shim: there is no debt schedule any more.</summary>
    public bool NextDebt(int from, out int day, out long amount) { day = 0; amount = 0; return false; }
  }

  /// <summary>Shim: the one legacy sender id Game/* still compares against.</summary>
  public static class LegacyText
  {
    public const string Vince = "vince";
  }

  /// <summary>Shim: the old run object, reduced to the views M1 mode still reads (inbox, day stats, job board).
  /// The legacy run itself (day end, debt, strikes, game over, blackout) no longer exists.</summary>
  public sealed class LegacyRun
  {
    public readonly GameState Game;
    public readonly StoryState State;
    public readonly LegacyRules Rules;
    public readonly EconomyRules Econ;
    public readonly OrderBoard Orders;
    public readonly Inbox Inbox;
    public readonly JobBoard Board = new JobBoard();
    static readonly IReadOnlyList<Job> NoJobs = new Job[0];

    public LegacyRun(GameState game, StoryState state, LegacyRules rules, EconomyRules econ, OrderBoard orders, int player = 0)
    {
      Game = game ?? throw new ArgumentNullException(nameof(game));
      State = state ?? throw new ArgumentNullException(nameof(state));
      Rules = rules ?? new LegacyRules();
      Econ = econ;
      Orders = orders;
      Inbox = new Inbox(state, Rules.InboxKeep, player);
    }

    public bool Playing => State.Phase == RunPhase.Playing;
    public string EndTextId => null;

    public void NewGame(EventQueue events) { }
    public bool Tick(double tickDt, EventQueue events) => false;
    public DealResult Deliver(int orderId, Inventory bag, Wallet wallet, EventQueue events) =>
      Orders != null ? Orders.Deliver(orderId, bag, wallet, Econ, Game.Clock.TotalSeconds, events) : default;
    public void NotifyPacked() => Orders?.NotifyPacked();
    public IReadOnlyList<Job> Jobs(in JobInputs inputs) => NoJobs;
    public Job ActiveTarget() => Board.ActiveTarget(State);
    public void FocusRaid() { State.ActiveJob = JobKind.Raid; State.ActiveOrderId = 0; }

    public void RecordSpent(long amount) { if (amount > 0) State.Stats.Spent += amount; }
    public void RecordLaundered(long amount) { if (amount > 0) State.Stats.Laundered += amount; }
    public void RecordSeized(int count) { if (count > 0) State.Stats.Seized += count; }
    public void RecordDealerSale() { State.Stats.Sold++; State.Stats.Dealer++; }
    public void RecordEarned(long amount) { if (amount > 0) State.Stats.Earned += amount; }

    /// <summary>Shim: strikes are gone (M1 uses Caught outcomes). Never ends the run.</summary>
    public bool AddStrike(StrikeCause cause, EventQueue events) => false;
    /// <summary>Shim: the legacy blackout is gone (M1: KnockedOut through M1Run). Loses nothing.</summary>
    public long Blackout(Inventory bag, Wallet wallet, EventQueue events) => 0;
    public bool ContinueToNextDay(EventQueue events) => false;
  }
}
