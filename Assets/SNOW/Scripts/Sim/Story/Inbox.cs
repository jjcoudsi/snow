// Snow.Sim story (W2-08): phone texts. Ported from SnowGame.Say: newest first, keep 20, unread count.
// The text is a string id + args (Loc formats it on the Runtime side); a SimEventKind.Text event goes
// out with Value = the message id, so the HUD can show the note/buzz and look the args up here.
using System;
using Snow.Sim.Text;

namespace Snow.Sim.Story
{
  /// <summary>Rules over <see cref="StoryState.Inbox"/>. Holds no state of its own.</summary>
  public sealed class Inbox
  {
    readonly StoryState _s;
    readonly int _keep;
    readonly int _player;

    public Inbox(StoryState state, int keep = 20, int player = -1)
    {
      _s = state ?? throw new ArgumentNullException(nameof(state));
      _keep = keep > 0 ? keep : 20;
      _player = player;
    }

    public int Count => _s.Inbox.Count;
    public int Unread => _s.Unread;
    /// <summary>0 = newest.</summary>
    public InboxMessage this[int index] => _s.Inbox[index];

    /// <summary>Adds a text and pushes a Text event. Chain <see cref="InboxMessage.With(string,long)"/> for args
    /// (the event is already queued; the HUD reads args when it draws).</summary>
    public InboxMessage Send(string from, string textId, GameClock clock, EventQueue events)
    {
      var m = Add(from, textId, clock);
      events?.Push(new SimEvent(SimEventKind.Text, _player, from, textId, value: m.Id));
      return m;
    }

    /// <summary>Adds a text without an event (the event was already pushed by another module).</summary>
    public InboxMessage Add(string from, string textId, GameClock clock)
    {
      var m = new InboxMessage
      {
        Id = _s.NextMessageId++,
        From = from,
        TextId = textId,
        Day = clock != null ? clock.Day : 1,
        Minute = clock != null ? clock.MinuteOfDay : 0,
      };
      _s.Inbox.Insert(0, m);
      while (_s.Inbox.Count > _keep) _s.Inbox.RemoveAt(_s.Inbox.Count - 1);
      _s.Unread++;
      return m;
    }

    public InboxMessage Find(int id)
    {
      foreach (var m in _s.Inbox) if (m.Id == id) return m;
      return null;
    }

    /// <summary>The newest message from <paramref name="from"/> with this text id (the inbox is newest first), or
    /// null. A Text event's Value is not always the message id (orders carry the order id, tess.passout the
    /// amount), so a toast for a text finds its message, and so its args, this way. No allocation.</summary>
    public static InboxMessage Newest(System.Collections.Generic.IReadOnlyList<InboxMessage> inbox, string from, string textId)
    {
      if (inbox == null || textId == null) return null;
      for (int i = 0; i < inbox.Count; i++)
      {
        var m = inbox[i];
        if (string.Equals(m.TextId, textId, StringComparison.Ordinal) && string.Equals(m.From, from, StringComparison.Ordinal)) return m;
      }
      return null;
    }

    /// <summary>Phone opened.</summary>
    public void MarkRead() => _s.Unread = 0;

    /// <summary>Copies a message's args into a reused LocArgs (no allocation once its slots exist).</summary>
    public static LocArgs FillArgs(InboxMessage m, LocArgs into)
    {
      into.Clear();
      if (m == null) return into;
      foreach (var a in m.Args)
      {
        if (a.IsText) into.Set(a.Name, a.Str);
        else into.Set(a.Name, a.Num);
      }
      return into;
    }
  }
}
