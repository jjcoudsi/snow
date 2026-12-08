using System.Collections.Generic;
using NUnit.Framework;
using Snow.Sim.Police;

namespace Snow.Sim.Tests.PoliceRulesSuite
{
  public class PoliceRulesTests
  {
    PoliceTuning T;
    PoliceRules R;
    PoliceState S;
    EventQueue Q;
    const float Dt = 0.05f;

    [SetUp]
    public void SetUp()
    {
      T = new PoliceTuning();
      R = new PoliceRules(T);
      S = new PoliceState();
      Q = new EventQueue();
    }

    static PolicePlayerInput Player(bool product = false, bool sprint = false, bool inHand = false, bool gun = false) =>
      new PolicePlayerInput { Pos = V3.Zero, HasProduct = product, Sprinting = sprint, ProductInHand = inHand, GunInHand = gun };

    CopRecord Cop(int id, float x, bool sees, bool clear, CopMode mode = CopMode.Patrol)
    {
      var c = S.AddCop(id, new V3(x, 0, 0), mode);
      c.Sees = sees; c.ClearLine = clear;
      return c;
    }

    void Run(float seconds, PolicePlayerInput p)
    {
      int n = (int)System.Math.Round(seconds / Dt);
      for (int i = 0; i < n; i++) R.Tick(S, Dt, p, Q);
    }

    List<SimEvent> Drain() { var l = new List<SimEvent>(); Q.Drain(l); return l; }

    // ---- suspicion ----

    [Test]
    public void SuspicionRisesWhenCloseCopSeesProduct()
    {
      Cop(1, 5, sees: true, clear: true);
      R.Tick(S, 0.1f, Player(product: true), Q);
      Assert.That(S.Suspicion, Is.EqualTo(T.SuspRate * 0.1f).Within(1e-4));
    }

    [Test]
    public void SuspicionMultipliersForSprintAndProductInHand()
    {
      Cop(1, 5, true, true);
      R.Tick(S, 0.1f, Player(product: true, sprint: true, inHand: true), Q);
      Assert.That(S.Suspicion, Is.EqualTo(T.SuspRate * 1.4f * 1.5f * 0.1f).Within(1e-3));
    }

    [Test]
    public void NoRiseWhenCopIsBeyondNoticeRangeOrBlind()
    {
      Cop(1, 15, sees: true, clear: true);   // sees but too far for product
      Cop(2, 3, sees: false, clear: true);   // close but not looking
      R.Tick(S, 1f, Player(product: true), Q);
      Assert.That(S.Suspicion, Is.EqualTo(0f));
    }

    [Test]
    public void GunInHandRisesWhenAnyCopSees()
    {
      Cop(1, 18, true, true);
      R.Tick(S, 0.5f, Player(gun: true), Q);
      Assert.That(S.Suspicion, Is.EqualTo(T.SuspGun * 0.5f).Within(1e-4));
    }

    [Test]
    public void SuspicionDecaysAndClampsAtZero()
    {
      S.Suspicion = 20f;
      R.Tick(S, 0.5f, Player(), Q);
      Assert.That(S.Suspicion, Is.EqualTo(20f - T.SuspDecay * 0.5f).Within(1e-4));
      R.Tick(S, 10f, Player(), Q);
      Assert.That(S.Suspicion, Is.EqualTo(0f));
    }

    [Test]
    public void SuspicionCapsAtMax()
    {
      Cop(1, 50, false, false); // far patrol, keeps a cop around
      Cop(2, 5, true, true);
      S.Suspicion = 99f;
      R.Tick(S, 1f, Player(product: true), Q);
      Assert.That(S.Suspicion, Is.EqualTo(T.SuspMax));
    }

