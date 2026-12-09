// M1-09 review (qa-lead, test owner): adversarial tests for Escape (LKP, grace, hide progress, modifiers,
// re-sight halving, one star at a time, outfit bonus) and Known (fade, peak, snitch floor, sleep, Pike's fee),
// plus an independent multi-cop sweep bot for the ★3 30-90 s band, closed-form checks and determinism.
// Checked against GAME_PLAN 9.3 / 9.4, docs/studio/wave3/M1-14.md and Data/police.json.
using System;
using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using Snow.Sim.Police;
using Snow.Sim.Save;

namespace Snow.Sim.Tests.PolicePerceptionSuite
{
  public class EscapeReviewTests : PerceptionFixture
  {
    // ------------------------------------------------------------ helpers

    /// <summary>★<paramref name="stars"/> given by a seeing cop (id 1) 10 m along +x of the origin.</summary>
    CopRecord MakeWanted(int stars)
    {
      var c = Cop(1, 10f);
      var trig = stars >= 3 ? StarTrigger.ShotCopInSight : stars == 2 ? StarTrigger.PunchAnyone : StarTrigger.ResistSearch;
      R.Awareness.UpdateSight(S, P());
      R.Wanted.RaiseFloor(S, trig, P(), Q);
      Assert.That(S.StarLevel, Is.EqualTo(stars));
      return c;
    }

    /// <summary>Wanted at ★stars, line broken, grace elapsed: Searching with the LKP at the origin.</summary>
    CopRecord Searching(int stars)
    {
      var c = MakeWanted(stars);
      c.ClearLine = false;
      c.Pos = new V3(60, 0, 0); // out of the 10 m "unseeing cop near" range
      Run(0.6f, P());
      Assert.That(S.Searching, Is.True);
      Assert.That(S.Lkp, Is.EqualTo(V3.Zero));
      return c;
    }

    static void Show(CopRecord c, float x) { c.Pos = new V3(x, 0, 0); c.Facing = new V2(-1, 0); c.ClearLine = true; }
    static V3 At(V2 v) => new V3(v.X, 0, v.Z);
    static PolicePlayerInput With(PolicePlayerInput p, bool alley = false, bool door = false, bool still = false)
    { p.InAlley = alley; p.DoorHideUnseen = door; p.Still = still; return p; }

    // ------------------------------------------------------------ LKP and grace

    [Test]
    public void Grace_IsContinuous_ABlinkOfSightRestartsIt()
    {
      var c = MakeWanted(2);
      c.ClearLine = false;
      Run(0.4f, P());
      c.ClearLine = true; R.Tick(S, Dt, P(), Q); // one frame of sight
      c.ClearLine = false;
      Run(0.4f, P());
      Assert.That(S.Searching, Is.False, "0.4 + 0.4 s of broken sight must not add up to the 0.5 s grace");
      Run(0.15f, P());
      Assert.That(S.Searching, Is.True);
    }

    [Test]
    public void NoHideProgress_DuringChaseOrGrace()
    {
      var c = MakeWanted(3);
      Run(5f, P());
      Assert.That(S.HideE, Is.EqualTo(0f));
      c.ClearLine = false;
      Run(0.45f, P(pos: new V3(0, 0, 3)));
      Assert.That(S.Searching, Is.False);
      Assert.That(S.HideE, Is.EqualTo(0f));
    }

    [Test]
    public void Lkp_FrozenWhileSearching_JumpsToPlayerOnResight_AndFollowsAgain()
    {
      var c = Searching(2);
      Run(3f, P(pos: new V3(0, 0, 12)));
      Assert.That(S.Lkp, Is.EqualTo(V3.Zero), "the ghost must not follow a hidden player");
      c.Pos = new V3(5, 0, 12); c.Facing = new V2(-1, 0); c.ClearLine = true; // 5 m: instant re-sight
      R.Tick(S, Dt, P(pos: new V3(0, 0, 12)), Q);
      Assert.That(S.Searching, Is.False);
      Assert.That(S.Lkp, Is.EqualTo(new V3(0, 0, 12)));
      R.Tick(S, Dt, P(pos: new V3(0, 0, 13)), Q);
      Assert.That(S.Lkp, Is.EqualTo(new V3(0, 0, 13)));
    }

    [Test]
    public void SearchAreaEvents_ShrinkWithEachStar()
    {
      Searching(3);
      var radii = new List<int>();
      foreach (var e in Drain()) if (e.Kind == SimEventKind.SearchArea) radii.Add(e.Value);
      Run(28f + 0.2f, P());
      Run(18f + 0.2f, P());
      foreach (var e in Drain()) if (e.Kind == SimEventKind.SearchArea) radii.Add(e.Value);
      Assert.That(radii, Is.EqualTo(new[] { 45, 35, 25 }));
      Assert.That(S.StarLevel, Is.EqualTo(1));
    }

