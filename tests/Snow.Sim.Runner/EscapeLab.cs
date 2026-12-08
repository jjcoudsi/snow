// PROTOTYPE - NOT FOR PRODUCTION
// Question: under the GAME_PLAN 9.3 hiding rules, how long does going from 1-3 stars to 0 take (T(W)) for typical
//           player habits, and which modifiers / re-sight rules actually move that time?
// Date: 2026-12-08
//
// M1-14 EscapeLab (prototyper). Headless and throwaway: it informs police.json "escape", it is not M1-09.
// - Town: a greybox of Bayview's grid (Town.RX/RZ road centres, buildings inset 6 m from road centres), 3 alleys
//   (2.5 m gaps through a block) and 3 door-hide interiors. Everyone moves on a sidewalk graph (mid-block nodes every
//   11.5 / 13.3 m). Line of sight = 2D segment vs building rectangles.
// - Sight: the committed M1 test (Sim/Police Awareness.UpdateSight via PoliceRules.ForM1, police.json); stars drop
//   through WantedSystem.DropStar. Read only: nothing in Sim/ is changed.
// - Escape rules (LKP, ghost/search radius 15+10W, hide progress E, modifiers, re-sight halving) are copied from
//   GAME_PLAN 9.3 and police.json "escape" here, because M1-09 Escape.cs does not exist yet.
// - Bots know where every cop is (optimistic player). Cops never shoot (as the Wave 1 EscapeLab spec): capture = tackle.
// Run: dotnet run -c Release --project tests/Snow.Sim.Runner -- escapelab [--runs N] [--seed S] [--t 10,18,28] [--quick]
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Snow.Sim.Police;

namespace Snow.Sim.Runner
{
  public static class EscapeLab
  {
    // ------------------------------------------------------------------ config

    public enum Policy { Open, OpenCrouch, RunFar, AlleyCrouch, Indoors, KeepSprinting }

    static readonly string[] PolicyNames = { "open", "open_crouch", "run_far", "alley_crouch", "indoors", "keep_sprinting" };

    public sealed class Cfg
    {
      public float[] T = { 0f, 10f, 18f, 28f };
      public float MulMin = 0.25f, MulMax = 3f;
      public float LostSightSec = 0.5f, RadiusBase = 15f, RadiusPerStar = 10f;
      public float MBeyond = 1.5f, MAlley = 1.3f, MDoor = 1.6f, MCrouchStill = 1.2f, MSprint = 0.7f, MCopNear = 0.5f, CopNearM = 10f;
      public float ResightSec = 0.5f, ResightInstantM = 8f, ResightMul = 0.5f;
      /// <summary>Known K 0..1 during the escape (widens sight).</summary>
      public float Known;
      // speeds: SnowConfig walk/sprint/crouch; police.json force.runSpeedMps / searchSpeedMps; SnowConfig copWalk
      public float Walk = 4.6f, Sprint = 7.8f, Crouch = 2.4f, CopRun = 5.6f, CopSweep = 4.5f, CopWalk = 1.8f;
      public float ArrestReach = 1.9f, ArrestSec = 1.6f, Separation = 1.2f;
      public int[] Responders = { 0, 2, 4, 6 };
      public int Patrols = 3;
      public float LookSec = 2f, Dt = 0.1f, MaxSec = 300f;

      public Cfg Clone()
      {
        var c = (Cfg)MemberwiseClone();
        c.T = (float[])T.Clone();
        c.Responders = (int[])Responders.Clone();
        return c;
      }

      public float Radius(int w) => RadiusBase + RadiusPerStar * w;
      public float TotalT(int w) { float s = 0; for (int i = 1; i <= w; i++) s += T[i]; return s; }
    }

    static Cfg FromData(GameDefs defs, PerceptionTuning pt)
    {
      var c = new Cfg();
      Tuning d = defs.Data;
      for (int w = 1; w <= 3; w++) c.T[w] = d.Float("police.escape.hideSec." + w, c.T[w]);
      c.MulMin = d.Float("police.escape.mulMin", c.MulMin);
      c.MulMax = d.Float("police.escape.mulMax", c.MulMax);
      c.LostSightSec = d.Float("police.escape.lostSightSec", c.LostSightSec);
      c.RadiusBase = d.Float("police.escape.searchRadiusBaseM", c.RadiusBase);
      c.RadiusPerStar = d.Float("police.escape.searchRadiusPerStarM", c.RadiusPerStar);
      JsonNode mods = d.Get("police.escape.modifiers");
      for (int i = 0; i < mods.Count; i++)
      {
        JsonNode m = mods[i];
        float mul = m["mul"].AsFloat(1f);
        switch (m["id"].AsString())
        {
          case "beyond_search_radius": c.MBeyond = mul; break;
          case "in_alley": c.MAlley = mul; break;
          case "door_hide_unseen": c.MDoor = mul; break;
          case "crouched_still": c.MCrouchStill = mul; break;
          case "sprinting": c.MSprint = mul; break;
          case "unseeing_cop_near": c.MCopNear = mul; c.CopNearM = m["withinM"].AsFloat(c.CopNearM); break;
        }
      }
      c.ResightSec = d.Float("police.escape.resight.seenSec", c.ResightSec);
      c.ResightInstantM = d.Float("police.escape.resight.instantWithinM", c.ResightInstantM);
      c.ResightMul = d.Float("police.escape.resight.progressMul", c.ResightMul);
      c.CopRun = d.Float("police.force.runSpeedMps", c.CopRun);
      c.CopSweep = d.Float("police.force.searchSpeedMps", c.CopSweep);
      c.ArrestReach = d.Float("police.stars.arrest.rangeM", c.ArrestReach);
      c.ArrestSec = d.Float("police.stars.arrest.tackleSec", c.ArrestSec);
      c.Separation = d.Float("police.agents.playerSeparationM", c.Separation);
      for (int w = 1; w <= 3; w++) c.Responders[w] = pt.RespondersFor(w);
      c.Patrols = d.Int("police.force.baselineCopsDay1to2", c.Patrols);
      return c;
    }

