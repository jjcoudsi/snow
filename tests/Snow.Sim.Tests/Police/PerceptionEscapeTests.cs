// M1-09: escape (LKP, ghost grace, hide progress, modifiers, re-sight halving, one star at a time),
// Known (K model, fade, outfit, sleep, snitch, Pike) and simple-bot ★3 escape medians (GAME_PLAN 9.3, 9.4; M1-14).
using System;
using System.Collections.Generic;
using NUnit.Framework;
using Snow.Sim.Police;

namespace Snow.Sim.Tests.PolicePerceptionSuite
{
  public class PerceptionEscapeTests : PerceptionFixture
  {
    // ------------------------------------------------------------ helpers

    /// <summary>Gives ★<paramref name="stars"/> with a seeing cop 10 m away; returns that cop.</summary>
    CopRecord Wanted(int stars, V3 at = default)
    {
      var c = S.AddCop(1, new V3(at.X + 10f, 0, at.Z), CopMode.Patrol);
      c.Facing = new V2(-1, 0); c.ClearLine = true;
      var trig = stars >= 3 ? StarTrigger.ShotCopInSight : stars == 2 ? StarTrigger.PunchAnyone : StarTrigger.ResistSearch;
      R.Awareness.UpdateSight(S, P(pos: at));
      R.Wanted.RaiseFloor(S, trig, P(pos: at), Q);
      Assert.That(S.StarLevel, Is.EqualTo(stars));
      return c;
    }

    static void Hide(CopRecord c) { c.ClearLine = false; c.Pos = new V3(c.Pos.X + 30f, 0, c.Pos.Z); }

    // ------------------------------------------------------------ tuning

    [Test]
    public void EscapeAndKnownTuningFromPoliceJson()
    {
      Assert.That(T.HideSecFor(1), Is.EqualTo(10f)); Assert.That(T.HideSecFor(2), Is.EqualTo(18f)); Assert.That(T.HideSecFor(3), Is.EqualTo(28f));
      Assert.That(T.MulAlley, Is.EqualTo(1.5f)); Assert.That(T.MulCrouchStill, Is.EqualTo(1.3f));
      Assert.That(T.MulDoorHide, Is.EqualTo(1.6f)); Assert.That(T.MulBeyondRadius, Is.EqualTo(1.5f));
      Assert.That(T.MulSprinting, Is.EqualTo(0.7f)); Assert.That(T.MulUnseeingCopNear, Is.EqualTo(0.5f));
      Assert.That(T.LostSightSec, Is.EqualTo(0.5f)); Assert.That(T.ResightProgressMul, Is.EqualTo(0.5f));
      Assert.That(T.SearchRadius(3), Is.EqualTo(45f));
      Assert.That(T.KnownFadePerSec, Is.EqualTo(0.0025f)); Assert.That(T.KnownSnitchFloor, Is.EqualTo(0.6f).Within(1e-6f));
      Assert.That(T.PikeBribeCost, Is.EqualTo(150)); Assert.That(T.PikeBribeCleanOnly, Is.True);
    }

    // ------------------------------------------------------------ LKP and searching

    [Test]
    public void LkpFollowsThroughGraceThenFreezes()
    {
      var c = Wanted(1);
      Hide(c);
      R.Tick(S, Dt, P(pos: new V3(0, 0, 1f)), Q);
      Assert.That(S.Searching, Is.False);
      Run(0.4f, P(pos: new V3(0, 0, 3f)));
      Assert.That(S.Lkp, Is.EqualTo(new V3(0, 0, 3f))); // still following inside the grace
      Run(0.2f, P(pos: new V3(0, 0, 4f)));
      Assert.That(S.Searching, Is.True);
      var ghost = S.Lkp;
      Run(1f, P(pos: new V3(0, 0, 20f)));
      Assert.That(S.Lkp, Is.EqualTo(ghost));
      Assert.That(Drain().Exists(e => e.Kind == SimEventKind.SearchArea && e.Value == 25), Is.True);
    }

    [Test]
    public void OneStarClearsAfterTenSecondsHiddenAndSetsKnown()
    {
      var c = Wanted(1);
      Hide(c);
      Run(0.5f + 9.8f, P());
      Assert.That(S.StarLevel, Is.EqualTo(1));
      Run(0.4f, P());
      Assert.That(S.StarLevel, Is.EqualTo(0));
      Assert.That(S.Searching, Is.False);
      Assert.That(S.Known, Is.EqualTo(0.5f).Within(1e-3f));
    }

