using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Snow.Sim.Events;
using Snow.Sim.Tests.Core;

namespace Snow.Sim.Tests.Events
{
  // M1-22: street event director (GAME_PLAN 11.1). The pacing gate lives in PacingHarness below.
  public class EventDirectorTests
  {
    internal static EventCatalog RealCatalog()
    {
      string text = TuningTests.ReadData("events");
      Assert.That(text, Is.Not.Null, "events.json missing");
      Assert.That(JsonReader.TryParse(text, out JsonNode root, out string err), Is.True, err);
      var cat = EventCatalog.FromJson(root);
      Assert.That(cat.Errors, Is.Empty, string.Join("; ", cat.Errors));
      return cat;
    }

    static StreetContext Ctx(double t, int day = 2) => new StreetContext
    {
      PlaySec = t, Day = day, FreeCops = 3, HoldingPack = true, Carrying = true,
      PatrolNearFood = true, MachineDistM = 5, BeachDistM = 10,
    };

    // ---- data ---------------------------------------------------------------------------------------

    [Test]
    public void RealDataLoadsFiveM1Events()
    {
      var cat = RealCatalog();
      var m1 = cat.Events.Where(e => e.Enabled && e.Milestone <= 1).Select(e => e.Id).ToArray();
      Assert.That(m1, Is.EquivalentTo(new[]
      {
        StreetEventIds.HotTip, StreetEventIds.LunchBreak, StreetEventIds.Jackpot, StreetEventIds.Checkpoint, StreetEventIds.GullHeist,
      }));
      Assert.That(cat.Director.ForceAfterQuietSec, Is.EqualTo(120));
      Assert.That(cat.Director.RollAfterQuietSec, Is.EqualTo(75));
      Assert.That(cat.Director.NoRepeatSec, Is.EqualTo(480));
      foreach (var e in cat.Events.Where(e => e.Enabled))
        Assert.That(e.DurationSec, Is.InRange(1, cat.Director.ForceAfterQuietSec), e.Id + ": a live event longer than the quiet limit leaves a gap");
    }

    [Test]
    public void EveryTextKeyInEventsJsonExistsInEnJson()
    {
      var cat = RealCatalog();
      Assert.That(JsonReader.TryParse(TuningTests.ReadData("strings/en"), out JsonNode en, out string err), Is.True, err);
      var missing = new List<string>();
      foreach (var e in cat.Events)
      {
        var keys = new List<string> { e.NameKey };
        if (e.Enabled) keys.AddRange(new[] { e.TitleKey, e.StartKey, e.EndKey }.Concat(e.BarkKeys).Concat(e.Places));
        foreach (string k in keys)
          if (k == null || !en.Has(k)) missing.Add(e.Id + ": " + (k ?? "(null)"));
      }
      Assert.That(missing, Is.Empty);
    }

    /// <summary>Ids the rules push that the writer has not added yet. Shrinks to empty; never grows.</summary>
    static readonly string[] PendingWriterIds =
    {
      StreetEventText.LunchSpotted, StreetEventText.LunchCoffee, StreetEventText.JackpotTip,
      StreetEventText.JackpotGrab, StreetEventText.CheckpointNod,
    };

    [Test]
    public void RuleTextIdsExistOrArePendingForTheWriter()
    {
      Assert.That(JsonReader.TryParse(TuningTests.ReadData("strings/en"), out JsonNode en, out string err), Is.True, err);
      var ids = typeof(StreetEventText).GetFields().Select(f => (string)f.GetValue(null)).ToArray();
      var missing = ids.Where(id => !en.Has(id)).ToArray();
      Assert.That(missing.Except(PendingWriterIds), Is.Empty, "new missing ids: add them to en.json");
      foreach (string id in PendingWriterIds.Where(en.Has))
        TestContext.WriteLine("writer added " + id + ": remove it from PendingWriterIds");
    }

    // ---- rules --------------------------------------------------------------------------------------

