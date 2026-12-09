// M1-22 review (analytics-engineer): independent re-measure of the street event director's pacing bar
// ("no 120 s gap without a beat in 95% of minutes") with four reviewer player models and more seeds,
// plus determinism, a real SaveCodec round-trip mid-event, blocked states and the amended no-repeat rule.
// Own harness: beats are recorded from what the player is shown (organic beats + director notes/texts),
// not read back from the director's own quiet clock. Verdict and numbers: docs/studio/wave3/M1-22.md.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using NUnit.Framework;
using Snow.Sim.Events;
using Snow.Sim.Save;

namespace Snow.Sim.Tests.Events
{
  public class EventDirectorReviewTests
  {
    const double Dt = 0.05;
    const double Limit = 120 + 1e-3;
    const double RunSec = 1800;
    const int SeedsPerModel = 400;

    public enum Model { Idle, Greedy, ChaseHeavy, Sleeper }

    // ---- reviewer harness ---------------------------------------------------------------------------

    /// <summary>Player model state (plain struct: copied for the save round-trip).</summary>
    internal struct M
    {
      public int Zone;            // 0 street, 1 beach, 2 diner, 3 machine, 4 indoors (bench / room)
      public double SegEnd, NextSale, ChaseEnd, BlockEnd, NextSleep, NextChaseRoll;
      public bool Holding, Carrying, FoodPatrol, Chasing, Blocked;
      public int Day;
    }

    internal sealed class RunLog
    {
      public readonly List<string> Lines = new List<string>();      // every fire + every director note/text/cue
      public readonly List<double> BeatsAll = new List<double>();   // organic + director start/bark/end lines
      public readonly List<double> BeatsStarts = new List<double>(); // organic + director starts only
      public int Fired, Forced, ForcedRepeats, FiredWhileBlocked, BarksWhileBlocked, EndsWhileBlocked;
      public int RepeatViolations, ForcedRepeatWithStrictCandidate, DirectorClockMismatch, Skips;
      public double MaxGapAll;
      public int Minutes, GoodA, GoodB, GoodC, MinutesD, GoodD, Starved;
      public EventsState State;
    }

    sealed class Sim
    {
      public readonly EventCatalog Cat;
      public readonly EventDirector D;
      public readonly Model Kind;
      public EventsState S;
      public Pcg32 Ev, P;
      public M Mod;
      public readonly EventQueue Q = new EventQueue();
      readonly List<SimEvent> _drain = new List<SimEvent>(16);
      readonly Dictionary<string, double> _last = new Dictionary<string, double>();
      public readonly RunLog Log = new RunLog();
      double _lastA, _lastC, _lastD;
      bool _badA, _badC, _badD, _blockedInMinute;
      readonly HashSet<string> _barkKeys = new HashSet<string>();

      public Sim(EventCatalog cat, Model kind, EventsState s, Pcg32 ev, Pcg32 p, M m, double startT)
      {
        Cat = cat; D = new EventDirector(cat); Kind = kind; S = s; Ev = ev; P = p; Mod = m;
        Log.State = s;
        foreach (var e in cat.Events) foreach (var b in e.BarkKeys) _barkKeys.Add(b);
        foreach (var st in s.LastFired) _last[st.Id] = st.At;
        _lastA = _lastC = _lastD = startT;
        if (startT <= 0) { Log.BeatsAll.Add(0); Log.BeatsStarts.Add(0); }
        else { _lastA = s.LastBeatAt; _lastC = s.LastBeatAt; _lastD = s.LastBeatAt; }
      }

      void Organic(double t) { D.NoteBeat(S, t); BeatA(t); BeatC(t); }
      void BeatA(double t) { Log.BeatsAll.Add(t); _lastA = t; }
      void BeatC(double t) { Log.BeatsStarts.Add(t); _lastC = t; }