    [Test]
    public void BeyondRadius_UsesTheCurrentStarsRadius_StrictlyBeyond()
    {
      S.StarLevel = 3; S.Lkp = V3.Zero;
      Assert.That(R.Escape.Multiplier(S, P(pos: new V3(30, 0, 0))), Is.EqualTo(1f));
      Assert.That(R.Escape.Multiplier(S, P(pos: new V3(45, 0, 0))), Is.EqualTo(1f));
      Assert.That(R.Escape.Multiplier(S, P(pos: new V3(45.2f, 0, 0))), Is.EqualTo(1.5f).Within(1e-5f));
      S.StarLevel = 1; // radius 25 after two drops: the same spot is now beyond it
      Assert.That(R.Escape.Multiplier(S, P(pos: new V3(30, 0, 0))), Is.EqualTo(1.5f).Within(1e-5f));
    }

    // ------------------------------------------------------------ re-sight

    [Test]
    public void TwoShortSightings_DoNotAddUpToAResight_AndNoProgressWhileSeen()
    {
      var c = Searching(3);
      Run(4f, P());
      float e = S.HideE;
      Show(c, 15f);
      Run(0.3f, P());
      Assert.That(S.HideE, Is.EqualTo(e), "no progress while a cop has eyes on you");
      c.ClearLine = false;
      R.Tick(S, Dt, P(), Q);
      float e2 = S.HideE;
      Assert.That(e2, Is.GreaterThan(e));
      Show(c, 15f);
      Run(0.3f, P());
      Assert.That(S.Searching, Is.True, "0.3 s + 0.3 s with a gap is not a continuous 0.5 s");
      Assert.That(S.HideE, Is.EqualTo(e2));
      Assert.That(S.StarLevel, Is.EqualTo(3));
    }

    [Test]
    public void RepeatedResights_HalveEachTime_NeverZero_StarsStay()
    {
      var c = Searching(3);
      Run(16f, P());
      float e = S.HideE;
      Assert.That(e, Is.GreaterThan(15f));
      for (int i = 0; i < 4; i++)
      {
        Show(c, 6f);
        R.Tick(S, Dt, P(), Q);
        Assert.That(S.Searching, Is.False);
        Assert.That(S.HideE, Is.EqualTo(e * 0.5f).Within(1e-4f), "re-sight " + i);
        Assert.That(S.HideE, Is.GreaterThan(0f));
        Assert.That(S.StarLevel, Is.EqualTo(3));
        e = S.HideE;
        c.ClearLine = false;
        Run(0.5f, P()); // grace: no progress
        Assert.That(S.HideE, Is.EqualTo(e));
        R.Tick(S, Dt, P(), Q); // searching again
        Assert.That(S.Searching, Is.True);
        e = S.HideE;
      }
    }

    [Test]
    public void InstantResight_AtEightMetres_NotBeyond()
    {
      var c = Searching(2);
      Run(2f, P());
      Show(c, 8f);
      R.Tick(S, Dt, P(), Q);
      Assert.That(S.Searching, Is.False, "8 m is 'within 8 m'");

      SetUpRules();
      c = Searching(2);
      Run(2f, P());
      Show(c, 8.5f);
      R.Tick(S, Dt, P(), Q);
      Assert.That(S.Searching, Is.True, "8.5 m needs the full 0.5 s");
      Run(0.5f, P());
      Assert.That(S.Searching, Is.False);
    }

    [Test]
    public void DownCop_InFullView_NeitherResightsNorSlowsYou()
    {
      var c = Searching(1);
      c.Mode = CopMode.Down; Show(c, 4f);
      Run(10f / 1f + 0.2f, P());
      Assert.That(S.StarLevel, Is.EqualTo(0), "a KO'd cop is not a witness and not an 'unseeing cop near'");
    }

    // ------------------------------------------------------------ one star at a time

    [Test]
    public void HugeFrame_DropsOnlyOneStar_AndResetsE()
    {
      Searching(3);
      R.Tick(S, 1000f, P(), Q);
      Assert.That(S.StarLevel, Is.EqualTo(2));
      Assert.That(S.HideE, Is.EqualTo(0f));
      Assert.That(S.Searching, Is.True);
      R.Tick(S, 1000f, P(), Q);
      Assert.That(S.StarLevel, Is.EqualTo(1));
      R.Tick(S, 20f, P(), Q);
      Assert.That(S.StarLevel, Is.EqualTo(0));
      // Known.Tick runs in the same frame after the clear, so this frame's dt already fades K (advisory A2).
      Assert.That(S.Known, Is.EqualTo(0.9f - 0.0025f * 20f).Within(1e-3f));
    }

