// M1-08 review (qa-lead, test owner): adversarial tests for the M1 police perception rules against
// GAME_PLAN 9.1-9.2, 5.2 and police.json. Done bar (ROADMAP): LOS required for every star; act-rate
// tests; search find-chance table. Tests marked [Ignore("M1-08 Fx ...")] describe required fixes listed
// in docs/studio/wave3/M1-08.md: the fix owner removes the Ignore when the fix lands.
using System;
using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using Snow.Sim.Police;
using Snow.Sim.Tests.Core;

namespace Snow.Sim.Tests.PolicePerceptionSuite
{
  public class PerceptionReviewTests : PerceptionFixture
  {
    // ------------------------------------------------------------------ helpers

    static PolicePlayerInput In(V3 pos = default, bool product = false, bool inHand = false, bool gun = false,
                                bool aiming = false, V2 aimDir = default, bool sprint = false, bool crouch = false,
                                bool trespass = false, bool lightsOut = false) =>
      new PolicePlayerInput
      {
        Pos = pos, HasProduct = product || inHand, ProductInHand = inHand, GunInHand = gun || aiming,
        Aiming = aiming, AimDir = aimDir, Sprinting = sprint, Crouched = crouch, Trespassing = trespass, LightsOut = lightsOut,
      };

    static V3 OnCircle(float d, float deg)
    {
      double a = deg * Math.PI / 180.0;
      return new V3((float)(d * Math.Cos(a)), 0f, (float)(d * Math.Sin(a)));
    }

    static V2 Toward(V3 from, V3 to) => (to.XZ - from.XZ).Normalized;

    static int MaxStarsEvent(List<SimEvent> ev)
    {
      int m = 0;
      foreach (var e in ev) if (e.Kind == SimEventKind.StarsChanged && e.Value > m) m = e.Value;
      return m;
    }

    sealed class CountingRng : IRandom
    {
      readonly IRandom _inner;
      public int Draws;
      public CountingRng(IRandom inner) { _inner = inner; }
      public float Next01() { Draws++; return _inner.Next01(); }
      public int Range(int minIncl, int maxExcl) { Draws++; return _inner.Range(minIncl, maxExcl); }
    }

    // Everything a cop without LOS could be shown, at one cop position. Returns stars reached.
    int ThrowEverythingAt(V3 copPos, V2 facing, bool clearLine, float known)
    {
      var s = new PoliceState { Known = known };
      var q = new EventQueue();
      var c = s.AddCop(1, copPos, CopMode.Patrol);
      c.Facing = facing; c.ClearLine = clearLine; c.WallsToPlayer = 0;
      c.Awareness = T.MeterMax; // already full
      var p = In(inHand: true, aiming: true, aimDir: Toward(V3.Zero, copPos).Length > 0 ? Toward(V3.Zero, copPos) : V2.UnitX,
                 sprint: true, trespass: true, lightsOut: true);
      for (int i = 0; i < 20; i++) R.Tick(s, Dt, p, q);
      R.ReportDeal(s, p, q);
      foreach (CrimeKind k in Enum.GetValues(typeof(CrimeKind)))
      {
        R.ReportCrime(s, k, p, q);
        R.ReportCrime(s, k, p, q, victimCopId: 1);
      }
      R.ReportSound(s, SoundKind.Gunshot, V3.Zero, null);
      R.CallerInvestigate(s, V3.Zero, q);
      for (int i = 0; i < 40; i++) R.Tick(s, Dt, p, q);
      var ev = new List<SimEvent>(); q.Drain(ev);
      Assert.That(c.Mode, Is.Not.EqualTo(CopMode.Search).And.Not.EqualTo(CopMode.Hostile),
        $"cop at {copPos.X:0.##},{copPos.Z:0.##} without LOS turned {c.Mode}");
      return Math.Max(s.StarLevel, MaxStarsEvent(ev));
    }

    // ------------------------------------------------------------------ LOS: no star without it

    static readonly float[] Distances = { 0f, 0.5f, 1f, 1.9f, 2.99f, 3f, 3.01f, 5f, 8f, 10f, 13.9f, 19.9f, 20f, 25f, 31f, 32f, 40f, 100f };

    [Test]
    public void NoStarWithoutLosAtAnyDistanceOrAngle_FacingThePlayer()
    {
      foreach (float d in Distances)
        for (int a = 0; a < 360; a += 15)
        {
          V3 pos = OnCircle(d, a);
          V2 face = d > 0f ? Toward(pos, V3.Zero) : V2.UnitX;
          Assert.That(ThrowEverythingAt(pos, face, clearLine: false, known: 1f), Is.EqualTo(0), $"d={d} a={a}");
        }
    }