      /// <summary>Time skip (sleep / caught): the M1Run skip hook ends a live event as Interrupted.</summary>
      void Skip(double t, bool caught)
      {
        Log.Skips++;
        if (S.HasLive) D.End(S, EventEnd.Interrupted, t, Q);
        if (caught) Q.Push(new SimEvent(SimEventKind.CaughtOutcome, 0, cue: "caught"));
      }

      public void Tick(int i)
      {
        double t = i * Dt;
        StreetContext ctx = Step(t);

        // strict candidates before the director decides (for the forced-repeat check)
        bool anyStrict = false;
        if (!S.HasLive) foreach (var e in Cat.Events) if (D.Eligible(S, e, ctx)) { anyStrict = true; break; }

        string id = D.Tick(S, ctx, Ev, Q);
        if (id != null)
        {
          Log.Fired++;
          if (S.LiveForced) Log.Forced++;
          if (ctx.Blocked) Log.FiredWhileBlocked++;
          bool forcedRepeat = S.LastReason == EventDirector.ReasonForcedRepeat;
          if (forcedRepeat) { Log.ForcedRepeats++; if (anyStrict) Log.ForcedRepeatWithStrictCandidate++; }
          if (_last.TryGetValue(id, out double prev))
          {
            double min = forcedRepeat ? Cat.Find(id).CooldownSec : Cat.Director.NoRepeatSec;
            if (t - prev + 1e-6 < min) Log.RepeatViolations++;
          }
          _last[id] = t;
          Log.Lines.Add(F(t) + " fire " + id + " @" + S.LivePlace + (S.LiveForced ? " forced" : "") + (forcedRepeat ? " repeat" : ""));
          BeatC(t);
        }

        _drain.Clear();
        Q.Drain(_drain);
        foreach (var e in _drain)
        {
          if (e.Kind == SimEventKind.Note || e.Kind == SimEventKind.Text)
          {
            BeatA(t);
            Log.Lines.Add(F(t) + " " + e.Kind + " " + e.Text);
            if (ctx.Blocked && e.Text != null && _barkKeys.Contains(e.Text)) Log.BarksWhileBlocked++;
          }
          else if (e.Kind == SimEventKind.Sound)
          {
            Log.Lines.Add(F(t) + " cue " + e.Cue + " " + e.Value);
            if (ctx.Blocked && e.Cue != null && e.Cue.StartsWith(EventDirector.CueEnd, StringComparison.Ordinal)) Log.EndsWhileBlocked++;
          }
          else if (e.Kind == SimEventKind.CaughtOutcome) BeatA(t);
          if (e.Kind == SimEventKind.CaughtOutcome) BeatC(t);
          D.Observe(S, e, t);
        }

        // the director's own quiet clock should agree with what the player was shown
        if (Math.Abs(S.LastBeatAt - _lastA) > 1e-6) Log.DirectorClockMismatch++;

        // metric D: a chase counts as activity; minutes with any blocked tick (menu, bench, caught, fade) left out
        if (Mod.Chasing || _lastA > _lastD) _lastD = Math.Max(_lastA, Mod.Chasing ? t : _lastD);
        if (ctx.Blocked) _blockedInMinute = true;
        double gD = t - _lastD;
        if (gD > Limit) _badD = true;
        double gA = t - _lastA, gC = t - _lastC;
        if (gA > Log.MaxGapAll) Log.MaxGapAll = gA;
        if (gA > Limit) _badA = true;
        if (gC > Limit) _badC = true;
        if ((i + 1) % 1200 == 0)
        {
          Log.Minutes++;
          if (!_badA) Log.GoodA++;
          if (!_badC) Log.GoodC++;
          if (!_blockedInMinute) { Log.MinutesD++; if (!_badD) Log.GoodD++; }
          _badA = _badC = _badD = _blockedInMinute = false;
        }
      }

      static string F(double t) => t.ToString("F2", CultureInfo.InvariantCulture);

      double Exp(double mean) => -mean * Math.Log(1.0 - P.NextDouble());

