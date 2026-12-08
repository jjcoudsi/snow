// Snow.Sim police (W2-07): today's suspicion / wanted / stop-and-search rules, ported from
// SnowGame.Play.cs (UpdatePlay "suspicion and wanted", backup, GoHostile, ResolveSearch, BlackOut)
// with one deliberate change: instant wanted needs a cop with line of sight (BUGS H6).
//
// Runtime call order each frame:
//   1. write every cop's Pos, Sees, ClearLine (raycasts live on the Runtime side);
//   2. crimes as they happen: ReportCrime (then CopDowned for a KO'd cop);
//   3. Tick; if StopDue, ResolveStop and apply the seizure; if SpawnBackup, spawn + AddCop(Hostile);
//   4. read cop Mode back (a cop moved to Patrol picks a new patrol node).
//
// M1-08: with LegacyRules == false the same entry points run the M1 perception rules (Awareness,
// WantedSystem, Search; GAME_PLAN 9.1-9.2). Then the Runtime writes Pos, Facing, ClearLine and
// WallsToPlayer per cop (Sees becomes an output), fills the M1 fields of PolicePlayerInput, and also
// calls ReportSound for gunshots/fights and CallerInvestigate for completed calls. Legacy stays the
// default until W2-09 wires M1; escape (M1-09) and backup/brains (M1-10) are not in M1 mode yet.
using System.Collections.Generic;

namespace Snow.Sim.Police
{
  /// <summary>Stateless rules over a <see cref="PoliceState"/>; all numbers come from <see cref="PoliceTuning"/>.</summary>
  public sealed class PoliceRules
  {
    readonly PoliceTuning _t;
    readonly int _player;

    /// <summary>True: today's rules (W2-07 port). False: M1 perception rules (M1-08).</summary>
    public bool LegacyRules = true;
    /// <summary>The police RNG stream (SimRandom.Police): hearing reaction delays in M1 mode.</summary>
    public IRandom Rng;

    public PoliceRules(PoliceTuning tuning, int playerIndex = 0) : this(tuning, null, null, playerIndex) { }

    /// <summary>Rules with explicit M1 tuning. Still legacy until <see cref="LegacyRules"/> is set false.</summary>
    public PoliceRules(PoliceTuning tuning, PerceptionTuning m1, IRandom policeRng, int playerIndex = 0)
    {
      _t = tuning ?? new PoliceTuning();
      _player = playerIndex;
      M1Tuning = m1 ?? new PerceptionTuning();
      Rng = policeRng;
      Awareness = new Awareness(M1Tuning, playerIndex);
      Wanted = new WantedSystem(M1Tuning, playerIndex);
      Search = new Search(M1Tuning, Wanted, playerIndex);
      Known = new Known(M1Tuning, playerIndex);
      Escape = new Escape(M1Tuning, Wanted, Known, playerIndex);
    }

    /// <summary>M1 rules from police.json (via Sim/Defs) on the given police RNG stream.</summary>
    public static PoliceRules ForM1(GameDefs defs, IRandom policeRng, int playerIndex = 0) =>
      new PoliceRules(new PoliceTuning(), PerceptionTuning.FromDefs(defs), policeRng, playerIndex) { LegacyRules = false };

    public PoliceTuning Tuning => _t;
    public PerceptionTuning M1Tuning { get; }
    public Awareness Awareness { get; }
    public WantedSystem Wanted { get; }
    public Search Search { get; }
    public Known Known { get; }
    public Escape Escape { get; }

    PoliceTickResult TickM1(PoliceState s, float dt, in PolicePlayerInput p, EventQueue events)
    {
      var r = new PoliceTickResult();
      Awareness.UpdateSight(s, p);
      if (!(dt > 0f)) return r;
      if (Rng == null) throw new System.InvalidOperationException("M1 police rules need PoliceRules.Rng (the police stream)");
      Awareness.Tick(s, dt, p, Rng, events);
      Wanted.CheckAim(s, p, events);
      r.StopDue = Search.Tick(s, dt, p, events);
      Escape.Tick(s, dt, p, events);
      Known.Tick(s, dt);
      return r;
    }

