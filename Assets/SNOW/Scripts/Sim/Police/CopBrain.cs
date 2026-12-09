// Snow.Sim police (M1-10): cop brains (GAME_PLAN 9.2, 9.5, 9.6). Runs after PoliceRules.Tick (M1 rules):
// perception owns Sees, meters, CopMode and stars; the brain turns that into a BrainState and one
// CopIntent per cop (where to go, how fast, face, aim/fire, melee, arrest, bark, teleport, despawn).
// Paths come from ICopNav (Sim/Nav SidewalkGraph adapter, or a NavMesh-backed one on the Runtime side);
// what the player's camera sees comes from ICopView. Movement itself is the Runtime's (CopDirector).
//
// States: Patrol (graph walk) -> Notice (meter >= 30, sees) -> Stop (meter full, walks up) -> Frisk
// (search running); Investigate (sound / caller spot); Chase (stars, perceives you; tackle-arrest 1.6 s
// within 1.9 m; batons at 2 stars) -> Engage (3 stars, shooter token: 0.7 s aim then fire) / Hold
// (3 stars: 2 nearest intersections); SearchLkp (stars grey: LKP then sweep nodes within 15 + 10W);
// Return (to the graph after stars clear) -> Patrol; Despawn (backup, out of view); Down.
// Fairness (9.5): 1 icon state per cop (Icon), 2 a bark on every state change, 3 targets are only the
// player while seen, else the LKP / spot / graph, 4 telegraph + max 2 shooters + first-shot miss
// (CopAccuracy), 5 backup spawns >= 30 m and out of view, else the police door, 6 StarsPulse, 7 is
// perception's (unwitnessed shots investigate). Stuck watchdog: moved < 0.2 m in 1.5 s -> repath; still
// stuck 1.5 s later -> reposition to a node out of view (recovered within 3 s).
using System;
using System.Collections.Generic;

namespace Snow.Sim.Police
{
  /// <summary>Path queries the brain needs. Implemented over Sim/Nav SidewalkGraph (M1-11) or a NavMesh.</summary>
  public interface ICopNav
  {
    /// <summary>Closest node, or -1.</summary>
    int Nearest(V2 p);
    V2 NodePos(int node);
    /// <summary>Next node for a patrol walk from <paramref name="node"/>, avoiding a U-turn to <paramref name="cameFrom"/>; -1 if none.</summary>
    int PatrolStep(int node, int cameFrom, IRandom rng);
    /// <summary>Clears <paramref name="into"/>, adds nodes within radius; returns the count.</summary>
    int NodesWithin(V2 centre, float radius, List<int> into);
    /// <summary>Clears <paramref name="into"/>, adds up to <paramref name="count"/> intersection points nearest p; returns the count.</summary>
    int NearestIntersections(V2 p, int count, List<V2> into);
  }

  /// <summary>Runtime view test: true if the player's camera can see this ground point (spawns and despawns hide from it).</summary>
  public interface ICopView { bool InView(V2 p); }

  /// <summary>What a cop's head icon shows (fairness rule 1).</summary>
  public enum CopIcon { None, Noticing, Investigating, Stopping, Alert, Searching, Aiming }

  /// <summary>One cop's orders for this frame.</summary>
  public struct CopIntent
  {
    public int CopId;
    public BrainState State;
    public bool Move;
    public V3 MoveTo;
    public float Speed;
    /// <summary>Stop this far from MoveTo (player separation while chasing).</summary>
    public float StopAt;
    public bool Face;
    public V3 FaceAt;
    /// <summary>Aim pose shown (telegraph, rule 4).</summary>
    public bool Aiming;
    public bool Fire;
    public bool Hit;
    public V2 TracerDir;
    /// <summary>Damage to the player this frame (pistol hit or baton).</summary>
    public int Damage;
    public bool Melee;
    /// <summary>Tackle-arrest progress 0..1.</summary>
    public float Arrest01;
    /// <summary>Stuck strike 1: drop the current path and ask again.</summary>
    public bool Repath;
    /// <summary>Stuck strike 2: the cop was moved to <see cref="TeleportTo"/> (already written to CopRecord.Pos).</summary>
    public bool Teleport;
    public V3 TeleportTo;
    /// <summary>Removed from PoliceState this frame (out of view): destroy the agent.</summary>
    public bool Despawn;
    /// <summary>String id of the bark on a state change or aim start (null = none this frame).</summary>
    public string Bark;
    public CopIcon Icon;
  }