      // ---- the four player models ----------------------------------------------------------------
      StreetContext Step(double t)
      {
        ref M m = ref Mod;
        m.Day = 1 + (int)(t / 900);
        switch (Kind)
        {
          case Model.Idle:
            // stands on a street corner, no product in hand, touches nothing: no organic beats at all
            return new StreetContext { PlaySec = t, Day = m.Day, FreeCops = 2 };

          case Model.Greedy:
          {
            if (t >= m.SegEnd)
            {
              float z = P.Next01();
              m.Zone = z < 0.40f ? 0 : z < 0.55f ? 1 : z < 0.70f ? 2 : z < 0.80f ? 3 : 4;
              m.SegEnd = t + P.Range(15f, 60f);
              m.Holding = m.Zone != 4 && P.Chance(0.8f);
              m.Carrying = m.Holding || P.Chance(0.5f);
              m.FoodPatrol = m.Zone == 2 && P.Chance(0.5f);
              m.Blocked = m.Zone == 4 && P.Chance(0.7f); // packing at the bench
              if (m.NextSale < t) m.NextSale = t + Exp(35);
            }
            Chase(ref m, t, hazardPerSec: 1.0 / 300, minLen: 20, maxLen: 60, caughtChance: 0.15f);
            if (m.Zone == 4 || m.Chasing) m.NextSale = Math.Max(m.NextSale, m.Zone == 4 ? m.SegEnd : m.ChaseEnd);
            else if (t >= m.NextSale) { Organic(t); m.NextSale = t + Exp(35); }
            return Street(m, t);
          }

          case Model.ChaseHeavy:
          {
            if (t >= m.SegEnd)
            {
              float z = P.Next01();
              m.Zone = z < 0.50f ? 0 : z < 0.65f ? 1 : z < 0.80f ? 2 : z < 0.90f ? 3 : 4;
              m.SegEnd = t + P.Range(20f, 80f);
              m.Holding = m.Zone != 4 && P.Chance(0.6f);
              m.Carrying = true;
              m.FoodPatrol = m.Zone == 2 && P.Chance(0.5f);
              m.Blocked = false;
              if (m.NextSale < t) m.NextSale = t + Exp(90);
            }
            // chases of 30-150 s: only the start and end are beats (the strict reading)
            Chase(ref m, t, hazardPerSec: 1.0 / 90, minLen: 30, maxLen: 150, caughtChance: 0.35f);
            if (m.Chasing) m.NextSale = Math.Max(m.NextSale, m.ChaseEnd);
            else if (m.Zone != 4 && t >= m.NextSale) { Organic(t); m.NextSale = t + Exp(90); }
            return Street(m, t);
          }

          default: // Sleeper: long phone / menu / bench stretches, sleeps through nights, sparse beats
          {
            if (m.NextSleep <= 0) m.NextSleep = 300 + P.Range(0f, 400f);
            if (t >= m.NextSleep)
            {
              Skip(t, caught: false);               // bed: instant time skip, world resumes at 08:00
              m.NextSleep = t + 600 + P.Range(0f, 300f);
              m.Blocked = true; m.BlockEnd = t + 4; // wake-up fade
            }
            if (m.Blocked && t >= m.BlockEnd) m.Blocked = false;
            if (!m.Blocked && t >= m.SegEnd)
            {
              m.SegEnd = t + P.Range(20f, 70f);
              float z = P.Next01();
              m.Zone = z < 0.45f ? 0 : z < 0.55f ? 1 : z < 0.65f ? 2 : z < 0.70f ? 3 : 4;
              m.Holding = m.Zone != 4 && P.Chance(0.4f);
              m.Carrying = m.Holding;
              m.FoodPatrol = m.Zone == 2 && P.Chance(0.5f);
              if (P.Chance(0.45f)) { m.Blocked = true; m.BlockEnd = t + P.Range(20f, 150f); } // menu / phone / bench
              if (m.NextSale < t) m.NextSale = t + Exp(120);
            }
            if (m.Blocked) m.NextSale = Math.Max(m.NextSale, m.BlockEnd);
            else if (m.Zone != 4 && t >= m.NextSale) { Organic(t); m.NextSale = t + Exp(120); }
            var c = Street(m, t);
            c.Blocked = m.Blocked;
            return c;
          }
        }
      }

