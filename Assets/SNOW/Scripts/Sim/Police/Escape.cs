// Snow.Sim police (M1-09): escape (GAME_PLAN 9.3, D20; tuned by EscapeLab M1-14).
// While wanted: the LKP follows the player while any cop sees him and through the 0.5 s grace after (so
// the ghost isn't left at the corner). Then Searching: stars grey, LKP fixed, cops work the LKP and sweep
// within 15 + 10W m. Hide progress E += dt x clamp(product of modifiers, 0.25, 3); E >= T(W) drops one
// star, E = 0, radius shrinks. Re-sighted (seen 0.5 s, or at once within 8 m): E halves, stars stay,
// chase resumes. Stars reaching 0 set Known (Known.OnStarsCleared). M1 rules only; Sim cannot raycast,
// so Sees comes from Awareness.UpdateSight and alley / door-hide / still are Runtime inputs.
namespace Snow.Sim.Police
{
  /// <summary>Escape rules over a <see cref="PoliceState"/>.</summary>
  public sealed class Escape
  {
    readonly PerceptionTuning _t;
    readonly WantedSystem _wanted;
    readonly Known _known;
    readonly int _player;

    public Escape(PerceptionTuning tuning, WantedSystem wanted, Known known, int playerIndex = 0)
    {
      _t = tuning ?? new PerceptionTuning();
      _wanted = wanted ?? new WantedSystem(_t, playerIndex);
      _known = known ?? new Known(_t, playerIndex);
      _player = playerIndex;
    }

    /// <summary>The clamped modifier product for this frame (1 when nothing applies).</summary>
    public float Multiplier(PoliceState s, in PolicePlayerInput p)
    {
      float m = 1f;
      if (Awareness.Dist(p.Pos, s.Lkp) > _t.SearchRadius(s.StarLevel)) m *= _t.MulBeyondRadius;
      if (p.InAlley) m *= _t.MulAlley;
      if (p.DoorHideUnseen) m *= _t.MulDoorHide;
      if (p.Crouched && p.Still) m *= _t.MulCrouchStill;
      if (p.Sprinting) m *= _t.MulSprinting;
      foreach (var c in s.Cops)
        if (c.Mode != CopMode.Down && c.Mode != CopMode.Raid && !c.Sees && Awareness.Dist(c.Pos, p.Pos) <= _t.UnseeingCopNearM)
        {
          m *= _t.MulUnseeingCopNear;
          break;
        }
      return m < _t.EscapeMulMin ? _t.EscapeMulMin : m > _t.EscapeMulMax ? _t.EscapeMulMax : m;
    }

    /// <summary>One frame; call after Awareness.UpdateSight (and after any star rise this frame).</summary>
    public void Tick(PoliceState s, float dt, in PolicePlayerInput p, EventQueue events)
    {
      if (s.StarLevel <= 0)
      {
        s.Searching = false; s.HideE = 0f; s.EscapeUnseenT = 0f; s.ResightT = 0f; s.PeakStars = 0; s.OutfitEscapeUsed = false;
        return;
      }
      if (!(dt > 0f)) return;
      if (s.StarLevel > s.PeakStars) s.PeakStars = s.StarLevel;

      bool seen = false, close = false;
      foreach (var c in s.Cops)
      {
        if (c.Mode == CopMode.Down || !c.Sees) continue;
        seen = true;
        if (Awareness.Dist(c.Pos, p.Pos) <= _t.ResightInstantWithinM) close = true;
      }

      if (!s.Searching)
      {
        // Chase: the LKP follows the player while seen and through the grace.
        s.Lkp = p.Pos;
        if (seen) { s.EscapeUnseenT = 0f; return; }
        s.EscapeUnseenT += dt;
        if (s.EscapeUnseenT < _t.LostSightSec) return;
        s.Searching = true; s.ResightT = 0f;
        events?.Push(new SimEvent(SimEventKind.SearchArea, _player, value: (int)_t.SearchRadius(s.StarLevel), pos: s.Lkp.XZ));
        events?.Push(SimEvent.Note(_player, PoliceText.LostSight));
        events?.Push(new SimEvent(SimEventKind.Sound, _player, cue: PoliceText.CueHideEnter));
        return;
      }

      if (seen)
      {
        s.ResightT += dt;
        if (close || s.ResightT >= _t.ResightSeenSec)
        {
          s.HideE *= _t.ResightProgressMul;
          s.Searching = false; s.EscapeUnseenT = 0f; s.ResightT = 0f; s.Lkp = p.Pos;
          events?.Push(SimEvent.Note(_player, PoliceText.Resighted));
          events?.Push(SimEvent.Sound(PoliceText.CueBad, p.Pos.XZ));
          events?.Push(new SimEvent(SimEventKind.Sound, _player, cue: PoliceText.CueHideBroken));
        }
        return; // no progress while a cop has eyes on you
      }
      s.ResightT = 0f;

      float was = s.HideE;
      s.HideE += dt * Multiplier(s, p);
      float target = _t.HideSecFor(s.StarLevel);
      if (target > 0f && events != null)
      {
        // the ring's quarter ticks (M1-19 cuts): one cue per quarter crossed this frame, Value = quarters filled
        int q0 = (int)(4f * was / target), q1 = (int)(4f * s.HideE / target);
        if (q1 > 4) q1 = 4;
        for (int q = q0 + 1; q <= q1; q++) events.Push(new SimEvent(SimEventKind.Sound, _player, cue: PoliceText.CueHideTick, value: q));
      }
      if (target > 0f && s.HideE < target) return;

      s.HideE = 0f;
      int peak = s.PeakStars;
      _wanted.DropStar(s, events);
      if (s.StarLevel > 0)
      {
        events?.Push(new SimEvent(SimEventKind.SearchArea, _player, value: (int)_t.SearchRadius(s.StarLevel), pos: s.Lkp.XZ));
        return;
      }
      s.Searching = false; s.EscapeUnseenT = 0f; s.PeakStars = 0;
      _known.OnStarsCleared(s, peak);
      events?.Push(SimEvent.Note(_player, PoliceText.Lost));
      events?.Push(SimEvent.Sound(PoliceText.CueWin, p.Pos.XZ));
    }

    /// <summary>Outfit changed unseen while Searching: one-off E += 0.4 T(W), once per wanted episode (M1-09 F1;
    /// may drop a star next tick). Also applies the Known outfit cut. Returns whether hide progress was added.</summary>
    public bool OutfitChanged(PoliceState s, bool seen)
    {
      _known.OutfitChanged(s, seen);
      if (seen || s.StarLevel <= 0 || !s.Searching || s.OutfitEscapeUsed) return false;
      s.HideE += _t.OutfitAddFracOfT * _t.HideSecFor(s.StarLevel);
      s.OutfitEscapeUsed = true;
      return true;
    }
  }
}
