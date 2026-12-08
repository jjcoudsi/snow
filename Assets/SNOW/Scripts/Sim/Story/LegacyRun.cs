// Snow.Sim story (W2-08): today's 7-day debt run, isolated so Wave 3 (M1-03) can delete it whole.
// Ported from SnowGame.cs (ResetRun texts, EndDay, StartNextDay, Jobs/ActiveTarget, the order texts in
// MakeOrder/RemoveOrder and the delivery in Interact) and SnowGame.Play.cs (clock, strikes, BlackOut).
//
// Runtime wiring, per fixed tick while Phase == Playing:
//   run.Tick(ticker.TickDt, events);          // advances GameClock, runs the OrderBoard, may end the day
// and on player actions: run.Deliver(...), run.AddStrike(...), run.Blackout(...), run.Jobs(inputs).
// Summary screen → run.ContinueToNextDay(events). Over/Won → read State.End / EndTextId / EndAmount.
using System;
using System.Collections.Generic;

namespace Snow.Sim.Story
{
  public sealed class LegacyRun
  {
    public readonly GameState Game;
    public readonly StoryState State;
    public readonly LegacyRules Rules;
    public readonly EconomyRules Econ;
    public readonly OrderBoard Orders;
    public readonly Inbox Inbox;
    public readonly DayFlow Day;
    public readonly JobBoard Board = new JobBoard();
    readonly int _player;
    readonly EventQueue _scratch = new EventQueue(64);

    /// <param name="orders">The order board over Game.Customers (street stream).</param>
    public LegacyRun(GameState game, StoryState state, LegacyRules rules, EconomyRules econ, OrderBoard orders, int player = 0)
    {
      Game = game ?? throw new ArgumentNullException(nameof(game));
      State = state ?? throw new ArgumentNullException(nameof(state));
      Rules = rules ?? throw new ArgumentNullException(nameof(rules));
      Econ = econ ?? throw new ArgumentNullException(nameof(econ));
      Orders = orders ?? throw new ArgumentNullException(nameof(orders));
      _player = player;
      Inbox = new Inbox(state, rules.InboxKeep, player);
      Day = new DayFlow(rules);
    }

    public GameClock Clock => Game.Clock;
    public PlayerState Player => Game.Player(_player);
    public bool Playing => State.Phase == RunPhase.Playing;
    public bool Ended => State.Phase == RunPhase.Over || State.Phase == RunPhase.Won;

    /// <summary>Wallet over the player's state (made on use; not for per-frame paths).</summary>
    public Wallet Wallet() => new Wallet(Player.Wallet, Econ);

    /// <summary>Today's end-of-run text id for State.End (null while running).</summary>
    public string EndTextId => State.End switch
    {
      RunEnd.DebtShort => LegacyText.EndDebtShort,
      RunEnd.BustedSearch => LegacyText.EndBustedSearch,
      RunEnd.BustedRaid => LegacyText.EndBustedRaid,
      RunEnd.DebtCleared => LegacyText.EndWon,
      _ => null,
    };

    // ---- new game -----------------------------------------------------------------------------

    /// <summary>Today's ResetRun story part: clean story state, order board reset, Vince and Tess texts.
    /// Game.Clock should be <see cref="LegacyRules.NewClock"/> (day 1, 08:00, legacy rate).</summary>
    public void NewGame(EventQueue events)
    {
      State.Phase = RunPhase.Playing;
      State.End = RunEnd.None;
      State.EndAmount = 0;
      State.Strikes = 0;
      State.DebtPaid = 0;
      State.Stats.Reset();
      State.SummaryStats.Reset();
      State.SummaryDay = 0;
      State.SummaryDue = 0;
      State.Inbox.Clear();
      State.Unread = 0;
      State.ActiveJob = JobKind.None;
      State.ActiveOrderId = 0;
      Orders.Reset();

      var vince = Inbox.Send(LegacyText.Vince, LegacyText.VinceInherit, Clock, events).With("total", Rules.DebtTotal());
      if (Rules.NextDebt(1, out int d, out long amt)) vince.With("amount", amt).With("day", d).With("time", Rules.EndMinute);
      Inbox.Send(LegacyText.Tess, LegacyText.TessIntro, Clock, events);
    }

    // ---- the tick -----------------------------------------------------------------------------

