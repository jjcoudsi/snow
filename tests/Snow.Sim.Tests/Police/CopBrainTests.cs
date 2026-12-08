// M1-10: cop brain transitions, fairness rules 1-7, accuracy, backup/despawn, stuck watchdog and a 30-minute bot run.
using System;
using System.Collections.Generic;
using NUnit.Framework;
using Snow.Sim.Police;
using Snow.Sim.Tests.Core;

namespace Snow.Sim.Tests.CopBrainSuite
{
  /// <summary>Square grid of nodes every 12 m from -60 to 60; every node is an intersection.</summary>
  sealed class GridNav : ICopNav
  {
    public const float Step = 12f; public const int N = 11;
    public int Nearest(V2 p)
    {
      int ix = (int)Math.Round((p.X + 60f) / Step), iz = (int)Math.Round((p.Z + 60f) / Step);
      ix = Math.Max(0, Math.Min(N - 1, ix)); iz = Math.Max(0, Math.Min(N - 1, iz));
      return iz * N + ix;
    }
    public V2 NodePos(int n) => new V2(-60f + Step * (n % N), -60f + Step * (n / N));
    public int PatrolStep(int node, int cameFrom, IRandom rng)
    {
      var nb = new List<int>(4);
      int x = node % N, z = node / N;
      if (x > 0) nb.Add(node - 1); if (x < N - 1) nb.Add(node + 1); if (z > 0) nb.Add(node - N); if (z < N - 1) nb.Add(node + N);
      if (nb.Count > 1) nb.Remove(cameFrom);
      return nb[rng.Range(0, nb.Count)];
    }
    public int NodesWithin(V2 c, float r, List<int> into)
    {
      into.Clear();
      for (int i = 0; i < N * N; i++) if (V2.Distance(NodePos(i), c) <= r) into.Add(i);
      return into.Count;
    }
    public int NearestIntersections(V2 p, int count, List<V2> into)
    {
      into.Clear();
      var all = new List<int>(); for (int i = 0; i < N * N; i++) all.Add(i);
      all.Sort((a, b) => V2.Distance(NodePos(a), p).CompareTo(V2.Distance(NodePos(b), p)));
      for (int i = 0; i < count && i < all.Count; i++) into.Add(NodePos(all[i]));
      return into.Count;
    }
  }

  sealed class View : ICopView
  {
    public Func<V2, bool> F = _ => false;
    public bool InView(V2 p) => F(p);
  }

  public class CopBrainTests
  {
    PoliceRules R; CopBrain B; PoliceState S; EventQueue Q; GridNav Nav; View V;
    IRandom Rng;
    readonly List<CopIntent> It = new List<CopIntent>();
    const float Dt = 0.1f;
    BrainResult Last;
    int nextId = 100;

    [SetUp]
    public void SetUp()
    {
      var defs = DefsLoader.Load(TuningTests.ReadData);
      Rng = new SimRandom(21).Police;
      R = PoliceRules.ForM1(defs, Rng);
      var bt = BrainTuning.FromDefs(defs);
      bt.PoliceDoor = new V3(-60, 0, -60);
      Nav = new GridNav();
      B = new CopBrain(R.M1Tuning, bt, Nav);
      S = new PoliceState(); Q = new EventQueue(); V = new View();
    }

    BrainInput W(float speed = 0f) => new BrainInput { Day = 1, PlayerSpeedMps = speed, View = V, Rng = Rng };

    CopRecord Cop(int id, float x, float z = 0f, bool facingPlayer = true, bool clear = true)
    {
      var c = S.AddCop(id, new V3(x, 0, z));
      var to = new V2(-x, -z);
      c.Facing = facingPlayer ? to : -to; c.ClearLine = clear; c.StuckFrom = c.Pos;
      return c;
    }

    static PolicePlayerInput P(V3 pos = default, bool product = false, bool inHand = false) =>
      new PolicePlayerInput { Pos = pos, HasProduct = product || inHand, ProductInHand = inHand };

