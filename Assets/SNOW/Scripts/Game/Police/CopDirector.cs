// PROTOTYPE - NOT FOR PRODUCTION
// W2-09: the police on the Unity side (from SnowGame.Play.cs). The rules (suspicion, wanted, stop and
// search, backup, who is hostile) live in Sim/Police (PoliceRules, legacy mode). This class owns the
// cop models and their movement, fills each cop's perception (Sees / ClearLine raycasts) for the rules,
// spawns patrols, backup and raid squads, and lets hostile cops shoot.
using System.Collections.Generic;
using UnityEngine;

namespace Snow.Game
{
  using Snow.Sim;
  using Snow.Sim.Combat;
  using Snow.Sim.Police;

  /// <summary>One cop in the world. Mode lives in the Sim record; position and looks live here.</summary>
  public sealed class CopAgent
  {
    public int Id;
    public CopRecord Rec;
    public Person Model;
    public Vector3 Pos, Target, RaidTo;
    public float Yaw, FireT, DownT, Flank, Fall, Flinch, FlinchYaw;
    /// <summary>Set per frame by movement: standing and aiming at the player at AimDist metres. The shot itself is on the fixed tick.</summary>
    public bool Aiming; public float AimDist;
    public bool Tumbling;
    public CopMode LastMode;
    // M1: the brain's latest intent (per fixed tick) and the cached NavMesh path towards its MoveTo
    public CopIntent Intent; public bool HasIntent;
    public readonly List<Vector3> Path = new List<Vector3>(16);
    public int PathIdx; public Vector3 PathGoal; public bool PathOk;
    public CopMode Mode => Rec.Mode;
    public bool Down => Rec.Mode == CopMode.Down;
  }

  public sealed class CopDirector
  {
    GameContext _x;
    public readonly List<CopAgent> Agents = new List<CopAgent>();
    readonly List<Vector3> _opts = new List<Vector3>();
    static readonly PersonLook COP = new PersonLook { name = "cop", shirt = "#3b4f84", hat = "police", badge = true, gun = true };

    public void Init(GameContext ctx) { _x = ctx; }

    SimHost Sim => _x.Sim;

    // ---- spawning -------------------------------------------------------------------------------

    /// <summary>Removes every cop model (the Sim list is reset by the police rules / new game).</summary>
    public void Clear()
    {
      foreach (var c in Agents) { if (c.Model != null) Object.Destroy(c.Model.gameObject); if (Sim.Hits != null) Sim.Hits.Remove(c.Id); }
      Agents.Clear();
    }

    /// <summary>Morning patrols: copsStart + copsPerDay per day after the first, capped at copMax.</summary>
    public void SpawnPatrols()
    {
      Clear();
      Sim.Police.Cops.Clear();
      if (Sim.IsM1) { int b = Sim.M1.Brain != null ? Sim.M1.Brain.Tuning.Baseline(Sim.Clock.Day) : 3; for (int k = 0; k < b; k++) TopUpPatrol(); return; }
      var C = _x.C; var nodes = _x.Town.nodes;
      int n = Mathf.Min(C.copMax, Mathf.FloorToInt(C.copsStart + (Sim.Clock.Day - 1) * C.copsPerDay));
      for (int k = 0; k < n; k++) Spawn(nodes[(k * 13 + 5) % nodes.Count], CopMode.Patrol, -1);
    }

    /// <summary>Adds a cop. id &lt; 0: a new Sim record; else the record already exists (raid squads).</summary>
    public CopAgent Spawn(Vector3 at, CopMode mode, int id)
    {
      var p = new Vector3(at.x, 0, at.z);
      CopRecord rec = id >= 0 ? Sim.Police.Cop(id) : null;
      if (rec == null)
      {
        if (id < 0) id = Sim.State.World.AllocateId();
        rec = Sim.Police.AddCop(id, GameContext.ToSim(p), mode);
      }
      var c = new CopAgent
      {
        Id = id, Rec = rec, Pos = p, FireT = 1 + _x.Rng(), Flank = (_x.Rng() - 0.5f) * 8,
        Model = Person.Make(_x.Dynamic, COP), LastMode = rec.Mode,
      };
      AddLightBar(c.Model.transform);
      c.Target = NextNode(c);
      Sim.Hits.Add(id, TargetKind.Cop);
      Agents.Add(c);
      return c;
    }

