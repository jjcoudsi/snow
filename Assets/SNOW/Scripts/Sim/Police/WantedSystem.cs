// Snow.Sim police (M1-08): M1 stars (GAME_PLAN 9.2). Stars only rise to a floor, W = max(W, floor),
// capped at stars.capM1 (3); floors marked disabled (M2 rows) never apply. Every gain needs a witness:
// a cop whose M1 sight (Awareness.UpdateSight, LOS required) sees the player, or the victim cop with a
// clear line. Unwitnessed crimes give no stars; the Runtime reports their sound (Awareness.Hear).
// Losing stars (escape, LKP, hide progress) is M1-09; DropStar/Clear are the hooks it uses.
namespace Snow.Sim.Police
{
  /// <summary>Star floors and witnesses over a <see cref="PoliceState"/>.</summary>
  public sealed class WantedSystem
  {
    readonly PerceptionTuning _t;
    readonly int _player;

    public WantedSystem(PerceptionTuning tuning, int playerIndex = 0)
    {
      _t = tuning ?? new PerceptionTuning();
      _player = playerIndex;
    }

    /// <summary>The floor each crime raises stars to.</summary>
    public static StarTrigger TriggerFor(CrimeKind kind)
    {
      switch (kind)
      {
        case CrimeKind.Gunshot: return StarTrigger.ShotCopInSight;
        case CrimeKind.HitCop: return StarTrigger.CopHit;
        case CrimeKind.PunchCop: return StarTrigger.PunchAnyone;
        case CrimeKind.PunchCivilian: return StarTrigger.PunchAnyone;
        case CrimeKind.HitCivilian: return StarTrigger.HitNonCopSeen;
        case CrimeKind.AimAtCop: return StarTrigger.PistolAimedAtCop;
        case CrimeKind.BulletNearCop: return StarTrigger.BulletNearCop;
        case CrimeKind.ResistArrest: return StarTrigger.ResistArrest;
        default: return StarTrigger.ResistSearch;
      }
    }

    /// <summary>The star level a trigger raises to in M1 (0 if the row is disabled).</summary>
    public int FloorFor(StarTrigger trigger)
    {
      StarFloor f = _t.FloorOf(trigger);
      if (f == null || !f.Enabled || f.Floor <= 0) return 0;
      return f.Floor < _t.StarsCap ? f.Floor : _t.StarsCap;
    }

    /// <summary>Some cop that is not down sees the player (M1 sight), or the victim cop has a clear line.
    /// Raid cops count (BUGS C1). Needs <see cref="CopRecord.Sees"/> written by Awareness.UpdateSight.</summary>
    public static bool Witnessed(PoliceState s, int victimCopId = -1)
    {
      foreach (var c in s.Cops)
      {
        if (c.Mode == CopMode.Down) continue;
        if (c.Sees) return true;
        if (c.Id == victimCopId && c.ClearLine) return true;
      }
      return false;
    }

    /// <summary>A crime happened. Witnessed: raise to its floor, return true. Unwitnessed: nothing (false).</summary>
    public bool ReportCrime(PoliceState s, CrimeKind kind, in PolicePlayerInput p, EventQueue events, int victimCopId = -1)
    {
      if (!Witnessed(s, victimCopId)) return false;
      RaiseFloor(s, TriggerFor(kind), p, events);
      return true;
    }

    /// <summary>Pistol raised at a cop in the line of fire (inside the aim cone, clear line, within sight range R)
    /// while any cop sees the player: star 3 floor (M1-08 F1).</summary>
    public bool CheckAim(PoliceState s, in PolicePlayerInput p, EventQueue events)
    {
      if (!p.GunInHand || !p.Aiming) return false;
      float k = s.Known < 0f ? 0f : s.Known > 1f ? 1f : s.Known;
      float maxM = _t.SightRangeM * (1f + _t.KnownRangeMul * k);
      bool seen = false, aimed = false;
      foreach (var c in s.Cops)
      {
        if (c.Mode == CopMode.Down) continue;
        if (c.Sees) seen = true;
        if (c.ClearLine && Awareness.Dist(c.Pos, p.Pos) <= maxM
            && Awareness.InCone(p.AimDir, c.Pos.XZ - p.Pos.XZ, _t.AimConeDeg)) aimed = true;
      }
      if (!seen || !aimed) return false;
      RaiseFloor(s, StarTrigger.PistolAimedAtCop, p, events);
      return true;
    }

    /// <summary>W = max(W, min(floor, cap)). Call only for a witnessed trigger. On a rise: any stop ends,
    /// the searching cop and every seeing cop turn hostile, and a chip + sound + dispatch are emitted.
    /// Returns the star level after the call.</summary>
    public int RaiseFloor(PoliceState s, StarTrigger trigger, in PolicePlayerInput p, EventQueue events)
    {
      int floor = FloorFor(trigger);
      if (floor <= s.StarLevel) return s.StarLevel;
      s.StarLevel = floor;
      s.Wanted = true;
      s.LostT = 0f;
      s.StopCopId = -1; s.StopT = 0f;
      foreach (var c in s.Cops)
        if (c.Mode != CopMode.Down && (c.Sees || c.Mode == CopMode.Search))
        {
          c.Mode = CopMode.Hostile; c.Lost = 0f; c.HeardT = -1f;
        }
      if (events != null)
      {
        StarFloor f = _t.FloorOf(trigger);
        if (f != null && f.ChipKey != null) events.Push(SimEvent.Note(_player, f.ChipKey));
        events.Push(SimEvent.Sound(PoliceText.CueBad, p.Pos.XZ));
        events.Push(SimEvent.StarsChanged(_player, s.StarLevel));
        events.Push(new SimEvent(SimEventKind.Dispatch, _player, value: _t.RespondersFor(s.StarLevel), pos: p.Pos.XZ));
      }
      return s.StarLevel;
    }

    /// <summary>One star lost (M1-09 calls this when hide progress completes).</summary>
    public void DropStar(PoliceState s, EventQueue events)
    {
      if (s.StarLevel <= 0) return;
      s.StarLevel--;
      if (s.StarLevel == 0) Clear(s, events);
      else if (events != null) events.Push(SimEvent.StarsChanged(_player, s.StarLevel));
    }

    /// <summary>Stars to 0; chasing and searching cops go back to patrol.</summary>
    public void Clear(PoliceState s, EventQueue events)
    {
      bool was = s.StarLevel > 0 || s.Wanted;
      s.StarLevel = 0; s.Wanted = false; s.LostT = 0f;
      foreach (var c in s.Cops)
        if (c.Mode == CopMode.Hostile || c.Mode == CopMode.Search) { c.Mode = CopMode.Patrol; c.Lost = 0f; }
      if (was && events != null) events.Push(SimEvent.StarsChanged(_player, 0));
    }
  }
}