    /// <summary>One frame: rules, brain, then move each cop toward its intent (unless frozen).</summary>
    void Frame(PolicePlayerInput p, bool move = true, HashSet<int> frozen = null)
    {
      R.Tick(S, Dt, p, Q);
      Last = B.Tick(S, Dt, p, W(), Q, It);
      if (Last.SpawnBackup) B.AddBackup(S, nextId++, Last.SpawnPos);
      if (!move) return;
      foreach (var i in It)
      {
        var c = S.Cop(i.CopId);
        if (c == null || !i.Move || (frozen != null && frozen.Contains(c.Id))) continue;
        V2 to = i.MoveTo.XZ - c.Pos.XZ; float d = to.Length - i.StopAt;
        if (d <= 0f) continue;
        float step = Math.Min(d, i.Speed * Dt);
        V2 dir = to.Normalized;
        c.Pos = new V3(c.Pos.X + dir.X * step, 0, c.Pos.Z + dir.Z * step);
        if (!c.Sees) c.Facing = dir;
      }
    }

    void Run(float sec, PolicePlayerInput p, bool move = true, HashSet<int> frozen = null)
    { for (int i = 0; i < (int)Math.Round(sec / Dt); i++) Frame(p, move, frozen); }

    CopIntent IntentOf(int id) => It.Find(i => i.CopId == id);
    List<SimEvent> Drain() { var l = new List<SimEvent>(); Q.Drain(l); return l; }
    static bool Barked(List<SimEvent> ev, string id) => ev.Exists(e => e.Kind == SimEventKind.Sound && e.Cue == id);

    void Stars(int n, int witnessId)
    {
      R.Awareness.UpdateSight(S, P());
      var trig = n >= 3 ? StarTrigger.ShotCopInSight : n == 2 ? StarTrigger.PunchAnyone : StarTrigger.ResistSearch;
      R.Wanted.RaiseFloor(S, trig, P(), Q);
      Assert.That(S.StarLevel, Is.EqualTo(n));
    }

    // ------------------------------------------------------------------ transitions

    [Test]
    public void PatrolWalksTheGraphAtWalkSpeed()
    {
      var c = Cop(1, 36f, 36f, facingPlayer: false, clear: false);
      Frame(P());
      Assert.That(c.Brain, Is.EqualTo(BrainState.Patrol));
      var i = IntentOf(1);
      Assert.That(i.Move && i.Speed == 1.8f, Is.True);
      int first = c.PatrolNode;
      Run(20f, P());
      Assert.That(c.PatrolNode, Is.Not.EqualTo(first));
      Assert.That(c.Brain, Is.EqualTo(BrainState.Patrol));
    }

    [Test]
    public void PatrolToNoticeToStopToFriskToReturnToPatrol()
    {
      var c = Cop(1, 6f);
      Run(0.5f, P(inHand: true), move: false);
      Assert.That(c.Awareness, Is.GreaterThanOrEqualTo(B.Tuning.NoticeMeter));
      Assert.That(c.Brain, Is.EqualTo(BrainState.Notice));
      Assert.That(IntentOf(1).Face && !IntentOf(1).Move, Is.True);
      Assert.That(Barked(Drain(), "cop.notice.a"), Is.True);
      Run(1.2f, P(inHand: true), move: false);
      Assert.That(c.Brain, Is.EqualTo(BrainState.Stop));
      Assert.That(IntentOf(1).MoveTo, Is.EqualTo(V3.Zero)); // perceived player
      Assert.That(Barked(Drain(), "cop.stop.b"), Is.True);
      Run(2f, P(product: true));
      Assert.That(S.InStop, Is.True);
      Assert.That(c.Brain, Is.EqualTo(BrainState.Frisk));
      Assert.That(Barked(Drain(), "cop.frisk.a"), Is.True);
      R.ResolveStop(S, Rng, 0, null, V3.Zero, Q);
      Frame(P());
      Assert.That(c.Brain, Is.EqualTo(BrainState.Return));
      Run(10f, P());
      Assert.That(c.Brain, Is.EqualTo(BrainState.Patrol));
    }