    [Test]
    public void QuietFor120SecondsForcesAnEventAndBeatResets()
    {
      var d = new EventDirector(RealCatalog());
      var s = new EventsState();
      var rng = new SimRandom(7).Events;
      var q = new EventQueue();
      string fired = null;
      double firedAt = -1;
      for (int i = 0; i <= 200 * 20 && fired == null; i++)
      {
        double t = 400 + i * 0.05;
        if (i == 0) d.NoteBeat(s, t);
        fired = d.Tick(s, Ctx(t), rng, q);
        if (fired != null) firedAt = t;
      }
      Assert.That(fired, Is.Not.Null);
      Assert.That(firedAt - 400, Is.LessThanOrEqualTo(120 + 1e-6));
      Assert.That(firedAt - 400, Is.GreaterThanOrEqualTo(75 - 1e-6));
      Assert.That(s.LastBeatAt, Is.EqualTo(firedAt));
    }

    [Test]
    public void NoTenseInFirstFiveMinutesAndNoneDuringPostChaseSilence()
    {
      var cat = RealCatalog();
      for (ulong seed = 1; seed <= 40; seed++)
      {
        var d = new EventDirector(cat);
        var s = new EventsState();
        var rng = new SimRandom(seed).Events;
        var q = new EventQueue();
        double chaseEnd = 700;
        bool ended = false;
        for (int i = 0; i < 1200 * 20; i++)
        {
          double t = i * 0.05;
          var c = Ctx(t);
          if (t >= 640 && t < chaseEnd) c.Stars = 1;
          if (!ended && t >= chaseEnd) { d.OnChaseEnded(s, t); ended = true; }
          string id = d.Tick(s, c, rng, q);
          if (id == null) continue;
          var def = cat.Find(id);
          if (t < 300) Assert.That(def.Has(EventCategory.Tense), Is.False, "tense at " + t);
          if (t >= chaseEnd && t < chaseEnd + 30) Assert.Fail("event " + id + " during post-chase silence at " + t);
          if (t >= chaseEnd + 30 && t < chaseEnd + 60)
            Assert.That((def.Categories & cat.Director.LightCategories) != 0, Is.True, id + " is not light at " + t);
        }
      }
    }

    [Test]
    public void SameEventNeverRepeatsWithinEightMinutesAndOnlyOneIsLive()
    {
      var cat = RealCatalog();
      var d = new EventDirector(cat);
      var s = new EventsState();
      var rng = new SimRandom(99).Events;
      var q = new EventQueue();
      var last = new Dictionary<string, double>();
      for (int i = 0; i < 3600 * 20; i++)
      {
        double t = i * 0.05;
        bool wasLive = s.HasLive;
        string id = d.Tick(s, Ctx(t), rng, q);
        if (id == null) continue;
        Assert.That(wasLive, Is.False, "fired while another event was live");
        if (last.TryGetValue(id, out double prev))
        {
          // rolled picks obey the 8-min window; a forced pick may repeat once its own cooldown passed
          double min = s.LastReason == EventDirector.ReasonForcedRepeat ? cat.Find(id).CooldownSec : 480;
          Assert.That(t - prev, Is.GreaterThanOrEqualTo(min - 1e-6), id + " (" + s.LastReason + ")");
        }
        last[id] = t;
      }
      Assert.That(s.Fired, Is.GreaterThan(10));
    }

    [Test]
    public void LiveEventEndsOnItsOwnAndAChaseInterruptsIt()
    {
      var cat = RealCatalog();
      var d = new EventDirector(cat);
      var s = new EventsState();
      var q = new EventQueue();
      var rng = new SimRandom(3).Events;
      double t = 0;
      while (!s.HasLive && t < 1000) { d.Tick(s, Ctx(t), rng, q); t += 0.05; }
      Assert.That(s.HasLive, Is.True);
      var def = d.Live(s);
      double end = s.LiveEndsAt;
      while (s.HasLive && t < end + 1) { d.Tick(s, Ctx(t), rng, q); t += 0.05; }
      Assert.That(s.HasLive, Is.False);
      Assert.That(t, Is.LessThanOrEqualTo(end + 0.2));
      var drained = new List<SimEvent>();
      q.Drain(drained);
      Assert.That(drained.Any(e => e.Kind == SimEventKind.Note && e.Text == def.EndKey), Is.True);

      // a chase interrupts an event that needs 0 stars
      while (!s.HasLive && t < 3000) { d.Tick(s, Ctx(t), rng, q); t += 0.05; }
      if (d.Live(s).NeedMaxStars == 0)
      {
        var c = Ctx(t); c.Stars = 1;
        d.Tick(s, c, rng, q);
        Assert.That(s.HasLive, Is.False);
      }
    }