    [Test]
    public void OutfitOverflow_DropsOneStar_AndDoesNotCarryOver()
    {
      Searching(3);
      // Force E far past T(3) as if the bonus were stacked; only one star may go and E resets to 0.
      S.HideE = 3f * 28f;
      R.Tick(S, Dt, P(), Q);
      Assert.That(S.StarLevel, Is.EqualTo(2));
      Assert.That(S.HideE, Is.EqualTo(0f));
    }

    // ------------------------------------------------------------ standing at the LKP

    /// <summary>Player stays where sight broke (crouched and still, even in an alley: the best standing multiplier).
    /// Cops run to the LKP at 5.6 m/s; within 8 m with a clear line they see him. Never escapes in 300 s.</summary>
    [TestCase(20f, 0f, false)]
    [TestCase(30f, 90f, true)]
    [TestCase(40f, 200f, true)]
    [TestCase(15f, 315f, false)]
    public void StandingAtTheLkp_NeverEscapes(float copDist, float angleDeg, bool alley)
    {
      var c = Searching(3);
      double a = angleDeg * Math.PI / 180.0;
      var me = new V3(0.5f, 0, -0.5f); // a step from the ghost, no more
      c.Pos = new V3((float)(copDist * Math.Cos(a)), 0, (float)(copDist * Math.Sin(a)));
      var p = With(P(crouch: true, pos: me), alley: alley, still: true);
      for (float t = 0; t < 300f; t += Dt)
      {
        V2 to = S.Lkp.XZ - c.Pos.XZ;
        float d = to.Length;
        if (d > 1.5f) { V2 step = to.Normalized * Math.Min(d, 5.6f * Dt); c.Pos = c.Pos + At(step); }
        c.Facing = (me.XZ - c.Pos.XZ).Normalized;
        c.ClearLine = Awareness.Dist(c.Pos, me) <= 8f;
        R.Tick(S, Dt, p, Q);
        Assert.That(S.StarLevel, Is.EqualTo(3), "dropped a star at t=" + t.ToString("0.0"));
      }
    }

    // ------------------------------------------------------------ modifiers through Tick

    [Test]
    public void AlleyCrouchedStill_ClearsOneStarIn_T_Over_1_95()
    {
      Searching(1);
      var p = With(P(crouch: true), alley: true, still: true);
      Run(10f / 1.95f - 0.15f, p);
      Assert.That(S.StarLevel, Is.EqualTo(1));
      Run(0.3f, p);
      Assert.That(S.StarLevel, Is.EqualTo(0));
    }

    [Test]
    public void DoorHide_ClearsTwoStarsLevelIn_T_Over_1_6()
    {
      Searching(2);
      var p = With(P(), door: true, still: true);
      Run(18f / 1.6f - 0.15f, p);
      Assert.That(S.StarLevel, Is.EqualTo(2));
      Run(0.3f, p);
      Assert.That(S.StarLevel, Is.EqualTo(1));
    }

    [Test]
    public void CrouchStill_NeedsBoth()
    {
      S.StarLevel = 2; S.Lkp = V3.Zero;
      Assert.That(R.Escape.Multiplier(S, P(crouch: true)), Is.EqualTo(1f));
      Assert.That(R.Escape.Multiplier(S, With(P(), still: true)), Is.EqualTo(1f));
      Assert.That(R.Escape.Multiplier(S, With(P(crouch: true), still: true)), Is.EqualTo(1.3f).Within(1e-5f));
    }

    [Test]
    public void EveryM1Bonus_Stacked_ClampsAtThree()
    {
      S.StarLevel = 3; S.Lkp = V3.Zero;
      var p = With(P(crouch: true, pos: new V3(60, 0, 0)), alley: true, door: true, still: true); // 4.68 raw
      Assert.That(R.Escape.Multiplier(S, p), Is.EqualTo(3f));
    }

    [Test]
    public void UnseeingCopNear_EdgeAt10m_IgnoresDownAndRaidCops()
    {
      S.StarLevel = 2; S.Lkp = V3.Zero;
      var c = S.AddCop(7, new V3(10, 0, 0)); c.Sees = false;
      Assert.That(R.Escape.Multiplier(S, P()), Is.EqualTo(0.5f).Within(1e-5f), "10 m is within 10 m");
      c.Pos = new V3(10.2f, 0, 0);
      Assert.That(R.Escape.Multiplier(S, P()), Is.EqualTo(1f));
      c.Pos = new V3(3, 0, 0); c.Mode = CopMode.Down;
      Assert.That(R.Escape.Multiplier(S, P()), Is.EqualTo(1f));
      c.Mode = CopMode.Raid;
      Assert.That(R.Escape.Multiplier(S, P()), Is.EqualTo(1f));
      var c2 = S.AddCop(8, new V3(0, 0, 4)); c2.Sees = false; // two near cops: still one ×0.5
      c.Mode = CopMode.Patrol;
      Assert.That(R.Escape.Multiplier(S, P()), Is.EqualTo(0.5f).Within(1e-5f));
    }

