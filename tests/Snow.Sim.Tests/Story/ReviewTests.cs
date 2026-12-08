// QA review of W2-08 (Sim/Story: LegacyRun, DayFlow, JobBoard, Inbox). Story type: Logic. Gate: BLOCKING.
// Adversarial checks only; the builder's own cases are in LegacyRunTests.cs and JobBoardTests.cs.
// Tests marked [Ignore("W2-08 finding ...")] fail against commit 0b27a68; remove the Ignore once fixed.
using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Snow.Sim.Story;
using Snow.Sim.Text;

namespace Snow.Sim.Tests.Story
{
  public class ReviewTests
  {
    const double Dt = 0.05; // 20 Hz
    const int EightAm = 8 * 60, TenPm = 22 * 60;
    const string P = "street_cut";

    static LegacyRun NewRun(out EventQueue q, ulong seed = 1) => LegacyRunTests.NewRun(out q, seed);
    static List<SimEvent> Drain(EventQueue q) { var l = new List<SimEvent>(); q.Drain(l); return l; }
    static Inventory Bag(LegacyRun run) => new Inventory(run.Player.Inventory);
    static long SecPerTick(LegacyRun run) => (GameClock.SecondsPerDay + run.Clock.TicksPerDay - 1) / run.Clock.TicksPerDay;

    static void SkipTo(LegacyRun run, int day, int minute, int second = 0) =>
      Assert.That(run.Clock.SkipToAbsolute(GameClock.AbsoluteSeconds(day, minute) + second), Is.True, "test setup: clock forward only");

    /// <summary>Ticks until the day ends; checks the 08:00-22:00 window every tick.</summary>
    static int RunDay(LegacyRun run, EventQueue q, Action perTick = null)
    {
      int day = run.Clock.Day;
      for (int n = 1; n < 100_000; n++)
      {
        long before = run.Clock.TotalSeconds;
        bool ended = run.Tick(Dt, q);
        Assert.That(run.Clock.TotalSeconds, Is.GreaterThanOrEqualTo(before), "clock went back");
        Assert.That(run.Clock.Day, Is.EqualTo(day), "a day never rolls over by ticking");
        if (!ended && run.Playing) Assert.That(run.Clock.SecondOfDay, Is.LessThan(TenPm * 60).And.GreaterThanOrEqualTo(EightAm * 60));
        perTick?.Invoke();
        if (q.Count > 2000) q.Clear();
        if (ended)
        {
          Assert.That(run.Clock.SecondOfDay, Is.GreaterThanOrEqualTo(TenPm * 60).And.LessThan(TenPm * 60 + SecPerTick(run)), "day ends on the first tick at/after 22:00");
          return n;
        }
        if (!run.Playing) return n;
      }
      Assert.Fail("day never ended");
      return 0;
    }

    // ---- scripted 7-day play -------------------------------------------------------------------

    sealed class Trace
    {
      public readonly List<string> Lines = new List<string>();
      public readonly List<(int day, int minute, string from, string id, InboxMessage m)> Texts = new List<(int, int, string, string, InboxMessage)>();
      public int Delivered, Leaves, TicksPerDayMin = int.MaxValue, TicksPerDayMax;
      public long AllocBytes;
      public LegacyRun Run;
    }