    [Test]
    public void StarsDropOneAtATimeAndKnownUsesPeak()
    {
      var c = Wanted(3);
      Hide(c);
      var p = P(); p.DoorHideUnseen = true; // x1.6
      Run(0.5f + 28f / 1.6f + 0.1f, p);
      Assert.That(S.StarLevel, Is.EqualTo(2));
      Assert.That(S.HideE, Is.LessThan(1f));
      Assert.That(S.Searching, Is.True);
      Run(18f / 1.6f + 0.1f, p);
      Assert.That(S.StarLevel, Is.EqualTo(1));
      Run(10f / 1.6f + 0.1f, p);
      Assert.That(S.StarLevel, Is.EqualTo(0));
      Assert.That(S.Known, Is.EqualTo(0.9f).Within(1e-3f));
    }

    [Test]
    public void NoProgressWhileSeen()
    {
      Wanted(2);
      Run(30f, P());
      Assert.That(S.StarLevel, Is.EqualTo(2));
      Assert.That(S.Searching, Is.False);
      Assert.That(S.HideE, Is.EqualTo(0f));
    }

    [Test]
    public void ModifiersMultiplyAndClamp()
    {
      Wanted(3);
      S.Lkp = V3.Zero;
      foreach (var cop in S.Cops) { cop.Sees = true; } // seeing cops never count as "unseeing near"
      var p = P(); Assert.That(R.Escape.Multiplier(S, p), Is.EqualTo(1f));
      p = P(pos: new V3(0, 0, 46f)); Assert.That(R.Escape.Multiplier(S, p), Is.EqualTo(1.5f).Within(1e-5f));
      p = P(); p.InAlley = true; Assert.That(R.Escape.Multiplier(S, p), Is.EqualTo(1.5f).Within(1e-5f));
      p = P(crouch: true); Assert.That(R.Escape.Multiplier(S, p), Is.EqualTo(1f)); // crouched but moving
      p.Still = true; Assert.That(R.Escape.Multiplier(S, p), Is.EqualTo(1.3f).Within(1e-5f));
      p.InAlley = true; Assert.That(R.Escape.Multiplier(S, p), Is.EqualTo(1.95f).Within(1e-5f));
      p.DoorHideUnseen = true; p.Pos = new V3(0, 0, 50f); Assert.That(R.Escape.Multiplier(S, p), Is.EqualTo(3f)); // clamp
      p = P(sprint: true); Assert.That(R.Escape.Multiplier(S, p), Is.EqualTo(0.7f).Within(1e-5f));
      S.Cops[0].Sees = false; S.Cops[0].Pos = new V3(5, 0, 0);
      Assert.That(R.Escape.Multiplier(S, p), Is.EqualTo(0.35f).Within(1e-5f)); // + unseeing cop within 10 m
      S.Cops[0].Pos = new V3(11, 0, 0);
      Assert.That(R.Escape.Multiplier(S, p), Is.EqualTo(0.7f).Within(1e-5f));
    }

    [Test]
    public void ResightAfterHalfASecondHalvesProgress()
    {
      var c = Wanted(3);
      Hide(c);
      Run(0.5f + 10f, P());
      Assert.That(S.Searching, Is.True);
      float e = S.HideE;
      c.Pos = new V3(15, 0, 0); c.ClearLine = true; // 15 m: needs 0.5 s
      Run(0.3f, P());
      Assert.That(S.Searching, Is.True);
      Run(0.3f, P());
      Assert.That(S.Searching, Is.False);
      Assert.That(S.HideE, Is.EqualTo(e * 0.5f).Within(0.05f));
      Assert.That(S.StarLevel, Is.EqualTo(3));
    }

    [Test]
    public void ResightWithin8mIsInstant()
    {
      var c = Wanted(2);
      Hide(c);
      Run(0.5f + 6f, P());
      float e = S.HideE;
      c.Pos = new V3(6, 0, 0); c.ClearLine = true;
      R.Tick(S, Dt, P(), Q);
      Assert.That(S.Searching, Is.False);
      Assert.That(S.HideE, Is.EqualTo(e * 0.5f).Within(0.01f));
    }

    [Test]
    public void OutfitChangeUnseenAddsFortyPercentOfT()
    {
      var c = Wanted(2);
      Hide(c);
      Run(0.6f, P());
      float e = S.HideE;
      Assert.That(R.Escape.OutfitChanged(S, seen: false), Is.True);
      Assert.That(S.HideE, Is.EqualTo(e + 0.4f * 18f).Within(1e-3f));
      Assert.That(R.Escape.OutfitChanged(S, seen: true), Is.False);
      Assert.That(R.Escape.OutfitChanged(S, seen: false), Is.False); // once per wanted episode (M1-09 F1)
    }

    // ------------------------------------------------------------ Known

    [Test]
    public void KnownFadesOnlyAtZeroStars()
    {
      S.Known = 0.9f;
      Run(60f, P());
      Assert.That(S.Known, Is.EqualTo(0.9f - 0.15f).Within(1e-3f));
      Run(400f, P());
      Assert.That(S.Known, Is.EqualTo(0f));
      S.Known = 0.5f;
      var c = Wanted(1); // wanted: no fade
      float k = S.Known;
      R.Known.Tick(S, 10f);
      Assert.That(S.Known, Is.EqualTo(k));
    }