    // ------------------------------------------------------------------ town

    sealed class Town
    {
      public enum K { Street, Alley, Interior }
      static readonly float[] RX = { 0, 46, 92, 138, 184 };
      static readonly float[] RZ = { 0, 40, 80, 120 };
      const float Inset = 6f, AlleyHalf = 1.25f;

      public readonly List<V2> P = new List<V2>();
      public readonly List<K> Kind = new List<K>();
      public readonly List<List<int>> Adj = new List<List<int>>();
      public readonly List<float[]> Rects = new List<float[]>();     // buildings: minX, minZ, maxX, maxZ
      public readonly List<float[]> AlleyStrips = new List<float[]>();
      public readonly List<int> AlleyMid = new List<int>();          // the middle node of each alley
      public readonly List<int> Interiors = new List<int>();
      public float[,] D;
      int[,] _next;
      readonly Dictionary<long, int> _byPos = new Dictionary<long, int>();

      public int N => P.Count;

      public Town()
      {
        var alleyBlocks = new[] { (1, 0), (2, 1), (0, 2) };
        var interiorBlocks = new[] { (3, 0), (1, 1), (2, 2) };

        foreach (float z in RZ)
        {
          int prev = -1;
          for (int i = 0; i < RX.Length; i++)
            for (int s = 0; s < (i < RX.Length - 1 ? 4 : 1); s++)
            {
              int n = Node(RX[i] + s * 11.5f, z, K.Street);
              if (prev >= 0) Link(prev, n);
              prev = n;
            }
        }
        foreach (float x in RX)
        {
          int prev = -1;
          for (int j = 0; j < RZ.Length; j++)
            for (int s = 0; s < (j < RZ.Length - 1 ? 3 : 1); s++)
            {
              int n = Node(x, RZ[j] + s * 40f / 3f, K.Street);
              if (prev >= 0) Link(prev, n);
              prev = n;
            }
        }

        for (int bx = 0; bx < 4; bx++)
          for (int bz = 0; bz < 3; bz++)
          {
            float x0 = RX[bx] + Inset, x1 = RX[bx + 1] - Inset, z0 = RZ[bz] + Inset, z1 = RZ[bz + 1] - Inset;
            if (Array.IndexOf(alleyBlocks, (bx, bz)) >= 0)
            {
              float mx = RX[bx] + 23f;
              Rects.Add(new[] { x0, z0, mx - AlleyHalf, z1 });
              Rects.Add(new[] { mx + AlleyHalf, z0, x1, z1 });
              AlleyStrips.Add(new[] { mx - AlleyHalf, z0, mx + AlleyHalf, z1 });
              int prev = Find(mx, RZ[bz]);
              for (int k = 1; k <= 3; k++)
              {
                int n = Node(mx, RZ[bz] + Inset + (k - 1) * 14f + 2f, K.Alley);
                if (k == 2) AlleyMid.Add(n);
                Link(prev, n); prev = n;
              }
              Link(prev, Find(mx, RZ[bz + 1]));
            }
            else Rects.Add(new[] { x0, z0, x1, z1 });

            if (Array.IndexOf(interiorBlocks, (bx, bz)) >= 0)
            {
              float dx = RX[bx] + 11.5f;
              int door = Find(dx, RZ[bz]);
              int inside = Node(dx, RZ[bz] + Inset + 6f, K.Interior);
              Link(door, inside);
              Interiors.Add(inside);
            }
          }

        // all-pairs shortest paths (Floyd); the graph is ~110 nodes
        int n0 = N;
        D = new float[n0, n0];
        _next = new int[n0, n0];
        for (int i = 0; i < n0; i++)
          for (int j = 0; j < n0; j++) { D[i, j] = i == j ? 0f : float.PositiveInfinity; _next[i, j] = i == j ? j : -1; }
        for (int i = 0; i < n0; i++)
          foreach (int j in Adj[i]) { D[i, j] = V2.Distance(P[i], P[j]); _next[i, j] = j; }
        for (int k = 0; k < n0; k++)
          for (int i = 0; i < n0; i++)
          {
            float dik = D[i, k];
            if (float.IsInfinity(dik)) continue;
            for (int j = 0; j < n0; j++)
              if (dik + D[k, j] < D[i, j]) { D[i, j] = dik + D[k, j]; _next[i, j] = _next[i, k]; }
          }
      }

      static long Key(float x, float z) => (long)Math.Round(x * 10) * 100000L + (long)Math.Round(z * 10);

      int Find(float x, float z) => _byPos[Key(x, z)];

      int Node(float x, float z, K k)
      {
        long key = Key(x, z);
        if (_byPos.TryGetValue(key, out int i)) return i;
        P.Add(new V2(x, z)); Kind.Add(k); Adj.Add(new List<int>());
        _byPos[key] = P.Count - 1;
        return P.Count - 1;
      }

