// M1-08: hearing (gunshot 40 m, fight 12 m, sprint 5 m, each wall halves, 0.3-0.6 s reaction on the
// police stream) and the caller investigate path (GAME_PLAN 9.1, 8.1). Neither ever adds a star.
using NUnit.Framework;
using Snow.Sim.Police;

namespace Snow.Sim.Tests.PolicePerceptionSuite
{
  public class PerceptionHearingTests : PerceptionFixture
  {
    static readonly V3 Spot = new V3(0, 0, 0);

    [Test]
    public void GunshotHeardAt40mThenInvestigates()
    {
      var c = Cop(1, 39f, facingPlayer: false);
      Assert.That(R.ReportSound(S, SoundKind.Gunshot, Spot, null), Is.EqualTo(1));
      Assert.That(c.HeardT, Is.InRange(0.3f, 0.6f));
      Assert.That(c.Mode, Is.EqualTo(CopMode.Patrol));
      Run(0.65f, P());
      Assert.That(c.Mode, Is.EqualTo(CopMode.Investigate));
      Assert.That(c.InvestigatePos, Is.EqualTo(Spot));
      Assert.That(S.StarLevel, Is.EqualTo(0));
    }

    [Test]
    public void GunshotNotHeardBeyond40m()
    {
      var c = Cop(1, 41f);
      Assert.That(R.ReportSound(S, SoundKind.Gunshot, Spot, null), Is.EqualTo(0));
      Assert.That(c.HeardT, Is.LessThan(0f));
    }

    [TestCase(SoundKind.Gunshot, 0, 39f, true)]
    [TestCase(SoundKind.Gunshot, 1, 21f, false)]
    [TestCase(SoundKind.Gunshot, 1, 19f, true)]
    [TestCase(SoundKind.Gunshot, 2, 11f, false)]
    [TestCase(SoundKind.Gunshot, 2, 9f, true)]
    [TestCase(SoundKind.Fight, 0, 11.5f, true)]
    [TestCase(SoundKind.Fight, 0, 12.5f, false)]
    [TestCase(SoundKind.Fight, 1, 6.5f, false)]
    [TestCase(SoundKind.Sprint, 0, 4.5f, true)]
    [TestCase(SoundKind.Sprint, 1, 3f, false)]
    public void RadiusHalvesPerWall(SoundKind kind, int walls, float dist, bool heard)
    {
      Cop(1, dist, clear: walls == 0);
      int n = R.ReportSound(S, kind, Spot, new[] { walls });
      Assert.That(n == 1, Is.EqualTo(heard));
    }

    [Test]
    public void SprintingNearAnUnseeingCopIsHeardInTick()
    {
      var c = Cop(1, 4f, facingPlayer: false);
      c.ClearLine = false; c.WallsToPlayer = 0; // no LOS (a car), no wall for sound
      Run(0.7f, P(sprint: true));
      Assert.That(c.Mode, Is.EqualTo(CopMode.Investigate));
      var far = Cop(2, 6f, facingPlayer: false, clear: false);
      far.WallsToPlayer = 0;
      Run(0.7f, P(sprint: true));
      Assert.That(far.Mode, Is.EqualTo(CopMode.Patrol));
    }

    [Test]
    public void ReactionDelayDrawsFromThePoliceStream()
    {
      var c = Cop(1, 10f);
      R.ReportSound(S, SoundKind.Fight, Spot, null);
      float u = new SimRandom(Seed).Police.Next01();
      Assert.That(c.HeardT, Is.EqualTo(0.3f + 0.3f * u).Within(1e-5f));
    }

    [Test]
    public void ChasingSearchingAndDownCopsDoNotInvestigate()
    {
      Cop(1, 5f, mode: CopMode.Hostile);
      Cop(2, 5f, mode: CopMode.Search);
      Cop(3, 5f, mode: CopMode.Down);
      Cop(4, 5f, mode: CopMode.Raid);
      Assert.That(R.ReportSound(S, SoundKind.Gunshot, Spot, null), Is.EqualTo(0));
    }