    [Test]
    public void Sprinting_SlowsProgressThroughTick()
    {
      Searching(1);
      var p = P(sprint: true, pos: new V3(0, 0, 5));
      Run(10f / 0.7f - 0.2f, p);
      Assert.That(S.StarLevel, Is.EqualTo(1));
      Run(0.4f, p);
      Assert.That(S.StarLevel, Is.EqualTo(0));
    }

    // ------------------------------------------------------------ outfit bonus

    [Test]
    public void Outfit_UsesCurrentStarsT_OnlyWhileSearching_OnlyUnseen()
    {
      var c = MakeWanted(1);
      float e0 = S.HideE;
      Assert.That(R.Escape.OutfitChanged(S, seen: false), Is.False, "no bonus during the chase");
      Assert.That(S.HideE, Is.EqualTo(e0));
      c.ClearLine = false;
      Run(0.6f, P());
      Assert.That(S.Searching, Is.True);
      float e = S.HideE;
      Assert.That(R.Escape.OutfitChanged(S, seen: true), Is.False);
      Assert.That(S.HideE, Is.EqualTo(e));
      Assert.That(R.Escape.OutfitChanged(S, seen: false), Is.True);
      Assert.That(S.HideE, Is.EqualTo(e + 0.4f * 10f).Within(1e-4f));
    }

    [Test]
    public void Outfit_AtZeroStars_OnlyCutsKnown()
    {
      S.Known = 0.5f;
      Assert.That(R.Escape.OutfitChanged(S, seen: false), Is.False);
      Assert.That(S.HideE, Is.EqualTo(0f));
      Assert.That(S.Known, Is.EqualTo(0.15f).Within(1e-5f));
    }

    /// <summary>F1 (fixed in c42dee2): the 0.4·T bonus used to stack on every change; now once per wanted episode.</summary>
    [Test]
    public void OutfitEscapeBonus_IsOncePerWantedEpisode()
    {
      Searching(3);
      Assert.That(R.Escape.OutfitChanged(S, seen: false), Is.True);
      float e = S.HideE;
      Assert.That(R.Escape.OutfitChanged(S, seen: false), Is.False, "second change in the same wanted episode");
      Assert.That(S.HideE, Is.EqualTo(e));
    }

    /// <summary>F1 fixed: spamming the wardrobe every second no longer clears ★3 fast; it stays inside the 30-90 s band.</summary>
    [Test]
    public void OutfitSpam_NoLongerClearsThreeStarsFast()
    {
      Searching(3);
      float t = 0.6f;
      while (S.StarLevel > 0 && t < 120f)
      {
        for (int i = 0; i < 3; i++) R.Escape.OutfitChanged(S, seen: false);
        R.Tick(S, Dt, P(), Q); t += Dt;
        Run(1f, P()); t += 1f; // walk back to the wardrobe
      }
      TestContext.WriteLine($"outfit spam: ★3 → 0 in {t:0.0} s");
      Assert.That(S.StarLevel, Is.EqualTo(0));
      Assert.That(t, Is.InRange(30f, 90f));
    }

    /// <summary>The bonus is available again in the next wanted episode, even one that starts in the very next
    /// frame after a clear (before Escape.Tick has seen the 0 stars).</summary>
    [Test]
    public void OutfitBonus_ResetsForTheNextEpisode_EvenImmediately()
    {
      var c = Searching(1);
      Assert.That(R.Escape.OutfitChanged(S, seen: false), Is.True);
      Run(10f, P());
      Assert.That(S.StarLevel, Is.EqualTo(0));
      // A new crime right after the clear, before any further tick.
      Show(c, 10f);
      R.Awareness.UpdateSight(S, P());
      R.Wanted.RaiseFloor(S, StarTrigger.ResistSearch, P(), Q);
      Assert.That(S.StarLevel, Is.EqualTo(1));
      c.ClearLine = false; c.Pos = new V3(60, 0, 0);
      Run(0.6f, P());
      Assert.That(S.Searching, Is.True);
      Assert.That(R.Escape.OutfitChanged(S, seen: false), Is.True, "new episode: the bonus is available again");
    }

    [Test]
    public void Pike_AtKnownZero_ChargesNothing_AndKeepsTheDay()
    {
      var w = MakeWallet(0, 500);
      S.Known = 0f;
      Assert.That(R.Known.PikeBribe(S, w, 3), Is.EqualTo(BribeResult.NotKnown));
      Assert.That(w.Clean, Is.EqualTo(500L));
      Assert.That(S.LastBribeDay, Is.EqualTo(-1));
      S.Known = 0.4f;
      Assert.That(R.Known.PikeBribe(S, w, 3), Is.EqualTo(BribeResult.Ok));
      Assert.That(w.Clean, Is.EqualTo(350L));
    }