      void Link(int a, int b)
      {
        if (a == b || Adj[a].Contains(b)) return;
        Adj[a].Add(b); Adj[b].Add(a);
      }

      /// <summary>Node indices from <paramref name="from"/> to <paramref name="to"/> inclusive.</summary>
      public void Route(int from, int to, List<int> into)
      {
        into.Clear();
        if (from < 0 || to < 0 || _next[from, to] < 0) return;
        int c = from;
        into.Add(c);
        while (c != to) { c = _next[c, to]; into.Add(c); }
      }

      static bool Inside(float[] r, V2 p) => p.X > r[0] && p.X < r[2] && p.Z > r[1] && p.Z < r[3];

      static bool Clip(float p, float q, ref float t0, ref float t1)
      {
        if (Math.Abs(p) < 1e-9f) return q >= 0f;
        float r = q / p;
        if (p < 0f) { if (r > t1) return false; if (r > t0) t0 = r; }
        else { if (r < t0) return false; if (r < t1) t1 = r; }
        return true;
      }

      static bool SegHits(float[] r, V2 a, V2 b)
      {
        float t0 = 0f, t1 = 1f, dx = b.X - a.X, dz = b.Z - a.Z;
        return Clip(-dx, a.X - r[0], ref t0, ref t1) && Clip(dx, r[2] - a.X, ref t0, ref t1)
            && Clip(-dz, a.Z - r[1], ref t0, ref t1) && Clip(dz, r[3] - a.Z, ref t0, ref t1) && t0 <= t1;
      }

      /// <summary>Nothing blocks a-b. Two points inside the same building (an interior) see each other.</summary>
      public bool Clear(V2 a, V2 b)
      {
        foreach (var r in Rects)
        {
          bool ia = Inside(r, a), ib = Inside(r, b);
          if (ia && ib) continue;
          if (ia || ib) return false;
          if (SegHits(r, a, b)) return false;
        }
        return true;
      }

      public bool InAlley(V2 p)
      {
        foreach (var r in AlleyStrips) if (p.X >= r[0] && p.X <= r[2] && p.Z >= r[1] && p.Z <= r[3]) return true;
        return false;
      }

      public bool IsInterior(V2 p)
      {
        foreach (int i in Interiors) if (V2.Distance(P[i], p) < 0.5f) return true;
        return false;
      }

      /// <summary>Nearest node with a clear line from <paramref name="p"/> (falls back to plain nearest).</summary>
      public int Nearest(V2 p)
      {
        int best = -1, any = -1; float bd = float.MaxValue, ad = float.MaxValue;
        for (int i = 0; i < N; i++)
        {
          float d = V2.SqrDistance(P[i], p);
          if (d < ad) { ad = d; any = i; }
          if (d < bd && Clear(p, P[i])) { bd = d; best = i; }
        }
        return best >= 0 ? best : any;
      }
    }

    // ------------------------------------------------------------------ agents

    sealed class Mover
    {
      public V2 Pos;
      public V2 Facing = new V2(1, 0);
      public readonly List<int> Path = new List<int>();

      public float Step(Town t, float speed, float dt)
      {
        float budget = speed * dt, moved = 0f;
        while (budget > 1e-5f && Path.Count > 0)
        {
          V2 d = t.P[Path[0]] - Pos;
          float len = d.Length;
          if (len > 1e-4f) Facing = d / len;
          if (len <= budget) { Pos = t.P[Path[0]]; budget -= len; moved += len; Path.RemoveAt(0); }
          else { Pos += d * (budget / len); moved += budget; budget = 0f; }
        }
        return moved;
      }

      public float StepDirect(V2 target, float stopAt, float speed, float dt)
      {
        Path.Clear();
        V2 d = target - Pos;
        float len = d.Length;
        if (len > 1e-4f) Facing = d / len;
        float go = Math.Min(speed * dt, Math.Max(0f, len - stopAt));
        if (go > 0f) Pos += d * (go / len);
        return go;
      }

      /// <summary>The node to route from: the one being walked to, else the nearest visible one.</summary>
      public int From(Town t) => Path.Count > 0 ? Path[0] : t.Nearest(Pos);

      public void RouteTo(Town t, int target)
      {
        var tmp = new List<int>();
        t.Route(From(t), target, tmp);
        Path.Clear(); Path.AddRange(tmp);
      }
    }

    enum Phase { Chase, ToLkp, Look, Sweep, PatrolWalk, PatrolLook }

    sealed class Cop
    {
      public CopRecord R;
      public readonly Mover M = new Mover();
      public bool Hunter;
      public Phase Ph;
      public float LookT, RepathT, SeenT, TackleT;
      public bool NeedPath;
    }

    // ------------------------------------------------------------------ one run

    public struct RunResult
    {
      public int Outcome;      // 0 escaped, 1 arrested, 2 timeout
      public float Time;       // seconds from the chase start
      public int Resights;
      public float FirstSearch;
      public float[] AtLevel;  // seconds spent at each star level (index 1..3)
    }

    sealed class Lab
    {
      readonly Town _t;
      readonly Cfg _c;
      readonly Awareness _aw;
      readonly WantedSystem _ws;

      public Lab(Town t, Cfg c, Awareness aw, WantedSystem ws) { _t = t; _c = c; _aw = aw; _ws = ws; }

