// Snow.Sim police (W2-07 entry points, M1-08 rules): the M1 perception rules (Awareness, WantedSystem,
// Search, Escape, Known; GAME_PLAN 9.1-9.2) behind one set of entry points. The legacy suspicion / wanted
// rules (W2-07 port) are gone (M1 legacy removal).
//
// Runtime call order each tick: write Pos, Facing, ClearLine and WallsToPlayer per cop (Sees is an output),
// fill PolicePlayerInput; report crimes as they happen (ReportCrime, then CopDowned for a KO'd cop), sounds
// (ReportSound) and completed calls (CallerInvestigate); then Tick, and if StopDue, ResolveStop.
using System.Collections.Generic;

namespace Snow.Sim.Police
{
  /// <summary>Stateless rules over a <see cref="PoliceState"/>; all numbers come from <see cref="PoliceTuning"/>.</summary>
  public sealed class PoliceRules
  {
    readonly PoliceTuning _t;
    readonly int _player;

    /// <summary>The police RNG stream (SimRandom.Police): hearing reaction delays in M1 mode.</summary>
    public IRandom Rng;

    public PoliceRules(PoliceTuning tuning, int playerIndex = 0) : this(tuning, null, null, playerIndex) { }

    /// <summary>Rules with explicit M1 tuning.</summary>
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
      new PoliceRules(new PoliceTuning(), PerceptionTuning.FromDefs(defs), policeRng, playerIndex);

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
      => TickM1(s, dt, p, events);

    /// <summary>A deal happened: every seeing cop's meter
    /// gains 70 x max(0.4, distF) x (1 + K), and star 1 if one saw it close (distF &gt;= 0.6).</summary>
    public bool ReportDeal(PoliceState s, in PolicePlayerInput p, EventQueue events)
    {
      Awareness.UpdateSight(s, p);
      bool seen = Awareness.DealSeen(s, p, out bool close);
      if (close) Wanted.RaiseFloor(s, StarTrigger.DealSeenClose, p, events);
      return seen;
    }

    /// <summary>M1: a gunshot / fight / sprint sound at <paramref name="at"/> (walls per cop, parallel to s.Cops).
    /// Cops in range investigate; never a star.</summary>
    public int ReportSound(PoliceState s, SoundKind kind, V3 at, IReadOnlyList<int> wallsByCop) =>
      Awareness.Hear(s, kind, at, wallsByCop, Rng);

    /// <summary>M1: a caller's call completed at <paramref name="spot"/>: the nearest free cop investigates and
    /// gains callerInvestigateGain. Returns the cop id, or -1.</summary>
    public int CallerInvestigate(PoliceState s, V3 spot, EventQueue events) =>
      Awareness.CallerInvestigate(s, spot, events);

    /// <summary>A crime that made the player instantly wanted in today's game (gunshot, hitting or
    /// punching a cop). Now it only does so if a cop witnesses it: a cop that <see cref="CopRecord.Sees"/>
    /// the player, or the victim cop with a <see cref="CopRecord.ClearLine"/> to the player.
    /// Call before <see cref="CopDowned"/>. Returns true if the player is wanted after the call.
    /// Unwitnessed crimes do nothing here (M1-08 turns them into an investigation).</summary>
    public bool ReportCrime(PoliceState s, CrimeKind kind, in PolicePlayerInput p, EventQueue events, int victimCopId = -1)
    {
      Awareness.UpdateSight(s, p);
      Wanted.ReportCrime(s, kind, p, events, victimCopId);
      return s.StarLevel > 0;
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
      => Search.Resolve(s, rng, looseCans, packSpecials, playerPos, events);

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

    static void StandDown(PoliceState s)
    {
      foreach (var c in s.Cops)
        if (c.Mode == CopMode.Hostile || c.Mode == CopMode.Search) { c.Mode = CopMode.Patrol; c.Lost = 0f; }
    }

    static void Push(EventQueue q, SimEvent e) { if (q != null) q.Push(e); }
  }
}