    [Test]
    public void NoStarWithoutLosAtAnyDistanceOrAngle_AnyFacing()
    {
      foreach (float d in new[] { 0.5f, 2.9f, 6f, 15f })
        for (int a = 0; a < 360; a += 45)
          for (int f = 0; f < 360; f += 45)
          {
            V3 pos = OnCircle(d, a);
            V2 face = OnCircle(1f, f).XZ;
            Assert.That(ThrowEverythingAt(pos, face, clearLine: false, known: 0f), Is.EqualTo(0), $"d={d} a={a} f={f}");
          }
    }

    [Test]
    public void LosSweepIsNotVacuous_PositiveControl()
    {
      // Same harness with a clear line, facing, inside range: stars do come.
      Assert.That(ThrowEverythingAtNoAssert(new V3(5f, 0, 0), new V2(-1, 0), true), Is.EqualTo(T.StarsCap));
    }

    int ThrowEverythingAtNoAssert(V3 copPos, V2 facing, bool clear)
    {
      var s = new PoliceState();
      var q = new EventQueue();
      var c = s.AddCop(1, copPos); c.Facing = facing; c.ClearLine = clear;
      var p = In(inHand: true);
      R.ReportDeal(s, p, q);
      foreach (CrimeKind k in Enum.GetValues(typeof(CrimeKind))) R.ReportCrime(s, k, p, q);
      return s.StarLevel;
    }

    [Test]
    public void DownCopWithLosIsNoWitness()
    {
      var down = Cop(1, 2f, mode: CopMode.Down);
      var blind = Cop(2, 5f, clear: false);
      foreach (CrimeKind k in Enum.GetValues(typeof(CrimeKind))) R.ReportCrime(S, k, P(), Q, victimCopId: 1);
      R.ReportDeal(S, P(inHand: true), Q);
      Assert.That(S.StarLevel, Is.EqualTo(0));
      Assert.That(down.Sees || blind.Sees, Is.False);
    }

    [Test]
    public void BeyondSightRangeWithLosIsNoWitness_ButKnownWidensIt()
    {
      Cop(1, 25f); // 20 m base range
      R.ReportCrime(S, CrimeKind.PunchCivilian, P(), Q);
      Assert.That(S.StarLevel, Is.EqualTo(0));
      S.Known = 0.9f; // 20 x 1.54 = 30.8 m
      R.ReportCrime(S, CrimeKind.PunchCivilian, P(), Q);
      Assert.That(S.StarLevel, Is.EqualTo(2));
    }

    [Test]
    public void ConeEdge_55DegIn_56DegOut()
    {
      foreach (var (deg, sees) in new[] { (54.5f, true), (56f, false) })
      {
        var s = new PoliceState();
        var c = s.AddCop(1, new V3(10f, 0, 0));
        double a = Math.PI + deg * Math.PI / 180.0; // facing rotated deg away from the player
        c.Facing = new V2((float)Math.Cos(a), (float)Math.Sin(a));
        c.ClearLine = true;
        R.Awareness.UpdateSight(s, P());
        Assert.That(c.Sees, Is.EqualTo(sees), $"{deg} deg");
      }
    }

    [Test]
    public void CrouchCutsRange()
    {
      var c = Cop(1, 15f);
      R.Awareness.UpdateSight(S, P());
      Assert.That(c.Sees, Is.True);
      R.Awareness.UpdateSight(S, P(crouch: true)); // 14 m
      Assert.That(c.Sees, Is.False);
    }

    // ------------------------------------------------------------------ star floors, cap 3

    [Test]
    public void DataCapIsThreeAndM2RowsDisabled()
    {
      Assert.That(T.StarsCap, Is.EqualTo(3));
      Assert.That(R.Wanted.FloorFor(StarTrigger.OfficerDown), Is.EqualTo(0));
      Assert.That(R.Wanted.FloorFor(StarTrigger.ShootoutLong), Is.EqualTo(0));
      Assert.That(R.Wanted.FloorFor(StarTrigger.Star4Escalation), Is.EqualTo(0));
    }