    /// <summary>
    /// Full run with scripted play: every open order is delivered the tick it appears (packs mix 6 put in the
    /// bag), the job list and compass are rebuilt every tick like the HUD does, Summary → Enter at once.
    /// <paramref name="deliverUntilDay"/> stops deliveries after that day (to lose on debt).
    /// </summary>
    static Trace Play(ulong seed, int deliverUntilDay = 99, Action<LegacyRun, EventQueue> eachTick = null)
    {
      var t = new Trace();
      var run = NewRun(out var q, seed);
      t.Run = run;
      Record(t, run, q);
      run.NotifyPacked();
      var ids = new List<int>();
      var args = new LocArgs(8);
      var x = new JobInputs { NearestVendId = "v2" };
      // Warm the job pool with the largest list (8 rows) so per-frame builds never grow it.
      {
        var warm = new JobInputs { RaidStashId = "motel", RaidAtMinute = 900, DealerHired = true, NearestVendId = "v2" };
        var tmpGame = NewRun(out _, seed);
        tmpGame.Orders.State.Rep = 3;
        for (int i = 0; i < 3; i++) tmpGame.Orders.TrySpawn(tmpGame.Clock, null);
        Bag(tmpGame).TryAddCans(P, 12);
        for (int i = 0; i < 50; i++) { foreach (var j in tmpGame.Jobs(warm)) j.FillArgs(args); tmpGame.ActiveTarget(); }
        for (int i = 0; i < 50; i++) { foreach (var j in run.Jobs(x)) j.FillArgs(args); run.ActiveTarget(); }
        for (int i = 0; i < 50; i++) { foreach (var j in run.Jobs(warm)) j.FillArgs(args); }
        run.State.ActiveJob = JobKind.None;
      }

      for (int day = 1; day <= 7; day++)
      {
        Assert.That(run.Clock.Day, Is.EqualTo(day));
        Assert.That(run.Clock.SecondOfDay, Is.EqualTo(EightAm * 60), "every day starts at exactly 08:00");
        int ticks = RunDay(run, q, () =>
        {
          eachTick?.Invoke(run, q);
          if (run.Playing && day <= deliverUntilDay)
          {
            ids.Clear();
            foreach (var o in run.Orders.Open) ids.Add(o.Id);
            foreach (int id in ids)
            {
              var bag = Bag(run);
              bag.Clear(out _, out _);
              var o = run.Orders.Find(id);
              for (int i = 0; i < o.Packs; i++) Assert.That(bag.TryAdd(new PackItem(P, 6)));
              var r = run.Deliver(id, bag, run.Wallet(), q);
              Assert.That(r.Ok, "scripted delivery");
              t.Delivered++;
            }
          }
          // HUD: phone list + compass every frame; measure that path only.
          long before = GC.GetAllocatedBytesForCurrentThread();
          var jobs = run.Jobs(x);
          for (int i = 0; i < jobs.Count; i++) jobs[i].FillArgs(args);
          var target = run.ActiveTarget();
          t.AllocBytes += day >= 2 ? GC.GetAllocatedBytesForCurrentThread() - before : 0;

          if (run.Playing)
          {
            CheckJobs(run, jobs, target);
            if (run.State.ActiveJob == JobKind.Order) Assert.That(run.Orders.Find(run.State.ActiveOrderId), Is.Not.Null, "stale compass order");
          }
          Record(t, run, q);
        });
        t.TicksPerDayMin = Math.Min(t.TicksPerDayMin, ticks);
        t.TicksPerDayMax = Math.Max(t.TicksPerDayMax, ticks);
        Record(t, run, q);
        if (run.State.Phase != RunPhase.Summary) break;
        Assert.That(run.State.SummaryDay, Is.EqualTo(day));
        Assert.That(run.ContinueToNextDay(q), Is.True);
        Record(t, run, q);
      }
      t.Lines.Add($"END {run.State.Phase} {run.State.End} {run.State.EndAmount} {run.State.DebtPaid} {run.Player.Wallet.Dirty} {run.Player.Wallet.Clean} rep={run.Orders.Rep}");
      return t;
    }

    static readonly JobKind[] Canon = { JobKind.Raid, JobKind.Order, JobKind.Buy, JobKind.Pack, JobKind.VisitDex, JobKind.HireDex, JobKind.Launder, JobKind.Debt };