    /// <summary>
    /// One fixed tick of play (today's UpdatePlay order: clock first, end the day at 22:00, then orders).
    /// <paramref name="tickDt"/> is real seconds (FixedTicker.TickDt) for the order timer.
    /// Returns true when this tick ended the day.
    /// </summary>
    public bool Tick(double tickDt, EventQueue events)
    {
      if (!Playing || Clock == null) return false;
      if (Day.Tick(Clock)) { EndDay(events); return true; }
      RunOrders(tickDt, events);
      return false;
    }

    void RunOrders(double dt, EventQueue events)
    {
      EventQueue q = events ?? _scratch;
      int from = q.Count;
      Orders.Tick(dt, Clock, q);
      HandleOrderEvents(q, from);
      if (events == null) _scratch.Clear();
    }

    /// <summary>Turns OrderBoard events pushed at index ≥ from into texts and job picks.</summary>
    void HandleOrderEvents(EventQueue q, int from)
    {
      int end = q.Count; // texts we add below land after this and are not re-read
      for (int i = from; i < end; i++)
      {
        SimEvent e = q[i];
        switch (e.Kind)
        {
          case SimEventKind.OrderAdded:
            OnOrderAdded(e.Value, q);
            break;
          case SimEventKind.OrderClosed:
            if (State.ActiveJob == JobKind.Order && State.ActiveOrderId == e.Value) { State.ActiveJob = JobKind.None; State.ActiveOrderId = 0; }
            break;
          case SimEventKind.Text:
            Inbox.Add(e.From, e.Text, Clock); // the customer's leave text (event already queued)
            break;
        }
      }
    }

    void OnOrderAdded(int orderId, EventQueue q)
    {
      Order o = Orders.Find(orderId);
      if (o == null) return;
      JobKind a = State.ActiveJob;
      if (a == JobKind.None || a == JobKind.Buy || a == JobKind.Pack || a == JobKind.Launder || a == JobKind.Debt)
      {
        State.ActiveJob = JobKind.Order;
        State.ActiveOrderId = o.Id;
      }
      Inbox.Send(o.CustomerId, LegacyText.CustOrder, Clock, q)
        .With("count", o.Packs).With("mix", o.MinMix).With("place", o.DropId)
        .With("time", (int)(o.DueAt % GameClock.SecondsPerDay / GameClock.SecondsPerMinute));
    }

    // ---- orders -------------------------------------------------------------------------------

    /// <summary>Today's hand-over at a drop (Invalid unless Playing), through the OrderBoard: stats, the active job and Tess's Dex
    /// text when rep reaches DealerRep.</summary>
    public DealResult Deliver(int orderId, Inventory bag, Wallet wallet, EventQueue events)
    {
      if (!Playing) return new DealResult(DealOutcome.Invalid, orderId, null, 0, 0); // the drop closes at 22:00
      DealResult r = Orders.Deliver(orderId, bag, wallet, Econ, Clock.TotalSeconds, events);
      if (!r.Ok) return r;
      State.Stats.Sold += r.Packs;
      State.Stats.Earned += r.Pay;
      if (State.ActiveJob == JobKind.Order && State.ActiveOrderId == r.OrderId) { State.ActiveJob = JobKind.None; State.ActiveOrderId = 0; }
      if (Orders.Rep == Rules.DealerRep) Inbox.Send(LegacyText.Tess, LegacyText.TessDex, Clock, events);
      return r;
    }

    /// <summary>Today's first pack starts the orders (OrderBoard.NotifyPacked).</summary>
    public void NotifyPacked() => Orders.NotifyPacked();

    // ---- jobs ---------------------------------------------------------------------------------

    /// <summary>The job list into a pooled list (no allocation once warm). Read it before the next call.</summary>
    public IReadOnlyList<Job> Jobs(in JobInputs inputs) => Board.Build(Game, _player, Orders, Rules, Econ, inputs);

    /// <summary>The compass job over the last <see cref="Jobs"/> build.</summary>
    public Job ActiveTarget() => Board.ActiveTarget(State);

    /// <summary>A raid was announced: the raid becomes the picked job (today's activeJob = "raid").</summary>
    public void FocusRaid() { State.ActiveJob = JobKind.Raid; State.ActiveOrderId = 0; }

    // ---- stats (today's DayStats; callers in other modules record their parts) ----------------