    [Test]
    public void SeenDealAddsSuspDealCappedAndOnlyActiveCopsCount()
    {
      var raid = Cop(1, 5, sees: true, clear: true, mode: CopMode.Raid);
      Cop(2, 5, sees: true, clear: true, mode: CopMode.Down);
      Cop(3, 5, sees: false, clear: true);
      Assert.That(R.ReportDeal(S), Is.False);
      Assert.That(S.Suspicion, Is.EqualTo(0f));

      raid.Mode = CopMode.Patrol;
      S.Suspicion = 10f;
      Assert.That(R.ReportDeal(S), Is.True);
      Assert.That(S.Suspicion, Is.EqualTo(10f + T.SuspDeal));
      Assert.That(R.ReportDeal(S), Is.True);
      Assert.That(S.Suspicion, Is.EqualTo(T.SuspMax));
      Assert.That(S.Wanted, Is.False, "a seen deal raises suspicion, never a star");
    }

    // ---- star thresholds ----

    [Test]
    public void FullSuspicionSendsNearestPatrolToSearchButGivesNoStar()
    {
      var far = Cop(1, 40, false, false);
      var near = Cop(2, 8, true, true);
      S.Suspicion = 99.9f;
      R.Tick(S, 0.1f, Player(product: true), Q);
      Assert.That(near.Mode, Is.EqualTo(CopMode.Search));
      Assert.That(far.Mode, Is.EqualTo(CopMode.Patrol));
      Assert.That(S.Wanted, Is.False);
      Assert.That(S.Stars(T), Is.EqualTo(0));
      Assert.That(Drain().Exists(e => e.Kind == SimEventKind.Note && e.Text == PoliceText.Stop));
    }

    [Test]
    public void WitnessedCrimeGivesWantedStarAndFullSuspicion()
    {
      var c = Cop(1, 10, sees: true, clear: true);
      bool wanted = R.ReportCrime(S, CrimeKind.Gunshot, Player(), Q);
      Assert.That(wanted, Is.True);
      Assert.That(S.Stars(T), Is.EqualTo(1));
      Assert.That(S.Suspicion, Is.EqualTo(T.SuspMax));
      Assert.That(c.Mode, Is.EqualTo(CopMode.Hostile));
      var ev = Drain();
      Assert.That(ev.Exists(e => e.Kind == SimEventKind.StarsChanged && e.Value == 1));
    }

    [Test]
    public void InstantWantedTurnsCopsWithin60mHostile()
    {
      Cop(1, 10, true, true);
      var mid = Cop(2, 59, false, false);
      var far = Cop(3, 61, false, false);
      R.ReportCrime(S, CrimeKind.Gunshot, Player(), Q);
      Assert.That(mid.Mode, Is.EqualTo(CopMode.Hostile));
      Assert.That(far.Mode, Is.EqualTo(CopMode.Patrol));
    }

    [Test]
    public void LosingThemDropsStarAfterLoseSecs()
    {
      var c = Cop(1, 10, true, true);
      R.ReportCrime(S, CrimeKind.Gunshot, Player(), Q);
      c.Sees = false; c.ClearLine = false;
      Run(T.LoseSecs - 0.5f, Player());
      Assert.That(S.Wanted, Is.True);
      Run(1f, Player());
      Assert.That(S.Wanted, Is.False);
      Assert.That(S.Stars(T), Is.EqualTo(0));
      Assert.That(S.Suspicion, Is.EqualTo(T.SuspAfterLost).Within(T.SuspDecay * 1f));
      Assert.That(c.Mode, Is.EqualTo(CopMode.Patrol));
    }

    [Test]
    public void HostileCopWithClearLineKeepsChaseAlive()
    {
      var c = Cop(1, 30, true, true);
      R.ReportCrime(S, CrimeKind.Gunshot, Player(), Q);
      c.Sees = false; // behind it, but nothing in the way and within 40 m
      Run(T.LoseSecs * 2, Player());
      Assert.That(S.Wanted, Is.True);
    }

    // ---- line of sight required for instant wanted (BUGS H6) ----

    [Test]
    public void GunshotWithoutLineOfSightGivesNoWanted()
    {
      // Today a cop within 30 m (or 60 m) turned hostile through walls.
      var c = Cop(1, 10, sees: false, clear: false);
      bool wanted = R.ReportCrime(S, CrimeKind.Gunshot, Player(), Q);
      Assert.That(wanted, Is.False);
      Assert.That(S.Stars(T), Is.EqualTo(0));
      Assert.That(c.Mode, Is.EqualTo(CopMode.Patrol));
      Assert.That(Drain(), Is.Empty);
    }