      public RunResult Run(Policy pol, int startW, IRandom rng)
      {
        Town t = _t; Cfg c = _c;
        var res = new RunResult { AtLevel = new float[4], FirstSearch = -1f };
        var s = new PoliceState { StarLevel = startW, Wanted = true, Known = c.Known };
        var cops = new List<Cop>();
        var player = new Mover();

        // player on a random street node
        var street = new List<int>();
        for (int i = 0; i < t.N; i++) if (t.Kind[i] == Town.K.Street) street.Add(i);
        player.Pos = t.P[street[rng.Range(0, street.Count)]];

        // hunter 0: 12-18 m away with a clear line, facing the player (the chase starts seen)
        int id = 1;
        var near = street.Where(i => { float d = V2.Distance(t.P[i], player.Pos); return d >= 11f && d <= 19f && t.Clear(t.P[i], player.Pos); }).ToList();
        int h0 = near.Count > 0 ? near[rng.Range(0, near.Count)] : street[rng.Range(0, street.Count)];
        Cop AddCop(int node, bool hunter)
        {
          var cop = new Cop { R = s.AddCop(id++, new V3(t.P[node].X, 0, t.P[node].Z), hunter ? CopMode.Hostile : CopMode.Patrol), Hunter = hunter };
          cop.M.Pos = t.P[node];
          float a = rng.Next01() * 6.2831853f;
          cop.M.Facing = new V2((float)Math.Cos(a), (float)Math.Sin(a));
          cop.Ph = hunter ? Phase.Chase : Phase.PatrolWalk;
          cops.Add(cop);
          return cop;
        }
        var first = AddCop(h0, true);
        first.M.Facing = (player.Pos - first.M.Pos).Normalized;
        var mid = street.Where(i => { float d = V2.Distance(t.P[i], player.Pos); return d >= 30f && d <= 70f; }).ToList();
        for (int k = 1; k < c.Responders[startW]; k++) AddCop(mid[rng.Range(0, mid.Count)], true);
        var far = street.Where(i => V2.Distance(t.P[i], player.Pos) >= 40f).ToList();
        for (int k = 0; k < c.Patrols; k++) AddCop(far[rng.Range(0, far.Count)], false);

        bool searching = false;
        float lostT = 0f, E = 0f, time = 0f, replanT = 0f;
        V2 lkp = player.Pos;
        int holdTarget = -1;
        bool enteredUnseen = false, wasInterior = false;
        var input = new PolicePlayerInput();
        bool crouched = false;

        while (true)
        {
          float dt = c.Dt;
          int W = s.StarLevel;
          float radius = c.Radius(W);

          // ---------------- player
          bool chased = !searching;
          bool flee = chased || pol == Policy.KeepSprinting;
          float speed = 0f;
          crouched = false;
          replanT -= dt;
          if (flee)
          {
            holdTarget = -1;
            if (replanT <= 0f || player.Path.Count == 0) { PlanFlee(player, cops, lkp, chased); replanT = 0.5f; }
            speed = c.Sprint;
          }
          else
          {
            // searching: policy
            if (pol == Policy.Open || pol == Policy.OpenCrouch) { player.Path.Clear(); crouched = pol == Policy.OpenCrouch; }
            else
            {
              if (holdTarget < 0 || (pol == Policy.RunFar && V2.Distance(t.P[holdTarget], lkp) <= radius))
              { holdTarget = PickHideTarget(pol, player, cops, lkp, radius); replanT = 0f; }
              bool there = holdTarget >= 0 && V2.Distance(player.Pos, t.P[holdTarget]) < 0.05f;
              if (!there && holdTarget >= 0)
              {
                if (replanT <= 0f) { PlanTo(player, cops, holdTarget); replanT = 1f; }
                speed = AnyHunterWithin(cops, player.Pos, 25f) ? c.Sprint : c.Walk;
              }
              else { player.Path.Clear(); crouched = pol == Policy.AlleyCrouch; }
            }
          }
          float moved = speed > 0f ? player.Step(t, speed, dt) : 0f;
          bool sprinting = speed >= c.Sprint && moved > 0f;
          bool inInterior = t.IsInterior(player.Pos);
          if (inInterior && !wasInterior) enteredUnseen = searching;
          wasInterior = inInterior;

          // ---------------- cops
          foreach (var cop in cops) StepCop(cop, cops, player, lkp, searching, W, rng, dt);

          // ---------------- perception (committed M1 sight test)
          foreach (var cop in cops)
          {
            cop.R.Pos = new V3(cop.M.Pos.X, 0, cop.M.Pos.Z);
            cop.R.Facing = cop.M.Facing;
            cop.R.ClearLine = t.Clear(cop.M.Pos, player.Pos);
          }
          input.Pos = new V3(player.Pos.X, 0, player.Pos.Z);
          input.Crouched = crouched;
          input.Sprinting = sprinting;
          bool anySee = _aw.UpdateSight(s, input);
          foreach (var cop in cops)
          {
            cop.SeenT = cop.R.Sees ? cop.SeenT + dt : 0f;
            if (cop.R.Sees && !cop.Hunter) { cop.Hunter = true; cop.R.Mode = CopMode.Hostile; cop.Ph = searching ? Phase.Look : Phase.Chase; cop.LookT = 0f; }
          }

          // ---------------- escape rules (GAME_PLAN 9.3)
          if (!searching)
          {
            if (anySee) { lostT = 0f; lkp = player.Pos; }
            else
            {
              lostT += dt;
              lkp = lostT <= c.LostSightSec ? player.Pos : lkp; // 0.5 s scent grace, then fixed
              if (lostT >= c.LostSightSec)
              {
                searching = true; holdTarget = -1;
                if (res.FirstSearch < 0f) res.FirstSearch = time;
                foreach (var cop in cops) if (cop.Hunter) { cop.Ph = Phase.ToLkp; cop.NeedPath = true; }
              }
            }
          }
          else
          {
            bool resight = false;
            foreach (var cop in cops)
              if (cop.R.Sees && (cop.SeenT >= c.ResightSec || V2.Distance(cop.M.Pos, player.Pos) <= c.ResightInstantM)) resight = true;
            if (resight)
            {
              E *= c.ResightMul;
              res.Resights++;
              searching = false; lostT = 0f; lkp = player.Pos; holdTarget = -1;
              foreach (var cop in cops) if (cop.Hunter) cop.Ph = Phase.Chase;
            }
            else
            {
              float m = 1f;
              if (V2.Distance(player.Pos, lkp) > radius) m *= c.MBeyond;
              if (t.InAlley(player.Pos)) m *= c.MAlley;
              if (inInterior && enteredUnseen) m *= c.MDoor;
              if (crouched && moved <= 0f) m *= c.MCrouchStill;
              if (sprinting) m *= c.MSprint;
              foreach (var cop in cops)
                if (!cop.R.Sees && V2.Distance(cop.M.Pos, player.Pos) <= c.CopNearM) { m *= c.MCopNear; break; }
              m = Math.Max(c.MulMin, Math.Min(c.MulMax, m));
              E += dt * m;
              if (E >= c.T[W])
              {
                E = 0f;
                _ws.DropStar(s, null);
                if (s.StarLevel == 0) { res.AtLevel[W] += dt; res.Outcome = 0; res.Time = time + dt; return res; }
                ReleaseExcess(cops, player.Pos, c.Responders[s.StarLevel]);
              }
            }
          }

          // ---------------- arrest (tackle)
          foreach (var cop in cops)
          {
            if (cop.R.Sees && V2.Distance(cop.M.Pos, player.Pos) <= c.ArrestReach) cop.TackleT += dt; else cop.TackleT = 0f;
            if (cop.TackleT >= c.ArrestSec) { res.AtLevel[W] += dt; res.Outcome = 1; res.Time = time + dt; return res; }
          }

          res.AtLevel[W] += dt;
          time += dt;
          if (time >= c.MaxSec) { res.Outcome = 2; res.Time = time; return res; }
        }
      }

