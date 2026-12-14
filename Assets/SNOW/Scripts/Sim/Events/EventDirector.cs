// Snow.Sim events (M1-22): the street event director (GAME_PLAN 11.1, "something every 2 minutes").
// Pure logic: it reads a StreetContext snapshot, keeps EventsState, rolls on the "events" stream and
// pushes SimEvents (string ids only). The Runtime turns a fired event into people, props and sounds.
using System;

namespace Snow.Sim.Events
{
  /// <summary>What the Runtime knows about the player's surroundings this tick (built each tick).</summary>
  public struct StreetContext
  {
    /// <summary>Real play seconds (the same clock as GameState.PlaySeconds).</summary>
    public double PlaySec;
    /// <summary>In-game day, 1-based.</summary>
    public int Day;
    public int Stars;
    /// <summary>Opening scene, conversation, packing or a menu: no director events start.</summary>
    public bool Blocked;
    /// <summary>Inside a building: no tense events start.</summary>
    public bool Indoors;
    /// <summary>A pack is in the player's hand.</summary>
    public bool HoldingPack;
    /// <summary>Product carried on the player (packs or loose cans).</summary>
    public bool Carrying;
    /// <summary>Patrol cops not busy with a chase, search or stop.</summary>
    public int FreeCops;
    /// <summary>A patrol cop is near a food spot (diner, food stand).</summary>
    public bool PatrolNearFood;
    /// <summary>Metres to the nearest Snowcap machine; 0 or less = unknown / none near.</summary>
    public double MachineDistM;
    /// <summary>Metres to the beach; 0 or less = unknown / far.</summary>
    public double BeachDistM;
  }

  /// <summary>How a live event ended.</summary>
  public enum EventEnd { Expired, Resolved, Interrupted }

  public sealed class EventDirector
  {
    /// <summary>Sound cue prefix: "event.start.&lt;id&gt;" / "event.end.&lt;id&gt;" (sound-designer maps them).</summary>
    public const string CueStart = "event.start.";
    public const string CueEnd = "event.end.";
    const double Eps = 1e-6;

    readonly EventCatalog _cat;
    readonly int _player;

    public EventDirector(EventCatalog catalog, int playerIndex = 0)
    {
      _cat = catalog ?? new EventCatalog();
      _player = playerIndex;
    }

    public EventCatalog Catalog => _cat;
    public DirectorTuning Tuning => _cat.Director;

    /// <summary>The live event's definition, or null.</summary>
    public StreetEventDef Live(EventsState s) => s != null && s.HasLive ? _cat.Find(s.LiveId) : null;

    // ---- beats ------------------------------------------------------------------------------------

    /// <summary>An organic beat happened (a sale, cop contact, a story text...): resets the quiet clock.</summary>
    public void NoteBeat(EventsState s, double playSec)
    {
      if (s == null) return;
      if (!s.Started) { s.Started = true; s.NextRollAt = 0; }
      if (playSec > s.LastBeatAt) s.LastBeatAt = playSec;
    }

    /// <summary>True for sim events that count as organic beats (texts, orders, stars, dispatch, caught, story beats).</summary>
    public static bool IsOrganicBeat(in SimEvent e)
    {
      switch (e.Kind)
      {
        case SimEventKind.Text:
        case SimEventKind.OrderAdded:
        case SimEventKind.OrderClosed:
        case SimEventKind.StarsChanged:
        case SimEventKind.Dispatch:
        case SimEventKind.CaughtOutcome:
        case SimEventKind.BeatFired:
          return true;
        default:
          return false;
      }
    }

    /// <summary>Feed every drained sim event here; organic ones reset the quiet clock.</summary>
    public void Observe(EventsState s, in SimEvent e, double playSec)
    {
      if (IsOrganicBeat(e)) NoteBeat(s, playSec);
    }

    /// <summary>A chase ended (stars back to 0): silence, then light events only. Counts as a beat.</summary>
    public void OnChaseEnded(EventsState s, double playSec)
    {
      if (s == null) return;
      NoteBeat(s, playSec);
      s.QuietUntil = playSec + Tuning.PostChaseSilentSec;
      s.LightOnlyUntil = s.QuietUntil + Tuning.PostChaseLightOnlySec;
    }

    // ---- tick -------------------------------------------------------------------------------------