    /// <summary>One frame of the rules. While a stop is running only the stop timer moves (as today:
    /// the whole street freezes for the search).</summary>
    public PoliceTickResult Tick(PoliceState s, float dt, in PolicePlayerInput p, EventQueue events)
    {
      if (!LegacyRules) return TickM1(s, dt, p, events);
      var r = new PoliceTickResult();
      if (s.InStop)
      {
        s.StopT -= dt;
        r.StopDue = s.StopT <= 0f;
        return r;
      }

      bool seen = false, closeCop = false;
      foreach (var c in s.Cops)
      {
        if (!c.Active || !c.Sees) continue;
        seen = true;
        if (V3.Distance(c.Pos, p.Pos) < _t.NoticeRange) closeCop = true;
      }

      if (s.Wanted)
      {
        bool chased = false;
        foreach (var c in s.Cops)
          if (c.Mode == CopMode.Hostile && c.ClearLine && V3.Distance(c.Pos, p.Pos) < _t.ChaseRange) chased = true;
        s.LostT = seen || chased ? 0f : s.LostT + dt;
        if (s.LostT >= _t.LoseSecs)
        {
          s.Wanted = false;
          s.Suspicion = _t.SuspAfterLost;
          StandDown(s);
          Push(events, SimEvent.Note(_player, PoliceText.Lost));
          Push(events, SimEvent.Sound(PoliceText.CueWin, p.Pos.XZ));
          Push(events, SimEvent.StarsChanged(_player, 0));
        }
      }
      else
      {
        float rise = 0f;
        if (closeCop && p.HasProduct)
          rise += _t.SuspRate * (p.Sprinting ? _t.SprintMul : 1f) * (p.ProductInHand ? _t.ProductInHandMul : 1f);
        if (seen && p.GunInHand) rise += _t.SuspGun;
        s.Suspicion = rise > 0f
          ? System.Math.Min(_t.SuspMax, s.Suspicion + rise * dt)
          : System.Math.Max(0f, s.Suspicion - _t.SuspDecay * dt);

        if (s.Suspicion >= _t.SuspMax && !s.AnySearching)
        {
          // Today: the nearest patrolling cop anywhere in town comes over (BUGS H8, fixed by M1-08).
          CopRecord best = null; float bd = float.MaxValue;
          foreach (var c in s.Cops)
            if (c.Mode == CopMode.Patrol) { float d = V3.Distance(c.Pos, p.Pos); if (d < bd) { bd = d; best = c; } }
          if (best != null)
          {
            best.Mode = CopMode.Search;
            Push(events, SimEvent.Note(_player, PoliceText.Stop));
            Push(events, SimEvent.Sound(PoliceText.CueBad, p.Pos.XZ));
          }
        }

        CopRecord searcher = null;
        foreach (var c in s.Cops) if (c.Mode == CopMode.Search) searcher = c; // last one, as today
        if (searcher != null)
        {
          float d = V3.Distance(searcher.Pos, p.Pos);
          if (d < _t.StopReach) { s.StopCopId = searcher.Id; s.StopT = _t.StopSecs; }
          else if (!searcher.Sees && d > _t.SearchLoseDist)
          {
            searcher.Lost += dt;
            if (searcher.Lost > _t.LoseSecs)
            {
              searcher.Mode = CopMode.Patrol; searcher.Lost = 0f;
              s.Suspicion = _t.SuspAfterSlip;
              Push(events, SimEvent.Note(_player, PoliceText.Slipped));
            }
          }
          else searcher.Lost = 0f;
        }
      }

      if (s.Wanted)
      {
        s.BackupT -= dt;
        int hostiles = 0, alive = 0;
        foreach (var c in s.Cops) { if (c.Mode == CopMode.Hostile) hostiles++; if (c.Mode != CopMode.Down) alive++; }
        if (hostiles < _t.BackupBelowHostiles && s.BackupT <= 0f && alive < _t.CopMax)
        {
          r.SpawnBackup = true;
          s.BackupT = _t.BackupSecs;
          Push(events, new SimEvent(SimEventKind.Dispatch, _player, value: 1, pos: p.Pos.XZ));
          if (hostiles == 0) Push(events, SimEvent.Note(_player, PoliceText.BackupClosing));
        }
      }
      return r;
    }