    [Test]
    public void StopWithoutSightGoesToWhereHoldItWasCalled()
    {
      var c = Cop(1, 6f);
      Run(1.6f, P(inHand: true), move: false);
      Assert.That(c.Brain, Is.EqualTo(BrainState.Stop));
      c.ClearLine = false;
      Frame(P(pos: new V3(0, 0, 3f)), move: false);
      Assert.That(IntentOf(1).MoveTo, Is.EqualTo(S.StopAnchor));
    }

    [Test]
    public void InvestigateThenReturnThenPatrol()
    {
      var c = Cop(1, 24f, 0f, facingPlayer: false, clear: false);
      c.Pos = new V3(24, 0, 0);
      R.ReportSound(S, SoundKind.Gunshot, new V3(0, 0, 12), null);
      Run(1f, P(pos: new V3(-50, 0, -50)));
      Assert.That(c.Brain, Is.EqualTo(BrainState.Investigate));
      Assert.That(IntentOf(1).MoveTo, Is.EqualTo(new V3(0, 0, 12)));
      Assert.That(Barked(Drain(), "cop.investigate.a"), Is.True);
      Run(15f, P(pos: new V3(-50, 0, -50)));
      Assert.That(c.Brain, Is.AnyOf(BrainState.Return, BrainState.Patrol));
      Run(10f, P(pos: new V3(-50, 0, -50)));
      Assert.That(c.Brain, Is.EqualTo(BrainState.Patrol));
    }

    [Test]
    public void OneStarRespondersChaseAndTackleArrest()
    {
      Cop(1, 8f); Cop(2, 30f, 0, false, false); Cop(3, 40f, 0, false, false); Cop(4, -50f, 0, false, false);
      Stars(1, 1);
      Frame(P(), move: false);
      int hostile = S.Cops.FindAll(c => c.Mode == CopMode.Hostile).Count;
      Assert.That(hostile, Is.EqualTo(2));
      Assert.That(S.Cop(1).Brain, Is.EqualTo(BrainState.Chase));
      Assert.That(S.Cop(2).Mode, Is.EqualTo(CopMode.Hostile)); // nearest non-seeing
      Assert.That(S.Cop(4).Mode, Is.EqualTo(CopMode.Patrol));
      bool arrested = false; float t = 0f;
      while (!arrested && t < 10f) { Frame(P()); arrested = Last.Arrested; t += Dt; }
      Assert.That(arrested, Is.True);
      Assert.That(Last.Damage, Is.EqualTo(0)); // no batons at 1 star
    }

    [Test]
    public void TwoStarsBatonEvery1Point2Seconds()
    {
      var c = Cop(1, 1.5f);
      Stars(2, 1);
      int hits = 0, dmg = 0;
      for (int i = 0; i < 25; i++) { Frame(P(), move: false); if (IntentOf(1).Melee) { hits++; dmg += IntentOf(1).Damage; } }
      Assert.That(hits, Is.EqualTo(3)); // t = 0, 1.2, 2.4
      Assert.That(dmg, Is.EqualTo(24));
    }

    [Test]
    public void LostSightSearchesTheLkpNeverThePlayer_Rule3()
    {
      var c = Cop(1, 10f);
      Stars(2, 1);
      Frame(P(), move: false);
      c.ClearLine = false;
      var hidden = new V3(0, 0, 30f);
      Run(1f, P(), move: false); // sight lost at the origin: the ghost stays there
      Run(0.5f, P(pos: hidden), move: false); // then the player slips away unseen
      Assert.That(S.Searching, Is.True);
      Assert.That(c.Brain, Is.EqualTo(BrainState.SearchLkp));
      for (int k = 0; k < 300; k++)
      {
        Frame(P(pos: hidden));
        var i = IntentOf(1);
        if (i.Move) Assert.That(V2.Distance(i.MoveTo.XZ, hidden.XZ), Is.GreaterThan(0.01f), "steered to an unperceived player");
        if (i.Move) Assert.That(V2.Distance(i.MoveTo.XZ, S.Lkp.XZ), Is.LessThanOrEqualTo(R.M1Tuning.SearchRadius(S.StarLevel) + 0.01f));
        if (S.StarLevel == 0) break;
      }
      Assert.That(Barked(Drain(), "cop.sweep.a"), Is.True);
    }