    [Test]
    public void NoBarksOrEndNotesWhileBlocked_EndQueuedUntilFree_NoStartsOnABlockedTick()
    {
      var cat = RealCatalog();
      var d = new EventDirector(cat);
      var q = new EventQueue();
      var drained = new List<SimEvent>();

      // a blocked tick at the quiet limit starts nothing
      var s = new EventsState();
      d.NoteBeat(s, 400);
      var c = Ctx(530); c.Blocked = true;
      Assert.That(d.Tick(s, c, new SimRandom(1).Events, q), Is.Null);
      Assert.That(s.HasLive, Is.False);

      // live lunch (has barks): blocked through the bark time and the end -> nothing pushed
      s = new EventsState { Started = true, LastBeatAt = 600, LiveId = StreetEventIds.LunchBreak, LiveStartedAt = 600, LiveEndsAt = 675 };
      q.Clear();
      for (double t = 600; t <= 680; t += 0.05) { c = Ctx(t); c.Blocked = true; d.Tick(s, c, new SimRandom(2).Events, q); }
      Assert.That(s.HasLive, Is.False);
      q.Drain(drained);
      Assert.That(drained.Where(e => e.Kind == SimEventKind.Note || e.Kind == SimEventKind.Sound), Is.Empty);
      Assert.That(s.PendingEndId, Is.EqualTo(StreetEventIds.LunchBreak));
      // first free tick delivers the queued end line once
      d.Tick(s, Ctx(681), new SimRandom(2).Events, q);
      d.Tick(s, Ctx(681.05), new SimRandom(2).Events, q);
      q.Drain(drained = new List<SimEvent>());
      Assert.That(drained.Count(e => e.Kind == SimEventKind.Note && e.Text == cat.Find(StreetEventIds.LunchBreak).EndKey), Is.EqualTo(1));

      // blocked past the bark time, then free: the bark comes once the player is free
      s = new EventsState { Started = true, LastBeatAt = 600, LiveId = StreetEventIds.LunchBreak, LiveStartedAt = 600, LiveEndsAt = 675 };
      for (double t = 600; t <= 650; t += 0.05) { c = Ctx(t); c.Blocked = true; d.Tick(s, c, new SimRandom(2).Events, q); }
      q.Drain(drained = new List<SimEvent>());
      Assert.That(drained, Is.Empty);
      d.Tick(s, Ctx(650.05), new SimRandom(2).Events, q);
      q.Drain(drained);
      Assert.That(drained.Any(e => e.Kind == SimEventKind.Note && cat.Find(StreetEventIds.LunchBreak).BarkKeys.Contains(e.Text)), Is.True);
    }