      static bool AnyHunterWithin(List<Cop> cops, V2 p, float r)
      {
        foreach (var cop in cops) if (cop.Hunter && V2.Distance(cop.M.Pos, p) <= r) return true;
        return false;
      }

      void ReleaseExcess(List<Cop> cops, V2 player, int allowed)
      {
        var hunters = cops.Where(k => k.Hunter).OrderByDescending(k => V2.Distance(k.M.Pos, player)).ToList();
        for (int i = 0; i < hunters.Count - allowed; i++)
        {
          hunters[i].Hunter = false; hunters[i].R.Mode = CopMode.Patrol; hunters[i].Ph = Phase.PatrolWalk; hunters[i].M.Path.Clear();
        }
      }

      void StepCop(Cop cop, List<Cop> cops, Mover player, V2 lkp, bool searching, int W, IRandom rng, float dt)
      {
        Town t = _t; Cfg c = _c;
        cop.RepathT -= dt;
        switch (cop.Ph)
        {
          case Phase.Chase:
            // live LKP while perceived (+ grace); never the hidden player
            if (V2.Distance(cop.M.Pos, lkp) < 40f && t.Clear(cop.M.Pos, lkp)) cop.M.StepDirect(lkp, c.Separation, c.CopRun, dt);
            else
            {
              if (cop.RepathT <= 0f || cop.M.Path.Count == 0) { cop.M.RouteTo(t, t.Nearest(lkp)); cop.RepathT = 0.5f; }
              cop.M.Step(t, c.CopRun, dt);
            }
            break;
          case Phase.ToLkp:
            if (cop.NeedPath) { cop.M.RouteTo(t, t.Nearest(lkp)); cop.NeedPath = false; }
            if (cop.M.Path.Count == 0) { cop.Ph = Phase.Look; cop.LookT = c.LookSec; }
            else cop.M.Step(t, c.CopRun, dt);
            break;
          case Phase.Look:
          case Phase.PatrolLook:
          {
            float before = cop.LookT;
            cop.LookT -= dt;
            float q = c.LookSec / 4f;
            if (Math.Floor(before / q) != Math.Floor(cop.LookT / q)) cop.M.Facing = new V2(-cop.M.Facing.Z, cop.M.Facing.X);
            if (cop.LookT <= 0f)
            {
              if (cop.Ph == Phase.Look)
              {
                cop.Ph = Phase.Sweep;
                float r = c.Radius(W);
                var cand = new List<int>();
                for (int i = 0; i < t.N; i++)
                  if (t.Kind[i] != Town.K.Interior && V2.Distance(t.P[i], lkp) <= r && V2.Distance(t.P[i], cop.M.Pos) > 1f) cand.Add(i);
                if (cand.Count > 0) cop.M.RouteTo(t, cand[rng.Range(0, cand.Count)]);
              }
              else cop.Ph = Phase.PatrolWalk;
            }
            break;
          }
          case Phase.Sweep:
            if (cop.M.Path.Count == 0) { cop.Ph = Phase.Look; cop.LookT = c.LookSec; }
            else cop.M.Step(t, c.CopSweep, dt);
            break;
          case Phase.PatrolWalk:
            if (cop.M.Path.Count == 0)
            {
              var cand = new List<int>();
              for (int i = 0; i < t.N; i++)
                if (t.Kind[i] == Town.K.Street) { float d = V2.Distance(t.P[i], cop.M.Pos); if (d > 10f && d < 60f) cand.Add(i); }
              cop.M.RouteTo(t, cand[rng.Range(0, cand.Count)]);
            }
            cop.M.Step(t, c.CopWalk, dt);
            if (cop.M.Path.Count == 0) { cop.Ph = Phase.PatrolLook; cop.LookT = 1.5f; }
            break;
        }
      }