    [Test]
    public void ThreeStarsTwoShootersTelegraphFirstShotMisses_Rule4()
    {
      for (int i = 0; i < 4; i++) Cop(i + 1, 10f + i, i * 0.5f);
      Stars(3, 1);
      Frame(P(), move: false);
      Assert.That(S.Cops.FindAll(c => c.Shooter).Count, Is.EqualTo(2));
      Assert.That(S.Cops.FindAll(c => c.Brain == BrainState.Engage).Count, Is.EqualTo(2));
      // nobody fires before 0.7 s of aiming
      var firstShot = new Dictionary<int, bool>();
      float t = Dt;
      for (int k = 0; k < 60; k++)
      {
        foreach (var i in It)
        {
          if (i.Fire)
          {
            Assert.That(t, Is.GreaterThanOrEqualTo(0.7f - 1e-3f), "fired before the telegraph");
            Assert.That(S.Cop(i.CopId).Shooter, Is.True);
            if (!firstShot.ContainsKey(i.CopId)) { firstShot[i.CopId] = true; Assert.That(i.Hit, Is.False, "first shot after acquiring must miss"); }
          }
          if (i.State == BrainState.Engage) Assert.That(i.Aiming, Is.True);
        }
        Frame(P(), move: false); t += Dt;
      }
      Assert.That(firstShot.Count, Is.EqualTo(2));
    }

    [Test]
    public void ReacquireResetsTelegraphAndForcesAMiss()
    {
      var c = Cop(1, 10f);
      Stars(3, 1);
      Run(3f, P(), move: false);
      c.ClearLine = false; Frame(P(), move: false);
      c.ClearLine = true;
      bool fired = false; float t = 0f;
      for (int k = 0; k < 30 && !fired; k++)
      {
        Frame(P(), move: false); t += Dt;
        var i = IntentOf(1);
        if (i.Fire) { fired = true; Assert.That(i.Hit, Is.False); Assert.That(t, Is.GreaterThanOrEqualTo(0.7f - 1e-3f)); }
      }
      Assert.That(fired, Is.True);
    }

    [Test]
    public void ThreeStarsHoldTwoIntersections()
    {
      Cop(1, 10f);
      for (int i = 0; i < 5; i++) Cop(2 + i, 40f + 3 * i, 20f, false, false);
      Stars(3, 1);
      Frame(P(), move: false);
      var holds = It.FindAll(i => i.State == BrainState.Hold);
      Assert.That(holds.Count, Is.EqualTo(2));
      foreach (var h in holds) Assert.That(V2.Distance(h.MoveTo.XZ, V2.Zero), Is.LessThan(17f)); // nearest nodes to the player
    }

    [Test]
    public void BackupEvery12sAtTwoStarsSpawnsOutOfViewAt30m_Rule5()
    {
      Cop(1, 8f);
      V.F = q => V2.Distance(q, V2.Zero) < 45f && q.X > 0; // the player sees the east side to 45 m
      Stars(2, 1);
      Run(11.9f, P(), move: false);
      Assert.That(S.Cops.Count, Is.EqualTo(1));
      Frame(P(), move: false);
      Assert.That(S.Cops.Count, Is.EqualTo(2));
      var b = S.Cops[1];
      Assert.That(b.IsBackup, Is.True);
      Assert.That(Awareness.Dist(b.Pos, V3.Zero), Is.GreaterThanOrEqualTo(30f));
      Assert.That(V.InView(b.Pos.XZ), Is.False);
    }