    static void CheckJobs(LegacyRun run, IReadOnlyList<Job> jobs, Job target)
    {
      int last = -1;
      foreach (var j in jobs)
      {
        int k = Array.IndexOf(Canon, j.Kind);
        Assert.That(k, Is.GreaterThanOrEqualTo(last), "today's list order");
        last = k;
      }
      Assert.That(jobs.Count(j => j.Kind == JobKind.Order), Is.EqualTo(run.Orders.Open.Count), "one row per open order");
      var debt = jobs.Last();
      Assert.That(debt.Kind, Is.EqualTo(JobKind.Debt), "days 1-7 always owe something");
      Assert.That(debt.HasTarget, Is.False);
      run.Rules.NextDebt(run.Clock.Day, out int nd, out long amt);
      Assert.That(debt.Day, Is.EqualTo(nd));
      Assert.That(debt.Amount, Is.EqualTo(amt));
      Assert.That(debt.TitleId, Is.EqualTo(nd == run.Clock.Day ? LegacyText.JobDebtToday : LegacyText.JobDebtLater));
      Assert.That(debt.Cash, Is.EqualTo(run.Player.Wallet.Dirty + run.Player.Wallet.Clean));
      Assert.That(jobs.Any(j => j.Kind == JobKind.Launder), Is.EqualTo(run.Player.Wallet.Dirty > 250));
      Assert.That(jobs.Any(j => j.Kind == JobKind.HireDex), Is.EqualTo(run.Orders.Rep >= 3));
      if (target != null) Assert.That(target.HasTarget);
      else Assert.That(jobs.All(j => !j.HasTarget));
    }

    static void Record(Trace t, LegacyRun run, EventQueue q)
    {
      for (int i = 0; i < q.Count; i++)
      {
        var e = q[i];
        string extra = "";
        if (e.Kind == SimEventKind.Text)
        {
          if (e.Text == "cust.leave") t.Leaves++;
          var m = e.Value > 0 ? run.Inbox.Find(e.Value) : null;
          if (m != null)
          {
            extra = string.Join(",", m.Args.Select(a => a.Name + "=" + (a.IsText ? a.Str : a.Num.ToString())));
            t.Texts.Add((m.Day, m.Minute, m.From, m.TextId, m));
          }
          else t.Texts.Add((run.Clock.Day, run.Clock.MinuteOfDay, e.From, e.Text, null));
        }
        t.Lines.Add($"{run.Clock.TotalSeconds}|{e.Kind}|{e.From}|{e.Text}|{e.Cue}|{e.Value}|{extra}");
      }
      q.Clear();
    }