    [Test]
    public void HearingNeverAddsStars()
    {
      Cop(1, 30f, facingPlayer: false);
      R.ReportSound(S, SoundKind.Gunshot, Spot, null);
      Run(10f, P());
      Assert.That(S.StarLevel, Is.EqualTo(0));
      Assert.That(S.Wanted, Is.False);
    }

    [Test]
    public void UnwitnessedGunshotGivesNoStarButSoundStillInvestigates()
    {
      var c = Cop(1, 25f, facingPlayer: false);
      Assert.That(R.ReportCrime(S, CrimeKind.Gunshot, P(gun: true), Q), Is.False);
      Assert.That(S.StarLevel, Is.EqualTo(0));
      R.ReportSound(S, SoundKind.Gunshot, Spot, null);
      Run(0.7f, P());
      Assert.That(c.Mode, Is.EqualTo(CopMode.Investigate));
    }

    [Test]
    public void InvestigatingCopLooksAroundThenPatrols()
    {
      var c = Cop(1, 10f, facingPlayer: false);
      R.ReportSound(S, SoundKind.Fight, new V3(10.5f, 0, 0), null);
      Run(0.7f, P());
      Assert.That(c.Mode, Is.EqualTo(CopMode.Investigate));
      Run(T.InvestigateLookSec - 0.8f, P());
      Assert.That(c.Mode, Is.EqualTo(CopMode.Investigate));
      Run(1f, P());
      Assert.That(c.Mode, Is.EqualTo(CopMode.Patrol));
    }

    [Test]
    public void CallerSendsNearestFreeCopWithMeterGain()
    {
      var spot = new V3(50, 0, 0);
      var near = Cop(1, 60f, facingPlayer: false);
      var far = Cop(2, 120f, facingPlayer: false);
      var busy = Cop(3, 51f, mode: CopMode.Hostile);
      near.Awareness = 10f;
      Assert.That(R.CallerInvestigate(S, spot, Q), Is.EqualTo(1));
      Assert.That(near.Mode, Is.EqualTo(CopMode.Investigate));
      Assert.That(near.InvestigatePos, Is.EqualTo(spot));
      Assert.That(near.Awareness, Is.EqualTo(10f + T.CallerInvestigateGain));
      Assert.That(far.Mode, Is.EqualTo(CopMode.Patrol));
      Assert.That(far.Awareness, Is.EqualTo(0f));
      Assert.That(busy.Mode, Is.EqualTo(CopMode.Hostile));
      Assert.That(S.StarLevel, Is.EqualTo(0));
      Assert.That(Drain().Exists(e => e.Kind == SimEventKind.StarsChanged), Is.False);
    }

    [Test]
    public void CallerGainHoldsWhileInvestigatingAndCapsAtMax()
    {
      var c = Cop(1, 60f, facingPlayer: false, clear: false);
      c.Awareness = 90f;
      R.CallerInvestigate(S, new V3(50, 0, 0), Q);
      Assert.That(c.Awareness, Is.EqualTo(T.MeterMax));
      Run(3f, P()); // unseen > 2 s, but investigating: no decay
      Assert.That(c.Awareness, Is.EqualTo(T.MeterMax));
      Assert.That(c.Mode, Is.EqualTo(CopMode.Investigate)); // unseen: a full meter alone never stops you
    }

    [Test]
    public void CallerWithNoFreeCopAndLegacyModeDoNothing()
    {
      Cop(1, 5f, mode: CopMode.Down);
      Assert.That(R.CallerInvestigate(S, Spot, Q), Is.EqualTo(-1));
      var legacy = new PoliceRules(new PoliceTuning());
      var s2 = new PoliceState(); s2.AddCop(1, new V3(5, 0, 0));
      Assert.That(legacy.CallerInvestigate(s2, Spot, Q), Is.EqualTo(-1));
      Assert.That(legacy.ReportSound(s2, SoundKind.Gunshot, Spot, null), Is.EqualTo(0));
      Assert.That(s2.Cops[0].Mode, Is.EqualTo(CopMode.Patrol));
    }
  }
}