    [Test]
    public void EventRulesApplyDataNumbers()
    {
      var cat = RealCatalog();
      var d = new EventDirector(cat);
      var q = new EventQueue();

      var s = new EventsState { LiveId = StreetEventIds.LunchBreak, LiveEndsAt = 999 };
      var rng = new SimRandom(5).Events;
      var far = StreetEventRules.LunchSale(d, s, 40, 10, rng, q);
      Assert.That(far.PriceMul, Is.EqualTo(1.0));
      Assert.That(StreetEventRules.CanBuyCoffee(d, s, out long cost, out bool dirty), Is.True);
      Assert.That(cost, Is.EqualTo(8)); Assert.That(dirty, Is.True);
      Assert.That(StreetEventRules.CoffeeBought(d, s, q), Is.EqualTo(30));
      Assert.That(StreetEventRules.CanBuyCoffee(d, s, out _, out _), Is.False, "coffee is once per lunch");
      int lookUps = 0, sales = 0;
      for (int i = 0; i < 2000; i++)
      {
        s = new EventsState { LiveId = StreetEventIds.LunchBreak, LiveEndsAt = 999 };
        var r = StreetEventRules.LunchSale(d, s, 10, 10, rng, q);
        Assert.That(r.PriceMul, Is.EqualTo(1.4).Within(1e-9));
        sales++;
        if (r.Stars > 0) { lookUps++; Assert.That(s.HasLive, Is.False, "looking up ends lunch"); }
      }
      Assert.That(lookUps / (double)sales, Is.EqualTo(0.2).Within(0.03));

      s = new EventsState { LiveId = StreetEventIds.Checkpoint, LiveEndsAt = 999 };
      Assert.That(StreetEventRules.CheckpointPass(d, s, true, q).Search, Is.True);
      var clean = StreetEventRules.CheckpointPass(d, s, false, q);
      Assert.That(clean.Search, Is.False); Assert.That(clean.KnownFadeSec, Is.EqualTo(20));
      Assert.That(StreetEventRules.CheckpointPass(d, s, false, q).KnownFadeSec, Is.EqualTo(0), "nod is once");

      s = new EventsState { LiveId = StreetEventIds.HotTip, LivePlace = "place.arcade", LiveEndsAt = 999 };
      Assert.That(StreetEventRules.HotTipPriceMul(d, s, "place.arcade"), Is.EqualTo(1.5));
      Assert.That(StreetEventRules.HotTipPriceMul(d, s, "place.diner"), Is.EqualTo(1.0));
      Assert.That(StreetEventRules.HotTipBuyers(d, s), Is.EqualTo(2));

      s = new EventsState { LiveId = StreetEventIds.Jackpot, LiveEndsAt = 999 };
      Assert.That(StreetEventRules.JackpotChoice(d, s, false, 10, q), Is.True);
      Assert.That(s.HasLive, Is.False);

      s = new EventsState { LiveId = StreetEventIds.GullHeist, LiveEndsAt = 999 };
      Assert.That(StreetEventRules.GullPacksTaken(d, s), Is.EqualTo(1));
      Assert.That(StreetEventRules.GullRecovered(d, s, 10, q), Is.EqualTo(1));
      Assert.That(s.HasLive, Is.False);
    }

    // ---- determinism --------------------------------------------------------------------------------

    [Test]
    public void SameSeedSameSequenceAndSaveRoundTripContinuesIdentically()
    {
      var cat = RealCatalog();
      var a = PacingHarness.Run(cat, 1234, 1800);
      var b = PacingHarness.Run(cat, 1234, 1800);
      Assert.That(a.Log, Is.EqualTo(b.Log));
      Assert.That(a.Log.Count, Is.GreaterThan(2));
      var c = PacingHarness.Run(cat, 1235, 1800);
      Assert.That(c.Log, Is.Not.EqualTo(a.Log));

      // save at 900 s: copy the director state and the events stream, carry on in both
      var full = PacingHarness.Run(cat, 77, 1800, snapshotAt: 900);
      var resumed = PacingHarness.Resume(cat, 77, 1800, full.Snapshot);
      Assert.That(resumed.Log, Is.EqualTo(full.Log.Skip(full.LogCountAtSnapshot).ToList()));
    }

    // ---- the M1-22 done bar -------------------------------------------------------------------------