    [Test]
    public void StarFloorsNeverExceedCap_EvenIfM2RowsAreEnabled()
    {
      var t = PerceptionTuning.FromDefs(DefsLoader.Load(TuningTests.ReadData));
      foreach (var f in t.Floors) f.Enabled = true;
      var w = new WantedSystem(t);
      var s = new PoliceState();
      var q = new EventQueue();
      foreach (StarTrigger trig in Enum.GetValues(typeof(StarTrigger)))
      {
        Assert.That(w.FloorFor(trig), Is.LessThanOrEqualTo(3), trig.ToString());
        w.RaiseFloor(s, trig, P(), q);
        Assert.That(s.StarLevel, Is.LessThanOrEqualTo(3), trig.ToString());
      }
      var ev = new List<SimEvent>(); q.Drain(ev);
      Assert.That(MaxStarsEvent(ev), Is.EqualTo(3));
      foreach (var e in ev) if (e.Kind == SimEventKind.Dispatch) Assert.That(e.Value, Is.LessThanOrEqualTo(6));
    }

    [TestCase(CrimeKind.PunchCivilian, 2)]
    [TestCase(CrimeKind.PunchCop, 2)]
    [TestCase(CrimeKind.HitCivilian, 2)]
    [TestCase(CrimeKind.ResistArrest, 2)]
    [TestCase(CrimeKind.ResistSearch, 1)]
    [TestCase(CrimeKind.AimAtCop, 3)]
    [TestCase(CrimeKind.Gunshot, 3)]
    [TestCase(CrimeKind.BulletNearCop, 3)]
    [TestCase(CrimeKind.HitCop, 3)]
    public void EachWitnessedCrimeRaisesToItsPlanFloor(CrimeKind kind, int floor)
    {
      Cop(1, 5f);
      R.ReportCrime(S, kind, P(), Q);
      Assert.That(S.StarLevel, Is.EqualTo(floor));
    }

    [Test]
    public void StarsOnlyRise_RepeatedCrimesNeverPassCap()
    {
      Cop(1, 5f);
      var order = new[] { CrimeKind.HitCop, CrimeKind.PunchCivilian, CrimeKind.ResistSearch, CrimeKind.Gunshot, CrimeKind.HitCop };
      int prev = 0;
      for (int round = 0; round < 10; round++)
        foreach (var k in order)
        {
          R.ReportCrime(S, k, P(), Q);
          R.ReportDeal(S, P(inHand: true), Q);
          Assert.That(S.StarLevel, Is.GreaterThanOrEqualTo(prev).And.LessThanOrEqualTo(3));
          prev = S.StarLevel;
        }
      Assert.That(S.StarLevel, Is.EqualTo(3));
      Assert.That(MaxStarsEvent(Drain()), Is.EqualTo(3));
    }

    [Test]
    public void DealSeenClose_StarAtDistF06_NotFarther()
    {
      // distF >= 0.6 at R = 20: d <= 3 + 0.4 x 17 = 9.8 m
      Cop(1, 9.7f);
      R.ReportDeal(S, P(inHand: true), Q);
      Assert.That(S.StarLevel, Is.EqualTo(1));

      S = new PoliceState();
      var far = Cop(2, 10.2f);
      R.ReportDeal(S, P(inHand: true), Q);
      Assert.That(S.StarLevel, Is.EqualTo(0));
      Assert.That(far.Awareness, Is.EqualTo(70f * Math.Max(0.4f, 1f - (10.2f - 3f) / 17f)).Within(0.01f));
    }

    [Test]
    public void AimCone_30DegIsMaxAngleOffTheCop()
    {
      foreach (var (deg, star) in new[] { (29f, true), (31f, false) })
      {
        S = new PoliceState();
        var c = Cop(1, 10f); // sees the player
        double a = deg * Math.PI / 180.0;
        var p = In(aiming: true, aimDir: new V2((float)Math.Cos(a), (float)Math.Sin(a)));
        R.Tick(S, Dt, p, Q);
        Assert.That(S.StarLevel, Is.EqualTo(star ? 3 : 0), $"{deg} deg");
      }
    }

    [Test]
    public void AimWithoutRaisingDoesNothing()
    {
      Cop(1, 10f);
      var p = In(gun: true, aimDir: new V2(1, 0)); // pistol out, not aiming
      R.Tick(S, Dt, p, Q);
      Assert.That(S.StarLevel, Is.EqualTo(0));
    }

    [Test, Ignore("M1-08 F1: the aimed-at cop must be in the player's line of fire (clear line, sensible range)")]
    public void AimAtCopBehindWallFarAway_IsNotAStar()
    {
      var witness = Cop(1, 5f);                       // sees the player, not aimed at
      witness.Facing = new V2(-1, 0);
      var target = S.AddCop(2, new V3(0, 0, 200f));    // 200 m away, behind buildings
      target.ClearLine = false; target.Facing = new V2(0, -1);
      var p = In(aiming: true, aimDir: new V2(0, 1)); // aiming at a rival, far cop happens to be in the wedge
      R.Tick(S, Dt, p, Q);
      Assert.That(S.StarLevel, Is.EqualTo(0));
    }