    /// <summary>
    /// One sim tick. Returns the id of an event that fired this tick, or null. Draws from
    /// <paramref name="rng"/> (the "events" stream) only on roll ticks, so the sequence depends only on
    /// the seed and the inputs.
    /// </summary>
    public string Tick(EventsState s, in StreetContext ctx, Pcg32 rng, EventQueue events)
    {
      if (s == null) return null;
      double now = ctx.PlaySec;
      if (!s.Started) { s.Started = true; s.LastBeatAt = now; s.NextRollAt = 0; }

      if (!ctx.Blocked && !string.IsNullOrEmpty(s.PendingEndId)) FlushPendingEnd(s, now, events);

      if (s.HasLive)
      {
        TickLive(s, ctx, rng, events);
        return null;
      }

      DirectorTuning t = Tuning;
      if (t.MaxLive <= 0 || now < t.NoEventsBeforeSec || now < s.QuietUntil || ctx.Blocked) return null;
      double quiet = now - s.LastBeatAt;
      if (quiet + Eps < t.RollAfterQuietSec) return null;

      bool force = quiet + Eps >= t.ForceAfterQuietSec;
      if (!force && now + Eps < s.NextRollAt) return null;
      if (force && s.LastReason == ReasonStarved && now + Eps < s.NextRollAt) return null;
      s.NextRollAt = now + t.RollEverySec;

      if (!force)
      {
        if (!rng.Chance(t.RollChance)) return null;
        int pick = PickRolled(s, ctx, rng);
        if (pick < 0) { s.LastReason = ReasonRollEmpty; return null; }
        return Fire(s, _cat.Events[pick], ctx, rng, events, false);
      }

      int best = PickBest(s, ctx, relaxed: false);
      bool relaxed = false;
      if (best < 0 && t.ForceRelaxesNoRepeat) { best = PickBest(s, ctx, relaxed: true); relaxed = best >= 0; }
      if (best < 0) { s.Starved++; s.LastReason = ReasonStarved; return null; }
      string id = Fire(s, _cat.Events[best], ctx, rng, events, true);
      if (relaxed) s.LastReason = ReasonForcedRepeat;
      return id;
    }

    public const string ReasonRolled = "quiet roll";  // loc-ok: dev diagnostic (EventsState.LastReason), never shown
    public const string ReasonForced = "quiet limit";  // loc-ok: dev diagnostic (EventsState.LastReason), never shown
    /// <summary>Forced pick that only passed its own cooldown (no-repeat window relaxed).</summary>
    public const string ReasonForcedRepeat = "quiet limit, repeat allowed";  // loc-ok: dev diagnostic (EventsState.LastReason), never shown
    public const string ReasonStarved = "quiet limit, nothing eligible";  // loc-ok: dev diagnostic (EventsState.LastReason), never shown
    public const string ReasonRollEmpty = "roll hit, nothing eligible";  // loc-ok: dev diagnostic (EventsState.LastReason), never shown

    void TickLive(EventsState s, in StreetContext ctx, Pcg32 rng, EventQueue events)
    {
      StreetEventDef def = _cat.Find(s.LiveId);
      double now = ctx.PlaySec;
      if (def == null) { ClearLive(s, now); return; }
      // Blocked (menu, bench, sleep, caught): the end line is queued until the player is free, and the
      // bark waits too (dropped if the event ends first).
      bool blocked = ctx.Blocked;
      if (def.NeedMaxStars >= 0 && ctx.Stars > def.NeedMaxStars) { EndOrDrop(s, EventEnd.Interrupted, now, events, blocked); return; }
      if (now + Eps >= s.LiveEndsAt) { EndOrDrop(s, EventEnd.Expired, now, events, blocked); return; }
      if (!blocked && !s.LiveBarked && def.BarkKeys.Length > 0 && now + Eps >= s.LiveStartedAt + def.DurationSec * 0.5)
      {
        s.LiveBarked = true;
        string bark = def.BarkKeys[def.BarkKeys.Length == 1 ? 0 : rng.NextInt(def.BarkKeys.Length)];
        events?.Push(SimEvent.Note(_player, bark));
        NoteBeat(s, now);
      }
    }

    // ---- picking ----------------------------------------------------------------------------------

    /// <summary>Can this event start now? Relaxed ignores the global no-repeat window (per-event cooldown still applies).</summary>
    public bool Eligible(EventsState s, StreetEventDef e, in StreetContext ctx, bool relaxed = false)
    {
      DirectorTuning t = Tuning;
      double now = ctx.PlaySec;
      if (e == null || !e.Enabled || e.Milestone > t.Milestone) return false;
      if (e.Has(EventCategory.Tense) && (now < t.NoTenseBeforeSec || ctx.Indoors)) return false;
      if (now < s.LightOnlyUntil && (e.Categories & t.LightCategories) == 0) return false;

      double last = s.LastFiredAt(e.Id);
      if (last >= 0)
      {
        if (now - last + Eps < e.CooldownSec) return false;
        if (!relaxed && now - last + Eps < t.NoRepeatSec) return false;
      }
      if (e.NeedNoEventForSec > 0 && s.LastEventAt >= 0 && now - s.LastEventAt + Eps < e.NeedNoEventForSec) return false;

      if (e.NeedMaxStars >= 0 && ctx.Stars > e.NeedMaxStars) return false;
      if (e.NeedMinDay > 0 && ctx.Day < e.NeedMinDay) return false;
      if (e.NeedFreeCops > 0 && ctx.FreeCops < e.NeedFreeCops) return false;
      if (e.NeedHoldingPack && !ctx.HoldingPack) return false;
      if (e.NeedPatrolNear == "food" && !ctx.PatrolNearFood) return false;
      if (e.NeedNearMachineM > 0 && (ctx.MachineDistM <= 0 || ctx.MachineDistM > e.NeedNearMachineM)) return false;
      if (e.NeedNearBeachM > 0 && (ctx.BeachDistM <= 0 || ctx.BeachDistM > e.NeedNearBeachM)) return false;
      return true;
    }