    [Test]
    public void OutfitCutsKnownOncePerEpisodeAndOnlyUnseen()
    {
      S.Known = 0.9f;
      Assert.That(R.Known.OutfitChanged(S, seen: true), Is.False);
      Assert.That(R.Known.OutfitChanged(S, seen: false), Is.True);
      Assert.That(S.Known, Is.EqualTo(0.27f).Within(1e-4f));
      Assert.That(R.Known.OutfitChanged(S, seen: false), Is.False);
      R.Known.OnStarsCleared(S, 1); // a new episode
      Assert.That(S.Known, Is.EqualTo(0.5f).Within(1e-4f));
      Assert.That(R.Known.OutfitChanged(S, seen: false), Is.True);
    }

    [Test]
    public void OnClearKeepsTheHigherK()
    {
      S.Known = 0.8f;
      R.Known.OnStarsCleared(S, 1);
      Assert.That(S.Known, Is.EqualTo(0.8f));
      Assert.That(R.Known.OnClearValue(2), Is.EqualTo(0.7f).Within(1e-5f));
    }

    [Test]
    public void SleepHalvesKnown()
    {
      S.Known = 0.6f;
      R.Known.Slept(S);
      Assert.That(S.Known, Is.EqualTo(0.3f).Within(1e-5f));
    }

    [Test]
    public void SnitchSetsKnownFloorFromRegularsEvent()
    {
      S.Known = 0.2f;
      var e = new SimEvent(SimEventKind.Note, -1, "old_walt", Known.SnitchNoteId, "snitch", 6000);
      Assert.That(R.Known.OnEvent(S, e), Is.True);
      Assert.That(S.Known, Is.EqualTo(0.6f).Within(1e-5f));
      S.Known = 0.8f;
      R.Known.OnEvent(S, e);
      Assert.That(S.Known, Is.EqualTo(0.8f));
      Assert.That(R.Known.OnEvent(S, SimEvent.Note(0, "note.other")), Is.False);
      S.Known = 0f; R.Known.Snitched(S);
      Assert.That(S.Known, Is.EqualTo(0.6f).Within(1e-5f));
    }

    [Test]
    public void PikeBribeRules()
    {
      var econ = EconomyRules.FromDefs(DefsLoader.Load(Snow.Sim.Tests.Core.TuningTests.ReadData));
      var w = new Wallet(new WalletState { Dirty = 1000, Clean = 400, LimitsDay = 1 }, econ);
      S.Known = 0.9f;
      Wanted(1);
      Assert.That(R.Known.PikeBribe(S, w, 1), Is.EqualTo(BribeResult.Wanted));
      R.Wanted.Clear(S, Q);
      Assert.That(R.Known.PikeBribe(S, w, 1), Is.EqualTo(BribeResult.Ok));
      Assert.That(S.Known, Is.EqualTo(0f));
      Assert.That((w.Dirty, w.Clean), Is.EqualTo((1000L, 250L)));
      S.Known = 0.5f;
      Assert.That(R.Known.PikeBribe(S, w, 1), Is.EqualTo(BribeResult.AlreadyToday));
      Assert.That(R.Known.PikeBribe(S, w, 2), Is.EqualTo(BribeResult.Ok));
      Assert.That(R.Known.PikeBribe(S, w, 3), Is.EqualTo(BribeResult.NotKnown)); // K already 0: no charge
      Assert.That(w.Clean, Is.EqualTo(100L));
      Assert.That(S.LastBribeDay, Is.EqualTo(2));
      S.Known = 0.5f;
      var poor = new Wallet(new WalletState { Dirty = 1000, Clean = 100, LimitsDay = 1 }, econ);
      Assert.That(R.Known.PikeBribe(S, poor, 3), Is.EqualTo(BribeResult.CantAfford)); // dirty cash doesn't count
      Assert.That(R.Known.PikeBribe(S, null, 3), Is.EqualTo(BribeResult.NoWallet));
    }

    [Test]
    public void LegacyModeHasNoEscapeOrKnown()
    {
      var legacy = new PoliceRules(new PoliceTuning());
      var s = new PoliceState { Known = 0.5f };
      var c = s.AddCop(1, new V3(5, 0, 0)); c.Sees = true; c.ClearLine = true;
      legacy.ReportCrime(s, CrimeKind.Gunshot, P(gun: true), null);
      for (int i = 0; i < 200; i++) legacy.Tick(s, Dt, P(), null);
      Assert.That(s.Searching, Is.False);
      Assert.That(s.HideE, Is.EqualTo(0f));
      Assert.That(s.Known, Is.EqualTo(0.5f));
    }

