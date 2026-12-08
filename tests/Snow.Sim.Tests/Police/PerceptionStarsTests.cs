// M1-08: star floors (W = max(W, floor)), cap 3 in M1, and LOS required for every star (GAME_PLAN 9.2).
using System.Collections.Generic;
using NUnit.Framework;
using Snow.Sim.Police;

namespace Snow.Sim.Tests.PolicePerceptionSuite
{
  public class PerceptionStarsTests : PerceptionFixture
  {
    [TestCase(CrimeKind.Gunshot, 3)]
    [TestCase(CrimeKind.HitCop, 3)]
    [TestCase(CrimeKind.PunchCop, 2)]
    [TestCase(CrimeKind.PunchCivilian, 2)]
    [TestCase(CrimeKind.HitCivilian, 2)]
    [TestCase(CrimeKind.AimAtCop, 3)]
    [TestCase(CrimeKind.BulletNearCop, 3)]
    [TestCase(CrimeKind.ResistArrest, 2)]
    [TestCase(CrimeKind.ResistSearch, 1)]
    public void EveryCrimeNeedsLineOfSight(CrimeKind kind, int stars)
    {
      // No LOS (wall), out of the cone, and out of range: nothing.
      Cop(1, 5f, clear: false);
      Cop(2, 10f, facingPlayer: false);
      Cop(3, 25f);
      Assert.That(R.ReportCrime(S, kind, P(gun: true), Q), Is.False);
      Assert.That(S.StarLevel, Is.EqualTo(0));
      Assert.That(S.Wanted, Is.False);
      // One cop with LOS in his cone: the floor applies.
      Cop(4, 15f);
      Assert.That(R.ReportCrime(S, kind, P(gun: true), Q), Is.True);
      Assert.That(S.StarLevel, Is.EqualTo(stars));
      Assert.That(S.Stars(new PoliceTuning()), Is.EqualTo(stars));
    }

    [Test]
    public void VictimCopWithClearLineWitnessesEvenFacingAway()
    {
      Cop(1, 5f, facingPlayer: false);
      Assert.That(R.ReportCrime(S, CrimeKind.HitCop, P(gun: true), Q, victimCopId: 1), Is.True);
      Assert.That(S.StarLevel, Is.EqualTo(3));
    }

    [Test]
    public void VictimCopBehindAWallIsNoWitness()
    {
      Cop(1, 5f, facingPlayer: false, clear: false);
      Assert.That(R.ReportCrime(S, CrimeKind.HitCop, P(gun: true), Q, victimCopId: 1), Is.False);
      Assert.That(S.StarLevel, Is.EqualTo(0));
    }

    [Test]
    public void DealSeenCloseGivesOneStarOnlyWithLineOfSight()
    {
      Cop(1, 2f, clear: false);
      Assert.That(R.ReportDeal(S, P(product: true), Q), Is.False);
      Assert.That(S.StarLevel, Is.EqualTo(0));
      Assert.That(S.Cop(1).Awareness, Is.EqualTo(0f));
      S.Cop(1).ClearLine = true;
      Assert.That(R.ReportDeal(S, P(product: true), Q), Is.True);
      Assert.That(S.StarLevel, Is.EqualTo(1));
      Assert.That(Drain().Exists(e => e.Kind == SimEventKind.Note && e.Text == "chip.dealSeen"), Is.True);
    }

    [Test]
    public void DealSeenFarFillsMeterButNoStar()
    {
      Cop(1, 15f); // distF = 1 - 12/17 = 0.29 < 0.6
      Assert.That(R.ReportDeal(S, P(product: true), Q), Is.True);
      Assert.That(S.StarLevel, Is.EqualTo(0));
      Assert.That(S.Cop(1).Awareness, Is.EqualTo(70f * 0.4f).Within(0.01f));
    }

    [Test]
    public void DealSeenMidRangeUsesDistF()
    {
      Cop(1, 8f); // distF = 1 - 5/17 = 0.706 -> star 1, meter 70 x 0.706
      R.ReportDeal(S, P(product: true), Q);
      Assert.That(S.StarLevel, Is.EqualTo(1));
      Assert.That(S.Cop(1).Awareness, Is.EqualTo(70f * (1f - 5f / 17f)).Within(0.01f));
    }

    [Test]
    public void AimingAtACopNeedsASeeingCop()
    {
      var c = Cop(1, 10f, facingPlayer: false);
      var p = P(gun: true); p.Aiming = true; p.AimDir = new V2(1, 0);
      Run(0.5f, p);
      Assert.That(S.StarLevel, Is.EqualTo(0));
      c.Facing = new V2(-1, 0);
      R.Tick(S, Dt, p, Q);
      Assert.That(S.StarLevel, Is.EqualTo(3));
    }