      void Chase(ref M m, double t, double hazardPerSec, float minLen, float maxLen, float caughtChance)
      {
        if (m.Chasing && t >= m.ChaseEnd)
        {
          m.Chasing = false;
          if (P.Chance(caughtChance)) { Skip(t, caught: true); m.Blocked = true; m.SegEnd = t + 6; } // caught screen
          D.OnChaseEnded(S, t); BeatA(t); BeatC(t);                                                   // stars back to 0
        }
        else if (!m.Chasing && !m.Blocked && m.Zone != 4 && P.Chance((float)(Dt * hazardPerSec)))
        {
          m.Chasing = true;
          m.ChaseEnd = t + P.Range(minLen, maxLen);
          Organic(t); // stars changed
        }
      }

      static StreetContext Street(in M m, double t) => new StreetContext
      {
        PlaySec = t,
        Day = m.Day,
        Stars = m.Chasing ? 1 : 0,
        Blocked = m.Blocked,
        Indoors = m.Zone == 4,
        HoldingPack = m.Holding,
        Carrying = m.Carrying,
        FreeCops = m.Chasing ? 0 : 2,
        PatrolNearFood = m.FoodPatrol,
        MachineDistM = m.Zone == 3 ? 6 : 0,
        BeachDistM = m.Zone == 1 ? 20 : 0,
      };

      /// <summary>Metric B: a minute is bad when it overlaps any beat-to-beat gap longer than 120 s.</summary>
      public void Finish(double endT, double startT)
      {
        var b = Log.BeatsAll.Where(x => x >= startT).Distinct().OrderBy(x => x).ToList();
        if (b.Count == 0 || b[0] > startT) b.Insert(0, startT);
        b.Add(endT);
        int first = (int)Math.Round(startT / 60), last = (int)Math.Round(endT / 60);
        var bad = new bool[last];
        for (int k = 0; k + 1 < b.Count; k++)
        {
          if (b[k + 1] - b[k] <= Limit) continue;
          for (int mi = (int)Math.Floor(b[k] / 60); mi < last && mi * 60 < b[k + 1]; mi++) if (mi >= 0) bad[mi] = true;
        }
        Log.GoodB = 0;
        for (int mi = first; mi < last; mi++) if (!bad[mi]) Log.GoodB++;
      }
    }

    static Pcg32 PlayerRng(ulong seed) => SimRandom.Create(seed, "review.player");

    internal static RunLog RunModel(EventCatalog cat, Model kind, ulong seed, double seconds = RunSec)
    {
      var sim = new Sim(cat, kind, new EventsState(), new SimRandom(seed).Events, PlayerRng(seed), default, 0);
      int ticks = (int)Math.Round(seconds / Dt);
      for (int i = 0; i < ticks; i++) sim.Tick(i);
      sim.Finish(seconds, 0);
      sim.Log.Starved = sim.S.Starved;
      return sim.Log;
    }

    static ulong SeedOf(Model m, int k) => (ulong)(k + 1) * 104729UL + (ulong)m * 7_000_003UL + 11UL;

    // ---- 1. the done bar, four reviewer models --------------------------------------------------------