    [Test]
    public void EverythingInViewSpawnsAtThePoliceDoor()
    {
      Cop(1, 8f);
      V.F = _ => true;
      Assert.That(B.SpawnPoint(V3.Zero, V), Is.EqualTo(B.Tuning.PoliceDoor));
      V.F = _ => false;
      Assert.That(Awareness.Dist(B.SpawnPoint(V3.Zero, V), V3.Zero), Is.InRange(30f, 40f));
    }

    [Test]
    public void BackupRespectsCopCapAndResponderCount()
    {
      for (int i = 0; i < 9; i++) Cop(i + 1, 8f + i, 0f, i == 0, i == 0);
      Stars(3, 1);
      Run(30f, P(), move: false);
      Assert.That(S.Cops.Count, Is.EqualTo(9));
    }

    [Test]
    public void StarsClearedBackupDespawnsOutOfView()
    {
      Cop(1, 8f);
      var b = B.AddBackup(S, 50, new V3(20, 0, 0));
      b.Facing = new V2(-1, 0); b.ClearLine = true;
      Stars(2, 1);
      Frame(P(), move: false);
      R.Wanted.Clear(S, Q);
      V.F = q => q.X > 0 && q.X < 30; // backup is in view: walks away first
      Frame(P(), move: false);
      Assert.That(S.Cop(50), Is.Not.Null);
      Assert.That(S.Cop(50).Brain, Is.EqualTo(BrainState.Despawn));
      Assert.That(V.InView(IntentOf(50).MoveTo.XZ), Is.False);
      Run(10f, P());
      Assert.That(S.Cop(50), Is.Null);
      Assert.That(S.Cop(1), Is.Not.Null); // baseline cops stay
    }

    [Test]
    public void DownCopIsDown()
    {
      var c = Cop(1, 8f);
      Stars(2, 1);
      R.CopDowned(S, 1, Q);
      Frame(P(), move: false);
      Assert.That(c.Brain, Is.EqualTo(BrainState.Down));
      Assert.That(IntentOf(1).Move, Is.False);
      Assert.That(Barked(Drain(), "cop.ko.a"), Is.True);
    }

    // ------------------------------------------------------------------ fairness

    [Test]
    public void Rule1_IconForEveryAwareState()
    {
      var c = Cop(1, 6f);
      Run(0.5f, P(inHand: true), move: false);
      Assert.That(IntentOf(1).Icon, Is.EqualTo(CopIcon.Noticing));
      Run(1.2f, P(inHand: true), move: false);
      Assert.That(IntentOf(1).Icon, Is.EqualTo(CopIcon.Stopping));
      Assert.That(CopBrain.Icon(c), Is.EqualTo(CopIcon.Stopping));
    }

    [Test]
    public void Rule2_EveryStateChangeBarks()
    {
      Cop(1, 6f); Cop(2, 20f, 10f, false, false);
      var seen = new List<(BrainState, BrainState)>();
      var prev = new Dictionary<int, BrainState>();
      int changes = 0, barks = 0;
      void Step(PolicePlayerInput p)
      {
        foreach (var c in S.Cops) prev[c.Id] = c.Brain;
        Frame(p);
        foreach (var c in S.Cops) if (prev.TryGetValue(c.Id, out var b) && b != c.Brain) changes++;
        foreach (var i in It) if (i.Bark != null && i.State != BrainState.Engage) barks++;
      }
      for (int k = 0; k < 20; k++) Step(P(inHand: true));
      Stars(2, 1);
      for (int k = 0; k < 20; k++) Step(P());
      S.Cop(1).ClearLine = false;
      for (int k = 0; k < 40; k++) Step(P(pos: new V3(0, 0, 25)));
      R.Wanted.Clear(S, Q);
      for (int k = 0; k < 40; k++) Step(P(pos: new V3(0, 0, 25)));
      Assert.That(changes, Is.GreaterThanOrEqualTo(5));
      Assert.That(barks, Is.EqualTo(changes));
      foreach (BrainState st in Enum.GetValues(typeof(BrainState))) Assert.That(CopBrain.BarkFor(st), Is.Not.Null);
    }