    [Test]
    public void AimingAwayFromCopsIsOnlyThePistolRate()
    {
      Cop(1, 10f);
      var p = P(gun: true); p.Aiming = true; p.AimDir = new V2(0, 1); // 90 degrees off
      Run(0.5f, p);
      Assert.That(S.StarLevel, Is.EqualTo(0));
      Assert.That(S.Cop(1).Awareness, Is.GreaterThan(0f));
    }

    [Test]
    public void StarsOnlyRiseToAFloor()
    {
      Cop(1, 5f);
      R.ReportCrime(S, CrimeKind.PunchCivilian, P(), Q);
      Assert.That(S.StarLevel, Is.EqualTo(2));
      R.ReportCrime(S, CrimeKind.ResistSearch, P(), Q);
      Assert.That(S.StarLevel, Is.EqualTo(2));
      R.ReportCrime(S, CrimeKind.Gunshot, P(gun: true), Q);
      Assert.That(S.StarLevel, Is.EqualTo(3));
      R.ReportCrime(S, CrimeKind.PunchCop, P(), Q);
      Assert.That(S.StarLevel, Is.EqualTo(3));
    }

    [Test]
    public void StarsChangedOnlyOnARise()
    {
      Cop(1, 5f);
      R.ReportCrime(S, CrimeKind.PunchCop, P(), Q);
      R.ReportCrime(S, CrimeKind.PunchCop, P(), Q);
      var ev = Drain();
      Assert.That(ev.FindAll(e => e.Kind == SimEventKind.StarsChanged).Count, Is.EqualTo(1));
      var d = ev.Find(e => e.Kind == SimEventKind.Dispatch);
      Assert.That(d.Value, Is.EqualTo(4)); // star 2 responders from police.json
    }

    [Test]
    public void M2FloorsAreDisabledInM1Data()
    {
      Assert.That(R.Wanted.FloorFor(StarTrigger.OfficerDown), Is.EqualTo(0));
      Assert.That(R.Wanted.FloorFor(StarTrigger.ShootoutLong), Is.EqualTo(0));
      Assert.That(R.Wanted.FloorFor(StarTrigger.Star4Escalation), Is.EqualTo(0));
    }

    [Test]
    public void FloorsAreCappedAtThreeInM1()
    {
      T.FloorOf(StarTrigger.OfficerDown).Enabled = true;   // a floor-4 row switched on early
      T.FloorOf(StarTrigger.Star4Escalation).Enabled = true;
      Assert.That(R.Wanted.FloorFor(StarTrigger.OfficerDown), Is.EqualTo(3));
      Cop(1, 5f);
      R.Wanted.RaiseFloor(S, StarTrigger.Star4Escalation, P(), Q);
      Assert.That(S.StarLevel, Is.EqualTo(3));
      for (int i = 0; i < PerceptionTuning.TriggerIds.Length; i++)
        Assert.That(R.Wanted.FloorFor((StarTrigger)i), Is.InRange(0, 3), PerceptionTuning.TriggerIds[i]);
    }

    [Test]
    public void FloorsTableMatchesGamePlan()
    {
      var expect = new Dictionary<StarTrigger, int>
      {
        { StarTrigger.DealSeenClose, 1 }, { StarTrigger.FleeSearch, 1 }, { StarTrigger.ResistSearch, 1 },
        { StarTrigger.PunchAnyone, 2 }, { StarTrigger.HitNonCopSeen, 2 }, { StarTrigger.ResistArrest, 2 },
        { StarTrigger.PistolAimedAtCop, 3 }, { StarTrigger.ShotCopInSight, 3 }, { StarTrigger.BulletNearCop, 3 },
        { StarTrigger.CopHit, 3 },
      };
      foreach (var kv in expect) Assert.That(R.Wanted.FloorFor(kv.Key), Is.EqualTo(kv.Value), kv.Key.ToString());
    }

    [Test]
    public void RiseTurnsSeeingCopsHostileOnly()
    {
      var seeing = Cop(1, 5f);
      var blind = Cop(2, 5f, clear: false);
      R.ReportCrime(S, CrimeKind.PunchCivilian, P(), Q);
      Assert.That(seeing.Mode, Is.EqualTo(CopMode.Hostile));
      Assert.That(blind.Mode, Is.EqualTo(CopMode.Patrol));
    }

    [Test]
    public void DropStarAndClear()
    {
      Cop(1, 5f);
      R.ReportCrime(S, CrimeKind.Gunshot, P(gun: true), Q);
      R.Wanted.DropStar(S, Q);
      Assert.That(S.StarLevel, Is.EqualTo(2));
      Assert.That(S.Wanted, Is.True);
      R.Wanted.DropStar(S, Q); R.Wanted.DropStar(S, Q);
      Assert.That(S.StarLevel, Is.EqualTo(0));
      Assert.That(S.Wanted, Is.False);
      Assert.That(S.Cop(1).Mode, Is.EqualTo(CopMode.Patrol));
    }
  }
}
