using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Snow.Sim.Story;
using Snow.Sim.Tests.Text;
using Snow.Sim.Text;

namespace Snow.Sim.Tests.Story
{
  public class LegacyRunTests
  {
    const double Dt = 0.05;

    internal static LegacyRun NewRun(out EventQueue q, ulong seed = 1)
    {
      var econ = EconomyRules.Legacy();
      var rules = LegacyRules.Legacy();
      var g = GameState.NewGame(seed, null, econ);
      g.Clock = rules.NewClock();
      var board = new OrderBoard(g.Customers, OrderRules.Legacy(), g.Rng.Street, g.World);
      var run = new LegacyRun(g, new StoryState(), rules, econ, board);
      q = new EventQueue();
      run.NewGame(q);
      return run;
    }

    static List<SimEvent> Drain(EventQueue q) { var l = new List<SimEvent>(); q.Drain(l); return l; }

    /// <summary>Ticks until the day ends; returns the ticks run.</summary>
    static int RunDay(LegacyRun run, EventQueue q, System.Action perTick = null)
    {
      for (int n = 1; n < 100_000; n++)
      {
        long before = run.Clock.TotalSeconds;
        bool ended = run.Tick(Dt, q);
        Assert.That(run.Clock.TotalSeconds, Is.GreaterThanOrEqualTo(before), "clock went back");
        perTick?.Invoke();
        if (q.Count > 2000) q.Clear();
        if (ended) return n;
      }
      Assert.Fail("day never ended");
      return 0;
    }

    [Test]
    public void NewGameTextsVinceThenTessWithDebtArgs()
    {
      var run = NewRun(out var q);
      var ev = Drain(q);
      Assert.That(ev.Select(e => e.Kind), Is.EqualTo(new[] { SimEventKind.Text, SimEventKind.Text }));
      Assert.That(ev[0].From, Is.EqualTo("vince"));
      Assert.That(ev[0].Text, Is.EqualTo(LegacyText.VinceInherit));
      Assert.That(run.State.Unread, Is.EqualTo(2));
      Assert.That(run.Inbox[0].TextId, Is.EqualTo(LegacyText.TessIntro)); // newest first
      var vince = run.Inbox.Find(ev[0].Value);
      Assert.That(vince.TryGet("total", out long total) && total == 8000);
      Assert.That(vince.TryGet("amount", out long amt) && amt == 500);
      Assert.That(vince.TryGet("day", out long day) && day == 2);
      Assert.That(vince.TryGet("time", out long time) && time == 22 * 60);
      Assert.That(run.Clock.Day, Is.EqualTo(1));
      Assert.That(run.Clock.MinuteOfDay, Is.EqualTo(8 * 60));
    }

    [Test]
    public void DayRunsEightToTenInDaySecondsOfTicksOnTheGameClock()
    {
      var run = NewRun(out var q);
      int ticks = RunDay(run, q);
      Assert.That(ticks * Dt, Is.EqualTo(180).Within(0.2), "14 game hours take daySeconds");
      Assert.That(run.Clock.Day, Is.EqualTo(1));
      Assert.That(run.Clock.MinuteOfDay, Is.EqualTo(22 * 60));
      Assert.That(run.State.Phase, Is.EqualTo(RunPhase.Summary));
      Assert.That(run.State.SummaryDay, Is.EqualTo(1));
      Assert.That(run.State.SummaryDue, Is.EqualTo(0));
      long t = run.Clock.TotalSeconds;
      Assert.That(run.Tick(Dt, q), Is.False, "no ticks on the summary screen");
      Assert.That(run.Clock.TotalSeconds, Is.EqualTo(t));
    }

    [Test]
    public void ContinueGoesToNextMorningForwardAndVinceReminds()
    {
      var run = NewRun(out var q);
      RunDay(run, q);
      Drain(q);
      long before = run.Clock.TotalSeconds;
      Assert.That(run.ContinueToNextDay(q), Is.True);
      Assert.That(run.Clock.TotalSeconds, Is.GreaterThan(before));
      Assert.That(run.Clock.Day, Is.EqualTo(2));
      Assert.That(run.Clock.MinuteOfDay, Is.EqualTo(8 * 60));
      Assert.That(run.State.Phase, Is.EqualTo(RunPhase.Playing));
      Assert.That(run.Player.Wallet.LimitsDay, Is.EqualTo(2), "laundering caps reset");
      Assert.That(run.Inbox[0].TextId, Is.EqualTo(LegacyText.VinceDueTonight));
      Assert.That(run.Inbox[0].TryGet("amount", out long a) && a == 500);
      Assert.That(run.ContinueToNextDay(q), Is.False, "only from the summary");
    }

