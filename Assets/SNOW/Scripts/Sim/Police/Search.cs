// Snow.Sim police (M1-08): stop-and-search (GAME_PLAN 9.1, 5.2). Only the cop whose own meter filled
// stops the player (fixes BUGS H8). At 0 stars: meter full + sees -> that cop calls "Hold it" (Search
// mode) and walks up; within reach the 1.6 s search runs. Walking more than 4 m from where the stop was
// called, or sprinting, while that cop sees you = fleeing -> star 1. Find chance per pack =
// min(0.95, 0.35 + 0.10 s); loose cans are always found. Rolls use the police RNG stream only.
using System.Collections.Generic;

namespace Snow.Sim.Police
{
  /// <summary>Stop-and-search rules over a <see cref="PoliceState"/>.</summary>
  public sealed class Search
  {
    readonly PerceptionTuning _t;
    readonly WantedSystem _wanted;
    readonly int _player;

    public Search(PerceptionTuning tuning, WantedSystem wanted, int playerIndex = 0)
    {
      _t = tuning ?? new PerceptionTuning();
      _wanted = wanted ?? new WantedSystem(_t, playerIndex);
      _player = playerIndex;
    }

    /// <summary>Find chance for one pack with <paramref name="specials"/> special cans (0 for none).</summary>
    public static float FindChance(PerceptionTuning t, int specials)
    {
      if (specials <= 0) return 0f;
      float c = t.FindBase + t.FindPerSpecial * specials;
      return c < t.FindMax ? c : t.FindMax;
    }

    public float FindChance(int specials) => FindChance(_t, specials);

    /// <summary>One frame. Call after Awareness.UpdateSight and Awareness.Tick. Returns true when the search
    /// timer ran out (call <see cref="Resolve"/>).</summary>
    public bool Tick(PoliceState s, float dt, in PolicePlayerInput p, EventQueue events)
    {
      if (!(dt > 0f)) return false;
      s.StopCallT += dt;
      if (s.InStop)
      {
        var cop = s.Cop(s.StopCopId);
        if (cop == null || cop.Mode == CopMode.Down) { s.StopCopId = -1; s.StopT = 0f; return false; }
        if (Fleeing(s, p) && cop.Sees) { Flee(s, p, events); return false; }
        float before = _t.SearchSec - s.StopT;
        s.StopT -= dt;
        Pats(before, _t.SearchSec - s.StopT, p, events);
        return s.StopT <= 0f;
      }
      if (s.StarLevel > 0) return false;

      CopRecord searcher = null;
      foreach (var c in s.Cops) if (c.Mode == CopMode.Search) { searcher = c; break; }

      if (searcher == null)
      {
        // H8: only a cop whose own meter is full, and who sees the player, may stop him.
        float bd = float.MaxValue;
        foreach (var c in s.Cops)
        {
          if (!c.Active || !c.Sees || c.Awareness < _t.MeterMax || c.Mode == CopMode.Hostile) continue;
          float d = Awareness.Dist(c.Pos, p.Pos);
          if (d < bd) { bd = d; searcher = c; }
        }
        if (searcher == null) return false;
        searcher.Mode = CopMode.Search; searcher.Lost = 0f; searcher.HeardT = -1f;
        s.StopAnchor = p.Pos; s.StopCallT = 0f;
        if (events != null)
        {
          events.Push(SimEvent.Note(_player, PoliceText.Stop));
          events.Push(SimEvent.Sound(PoliceText.CueBad, p.Pos.XZ));
        }
        return false;
      }

      if (searcher.Sees)
      {
        searcher.Lost = 0f;
        if (Fleeing(s, p)) { Flee(s, p, events); return false; }
        if (Awareness.Dist(searcher.Pos, p.Pos) < _t.StopReachM)
        {
          s.StopCopId = searcher.Id; s.StopT = _t.SearchSec; s.StopAnchor = p.Pos;
        }
      }
      else
      {
        searcher.Lost += dt;
        if (searcher.Lost > _t.SearcherLoseSec)
        {
          searcher.Mode = CopMode.Patrol; searcher.Lost = 0f;
          if (events != null) events.Push(SimEvent.Note(_player, PoliceText.Slipped));
        }
      }
      return false;
    }

    // pat-down marks as fractions of the search timer (sound-designer spec: 0.3, 0.8, 1.2 s of 1.6 s)
    static readonly float[] PatAt = { 0.1875f, 0.5f, 0.75f };

    /// <summary>One searchPat cue per mark crossed between the two elapsed times (M1-19 cuts).</summary>
    void Pats(float before, float after, in PolicePlayerInput p, EventQueue events)
    {
      if (events == null || !(_t.SearchSec > 0f)) return;
      for (int i = 0; i < PatAt.Length; i++)
      {
        float at = PatAt[i] * _t.SearchSec;
        if (before < at && after >= at) events.Push(new SimEvent(SimEventKind.Sound, _player, cue: PoliceText.CueSearchPat, value: i + 1));
      }
    }

    /// <summary>Walked more than fleeDistanceM from the "Hold it" spot, or sprinting once the reaction grace is over (F2).</summary>
    bool Fleeing(PoliceState s, in PolicePlayerInput p) =>
      (p.Sprinting && s.StopCallT >= _t.FleeGraceSec) || Awareness.Dist(s.StopAnchor, p.Pos) > _t.FleeDistanceM;

    void Flee(PoliceState s, in PolicePlayerInput p, EventQueue events)
    {
      if (events != null) events.Push(SimEvent.Note(_player, PoliceText.Fled));
      _wanted.RaiseFloor(s, StarTrigger.FleeSearch, p, events);
    }

    /// <summary>Ends the search. Loose cans are found (looseAlwaysFound); every pack with specials rolls once,
    /// in order, against <see cref="FindChance(int)"/> on <paramref name="policeRng"/>. The searching cop's meter
    /// empties and he goes back to patrol.</summary>
    public StopOutcome Resolve(PoliceState s, IRandom policeRng, int looseCans, IReadOnlyList<int> packSpecials, V3 playerPos, EventQueue events)
    {
      var o = new StopOutcome { CopId = s.StopCopId };
      var cop = s.Cop(s.StopCopId);
      s.StopCopId = -1; s.StopT = 0f;
      bool found = _t.LooseAlwaysFound && looseCans > 0;
      if (policeRng == null && packSpecials != null)
        for (int i = 0; i < packSpecials.Count; i++)
          if (packSpecials[i] > 0) throw new System.ArgumentNullException(nameof(policeRng), "a search roll needs the police RNG stream");
      if (packSpecials != null)
        for (int i = 0; i < packSpecials.Count; i++)
        {
          int sp = packSpecials[i];
          if (sp > 0 && policeRng.Next01() < FindChance(sp)) found = true;
        }
      if (cop != null && cop.Mode != CopMode.Down) { cop.Mode = CopMode.Patrol; cop.Lost = 0f; cop.Awareness = 0f; }
      s.Suspicion = 0f;
      o.Found = found;
      if (events != null)
      {
        if (found) events.Push(SimEvent.Sound(PoliceText.CueBad, playerPos.XZ));
        else
        {
          events.Push(SimEvent.Note(_player, PoliceText.SearchClean));
          events.Push(SimEvent.Sound(PoliceText.CueWin, playerPos.XZ));
        }
      }
      return o;
    }
  }
}