    // ------------------------------------------------------------ simple bots at ★3 (M1-14 targets 30-90 s)

    enum Bot { Indoors, RunFar, StandAtLkp }

    /// <summary>Seconds from the chase start to 0 stars, or -1 after 300 s. One chasing cop. Bot RNG is test-only;
    /// the rules run on the police stream.</summary>
    float Simulate(Bot bot, ulong seed)
    {
      SetUpRules();
      var rng = new Pcg32(seed, 77);
      var cop = Wanted(3);
      cop.Mode = CopMode.Hostile;
      const float dt = 0.1f;
      float t = 0f, chaseLeft = 5f + 10f * rng.Next01(), moveLeft = 0f, spotLeft = 0f;
      V3 me = V3.Zero;
      bool hidden = false;
      while (t < 300f)
      {
        var p = P(pos: me);
        if (chaseLeft > 0f)
        {
          // Chase: the cop keeps 10 m behind with eyes on; the player runs +z.
          chaseLeft -= dt;
          me = new V3(me.X, 0, me.Z + 7.8f * dt);
          p = P(pos: me, sprint: true);
          cop.Pos = new V3(me.X, 0, me.Z - 10f); cop.Facing = new V2(0, 1); cop.ClearLine = true;
          if (chaseLeft <= 0f) { moveLeft = bot == Bot.Indoors ? 4f : bot == Bot.RunFar ? 6f : 0f; hidden = false; }
        }
        else if (spotLeft > 0f)
        {
          // A sweeping cop catches sight from 12 m for a moment, then the chase resumes briefly.
          spotLeft -= dt;
          cop.Pos = new V3(me.X + 12f, 0, me.Z); cop.Facing = new V2(-1, 0); cop.ClearLine = true;
          p = Pose(bot, me, hidden);
          if (spotLeft <= 0f) chaseLeft = 2f + 4f * rng.Next01();
        }
        else if (bot == Bot.StandAtLkp)
        {
          // Cop runs to the LKP at 5.6 m/s; no wall there, so within 8 m he sees the player.
          V2 to = S.Lkp.XZ - cop.Pos.XZ;
          float d = to.Length;
          if (d > 2f) cop.Pos = cop.Pos + new V3(to.X / d * Math.Min(d, 5.6f * dt), 0, to.Z / d * Math.Min(d, 5.6f * dt));
          cop.Facing = (me.XZ - cop.Pos.XZ).Normalized;
          cop.ClearLine = Awareness.Dist(cop.Pos, me) <= 8f;
          p = P(pos: me);
        }
        else
        {
          cop.Pos = new V3(me.X + 25f, 0, me.Z); cop.ClearLine = false; // out of sight, sweeping elsewhere
          if (moveLeft > 0f)
          {
            moveLeft -= dt;
            float speed = bot == Bot.RunFar ? 7.8f : 4.6f;
            me = new V3(me.X, 0, me.Z + speed * dt);
            p = P(pos: me, sprint: bot == Bot.RunFar);
            if (moveLeft <= 0f) hidden = true;
          }
          else p = Pose(bot, me, hidden);
          if (S.Searching && rng.Next01() < (bot == Bot.Indoors ? 0.01f : 0.015f) * dt) spotLeft = 0.7f;
        }
        R.Tick(S, dt, p, null);
        t += dt;
        if (S.StarLevel == 0) return t;
      }
      return -1f;
    }

    static PolicePlayerInput Pose(Bot bot, V3 me, bool hidden)
    {
      var p = new PolicePlayerInput { Pos = me, Still = true };
      if (bot == Bot.Indoors && hidden) p.DoorHideUnseen = true;
      return p;
    }

    static float Median(List<float> v) { v.Sort(); return v[v.Count / 2]; }

    [TestCase(0)]
    [TestCase(1)]
    public void ThreeStarEscapeMedianIs30To90Seconds(int which)
    {
      var bot = which == 0 ? Bot.Indoors : Bot.RunFar;
      var times = new List<float>();
      for (ulong seed = 1; seed <= 200; seed++)
      {
        float s = Simulate(bot, seed);
        Assert.That(s, Is.GreaterThan(0f), bot + " seed " + seed + " never escaped");
        times.Add(s);
      }
      float med = Median(times);
      TestContext.WriteLine($"{bot}: median {med:0.0} s, p10 {times[20]:0.0}, p90 {times[180]:0.0}");
      Assert.That(med, Is.InRange(30f, 90f));
    }

    [Test]
    public void StandingAtTheLkpNeverEscapes()
    {
      for (ulong seed = 1; seed <= 20; seed++) Assert.That(Simulate(Bot.StandAtLkp, seed), Is.EqualTo(-1f), "seed " + seed);
    }
  }
}