    [Test]
    public void NoGapOver120sIn95PercentOfUnblockedMinutes_ManySeeds()
    {
      var cat = RealCatalog();
      long good = 0, total = 0, goodD = 0, totalD = 0, fired = 0, forced = 0, starved = 0;
      double worstRun = 1;
      double maxGap = 0;
      const int Runs = 300;
      for (ulong seed = 1; seed <= Runs; seed++)
      {
        var r = PacingHarness.Run(cat, seed * 7919UL, 1800);
        good += r.GoodMinutes; total += r.Minutes;
        goodD += r.GoodMinutesD; totalD += r.MinutesD;
        fired += r.State.Fired; forced += r.State.Forced; starved += r.State.Starved;
        worstRun = Math.Min(worstRun, r.GoodMinutes / (double)r.Minutes);
        maxGap = Math.Max(maxGap, r.MaxGap);
      }
      double share = good / (double)total, shareD = goodD / (double)totalD;
      TestContext.WriteLine($"pacing: {Runs} runs x 30 min, metric D {shareD:P2} ({goodD}/{totalD} unblocked minutes); raw {share:P2}, worst run {worstRun:P1}, " +
                            $"longest gap {maxGap:F1}s, director events {fired} ({forced} forced, {starved} starved checks)");
      Assert.That(shareD, Is.GreaterThanOrEqualTo(0.95));
    }

    [Test]
    public void DirectorAloneKeepsAnIdlePlayerOnTheClock()
    {
      // No organic beats at all, player on the street with nothing near: only the phone tip can fire.
      var cat = RealCatalog();
      var r = PacingHarness.Run(cat, 42, 1800, idleOnly: true);
      TestContext.WriteLine($"idle: good minutes {r.GoodMinutes}/{r.Minutes}, longest gap {r.MaxGap:F1}s, fired {r.State.Fired}");
      Assert.That(r.GoodMinutes, Is.EqualTo(r.Minutes));
      Assert.That(r.MaxGap, Is.LessThanOrEqualTo(120 + 1e-3));
    }
  }

  /// <summary>
  /// Seeded headless pacing run: a simple player model (zones, packs, chases, organic beats from sales,
  /// texts and cops) drives the director at the 20 Hz sim tick. A minute is "good" when the quiet clock
  /// never passes 120 s inside it.
  /// </summary>
  internal static class PacingHarness
  {
    internal sealed class Result
    {
      public int Minutes, GoodMinutes;
      /// <summary>Metric D (the M1-22 bar): minutes with any blocked tick left out; chase time counts as activity.</summary>
      public int MinutesD, GoodMinutesD;
      public double MaxGap;
      public EventsState State;
      public List<string> Log = new List<string>();
      public Snapshot Snapshot;
      public int LogCountAtSnapshot;
    }

    internal sealed class Snapshot
    {
      public EventsState State;
      public RngState Events;
      public ModelState Model;
      public RngState PlayerRng;
      public int Tick;
    }

    internal struct ModelState
    {
      public double SegmentEnds, NextOrganic, ChaseEnds;
      public int Zone; // 0 street, 1 beach, 2 diner, 3 machine, 4 indoors
      public bool Holding, Carrying, FoodPatrol, Blocked;
    }

    const double Dt = 0.05;
    const double Limit = 120 + 1e-3;

    public static Result Run(EventCatalog cat, ulong seed, double seconds, double snapshotAt = -1, bool idleOnly = false)
    {
      var rng = new SimRandom(seed);
      var player = SimRandom.Create(seed, "test.player");
      return Loop(cat, new EventsState(), rng.Events, player, default, 0, seconds, snapshotAt, idleOnly);
    }

    public static Result Resume(EventCatalog cat, ulong seed, double seconds, Snapshot snap)
    {
      var events = new Pcg32(snap.Events);
      var player = new Pcg32(snap.PlayerRng);
      return Loop(cat, snap.State.Clone(), events, player, snap.Model, snap.Tick, seconds, -1, false);
    }