    // ------------------------------------------------------------------ act rates

    [Test]
    public void ActRates_TableValuesAtNearRadius()
    {
      var c = Cop(1, 2f);
      R.Awareness.UpdateSight(S, P());
      Assert.That(R.Awareness.FillRate(c, P(inHand: true), 0f), Is.EqualTo(80f).Within(1e-3f));
      Assert.That(R.Awareness.FillRate(c, P(product: true), 0f), Is.EqualTo(35f).Within(1e-3f));
      Assert.That(R.Awareness.FillRate(c, P(gun: true), 0f), Is.EqualTo(40f).Within(1e-3f));
      Assert.That(R.Awareness.FillRate(c, P(sprint: true), 0f), Is.EqualTo(15f).Within(1e-3f));
      Assert.That(R.Awareness.FillRate(c, P(trespass: true), 0f), Is.EqualTo(25f).Within(1e-3f));
      Assert.That(R.Awareness.FillRate(c, P(), 0f), Is.EqualTo(0f));
      // in hand replaces concealed (never 115)
      Assert.That(R.Awareness.FillRate(c, P(inHand: true, gun: true, sprint: true, trespass: true), 0f), Is.EqualTo(160f).Within(1e-3f));
      // x (1 + K) and x 1.5 Lights Out
      Assert.That(R.Awareness.FillRate(c, P(inHand: true, lightsOut: true), 0.5f), Is.EqualTo(80f * 1.5f * 1.5f).Within(1e-3f));
    }

    [Test]
    public void ActRates_WithinRangesAndKnownWidening()
    {
      var c = Cop(1, 10.9f);
      Assert.That(R.Awareness.FillRate(c, P(product: true), 0f), Is.GreaterThan(0f));
      c.Pos = new V3(11.2f, 0, 0);
      Assert.That(R.Awareness.FillRate(c, P(product: true), 0f), Is.EqualTo(0f));
      Assert.That(R.Awareness.FillRate(c, P(product: true), 1f), Is.GreaterThan(0f)); // 11 x 1.6 = 17.6 m
      c.Pos = new V3(7.9f, 0, 0);
      Assert.That(R.Awareness.FillRate(c, P(sprint: true), 0f), Is.GreaterThan(0f));
      c.Pos = new V3(8.2f, 0, 0);
      Assert.That(R.Awareness.FillRate(c, P(sprint: true), 0f), Is.EqualTo(0f));
    }

    [Test]
    public void ActRate_DistFalloffAt115m()
    {
      var c = Cop(1, 11.5f); // distF = 1 - 8.5/17 = 0.5
      Assert.That(R.Awareness.FillRate(c, P(inHand: true), 0f), Is.EqualTo(40f).Within(1e-3f));
    }

    [Test]
    public void MeterNeverFillsWithoutLosAndNeverExceedsMax()
    {
      var blind = Cop(1, 2f, clear: false);
      var seer = Cop(2, 2f);
      S.Known = 1f;
      var p = P(inHand: true, gun: true, sprint: true, trespass: true, lightsOut: true);
      for (int i = 0; i < 200; i++)
      {
        R.Tick(S, Dt, p, Q);
        Assert.That(seer.Awareness, Is.LessThanOrEqualTo(T.MeterMax));
      }
      Assert.That(blind.Awareness, Is.EqualTo(0f));
    }

    [Test]
    public void DecayStartsAfter2sUnseenAt16PerSec()
    {
      var c = Cop(1, 5f, clear: false);
      c.Awareness = 50f;
      Run(1.9f, P());
      Assert.That(c.Awareness, Is.EqualTo(50f).Within(1e-3f));
      Run(1.1f, P()); // ~1 s of decay
      Assert.That(c.Awareness, Is.EqualTo(50f - 16f).Within(1f));
    }

    // ------------------------------------------------------------------ hearing

    [TestCase(SoundKind.Gunshot, 0, 40f)]
    [TestCase(SoundKind.Gunshot, 1, 20f)]
    [TestCase(SoundKind.Gunshot, 2, 10f)]
    [TestCase(SoundKind.Fight, 0, 12f)]
    [TestCase(SoundKind.Fight, 1, 6f)]
    [TestCase(SoundKind.Sprint, 0, 5f)]
    [TestCase(SoundKind.Sprint, 1, 2.5f)]
    public void HearingRadiusEdges(SoundKind kind, int walls, float radius)
    {
      var inside = Cop(1, radius - 0.05f, facingPlayer: false);
      var outside = Cop(2, -(radius + 0.05f), facingPlayer: false);
      int heard = R.ReportSound(S, kind, V3.Zero, new[] { walls, walls });
      Assert.That(heard, Is.EqualTo(1));
      Assert.That(inside.HeardT, Is.GreaterThanOrEqualTo(0f));
      Assert.That(outside.HeardT, Is.LessThan(0f));
    }