      // ---- player planning: Dijkstra with a penalty near cops (bots know where every cop is)

      float[] _cost; int[] _prev;

      void Plan(Mover player, List<Cop> cops, bool hunterOnly)
      {
        Town t = _t;
        int n = t.N;
        _cost ??= new float[n]; _prev ??= new int[n];
        var pen = new float[n];
        for (int i = 0; i < n; i++)
          foreach (var cop in cops)
          {
            if (hunterOnly && !cop.Hunter) continue;
            float d = V2.Distance(cop.M.Pos, t.P[i]);
            if (d < 15f) pen[i] += (15f - d) * 20f;
            if (d < 24f && t.Clear(cop.M.Pos, t.P[i])) pen[i] += 40f;
          }
        var done = new bool[n];
        for (int i = 0; i < n; i++) { _cost[i] = float.PositiveInfinity; _prev[i] = -1; }
        int src = player.From(t);
        _cost[src] = V2.Distance(player.Pos, t.P[src]);
        for (int it = 0; it < n; it++)
        {
          int u = -1; float bu = float.PositiveInfinity;
          for (int i = 0; i < n; i++) if (!done[i] && _cost[i] < bu) { bu = _cost[i]; u = i; }
          if (u < 0) break;
          done[u] = true;
          foreach (int v in t.Adj[u])
          {
            float nc = bu + V2.Distance(t.P[u], t.P[v]) + pen[v];
            if (nc < _cost[v]) { _cost[v] = nc; _prev[v] = u; }
          }
        }
      }

      void FollowPlan(Mover player, int target)
      {
        var rev = new List<int>();
        for (int v = target; v >= 0; v = _prev[v]) rev.Add(v);
        rev.Reverse();
        player.Path.Clear(); player.Path.AddRange(rev);
      }

      void PlanFlee(Mover player, List<Cop> cops, V2 lkp, bool chased)
      {
        Town t = _t;
        Plan(player, cops, false);
        int best = -1; float bs = float.NegativeInfinity;
        for (int i = 0; i < t.N; i++)
        {
          if (t.Kind[i] == Town.K.Interior || float.IsInfinity(_cost[i])) continue;
          if (V2.Distance(t.P[i], player.Pos) < 15f) continue; // always keep moving while fleeing
          float md = float.MaxValue; bool seen = false;
          foreach (var cop in cops)
          {
            float d = V2.Distance(cop.M.Pos, t.P[i]);
            if (cop.Hunter && d < md) md = d;
            if (d < 24f && t.Clear(cop.M.Pos, t.P[i])) seen = true;
          }
          if (md == float.MaxValue) md = 60f;
          float score = Math.Min(md, 60f) - 0.25f * _cost[i] - (seen ? 30f : 0f) + (chased ? 0f : 0.3f * V2.Distance(t.P[i], lkp));
          if (score > bs) { bs = score; best = i; }
        }
        if (best >= 0) FollowPlan(player, best);
      }

      void PlanTo(Mover player, List<Cop> cops, int target)
      {
        Plan(player, cops, false);
        if (!float.IsInfinity(_cost[target])) FollowPlan(player, target);
      }

      int PickHideTarget(Policy pol, Mover player, List<Cop> cops, V2 lkp, float radius)
      {
        Town t = _t;
        Plan(player, cops, false);
        IEnumerable<int> cand;
        if (pol == Policy.RunFar) cand = Enumerable.Range(0, t.N).Where(i => t.Kind[i] == Town.K.Street && V2.Distance(t.P[i], lkp) > radius + 8f);
        else if (pol == Policy.AlleyCrouch) cand = t.AlleyMid;
        else cand = t.Interiors;
        int best = -1; float bc = float.PositiveInfinity;
        foreach (int i in cand) if (_cost[i] < bc) { bc = _cost[i]; best = i; }
        return best;
      }
    }

    // ------------------------------------------------------------------ batches and stats

    sealed class Stats
    {
      public int Runs, Esc, Arr, Tmo;
      public float P10, P25, P50, P75, P90, MeanResights, FirstSearchP50, HideP50;
      public float[] LevelP50 = new float[4];
    }

    static float Pct(List<float> sorted, float p)
    {
      if (sorted.Count == 0) return float.NaN;
      float idx = p * (sorted.Count - 1);
      int lo = (int)Math.Floor(idx), hi = Math.Min(sorted.Count - 1, lo + 1);
      return sorted[lo] + (sorted[hi] - sorted[lo]) * (idx - lo);
    }

