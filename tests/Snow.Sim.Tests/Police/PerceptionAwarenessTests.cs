// M1-08: sight cone, LOS, act rates, falloff, Known, Lights Out, recognition, decay (GAME_PLAN 9.1).
using NUnit.Framework;
using Snow.Sim.Police;

namespace Snow.Sim.Tests.PolicePerceptionSuite
{
  public class PerceptionAwarenessTests : PerceptionFixture
  {
    [Test]
    public void TuningComesFromPoliceJson()
    {
      Assert.That(R.LegacyRules, Is.False);
      Assert.That(T.RateProductInHand, Is.EqualTo(80f));
      Assert.That(T.RateProductConcealed, Is.EqualTo(35f));
      Assert.That(T.ConcealedWithinM, Is.EqualTo(11f));
      Assert.That(T.RatePistolInHand, Is.EqualTo(40f));
      Assert.That(T.RateSprinting, Is.EqualTo(15f));
      Assert.That(T.SprintingWithinM, Is.EqualTo(8f));
      Assert.That(T.RateTrespassing, Is.EqualTo(25f));
      Assert.That(T.CallerInvestigateGain, Is.EqualTo(40f));
      Assert.That(T.StarsCap, Is.EqualTo(3));
      Assert.That(T.SightRangeM, Is.EqualTo(20f));
      Assert.That(T.HalfAngleDeg, Is.EqualTo(55f));
      Assert.That(T.NearRadiusM, Is.EqualTo(3f));
    }

    [Test]
    public void LegacyStaysTheDefault()
    {
      Assert.That(new PoliceRules(new PoliceTuning()).LegacyRules, Is.True);
    }

    [TestCase("inHand", 80f)]
    [TestCase("concealed", 35f)]
    [TestCase("pistol", 40f)]
    [TestCase("sprint", 15f)]
    [TestCase("trespass", 25f)]
    public void ActRateAtCloseRange(string act, float perSec)
    {
      Cop(1, 2f);
      var p = P(inHand: act == "inHand", product: act == "concealed", gun: act == "pistol",
                sprint: act == "sprint", trespass: act == "trespass");
      Run(1f, p);
      Assert.That(S.Cop(1).Awareness, Is.EqualTo(perSec).Within(0.05f));
    }

    [Test]
    public void ActsAdd()
    {
      Cop(1, 2f);
      Run(0.5f, P(inHand: true, gun: true, trespass: true));
      Assert.That(S.Cop(1).Awareness, Is.EqualTo((80f + 40f + 25f) * 0.5f).Within(0.05f));
    }

    [Test]
    public void ConcealedOnlyWithin11m()
    {
      Cop(1, 12f);
      Run(1f, P(product: true));
      Assert.That(S.Cop(1).Sees, Is.True);
      Assert.That(S.Cop(1).Awareness, Is.EqualTo(0f));
    }

    [Test]
    public void SprintingOnlyWithin8m()
    {
      Cop(1, 9f);
      Run(1f, P(sprint: true));
      Assert.That(S.Cop(1).Awareness, Is.EqualTo(0f));
    }

    [Test]
    public void DistanceFalloff()
    {
      Cop(1, 11.5f); // distF = 1 - (11.5 - 3) / (20 - 3) = 0.5
      Run(1f, P(inHand: true));
      Assert.That(S.Cop(1).Awareness, Is.EqualTo(40f).Within(0.05f));
    }

    [Test]
    public void LightsOutMultipliesFill()
    {
      Cop(1, 2f);
      Run(0.5f, P(inHand: true, lightsOut: true));
      Assert.That(S.Cop(1).Awareness, Is.EqualTo(60f).Within(0.05f));
    }

    [Test]
    public void KnownMultipliesFillAndAddsRecognition()
    {
      S.Known = 0.5f;
      Cop(1, 2f);
      Run(0.25f, P(inHand: true));
      // acts 80 x (1 + 0.5) x distF 1 = 120/s, recognition 30 x 0.5 = 15/s (cap 50)
      Assert.That(S.Cop(1).Awareness, Is.EqualTo((120f + 15f) * 0.25f).Within(0.05f));
    }