    [Test]
    public void HearingReactsIn03To06sThenInvestigatesTheSpot_NeverAStar()
    {
      var c = Cop(1, 30f, facingPlayer: false);
      var spot = new V3(12f, 0, 0);
      R.ReportSound(S, SoundKind.Gunshot, spot, null);
      Run(0.25f, P());
      Assert.That(c.Mode, Is.EqualTo(CopMode.Patrol));
      Run(0.4f, P());
      Assert.That(c.Mode, Is.EqualTo(CopMode.Investigate));
      Assert.That(c.InvestigatePos.X, Is.EqualTo(12f));
      Run(5f, P());
      Assert.That(S.StarLevel, Is.EqualTo(0));
      Assert.That(MaxStarsEvent(Drain()), Is.EqualTo(0));
    }

    [Test]
    public void BusyCopsIgnoreSounds()
    {
      var chasing = Cop(1, 5f, facingPlayer: false, mode: CopMode.Hostile);
      var searching = Cop(2, 5f, facingPlayer: false, mode: CopMode.Search);
      var down = Cop(3, 5f, facingPlayer: false, mode: CopMode.Down);
      var raid = Cop(4, 5f, facingPlayer: false, mode: CopMode.Raid);
      Assert.That(R.ReportSound(S, SoundKind.Gunshot, V3.Zero, null), Is.EqualTo(0));
      Run(1f, P());
      Assert.That(chasing.Mode, Is.EqualTo(CopMode.Hostile));
      Assert.That(searching.Mode, Is.EqualTo(CopMode.Search));
      Assert.That(down.Mode, Is.EqualTo(CopMode.Down));
      Assert.That(raid.Mode, Is.EqualTo(CopMode.Raid));
    }

    [Test]
    public void SprintHearingUsesWallsToPlayer()
    {
      var behind = Cop(1, 4f, facingPlayer: false);          // not seeing, clear line, 4 m < 5 m
      var walled = Cop(2, -3f, facingPlayer: false);          // 1 wall: 2.5 m < 3 m
      walled.Facing = new V2(-1, 0); walled.WallsToPlayer = 1;
      var unknown = Cop(3, 0f, facingPlayer: false, clear: false); // -1 + no clear line = 1 wall
      unknown.Pos = new V3(0, 0, 2.4f); unknown.WallsToPlayer = -1;
      R.Tick(S, Dt, P(sprint: true), Q);
      Assert.That(behind.HeardT, Is.GreaterThanOrEqualTo(0f));
      Assert.That(walled.HeardT, Is.LessThan(0f));
      Assert.That(unknown.HeardT, Is.GreaterThanOrEqualTo(0f));
    }

    [Test]
    public void UnwitnessedGunshotIsInvestigationNotStars_Fairness7()
    {
      var c = Cop(1, 20f, facingPlayer: false);
      R.ReportCrime(S, CrimeKind.Gunshot, P(gun: true), Q);
      R.ReportSound(S, SoundKind.Gunshot, V3.Zero, null);
      Run(1f, P(gun: true));
      Assert.That(S.StarLevel, Is.EqualTo(0));
      Assert.That(c.Mode, Is.EqualTo(CopMode.Investigate));
    }

    // ------------------------------------------------------------------ caller investigate

    [Test]
    public void CallerPicksNearestFreeCop_GoesToSpotNotPlayer_NoStar()
    {
      var busyNear = Cop(1, 1f, facingPlayer: false, mode: CopMode.Hostile);
      var downNear = Cop(2, 2f, facingPlayer: false, mode: CopMode.Down);
      var free = Cop(3, 30f, facingPlayer: false);
      var freeFar = Cop(4, 60f, facingPlayer: false);
      var spot = new V3(25f, 0, 0);
      int id = R.CallerInvestigate(S, spot, Q);
      Assert.That(id, Is.EqualTo(3));
      Assert.That(free.Mode, Is.EqualTo(CopMode.Investigate));
      Assert.That(free.InvestigatePos.X, Is.EqualTo(25f));
      Assert.That(free.Awareness, Is.EqualTo(40f));
      Assert.That(freeFar.Mode, Is.EqualTo(CopMode.Patrol));
      Assert.That(busyNear.Mode, Is.EqualTo(CopMode.Hostile));
      Assert.That(downNear.Awareness, Is.EqualTo(0f));
      Assert.That(S.StarLevel, Is.EqualTo(0));
      Assert.That(Drain().Exists(e => e.Text == PoliceText.Called), Is.True);
    }