    static Result Loop(EventCatalog cat, EventsState s, Pcg32 events, Pcg32 player, ModelState m, int startTick,
                       double seconds, double snapshotAt, bool idleOnly)
    {
      var d = new EventDirector(cat);
      var q = new EventQueue();
      var drained = new List<SimEvent>(16);
      var r = new Result { State = s };
      int ticks = (int)Math.Round(seconds / Dt);
      int snapTick = snapshotAt >= 0 ? (int)Math.Round(snapshotAt / Dt) : -1;
      int ticksPerMin = (int)Math.Round(60 / Dt);
      bool minuteBad = false, badD = false, blockedInMinute = false;
      double lastD = s.LastBeatAt;

      for (int i = startTick; i < ticks; i++)
      {
        if (i == snapTick)
        {
          r.Snapshot = new Snapshot { State = s.Clone(), Events = events.State, Model = m, PlayerRng = player.State, Tick = i };
          r.LogCountAtSnapshot = r.Log.Count;
        }
        double t = i * Dt;
        var ctx = idleOnly ? IdleContext(t) : Step(ref m, player, d, s, t);
        string id = d.Tick(s, ctx, events, q);
        if (id != null) r.Log.Add(t.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + " " + id + (s.LiveForced ? " forced" : ""));

        drained.Clear();
        q.Drain(drained);
        foreach (var e in drained) d.Observe(s, e, t);

        double gap = t - s.LastBeatAt;
        if (gap > r.MaxGap) r.MaxGap = gap;
        if (gap > Limit) minuteBad = true;
        lastD = Math.Max(lastD, ctx.Stars > 0 ? t : s.LastBeatAt);
        if (t - lastD > Limit) badD = true;
        if (ctx.Blocked) blockedInMinute = true;
        if ((i + 1) % ticksPerMin == 0)
        {
          r.Minutes++;
          if (!minuteBad) r.GoodMinutes++;
          if (!blockedInMinute) { r.MinutesD++; if (!badD) r.GoodMinutesD++; }
          minuteBad = badD = blockedInMinute = false;
        }
      }
      return r;
    }

    static StreetContext IdleContext(double t) => new StreetContext { PlaySec = t, Day = 1 + (int)(t / 900), FreeCops = 2 };

    // Player model: 20-90 s segments in a zone; organic beats (sales, texts, cop contact) at random
    // gaps while out and about, none while indoors; a chase now and then.
    static StreetContext Step(ref ModelState m, Pcg32 p, EventDirector d, EventsState s, double t)
    {
      if (t >= m.SegmentEnds)
      {
        float z = p.Next01();
        m.Zone = z < 0.35f ? 0 : z < 0.50f ? 1 : z < 0.65f ? 2 : z < 0.75f ? 3 : 4;
        m.SegmentEnds = t + p.Range(20.0f, 90.0f);
        m.Holding = m.Zone != 4 && p.Chance(0.5f);
        m.Carrying = m.Holding || p.Chance(0.4f);
        m.FoodPatrol = m.Zone == 2 && p.Chance(0.6f);
        m.Blocked = m.Zone == 4 && p.Chance(0.5f); // packing at the bench
        if (m.NextOrganic < t) m.NextOrganic = t + Exp(p, 80);
      }

      bool chasing = m.ChaseEnds > t;
      if (m.ChaseEnds > 0 && !chasing)
      {
        d.OnChaseEnded(s, t);
        m.ChaseEnds = 0;
      }
      else if (!chasing && m.Zone != 4 && p.Chance((float)(Dt / 400)))
      {
        m.ChaseEnds = t + p.Range(20.0f, 60.0f);
        d.NoteBeat(s, t); // stars changed
        chasing = true;
      }

      if (m.Zone == 4) m.NextOrganic = Math.Max(m.NextOrganic, m.SegmentEnds);
      else if (t >= m.NextOrganic) { d.NoteBeat(s, t); m.NextOrganic = t + Exp(p, 80); }

      return new StreetContext
      {
        PlaySec = t,
        Day = 1 + (int)(t / 900),
        Stars = chasing ? 1 : 0,
        Blocked = m.Blocked,
        Indoors = m.Zone == 4,
        HoldingPack = m.Holding,
        Carrying = m.Carrying,
        FreeCops = chasing ? 0 : 2,
        PatrolNearFood = m.FoodPatrol,
        MachineDistM = m.Zone == 3 ? 6 : 0,
        BeachDistM = m.Zone == 1 ? 20 : 0,
      };
    }

    static double Exp(Pcg32 p, double mean) => -mean * Math.Log(1.0 - p.NextDouble());
  }
}