    [Test]
    public void ScriptedSevenDayRunWinsWithTodaysTextsAtTodaysMoments([Values(1UL, 7UL, 42UL)] ulong seed)
    {
      var t = Play(seed);
      var run = t.Run;
      Assert.That(run.State.Phase, Is.EqualTo(RunPhase.Won), string.Join("\n", t.Lines.Skip(Math.Max(0, t.Lines.Count - 5))));
      Assert.That(run.State.End, Is.EqualTo(RunEnd.DebtCleared));
      Assert.That(run.EndTextId, Is.EqualTo(LegacyText.EndWon));
      Assert.That(run.State.DebtPaid, Is.EqualTo(8000));
      Assert.That(run.State.EndAmount, Is.EqualTo(run.Player.Wallet.Dirty + run.Player.Wallet.Clean), "score = cash after the last payment");
      Assert.That(run.Clock.Day, Is.EqualTo(7));
      Assert.That(t.Delivered, Is.GreaterThan(20));
      Assert.That(t.Leaves, Is.EqualTo(0), "every order delivered on sight: none missed");
      Assert.That(t.Lines.Last(l => l.Contains("|Sound|")), Does.Contain("|win|"));

      // Each day window is daySeconds of 20 Hz ticks (180 s ± a tick).
      Assert.That(t.TicksPerDayMin * Dt, Is.EqualTo(180).Within(0.2));
      Assert.That(t.TicksPerDayMax * Dt, Is.EqualTo(180).Within(0.2));

      // Story texts: exactly today's set, at today's moments, with today's args.
      var story = t.Texts.Where(x => x.from == "vince" || x.from == "tess").Select(x => (x.day, x.minute, x.id)).ToList();
      int dexAt = story.FindIndex(s => s.id == LegacyText.TessDex);
      Assert.That(dexAt, Is.GreaterThanOrEqualTo(0), "Tess points at Dex when rep reaches 3");
      var dex = story[dexAt];
      story.RemoveAt(dexAt);
      var expected = new List<(int, int, string)>
      {
        (1, EightAm, LegacyText.VinceInherit), (1, EightAm, LegacyText.TessIntro),
        (2, EightAm, LegacyText.VinceDueTonight),
        (3, EightAm, LegacyText.VinceNext), (3, EightAm, LegacyText.TessGarage),
        (4, EightAm, LegacyText.VinceDueTonight),
        (5, EightAm, LegacyText.VinceNext),
        (6, EightAm, LegacyText.VinceDueTonight),
        (7, EightAm, LegacyText.VinceDueTonight),
      };
      Assert.That(story, Is.EqualTo(expected));
      Assert.That(t.Texts.Count(x => x.id == LegacyText.TessDex), Is.EqualTo(1), "rep only climbs here, so once");
      // Today: Tess texts on the delivery that makes rep 3, i.e. the third delivery.
      var orderTexts = t.Texts.Where(x => x.id == LegacyText.CustOrder).ToList();
      Assert.That(orderTexts.Count, Is.EqualTo(t.Delivered), "one order text per order");
      Assert.That((dex.day, dex.minute), Is.EqualTo((orderTexts[2].day, orderTexts[2].minute)), "Dex text on the third delivery, same tick as that order");

      long Arg(string id, int day, string name) { t.Texts.First(x => x.id == id && x.day == day).m.TryGet(name, out long v); return v; }
      Assert.That(Arg(LegacyText.VinceDueTonight, 2, "amount"), Is.EqualTo(500));
      Assert.That(Arg(LegacyText.VinceNext, 3, "amount"), Is.EqualTo(1500));
      Assert.That(Arg(LegacyText.VinceNext, 3, "day"), Is.EqualTo(4));
      Assert.That(Arg(LegacyText.VinceDueTonight, 4, "amount"), Is.EqualTo(1500));
      Assert.That(Arg(LegacyText.VinceNext, 5, "amount"), Is.EqualTo(2500));
      Assert.That(Arg(LegacyText.VinceNext, 5, "day"), Is.EqualTo(6));
      Assert.That(Arg(LegacyText.VinceDueTonight, 6, "amount"), Is.EqualTo(2500));
      Assert.That(Arg(LegacyText.VinceDueTonight, 7, "amount"), Is.EqualTo(3500));
      // Today's morning order: Vince first, then Tess (newest first on the phone).
      int v3 = t.Texts.FindIndex(x => x.day == 3 && x.id == LegacyText.VinceNext), g3 = t.Texts.FindIndex(x => x.id == LegacyText.TessGarage);
      Assert.That(v3, Is.LessThan(g3));

      Assert.That(run.Inbox.Count, Is.EqualTo(20));
      Assert.That(run.State.Unread, Is.EqualTo(t.Texts.Count), "every text buzzes (nobody opened the phone)");
      for (int i = 1; i < run.Inbox.Count; i++) Assert.That(run.Inbox[i].Id, Is.LessThan(run.Inbox[i - 1].Id), "newest first");
    }

    [Test]
    public void SameSeedSameRunDifferentSeedDifferentRun()
    {
      var a = Play(11);
      var b = Play(11);
      Assert.That(a.Lines.Count, Is.GreaterThan(100));
      Assert.That(b.Lines, Is.EqualTo(a.Lines), "every event, text arg and tick time identical");
      var c = Play(12);
      Assert.That(c.Lines, Is.Not.EqualTo(a.Lines));
    }

    [Test]
    public void JobsAndCompassAllocateNothingAcrossSixPlayedDays()
    {
      var t = Play(3);
      Assert.That(t.Run.State.Phase, Is.EqualTo(RunPhase.Won));
      Assert.That(t.AllocBytes, Is.EqualTo(0), "Jobs() + FillArgs + ActiveTarget, every tick of days 2-7");
    }

    // ---- end conditions ------------------------------------------------------------------------