    [Test]
    public void ShortOnDayTwoEndsTheRunWithTheShortfall()
    {
      var run = NewRun(out var q);
      RunDay(run, q); run.ContinueToNextDay(q); Drain(q);
      RunDay(run, q);
      Assert.That(run.State.Phase, Is.EqualTo(RunPhase.Over));
      Assert.That(run.State.End, Is.EqualTo(RunEnd.DebtShort));
      Assert.That(run.State.EndAmount, Is.EqualTo(100)); // 500 due, 400 start cash
      Assert.That(run.EndTextId, Is.EqualTo(LegacyText.EndDebtShort));
      Assert.That(run.Player.Wallet.Dirty, Is.EqualTo(400), "nothing taken when short");
      Assert.That(Drain(q).Any(e => e.Kind == SimEventKind.Sound && e.Cue == "bad"));
      Assert.That(run.ContinueToNextDay(q), Is.False);
    }

    [Test]
    public void PayingEveryDebtWinsAfterDaySevenWithTexts()
    {
      var run = NewRun(out var q);
      run.Player.Wallet.Clean = 9000;
      var seen = new List<string>();
      for (int day = 1; day <= 7; day++)
      {
        Assert.That(run.Clock.Day, Is.EqualTo(day));
        Assert.That(run.Clock.MinuteOfDay, Is.EqualTo(8 * 60));
        RunDay(run, q);
        if (day < 7) { Assert.That(run.State.Phase, Is.EqualTo(RunPhase.Summary)); run.ContinueToNextDay(q); }
        seen.AddRange(Drain(q).Where(e => e.Kind == SimEventKind.Text).Select(e => e.Text));
      }
      Assert.That(run.State.Phase, Is.EqualTo(RunPhase.Won));
      Assert.That(run.State.End, Is.EqualTo(RunEnd.DebtCleared));
      Assert.That(run.State.DebtPaid, Is.EqualTo(8000));
      Assert.That(run.State.EndAmount, Is.EqualTo(9400 - 8000));
      Assert.That(run.Player.Wallet.Dirty, Is.EqualTo(0), "dirty is spent first");
      Assert.That(seen.Count(s => s == LegacyText.TessGarage), Is.EqualTo(1));
      Assert.That(seen.Count(s => s == LegacyText.VinceDueTonight), Is.EqualTo(4)); // mornings of days 2, 4, 6, 7
      Assert.That(seen.Count(s => s == LegacyText.VinceNext), Is.EqualTo(2)); // days 3, 5
    }

    [Test]
    public void OrdersTextTheirCustomerAndTakeTheCompass()
    {
      var run = NewRun(out var q);
      Drain(q);
      run.NotifyPacked();
      for (int i = 0; i < 100 && run.Orders.Open.Count == 0; i++) run.Tick(Dt, q);
      Assert.That(run.Orders.Open.Count, Is.EqualTo(1));
      Order o = run.Orders.Open[0];
      var ev = Drain(q);
      Assert.That(ev.Select(e => e.Kind), Is.EqualTo(new[] { SimEventKind.OrderAdded, SimEventKind.Text }));
      Assert.That(ev[1].From, Is.EqualTo(o.CustomerId));
      var m = run.Inbox.Find(ev[1].Value);
      Assert.That(m.TextId, Is.EqualTo(LegacyText.CustOrder));
      Assert.That(m.TryGet("count", out long packs) && packs == o.Packs);
      Assert.That(m.TryGet("mix", out long min) && min == o.MinMix);
      Assert.That(m.TryGet("place", out string drop) && drop == o.DropId);
      Assert.That(m.TryGet("time", out long time) && time == o.DueAt % 86400 / 60);
      Assert.That(run.State.ActiveJob, Is.EqualTo(JobKind.Order));
      Assert.That(run.State.ActiveOrderId, Is.EqualTo(o.Id));

      var table = LocTable.Parse(LocTestPaths.ReadEnJson());
      string s = table.Format(m.TextId, Inbox.FillArgs(m, new LocArgs()));
      Assert.That(s, Does.Contain(o.DropId).And.Contain(GameClock.FormatHhMm((int)time)));
    }

    [Test]
    public void MissedOrdersLandInTheInboxAndNeverLeaveAStaleCompassJob([Values(1UL, 2UL, 3UL)] ulong seed)
    {
      var run = NewRun(out var q, seed);
      Drain(q);
      run.NotifyPacked();
      int leaves = 0;
      RunDay(run, q, () =>
      {
        if (run.State.ActiveJob == JobKind.Order) Assert.That(run.Orders.Find(run.State.ActiveOrderId), Is.Not.Null);
        for (int i = 0; i < q.Count; i++) if (q[i].Kind == SimEventKind.Text && q[i].Text == "cust.leave") leaves++;
        q.Clear();
      });
      Assert.That(leaves, Is.GreaterThan(0), "a day of ignored orders misses some");
      Assert.That(run.Inbox.Count, Is.LessThanOrEqualTo(20), "kept to 20");
      Assert.That(Enumerable.Range(0, run.Inbox.Count).Select(i => run.Inbox[i]).Any(x => x.TextId == "cust.leave"
        && run.Orders.Rules.Customers.Contains(x.From)));
    }