    [Test]
    public void Rule6_StarsPulseWhileSeenGreyWhileHidden()
    {
      var c = Cop(1, 10f);
      Assert.That(CopBrain.StarsPulse(S), Is.False);
      Stars(2, 1);
      Frame(P(), move: false);
      Assert.That(CopBrain.StarsPulse(S), Is.True);
      c.ClearLine = false;
      Run(1f, P(), move: false);
      Assert.That(S.Searching, Is.True);
      Assert.That(CopBrain.StarsPulse(S), Is.False);
    }

    [Test]
    public void Rule7_UnwitnessedGunshotInvestigatesNoStars()
    {
      var c = Cop(1, 20f, 0, false, false);
      R.ReportCrime(S, CrimeKind.Gunshot, P(), Q);
      R.ReportSound(S, SoundKind.Gunshot, V3.Zero, null);
      Run(1f, P(), move: false);
      Assert.That(S.StarLevel, Is.EqualTo(0));
      Assert.That(c.Brain, Is.EqualTo(BrainState.Investigate));
    }

    // ------------------------------------------------------------------ accuracy

    [Test]
    public void AccuracyFormula()
    {
      var a = B.Accuracy;
      Assert.That(a.Accuracy(3, 0f, 0f, false, false), Is.EqualTo(0.40f).Within(1e-5f));
      Assert.That(a.Accuracy(3, 10f, 0f, false, false), Is.EqualTo(0.28f).Within(1e-5f));
      Assert.That(a.Accuracy(3, 10f, 3f, false, false), Is.EqualTo(0.18f).Within(1e-5f));
      Assert.That(a.Accuracy(3, 10f, 6f, false, false), Is.EqualTo(0.06f).Within(1e-5f));
      Assert.That(a.Accuracy(3, 10f, 0f, true, true), Is.EqualTo(0.05f).Within(1e-5f)); // 0.03 -> min
      Assert.That(a.Accuracy(3, 100f, 6f, true, true), Is.EqualTo(0.05f));
      Assert.That(a.Accuracy(2, 0f, 0f, false, false), Is.EqualTo(0f)); // no pistols below 3 stars
      Assert.That(a.ArmedAt(3) && !a.ArmedAt(2) && a.BatonAt(2) && !a.BatonAt(1), Is.True);
    }

    [Test]
    public void FireIntervalAndHitRate()
    {
      var rng = new SimRandom(3).Police;
      int hits = 0; float lo = 99f, hi = 0f;
      for (int i = 0; i < 20000; i++)
      {
        float iv = B.Accuracy.NextInterval(rng); lo = Math.Min(lo, iv); hi = Math.Max(hi, iv);
        if (B.Accuracy.RollHit(0.4f, false, rng)) hits++;
      }
      Assert.That(lo, Is.GreaterThanOrEqualTo(1.32f * 0.7f - 1e-4f)); Assert.That(hi, Is.LessThanOrEqualTo(1.32f * 1.3f + 1e-4f));
      Assert.That(hits / 20000f, Is.EqualTo(0.4f).Within(0.015f));
      Assert.That(B.Accuracy.RollHit(1f, true, rng), Is.False);
    }

    [Test]
    public void TracerAtPlayerOnHitAwayOnMiss()
    {
      var rng = new SimRandom(4).Police;
      var to = new V2(10, 0);
      Assert.That(B.Accuracy.TracerDir(to, true, rng), Is.EqualTo(new V2(1, 0)));
      for (int i = 0; i < 200; i++)
      {
        V2 m = B.Accuracy.TracerDir(to, false, rng);
        double deg = Math.Abs(Math.Atan2(m.Z, m.X) * 180 / Math.PI);
        Assert.That(deg, Is.InRange(3.9, 12.1));
      }
    }

    // ------------------------------------------------------------------ stuck watchdog

