// W2-07 review (ai-programmer): gaps not covered by PoliceRulesTests.
using System.Collections.Generic;
using NUnit.Framework;
using Snow.Sim.Police;

namespace Snow.Sim.Tests.PoliceReviewSuite
{
  public class ReviewTests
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

    static PolicePlayerInput P(bool product = false, bool gun = false) =>
      new PolicePlayerInput { Pos = V3.Zero, HasProduct = product, GunInHand = gun };

    CopRecord Cop(int id, float x, bool sees, bool clear, CopMode mode = CopMode.Patrol)
    {
      var c = S.AddCop(id, new V3(x, 0, 0), mode);
      c.Sees = sees; c.ClearLine = clear;
      return c;
    }

    [Test]
    public void DefaultsMatchSnowConfigAndPlayLiterals()
    {
      Assert.That(T.SuspRate, Is.EqualTo(55f)); Assert.That(T.SuspGun, Is.EqualTo(20f));
      Assert.That(T.SuspDecay, Is.EqualTo(16f)); Assert.That(T.NoticeRange, Is.EqualTo(11f));
      Assert.That(T.LoseSecs, Is.EqualTo(6f)); Assert.That(T.SearchSkill, Is.EqualTo(0.95f));
      Assert.That(T.BackupSecs, Is.EqualTo(5f)); Assert.That(T.CopMax, Is.EqualTo(9));
      Assert.That(T.SuspMax, Is.EqualTo(100f)); Assert.That(T.SprintMul, Is.EqualTo(1.4f));
      Assert.That(T.ProductInHandMul, Is.EqualTo(1.5f)); Assert.That(T.StopReach, Is.EqualTo(1.9f));
      Assert.That(T.StopSecs, Is.EqualTo(1.6f)); Assert.That(T.SearchLoseDist, Is.EqualTo(12f));
      Assert.That(T.ChaseRange, Is.EqualTo(40f)); Assert.That(T.HostileRadius, Is.EqualTo(60f));
      Assert.That(T.SuspAfterLost, Is.EqualTo(40f)); Assert.That(T.SuspAfterSlip, Is.EqualTo(50f));
      Assert.That(T.BackupAfterDown, Is.EqualTo(1.5f)); Assert.That(T.BackupMinDist, Is.EqualTo(28f));
      Assert.That(T.BackupMaxDist, Is.EqualTo(50f)); Assert.That(T.BackupBelowHostiles, Is.EqualTo(2));
      Assert.That(T.PackSize, Is.EqualTo(6));
    }

    [Test]
    public void TickDoesNotAllocateInSteadyState()
    {
      for (int i = 0; i < 9; i++) Cop(i, 5 + i * 3, i % 2 == 0, true);
      var p = P(product: true, gun: true);
      S.Suspicion = 10f;
      for (int i = 0; i < 2000; i++) { S.Suspicion = 10f; R.Tick(S, Dt, p, null); } // warm up (JIT tiering)
      // The runtime can report a one-off ~24 bytes (JIT/tiering bookkeeping) in a window, independent
      // of tick count. Take the best of several runs; any per-tick heap object (>= 24 bytes) would
      // show up as >= 24 * 5000 bytes in every run, far above the bound.
      long best = long.MaxValue;
      for (int run = 0; run < 5; run++)
      {
        long before = System.GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 5000; i++) { S.Suspicion = 10f; R.Tick(S, Dt, p, null); }
        long used = System.GC.GetAllocatedBytesForCurrentThread() - before;
        if (used < best) best = used;
      }
      Assert.That(best, Is.LessThan(1024), "Tick allocates per tick");
    }

    [Test]
    public void ResolveStopDrawsOnePerPackWithSpecialsOnlyFromGivenStream()
    {
      var rng = new SimRandom(7);
      var mirror = new SimRandom(7);
      var packs = new List<int> { 0, 3, 0, 6, 1 };
      R.ResolveStop(S, rng.Police, 0, packs, V3.Zero, null);
      for (int i = 0; i < 3; i++) mirror.Police.Next01();
      Assert.That(rng.Police.Next01(), Is.EqualTo(mirror.Police.Next01()), "3 draws (packs with specials), in order");
      Assert.That(rng.Street.Next01(), Is.EqualTo(mirror.Street.Next01()), "no other stream touched");
      Assert.That(rng.Combat.Next01(), Is.EqualTo(mirror.Combat.Next01()));
    }

    [Test]
    public void UnwitnessedCrimeWhileWantedChangesNothing()
    {
      Cop(1, 5, true, true);
      R.ReportCrime(S, CrimeKind.Gunshot, P(), Q);
      var far = Cop(2, 30, false, false);
      S.Cops[0].Sees = false; S.Cops[0].ClearLine = false; S.Cops[0].Mode = CopMode.Patrol;
      S.LostT = 3f;
      Assert.That(R.ReportCrime(S, CrimeKind.Gunshot, P(), Q), Is.True, "still wanted");
      Assert.That(S.LostT, Is.EqualTo(3f));
      Assert.That(far.Mode, Is.EqualTo(CopMode.Patrol));
    }

    [Test]
    public void LosingChaseDoesNotSpawnBackupSameFrame()
    {
      R.ReportCrime(S, CrimeKind.Gunshot, P(), Q, -1); // no cops: unwitnessed, set by hand
      S.Wanted = true; S.LostT = T.LoseSecs - Dt / 2; S.BackupT = 0f;
      var r = R.Tick(S, Dt, P(), Q);
      Assert.That(S.Wanted, Is.False);
      Assert.That(r.SpawnBackup, Is.False);
      Assert.That(S.Suspicion, Is.EqualTo(T.SuspAfterLost));
    }

    [Test]
    public void SearcherBeyond60mStaysSearchingOnWantedAndStandsDownAfter()
    {
      var searcher = Cop(1, 70, false, false, CopMode.Search);
      Cop(2, 5, true, true);
      R.ReportCrime(S, CrimeKind.Gunshot, P(), Q);
      Assert.That(searcher.Mode, Is.EqualTo(CopMode.Search), "as today: only cops within 60 m turn hostile");
      S.Cops[1].Sees = false; S.Cops[1].ClearLine = false;
      for (int i = 0; i < 200 && S.Wanted; i++) R.Tick(S, Dt, P(), Q);
      Assert.That(S.Wanted, Is.False);
      Assert.That(searcher.Mode, Is.EqualTo(CopMode.Patrol));
    }

    [Test]
    public void LastSearcherInListIsTheOneThatStops()
    {
      Cop(1, 1.0f, false, false, CopMode.Search);
      Cop(2, 1.5f, false, false, CopMode.Search);
      R.Tick(S, Dt, P(), Q);
      Assert.That(S.StopCopId, Is.EqualTo(2));
    }
  }
}