  /// <summary>What the brain needs from the world this frame (besides PoliceState and the player input).</summary>
  public struct BrainInput
  {
    /// <summary>Game day (baseline patrols 3 on days 1-2, 4 from day 3).</summary>
    public int Day;
    public float PlayerSpeedMps;
    public bool PlayerInCover;
    public ICopView View;
    /// <summary>The police RNG stream.</summary>
    public IRandom Rng;
  }

  /// <summary>Frame result for the director.</summary>
  public struct BrainResult
  {
    /// <summary>Spawn one backup cop at <see cref="SpawnPos"/>, then call <see cref="CopBrain.AddBackup"/>.</summary>
    public bool SpawnBackup;
    public V3 SpawnPos;
    /// <summary>A tackle-arrest completed: run the caught outcome (GAME_PLAN 7.5).</summary>
    public bool Arrested;
    public int ArrestCopId;
    /// <summary>Total damage to the player this frame.</summary>
    public int Damage;
  }

  /// <summary>Brain tuning (police.json force, stars.levels, stars.arrest, agents; weapons.json via AccuracyTuning).</summary>
  [Serializable]
  public sealed class BrainTuning
  {
    /// <summary>Not in data (gap): patrol walk speed.</summary>
    public float WalkSpeedMps = 1.8f;
    public float RunSpeedMps = 5.6f, SearchSpeedMps = 4.5f;
    /// <summary>Not in data (gap): meter at which a cop stops and faces you ("Hey...").</summary>
    public float NoticeMeter = 30f;
    /// <summary>Not in data (gap): close enough to a destination.</summary>
    public float ArriveM = 1.0f;
    /// <summary>Not in data (gap): look-around seconds at each sweep node.</summary>
    public float SweepLookSec = 2f;
    public float StuckMoveM = 0.2f, StuckSec = 1.5f;
    /// <summary>Reposition this much before 2 x StuckSec (recovery strictly inside 3 s).</summary>
    public float RecoverMarginSec = 0.25f;
    public float PlayerSeparationM = 1.2f;
    public float ArrestTackleSec = 1.6f, ArrestRangeM = 1.9f;
    public int CopCap = 9;
    public int BaselineDay1to2 = 3, BaselineFromDay = 3, BaselineLater = 4;
    public float BackupMinSpawnM = 30f;
    /// <summary>Not in data (gap): how far around the player the backup spawn search looks.</summary>
    public float BackupSearchM = 90f;
    /// <summary>Responders and backup period by stars (index 0 unused; 0 = none).</summary>
    public int[] Responders = { 0, 2, 4, 6, 0, 0 };
    public float[] BackupEverySec = { 0f, 0f, 12f, 8f, 5f, 4f };
    public int[] IntersectionsHeld = { 0, 0, 0, 2, 0, 0 };
    /// <summary>Runtime input (gap: not in data): the police station door, fallback spawn and reposition point.</summary>
    public V3 PoliceDoor;
    public AccuracyTuning Accuracy = new AccuracyTuning();

    public int Baseline(int day) => day >= BaselineFromDay ? BaselineLater : BaselineDay1to2;
    static int At(int[] a, int i) => a != null && i > 0 && i < a.Length ? a[i] : 0;
    static float At(float[] a, int i) => a != null && i > 0 && i < a.Length ? a[i] : 0f;
    public int RespondersFor(int stars) => At(Responders, stars);
    public float BackupEvery(int stars) => At(BackupEverySec, stars);
    public int HeldFor(int stars) => At(IntersectionsHeld, stars);