    [Test]
    public void StuckCopRepathsThenRepositionsOutOfViewWithin3s()
    {
      var c = Cop(1, 36f, 36f, false, false);
      V.F = q => q.X > 30f; // the cop's area is in view
      var frozen = new HashSet<int> { 1 };
      float t = 0f, repathAt = -1f, teleAt = -1f;
      for (int k = 0; k < 50 && teleAt < 0f; k++)
      {
        Frame(P(new V3(-50, 0, -50)), true, frozen); t += Dt;
        var i = IntentOf(1);
        if (i.Repath && repathAt < 0f) repathAt = t;
        if (i.Teleport) { teleAt = t; Assert.That(V.InView(i.TeleportTo.XZ), Is.False); Assert.That(c.Pos, Is.EqualTo(i.TeleportTo)); }
      }
      Assert.That(repathAt, Is.EqualTo(1.5f).Within(Dt + 1e-3f));
      Assert.That(teleAt, Is.LessThan(3.0f));
      Assert.That(teleAt, Is.GreaterThan(repathAt));
    }

    [Test]
    public void StandingStillOnPurposeIsNotStuck()
    {
      Cop(1, 10f);
      Stars(3, 1);
      Run(10f, P(), move: false); // engaged shooter stands and fires
      Assert.That(It.Exists(i => i.Teleport || i.Repath), Is.False);
    }

    /// <summary>30 simulated minutes: 4 patrols, sticky patches that freeze a cop, random wanted episodes.
    /// The longest a cop spends trying to move without making 0.2 m progress must stay within 3 s.</summary>
    [Test]
    public void BotRun30MinutesNoCopStuckOver3Seconds()
    {
      var botRng = new Pcg32(99, 5);
      for (int i = 0; i < 4; i++) Cop(i + 1, -48f + 24f * i, 12f * i, false, false);
      var sticky = new List<(V2 c, float r)>();
      for (int i = 0; i < 12; i++) sticky.Add((new V2(-60f + 120f * botRng.Next01(), -60f + 120f * botRng.Next01()), 1.5f + 2f * botRng.Next01()));
      var noProgress = new Dictionary<int, float>();
      var anchor = new Dictionary<int, V3>();
      float worst = 0f;
      V3 me = V3.Zero;
      V.F = q => V2.Distance(q, me.XZ) < 25f;
      int frames = (int)(30 * 60 / Dt);
      for (int f = 0; f < frames; f++)
      {
        if (f % 100 == 0) me = new V3(-50f + 100f * botRng.Next01(), 0, -50f + 100f * botRng.Next01());
        if (f % 3000 == 1500 && S.StarLevel == 0)
        {
          foreach (var c in S.Cops) { c.ClearLine = Awareness.Dist(c.Pos, me) < 15f; c.Facing = (me.XZ - c.Pos.XZ).Normalized; }
          R.ReportCrime(S, CrimeKind.PunchCivilian, P(me), Q);
        }
        foreach (var c in S.Cops) if (f % 10 == 0) c.ClearLine = Awareness.Dist(c.Pos, me) < 12f;
        var frozen = new HashSet<int>();
        foreach (var c in S.Cops) foreach (var st in sticky) if (V2.Distance(c.Pos.XZ, st.c) < st.r) frozen.Add(c.Id);
        Frame(P(me), true, frozen);
        Q.Drain(new List<SimEvent>());
        foreach (var i in It)
        {
          var c = S.Cop(i.CopId);
          if (c == null) continue;
          bool trying = i.Move && Awareness.Dist(c.Pos, i.MoveTo) > Math.Max(1.0f, i.StopAt + 0.1f);
          if (!anchor.ContainsKey(c.Id) || !trying || Awareness.Dist(c.Pos, anchor[c.Id]) >= 0.2f) { anchor[c.Id] = c.Pos; noProgress[c.Id] = 0f; continue; }
          noProgress[c.Id] += Dt;
          worst = Math.Max(worst, noProgress[c.Id]);
        }
      }
      TestContext.WriteLine($"worst no-progress window: {worst:0.00} s");
      Assert.That(worst, Is.LessThan(3.0f));
    }
  }
}