    [Test]
    public void CallerGainCapsAtMaxAndAloneNeverStopsOrStars()
    {
      var c = Cop(1, 30f, facingPlayer: false);
      c.Awareness = 90f;
      R.CallerInvestigate(S, new V3(30f, 0, 0), Q);
      Assert.That(c.Awareness, Is.EqualTo(T.MeterMax));
      Run(2f, P(inHand: true));
      Assert.That(c.Mode, Is.EqualTo(CopMode.Investigate)); // full meter but does not see: no stop
      Assert.That(S.InStop, Is.False);
      Assert.That(S.StarLevel, Is.EqualTo(0));
    }

    [Test]
    public void CallerWithNoFreeCopReturnsMinusOne()
    {
      Cop(1, 5f, mode: CopMode.Search);
      Assert.That(R.CallerInvestigate(S, V3.Zero, Q), Is.EqualTo(-1));
      Assert.That(Drain(), Is.Empty);
    }

    [Test]
    public void InvestigatorHoldsMeterThenLooks5sThenPatrolsAndDecays()
    {
      var c = Cop(1, 30f, facingPlayer: false);
      R.CallerInvestigate(S, new V3(20f, 0, 0), Q);
      Run(8f, P());                        // walking (Runtime moves him): meter holds
      Assert.That(c.Awareness, Is.EqualTo(40f));
      c.Pos = new V3(20.5f, 0, 0);         // arrived (<= 1.5 m)
      Run(4.9f, P());
      Assert.That(c.Mode, Is.EqualTo(CopMode.Investigate));
      Run(0.2f, P());
      Assert.That(c.Mode, Is.EqualTo(CopMode.Patrol));
      Run(1f, P());
      Assert.That(c.Awareness, Is.LessThan(40f));
    }

    [Test, Ignore("M1-08 F3: an investigation that never reaches its spot must time out, or the meter holds forever")]
    public void InvestigationTimesOutIfSpotUnreachable()
    {
      var c = Cop(1, 30f, facingPlayer: false);
      R.CallerInvestigate(S, new V3(0f, 0, 50f), Q); // spot he never reaches
      Run(120f, P());
      Assert.That(c.Mode, Is.EqualTo(CopMode.Patrol));
      Assert.That(c.Awareness, Is.LessThan(40f));
    }

    // ------------------------------------------------------------------ stop and search

    [Test]
    public void FindChanceByCarriedAmount_MonteCarlo()
    {
      // P(found) = 1 - prod(1 - min(0.95, 0.35 + 0.1 s_i)); loose cans always found.
      var cases = new (int loose, int[] packs, double expect)[]
      {
        (0, new int[0], 0.0),
        (0, new[] { 0, 0, 0 }, 0.0),
        (1, new int[0], 1.0),
        (24, new[] { 1 }, 1.0),
        (0, new[] { 1 }, 0.45),
        (0, new[] { 3 }, 0.65),
        (0, new[] { 6 }, 0.95),
        (0, new[] { 3, 3 }, 1 - 0.35 * 0.35),
        (0, new[] { 1, 1, 1, 1, 1, 1 }, 1 - Math.Pow(0.55, 6)),
        (0, new[] { 2, 4 }, 1 - 0.45 * 0.25),
      };
      var rng = new SimRandom(777).Police;
      const int N = 20000;
      foreach (var (loose, packs, expect) in cases)
      {
        int found = 0;
        for (int i = 0; i < N; i++)
        {
          var s = new PoliceState();
          if (R.ResolveStop(s, rng, loose, packs, V3.Zero, null).Found) found++;
        }
        Assert.That(found / (double)N, Is.EqualTo(expect).Within(0.015), $"loose={loose} packs=[{string.Join(",", packs)}]");
      }
    }

    [Test]
    public void ResolveDrawsOnePerPackWithSpecials_NoneForLooseOrEmpty()
    {
      var rng = new CountingRng(new SimRandom(5).Police);
      R.ResolveStop(S, rng, 10, new[] { 3, 0, 6, 0, 1 }, V3.Zero, Q);
      Assert.That(rng.Draws, Is.EqualTo(3));
    }

