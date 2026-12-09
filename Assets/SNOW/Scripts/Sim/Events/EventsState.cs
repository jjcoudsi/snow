// Snow.Sim events (M1-22): saveable street event director state. Plain data, ids only. GameState gets
// one field for it (owned by GameState's owner): public Snow.Sim.Events.EventsState Events = new Snow.Sim.Events.EventsState();
// The director's rolls come from the "events" SimRandom stream, which is saved with the rng block.
using System;
using System.Collections.Generic;

namespace Snow.Sim.Events
{
  /// <summary>When one event last fired (play seconds).</summary>
  [Serializable]
  public struct EventStamp
  {
    public string Id;
    public double At;
  }

  [Serializable]
  public sealed class EventsState
  {
    /// <summary>False until the first tick (that tick starts the beat clock).</summary>
    public bool Started;
    /// <summary>Play second of the last beat (organic or director).</summary>
    public double LastBeatAt;
    /// <summary>Next roll time once the quiet roll window is open.</summary>
    public double NextRollAt;
    /// <summary>No director events before this (post-chase silence).</summary>
    public double QuietUntil;
    /// <summary>Only light events before this (after the silence).</summary>
    public double LightOnlyUntil;
    /// <summary>Last time a director event fired or ended (for needs.noEventForSec). -1 = never.</summary>
    public double LastEventAt = -1;

    /// <summary>The live director event's id; "" when none.</summary>
    public string LiveId = "";
    public double LiveStartedAt;
    public double LiveEndsAt;
    /// <summary>Place string id the live event is at ("" when it has none).</summary>
    public string LivePlace = "";
    public bool LiveBarked;
    /// <summary>One-shot choices already used on the live event (coffee bought, clean nod given).</summary>
    public bool LiveChoiceUsed;
    /// <summary>The live event was forced at the quiet limit (not rolled).</summary>
    public bool LiveForced;

    /// <summary>An event that ended while the player was blocked: its end line is shown once they are free.</summary>
    public string PendingEndId = "";
    public string PendingEndKey = "";
    /// <summary>(int)EventEnd of the queued end.</summary>
    public int PendingEndHow;

    public List<EventStamp> LastFired = new List<EventStamp>();

    // counters (dev panel and pacing reports)
    public int Fired;
    public int Forced;
    /// <summary>Forced checks that found nothing eligible.</summary>
    public int Starved;
    /// <summary>Why the last director decision happened, for the dev log (not player text).</summary>
    public string LastReason = "";

    public bool HasLive => !string.IsNullOrEmpty(LiveId);

    /// <summary>Last fire time of an event, or -1 when it never fired.</summary>
    public double LastFiredAt(string id)
    {
      for (int i = 0; i < LastFired.Count; i++) if (LastFired[i].Id == id) return LastFired[i].At;
      return -1;
    }

    public void Stamp(string id, double at)
    {
      for (int i = 0; i < LastFired.Count; i++)
        if (LastFired[i].Id == id) { LastFired[i] = new EventStamp { Id = id, At = at }; return; }
      LastFired.Add(new EventStamp { Id = id, At = at });
    }

    /// <summary>Deep copy (save round-trip tests, dev rewind).</summary>
    public EventsState Clone()
    {
      var c = (EventsState)MemberwiseClone();
      c.LastFired = new List<EventStamp>(LastFired);
      return c;
    }
  }
}