    [Test]
    public void RecognitionAloneCapsAt100K()
    {
      S.Known = 0.9f;
      Cop(1, 10f); // in cone, within 6 + 14 x 0.9 = 18.6 m
      // Awareness only (PoliceRules.Tick would also fade K at 0 stars, M1-09).
      void RunAwareness(float sec) { for (int i = 0; i < (int)System.Math.Round(sec / Dt); i++) { R.Awareness.UpdateSight(S, P()); R.Awareness.Tick(S, Dt, P(), R.Rng, Q); } }
      RunAwareness(2f);
      Assert.That(S.Cop(1).Awareness, Is.EqualTo(54f).Within(0.05f)); // 27/s
      RunAwareness(5f);
      Assert.That(S.Cop(1).Awareness, Is.EqualTo(90f).Within(0.01f));
    }

    [Test]
    public void KnownWidensSightAndConcealedRange()
    {
      Cop(1, 13f);
      Run(0.5f, P(product: true));
      Assert.That(S.Cop(1).Awareness, Is.EqualTo(0f));
      S.Known = 0.5f; // concealed range 11 x 1.3 = 14.3 m, sight 26 m
      Run(0.5f, P(product: true));
      Assert.That(S.Cop(1).Awareness, Is.GreaterThan(0f));
      Assert.That(R.Awareness.SightRange(false, 0.5f), Is.EqualTo(26f).Within(1e-4f));
    }

    [Test]
    public void ConeIsEnforcedBeyondNearRadius()
    {
      Cop(1, 10f, facingPlayer: false); // H7: today a cop sees behind him within 25 m
      Run(1f, P(inHand: true));
      Assert.That(S.Cop(1).Sees, Is.False);
      Assert.That(S.Cop(1).Awareness, Is.EqualTo(0f));
    }

    [Test]
    public void NearRadiusSeesBehind()
    {
      Cop(1, 2.5f, facingPlayer: false);
      Run(0.5f, P(inHand: true));
      Assert.That(S.Cop(1).Sees, Is.True);
      Assert.That(S.Cop(1).Awareness, Is.EqualTo(40f).Within(0.05f));
    }

    [Test]
    public void ConeEdgeIs55Degrees()
    {
      var c = Cop(1, 10f);
      double a50 = 50 * System.Math.PI / 180, a60 = 60 * System.Math.PI / 180;
      c.Facing = new V2(-(float)System.Math.Cos(a50), (float)System.Math.Sin(a50));
      R.Tick(S, Dt, P(), Q);
      Assert.That(c.Sees, Is.True);
      c.Facing = new V2(-(float)System.Math.Cos(a60), (float)System.Math.Sin(a60));
      R.Tick(S, Dt, P(), Q);
      Assert.That(c.Sees, Is.False);
    }

    [Test]
    public void CrouchCutsRange()
    {
      Cop(1, 15f);
      R.Tick(S, Dt, P(), Q);
      Assert.That(S.Cop(1).Sees, Is.True);
      R.Tick(S, Dt, P(crouch: true), Q); // 20 x 0.7 = 14 m
      Assert.That(S.Cop(1).Sees, Is.False);
    }

    [Test]
    public void LosRequiredEvenUpClose()
    {
      Cop(1, 1f, clear: false);
      Run(1f, P(inHand: true));
      Assert.That(S.Cop(1).Sees, Is.False);
      Assert.That(S.Cop(1).Awareness, Is.EqualTo(0f));
    }

    [Test]
    public void OnlyTheSeeingCopFills()
    {
      Cop(1, 5f);
      Cop(2, 5f, clear: false);
      Run(0.5f, P(inHand: true));
      Assert.That(S.Cop(1).Awareness, Is.GreaterThan(0f));
      Assert.That(S.Cop(2).Awareness, Is.EqualTo(0f));
    }

    [Test]
    public void DecayStartsAfterTwoSecondsUnseen()
    {
      var c = Cop(1, 5f, clear: false);
      c.Awareness = 50f;
      Run(1.9f, P());
      Assert.That(c.Awareness, Is.EqualTo(50f));
      Run(1.1f, P()); // 3.0 s unseen: 1 s of decay at 16/s
      Assert.That(c.Awareness, Is.EqualTo(34f).Within(0.9f));
      Run(10f, P());
      Assert.That(c.Awareness, Is.EqualTo(0f));
    }

    [Test]
    public void MeterNeverPassesMax()
    {
      Cop(1, 2f);
      Run(5f, P(inHand: true, gun: true));
      Assert.That(S.Cop(1).Awareness, Is.LessThanOrEqualTo(T.MeterMax));
    }
  }
}