    [Test]
    public void SearchedCopGoesBackToPatrolWithEmptyMeter()
    {
      var p = P(inHand: true);
      var c = Cop(1, 1.5f);
      bool due = false;
      for (int i = 0; i < 200 && !due; i++) due = R.Tick(S, Dt, p, Q).StopDue;
      Assert.That(due, Is.True);
      Assert.That(S.StopCopId, Is.EqualTo(1));
      var o = R.ResolveStop(S, R.Rng, 0, new[] { 3 }, V3.Zero, Q);
      Assert.That(o.CopId, Is.EqualTo(1));
      Assert.That(c.Mode, Is.EqualTo(CopMode.Patrol));
      Assert.That(c.Awareness, Is.EqualTo(0f));
      Assert.That(S.InStop, Is.False);
      Assert.That(S.StarLevel, Is.EqualTo(0)); // a find is the seizure, not a star
    }

    [Test]
    public void WalkingOff4mWhileSeen_IsFleeStar1_ButNotWithoutLos()
    {
      var c = Cop(1, 1.5f);
      var p = P(inHand: true);
      while (!S.InStop) R.Tick(S, Dt, p, Q);
      R.Tick(S, Dt, P(inHand: true, pos: new V3(-4.2f, 0, 0)), Q); // cop at 5.7 m, facing: still sees
      Assert.That(S.StarLevel, Is.EqualTo(1));

      // same walk-off, but the cop has lost the line: no star
      S = new PoliceState();
      var c2 = Cop(1, 1.5f);
      while (!S.InStop) R.Tick(S, Dt, p, Q);
      c2.ClearLine = false;
      R.Tick(S, Dt, P(inHand: true, pos: new V3(-4.2f, 0, 0)), Q);
      Assert.That(S.StarLevel, Is.EqualTo(0));
    }

    [Test, Ignore("M1-08 F2: sprinting at the instant 'Hold it' is called is not 'sprinting off'; needs a reaction grace")]
    public void SprintingWhenStopIsCalled_GetsAReactionGrace()
    {
      var c = Cop(1, 6f);
      var run = P(inHand: true, sprint: true);
      while (c.Mode != CopMode.Search) R.Tick(S, Dt, run, Q);
      for (int i = 0; i < 5; i++) R.Tick(S, Dt, run, Q); // 0.25 s: below human reaction time
      Assert.That(S.StarLevel, Is.EqualTo(0));
    }

    // ------------------------------------------------------------------ determinism

    string Scenario(ulong seed)
    {
      GameDefs defs = DefsLoader.Load(TuningTests.ReadData);
      var r = PoliceRules.ForM1(defs, new SimRandom(seed).Police);
      var s = new PoliceState();
      var q = new EventQueue();
      for (int i = 0; i < 6; i++)
      {
        var c = s.AddCop(i, OnCircle(4f + 7f * i, 60f * i));
        c.Facing = i % 2 == 0 ? Toward(c.Pos, V3.Zero) : Toward(V3.Zero, c.Pos);
        c.ClearLine = i != 3;
      }
      var sb = new StringBuilder();
      var ev = new List<SimEvent>();
      for (int f = 0; f < 600; f++)
      {
        var p = In(pos: new V3(0.01f * f, 0, 0), inHand: f > 100, sprint: f % 90 < 10, lightsOut: f > 300);
        if (f == 20) r.ReportSound(s, SoundKind.Gunshot, new V3(15, 0, 0), new[] { 0, 1, 2, 0, 1, 0 });
        if (f == 50) r.CallerInvestigate(s, new V3(-10, 0, 0), q);
        var res = r.Tick(s, Dt, p, q);
        if (res.StopDue) sb.Append(r.ResolveStop(s, r.Rng, 0, new[] { 2, 3 }, p.Pos, q).Found ? "F" : "C");
        foreach (var c in s.Cops) sb.Append($"{(int)c.Mode}:{c.Awareness:R}:{c.HeardT:R}:{c.InvestigateT:R};");
        sb.Append(s.StarLevel).Append('|');
      }
      q.Drain(ev);
      foreach (var e in ev) sb.Append($"{e.Kind}/{e.Text}/{e.Value};");
      return sb.ToString();
    }

    [Test]
    public void SameSeedSameRun()
    {
      foreach (ulong seed in new ulong[] { 1, 42, 99999 })
        Assert.That(Scenario(seed), Is.EqualTo(Scenario(seed)));
    }