    [Test]
    public void StopDealingAfterDayTwoAndVinceCollectsShortOnDayFour()
    {
      var t = Play(5, deliverUntilDay: 0, eachTick: (run, q) =>
      {
        // Exactly enough on day 2 (300 dirty + 200 clean), one short on day 4.
        if (run.Clock.Day == 2 && run.Player.Wallet.Clean == 0 && run.State.DebtPaid == 0) { run.Player.Wallet.Dirty = 300; run.Player.Wallet.Clean = 200; }
        if (run.Clock.Day == 4 && run.Player.Wallet.Clean == 0) { run.Player.Wallet.Dirty = 1000; run.Player.Wallet.Clean = 499; }
      });
      var run = t.Run;
      Assert.That(run.State.DebtPaid, Is.EqualTo(500));
      Assert.That(run.State.Phase, Is.EqualTo(RunPhase.Over));
      Assert.That(run.State.End, Is.EqualTo(RunEnd.DebtShort));
      Assert.That(run.State.EndAmount, Is.EqualTo(1));
      Assert.That(run.Clock.Day, Is.EqualTo(4));
      Assert.That(run.Player.Wallet.Dirty + run.Player.Wallet.Clean, Is.EqualTo(1499), "nothing taken when short");
      Assert.That(run.State.SummaryDay, Is.EqualTo(4));
      Assert.That(run.State.SummaryDue, Is.EqualTo(1500));
      Assert.That(t.Lines.Last(l => l.Contains("|Sound|")), Does.Contain("|bad|"));
    }

    [Test]
    public void ShortOnTheLastDayIsALossNotAWin()
    {
      var t = Play(5, deliverUntilDay: 0, eachTick: (run, q) =>
      {
        long due = run.Rules.DebtOn(run.Clock.Day);
        long want = run.Clock.Day == 7 ? due - 1 : due;
        if (due > 0 && run.Player.Wallet.Dirty + run.Player.Wallet.Clean != want) { run.Player.Wallet.Dirty = want; run.Player.Wallet.Clean = 0; }
      });
      Assert.That(t.Run.State.Phase, Is.EqualTo(RunPhase.Over));
      Assert.That(t.Run.State.End, Is.EqualTo(RunEnd.DebtShort));
      Assert.That(t.Run.State.EndAmount, Is.EqualTo(1));
      Assert.That(t.Run.State.DebtPaid, Is.EqualTo(500 + 1500 + 2500));
    }

    [TestCase(StrikeCause.Search, StrikeCause.Search, StrikeCause.Search, RunEnd.BustedSearch)]
    [TestCase(StrikeCause.Search, StrikeCause.Search, StrikeCause.Raid, RunEnd.BustedRaid)]
    [TestCase(StrikeCause.Raid, StrikeCause.Raid, StrikeCause.Search, RunEnd.BustedSearch)]
    public void StrikesCarryAcrossNightsAndTheLastOneNamesTheEnd(StrikeCause a, StrikeCause b, StrikeCause c, RunEnd end)
    {
      var causes = new[] { a, b, c };
      int n = 0;
      var t = Play(9, eachTick: (run, q) =>
      {
        // One strike at noon on days 1, 3 and 5 (today's strikes never reset).
        if (run.Playing && run.Clock.MinuteOfDay >= 12 * 60 && n < 3 && run.Clock.Day == 1 + 2 * n)
        {
          bool over = run.AddStrike(causes[n], q);
          n++;
          Assert.That(over, Is.EqualTo(n == 3));
          Assert.That(run.State.Strikes, Is.EqualTo(n));
        }
      });
      var r = t.Run;
      Assert.That(r.State.Phase, Is.EqualTo(RunPhase.Over));
      Assert.That(r.State.End, Is.EqualTo(end));
      Assert.That(r.Clock.Day, Is.EqualTo(5));
      Assert.That(r.Clock.MinuteOfDay, Is.InRange(12 * 60, 12 * 60 + 1), "the run stops on the strike, mid-day");
      long now = r.Clock.TotalSeconds;
      var q2 = new EventQueue();
      Assert.That(r.Tick(Dt, q2), Is.False);
      r.EndDay(q2);
      Assert.That(r.ContinueToNextDay(q2), Is.False);
      Assert.That(r.Clock.TotalSeconds, Is.EqualTo(now));
      Assert.That(r.State.End, Is.EqualTo(end), "nothing overwrites the end");
      Assert.That(r.State.DebtPaid, Is.EqualTo(500 + 1500), "day 6 payment never taken");
      Assert.That(r.AddStrike(StrikeCause.Raid, q2), Is.True);
      Assert.That(r.State.End, Is.EqualTo(end));
      Assert.That(r.State.Strikes, Is.EqualTo(3));
    }