    [Test]
    public void DeliverRecordsStatsClearsTheJobAndTessTextsAtRepThree()
    {
      var run = NewRun(out var q);
      Drain(q);
      run.Orders.State.Rep = 2;
      Order o = run.Orders.TrySpawn(run.Clock, null);
      run.State.ActiveJob = JobKind.Order; run.State.ActiveOrderId = o.Id;
      var bag = new Inventory(run.Player.Inventory);
      for (int i = 0; i < o.Packs; i++) Assert.That(bag.TryAdd(new PackItem("street_cut", 6)));
      DealResult r = run.Deliver(o.Id, bag, run.Wallet(), q);
      Assert.That(r.Ok);
      Assert.That(run.State.Stats.Sold, Is.EqualTo(o.Packs));
      Assert.That(run.State.Stats.Earned, Is.EqualTo(r.Pay));
      Assert.That(r.Pay, Is.EqualTo(262L * o.Packs));
      Assert.That(run.State.ActiveJob, Is.EqualTo(JobKind.None));
      Assert.That(run.Inbox[0].TextId, Is.EqualTo(LegacyText.TessDex));
    }

    [Test]
    public void ThirdStrikeEndsTheRun([Values] StrikeCause cause)
    {
      var run = NewRun(out var q);
      Assert.That(run.AddStrike(cause, q), Is.False);
      Assert.That(run.AddStrike(cause, q), Is.False);
      Assert.That(run.AddStrike(cause, q), Is.True);
      Assert.That(run.State.Phase, Is.EqualTo(RunPhase.Over));
      Assert.That(run.State.End, Is.EqualTo(cause == StrikeCause.Raid ? RunEnd.BustedRaid : RunEnd.BustedSearch));
      long t = run.Clock.TotalSeconds;
      run.Tick(Dt, q);
      Assert.That(run.Clock.TotalSeconds, Is.EqualTo(t), "nothing runs after the end");
    }

    [TestCase(10 * 60, 12 * 60)]
    [TestCase(20 * 60 + 45, 21 * 60 + 30)]
    [TestCase(21 * 60 + 45, 21 * 60 + 45)] // today's float went back to 21:30 here
    public void BlackoutSkipsUpToTwoHoursNeverPastNineThirtyNeverBack(int at, int expect)
    {
      var run = NewRun(out var q);
      run.Clock.SkipToAbsolute(GameClock.AbsoluteSeconds(1, at));
      var bag = new Inventory(run.Player.Inventory);
      bag.TryAdd(new PackItem("street_cut", 3)); bag.TryAdd(new PackItem("street_cut", 0));
      long lost = run.Blackout(bag, run.Wallet(), q);
      Assert.That(lost, Is.EqualTo(120)); // 30% of 400 dirty
      Assert.That(run.Player.Wallet.Dirty, Is.EqualTo(280));
      Assert.That(bag.IsEmpty);
      Assert.That(run.State.Stats.Seized, Is.EqualTo(2));
      Assert.That(run.Clock.MinuteOfDay, Is.EqualTo(expect));
      Assert.That(run.Inbox[0].TextId, Is.EqualTo(LegacyText.TessBlackout));
      Assert.That(run.Inbox[0].TryGet("amount", out long a) && a == 120);
    }

    [Test]
    public void InboxKeepsTwentyNewestFirst()
    {
      var st = new StoryState();
      var inbox = new Inbox(st, 20);
      var q = new EventQueue();
      for (int i = 0; i < 25; i++) inbox.Send("tess", "t" + i, null, q);
      Assert.That(inbox.Count, Is.EqualTo(20));
      Assert.That(inbox[0].TextId, Is.EqualTo("t24"));
      Assert.That(inbox[19].TextId, Is.EqualTo("t5"));
      Assert.That(inbox.Unread, Is.EqualTo(25));
      Assert.That(q.Count, Is.EqualTo(25));
      inbox.MarkRead();
      Assert.That(inbox.Unread, Is.EqualTo(0));
    }

    [Test]
    public void IdsMarkedAsExistingAreInEnJson()
    {
      var table = LocTable.Parse(LocTestPaths.ReadEnJson());
      foreach (var id in new[] { LegacyText.CustOrder, LegacyText.JobOrder, LegacyText.JobOrderSub, "cust.leave", "name.vince", "name.tess" })
        Assert.That(table.Has(id), id);
    }
  }
}