    static Stats Batch(Town town, Cfg cfg, Awareness aw, WantedSystem ws, Policy pol, int w, int runs, ulong seed)
    {
      var results = new RunResult[runs];
      Parallel.For(0, runs, i =>
      {
        var rng = new SimRandom(seed + (ulong)(i * 7919) + (ulong)pol * 1000003UL + (ulong)w * 7777777UL).Police;
        results[i] = new Lab(town, cfg, aw, ws).Run(pol, w, rng);
      });
      var st = new Stats { Runs = runs };
      var times = new List<float>();
      var first = new List<float>();
      var hide = new List<float>();
      var lv = new[] { null, new List<float>(), new List<float>(), new List<float>() };
      float rs = 0f;
      foreach (var r in results)
      {
        if (r.Outcome == 0) { st.Esc++; times.Add(r.Time); hide.Add(r.Time - Math.Max(0f, r.FirstSearch)); for (int k = 1; k <= w; k++) lv[k].Add(r.AtLevel[k]); }
        else if (r.Outcome == 1) st.Arr++;
        else st.Tmo++;
        if (r.FirstSearch >= 0f) first.Add(r.FirstSearch);
        rs += r.Resights;
      }
      times.Sort(); first.Sort(); hide.Sort();
      st.HideP50 = Pct(hide, 0.5f);
      st.P10 = Pct(times, 0.1f); st.P25 = Pct(times, 0.25f); st.P50 = Pct(times, 0.5f); st.P75 = Pct(times, 0.75f); st.P90 = Pct(times, 0.9f);
      st.MeanResights = rs / runs;
      st.FirstSearchP50 = Pct(first, 0.5f);
      for (int k = 1; k <= w; k++) { lv[k].Sort(); st.LevelP50[k] = Pct(lv[k], 0.5f); }
      return st;
    }

    static string F(float v) => float.IsNaN(v) ? "-" : v.ToString("0.0", CultureInfo.InvariantCulture);
    static string Pc(int n, int of) => (100.0 * n / of).ToString("0.0", CultureInfo.InvariantCulture) + "%";

    /// <summary>Time with no cops at all: sum(T) / clamp(product of the policy's standing modifiers).</summary>
    static float Arithmetic(Cfg c, Policy pol, int w)
    {
      float m = pol switch
      {
        Policy.Open => 1f,
        Policy.OpenCrouch => c.MCrouchStill,
        Policy.RunFar => c.MBeyond,
        Policy.AlleyCrouch => c.MAlley * c.MCrouchStill,
        Policy.Indoors => c.MDoor,
        _ => c.MSprint * c.MBeyond,
      };
      return c.TotalT(w) / Math.Max(c.MulMin, Math.Min(c.MulMax, m));
    }