    /// <summary>Two cap lamps sharing MoodDirector's siren materials (sharedMaterial, never .material: GAME_PLAN 11.4).</summary>
    void AddLightBar(Transform model)
    {
      var mood = _x.Mood; if (mood == null) return;
      for (int k = 0; k < 2; k++)
      {
        var lamp = Shapes.Box(model, new Vector3(0.08f, 0.045f, 0.06f), "#ffffff", new Vector3(k == 0 ? -0.07f : 0.07f, 2.13f, 0.02f));
        var r = lamp.GetComponent<MeshRenderer>();
        r.sharedMaterial = k == 0 ? mood.SirenRed : mood.SirenBlue;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var col = lamp.GetComponent<Collider>(); if (col != null) Object.Destroy(col);
      }
    }

    /// <summary>The raid squad the Sim just created: models at the door, each walking to its spot.</summary>
    public void SpawnSquad()
    {
      var raid = Sim.Raids.Active; if (raid == null) return;
      var pd = _x.Town.buildings["police"];
      var spot = _x.View.SpotPos(raid.StashId);
      var ids = Sim.SpawnSquad(pd.door + new Vector3(0, 0, pd.outward), spot);
      for (int k = 0; k < ids.Count; k++)
      {
        var rec = Sim.Police.Cop(ids[k]); if (rec == null) continue;
        var c = Spawn(GameContext.ToUnity(rec.Pos), CopMode.Raid, ids[k]);
        c.RaidTo = GameContext.ToUnity(raid.Targets[k]);
      }
    }

    /// <summary>Removes the models of cops the Sim dropped (raid squads going home).</summary>
    public void Despawn(IReadOnlyList<int> ids)
    {
      for (int i = Agents.Count - 1; i >= 0; i--)
        if (Contains(ids, Agents[i].Id)) { Sim.Hits.Remove(Agents[i].Id); if (Agents[i].Model != null) Object.Destroy(Agents[i].Model.gameObject); Agents.RemoveAt(i); }
    }

    static bool Contains(IReadOnlyList<int> ids, int id) { for (int i = 0; i < ids.Count; i++) if (ids[i] == id) return true; return false; }

    Vector3 NextNode(CopAgent c)
    {
      _opts.Clear();
      foreach (var n in _x.Town.nodes)
      {
        float d = Vector3.Distance(n, c.Pos);
        if (d > 2 && d < 47 && (Mathf.Abs(n.x - c.Pos.x) < 0.5f || Mathf.Abs(n.z - c.Pos.z) < 0.5f) && !_x.LineBlocked(c.Pos, n)) _opts.Add(n);
      }
      var list = _opts.Count > 0 ? _opts : _x.Town.nodes;
      return list[Mathf.Min(list.Count - 1, (int)(_x.Rng() * list.Count))];
    }

    // ---- perception and rules -------------------------------------------------------------------

    /// <summary>Today's CopSees: in range, inside the cone (or within 3 m), nothing in the way.</summary>
    bool CopSees(CopAgent c, Vector3 p) => InView(c, p) && !_x.LineBlocked(c.Pos, p);

    /// <summary>Range and cone only (no raycast).</summary>
    bool InView(CopAgent c, Vector3 p)
    {
      var C = _x.C;
      Vector3 d = p - c.Pos; d.y = 0; float dist = d.magnitude;
      if (dist > C.copSight) return false;
      float a = Mathf.DeltaAngle(c.Yaw * Mathf.Rad2Deg, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg);
      return Mathf.Abs(a) <= C.copFov || dist <= 3;
    }