    sealed class Agg
    {
      public long Min, A, B, C, MinD, D, Starved, Fired, Forced, Repeats, Skips; public double WorstA = 1, WorstC = 1, MaxGap; public int RunsBelow95;
      public void Add(RunLog r)
      {
        Min += r.Minutes; MinD += r.MinutesD; D += r.GoodD; Starved += r.Starved; A += r.GoodA; B += r.GoodB; C += r.GoodC; Fired += r.Fired; Forced += r.Forced; Repeats += r.ForcedRepeats; Skips += r.Skips;
        double a = r.GoodA / (double)r.Minutes;
        WorstA = Math.Min(WorstA, a); WorstC = Math.Min(WorstC, r.GoodC / (double)r.Minutes); MaxGap = Math.Max(MaxGap, r.MaxGapAll);
        if (a < 0.95) RunsBelow95++;
      }
      public string Row(string name, int runs) =>
        $"| {name} | {runs} | {A / (double)Min:P2} | {WorstA:P1} | {RunsBelow95} | {B / (double)Min:P2} | {C / (double)Min:P2} | {WorstC:P1} | {D / (double)Math.Max(1, MinD):P2} ({MinD / (double)Min:P0} of min) | {MaxGap:F1} | {Fired / (double)runs:F1} | {Forced / (double)Math.Max(1, Fired):P0} | {Repeats / (double)runs:F2} | {Starved / (double)runs:F1} |";
    }

    [Test]
    public void ReviewerModels_PacingBar()
    {
      var cat = EventDirectorTests.RealCatalog();
      var all = new Agg();
      TestContext.WriteLine("| model | runs | good min A | worst run A | runs <95% | good min B | good min C | worst run C | good min D | longest gap s | events/run | forced | forced repeats/run | starved checks/run |");
      foreach (Model m in Enum.GetValues(typeof(Model)))
      {
        var agg = new Agg();
        for (int k = 0; k < SeedsPerModel; k++)
        {
          var r = RunModel(cat, m, SeedOf(m, k));
          Assert.That(r.FiredWhileBlocked, Is.EqualTo(0), m + ": event started while blocked");
          Assert.That(r.RepeatViolations, Is.EqualTo(0), m + ": no-repeat / cooldown broken");
          Assert.That(r.ForcedRepeatWithStrictCandidate, Is.EqualTo(0), m + ": forced repeat while a fresh event was eligible");
          Assert.That(r.DirectorClockMismatch, Is.EqualTo(0), m + ": director quiet clock disagrees with shown beats");
          agg.Add(r); all.Add(r);
        }
        TestContext.WriteLine(agg.Row(m.ToString(), SeedsPerModel));
        // The director's own job (street time, chase = activity, menus left out) holds for every model.
        Assert.That(agg.D / (double)agg.MinD, Is.GreaterThanOrEqualTo(0.95), m + ": metric D");
        // The raw bar (menus and beat-less chases count as quiet) holds for the idle and the selling player;
        // chase-heavy and sleeper fall short on time the director may not or need not fill (M1-22.md).
        if (m == Model.Idle || m == Model.Greedy)
          Assert.That(agg.A / (double)agg.Min, Is.GreaterThanOrEqualTo(0.95), m + ": metric A");
      }
      TestContext.WriteLine(all.Row("all four", SeedsPerModel * 4));
      TestContext.WriteLine("A = quiet clock never over 120 s in the minute (builder's definition); B = minute touches any >120 s gap; " +
                            "C = only organic beats and event starts count; D = A with chase time as activity, minutes with any blocked tick excluded");
    }

    [Test]
    public void BuilderHarness_MoreSeeds()
    {
      var cat = EventDirectorTests.RealCatalog();
      // Metric D (the M1-22 bar, GAME_PLAN 11.1): blocked minutes left out, chase time counts as activity.
      long good = 0, total = 0, raw = 0, rawTotal = 0; double worst = 1; int below = 0; const int Runs = 1000;
      for (int k = 0; k < Runs; k++)
      {
        var r = PacingHarness.Run(cat, 0xC0FFEEUL + (ulong)k * 31337UL, RunSec);
        good += r.GoodMinutesD; total += r.MinutesD;
        raw += r.GoodMinutes; rawTotal += r.Minutes;
        double share = r.MinutesD == 0 ? 1 : r.GoodMinutesD / (double)r.MinutesD;
        worst = Math.Min(worst, share); if (share < 0.95) below++;
      }
      TestContext.WriteLine($"builder model, {Runs} fresh seeds: metric D {good / (double)total:P2} ({total / (double)rawTotal:P0} of minutes unblocked), " +
                            $"worst run {worst:P1}, runs <95% {below}; raw {raw / (double)rawTotal:P2}");
      Assert.That(good / (double)total, Is.GreaterThanOrEqualTo(0.95));
    }