    public static int Run(string[] args)
    {
      int runs = 1000; ulong seed = 20261208UL; float[] tOverride = null; bool quick = false;
      for (int i = 1; i < args.Length; i++)
      {
        string a = args[i];
        if (a == "--runs" && i + 1 < args.Length) runs = int.Parse(args[++i], CultureInfo.InvariantCulture);
        else if (a == "--seed" && i + 1 < args.Length) seed = ulong.Parse(args[++i], CultureInfo.InvariantCulture);
        else if (a == "--t" && i + 1 < args.Length) tOverride = args[++i].Split(',').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray();
        else if (a == "--quick") quick = true;
      }
      if (quick) runs = Math.Min(runs, 200);

      string dataDir = FindDataDir();
      if (dataDir == null) { Console.Error.WriteLine("escapelab: Assets/SNOW/Resources/Data not found above " + AppContext.BaseDirectory); return 2; }
      GameDefs defs = DefsLoader.Load(n => { string p = Path.Combine(dataDir, n + ".json"); return File.Exists(p) ? File.ReadAllText(p) : null; });
      var rules = PoliceRules.ForM1(defs, new SimRandom(1).Police);
      Cfg baseCfg = FromData(defs, rules.M1Tuning);
      if (tOverride != null) for (int w = 1; w <= 3 && w - 1 < tOverride.Length; w++) baseCfg.T[w] = tOverride[w - 1];

      var town = new Town();
      var sw = System.Diagnostics.Stopwatch.StartNew();
      var pols = (Policy[])Enum.GetValues(typeof(Policy));
      var sb = new StringBuilder();
      void L(string s = "") { sb.AppendLine(s); Console.WriteLine(s); }

      L("# EscapeLab output");
      L();
      L($"runs/cell {runs}, seed {seed}, T = {F(baseCfg.T[1])}/{F(baseCfg.T[2])}/{F(baseCfg.T[3])} s, resight x{F(baseCfg.ResightMul)}, " +
        $"radius {F(baseCfg.RadiusBase)}+{F(baseCfg.RadiusPerStar)}W m, responders {baseCfg.Responders[1]}/{baseCfg.Responders[2]}/{baseCfg.Responders[3]} + {baseCfg.Patrols} patrols, " +
        $"town nodes {town.N}, sight {F(rules.M1Tuning.SightRangeM)} m +-{F(rules.M1Tuning.HalfAngleDeg)} deg, K {F(baseCfg.Known)}");
      L();

      // 1. baseline
      L("## 1. Time from W stars to 0 (seconds from the chase start; escaped runs only)");
      L();
      L("| policy | W | escaped | arrested | timeout (300 s) | p10 | p25 | p50 | p75 | p90 | no-cop arithmetic | re-sights/run | first search p50 | p50 from first search |");
      L("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
      var baseline = new Dictionary<(Policy, int), Stats>();
      foreach (var pol in pols)
        for (int w = 1; w <= 3; w++)
        {
          var st = Batch(town, baseCfg, rules.Awareness, rules.Wanted, pol, w, runs, seed);
          baseline[(pol, w)] = st;
          L($"| {PolicyNames[(int)pol]} | {w} | {Pc(st.Esc, runs)} | {Pc(st.Arr, runs)} | {Pc(st.Tmo, runs)} | {F(st.P10)} | {F(st.P25)} | {F(st.P50)} | {F(st.P75)} | {F(st.P90)} | {F(Arithmetic(baseCfg, pol, w))} | {st.MeanResights.ToString("0.00", CultureInfo.InvariantCulture)} | {F(st.FirstSearchP50)} | {F(st.HideP50)} |");
        }
      L();
      L("### Median seconds spent at each star level, starting at 3 (includes the chase before the first search)");
      L();
      L("| policy | at 3 | at 2 | at 1 |");
      L("|---|---|---|---|");
      foreach (var pol in pols) { var st = baseline[(pol, 3)]; L($"| {PolicyNames[(int)pol]} | {F(st.LevelP50[3])} | {F(st.LevelP50[2])} | {F(st.LevelP50[1])} |"); }
      L();

      void Variant(string title, IEnumerable<(string name, Cfg cfg)> variants)
      {
        L("## " + title);
        L();
        L("| variant | " + string.Join(" | ", pols.Select(p => PolicyNames[(int)p] + " p50 / p90 / esc")) + " |");
        L("|---|" + string.Concat(pols.Select(_ => "---|")));
        foreach (var (name, cfg) in variants)
        {
          var cells = pols.Select(p => { var st = Batch(town, cfg, rules.Awareness, rules.Wanted, p, 3, runs, seed); return $"{F(st.P50)} / {F(st.P90)} / {Pc(st.Esc, runs)}"; });
          L($"| {name} | " + string.Join(" | ", cells) + " |");
        }
        L();
      }

      Cfg With(Action<Cfg> a) { var c = baseCfg.Clone(); a(c); return c; }

      // 2. re-sight rules at 3 stars
      Variant("2. Re-sight rule, start at 3 stars", new[]
      {
        ("halve E (plan)", baseCfg),
        ("reset E to 0", With(c => c.ResightMul = 0f)),
        ("keep E (pause only)", With(c => c.ResightMul = 1f)),
        ("halve, re-sight needs 1.0 s", With(c => c.ResightSec = 1f)),
        ("halve, instant within 5 m", With(c => c.ResightInstantM = 5f)),
      });

      // 3. modifier ablation at 3 stars
      Variant("3. Modifier ablation (one modifier set to x1), start at 3 stars", new[]
      {
        ("all on (plan)", baseCfg),
        ("beyond radius x1", With(c => c.MBeyond = 1f)),
        ("alley x1", With(c => c.MAlley = 1f)),
        ("door-hide x1", With(c => c.MDoor = 1f)),
        ("crouched-still x1", With(c => c.MCrouchStill = 1f)),
        ("sprinting x1", With(c => c.MSprint = 1f)),
        ("unseeing cop near x1", With(c => c.MCopNear = 1f)),
        ("search radius 15+5W", With(c => c.RadiusPerStar = 5f)),
      });

      // 4. Known and cop count
      Variant("4. Known and cop count, start at 3 stars", new[]
      {
        ("K = 0 (plan)", baseCfg),
        ("K = 0.9 (sight 31 m)", With(c => c.Known = 0.9f)),
        ("responders 2/3/4", With(c => { c.Responders[1] = 2; c.Responders[2] = 3; c.Responders[3] = 4; })),
        ("sweep speed 3.0 m/s", With(c => c.CopSweep = 3.0f)),
      });

      // 5. candidate T(W)
      Variant("5. Candidate T(W), start at 3 stars", new[]
      {
        ("T 10/18/28 (plan)", With(c => { c.T[1] = 10; c.T[2] = 18; c.T[3] = 28; })),
        ("T 8/14/22", With(c => { c.T[1] = 8; c.T[2] = 14; c.T[3] = 22; })),
        ("T 10/16/24", With(c => { c.T[1] = 10; c.T[2] = 16; c.T[3] = 24; })),
        ("T 7/12/20", With(c => { c.T[1] = 7; c.T[2] = 12; c.T[3] = 20; })),
        ("T 8/14/22, door-hide x2.0", With(c => { c.T[1] = 8; c.T[2] = 14; c.T[3] = 22; c.MDoor = 2f; })),
        ("T 12/20/35 (game-designer)", With(c => { c.T[1] = 12; c.T[2] = 20; c.T[3] = 35; })),
      });

      L($"elapsed {sw.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture)} s");
      try
      {
        string outDir = Path.Combine(Path.GetTempPath(), "snow-escapelab");
        Directory.CreateDirectory(outDir);
        File.WriteAllText(Path.Combine(outDir, "escapelab.md"), sb.ToString());
        Console.WriteLine("written " + Path.Combine(outDir, "escapelab.md"));
      }
      catch (IOException) { }
      return 0;
    }

    static string FindDataDir()
    {
      var d = new DirectoryInfo(AppContext.BaseDirectory);
      while (d != null)
      {
        string p = Path.Combine(d.FullName, "Assets", "SNOW", "Resources", "Data");
        if (Directory.Exists(p)) return p;
        d = d.Parent;
      }
      return null;
    }
  }
}
