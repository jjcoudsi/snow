// Snow.Sim core: events the sim emits for audio, UI and logs (ARCHITECTURE §2 rule 4, §4).
using System.Collections.Generic;

namespace Snow.Sim
{
  /// <summary>What happened. Append new kinds at the end (values may be logged).</summary>
  public enum SimEventKind
  {
    Note,           // short HUD note: Text = string id; its {args} come from From/Cue/Value/Count (UI.NoteArgs)
    Text,           // phone text: From = sender id, Text = string id
    Sound,          // audio cue: Cue = cue id, Pos = where
    StarsChanged,   // Value = new stars
    OrderAdded,     // Value = order id
    OrderClosed,    // Value = order id
    ItemBought,     // Cue = item id, Value = price
    Dispatch,       // police dispatched: Value = responders, Pos = target
    SearchArea,     // police search area: Value = radius (m), Pos = centre
    CaughtOutcome,  // Cue = outcome id
    Saved,          // Cue = slot id
    BeatFired,      // Cue = story beat id
  }

  /// <summary>
  /// One sim event. Plain data, no callbacks; carries the player index so co-op can route it
  /// (network rule R6). Text fields hold string ids, not player-facing literals.
  /// </summary>
  public readonly struct SimEvent
  {
    public readonly SimEventKind Kind;
    /// <summary>Player the event is for; -1 = everyone / world.</summary>
    public readonly int Player;
    public readonly string From;
    public readonly string Text;
    public readonly string Cue;
    public readonly int Value;
    public readonly V2 Pos;
    /// <summary>A second number for notes that need two (note.dex.front: packs fronted; Value = amount owed).</summary>
    public readonly int Count;

    public SimEvent(SimEventKind kind, int player = -1, string from = null, string text = null,
                    string cue = null, int value = 0, V2 pos = default, int count = 0)
    {
      Count = count;
      Kind = kind;
      Player = player;
      From = from;
      Text = text;
      Cue = cue;
      Value = value;
      Pos = pos;
    }

    public static SimEvent Note(int player, string textId) => new SimEvent(SimEventKind.Note, player, text: textId);
    public static SimEvent TextMsg(int player, string fromId, string textId) => new SimEvent(SimEventKind.Text, player, fromId, textId);
    public static SimEvent Sound(string cue, V2 pos) => new SimEvent(SimEventKind.Sound, cue: cue, pos: pos);
    public static SimEvent StarsChanged(int player, int stars) => new SimEvent(SimEventKind.StarsChanged, player, value: stars);

    public override string ToString() =>
      Kind + "(p" + Player + (From != null ? " from=" + From : "") + (Text != null ? " text=" + Text : "")
      + (Cue != null ? " cue=" + Cue : "") + " v=" + Value + (Count != 0 ? " n=" + Count : "") + ")";
  }

  /// <summary>
  /// FIFO of sim events. The sim pushes during ticks; the Runtime drains once per frame into a
  /// list it reuses (no per-frame allocation). Bounded: past <see cref="MaxPending"/> new events
  /// are dropped and counted, so a side that never drains (headless runs) cannot grow memory forever.
  /// </summary>
  public sealed class EventQueue
  {
    public const int DefaultMaxPending = 4096;

    readonly List<SimEvent> _pending;

    public EventQueue(int maxPending = DefaultMaxPending)
    {
      MaxPending = maxPending > 0 ? maxPending : DefaultMaxPending;
      _pending = new List<SimEvent>(64);
    }

    public int MaxPending { get; }
    public int Count => _pending.Count;
    /// <summary>Events dropped because the queue was full (diagnostics).</summary>
    public long Dropped { get; private set; }

    /// <summary>Peek without removing.</summary>
    public SimEvent this[int index] => _pending[index];

    public void Push(SimEvent e)
    {
      if (_pending.Count >= MaxPending) { Dropped++; return; }
      _pending.Add(e);
    }

    /// <summary>Appends every pending event to <paramref name="into"/> in push order, clears the queue,
    /// and returns how many were moved.</summary>
    public int Drain(List<SimEvent> into)
    {
      int n = _pending.Count;
      if (into != null) into.AddRange(_pending);
      _pending.Clear();
      return n;
    }

    public void Clear() => _pending.Clear();
  }
}