    public static BrainTuning FromDefs(GameDefs defs)
    {
      var t = new BrainTuning { Accuracy = AccuracyTuning.FromDefs(defs) };
      if (defs == null || !defs.Data.HasFile("police")) return t;
      Tuning d = defs.Data;
      t.RunSpeedMps = d.Float("police.force.runSpeedMps", t.RunSpeedMps);
      t.SearchSpeedMps = d.Float("police.force.searchSpeedMps", t.SearchSpeedMps);
      t.WalkSpeedMps = d.Float("police.force.walkSpeedMps", t.WalkSpeedMps);
      t.NoticeMeter = d.Float("police.awareness.noticeMeter", t.NoticeMeter);
      t.CopCap = d.Int("police.force.copCap", t.CopCap);
      t.BaselineDay1to2 = d.Int("police.force.baselineCopsDay1to2", t.BaselineDay1to2);
      t.BaselineFromDay = d.Int("police.force.baselineCopsFromDay", t.BaselineFromDay);
      t.BaselineLater = d.Int("police.force.baselineCopsLater", t.BaselineLater);
      t.BackupMinSpawnM = d.Float("police.force.backupMinSpawnM", t.BackupMinSpawnM);
      t.StuckMoveM = d.Float("police.agents.stuckMoveM", t.StuckMoveM);
      t.StuckSec = d.Float("police.agents.stuckSec", t.StuckSec);
      t.PlayerSeparationM = d.Float("police.agents.playerSeparationM", t.PlayerSeparationM);
      t.ArrestTackleSec = d.Float("police.stars.arrest.tackleSec", t.ArrestTackleSec);
      t.ArrestRangeM = d.Float("police.stars.arrest.rangeM", t.ArrestRangeM);
      JsonNode levels = d.Get("police.stars.levels");
      for (int i = 0; i < levels.Count; i++)
      {
        JsonNode l = levels[i];
        int s = l["stars"].AsInt(0);
        if (s <= 0 || s >= t.Responders.Length) continue;
        t.Responders[s] = l["responders"].AsInt(t.Responders[s]);
        t.BackupEverySec[s] = l["backupEverySec"].AsFloat(0f);
        t.IntersectionsHeld[s] = l["intersectionsHeld"].AsInt(0);
      }
      return t;
    }
  }

  /// <summary>The cop brain. Holds tuning and scratch lists only; all state is in PoliceState / CopRecord.</summary>
  public sealed class CopBrain
  {
    readonly PerceptionTuning _pt;
    readonly BrainTuning _t;
    readonly CopAccuracy _acc;
    readonly ICopNav _nav;
    readonly int _player;
    readonly List<CopRecord> _chosen = new List<CopRecord>(12);
    readonly List<CopRecord> _holders = new List<CopRecord>(4);
    readonly List<V2> _holdPts = new List<V2>(4);
    readonly List<int> _nodes = new List<int>(64);

    public CopBrain(PerceptionTuning perception, BrainTuning tuning, ICopNav nav, int playerIndex = 0)
    {
      _pt = perception ?? new PerceptionTuning();
      _t = tuning ?? new BrainTuning();
      _acc = new CopAccuracy(_t.Accuracy);
      _nav = nav;
      _player = playerIndex;
    }

    public BrainTuning Tuning => _t;
    public CopAccuracy Accuracy => _acc;

    /// <summary>Adds a backup cop (call after <see cref="BrainResult.SpawnBackup"/>).</summary>
    public CopRecord AddBackup(PoliceState s, int id, V3 pos)
    {
      var c = s.AddCop(id, pos, CopMode.Hostile);
      c.IsBackup = true; c.Brain = BrainState.Chase; c.StuckFrom = pos;
      return c;
    }

    /// <summary>Rule 6: stars pulse while a cop sees the player, steady and grey while Searching.</summary>
    public static bool StarsPulse(PoliceState s)
    {
      if (s.StarLevel <= 0 || s.Searching) return false;
      foreach (var c in s.Cops) if (c.Mode != CopMode.Down && c.Sees) return true;
      return false;
    }