    [Test]
    public void SeedsChangeOnlyRngDrivenTimings_StarsAreSeedFree()
    {
      var reactions = new HashSet<float>();
      for (ulong seed = 1; seed <= 64; seed++)
      {
        var r = PoliceRules.ForM1(DefsLoader.Load(TuningTests.ReadData), new SimRandom(seed).Police);
        var s = new PoliceState();
        var c = s.AddCop(1, new V3(10, 0, 0)); c.Facing = new V2(1, 0); c.ClearLine = true;
        r.ReportSound(s, SoundKind.Gunshot, V3.Zero, null);
        Assert.That(c.HeardT, Is.InRange(0.3f, 0.6f));
        reactions.Add(c.HeardT);

        // A witnessed punch gives the same stars whatever the seed.
        c.Facing = new V2(-1, 0);
        r.ReportCrime(s, CrimeKind.PunchCivilian, P(), null);
        Assert.That(s.StarLevel, Is.EqualTo(2));
      }
      Assert.That(reactions.Count, Is.GreaterThan(32), "reaction delay should vary by seed");
    }

    // ------------------------------------------------------------------ legacy unchanged

    static string LegacyRun(PoliceRules r, bool noisyM1Inputs, bool callM1Hooks)
    {
      var s = new PoliceState();
      var q = new EventQueue();
      var rng = new SimRandom(3).Police;
      var a = s.AddCop(1, new V3(6, 0, 0)); a.Sees = true; a.ClearLine = true;
      var b = s.AddCop(2, new V3(40, 0, 0)); b.Sees = false; b.ClearLine = false;
      var sb = new StringBuilder();
      for (int f = 0; f < 800; f++)
      {
        var p = new PolicePlayerInput { Pos = V3.Zero, HasProduct = f < 400, ProductInHand = f < 150, GunInHand = f > 600, Sprinting = f % 50 < 5 };
        if (noisyM1Inputs) { p.Crouched = true; p.LightsOut = true; p.Trespassing = true; p.Aiming = f > 600; p.AimDir = new V2(1, 0); }
        if (callM1Hooks && f % 37 == 0)
        {
          Assert.That(r.ReportSound(s, SoundKind.Gunshot, V3.Zero, null), Is.EqualTo(0));
          Assert.That(r.CallerInvestigate(s, V3.Zero, q), Is.EqualTo(-1));
        }
        if (f == 200) r.ReportDeal(s, p, q);
        if (f == 650) r.ReportCrime(s, CrimeKind.Gunshot, p, q);
        if (f == 700) { a.Sees = false; a.ClearLine = false; }
        var res = r.Tick(s, Dt, p, q);
        if (res.StopDue) sb.Append(r.ResolveStop(s, rng, 2, new[] { 3 }, p.Pos, q).Found ? "F" : "C");
        if (res.SpawnBackup) sb.Append('B');
        sb.Append($"{s.Suspicion:R}:{s.Wanted}:{s.StopCopId}:{s.LostT:R}:{s.StarLevel}:{(int)a.Mode}{(int)b.Mode}:{a.Awareness}{b.Awareness}|");
      }
      var ev = new List<SimEvent>(); q.Drain(ev);
      foreach (var e in ev) sb.Append($"{e.Kind}/{e.Text}/{e.Value};");
      return sb.ToString();
    }

    [Test]
    public void LegacyIsDefault_AndIgnoresM1InputsAndHooks()
    {
      var plain = new PoliceRules(new PoliceTuning());
      Assert.That(plain.LegacyRules, Is.True);
      var withM1 = new PoliceRules(new PoliceTuning(), T, new SimRandom(9).Police);
      Assert.That(withM1.LegacyRules, Is.True);

      string baseline = LegacyRun(plain, false, false);
      Assert.That(baseline, Does.Contain("StarsChanged"), "scenario should reach wanted");
      Assert.That(LegacyRun(withM1, true, true), Is.EqualTo(baseline));
      Assert.That(LegacyRun(new PoliceRules(new PoliceTuning()), true, false), Is.EqualTo(baseline));
    }

    [Test]
    public void LegacyStarsStillTheSingleWantedLevel()
    {
      var r = new PoliceRules(new PoliceTuning());
      var s = new PoliceState();
      var c = s.AddCop(1, new V3(5, 0, 0)); c.Sees = true; c.ClearLine = true;
      r.ReportCrime(s, CrimeKind.HitCop, new PolicePlayerInput(), Q, victimCopId: 1);
      Assert.That(s.Wanted, Is.True);
      Assert.That(s.StarLevel, Is.EqualTo(0));
      Assert.That(s.Stars(r.Tuning), Is.EqualTo(r.Tuning.WantedStars));
      Assert.That(c.Awareness, Is.EqualTo(0f));
    }
  }
}