    // ------------------------------------------------------------ Known

    [Test]
    public void KnownFade_Point9To0_InSixMinutes()
    {
      S.Known = 0.9f;
      Run(359f, P());
      Assert.That(S.Known, Is.GreaterThan(0f));
      Assert.That(S.Known, Is.LessThan(0.01f));
      Run(2f, P());
      Assert.That(S.Known, Is.EqualTo(0f));
      Run(5f, P());
      Assert.That(S.Known, Is.EqualTo(0f), "never negative");
    }

    [Test]
    public void KnownDoesNotFade_WhileSearching()
    {
      S.Known = 0.6f;
      Searching(1);
      float k = S.Known;
      Run(5f, P());
      Assert.That(S.StarLevel, Is.EqualTo(1));
      Assert.That(S.Known, Is.EqualTo(k));
    }

    [Test]
    public void Known_UsesEpisodePeak_AndPeakResetsNextEpisode()
    {
      var c = Searching(3);
      Run(28.2f, P());
      Assert.That(S.StarLevel, Is.EqualTo(2));
      Run(18.2f + 10.2f, P());
      Assert.That(S.StarLevel, Is.EqualTo(0));
      Assert.That(S.Known, Is.EqualTo(0.9f).Within(0.005f));
      Assert.That(S.PeakStars, Is.EqualTo(0));

      // New ★1 episode much later: K = max(faded K, 0.5), not 0.9 again.
      S.Known = 0.2f;
      S.Cops.Clear();
      Searching(1);
      Run(10.2f, P());
      Assert.That(S.StarLevel, Is.EqualTo(0));
      Assert.That(S.Known, Is.EqualTo(0.5f).Within(0.005f));
    }

    [Test]
    public void Known_PeakCountsAStarRiseMidEpisode()
    {
      var c = Searching(1);
      Show(c, 6f); R.Tick(S, Dt, P(), Q); // re-sighted
      R.Wanted.RaiseFloor(S, StarTrigger.PunchAnyone, P(), Q);
      Assert.That(S.StarLevel, Is.EqualTo(2));
      c.ClearLine = false; c.Pos = new V3(60, 0, 0);
      Run(0.6f + 18.2f + 10.2f, P());
      Assert.That(S.StarLevel, Is.EqualTo(0));
      Assert.That(S.Known, Is.EqualTo(0.7f).Within(0.005f)); // minus a few frames of fade after the clear
    }

    [Test]
    public void SnitchFloor_Point6_FromDataAndEvent_ClampedAndRaisesOnly()
    {
      var defs = DefsLoader.Load(Snow.Sim.Tests.Core.TuningTests.ReadData);
      Assert.That(defs.Data.Float("customers.snitch.knownFloor", -1f), Is.EqualTo(0.6f).Within(1e-6f));
      S.Known = 0f;
      R.Known.OnEvent(S, new SimEvent(SimEventKind.Note, -1, "brenda", Known.SnitchNoteId, "snitch", 0)); // no bp → data floor
      Assert.That(S.Known, Is.EqualTo(0.6f).Within(1e-5f));
      R.Known.OnEvent(S, new SimEvent(SimEventKind.Note, -1, "brenda", Known.SnitchNoteId, "snitch", 4000));
      Assert.That(S.Known, Is.EqualTo(0.6f).Within(1e-5f), "a lower floor never lowers K");
      R.Known.OnEvent(S, new SimEvent(SimEventKind.Note, -1, "brenda", Known.SnitchNoteId, "snitch", 25000));
      Assert.That(S.Known, Is.EqualTo(1f), "clamped to 1");
      // While wanted the floor still applies, and K does not fade until W = 0.
      S.Known = 0.1f;
      MakeWanted(1);
      R.Known.Snitched(S);
      Run(2f, P());
      Assert.That(S.Known, Is.EqualTo(0.6f).Within(1e-5f));
    }

    [Test]
    public void SnitchAfterFade_FadesAgainFromPoint6()
    {
      S.Known = 0f;
      R.Known.Snitched(S);
      Run(40f, P());
      Assert.That(S.Known, Is.EqualTo(0.6f - 0.1f).Within(1e-3f));
    }

    [Test]
    public void Sleep_HalvesKnown_ZeroStaysZero()
    {
      S.Known = 0f; R.Known.Slept(S);
      Assert.That(S.Known, Is.EqualTo(0f));
      S.Known = 0.9f; R.Known.Slept(S); R.Known.Slept(S);
      Assert.That(S.Known, Is.EqualTo(0.225f).Within(1e-5f));
    }

    // ------------------------------------------------------------ Pike's fee