    /// <summary>Bark string id for entering a state (rule 2: every change barks).</summary>
    public static string BarkFor(BrainState st)
    {
      switch (st)
      {
        case BrainState.Patrol: return "cop.patrol.a";
        case BrainState.Notice: return "cop.notice.a";
        case BrainState.Investigate: return "cop.investigate.a";
        case BrainState.Stop: return "cop.stop.b";
        case BrainState.Frisk: return "cop.frisk.a";
        case BrainState.Chase: return "cop.suspect.a";
        case BrainState.Engage: return "cop.dropIt.a";
        case BrainState.Hold: return "cop.backup.a";
        case BrainState.SearchLkp: return "cop.sweep.a";
        case BrainState.Return: return "cop.lost.a";
        case BrainState.Despawn: return "cop.lost.b";
        case BrainState.Down: return "cop.ko.a";
        default: return "cop.backup.b";
      }
    }

    public const string AimBark = "cop.dropIt.a";

    /// <summary>One frame. Call after PoliceRules.Tick in M1 mode. Fills <paramref name="intents"/> (cleared first).</summary>
    public BrainResult Tick(PoliceState s, float dt, in PolicePlayerInput p, in BrainInput w, EventQueue events, List<CopIntent> intents)
    {
      var r = new BrainResult();
      intents?.Clear();
      if (!(dt > 0f)) return r;
      if (w.Rng == null) throw new ArgumentNullException(nameof(w), "CopBrain needs the police RNG stream (BrainInput.Rng)");
      int stars = s.StarLevel;
      V3 target = AnySees(s) ? p.Pos : s.Lkp;

      AssignRoles(s, stars, target);
      if (_acc.ArmedAt(stars)) _acc.AssignShooters(s.Cops, p.Pos, stars);
      else foreach (var c in s.Cops) c.Shooter = false;

      for (int i = s.Cops.Count - 1; i >= 0; i--)
      {
        var c = s.Cops[i];
        if (!c.Sees && c.SawLast) { c.Reacquire = true; c.AimT = 0f; }
        var it = Decide(s, c, dt, p, w, stars, ref r);
        c.SawLast = c.Sees;
        if (it.State != c.Brain) { it.Bark = BarkFor(it.State); c.Brain = it.State; }
        if (it.Bark != null) events?.Push(SimEvent.Sound(it.Bark, c.Pos.XZ));
        if (it.Icon == CopIcon.None) it.Icon = Icon(c);
        Watchdog(c, ref it, dt, w);
        if (it.Despawn) s.RemoveCop(c.Id);
        intents?.Add(it);
      }
      Backup(s, dt, p, w, stars, ref r);
      return r;
    }

    static bool AnySees(PoliceState s)
    {
      foreach (var c in s.Cops) if (c.Mode != CopMode.Down && c.Sees) return true;
      return false;
    }

    static bool Busy(CopRecord c) => c.Mode == CopMode.Down || c.Mode == CopMode.Raid || c.Mode == CopMode.Search;

    /// <summary>Stars: the N responders (seeing cops first, then nearest the target) chase; others stand down.
    /// At 3 stars the farthest non-seeing responders hold the nearest intersections.</summary>
    void AssignRoles(PoliceState s, int stars, V3 target)
    {
      _chosen.Clear(); _holders.Clear();
      if (stars <= 0) return;
      int n = _t.RespondersFor(stars);
      while (_chosen.Count < n)
      {
        CopRecord best = null; float bk = float.MaxValue;
        foreach (var c in s.Cops)
        {
          if (Busy(c) || _chosen.Contains(c)) continue;
          float k = Awareness.Dist(c.Pos, target) + (c.Sees ? 0f : 1e6f);
          if (k < bk) { bk = k; best = c; }
        }
        if (best == null) break;
        _chosen.Add(best);
      }
      foreach (var c in s.Cops)
      {
        if (Busy(c)) continue;
        bool chosen = _chosen.Contains(c);
        if (chosen && c.Mode != CopMode.Hostile) { c.Mode = CopMode.Hostile; c.HeardT = -1f; }
        else if (!chosen && c.Mode == CopMode.Hostile) { c.Mode = CopMode.Patrol; c.Shooter = false; }
      }
      int held = _t.HeldFor(stars);
      if (held <= 0 || _nav == null) return;
      int pts = _nav.NearestIntersections(target.XZ, held, _holdPts);
      for (int i = _chosen.Count - 1; i >= 0 && _holders.Count < pts; i--)
        if (!_chosen[i].Sees) _holders.Add(_chosen[i]);
    }