    [Test]
    public void AStrikeAfterTheWinChangesNothing()
    {
      var t = Play(2);
      Assert.That(t.Run.State.Phase, Is.EqualTo(RunPhase.Won));
      Assert.That(t.Run.AddStrike(StrikeCause.Search, new EventQueue()), Is.True);
      Assert.That(t.Run.State.Phase, Is.EqualTo(RunPhase.Won));
      Assert.That(t.Run.State.End, Is.EqualTo(RunEnd.DebtCleared));
    }

    // ---- blackout ------------------------------------------------------------------------------

    [Test]
    public void BlackoutAt2159SkipsNothingAndTheDayStillEndsAt2200AndPays()
    {
      var run = NewRun(out var q);
      run.ContinueToNextDay(q); // not in Summary: no-op
      RunDay(run, q); run.ContinueToNextDay(q); Drain(q);
      SkipTo(run, 2, 21 * 60 + 59);
      run.Player.Wallet.Dirty = 1000;
      long t0 = run.Clock.TotalSeconds;
      long lost = run.Blackout(Bag(run), run.Wallet(), q);
      Assert.That(lost, Is.EqualTo(300));
      Assert.That(run.Clock.TotalSeconds, Is.EqualTo(t0), "21:59 is past 21:30: no skip, and never back to 21:30");
      Assert.That(run.Inbox[0].TextId, Is.EqualTo(LegacyText.TessBlackout));
      Assert.That(run.Inbox[0].Minute, Is.EqualTo(21 * 60 + 59));
      Assert.That(run.Playing);
      int ticks = RunDay(run, q);
      Assert.That(ticks, Is.LessThanOrEqualTo(60 / (int)SecPerTick(run) + 2));
      Assert.That(run.State.Phase, Is.EqualTo(RunPhase.Summary));
      Assert.That(run.Player.Wallet.Dirty, Is.EqualTo(200), "700 left after the blackout, 500 paid");
      Assert.That(run.State.SummaryDay, Is.EqualTo(2));
    }

    [TestCase(20 * 60, 0, 21 * 60 + 30)]
    [TestCase(21 * 60 + 29, 30, 21 * 60 + 30)]
    [TestCase(21 * 60 + 30, 0, 21 * 60 + 30)]
    [TestCase(21 * 60 + 59, 59, 21 * 60 + 59)]
    [TestCase(EightAm, 0, 10 * 60)]
    public void BlackoutNeverReachesTheEndOfDayOrGoesBack(int minute, int second, int expectMinute)
    {
      var run = NewRun(out var q);
      SkipTo(run, 1, minute, second);
      long t0 = run.Clock.TotalSeconds;
      run.Blackout(Bag(run), run.Wallet(), q);
      Assert.That(run.Clock.TotalSeconds, Is.GreaterThanOrEqualTo(t0));
      Assert.That(run.Clock.MinuteOfDay, Is.EqualTo(expectMinute));
      Assert.That(run.Clock.Day, Is.EqualTo(1));
      Assert.That(run.Day.IsDayOver(run.Clock), Is.False);
      Assert.That(run.Playing);
    }

    [Test]
    [Ignore("W2-08 finding F2: Blackout runs outside Playing (takes cash and texts on the summary / end screen)")]
    public void BlackoutOffThePlayScreenDoesNothing()
    {
      var run = NewRun(out var q);
      RunDay(run, q); Drain(q);
      Assert.That(run.State.Phase, Is.EqualTo(RunPhase.Summary));
      int inbox = run.Inbox.Count;
      long lost = run.Blackout(Bag(run), run.Wallet(), q);
      Assert.That(lost, Is.EqualTo(0));
      Assert.That(run.Player.Wallet.Dirty, Is.EqualTo(400));
      Assert.That(run.Inbox.Count, Is.EqualTo(inbox));
    }