    [Test]
    public void IdlePlayer_EveryMinuteGood_OnEveryReviewerSeed()
    {
      var cat = EventDirectorTests.RealCatalog();
      for (int k = 0; k < 50; k++)
      {
        var r = RunModel(cat, Model.Idle, SeedOf(Model.Idle, k));
        Assert.That(r.GoodA, Is.EqualTo(r.Minutes), "seed " + k);
        Assert.That(r.MaxGapAll, Is.LessThanOrEqualTo(Limit));
      }
    }

    // ---- 2. determinism ------------------------------------------------------------------------------

    [Test]
    public void SameSeedSameLog_EveryModel_DifferentSeedDiffers()
    {
      var cat = EventDirectorTests.RealCatalog();
      foreach (Model m in Enum.GetValues(typeof(Model)))
        for (int k = 0; k < 5; k++)
        {
          var a = RunModel(cat, m, SeedOf(m, k));
          var b = RunModel(cat, m, SeedOf(m, k));
          Assert.That(b.Lines, Is.EqualTo(a.Lines), m + " seed " + k);
          Assert.That(a.Lines.Count, Is.GreaterThan(10));
          if (m != Model.Idle)
          {
            var c = RunModel(cat, m, SeedOf(m, k) + 1);
            Assert.That(c.Lines, Is.Not.EqualTo(a.Lines));
          }
        }
    }

    [Test]
    public void DirectorDrawsOnlyFromTheEventsStream_ContextOnlyInputsGiveSameDraws()
    {
      // Two directors fed the same contexts on separate stream copies stay in lockstep: no hidden state
      // (statics, wall time, allocation order) leaks into the picks.
      var cat = EventDirectorTests.RealCatalog();
      var a = new Sim(cat, Model.Greedy, new EventsState(), new SimRandom(5).Events, PlayerRng(5), default, 0);
      var b = new Sim(cat, Model.Greedy, new EventsState(), new SimRandom(5).Events, PlayerRng(5), default, 0);
      for (int i = 0; i < 36000; i++)
      {
        a.Tick(i); b.Tick(i);
        if (i % 600 == 0) Assert.That(b.Ev.State, Is.EqualTo(a.Ev.State), "events stream diverged at tick " + i);
      }
      Assert.That(b.Log.Lines, Is.EqualTo(a.Log.Lines));
    }

    // ---- 3. save round-trip mid-event through the real SaveCodec ---------------------------------------