    [Test]
    public void ClearLineOutsideConeIsNotAWitnessForBystanders()
    {
      Cop(1, 10, sees: false, clear: true);
      Assert.That(R.ReportCrime(S, CrimeKind.Gunshot, Player(), Q), Is.False);
    }

    [Test]
    public void VictimWithClearLineWitnesses()
    {
      Cop(1, 1.5f, sees: false, clear: true);
      Assert.That(R.ReportCrime(S, CrimeKind.PunchCop, Player(), Q, victimCopId: 1), Is.True);
    }

    [Test]
    public void VictimBehindCoverDoesNotWitness()
    {
      Cop(1, 20, sees: false, clear: false);
      Assert.That(R.ReportCrime(S, CrimeKind.HitCop, Player(), Q, victimCopId: 1), Is.False);
      Assert.That(S.Wanted, Is.False);
    }

    [Test]
    public void RaidCopWitnessesAndTurnsHostile()
    {
      var raid = Cop(1, 10, sees: true, clear: true, mode: CopMode.Raid);
      Assert.That(R.ReportCrime(S, CrimeKind.Gunshot, Player(), Q), Is.True);
      Assert.That(raid.Mode, Is.EqualTo(CopMode.Hostile));
    }

    [Test]
    public void DownedCopIsNoWitness()
    {
      Cop(1, 5, sees: true, clear: true, mode: CopMode.Down);
      Assert.That(R.ReportCrime(S, CrimeKind.Gunshot, Player(), Q, victimCopId: 1), Is.False);
    }

    // ---- search ----

    [Test]
    public void SearcherInReachStartsStopThatFreezesAndComesDue()
    {
      var c = Cop(1, 1.5f, true, true, CopMode.Search);
      R.Tick(S, Dt, Player(product: true), Q);
      Assert.That(S.InStop, Is.True);
      Assert.That(S.StopCopId, Is.EqualTo(1));
      float susp = S.Suspicion;
      var r = R.Tick(S, 1.0f, Player(product: true), Q);
      Assert.That(r.StopDue, Is.False);
      Assert.That(S.Suspicion, Is.EqualTo(susp), "street frozen during a stop");
      r = R.Tick(S, 0.7f, Player(product: true), Q);
      Assert.That(r.StopDue, Is.True);
    }

    [Test]
    public void StopEndsCleanWithNoProduct()
    {
      Cop(1, 1.5f, true, true, CopMode.Search);
      S.Suspicion = 100;
      R.Tick(S, Dt, Player(), Q);
      var o = R.ResolveStop(S, new Pcg32(1, 2), 0, new List<int> { 0, 0 }, V3.Zero, Q);
      Assert.That(o.Found, Is.False);
      Assert.That(o.CopId, Is.EqualTo(1));
      Assert.That(S.InStop, Is.False);
      Assert.That(S.Suspicion, Is.EqualTo(0f));
      Assert.That(S.Cop(1).Mode, Is.EqualTo(CopMode.Patrol));
      Assert.That(Drain().Exists(e => e.Text == PoliceText.SearchClean));
    }

    [Test]
    public void LooseCansAreAlwaysFound()
    {
      Cop(1, 1.5f, true, true, CopMode.Search);
      R.Tick(S, Dt, Player(product: true), Q);
      var o = R.ResolveStop(S, new Pcg32(1, 2), 3, null, V3.Zero, Q);
      Assert.That(o.Found, Is.True);
    }

    [Test]
    public void PackFindRateMatchesSpecialsOverSixTimesSkill()
    {
      var rng = new Pcg32(7, 11);
      int found = 0, n = 20000;
      var packs = new List<int> { 3 };
      for (int i = 0; i < n; i++)
      {
        var s = new PoliceState { StopCopId = -1 };
        if (R.ResolveStop(s, rng, 0, packs, V3.Zero, null).Found) found++;
      }
      Assert.That(found / (double)n, Is.EqualTo(3 / 6.0 * T.SearchSkill).Within(0.015));
    }

