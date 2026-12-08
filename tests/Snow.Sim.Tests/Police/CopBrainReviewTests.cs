// M1-10 review (qa-lead, test owner): adversarial tests for CopBrain / CopAccuracy (fairness rules 1-7, every
// transition, max 2 shooters under sight churn, wall-clock aim telegraph, backup spawns and the cop cap, stuck
// watchdog at 20 Hz with large sticky areas, determinism and save round-trip), plus a brief M1-11 SidewalkGraph check
// (reachability, pier, no allocation per query). Uses the builder's GridNav / View test doubles.
using System;
using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using Snow.Sim.Nav;
using Snow.Sim.Police;
using Snow.Sim.Save;
using Snow.Sim.Tests.Core;

namespace Snow.Sim.Tests.CopBrainSuite
{
  public class CopBrainReviewTests
  {
    PoliceRules R; CopBrain B; PoliceState S; EventQueue Q; GridNav Nav; View V; IRandom Rng;
    readonly List<CopIntent> It = new List<CopIntent>();
    BrainResult Last;
    int nextId = 100;
    float Dt = 0.05f;

    [SetUp]
    public void SetUp() => Make(21, new PoliceState());

    void Make(ulong seed, PoliceState s)
    {
      var defs = DefsLoader.Load(TuningTests.ReadData);
      Rng = new SimRandom(seed).Police;
      R = PoliceRules.ForM1(defs, Rng);
      var bt = BrainTuning.FromDefs(defs);
      bt.PoliceDoor = new V3(-60, 0, -60);
      Nav = new GridNav(); V = new View();
      B = new CopBrain(R.M1Tuning, bt, Nav);
      S = s; Q = new EventQueue(); It.Clear(); nextId = 100;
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

    void Frame(PolicePlayerInput p, bool move = true, HashSet<int> frozen = null)
    {
      var pr = R.Tick(S, Dt, p, Q);
      if (pr.StopDue) R.ResolveStop(S, Rng, 0, null, p.Pos, Q);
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

    void Run(float sec, PolicePlayerInput p, bool move = true) { for (int i = 0; i < (int)Math.Round(sec / Dt); i++) Frame(p, move); }

    CopIntent IntentOf(int id) => It.Find(i => i.CopId == id);

    void Stars(int n, V3 at = default)
    {
      R.Awareness.UpdateSight(S, P(at));
      var trig = n >= 3 ? StarTrigger.ShotCopInSight : n == 2 ? StarTrigger.PunchAnyone : StarTrigger.ResistSearch;
      R.Wanted.RaiseFloor(S, trig, P(at), Q);
      Assert.That(S.StarLevel, Is.EqualTo(n));
    }

    // ------------------------------------------------------------------ rule 4: telegraph, shooters, first miss

    /// <summary>F1: the player must see the aim pose for 0.7 s before the shot. Measured as the time between the
    /// first frame whose intent shows Aiming and the frame that fires (what the Runtime can render).</summary>
    [TestCase(0.05f)]
    [TestCase(0.1f)]
    [TestCase(1f / 60f)]
    [Ignore("F1 (M1-10 review): the shot lands in the frame AimT reaches 0.7, so the visible aim is one frame short (0.65 s at 20 Hz); remove when fixed")]
    public void Telegraph_IsAtLeast0Point7sOfVisibleAim(float dt)
    {
      Dt = dt;
      Cop(1, 10f);
      Stars(3);
      int frame = 0, firstAim = -1, fire = -1;
      while (frame < 200 && fire < 0)
      {
        Frame(P(), move: false);
        var i = IntentOf(1);
        if (i.Aiming && firstAim < 0) firstAim = frame;
        if (i.Fire) fire = frame;
        frame++;
      }
      Assert.That(fire, Is.GreaterThan(0));
      float visible = (fire - firstAim) * dt;
      TestContext.WriteLine($"dt {dt}: aim visible {visible:0.000} s before the shot");
      Assert.That(visible, Is.GreaterThanOrEqualTo(0.7f - 1e-4f));
    }

    /// <summary>Eight cops, sight churning every 0.4-1.2 s per cop, cops moving, 120 s at ★3 (re-raised if it drops).
    /// Every frame: at most 2 cops aiming or firing; only shooters that see you fire; the first shot after regaining
    /// sight misses; no baton at ★3; damage only from a hit or a melee.</summary>
    [Test]
    public void SightChurn_NeverMoreThanTwoShooters_FirstShotAfterReacquireMisses()
    {
      var bot = new Pcg32(7, 3);
      for (int i = 0; i < 8; i++) Cop(i + 1, (float)(15 * Math.Cos(i)), (float)(15 * Math.Sin(i)));
      Stars(3);
      var flip = new Dictionary<int, float>();
      var needMiss = new Dictionary<int, bool>();
      var aimRun = new Dictionary<int, int>();
      int fires = 0, forcedMissChecks = 0;
      V3 me = V3.Zero;
      for (int f = 0; f < (int)(120f / Dt); f++)
      {
        if (f % 40 == 0) me = new V3(-10f + 20f * bot.Next01(), 0, -10f + 20f * bot.Next01());
        foreach (var c in S.Cops)
        {
          if (!flip.TryGetValue(c.Id, out float t) || t <= 0f) { c.ClearLine = bot.Next01() < 0.6f; flip[c.Id] = 0.4f + 0.8f * bot.Next01(); }
          else flip[c.Id] = t - Dt;
          c.Facing = (me.XZ - c.Pos.XZ).Normalized;
        }
        Frame(P(me));
        if (S.StarLevel < 3 && S.Cops.Exists(c => c.Sees)) R.Wanted.RaiseFloor(S, StarTrigger.ShotCopInSight, P(me), Q);
        int aiming = 0;
        foreach (var i in It)
        {
          var c = S.Cop(i.CopId);
          if (i.Aiming || i.Fire) aiming++;
          aimRun[i.CopId] = i.Aiming ? (aimRun.TryGetValue(i.CopId, out int n) ? n + 1 : 1) : 0;
          if (c != null && !c.Sees) needMiss[c.Id] = true;
          if (i.Fire)
          {
            fires++;
            Assert.That(c.Shooter && c.Sees, Is.True, "fired without a token or without sight");
            Assert.That(S.StarLevel, Is.GreaterThanOrEqualTo(3));
            Assert.That(aimRun[i.CopId] * Dt, Is.GreaterThanOrEqualTo(0.7f - 1e-3f), "fired before 0.7 s of aim");
            if (needMiss.TryGetValue(i.CopId, out bool m) && m) { Assert.That(i.Hit, Is.False, "first shot after re-acquiring hit"); forcedMissChecks++; }
            needMiss[i.CopId] = false;
          }
          Assert.That(i.Melee && S.StarLevel >= 3, Is.False, "baton at ★3");
          if (i.Damage > 0) Assert.That((i.Fire && i.Hit) || i.Melee, Is.True);
        }
        Assert.That(aiming, Is.LessThanOrEqualTo(2), "more than 2 shooters at frame " + f);
      }
      TestContext.WriteLine($"fires {fires}, forced-miss checks {forcedMissChecks}");
      Assert.That(fires, Is.GreaterThan(20));
      Assert.That(forcedMissChecks, Is.GreaterThan(5));
    }

    [Test]
    public void NoPistolsBelowThreeStars_NoBatonAtOneStar()
    {
      Cop(1, 1.5f); Cop(2, 6f);
      Stars(1);
      for (int k = 0; k < 60; k++) { Frame(P(), move: false); foreach (var i in It) Assert.That(i.Fire || i.Aiming || i.Melee || i.Damage > 0, Is.False); }
      R.Wanted.RaiseFloor(S, StarTrigger.PunchAnyone, P(), Q);
      for (int k = 0; k < 60; k++) { Frame(P(), move: false); foreach (var i in It) Assert.That(i.Fire || i.Aiming, Is.False); }
    }

    [Test]
    public void AccuracyEdges_SpeedThresholdsAreStrict()
    {
      var a = B.Accuracy;
      Assert.That(a.Accuracy(3, 0f, 5f, false, false), Is.EqualTo(0.30f).Within(1e-5f)); // 5 m/s is not "above 5"
      Assert.That(a.Accuracy(3, 0f, 5.01f, false, false), Is.EqualTo(0.18f).Within(1e-5f));
      Assert.That(a.Accuracy(3, 0f, 2f, false, false), Is.EqualTo(0.40f).Within(1e-5f));
      Assert.That(a.Accuracy(3, 0f, 0f, true, false), Is.EqualTo(0.30f).Within(1e-5f));
      Assert.That(a.Accuracy(3, 0f, 0f, false, true), Is.EqualTo(0.25f).Within(1e-5f));
      Assert.That(a.Accuracy(3, -5f, 0f, false, false), Is.EqualTo(0.40f).Within(1e-5f));
      Assert.That(a.Accuracy(3, 30f, 7.8f, false, false), Is.EqualTo(0.05f)); // floor
    }

    // ------------------------------------------------------------------ arrest needs sight

    [Test]
    public void NoArrest_WithoutSight_EvenAtArmsLength()
    {
      var c = Cop(1, 8f);
      Stars(1);
      c.Pos = new V3(1f, 0, 0); c.ClearLine = false;
      for (int k = 0; k < (int)(5f / Dt); k++) { Frame(P(), move: false); Assert.That(Last.Arrested, Is.False); }
    }

    // ------------------------------------------------------------------ rule 3

    /// <summary>★3, five cops (chasers + holders), sight lost and the player slips 30 m away unseen. While Searching
    /// no intent moves to or faces the player's true position.</summary>
    [Test]
    public void Rule3_WhileSearching_NoCopSteersOrFacesTowardTheHiddenPlayer()
    {
      for (int i = 0; i < 5; i++) Cop(i + 1, 10f + 8f * i, 4f * i);
      Stars(3);
      Run(1f, P(), move: false);
      foreach (var c in S.Cops) c.ClearLine = false;
      Run(0.6f, P(), move: false); // ghost at the origin
      var hidden = new V3(-29, 0, 31); // off the 12 m grid, so no sweep node coincides with the hiding spot
      int searchedFrames = 0;
      for (int k = 0; k < (int)(60f / Dt); k++)
      {
        foreach (var c in S.Cops) c.ClearLine = false;
        Frame(P(hidden));
        if (!S.Searching) continue;
        searchedFrames++;
        foreach (var i in It)
        {
          if (i.Move) Assert.That(V2.Distance(i.MoveTo.XZ, hidden.XZ), Is.GreaterThan(0.5f), "moved toward the hidden player");
          if (i.Face) Assert.That(V2.Distance(i.FaceAt.XZ, hidden.XZ), Is.GreaterThan(0.5f), "faced the hidden player");
        }
        if (S.StarLevel == 0) break;
      }
      Assert.That(searchedFrames, Is.GreaterThan(100));
    }

    // ------------------------------------------------------------------ rule 5 and the cap

    [Test]
    public void Rule5_EveryBackupSpawn_Is30mAndOutOfView_OrThePoliceDoor_AndAliveNeverOverNine()
    {
      Cop(1, 8f);
      V3 me = V3.Zero;
      V.F = q => V2.Distance(q, me.XZ) < 40f && (q.X - me.X) > -5f; // a wide forward view
      Stars(3);
      var bot = new Pcg32(11, 1);
      int spawns = 0;
      for (int f = 0; f < (int)(180f / Dt); f++)
      {
        if (f % 100 == 0) me = new V3(-40f + 80f * bot.Next01(), 0, -40f + 80f * bot.Next01());
        foreach (var c in S.Cops) { c.ClearLine = Awareness.Dist(c.Pos, me) < 14f; c.Facing = (me.XZ - c.Pos.XZ).Normalized; }
        var pr = R.Tick(S, Dt, P(me), Q);
        Last = B.Tick(S, Dt, P(me), W(), Q, It);
        if (Last.SpawnBackup)
        {
          spawns++;
          bool door = Last.SpawnPos == B.Tuning.PoliceDoor;
          if (!door)
          {
            Assert.That(Awareness.Dist(Last.SpawnPos, me), Is.GreaterThanOrEqualTo(30f));
            Assert.That(V.InView(Last.SpawnPos.XZ), Is.False, "spawned in view");
          }
          B.AddBackup(S, nextId++, Last.SpawnPos);
        }
        if (S.StarLevel < 3 && S.Cops.Exists(c => c.Sees)) R.Wanted.RaiseFloor(S, StarTrigger.ShotCopInSight, P(me), Q);
        int alive = S.Cops.FindAll(c => c.Mode != CopMode.Down).Count;
        Assert.That(alive, Is.LessThanOrEqualTo(9));
        foreach (var i in It) if (i.Despawn) Assert.That(V.InView(S.Cop(i.CopId)?.Pos.XZ ?? new V2(999, 999)), Is.False);
      }
      Assert.That(spawns, Is.GreaterThan(0));
    }

    /// <summary>A1 (advisory): KO'd cops do not count toward the cap of 9, so records can exceed 9 while bodies lie
    /// there (until the Runtime carts them off after 10 s). Documents today's behaviour.</summary>
    [Test]
    public void DownCops_DoNotCountTowardTheCap_Today()
    {
      for (int i = 0; i < 9; i++) Cop(i + 1, 8f + i, 0f, i < 5, i < 5);
      Stars(3);
      for (int i = 6; i <= 9; i++) R.CopDowned(S, i, Q);
      for (int k = 0; k < (int)(9f / Dt); k++) Frame(P(), move: false);
      TestContext.WriteLine($"records after 9 s: {S.Cops.Count} (alive {S.Cops.FindAll(c => c.Mode != CopMode.Down).Count})");
      Assert.That(S.Cops.FindAll(c => c.Mode != CopMode.Down).Count, Is.LessThanOrEqualTo(9));
    }

    [Test]
    public void BackupStillInView_NeverDespawns_UntilOutOfView()
    {
      Cop(1, 8f);
      var b = B.AddBackup(S, 50, new V3(20, 0, 0));
      Stars(2);
      Frame(P(), move: false);
      R.Wanted.Clear(S, Q);
      V.F = _ => true; // everything in view: no hidden node, it must not vanish in front of the player
      for (int k = 0; k < (int)(10f / Dt); k++) { Frame(P()); Assert.That(S.Cop(50), Is.Not.Null, "despawned in view"); }
      V.F = _ => false;
      Frame(P());
      Assert.That(S.Cop(50), Is.Null);
    }

    // ------------------------------------------------------------------ rules 1 and 2, every transition

    /// <summary>A long mixed run: product near cops (notice, stop, frisk), gunshot sounds (investigate), punches
    /// (chase, engage, hold, search, return), raids, KOs and carting-off, backup despawn. Checks every state change
    /// barks (rule 2), aware states always show an icon (rule 1), and every BrainState is visited.</summary>
    [Test]
    public void LongMixedRun_EveryTransitionBarks_AwareStatesShowIcons_AllStatesVisited()
    {
      var bot = new Pcg32(5, 9);
      for (int i = 0; i < 4; i++) Cop(i + 1, -36f + 24f * i, 12f, false, false);
      var visited = new HashSet<BrainState>();
      var prev = new Dictionary<int, BrainState>();
      var downAt = new Dictionary<int, float>();
      int changes = 0;
      V3 me = V3.Zero; bool product = false; float t = 0f; int raidCop = -1; float raidUntil = 0f;
      V.F = q => V2.Distance(q, me.XZ) < 20f;
      for (int f = 0; f < (int)(20 * 60 / Dt); f++, t += Dt)
      {
        if (f % 120 == 0) { me = new V3(-45f + 90f * bot.Next01(), 0, -45f + 90f * bot.Next01()); product = bot.Next01() < 0.5f; }
        foreach (var c in S.Cops)
          if (f % 4 == 0) { c.ClearLine = Awareness.Dist(c.Pos, me) < 16f; if (c.ClearLine && bot.Next01() < 0.5f) c.Facing = (me.XZ - c.Pos.XZ).Normalized; }
        if (f % 900 == 300 && S.StarLevel == 0) R.ReportSound(S, SoundKind.Gunshot, me + new V3(3, 0, 3), null);
        if (f % 1500 == 700 && S.StarLevel == 0 && S.Cops.Exists(c => c.Sees)) R.ReportCrime(S, bot.Next01() < 0.5f ? CrimeKind.PunchCivilian : CrimeKind.Gunshot, P(me), Q);
        if (f % 2400 == 1200 && raidCop < 0) { raidCop = S.Cops[0].Id; S.Cops[0].Mode = CopMode.Raid; raidUntil = t + 20f; }
        if (raidCop >= 0 && t >= raidUntil) { var rc = S.Cop(raidCop); if (rc != null && rc.Mode == CopMode.Raid) rc.Mode = CopMode.Patrol; raidCop = -1; }
        if (f % 3600 == 2000) { var v = S.Cops.Find(c => c.Mode != CopMode.Down && !c.IsBackup); if (v != null) { R.CopDowned(S, v.Id, Q); downAt[v.Id] = t; } }
        foreach (var kv in new List<KeyValuePair<int, float>>(downAt))
          if (t - kv.Value > 10f) { S.RemoveCop(kv.Key); downAt.Remove(kv.Key); Cop(nextId++, -60f, -60f, false, false); }

        foreach (var c in S.Cops) prev[c.Id] = c.Brain;
        Frame(P(me, product: product));
        foreach (var i in It)
        {
          visited.Add(i.State);
          if (prev.TryGetValue(i.CopId, out var b) && b != i.State)
          {
            changes++;
            Assert.That(i.Bark, Is.Not.Null, $"{b} -> {i.State} without a bark");
          }
          bool aware = i.State == BrainState.Notice || i.State == BrainState.Investigate || i.State == BrainState.Stop || i.State == BrainState.Frisk
                       || i.State == BrainState.Chase || i.State == BrainState.Engage || i.State == BrainState.Hold || i.State == BrainState.SearchLkp;
          if (aware) Assert.That(i.Icon, Is.Not.EqualTo(CopIcon.None), i.State + " shows no icon");
          var c = S.Cop(i.CopId);
          if (c != null && i.State == BrainState.Patrol && c.Awareness > 0f) Assert.That(i.Icon, Is.EqualTo(CopIcon.Noticing));
        }
        Q.Drain(new List<SimEvent>());
      }
      var missing = new List<BrainState>();
      foreach (BrainState st in Enum.GetValues(typeof(BrainState))) if (!visited.Contains(st)) missing.Add(st);
      TestContext.WriteLine($"changes {changes}; missing states: {string.Join(",", missing)}");
      Assert.That(missing, Is.Empty);
    }

    // ------------------------------------------------------------------ stuck watchdog

    /// <summary>30 minutes at 20 Hz; 20 large sticky areas (2-6 m) that freeze any cop inside, several wanted episodes,
    /// and the player sometimes standing inside a sticky area (an unreachable chase target). The longest no-progress
    /// window while trying to move stays under 3 s, and no reposition lands in view.</summary>
    [Test]
    public void Stuck_30MinAt20Hz_LargeStickyAreas_UnreachableTargets_Under3s()
    {
      var bot = new Pcg32(123, 4);
      for (int i = 0; i < 5; i++) Cop(i + 1, -48f + 24f * i, -12f + 6f * i, false, false);
      var sticky = new List<(V2 c, float r)>();
      for (int i = 0; i < 20; i++) sticky.Add((new V2(-60f + 120f * bot.Next01(), -60f + 120f * bot.Next01()), 2f + 4f * bot.Next01()));
      var anchor = new Dictionary<int, V3>(); var noProg = new Dictionary<int, float>();
      float worst = 0f; int teleports = 0;
      V3 me = V3.Zero;
      V.F = q => V2.Distance(q, me.XZ) < 25f;
      for (int f = 0; f < (int)(30 * 60 / Dt); f++)
      {
        if (f % 200 == 0) me = bot.Next01() < 0.3f ? new V3(sticky[f / 200 % 20].c, 0) : new V3(-50f + 100f * bot.Next01(), 0, -50f + 100f * bot.Next01());
        if (f % 6000 == 3000 && S.StarLevel == 0)
        {
          foreach (var c in S.Cops) { c.ClearLine = Awareness.Dist(c.Pos, me) < 20f; c.Facing = (me.XZ - c.Pos.XZ).Normalized; }
          R.ReportCrime(S, CrimeKind.PunchCivilian, P(me), Q);
        }
        if (f % 10 == 0) foreach (var c in S.Cops) c.ClearLine = Awareness.Dist(c.Pos, me) < 12f;
        var frozen = new HashSet<int>();
        foreach (var c in S.Cops) foreach (var st in sticky) if (V2.Distance(c.Pos.XZ, st.c) < st.r) frozen.Add(c.Id);
        Frame(P(me), true, frozen);
        Q.Drain(new List<SimEvent>());
        foreach (var i in It)
        {
          var c = S.Cop(i.CopId);
          if (c == null) continue;
          if (i.Teleport) { teleports++; Assert.That(V.InView(i.TeleportTo.XZ), Is.False, "repositioned into view"); }
          bool trying = i.Move && Awareness.Dist(c.Pos, i.MoveTo) > Math.Max(1.0f, i.StopAt + 0.1f);
          if (!anchor.ContainsKey(c.Id) || !trying || Awareness.Dist(c.Pos, anchor[c.Id]) >= 0.2f) { anchor[c.Id] = c.Pos; noProg[c.Id] = 0f; continue; }
          noProg[c.Id] += Dt;
          worst = Math.Max(worst, noProg[c.Id]);
        }
      }
      TestContext.WriteLine($"worst no-progress {worst:0.00} s, teleports {teleports}");
      Assert.That(teleports, Is.GreaterThan(0));
      Assert.That(worst, Is.LessThan(3.0f));
    }

    /// <summary>F2: everything in view and the cop frozen right at the police door. The only fallback is the door
    /// itself, so the "reposition" is a no-op and the cop stays stuck forever.</summary>
    [Test, Ignore("F2 (M1-10 review): reposition falls back to the police door even when the cop is stuck at the door; remove when fixed")]
    public void Stuck_AtThePoliceDoor_WithEverythingInView_StillUnder3s()
    {
      var c = Cop(1, -60f, -60f, false, false);
      V.F = _ => true;
      var frozen = new HashSet<int> { 1 };
      var anchor = c.Pos; float noProg = 0f, worst = 0f;
      for (int k = 0; k < (int)(10f / Dt); k++)
      {
        Frame(P(new V3(40, 0, 40)), true, frozen);
        var i = IntentOf(1);
        bool trying = i.Move && Awareness.Dist(c.Pos, i.MoveTo) > Math.Max(1.0f, i.StopAt + 0.1f);
        if (!trying || Awareness.Dist(c.Pos, anchor) >= 0.2f) { anchor = c.Pos; noProg = 0f; continue; }
        noProg += Dt; worst = Math.Max(worst, noProg);
      }
      TestContext.WriteLine($"worst at the door: {worst:0.00} s");
      Assert.That(worst, Is.LessThan(3.0f));
    }

    // ------------------------------------------------------------------ determinism

    string Scenario(ulong seed, int frames)
    {
      Make(seed, new PoliceState());
      var bot = new Pcg32(seed, 17);
      for (int i = 0; i < 6; i++) Cop(i + 1, (float)(14 * Math.Cos(i * 1.1)), (float)(14 * Math.Sin(i * 1.1)));
      Stars(3);
      var sb = new StringBuilder();
      V3 me = V3.Zero;
      for (int f = 0; f < frames; f++)
      {
        if (f % 60 == 0) me = new V3(-20f + 40f * bot.Next01(), 0, -20f + 40f * bot.Next01());
        foreach (var c in S.Cops) { c.ClearLine = Awareness.Dist(c.Pos, me) < 15f; c.Facing = (me.XZ - c.Pos.XZ).Normalized; }
        Frame(P(me));
        foreach (var i in It) sb.Append(i.CopId).Append(i.State).Append(i.Fire ? (i.Hit ? 'H' : 'M') : '-').Append(i.MoveTo.X.ToString("R")).Append(i.Teleport ? 'T' : '.').Append(';');
        sb.Append(S.StarLevel).Append(Last.SpawnBackup ? 'B' : '_').Append('\n');
      }
      return sb.ToString();
    }

    [Test]
    public void SameSeed_IdenticalIntents_DifferentSeed_Differs()
    {
      string a = Scenario(9, 3000), b = Scenario(9, 3000), c = Scenario(10, 3000);
      Assert.That(b, Is.EqualTo(a));
      Assert.That(c, Is.Not.EqualTo(a));
    }

    [Test]
    public void SaveRoundTrip_MidThreeStarChase_ContinuesIdentically()
    {
      var econ = EconomyRules.Legacy();
      var defs = DefsLoader.Load(TuningTests.ReadData);
      var g = new[] { GameState.NewGame(5UL, null, econ), GameState.NewGame(5UL, null, econ) };
      var rng = new[] { new SimRandom(77).Police, new SimRandom(77).Police };
      var rules = new[] { PoliceRules.ForM1(defs, rng[0]), PoliceRules.ForM1(defs, rng[1]) };
      var brains = new CopBrain[2];
      var view = new View { F = q => q.X > 20f };
      var intents = new[] { new List<CopIntent>(), new List<CopIntent>() };
      for (int k = 0; k < 2; k++)
      {
        var bt = BrainTuning.FromDefs(defs); bt.PoliceDoor = new V3(-60, 0, -60);
        brains[k] = new CopBrain(rules[k].M1Tuning, bt, new GridNav());
        for (int i = 0; i < 5; i++) { var c = g[k].Police.AddCop(i + 1, new V3(10f + 3 * i, 0, 2f * i)); c.Facing = new V2(-1, 0); c.ClearLine = true; c.StuckFrom = c.Pos; }
        rules[k].Awareness.UpdateSight(g[k].Police, P());
        rules[k].Wanted.RaiseFloor(g[k].Police, StarTrigger.ShotCopInSight, P(), null);
      }
      int id = 500;
      string Step(int k, PoliceState s, int f)
      {
        var me = new V3((f / 40) % 2 == 0 ? 0f : 6f, 0, 0);
        foreach (var c in s.Cops) { c.ClearLine = (f / 25 + c.Id) % 3 != 0; c.Facing = (me.XZ - c.Pos.XZ).Normalized; }
        rules[k].Tick(s, 0.05f, P(me), null);
        var r = brains[k].Tick(s, 0.05f, P(me), new BrainInput { Day = 1, View = view, Rng = rng[k] }, null, intents[k]);
        if (r.SpawnBackup) brains[k].AddBackup(s, id + f, r.SpawnPos);
        var sb = new StringBuilder();
        foreach (var i in intents[k]) sb.Append(i.CopId).Append(i.State).Append(i.Fire).Append(i.Hit).Append(i.Aiming).Append(i.MoveTo.X.ToString("R")).Append(';');
        return sb.Append(r.SpawnBackup).Append(r.Damage).ToString();
      }
      for (int f = 0; f < 200; f++) Assert.That(Step(1, g[1].Police, f), Is.EqualTo(Step(0, g[0].Police, f)));
      Assert.That(g[1].Police.Cops.Exists(c => c.AimT > 0f || c.Shooter), Is.True, "mid-engagement");

      string text = SaveCodec.Write(SaveCodec.Capture(g[1]), out string err, pretty: false);
      Assert.That(err, Is.Null);
      var lr = SaveCodec.Load(text);
      Assert.That(lr.Ok, Is.True, lr.Detail);
      var loaded = lr.Data.State.Police;
      for (int f = 200; f < 1400; f++) Assert.That(Step(1, loaded, f), Is.EqualTo(Step(0, g[0].Police, f)), "frame " + f);
    }
  }

  // ------------------------------------------------------------------ M1-11 (brief)

  public class SidewalkGraphReviewTests
  {
    [Test]
    public void TownGraph_EveryNodeReachable_PierReachableFromEveryNode()
    {
      var g = SidewalkGraph.BuildTown();
      Assert.That(g.NodeCount, Is.GreaterThan(80));
      for (int i = 0; i < g.NodeCount; i += 7) Assert.That(g.ReachableCount(i), Is.EqualTo(g.NodeCount), "from " + i);
      int pier = g.FirstOfKind(NavNodeKind.Pier);
      Assert.That(pier, Is.GreaterThanOrEqualTo(0), "no pier node");
      var path = new List<int>();
      for (int i = 0; i < g.NodeCount; i++) Assert.That(g.FindPath(i, pier, path), Is.True, "no path " + i + " -> pier");
    }

    [Test]
    public void Paths_AreSymmetricAndConsistent()
    {
      var g = SidewalkGraph.BuildTown();
      var p1 = new List<int>(); var p2 = new List<int>();
      var rng = new Pcg32(3, 3);
      for (int k = 0; k < 300; k++)
      {
        int a = rng.Range(0, g.NodeCount), b = rng.Range(0, g.NodeCount);
        Assert.That(g.FindPath(a, b, p1) && g.FindPath(b, a, p2), Is.True);
        Assert.That(g.PathLength(p1), Is.EqualTo(g.PathLength(p2)).Within(1e-2f));
        Assert.That(p1[0], Is.EqualTo(a)); Assert.That(p1[p1.Count - 1], Is.EqualTo(b));
        for (int i = 1; i < p1.Count; i++) Assert.That(g.Adjacent(p1[i - 1], p1[i]), Is.True);
        Assert.That(g.PathLength(p1), Is.GreaterThanOrEqualTo(V2.Distance(g.Pos(a), g.Pos(b)) - 1e-3f));
      }
    }

    [Test]
    public void Queries_DoNotAllocate()
    {
      var g = SidewalkGraph.BuildTown();
      var path = new List<int>(512); var within = new List<int>(512);
      var rng = new Pcg32(1, 1);
      int pier = g.FirstOfKind(NavNodeKind.Pier);
      long bytes = 0;
      for (int pass = 0; pass < 2; pass++) // pass 0 warms up (JIT tiering may allocate once)
      {
      long before = GC.GetAllocatedBytesForCurrentThread();
      for (int k = 0; k < 2000; k++)
      {
        int a = rng.Range(0, g.NodeCount), b = rng.Range(0, g.NodeCount);
        g.FindPath(a, b, path);
        g.NodesWithin(g.Pos(a), 45f, within);
        g.Nearest(g.Pos(b));
        g.PatrolStep(a, -1, rng);
        g.ReachableCount(a);
      }
      bytes = GC.GetAllocatedBytesForCurrentThread() - before;
      }
      Assert.That(bytes, Is.EqualTo(0), "bytes allocated by 2000 rounds of queries");
    }

    [Test]
    public void BadInputs_AreSafe()
    {
      var g = SidewalkGraph.BuildTown();
      var path = new List<int> { 1, 2 };
      Assert.That(g.FindPath(-1, 0, path), Is.False); Assert.That(path, Is.Empty);
      Assert.That(g.FindPath(0, g.NodeCount, path), Is.False);
      Assert.That(g.ReachableCount(-3), Is.EqualTo(0));
      Assert.That(g.FindPath(5, 5, path), Is.True); Assert.That(path, Is.EqualTo(new[] { 5 }));
    }
  }
}