    [TestCase(Model.Greedy, 11UL, false)]
    [TestCase(Model.Greedy, 12UL, true)]
    [TestCase(Model.Sleeper, 13UL, false)]
    [TestCase(Model.ChaseHeavy, 14UL, true)]
    [TestCase(Model.Idle, 15UL, false)]
    public void SaveLoadMidEvent_ContinuesIdentically(Model kind, ulong seed, bool afterBark)
    {
      var cat = EventDirectorTests.RealCatalog();
      var g = GameState.NewGame(seed, null, EconomyRules.FromDefs(null));
      var sim = new Sim(cat, kind, g.Customers.Events, g.Rng.Events, PlayerRng(seed), default, 0);
      int i = 0, max = 36000;
      bool Mid() => sim.S.HasLive && i * Dt > sim.S.LiveStartedAt + 1 &&
                    (afterBark ? sim.S.LiveBarked || cat.Find(sim.S.LiveId).BarkKeys.Length == 0 : !sim.S.LiveBarked);
      for (; i < max && !(i * Dt > 400 && Mid()); i++) sim.Tick(i);
      Assert.That(sim.S.HasLive, Is.True, "no live event to save mid-way");
      g.PlaySeconds = i * Dt;

      string text = SaveCodec.Write(SaveCodec.Capture(g), out string err);
      Assert.That(text, Is.Not.Null, err);
      var load = SaveCodec.Load(text);
      Assert.That(load.Ok, Is.True, load.ReasonKey + ": " + load.Detail);
      GameState g2 = load.Data.State;
      EventsState s1 = g.Customers.Events, s2 = g2.Customers.Events;
      Assert.That(s2.LiveId, Is.EqualTo(s1.LiveId));
      Assert.That((s2.LiveStartedAt, s2.LiveEndsAt, s2.LastBeatAt, s2.NextRollAt, s2.QuietUntil, s2.LightOnlyUntil, s2.LastEventAt),
        Is.EqualTo((s1.LiveStartedAt, s1.LiveEndsAt, s1.LastBeatAt, s1.NextRollAt, s1.QuietUntil, s1.LightOnlyUntil, s1.LastEventAt)), "doubles must round-trip exactly");
      Assert.That((s2.LivePlace, s2.LiveBarked, s2.LiveChoiceUsed, s2.LiveForced, s2.Started, s2.Fired, s2.Forced),
        Is.EqualTo((s1.LivePlace, s1.LiveBarked, s1.LiveChoiceUsed, s1.LiveForced, s1.Started, s1.Fired, s1.Forced)));
      Assert.That(s2.LastFired.Select(x => x.Id + "@" + x.At.ToString("R", CultureInfo.InvariantCulture)),
        Is.EqualTo(s1.LastFired.Select(x => x.Id + "@" + x.At.ToString("R", CultureInfo.InvariantCulture))));
      Assert.That(g2.Rng.Events.State, Is.EqualTo(g.Rng.Events.State));

      int cut = sim.Log.Lines.Count;
      var resumed = new Sim(cat, kind, s2, g2.Rng.Events, new Pcg32(sim.P.State), sim.Mod, i * Dt);
      for (int j = i; j < i + 18000; j++) { sim.Tick(j); resumed.Tick(j); }
      Assert.That(resumed.Log.Lines, Is.EqualTo(sim.Log.Lines.Skip(cut).ToList()));
      Assert.That(resumed.Log.Lines.Count, Is.GreaterThan(3));
    }

    // ---- 4. blocked states (caught screen, sleep fade, menus, packing) ---------------------------------

    [Test]
    public void NothingStartsWhileBlocked_EvenPastTheQuietLimit_ThenFiresOnUnblock()
    {
      var cat = EventDirectorTests.RealCatalog();
      var d = new EventDirector(cat);
      var s = new EventsState();
      var rng = new SimRandom(21).Events;
      var q = new EventQueue();
      var ctx = new StreetContext { Day = 2, FreeCops = 2, Blocked = true };
      d.NoteBeat(s, 0);
      for (int i = 0; i < 20 * 600; i++) { ctx.PlaySec = i * Dt; Assert.That(d.Tick(s, ctx, rng, q), Is.Null, "fired while blocked at " + ctx.PlaySec); }
      Assert.That(s.HasLive, Is.False);
      ctx.Blocked = false; ctx.PlaySec = 600;
      Assert.That(d.Tick(s, ctx, rng, q), Is.Not.Null, "the quiet limit fires on the first unblocked tick");
    }