    CopIntent Decide(PoliceState s, CopRecord c, float dt, in PolicePlayerInput p, in BrainInput w, int stars, ref BrainResult r)
    {
      var it = new CopIntent { CopId = c.Id, State = c.Brain };
      float dPlayer = Awareness.Dist(c.Pos, p.Pos);
      switch (c.Mode)
      {
        case CopMode.Down:
          it.State = BrainState.Down; c.ArrestT = 0f; c.AimT = 0f; return it;
        case CopMode.Raid:
          it.State = BrainState.Raid; return it;
        case CopMode.Search:
          if (s.InStop && s.StopCopId == c.Id)
          {
            it.State = BrainState.Frisk; Face(ref it, p.Pos); it.Icon = CopIcon.Stopping; return it;
          }
          it.State = BrainState.Stop; it.Icon = CopIcon.Stopping;
          GoTo(ref it, c, c.Sees ? p.Pos : s.StopAnchor, _t.SearchSpeedMps, _t.PlayerSeparationM);
          return it;
        case CopMode.Investigate:
          it.State = BrainState.Investigate; it.Icon = CopIcon.Investigating;
          GoTo(ref it, c, c.InvestigatePos, _t.SearchSpeedMps, 0f);
          return it;
        case CopMode.Hostile:
          return Hostile(s, c, dt, p, w, stars, dPlayer, ref r);
        default:
          return Calm(s, c, p, w, stars);
      }
    }

    CopIntent Hostile(PoliceState s, CopRecord c, float dt, in PolicePlayerInput p, in BrainInput w, int stars, float dPlayer, ref BrainResult r)
    {
      var it = new CopIntent { CopId = c.Id, State = BrainState.Chase, Icon = CopIcon.Alert };
      int hi = _holders.IndexOf(c);
      if (hi >= 0 && hi < _holdPts.Count)
      {
        it.State = BrainState.Hold;
        GoTo(ref it, c, new V3(_holdPts[hi], 0f), _t.RunSpeedMps, 0f);
        Face(ref it, s.Lkp);
        return it;
      }
      if (c.Sees)
      {
        c.SweepSet = false;
        if (c.Shooter && _acc.ArmedAt(stars))
        {
          it.State = BrainState.Engage; it.Icon = CopIcon.Aiming;
          Face(ref it, p.Pos);
          Shoot(c, ref it, dt, p, w, stars, dPlayer);
          c.ArrestT = 0f;
          r.Damage += it.Damage;
          return it;
        }
        GoTo(ref it, c, p.Pos, _t.RunSpeedMps, _t.PlayerSeparationM); // rule 3: perceived
        if (dPlayer <= _t.ArrestRangeM)
        {
          c.ArrestT += dt;
          it.Arrest01 = Math.Min(1f, c.ArrestT / _t.ArrestTackleSec);
          if (_acc.BatonAt(stars))
          {
            c.MeleeT -= dt;
            if (c.MeleeT <= 0f) { it.Melee = true; it.Damage = _t.Accuracy.BatonDamage; c.MeleeT = _t.Accuracy.BatonIntervalSec; r.Damage += it.Damage; }
          }
          if (c.ArrestT >= _t.ArrestTackleSec && !r.Arrested) { r.Arrested = true; r.ArrestCopId = c.Id; }
        }
        else { c.ArrestT = 0f; c.MeleeT = 0f; }
        return it;
      }
      c.ArrestT = 0f;
      if (!s.Searching)
      {
        GoTo(ref it, c, s.Lkp, _t.RunSpeedMps, 0f); // grace: the LKP still follows the last sighting
        return it;
      }
      it.State = BrainState.SearchLkp; it.Icon = CopIcon.Searching;
      // The radius shrinks as stars drop: a sweep point now outside it is replaced.
      if (c.SweepSet && Awareness.Dist(c.SweepPos, s.Lkp) > _pt.SearchRadius(s.StarLevel)) PickSweep(s, c, w.Rng);
      if (!c.SweepSet)
      {
        if (Awareness.Dist(c.Pos, s.Lkp) > _t.ArriveM) { GoTo(ref it, c, s.Lkp, _t.RunSpeedMps, 0f); return it; }
        PickSweep(s, c, w.Rng);
      }
      if (Awareness.Dist(c.Pos, c.SweepPos) <= _t.ArriveM)
      {
        c.LookT -= dt;
        if (c.LookT <= 0f) PickSweep(s, c, w.Rng);
        return it;
      }
      GoTo(ref it, c, c.SweepPos, _t.SearchSpeedMps, 0f);
      return it;
    }