    /// <summary>A deal happened (packs handed to Dex, an order dropped). If any cop that is not down and
    /// not on a raid sees the player, suspicion jumps by SuspDeal (capped at SuspMax), as today, wanted or
    /// not. Returns whether it was seen (the Runtime shows "A cop saw that deal!" for the order drop).</summary>
    public bool ReportDeal(PoliceState s)
    {
      bool seen = false;
      foreach (var c in s.Cops) if (c.Active && c.Sees) { seen = true; break; }
      if (seen) s.Suspicion = System.Math.Min(_t.SuspMax, s.Suspicion + _t.SuspDeal);
      return seen;
    }

    /// <summary>A deal happened. Legacy: as <see cref="ReportDeal(PoliceState)"/>. M1: every seeing cop's meter
    /// gains 70 x max(0.4, distF) x (1 + K), and star 1 if one saw it close (distF &gt;= 0.6).</summary>
    public bool ReportDeal(PoliceState s, in PolicePlayerInput p, EventQueue events)
    {
      if (LegacyRules) return ReportDeal(s);
      Awareness.UpdateSight(s, p);
      bool seen = Awareness.DealSeen(s, p, out bool close);
      if (close) Wanted.RaiseFloor(s, StarTrigger.DealSeenClose, p, events);
      return seen;
    }

    /// <summary>M1: a gunshot / fight / sprint sound at <paramref name="at"/> (walls per cop, parallel to s.Cops).
    /// Cops in range investigate; never a star. Legacy: no-op (returns 0).</summary>
    public int ReportSound(PoliceState s, SoundKind kind, V3 at, IReadOnlyList<int> wallsByCop) =>
      LegacyRules ? 0 : Awareness.Hear(s, kind, at, wallsByCop, Rng);

    /// <summary>M1: a caller's call completed at <paramref name="spot"/>: the nearest free cop investigates and
    /// gains callerInvestigateGain. Returns the cop id, or -1 (always -1 in legacy).</summary>
    public int CallerInvestigate(PoliceState s, V3 spot, EventQueue events) =>
      LegacyRules ? -1 : Awareness.CallerInvestigate(s, spot, events);

    /// <summary>A crime that made the player instantly wanted in today's game (gunshot, hitting or
    /// punching a cop). Now it only does so if a cop witnesses it: a cop that <see cref="CopRecord.Sees"/>
    /// the player, or the victim cop with a <see cref="CopRecord.ClearLine"/> to the player.
    /// Call before <see cref="CopDowned"/>. Returns true if the player is wanted after the call.
    /// Unwitnessed crimes do nothing here (M1-08 turns them into an investigation).</summary>
    public bool ReportCrime(PoliceState s, CrimeKind kind, in PolicePlayerInput p, EventQueue events, int victimCopId = -1)
    {
      if (!LegacyRules)
      {
        Awareness.UpdateSight(s, p);
        Wanted.ReportCrime(s, kind, p, events, victimCopId);
        return s.StarLevel > 0;
      }
      if (!Witnessed(s, victimCopId)) return s.Wanted;
      GoHostile(s, p, events);
      return true;
    }

    /// <summary>True if some cop has line of sight on the player for a crime (see <see cref="ReportCrime"/>).</summary>
    public static bool Witnessed(PoliceState s, int victimCopId = -1)
    {
      foreach (var c in s.Cops)
      {
        if (c.Id == victimCopId && c.Mode != CopMode.Down && c.ClearLine) return true;
        // Raid cops count as witnesses (BUGS C1: the raid squad must not ignore being shot at).
        if (c.Mode != CopMode.Down && c.Sees) return true;
      }
      return false;
    }

    /// <summary>A cop was knocked out: it stops counting and backup comes sooner.</summary>
    public void CopDowned(PoliceState s, int copId, EventQueue events)
    {
      var c = s.Cop(copId);
      if (c == null || c.Mode == CopMode.Down) return;
      c.Mode = CopMode.Down;
      if (s.StopCopId == copId) s.StopCopId = -1;
      s.BackupT = System.Math.Min(s.BackupT, _t.BackupAfterDown);
      Push(events, SimEvent.Note(_player, PoliceText.OfficerDown));
    }