    Wallet MakeWallet(long dirty, long clean)
    {
      var econ = EconomyRules.FromDefs(DefsLoader.Load(Snow.Sim.Tests.Core.TuningTests.ReadData));
      return new Wallet(new WalletState { Dirty = dirty, Clean = clean, LimitsDay = 1 }, econ);
    }

    [Test]
    public void Pike_RefusalsNeverTakeMoney_OrUseTheDay()
    {
      var w = MakeWallet(500, 149);
      S.Known = 0.9f;
      Assert.That(R.Known.PikeBribe(S, w, 4), Is.EqualTo(BribeResult.CantAfford));
      Assert.That((w.Dirty, w.Clean), Is.EqualTo((500L, 149L)), "$149 clean + dirty is not enough");
      Assert.That(S.Known, Is.EqualTo(0.9f));
      Assert.That(S.LastBribeDay, Is.EqualTo(-1), "a failed payment must not use up today's filing");

      var w2 = MakeWallet(0, 150);
      MakeWanted(2);
      Assert.That(R.Known.PikeBribe(S, w2, 4), Is.EqualTo(BribeResult.Wanted));
      Assert.That(w2.Clean, Is.EqualTo(150L));
      R.Wanted.Clear(S, Q);
      Q.Clear();
      Assert.That(R.Known.PikeBribe(S, w2, 4, Q), Is.EqualTo(BribeResult.Ok));
      Assert.That(w2.Clean, Is.EqualTo(0L), "exactly $150 clean");
      Assert.That(S.Known, Is.EqualTo(0f));
      Assert.That(Drain().Exists(e => e.Text == "note.pikeFiled" && e.Value == 150), Is.True);

      var w3 = MakeWallet(0, 1000);
      S.Known = 0.7f;
      Assert.That(R.Known.PikeBribe(S, w3, 4), Is.EqualTo(BribeResult.AlreadyToday));
      Assert.That(w3.Clean, Is.EqualTo(1000L));
      Assert.That(S.Known, Is.EqualTo(0.7f));
    }

    [Test]
    public void Pike_WhileSearching_IsRefused()
    {
      Searching(1);
      S.Known = 0.5f;
      var w = MakeWallet(0, 500);
      Assert.That(R.Known.PikeBribe(S, w, 1), Is.EqualTo(BribeResult.Wanted));
      Assert.That(w.Clean, Is.EqualTo(500L));
    }

    // ------------------------------------------------------------ closed form (no cops at all)

    /// <summary>Seconds from Searching to 0 stars with no cops: sum(T)/clamp(mul). The fastest a habit can
    /// ever go; the EscapeLab "time with no cops" row uses the same formula.</summary>
    [TestCase(false, true, false, false, 1.6f)]  // door-hide inside the radius
    [TestCase(false, false, true, true, 1.95f)]  // alley crouched still inside the radius
    [TestCase(true, false, false, false, 1.5f)]  // beyond the radius, standing
    public void NoCops_ThreeToZero_MatchesClosedForm(bool far, bool door, bool alley, bool crouchStill, float mul)
    {
      Searching(3);
      S.Cops.Clear();
      var p = With(P(crouch: crouchStill, pos: far ? new V3(0, 0, 50) : new V3(0, 0, 5)), alley: alley, door: door, still: crouchStill || door || far);
      float t = 0f;
      while (S.StarLevel > 0 && t < 200f) { R.Tick(S, Dt, p, Q); t += Dt; }
      float expect = (28f + 18f + 10f) / mul;
      TestContext.WriteLine($"mul {mul}: {t:0.00} s (expect {expect:0.00})");
      Assert.That(t, Is.EqualTo(expect).Within(0.2f));
    }

    // ------------------------------------------------------------ independent sweep bot at ★3

    public enum Habit { Indoors, RunFar, StandAtLkp }