    public void RecordSpent(long amount) { if (amount > 0) State.Stats.Spent += amount; }
    public void RecordLaundered(long amount) { if (amount > 0) State.Stats.Laundered += amount; }
    public void RecordSeized(int count) { if (count > 0) State.Stats.Seized += count; }
    /// <summary>Dex sold a pack from his stock.</summary>
    public void RecordDealerSale() { State.Stats.Sold++; State.Stats.Dealer++; }
    /// <summary>Cash collected from Dex's box.</summary>
    public void RecordEarned(long amount) { if (amount > 0) State.Stats.Earned += amount; }

    // ---- strikes, blackout --------------------------------------------------------------------

    /// <summary>A search or raid found product. Returns true if that was the last strike (run over).
    /// The strike note/text stays with the caller (police, raids).</summary>
    public bool AddStrike(StrikeCause cause, EventQueue events)
    {
      if (Ended) return true;
      State.Strikes++;
      if (State.Strikes < Rules.Strikes) return false;
      Finish(RunPhase.Over, cause == StrikeCause.Raid ? RunEnd.BustedRaid : RunEnd.BustedSearch, 0, null);
      return true;
    }

    /// <summary>Today's BlackOut story part (only while Playing; else nothing happens and 0 is returned): lose a share of dirty cash and the whole bag, the clock jumps
    /// up to 2 h (never past 21:30, never back), Tess texts. Police reset and respawn stay with the caller.
    /// Returns the dollars lost.</summary>
    public long Blackout(Inventory bag, Wallet wallet, EventQueue events)
    {
      if (!Playing) return 0;
      long lost = wallet != null ? wallet.LoseDirtyShare(Econ.BlackoutDirtyLossBp) : 0;
      if (bag != null)
      {
        bag.Clear(out int packs, out _);
        RecordSeized(packs);
      }
      Day.BlackoutSkip(Clock);
      Inbox.Send(LegacyText.Tess, LegacyText.TessBlackout, Clock, events).With("amount", lost);
      return lost;
    }

    // ---- day flow -----------------------------------------------------------------------------

    /// <summary>Today's EndDay at 22:00: take the payment due (dirty first), or end the run short; after
    /// the last day the run is won; else the summary screen.</summary>
    public void EndDay(EventQueue events)
    {
      if (!Playing) return;
      int day = Clock.Day;
      long due = Rules.DebtOn(day);
      State.SummaryStats.CopyFrom(State.Stats);
      State.SummaryDay = day;
      State.SummaryDue = due;
      var wallet = Wallet();
      if (due > 0)
      {
        if (wallet.TrySpend(due) == MoneyResult.Ok) State.DebtPaid += due;
        else { Finish(RunPhase.Over, RunEnd.DebtShort, due - wallet.Total, events); return; }
      }
      if (day >= Rules.Days) { Finish(RunPhase.Won, RunEnd.DebtCleared, wallet.Total, events); return; }
      State.Phase = RunPhase.Summary;
    }

    /// <summary>Today's StartNextDay story part (summary screen → Enter): next morning on the clock, fresh
    /// stats and laundering caps, yesterday's orders expire through the board (OJ-01), Vince's reminder,
    /// the day-3 garage hint. Police, raids (stash heat decay), dealer bail, cops and the player's
    /// position/health stay with the caller.</summary>
    public bool ContinueToNextDay(EventQueue events)
    {
      if (State.Phase != RunPhase.Summary) return false;
      Day.NextMorning(Clock);
      int day = Clock.Day;
      State.Stats.Reset();
      State.Phase = RunPhase.Playing;
      Wallet().NewDay(day);

      EventQueue q = events ?? _scratch;
      int from = q.Count;
      Orders.StartDay(Clock.TotalSeconds, q);
      HandleOrderEvents(q, from);

      if (Rules.NextDebt(day, out int nd, out long amt))
      {
        if (nd == day) Inbox.Send(LegacyText.Vince, LegacyText.VinceDueTonight, Clock, q).With("amount", amt);
        else Inbox.Send(LegacyText.Vince, LegacyText.VinceNext, Clock, q).With("amount", amt).With("day", nd);
      }
      if (day == Rules.GarageHintDay) Inbox.Send(LegacyText.Tess, LegacyText.TessGarage, Clock, q);
      if (events == null) _scratch.Clear();
      return true;
    }

    void Finish(RunPhase phase, RunEnd end, long amount, EventQueue events)
    {
      State.Phase = phase;
      State.End = end;
      State.EndAmount = amount;
      events?.Push(SimEvent.Sound(phase == RunPhase.Won ? LegacyText.CueWin : LegacyText.CueBad, default));
    }
  }
}