    /// <summary>Ends a stop-and-search (call when <see cref="PoliceTickResult.StopDue"/>). Loose cans are
    /// always found; each pack with specials is found with chance specials/PackSize * SearchSkill (every
    /// such pack rolls, in order, as today). Suspicion drops to 0 either way.</summary>
    public StopOutcome ResolveStop(PoliceState s, IRandom rng, int looseCans, IReadOnlyList<int> packSpecials, V3 playerPos, EventQueue events)
    {
      if (!LegacyRules) return Search.Resolve(s, rng, looseCans, packSpecials, playerPos, events);
      var o = new StopOutcome { CopId = s.StopCopId };
      var cop = s.Cop(s.StopCopId);
      s.StopCopId = -1; s.StopT = 0f;
      bool found = looseCans > 0;
      if (packSpecials != null)
        for (int i = 0; i < packSpecials.Count; i++)
        {
          int sp = packSpecials[i];
          if (sp > 0 && rng.Next01() < sp / (float)_t.PackSize * _t.SearchSkill) found = true;
        }
      if (cop != null && cop.Mode != CopMode.Down) { cop.Mode = CopMode.Patrol; cop.Lost = 0f; }
      s.Suspicion = 0f;
      o.Found = found;
      if (found) Push(events, SimEvent.Sound(PoliceText.CueBad, playerPos.XZ));
      else
      {
        Push(events, SimEvent.Note(_player, PoliceText.SearchClean));
        Push(events, SimEvent.Sound(PoliceText.CueWin, playerPos.XZ));
      }
      return o;
    }

    /// <summary>Blackout / caught: no heat, no stop, chasing cops go back to patrol.</summary>
    public void Clear(PoliceState s, EventQueue events)
    {
      bool was = s.Wanted || s.StarLevel > 0;
      s.Wanted = false; s.StarLevel = 0; s.Suspicion = 0f; s.StopCopId = -1; s.StopT = 0f; s.LostT = 0f;
      StandDown(s);
      foreach (var c in s.Cops) { c.Awareness = 0f; c.HeardT = -1f; }
      s.Searching = false; s.HideE = 0f; s.EscapeUnseenT = 0f; s.ResightT = 0f; s.PeakStars = 0;
      if (was) Push(events, SimEvent.StarsChanged(_player, 0));
    }

    /// <summary>New day: everything back to zero and the cop list emptied (the Runtime respawns patrols).</summary>
    public void NewDay(PoliceState s)
    {
      s.Wanted = false; s.StarLevel = 0; s.Suspicion = 0f; s.StopCopId = -1; s.StopT = 0f; s.LostT = 0f; s.BackupT = 0f;
      s.Searching = false; s.HideE = 0f; s.EscapeUnseenT = 0f; s.ResightT = 0f; s.PeakStars = 0;
      s.Cops.Clear();
    }

    void GoHostile(PoliceState s, in PolicePlayerInput p, EventQueue events)
    {
      if (!s.Wanted)
      {
        Push(events, SimEvent.Note(_player, PoliceText.Wanted));
        Push(events, SimEvent.Sound(PoliceText.CueBad, p.Pos.XZ));
        Push(events, SimEvent.StarsChanged(_player, _t.WantedStars));
      }
      s.Wanted = true; s.LostT = 0f; s.StopCopId = -1; s.StopT = 0f; s.Suspicion = _t.SuspMax;
      foreach (var c in s.Cops)
        if (c.Mode != CopMode.Down && V3.Distance(c.Pos, p.Pos) < _t.HostileRadius) c.Mode = CopMode.Hostile;
    }

    static void StandDown(PoliceState s)
    {
      foreach (var c in s.Cops)
        if (c.Mode == CopMode.Hostile || c.Mode == CopMode.Search) { c.Mode = CopMode.Patrol; c.Lost = 0f; }
    }

    static void Push(EventQueue q, SimEvent e) { if (q != null) q.Push(e); }
  }
}