    /// <summary>
    /// Independent of EscapeLab and of the builder's bot. Open ground; a building/street occluder model: a clear line
    /// only within <c>SightLineM</c> (indoors: never). Four cops: while the chase is live they run at the player
    /// (some cop perceives him); while Searching each runs to the LKP and then sweeps random points inside the
    /// current search radius at search speed. Cops face where they walk. The player flees away from the nearest cop,
    /// then follows the habit (indoors: sprint 6-15 m to a door, door-hide; run far: sprint to radius + 8 m, stand); after a re-sight he flees again and re-plans. Returns seconds to 0 stars or -1.
    /// </summary>
    float Sweep(Habit habit, ulong seed, StringBuilder trace = null)
    {
      SetUpRules();
      var rng = new Pcg32(seed, 911);
      const float dt = 0.1f, SightLineM = 16f;
      var me = V3.Zero;
      double a0 = rng.Next01() * Math.PI * 2;
      var c0 = S.AddCop(1, new V3((float)(12 * Math.Cos(a0)), 0, (float)(12 * Math.Sin(a0))), CopMode.Patrol);
      c0.Facing = (me.XZ - c0.Pos.XZ).Normalized; c0.ClearLine = true;
      for (int i = 2; i <= 4; i++)
      {
        double a = rng.Next01() * Math.PI * 2; float r = 35f + 30f * rng.Next01();
        var c = S.AddCop(i, new V3((float)(r * Math.Cos(a)), 0, (float)(r * Math.Sin(a))), CopMode.Patrol);
        c.Facing = new V2(1, 0);
      }
      R.Awareness.UpdateSight(S, P(pos: me));
      R.Wanted.RaiseFloor(S, StarTrigger.ShotCopInSight, P(pos: me), Q);
      Assert.That(S.StarLevel, Is.EqualTo(3));

      var sweepTo = new V2[S.Cops.Count];
      var reachedLkp = new bool[S.Cops.Count];
      bool planned = false, hidden = false; V2 goal = V2.Zero;
      float t = 0f;
      while (t < 300f)
      {
        // ---- player
        V2 nearest = S.Cops[0].Pos.XZ; float nd = float.MaxValue;
        foreach (var c in S.Cops) { float d = (c.Pos.XZ - me.XZ).Length; if (d < nd) { nd = d; nearest = c.Pos.XZ; } }
        PolicePlayerInput p;
        if (!S.Searching)
        {
          planned = false; hidden = false;
          V2 away = (me.XZ - nearest).Normalized; if (away.SqrLength < 0.5f) away = V2.UnitX;
          me = me + At(away * (7.8f * dt));
          p = P(pos: me, sprint: true);
        }
        else
        {
          if (!planned)
          {
            planned = true;
            V2 away = (me.XZ - nearest).Normalized; if (away.SqrLength < 0.5f) away = V2.UnitX;
            if (habit == Habit.Indoors)
            {
              double side = (rng.Next01() < 0.5f ? 1 : -1) * Math.PI / 2 * rng.Next01();
              float dist = 6f + 9f * rng.Next01(); // the nearest door, ducked into at a sprint
              var dir = new V2((float)(away.X * Math.Cos(side) - away.Z * Math.Sin(side)), (float)(away.X * Math.Sin(side) + away.Z * Math.Cos(side)));
              goal = me.XZ + dir * dist;
            }
            else if (habit == Habit.RunFar) goal = S.Lkp.XZ + away * (T.SearchRadius(3) + 8f);
            else goal = me.XZ;
          }
          V2 to = goal - me.XZ; float d = to.Length;
          bool sprint = habit != Habit.StandAtLkp;
          float speed = sprint ? 7.8f : 4.6f;
          if (d > 0.2f) { me = me + At(to.Normalized * Math.Min(d, speed * dt)); p = P(pos: me, sprint: sprint); }
          else
          {
            if (habit == Habit.Indoors) hidden = true;
            p = With(P(pos: me, crouch: habit == Habit.StandAtLkp), door: hidden, still: true);
          }
        }

        // ---- cops (fairness: they move on what they perceive; while Searching only on the LKP)
        for (int i = 0; i < S.Cops.Count; i++)
        {
          var c = S.Cops[i];
          V2 target; float speed;
          if (!S.Searching) { target = me.XZ; speed = 5.6f; reachedLkp[i] = false; sweepTo[i] = V2.Zero; }
          else if (!reachedLkp[i])
          {
            target = S.Lkp.XZ; speed = 5.6f;
            if ((c.Pos.XZ - target).Length < 2f) { reachedLkp[i] = true; sweepTo[i] = PickSweep(rng); }
          }
          else
          {
            if ((c.Pos.XZ - sweepTo[i]).Length < 1.5f) sweepTo[i] = PickSweep(rng);
            target = sweepTo[i]; speed = 4.5f;
          }
          V2 to = target - c.Pos.XZ; float d = to.Length;
          if (d > 0.3f) { V2 dir = to / d; c.Pos = c.Pos + At(dir * Math.Min(d, speed * dt)); c.Facing = dir; }
          c.ClearLine = !hidden && Awareness.Dist(c.Pos, me) <= SightLineM;
        }

        R.Tick(S, dt, p, Q);
        t += dt;
        if (trace != null)
          trace.Append(t.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)).Append(' ')
               .Append(S.StarLevel).Append(S.Searching ? 'S' : 'C').Append(' ').Append(S.HideE.ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append('\n');
        if (S.StarLevel == 0) return t;
      }
      return -1f;

      V2 PickSweep(Pcg32 r)
      {
        double a = r.Next01() * Math.PI * 2; float rad = T.SearchRadius(S.StarLevel) * (float)Math.Sqrt(r.Next01());
        return S.Lkp.XZ + new V2((float)(rad * Math.Cos(a)), (float)(rad * Math.Sin(a)));
      }
    }