    // ---- deliveries at the day boundary --------------------------------------------------------

    static Order OrderDueAtTen(LegacyRun run, EventQueue q)
    {
      run.NotifyPacked();
      SkipTo(run, 1, 20 * 60);
      Order o = run.Orders.TrySpawn(run.Clock, q);
      Assert.That(o.DueAt, Is.EqualTo(GameClock.AbsoluteSeconds(1, TenPm)), "capped at 22:00");
      run.Orders.State.NextOrderSec = 1e9; // no more spawns
      return o;
    }

    [Test]
    public void DeliverOnTheLastTickBefore2200CountsInThatDaysSummary()
    {
      var run = NewRun(out var q);
      Order o = OrderDueAtTen(run, q);
      SkipTo(run, 1, 21 * 60 + 59, 59);
      var bag = Bag(run);
      for (int i = 0; i < o.Packs; i++) bag.TryAdd(new PackItem(P, 6));
      var r = run.Deliver(o.Id, bag, run.Wallet(), q);
      Assert.That(r.Outcome, Is.EqualTo(DealOutcome.Delivered));
      Assert.That(run.Tick(Dt, q), Is.True, "next tick crosses 22:00");
      Assert.That(run.State.SummaryStats.Sold, Is.EqualTo(o.Packs));
      Assert.That(run.State.SummaryStats.Earned, Is.EqualTo(r.Pay));
    }

    [Test]
    [Ignore("W2-08 finding F1: Deliver works after 22:00 (Summary/Over); today the drop can't be used once the day ends")]
    public void DeliverAt2200AfterTheDayEndedIsRefused()
    {
      var run = NewRun(out var q);
      Order o = OrderDueAtTen(run, q);
      RunDay(run, q);
      Assert.That(run.State.Phase, Is.EqualTo(RunPhase.Summary));
      Assert.That(run.Orders.Find(o.Id), Is.Not.Null, "still listed until the morning (OJ-01 grace)");
      var bag = Bag(run);
      for (int i = 0; i < o.Packs; i++) bag.TryAdd(new PackItem(P, 6));
      int rep = run.Orders.Rep;
      var r = run.Deliver(o.Id, bag, run.Wallet(), q);
      Assert.That(r.Ok, Is.False, "no deals on the summary screen");
      Assert.That(run.Player.Wallet.Dirty, Is.EqualTo(400));
      Assert.That(run.Orders.Rep, Is.EqualTo(rep));
      Assert.That(Bag(run).PackCount, Is.EqualTo(o.Packs));
    }

    // ---- day rollover --------------------------------------------------------------------------

    [Test]
    public void RolloverIsForwardToExactly0800AndExpiresLeftoverOrdersOnce()
    {
      var run = NewRun(out var q);
      Order o = OrderDueAtTen(run, q);
      Drain(q);
      RunDay(run, q);
      run.State.Stats.Sold = 5;
      long before = run.Clock.TotalSeconds;
      Assert.That(run.ContinueToNextDay(q), Is.True);
      Assert.That(run.Clock.TotalSeconds, Is.EqualTo(GameClock.AbsoluteSeconds(2, EightAm)));
      Assert.That(run.Clock.TotalSeconds, Is.GreaterThan(before));
      Assert.That(run.State.Stats.Sold, Is.EqualTo(0));
      Assert.That(run.State.SummaryStats.Sold, Is.EqualTo(0), "summary snapshot taken at 22:00, not touched by the morning");
      Assert.That(run.Orders.Find(o.Id), Is.Null, "yesterday's order gone by morning");
      var ev = Drain(q);
      Assert.That(ev.Count(e => e.Kind == SimEventKind.OrderClosed && e.Value == o.Id && e.Cue == OrderBoard.CueMissed), Is.EqualTo(1));
      Assert.That(ev.Count(e => e.Kind == SimEventKind.Text && e.Text == "cust.leave"), Is.EqualTo(1));
      Assert.That(run.State.ActiveJob, Is.Not.EqualTo(JobKind.Order));
      Assert.That(ev.Last(e => e.Kind == SimEventKind.Text).Text, Is.EqualTo(LegacyText.VinceDueTonight), "leave text, then Vince");
      Assert.That(run.ContinueToNextDay(q), Is.False, "Enter twice does not skip a day");
      Assert.That(run.Clock.Day, Is.EqualTo(2));
    }