    /// <summary>Writes Pos, Sees and ClearLine into every cop record (the Sim cannot raycast).</summary>
    public void FillPerception()
    {
      Vector3 p = _x.Motor.Pos;
      foreach (var c in Agents)
      {
        c.Rec.Pos = GameContext.ToSim(c.Pos);
        if (c.Down) { c.Rec.Sees = false; c.Rec.ClearLine = false; continue; }
        c.Rec.ClearLine = !_x.LineBlocked(c.Pos, p);
        if (Sim.IsM1) c.Rec.WallsToPlayer = c.Rec.ClearLine ? 0 : WallsTo(c.Pos, p);  // Sees is a Sim output in M1
        else c.Rec.Sees = c.Rec.ClearLine && InView(c, p);
        c.Rec.Facing = new V2(Mathf.Sin(c.Yaw), Mathf.Cos(c.Yaw));
      }
    }

    public PolicePlayerInput PlayerInput()
    {
      int slot = _x.Combat.Slot;
      return new PolicePlayerInput
      {
        Pos = GameContext.ToSim(_x.Motor.Pos),
        HasProduct = Sim.Bag.CarryingProduct,
        Sprinting = _x.Motor.Sprinting,
        ProductInHand = slot == 2 || slot == 3,
        GunInHand = slot == 0,
        Crouched = _x.Motor.Crouch > 0.5f,
        Aiming = slot == 0 && SnowInput.AimHeld(),
        AimDir = new V2(_x.Look.Forward.x, _x.Look.Forward.z),
        Still = _x.Motor.Speed < 0.1f,
      };
    }

    public void ReportCrime(CrimeKind kind, int victimCopId)
    {
      FillPerception();
      var p = PlayerInput();
      Sim.Law.ReportCrime(Sim.Police, kind, p, Sim.Events, victimCopId);
    }

    /// <summary>A deal happened in view of the street. True if a cop saw it.</summary>
    public bool ReportDeal()
    {
      FillPerception();
      var p = PlayerInput();
      return Sim.Law.ReportDeal(Sim.Police, p, Sim.Events);
    }

    public void Downed(CopAgent c)
    {
      Sim.Law.CopDowned(Sim.Police, c.Id, Sim.Events);
      c.DownT = 0;
    }

    /// <summary>One fixed tick of the police rules; acts on a finished stop and on backup.</summary>
    public void FixedTick(float dt)
    {
      FireStep(dt);
      Sim.Hits.Tick(dt);  // staggers; knocked-out cops cart off after CopCartOffSec
      FillPerception();
      var p = PlayerInput();
      var r = Sim.Law.Tick(Sim.Police, dt, p, Sim.Events);
      if (r.StopDue) ResolveStop();
      if (r.SpawnBackup) SpawnBackup();
    }

    void ResolveStop()
    {
      bool found = Sim.ResolveStop(_x.Motor.Pos);
      if (found)
      {
        _x.Hud.NoteId("cop.search.found.a", Palette.Alert);  // strike count: writer to add cop.search.seized
        _x.Sfx.Play("searchFound");
      }
      else
      {
        _x.Hud.NoteId(PoliceText.SearchClean, Palette.Good);
        _x.Sfx.Play("searchClean");
      }
    }

    /// <summary>Backup arrives close by (28-50 m from the player) when the fight thins out.</summary>
    void SpawnBackup()
    {
      var t = Sim.Law.Tuning; Vector3 pos = _x.Motor.Pos;
      _opts.Clear();
      foreach (var n in _x.Town.nodes) { float d = Vector3.Distance(n, pos); if (d > t.BackupMinDist && d < t.BackupMaxDist) _opts.Add(n); }
      Vector3 at = _opts.Count > 0 ? _opts[Sim.State.Rng.Police.NextInt(_opts.Count)] : _x.Town.buildings["police"].door;
      Spawn(at, CopMode.Hostile, -1);
    }

    /// <summary>Any cop that is up within r metres of p.</summary>
    public bool CopNear(Vector3 p, float r)
    {
      foreach (var c in Agents) if (!c.Down && Vector3.Distance(c.Pos, p) < r) return true;
      return false;
    }