    [TestCase(Habit.Indoors)]
    [TestCase(Habit.RunFar)]
    public void IndependentSweepBot_ThreeStarMedian_30To90s(Habit habit)
    {
      var times = new List<float>(); int never = 0;
      for (ulong seed = 1; seed <= 150; seed++) { float s = Sweep(habit, seed); if (s < 0) never++; else times.Add(s); }
      times.Sort();
      float med = times.Count > 0 ? times[times.Count / 2] : -1f;
      TestContext.WriteLine($"{habit}: escaped {times.Count}/150, median {med:0.0} s, p10 {times[times.Count / 10]:0.0}, p90 {times[times.Count * 9 / 10]:0.0}");
      Assert.That(never, Is.LessThanOrEqualTo(150 / 20), "at least 95% escape");
      Assert.That(med, Is.InRange(30f, 90f));
    }

    [Test]
    public void IndependentSweepBot_StandAtLkp_NeverEscapes()
    {
      for (ulong seed = 1; seed <= 40; seed++) Assert.That(Sweep(Habit.StandAtLkp, seed), Is.EqualTo(-1f), "seed " + seed);
    }

    // ------------------------------------------------------------ determinism

    [Test]
    public void SameSeed_SameTrace()
    {
      var a = new StringBuilder(); var b = new StringBuilder();
      float ta = Sweep(Habit.RunFar, 42, a);
      float tb = Sweep(Habit.RunFar, 42, b);
      Assert.That(tb, Is.EqualTo(ta));
      Assert.That(b.ToString(), Is.EqualTo(a.ToString()));
    }

    [Test]
    public void SaveRoundTrip_MidSearch_ContinuesIdentically()
    {
      GameDefs defs = DefsLoader.Load(Snow.Sim.Tests.Core.TuningTests.ReadData);
      var econ = EconomyRules.FromDefs(null);
      var g1 = GameState.NewGame(77UL, null, econ);
      var r1 = PoliceRules.ForM1(defs, new SimRandom(Seed).Police);
      var r2 = PoliceRules.ForM1(defs, new SimRandom(Seed).Police);
      var s1 = g1.Police;
      var c = s1.AddCop(1, new V3(10, 0, 0)); c.Facing = new V2(-1, 0); c.ClearLine = true;
      r1.Awareness.UpdateSight(s1, P());
      r1.Wanted.RaiseFloor(s1, StarTrigger.ShotCopInSight, P(), null);
      c.ClearLine = false;
      s1.Known = 0.3f; s1.OutfitUsedThisEpisode = true; s1.LastBribeDay = 2;
      var prefix = With(P(pos: new V3(0, 0, 4)), alley: true);
      for (int i = 0; i < 300; i++) { r1.Tick(s1, Dt, prefix, null); r2.Tick(new PoliceState(), Dt, prefix, null); } // keep r2's RNG in step
      Assert.That(s1.Searching, Is.True); Assert.That(s1.HideE, Is.GreaterThan(0f));

      string text = SaveCodec.Write(SaveCodec.Capture(g1), out string err, pretty: false);
      Assert.That(err, Is.Null);
      LoadResult lr = SaveCodec.Load(text);
      Assert.That(lr.Ok, Is.True, lr.Detail);
      var s2 = lr.Data.State.Police;
      Assert.That((s2.Searching, s2.Lkp, s2.HideE, s2.PeakStars, s2.EscapeUnseenT, s2.ResightT, s2.OutfitUsedThisEpisode, s2.LastBribeDay, s2.Known),
                  Is.EqualTo((s1.Searching, s1.Lkp, s1.HideE, s1.PeakStars, s1.EscapeUnseenT, s1.ResightT, s1.OutfitUsedThisEpisode, s1.LastBribeDay, s1.Known)));

      var rest = With(P(pos: new V3(0, 0, 60)), still: true);
      var tr1 = new StringBuilder(); var tr2 = new StringBuilder();
      for (int i = 0; i < 1200; i++)
      {
        r1.Tick(s1, Dt, rest, null); r2.Tick(s2, Dt, rest, null);
        tr1.Append(s1.StarLevel).Append(s1.Searching).Append(s1.HideE.ToString("R")).Append(s1.Known.ToString("R")).Append(';');
        tr2.Append(s2.StarLevel).Append(s2.Searching).Append(s2.HideE.ToString("R")).Append(s2.Known.ToString("R")).Append(';');
      }
      Assert.That(tr2.ToString(), Is.EqualTo(tr1.ToString()));
      Assert.That(s1.StarLevel, Is.EqualTo(0));
      Assert.That(s1.Known, Is.GreaterThan(0.75f)); // 0.9 on clear, then fading
    }
  }
}