    void PickSweep(PoliceState s, CopRecord c, IRandom rng)
    {
      c.SweepSet = true; c.LookT = _t.SweepLookSec;
      c.SweepPos = s.Lkp;
      if (_nav == null) return;
      int n = _nav.NodesWithin(s.Lkp.XZ, _pt.SearchRadius(s.StarLevel), _nodes);
      if (n > 0) c.SweepPos = new V3(_nav.NodePos(_nodes[rng.Range(0, n)]), 0f);
    }

    void Shoot(CopRecord c, ref CopIntent it, float dt, in PolicePlayerInput p, in BrainInput w, int stars, float dPlayer)
    {
      var a = _t.Accuracy;
      // F1 (M1-10 review): fire only on a frame that starts with the full telegraph shown, so the aim pose is
      // visible for >= AimTelegraphSec before the shot at any tick rate.
      if (c.AimT + 1e-4f < a.AimTelegraphSec)
      {
        if (c.AimT <= 0f) it.Bark = AimBark;
        c.AimT += dt; it.Aiming = true; c.FireT = 0f;
        return;
      }
      it.Aiming = true;
      c.FireT -= dt;
      if (c.FireT > 0f) return;
      float acc = _acc.Accuracy(stars, dPlayer, w.PlayerSpeedMps, p.Crouched, w.PlayerInCover);
      bool hit = _acc.RollHit(acc, a.FirstShotAfterReacquireMisses && c.Reacquire, w.Rng);
      c.Reacquire = false;
      it.Fire = true; it.Hit = hit;
      it.TracerDir = _acc.TracerDir(p.Pos.XZ - c.Pos.XZ, hit, w.Rng);
      it.Damage = hit ? a.PistolDamage : 0;
      c.FireT = _acc.NextInterval(w.Rng);
    }