    public CopAgent Searcher()
    {
      CopAgent s = null;
      foreach (var c in Agents) if (c.Mode == CopMode.Search) s = c;
      return s;
    }

    // ---- per frame ------------------------------------------------------------------------------

    /// <summary>Movement, firing, flinch and fall for every cop (today's UpdateCops).</summary>
    public void Tick(float dt)
    {
      var C = _x.C; Vector3 pos = _x.Motor.Pos;
      for (int i = Agents.Count - 1; i >= 0; i--)
      {
        var c = Agents[i]; var m = c.Model; float sp = 0;
        if (c.Mode == CopMode.Patrol && c.LastMode != CopMode.Patrol) c.Target = NextNode(c); // stood down: back to the beat
        c.LastMode = c.Mode;
        if (c.Down)
        {
          c.DownT += dt;
          if (!c.Tumbling) { c.Fall = Mathf.Min(90, c.Fall + dt * 340); m.transform.position = c.Pos + Vector3.up * 0.25f; m.transform.rotation = Quaternion.Euler(-c.Fall, c.Yaw * Mathf.Rad2Deg, 0); }
          if (c.DownT > 10) { Object.Destroy(m.gameObject); Sim.Police.RemoveCop(c.Id); Sim.Hits.Remove(c.Id); Agents.RemoveAt(i); }
          continue;
        }
        Vector3 tgt = c.Pos; float speed = C.copWalk; bool move = true;
        m.aiming = false; c.Aiming = false;
        if (Sim.IsM1 && c.Mode != CopMode.Raid) { MoveM1(c, dt); continue; }
        switch (c.Mode)
        {
          case CopMode.Patrol: tgt = c.Target; if (Vector3.Distance(tgt, c.Pos) < 0.6f) c.Target = NextNode(c); break;
          case CopMode.Search: tgt = pos; speed = C.copRun * 0.8f; break;
          case CopMode.Raid: tgt = c.RaidTo; speed = C.copRun * 0.7f; break;
          case CopMode.Hostile:
            {
              float d = Vector3.Distance(pos, c.Pos);
              bool sees = CopSees(c, pos) || (d < 25 && !_x.LineBlocked(c.Pos, pos));
              if (sees && d < 16)
              {
                move = false; c.Yaw = Mathf.Atan2(pos.x - c.Pos.x, pos.z - c.Pos.z); m.aiming = true;
                c.Aiming = true; c.AimDist = d;
              }
              else { tgt = pos + new Vector3(c.Flank, 0, -c.Flank * 0.6f); speed = C.copRun; }
              break;
            }
          default: move = false; break;
        }
        if (move)
        {
          Vector3 dv = tgt - c.Pos; dv.y = 0; float d = dv.magnitude;
          if (d > 0.3f)
          {
            float step = Mathf.Min(d, speed * dt);
            Vector3 mx = new Vector3(dv.x / d * step, 0, 0), mz = new Vector3(0, 0, dv.z / d * step);
            if (!_x.Blocked(c.Pos + mx, 0.35f)) c.Pos += mx; else if (!_x.Blocked(c.Pos + new Vector3(0, 0, Mathf.Sign(dv.z + 0.001f) * speed * dt), 0.35f)) c.Pos += new Vector3(0, 0, Mathf.Sign(dv.z + 0.001f) * speed * dt);
            if (!_x.Blocked(c.Pos + mz, 0.35f)) c.Pos += mz; else if (!_x.Blocked(c.Pos + new Vector3(Mathf.Sign(dv.x + 0.001f) * speed * dt, 0, 0), 0.35f)) c.Pos += new Vector3(Mathf.Sign(dv.x + 0.001f) * speed * dt, 0, 0);
            c.Yaw = Mathf.Atan2(dv.x, dv.z); sp = speed;
          }
        }
        c.Rec.Pos = GameContext.ToSim(c.Pos);
        c.Flinch = Mathf.Max(0, c.Flinch - dt * 4f);
        float fl = Mathf.Min(1f, c.Flinch);
        m.transform.position = c.Pos + Vector3.up * 0.25f; m.transform.rotation = Quaternion.Euler(-fl * C.copFlinchPitch, c.Yaw * Mathf.Rad2Deg + fl * c.FlinchYaw, fl * 8f);
        m.Animate(sp * (c.Flinch > 0.3f ? 0.3f : 1f), dt);
      }
    }