    [Test]
    public void NoOrderTicksAfterTheDayEnds()
    {
      var run = NewRun(out var q);
      run.NotifyPacked();
      RunDay(run, q); Drain(q);
      var open = run.Orders.Open.Select(o => o.Id).ToList();
      double next = run.Orders.State.NextOrderSec;
      for (int i = 0; i < 1000; i++) Assert.That(run.Tick(Dt, q), Is.False);
      Assert.That(q.Count, Is.EqualTo(0));
      Assert.That(run.Orders.Open.Select(o => o.Id), Is.EqualTo(open));
      Assert.That(run.Orders.State.NextOrderSec, Is.EqualTo(next));
    }

    // ---- jobs vs today -------------------------------------------------------------------------

    [Test]
    [Ignore("W2-08 finding F3: today's hire and visit rows share id \"dex\", so a picked Dex job stays picked after hiring; the port drops it")]
    public void PickedDexJobStaysPickedAfterHiring()
    {
      var run = NewRun(out _);
      run.Orders.State.Rep = 3;
      var x = new JobInputs { NearestVendId = "v1" };
      var jobs = run.Jobs(x);
      Assert.That(run.Board.Select(run.State, run.Board.IndexOf(JobKind.HireDex, 0)), Is.True);
      x.DealerHired = true;
      run.Jobs(x);
      Assert.That(run.ActiveTarget().Kind, Is.EqualTo(JobKind.VisitDex));
    }

    [Test]
    public void BuyAndPackRowsFollowBagAndBenchLikeToday()
    {
      var run = NewRun(out _);
      var bag = Bag(run);
      bag.TryAdd(new PackItem(P, 0)); // a plain soda pack: not empty, so no Buy; no cans, so no Pack
      var kinds = run.Jobs(default).Select(j => j.Kind).ToList();
      Assert.That(kinds, Does.Not.Contain(JobKind.Buy).And.Not.Contain(JobKind.Pack));
      bag.Clear(out _, out _);
      var motel = run.Game.World.FindStash(StashState.MotelId);
      motel.Packs.Add(new PackStack { ProductId = P, Mix = 3, Count = 1 });
      kinds = run.Jobs(default).Select(j => j.Kind).ToList();
      Assert.That(kinds, Does.Not.Contain(JobKind.Buy), "packs on the bench: today shows no Buy");
      motel.Packs.Clear();
      // Garage owned but hotter: bench is the motel; cans in the garage do not raise Pack (today reads only the bench).
      var garage = run.Game.World.FindStash(StashState.GarageId);
      garage.Owned = true; garage.Heat = 50; motel.Heat = 10;
      garage.LooseCans.Add(new CanStack { ProductId = P, Count = 6 });
      kinds = run.Jobs(default).Select(j => j.Kind).ToList();
      Assert.That(kinds, Does.Contain(JobKind.Buy).And.Not.Contain(JobKind.Pack));
      // Equal heat: today picks the motel (strict <).
      garage.Heat = 10;
      Assert.That(run.Jobs(default).Any(j => j.Kind == JobKind.Pack), Is.False);
    }

    [TestCase(250, false)]
    [TestCase(251, true)]
    public void LaunderRowOnlyAbove250Dirty(long dirty, bool shown)
    {
      var run = NewRun(out _);
      run.Player.Wallet.Dirty = dirty;
      Assert.That(run.Jobs(default).Any(j => j.Kind == JobKind.Launder), Is.EqualTo(shown));
    }
  }
}