    CopIntent Calm(PoliceState s, CopRecord c, in PolicePlayerInput p, in BrainInput w, int stars)
    {
      var it = new CopIntent { CopId = c.Id, State = BrainState.Patrol };
      c.ArrestT = 0f; c.AimT = 0f; c.SweepSet = false;
      if (stars == 0 && c.IsBackup)
      {
        it.State = BrainState.Despawn;
        if (w.View == null || !w.View.InView(c.Pos.XZ)) { it.Despawn = true; return it; }
        GoTo(ref it, c, HiddenNodeNear(c.Pos, w.View, c.Pos), _t.WalkSpeedMps, 0f);
        return it;
      }
      bool returning = c.Brain == BrainState.Chase || c.Brain == BrainState.Engage || c.Brain == BrainState.Hold
                       || c.Brain == BrainState.SearchLkp || c.Brain == BrainState.Return || c.Brain == BrainState.Stop
                       || c.Brain == BrainState.Frisk || c.Brain == BrainState.Investigate || c.Brain == BrainState.Despawn;
      if (returning && _nav != null)
      {
        int node = _nav.Nearest(c.Pos.XZ);
        if (node >= 0 && Awareness.Dist(c.Pos, new V3(_nav.NodePos(node), 0f)) > _t.ArriveM)
        {
          it.State = BrainState.Return;
          c.PatrolNode = node; c.PatrolFrom = -1;
          GoTo(ref it, c, new V3(_nav.NodePos(node), 0f), _t.WalkSpeedMps, 0f);
          return it;
        }
      }
      if (stars == 0 && c.Sees && c.Awareness >= _t.NoticeMeter)
      {
        it.State = BrainState.Notice; it.Icon = CopIcon.Noticing;
        Face(ref it, p.Pos);
        return it;
      }
      if (c.Awareness > 0f) it.Icon = CopIcon.Noticing;
      if (_nav == null) return it;
      if (c.PatrolNode < 0) c.PatrolNode = _nav.Nearest(c.Pos.XZ);
      if (c.PatrolNode < 0) return it;
      V3 at = new V3(_nav.NodePos(c.PatrolNode), 0f);
      if (Awareness.Dist(c.Pos, at) <= _t.ArriveM)
      {
        int next = _nav.PatrolStep(c.PatrolNode, c.PatrolFrom, w.Rng);
        if (next >= 0) { c.PatrolFrom = c.PatrolNode; c.PatrolNode = next; at = new V3(_nav.NodePos(next), 0f); }
      }
      GoTo(ref it, c, at, _t.WalkSpeedMps, 0f);
      return it;
    }

    V3 HiddenNodeNear(V3 near, ICopView view, V3 fallback)
    {
      if (_nav == null) return _t.PoliceDoor;
      int n = _nav.NodesWithin(near.XZ, 60f, _nodes);
      int best = -1; float bd = float.MaxValue;
      for (int i = 0; i < n; i++)
      {
        V2 q = _nav.NodePos(_nodes[i]);
        if (view != null && view.InView(q)) continue;
        float d = V2.Distance(q, near.XZ);
        if (d < bd) { bd = d; best = _nodes[i]; }
      }
      return best >= 0 ? new V3(_nav.NodePos(best), 0f) : _t.PoliceDoor;
    }

    /// <summary>F2 (M1-10 review): a node at least StuckMoveM from <paramref name="from"/> so a reposition is a real
    /// move: the nearest out of view at any range, else (everything in view) the nearest such node.</summary>
    V3 AwayFrom(V3 from, ICopView view)
    {
      if (_nav == null) return from;
      int n = _nav.NodesWithin(from.XZ, 1e5f, _nodes);
      int hidden = -1, any = -1; float bh = float.MaxValue, ba = float.MaxValue;
      float min = Math.Max(_t.StuckMoveM, _t.ArriveM);
      for (int i = 0; i < n; i++)
      {
        V2 q = _nav.NodePos(_nodes[i]);
        float d = V2.Distance(q, from.XZ);
        if (d < min) continue;
        if (d < ba) { ba = d; any = _nodes[i]; }
        if (d < bh && (view == null || !view.InView(q))) { bh = d; hidden = _nodes[i]; }
      }
      int best = hidden >= 0 ? hidden : any;
      return best >= 0 ? new V3(_nav.NodePos(best), 0f) : from;
    }

    void GoTo(ref CopIntent it, CopRecord c, V3 to, float speed, float stopAt)
    {
      it.Move = true; it.MoveTo = to; it.Speed = speed; it.StopAt = stopAt;
      c.Dest = to;
    }

    static void Face(ref CopIntent it, V3 at) { it.Face = true; it.FaceAt = at; }