    /// <summary>Cop trigger timers and hit rolls at the Sim's 20 Hz, so the odds don't depend on frame rate.
    /// Cooldown and hit draws come from the Sim combat stream; tracer/near-miss cosmetics stay on the FX RNG.</summary>
    void FireStep(float dt)
    {
      var C = _x.C; var rng = Sim.State.Rng.Combat;
      for (int i = 0; i < Agents.Count; i++)
      {
        var c = Agents[i];
        if (!c.Aiming || c.Down || c.Mode != CopMode.Hostile) continue;
        c.FireT -= dt;
        if (c.FireT <= 0) { CopFire(c, c.AimDist); c.FireT = (float)CopAttack.PistolInterval(Sim.CombatRules, rng); }
      }
    }

    void CopFire(CopAgent c, float d)
    {
      var C = _x.C; var rng = Sim.State.Rng.Combat; var cam = _x.Cam; Vector3 pos = _x.Motor.Pos;
      float moving = _x.Motor.Speed;
      float chance = Mathf.Max(0.08f, C.copAccuracy - d * 0.012f - (moving > 5 ? 0.22f : moving > 2 ? 0.1f : 0) - _x.Motor.Crouch * 0.1f);
      _x.Sfx.PlayAt("copShot", c.Pos + Vector3.up * 1.4f);
      if (_x.Mood != null) _x.Mood.NotifyShot();
      HudPresenter.Pip(PipKind.Gunfire, c.Pos, 1.5f);
      _x.Fx.Tracer(c.Pos + Vector3.up * 1.4f, pos + new Vector3((_x.Rng() - 0.5f) * 1.5f, 1.2f, (_x.Rng() - 0.5f) * 1.5f), "#ffe08a");
      if (rng.Next01() < chance) { _x.Combat.TakeHit(CopAttack.Damage(Sim.CombatRules, HitSource.CopPistol), HitMath.PipAngleDeg(GameContext.ToSim(pos), GameContext.ToSim(cam.transform.forward), GameContext.ToSim(c.Pos))); HudPresenter.Pip(PipKind.Damage, c.Pos); }
      else if (_x.Rng() < 0.6f) _x.Sfx.PlayAt("nearMiss", cam.transform.position + cam.transform.right * (_x.Rng() - 0.5f) * 2f);
    }

    // ---- M1: CopBrain intents (docs/studio/wave3/M1-10-adapter.md) ------------------------------------

    sealed class CameraCopView : ICopView
    {
      public GameContext X;
      /// <summary>Could the player's camera see this ground point (head height, 5% margin, 120 m, not occluded).</summary>
      public bool InView(V2 p)
      {
        var cam = X.Cam; var w = new Vector3(p.X, 1.0f, p.Z);
        var v = cam.WorldToViewportPoint(w);
        if (v.z <= 0f || v.x < -0.05f || v.x > 1.05f || v.y < -0.05f || v.y > 1.05f) return false;
        if (v.z > 120f) return false;
        return !Physics.Linecast(cam.transform.position, w, X.WorldMask, QueryTriggerInteraction.Ignore);
      }
    }

    CameraCopView _view;
    readonly RaycastHit[] _wallHits = new RaycastHit[4];

    /// <summary>The camera view test the brain uses for fair spawns and despawns.</summary>
    public ICopView View => _view ?? (_view = new CameraCopView { X = _x });

    /// <summary>Highest cuff progress over all cops this tick (0..1), for the arrest ring.</summary>
    public float Arrest01;

    CopAgent Find(int id) { for (int i = 0; i < Agents.Count; i++) if (Agents[i].Id == id) return Agents[i]; return null; }