    [Test]
    public void TimeSkipEndsLiveEvent_AndNoEventInheritsAcrossSleep()
    {
      var cat = EventDirectorTests.RealCatalog();
      var d = new EventDirector(cat);
      var s = new EventsState();
      var rng = new SimRandom(22).Events;
      var q = new EventQueue();
      double t = 0;
      var ctx = new StreetContext { Day = 2, FreeCops = 2 };
      while (!s.HasLive && t < 1000) { ctx.PlaySec = t; d.Tick(s, ctx, rng, q); t += Dt; }
      Assert.That(s.HasLive, Is.True);
      string id = s.LiveId;
      d.End(s, EventEnd.Interrupted, t, q); // what the M1Run skip hook does on sleep / caught
      Assert.That(s.HasLive, Is.False);
      var ev = new List<SimEvent>(); q.Drain(ev);
      Assert.That(ev.Any(e => e.Kind == SimEventKind.Sound && e.Cue == EventDirector.CueEnd + id && e.Value == (int)EventEnd.Interrupted), Is.True);
      // the next tick after waking cannot fire straight away (End counts as a beat)
      ctx.PlaySec = t + Dt;
      Assert.That(d.Tick(s, ctx, rng, q), Is.Null);
    }

    [Test]
    public void LiveEventKeepsTickingWhileBlocked_BarkAndExpiryCanLandInAMenu()
    {
      // Finding, not a gate: TickLive ignores ctx.Blocked, so a live event's half-way bark (a HUD note)
      // and its expiry note can appear while the player is in a menu / packing / on the caught screen.
      var cat = EventDirectorTests.RealCatalog();
      long barks = 0, ends = 0, fired = 0;
      for (int k = 0; k < SeedsPerModel; k++)
      {
        var r = RunModel(cat, Model.Sleeper, SeedOf(Model.Sleeper, k));
        barks += r.BarksWhileBlocked; ends += r.EndsWhileBlocked; fired += r.Fired;
      }
      TestContext.WriteLine($"sleeper, {SeedsPerModel} runs: {fired} events, barks while blocked {barks}, end notes while blocked {ends}");
      Assert.That(barks + ends, Is.GreaterThan(0), "if this hits 0, TickLive now respects Blocked: update M1-22.md");
    }

    // ---- 5. the amended no-repeat rule -------------------------------------------------------------------

    [Test]
    public void RolledPicksNeverRepeatInsideEightMinutes_ForcedRepeatsOnlyWhenNothingFreshAndAfterCooldown()
    {
      var cat = EventDirectorTests.RealCatalog();
      Assert.That(cat.Director.ForceRelaxesNoRepeat, Is.True);
      int repeats = 0;
      foreach (Model m in Enum.GetValues(typeof(Model)))
        for (int k = 0; k < 60; k++)
        {
          var r = RunModel(cat, m, SeedOf(m, k) ^ 0x5555UL);
          Assert.That(r.RepeatViolations, Is.EqualTo(0));
          Assert.That(r.ForcedRepeatWithStrictCandidate, Is.EqualTo(0));
          repeats += r.ForcedRepeats;
          // every "repeat" line is a forced one
          Assert.That(r.Lines.Where(l => l.EndsWith(" repeat", StringComparison.Ordinal)).All(l => l.Contains(" forced")), Is.True);
        }
      Assert.That(repeats, Is.GreaterThan(0), "the amended path should be exercised");
    }

    [Test]
    public void WithTheAmendmentOff_IdlePlayerStarves_WhichIsWhyItExists()
    {
      // Hard 8-min rule (forceRelaxesNoRepeat false): only Dex's tip can fire for an idle player, so it
      // can't cover every 120 s. Shows the amendment is load-bearing, not cosmetic.
      var cat = EventDirectorTests.RealCatalog();
      cat.Director.ForceRelaxesNoRepeat = false;
      var r = RunModel(cat, Model.Idle, SeedOf(Model.Idle, 0));
      TestContext.WriteLine($"idle, hard 8-min rule: good minutes {r.GoodA}/{r.Minutes}, longest gap {r.MaxGapAll:F0}s");
      Assert.That(r.GoodA, Is.LessThan(r.Minutes));
    }
  }
}