    // Reused weight buffer (no per-roll allocation once sized).
    float[] _weights = Array.Empty<float>();

    int PickRolled(EventsState s, in StreetContext ctx, Pcg32 rng)
    {
      int n = _cat.Events.Count;
      if (_weights.Length != n) _weights = new float[n];
      for (int i = 0; i < n; i++)
      {
        StreetEventDef e = _cat.Events[i];
        _weights[i] = Eligible(s, e, ctx) ? (float)e.Weight : 0f;
      }
      return rng.PickWeighted(_weights); // always draws once
    }

    /// <summary>Highest weight; ties go to the one that fired longest ago (never = oldest), then file order.</summary>
    int PickBest(EventsState s, in StreetContext ctx, bool relaxed)
    {
      int best = -1;
      double bestW = 0, bestLast = 0;
      for (int i = 0; i < _cat.Events.Count; i++)
      {
        StreetEventDef e = _cat.Events[i];
        if (!Eligible(s, e, ctx, relaxed)) continue;
        double last = s.LastFiredAt(e.Id);
        if (best < 0 || e.Weight > bestW + Eps || (Math.Abs(e.Weight - bestW) <= Eps && last < bestLast))
        { best = i; bestW = e.Weight; bestLast = last; }
      }
      return best;
    }

    // ---- fire / end -------------------------------------------------------------------------------

    string Fire(EventsState s, StreetEventDef e, in StreetContext ctx, Pcg32 rng, EventQueue events, bool forced)
    {
      double now = ctx.PlaySec;
      s.LiveId = e.Id;
      s.LiveStartedAt = now;
      s.LiveEndsAt = now + e.DurationSec;
      s.LivePlace = e.Places.Length == 0 ? "" : e.Places[e.Places.Length == 1 ? 0 : rng.NextInt(e.Places.Length)];
      s.LiveBarked = false;
      s.LiveChoiceUsed = false;
      s.LiveForced = forced;
      s.Stamp(e.Id, now);
      s.LastEventAt = now;
      s.Fired++;
      if (forced) s.Forced++;
      s.LastReason = forced ? ReasonForced : ReasonRolled;
      NoteBeat(s, now);

      if (events != null)
      {
        if (!string.IsNullOrEmpty(e.StartKey))
          events.Push(e.StartFrom != null ? SimEvent.TextMsg(_player, e.StartFrom, e.StartKey) : SimEvent.Note(_player, e.StartKey));
        events.Push(new SimEvent(SimEventKind.Sound, _player, cue: CueStart + e.Id));
      }
      return e.Id;
    }

    /// <summary>Ends the live event (expiry, a resolving choice, or a chase). Pushes its end line. Counts as a beat.</summary>
    public void End(EventsState s, EventEnd how, double playSec, EventQueue events, string endKeyOverride = null)
    {
      if (s == null || !s.HasLive) return;
      StreetEventDef def = _cat.Find(s.LiveId);
      if (events != null && def != null)
      {
        string key = endKeyOverride ?? def.EndKey;
        if (!string.IsNullOrEmpty(key)) events.Push(SimEvent.Note(_player, key));
        events.Push(new SimEvent(SimEventKind.Sound, _player, cue: CueEnd + def.Id, value: (int)how));
      }
      s.LastReason = "ended " + s.LiveId + " (" + how + ")"; // loc-ok: dev log only
      ClearLive(s, playSec);
      NoteBeat(s, playSec);
    }

    void EndOrDrop(EventsState s, EventEnd how, double now, EventQueue events, bool blocked)
    {
      if (!blocked) { End(s, how, now, events); return; }
      // Queued: the event ends now; its end line (and the beat) wait until the player is free.
      StreetEventDef def = _cat.Find(s.LiveId);
      s.PendingEndId = s.LiveId;
      s.PendingEndKey = def?.EndKey ?? "";
      s.PendingEndHow = (int)how;
      s.LastReason = "queued end " + s.LiveId + " (" + how + ", blocked)"; // loc-ok: dev log only
      ClearLive(s, now);
    }

    void FlushPendingEnd(EventsState s, double now, EventQueue events)
    {
      if (events != null)
      {
        if (!string.IsNullOrEmpty(s.PendingEndKey)) events.Push(SimEvent.Note(_player, s.PendingEndKey));
        events.Push(new SimEvent(SimEventKind.Sound, _player, cue: CueEnd + s.PendingEndId, value: s.PendingEndHow));
      }
      s.PendingEndId = "";
      s.PendingEndKey = "";
      s.PendingEndHow = 0;
      NoteBeat(s, now);
    }

    static void ClearLive(EventsState s, double now)
    {
      s.LiveId = "";
      s.LivePlace = "";
      s.LiveBarked = false;
      s.LiveChoiceUsed = false;
      s.LiveForced = false;
      s.LastEventAt = now;
    }
  }
}