    int WallsTo(Vector3 from, Vector3 to)
    {
      Vector3 a = from + Vector3.up * 1.5f, d = to + Vector3.up * 1.2f - a;
      int n = Physics.RaycastNonAlloc(a, d.normalized, _wallHits, d.magnitude, _x.WorldMask, QueryTriggerInteraction.Ignore);
      return Mathf.Min(2, n);
    }

    /// <summary>One fixed tick of brain output: despawns, teleports, fire, damage feedback; movement is per frame.</summary>
    public void ApplyIntents(IReadOnlyList<CopIntent> intents)
    {
      Arrest01 = 0;
      Vector3 pos = _x.Motor.Pos; var cam = _x.Cam;
      for (int i = 0; i < intents.Count; i++)
      {
        var it = intents[i];
        var c = Find(it.CopId); if (c == null) continue;
        if (it.Despawn)
        {
          if (c.Model != null) Object.Destroy(c.Model.gameObject);
          Sim.Hits.Remove(c.Id); Agents.Remove(c);
          continue;
        }
        if (it.Teleport) { c.Pos = GameContext.ToUnity(it.TeleportTo); c.Path.Clear(); c.PathOk = false; }
        if (it.Repath) { c.Path.Clear(); c.PathOk = false; }
        c.Intent = it; c.HasIntent = true;
        Arrest01 = Mathf.Max(Arrest01, it.Arrest01);
        if (it.Fire)
        {
          Vector3 muzzle = c.Pos + Vector3.up * 1.4f;
          _x.Sfx.PlayAt("copShot", muzzle);
          if (_x.Mood != null) _x.Mood.NotifyShot();
          HudPresenter.Pip(PipKind.Gunfire, c.Pos, 1.5f);
          float dist = Vector3.Distance(c.Pos, pos);
          Vector3 end = it.Hit ? pos + Vector3.up * 1.2f : muzzle + new Vector3(it.TracerDir.X, 0, it.TracerDir.Z) * (dist + 4f);
          _x.Fx.Tracer(muzzle, end, "#ffe08a");
          if (!it.Hit && _x.Rng() < 0.6f) _x.Sfx.PlayAt("nearMiss", cam.transform.position + cam.transform.right * (_x.Rng() - 0.5f) * 2f);
        }
        if (it.Melee) _x.Sfx.PlayAt("punchHit", c.Pos + Vector3.up * 1.4f);
        if (it.Damage > 0) { _x.Combat.HitFeedback(HitMath.PipAngleDeg(GameContext.ToSim(pos), GameContext.ToSim(cam.transform.forward), GameContext.ToSim(c.Pos))); HudPresenter.Pip(PipKind.Damage, c.Pos); }
        // the bark's sound and caption come from SfxBridge (SimEvent.Sound); a stop or notice also points a whistle pip
        if (it.Bark != null && (it.Bark.StartsWith("cop.stop", System.StringComparison.Ordinal) || it.Bark.StartsWith("cop.notice", System.StringComparison.Ordinal)))
          HudPresenter.Pip(PipKind.Whistle, c.Pos);
      }
    }

    /// <summary>Backup the brain asked for, at its chosen spot.</summary>
    public void SpawnBackupAt(V3 at)
    {
      int id = Sim.State.World.AllocateId();
      Sim.M1.AddCop(id, at, true);
      Spawn(GameContext.ToUnity(at), CopMode.Hostile, id);
    }

    /// <summary>One baseline patrol on a graph node, preferably out of the camera's view.</summary>
    public void TopUpPatrol()
    {
      var g = Sim.Graph; int n = g.NodeCount; if (n == 0) return;
      var rng = Sim.State.Rng.Police; var view = View;
      int node = 0;
      for (int tries = 0; tries < 8; tries++) { node = (int)(rng.Next01() * n) % n; if (!view.InView(g.Pos(node))) break; }
      V2 p = g.Pos(node);
      int id = Sim.State.World.AllocateId();
      Sim.M1.AddCop(id, new V3(p.X, 0, p.Z), false);
      Spawn(new Vector3(p.X, 0, p.Z), CopMode.Patrol, id);
    }