    /// <summary>Moved &lt; StuckMoveM in StuckSec while trying to move -> repath; again -> reposition out of view.</summary>
    void Watchdog(CopRecord c, ref CopIntent it, float dt, in BrainInput w)
    {
      bool trying = it.Move && it.Speed > 0f && Awareness.Dist(c.Pos, it.MoveTo) > Math.Max(_t.ArriveM, it.StopAt + 0.1f);
      if (!trying || Awareness.Dist(c.Pos, c.StuckFrom) >= _t.StuckMoveM)
      {
        c.StuckFrom = c.Pos; c.StuckT = 0f; c.StuckStrikes = 0;
        return;
      }
      c.StuckT += dt;
      if (c.StuckStrikes == 0)
      {
        if (c.StuckT + 1e-4f < _t.StuckSec) return;
        c.StuckStrikes = 1; it.Repath = true; return;
      }
      // Strike 2 lands a little before 2 x StuckSec so recovery is always inside 3 s.
      if (c.StuckT + 1e-4f < 2f * _t.StuckSec - _t.RecoverMarginSec) return;
      c.StuckT = 0f;
      V3 to = HiddenNodeNear(it.MoveTo, w.View, c.Pos);
      if (Awareness.Dist(to, c.Pos) < _t.StuckMoveM) to = _t.PoliceDoor;
      if (Awareness.Dist(to, c.Pos) < _t.StuckMoveM) to = AwayFrom(c.Pos, w.View); // F2: stuck at the door itself
      c.Pos = to; c.StuckFrom = to; c.StuckStrikes = 0;
      if (c.PatrolNode >= 0 && _nav != null) { c.PatrolNode = _nav.Nearest(to.XZ); c.PatrolFrom = -1; }
      it.Teleport = true; it.TeleportTo = to;
    }

    /// <summary>Backup every 12 s at 2 stars, 8 s at 3 (below the responder count, under the cop cap), spawned
    /// >= 30 m from the player at a node out of view, else at the police door (rule 5).</summary>
    void Backup(PoliceState s, float dt, in PolicePlayerInput p, in BrainInput w, int stars, ref BrainResult r)
    {
      float every = _t.BackupEvery(stars);
      if (every <= 0f) { s.BackupT = -1f; return; }
      if (s.BackupT <= 0f || s.BackupT > every) s.BackupT = every; // <= 0: not armed yet (reset to every after each spawn)
      s.BackupT -= dt;
      if (s.BackupT > 0f) return;
      s.BackupT = every;
      // Cap: GAME_PLAN 9.2 "9 total" counts KO'd bodies still in the world (A1); raid squads are separate.
      int total = 0, hostile = 0;
      foreach (var c in s.Cops)
      {
        if (c.Mode == CopMode.Raid) continue;
        total++;
        if (c.Mode == CopMode.Hostile) hostile++;
      }
      if (total >= _t.CopCap || hostile >= _t.RespondersFor(stars)) return;
      r.SpawnBackup = true;
      r.SpawnPos = SpawnPoint(p.Pos, w.View);
    }

    /// <summary>Nearest node to the player that is at least BackupMinSpawnM away and out of view; else the police door.</summary>
    public V3 SpawnPoint(V3 player, ICopView view)
    {
      if (_nav == null) return _t.PoliceDoor;
      int n = _nav.NodesWithin(player.XZ, _t.BackupSearchM, _nodes);
      int best = -1; float bd = float.MaxValue;
      for (int i = 0; i < n; i++)
      {
        V2 q = _nav.NodePos(_nodes[i]);
        float d = V2.Distance(q, player.XZ);
        if (d < _t.BackupMinSpawnM || d >= bd) continue;
        if (view != null && view.InView(q)) continue;
        bd = d; best = _nodes[i];
      }
      return best >= 0 ? new V3(_nav.NodePos(best), 0f) : _t.PoliceDoor;
    }

    /// <summary>Rule 1 icon for a cop (also on each intent).</summary>
    public static CopIcon Icon(CopRecord c)
    {
      switch (c.Brain)
      {
        case BrainState.Notice: return CopIcon.Noticing;
        case BrainState.Investigate: return CopIcon.Investigating;
        case BrainState.Stop: case BrainState.Frisk: return CopIcon.Stopping;
        case BrainState.Chase: case BrainState.Hold: return CopIcon.Alert;
        case BrainState.Engage: return CopIcon.Aiming;
        case BrainState.SearchLkp: return CopIcon.Searching;
        case BrainState.Patrol: return c.Awareness > 0f ? CopIcon.Noticing : CopIcon.None;
        default: return CopIcon.None;
      }
    }
  }
}
