// Snow.Sim UI (M1-16): the notes/toasts column (GAME_PLAN 11.2: max 3, alerts never pushed out;
// ui-programmer wave 1 §3, UI-10). Same id within MergeSec merges into one note with a count.
using System.Collections.Generic;

namespace Snow.Sim.UI
{
  public enum NoteKind { Info, Good, Gold, Alert }

  public struct NoteView
  {
    /// <summary>String id (resolved by the view).</summary>
    public string Id;
    public NoteKind Kind;
    /// <summary>Sender or subject id for "Dex (2)" style notes (name.* suffix), or null.</summary>
    public string From;
    /// <summary>How many merged into this note (1 = single).</summary>
    public int Count;
    public float Age;
    public float Life;
    /// <summary>The Note SimEvent this came from, when <see cref="HasSrc"/>: its args (NoteArgs.Fill) format the text.</summary>
    public SimEvent Src;
    public bool HasSrc;
  }

  public sealed class NoteFeed
  {
    public const int Max = 3;
    public const float MergeSec = 1f;
    public const float LifeSec = 3.2f;
    public const float AlertLifeSec = 4.5f;

    // Newest first.
    readonly List<NoteView> _notes = new List<NoteView>(Max + 1);

    public IReadOnlyList<NoteView> Notes => _notes;

    public void Push(string id, NoteKind kind = NoteKind.Info, string from = null) => Push(id, kind, from, default, false);

    /// <summary>A Note SimEvent (Text = id): the toast keeps the event so it can fill the note's {args}. Only notes
    /// with the same args merge.</summary>
    public void Push(in SimEvent e, NoteKind kind = NoteKind.Info) => Push(e.Text, kind, null, e, true);

    void Push(string id, NoteKind kind, string from, in SimEvent src, bool hasSrc)
    {
      if (string.IsNullOrEmpty(id)) return;
      for (int i = 0; i < _notes.Count; i++)
      {
        var n = _notes[i];
        if (n.Id == id && n.From == from && n.Age <= MergeSec && n.HasSrc == hasSrc
            && (!hasSrc || (n.Src.Value == src.Value && n.Src.Count == src.Count && n.Src.From == src.From && n.Src.Cue == src.Cue)))
        {
          n.Count++; n.Age = 0;
          _notes.RemoveAt(i);
          _notes.Insert(0, n);
          return;
        }
      }
      _notes.Insert(0, new NoteView { Id = id, Kind = kind, From = from, Count = 1, Life = kind == NoteKind.Alert ? AlertLifeSec : LifeSec, Src = src, HasSrc = hasSrc });
      while (_notes.Count > Max) DropOne();
    }

    // Oldest non-alert goes first; only when every note is an alert does the oldest alert go.
    void DropOne()
    {
      for (int i = _notes.Count - 1; i >= 0; i--)
        if (_notes[i].Kind != NoteKind.Alert) { _notes.RemoveAt(i); return; }
      _notes.RemoveAt(_notes.Count - 1);
    }

    public void Tick(float dt)
    {
      for (int i = _notes.Count - 1; i >= 0; i--)
      {
        var n = _notes[i];
        n.Age += dt;
        if (n.Age >= n.Life) _notes.RemoveAt(i); else _notes[i] = n;
      }
    }

    public void Clear() => _notes.Clear();
  }
}