    /// <summary>Per-frame movement along the cached intent: NavMesh path (straight-line fallback) to MoveTo at
    /// Speed, stopping within StopAt; Face overrides the heading; aiming pose.</summary>
    void MoveM1(CopAgent c, float dt)
    {
      var C = _x.C; var m = c.Model; float sp = 0;
      if (c.HasIntent)
      {
        var it = c.Intent;
        m.aiming = it.Aiming;
        if (it.Move)
        {
          Vector3 goal = GameContext.ToUnity(it.MoveTo); goal.y = 0;
          if (!c.PathOk || (goal - c.PathGoal).sqrMagnitude > 1f)
          {
            c.PathGoal = goal; c.PathIdx = 0;
            c.PathOk = _x.Nav != null && _x.Nav.IsBaked && _x.Nav.TryPath(c.Pos, goal, c.Path) && c.Path.Count > 0;
            if (!c.PathOk) c.Path.Clear();
            c.PathOk = true;  // retry only when the goal moves or the brain repaths
          }
          Vector3 next = goal;
          while (c.PathIdx < c.Path.Count)
          {
            Vector3 corner = c.Path[c.PathIdx]; corner.y = 0;
            if ((corner - c.Pos).sqrMagnitude < 0.25f) { c.PathIdx++; continue; }
            next = corner; break;
          }
          float toGoal = Vector3.Distance(new Vector3(goal.x, 0, goal.z), new Vector3(c.Pos.x, 0, c.Pos.z));
          if (toGoal > Mathf.Max(0.3f, it.StopAt))
          {
            Vector3 dv = next - c.Pos; dv.y = 0; float d = dv.magnitude;
            if (d > 0.01f)
            {
              float step = Mathf.Min(d, it.Speed * dt);
              Vector3 mv = dv / d * step;
              if (!_x.Blocked(c.Pos + mv, 0.35f)) c.Pos += mv;
              else if (!_x.Blocked(c.Pos + new Vector3(mv.x, 0, 0), 0.35f)) c.Pos += new Vector3(mv.x, 0, 0);
              else if (!_x.Blocked(c.Pos + new Vector3(0, 0, mv.z), 0.35f)) c.Pos += new Vector3(0, 0, mv.z);
              c.Yaw = Mathf.Atan2(dv.x, dv.z); sp = it.Speed;
            }
          }
        }
        if (it.Face) { Vector3 f = GameContext.ToUnity(it.FaceAt) - c.Pos; if (f.x * f.x + f.z * f.z > 0.0001f) c.Yaw = Mathf.Atan2(f.x, f.z); }
      }
      c.Rec.Pos = GameContext.ToSim(c.Pos);
      c.Flinch = Mathf.Max(0, c.Flinch - dt * 4f);
      float fl = Mathf.Min(1f, c.Flinch);
      m.transform.position = c.Pos + Vector3.up * 0.25f;
      m.transform.rotation = Quaternion.Euler(-fl * C.copFlinchPitch, c.Yaw * Mathf.Rad2Deg + fl * c.FlinchYaw, fl * 8f);
      m.Animate(sp * (c.Flinch > 0.3f ? 0.3f : 1f), dt);
    }

    /// <summary>Nearest cop to p (any mode), or null.</summary>
    public CopAgent Nearest(Vector3 p)
    {
      CopAgent best = null; float bd = float.MaxValue;
      for (int i = 0; i < Agents.Count; i++) { var c = Agents[i]; float d = (c.Pos - p).sqrMagnitude; if (d < bd) { bd = d; best = c; } }
      return best;
    }

    /// <summary>Nearest hostile cop to p, or null.</summary>
    public CopAgent NearestHostile(Vector3 p)
    {
      CopAgent best = null; float bd = float.MaxValue;
      foreach (var c in Agents) if (c.Mode == CopMode.Hostile) { float d = Vector3.Distance(c.Pos, p); if (d < bd) { bd = d; best = c; } }
      return best;
    }
  }
}