    [Test]
    public void SearcherLosesPlayerOutOfSightBeyond12m()
    {
      var c = Cop(1, 20, sees: false, clear: false, mode: CopMode.Search);
      S.Suspicion = 100;
      Run(T.LoseSecs - 0.2f, Player());
      Assert.That(c.Mode, Is.EqualTo(CopMode.Search));
      float t = 0f;
      while (c.Mode == CopMode.Search && t < 1f) { R.Tick(S, Dt, Player(), Q); t += Dt; }
      Assert.That(c.Mode, Is.EqualTo(CopMode.Patrol));
      Assert.That(S.Suspicion, Is.EqualTo(T.SuspAfterSlip));
      Assert.That(S.Wanted, Is.False);
    }

    [Test]
    public void SearcherInSightKeepsSearching()
    {
      var c = Cop(1, 20, sees: true, clear: true, mode: CopMode.Search);
      Run(T.LoseSecs * 2, Player());
      Assert.That(c.Mode, Is.EqualTo(CopMode.Search));
      Assert.That(c.Lost, Is.EqualTo(0f));
    }

    [Test]
    public void WitnessedCrimeDuringStopCancelsStop()
    {
      Cop(1, 1.5f, true, true, CopMode.Search);
      R.Tick(S, Dt, Player(), Q);
      Assert.That(S.InStop, Is.True);
      R.ReportCrime(S, CrimeKind.PunchCop, Player(), Q, victimCopId: 1);
      Assert.That(S.InStop, Is.False);
      Assert.That(S.Wanted, Is.True);
    }

    // ---- backup, downs, resets ----

    [Test]
    public void BackupRequestedWhenFewHostilesAndTimerSpent()
    {
      Cop(1, 10, true, true);
      R.ReportCrime(S, CrimeKind.Gunshot, Player(), Q);
      var r = R.Tick(S, Dt, Player(), Q);
      Assert.That(r.SpawnBackup, Is.True);
      Assert.That(S.BackupT, Is.EqualTo(T.BackupSecs));
      r = R.Tick(S, Dt, Player(), Q);
      Assert.That(r.SpawnBackup, Is.False);
    }

    [Test]
    public void NoBackupAtCopCap()
    {
      T.CopMax = 1;
      Cop(1, 10, true, true);
      R.ReportCrime(S, CrimeKind.Gunshot, Player(), Q);
      Assert.That(R.Tick(S, Dt, Player(), Q).SpawnBackup, Is.False);
    }

    [Test]
    public void CopDownedCutsBackupTimer()
    {
      Cop(1, 10, true, true); Cop(2, 12, true, true); Cop(3, 14, true, true);
      R.ReportCrime(S, CrimeKind.Gunshot, Player(), Q);
      S.BackupT = 5f;
      R.CopDowned(S, 1, Q);
      Assert.That(S.Cop(1).Mode, Is.EqualTo(CopMode.Down));
      Assert.That(S.BackupT, Is.EqualTo(T.BackupAfterDown));
    }

    [Test]
    public void ClearAndNewDayResetHeat()
    {
      var c = Cop(1, 10, true, true);
      R.ReportCrime(S, CrimeKind.Gunshot, Player(), Q);
      R.Clear(S, Q);
      Assert.That(S.Wanted, Is.False);
      Assert.That(S.Suspicion, Is.EqualTo(0f));
      Assert.That(c.Mode, Is.EqualTo(CopMode.Patrol));
      R.NewDay(S);
      Assert.That(S.Cops, Is.Empty);
    }

    [Test]
    public void DeterministicStopOutcomeForSameSeed()
    {
      var packs = new List<int> { 1, 2, 6, 0, 4 };
      var a = new List<bool>(); var b = new List<bool>();
      var ra = new SimRandom(99).Police; var rb = new SimRandom(99).Police;
      for (int i = 0; i < 50; i++)
      {
        a.Add(R.ResolveStop(new PoliceState(), ra, 0, packs, V3.Zero, null).Found);
        b.Add(R.ResolveStop(new PoliceState(), rb, 0, packs, V3.Zero, null).Found);
      }
      Assert.That(a, Is.EqualTo(b));
    }
  }
}
