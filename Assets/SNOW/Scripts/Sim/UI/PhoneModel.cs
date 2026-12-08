// Snow.Sim UI (M1-16): the phone (GAME_PLAN 11.2; ux-designer §4; ui-programmer wave 1 §4).
// Closed ⇄ Home ⇄ App(sub). Tab toggles; Q/Backspace goes back one level; Esc closes it outright (the
// router does that before pausing). Opens straight on the newest unread thread. Five apps: Texts, Map,
// Contacts, Stash, Settings/Save. Unread is derived from per-message read marks, never a counter (UI-05).
// Selection is clamped here against list lengths the caller passes; views never write it (UI-01).
using System;
using System.Collections.Generic;
using Snow.Sim.Story;

namespace Snow.Sim.UI
{
  public enum PhoneApp { Texts, Map, Contacts, Stash, Settings }

  public enum PhoneScreen { Closed, Home, App }

  /// <summary>What a phone select asks the game to do.</summary>
  public enum PhoneIntentKind { None, SetWaypoint, OpenSave, OpenLoad, OpenSettings }

  public readonly struct PhoneIntent
  {
    public readonly PhoneIntentKind Kind;
    /// <summary>Job index (SetWaypoint) in the list the caller passed.</summary>
    public readonly int Index;
    public PhoneIntent(PhoneIntentKind kind, int index = -1) { Kind = kind; Index = index; }
    public static readonly PhoneIntent None = new PhoneIntent(PhoneIntentKind.None);
  }

  /// <summary>Which inbox messages the player has read (message ids, sorted). Saveable; owned by UI.
  /// Pruned to ids still in the inbox, so it never outgrows the inbox's keep (20).</summary>
  [Serializable]
  public sealed class PhoneReadMarks
  {
    public List<int> ReadIds = new List<int>();

    public bool IsRead(int id) => ReadIds.BinarySearch(id) >= 0;

    public void MarkRead(int id)
    {
      int i = ReadIds.BinarySearch(id);
      if (i < 0) ReadIds.Insert(~i, id);
    }

    /// <summary>Unread texts: inbox messages without a read mark. Derived every call.</summary>
    public int Unread(IReadOnlyList<InboxMessage> inbox)
    {
      int n = 0;
      if (inbox == null) return 0;
      for (int i = 0; i < inbox.Count; i++) if (!IsRead(inbox[i].Id)) n++;
      return n;
    }

    public int UnreadFrom(IReadOnlyList<InboxMessage> inbox, string from)
    {
      int n = 0;
      if (inbox == null) return 0;
      for (int i = 0; i < inbox.Count; i++)
        if (string.Equals(inbox[i].From, from, StringComparison.Ordinal) && !IsRead(inbox[i].Id)) n++;
      return n;
    }

    public void MarkThreadRead(IReadOnlyList<InboxMessage> inbox, string from)
    {
      if (inbox == null) return;
      for (int i = 0; i < inbox.Count; i++)
        if (string.Equals(inbox[i].From, from, StringComparison.Ordinal)) MarkRead(inbox[i].Id);
    }

    /// <summary>Drops marks for messages the inbox no longer holds.</summary>
    public void Prune(IReadOnlyList<InboxMessage> inbox)
    {
      for (int i = ReadIds.Count - 1; i >= 0; i--)
      {
        bool found = false;
        if (inbox != null) for (int j = 0; j < inbox.Count && !found; j++) found = inbox[j].Id == ReadIds[i];
        if (!found) ReadIds.RemoveAt(i);
      }
    }
  }

  public sealed class PhoneModel
  {
    public const int AppCount = 5;
    public const int HomeColumns = 2;
    /// <summary>A thread counts as read after it has been on screen this long (ui-programmer §4).</summary>
    public const float ReadDwellSec = 0.5f;
    /// <summary>Settings/Save app rows.</summary>
    public const int SettingsSave = 0, SettingsLoad = 1, SettingsSettings = 2, SettingsRows = 3;

    static readonly string[] AppIds = { UiIds.AppTexts, UiIds.AppMap, UiIds.AppContacts, UiIds.AppStash, UiIds.AppSettings };

    public PhoneScreen Screen { get; private set; } = PhoneScreen.Closed;
    public bool IsOpen => Screen != PhoneScreen.Closed;
    public PhoneApp App { get; private set; } = PhoneApp.Texts;
    public int HomeSel { get; private set; }

    /// <summary>Texts: sender id of the open thread, or null on the thread list.</summary>
    public string Thread { get; private set; }
    public int ThreadSel { get; private set; }
    public int Scroll { get; private set; }
    public int JobSel { get; private set; }
    public int ContactSel { get; private set; }
    /// <summary>Contacts: a card is open (else the list).</summary>
    public bool CardOpen { get; private set; }
    public int SettingsSel { get; private set; }

    float _dwell;
    readonly List<string> _threads = new List<string>(8);

    public static string AppLabelId(PhoneApp app) => AppIds[(int)app];

    /// <summary>Senders, newest thread first (rebuilt from the inbox; pooled list, read only).</summary>
    public IReadOnlyList<string> Threads(IReadOnlyList<InboxMessage> inbox)
    {
      _threads.Clear();
      if (inbox != null)
        for (int i = 0; i < inbox.Count; i++)
        {
          string f = inbox[i].From ?? "";
          if (!_threads.Contains(f)) _threads.Add(f);
        }
      return _threads;
    }

    /// <summary>Opens the phone: on the newest unread thread if any, else where it was left.</summary>
    public void Open(IReadOnlyList<InboxMessage> inbox, PhoneReadMarks marks)
    {
      _dwell = 0;
      if (inbox != null && marks != null)
        for (int i = 0; i < inbox.Count; i++)
          if (!marks.IsRead(inbox[i].Id))
          {
            App = PhoneApp.Texts; Screen = PhoneScreen.App; Thread = inbox[i].From ?? ""; Scroll = 0;
            var t = Threads(inbox);
            ThreadSel = Math.Max(0, IndexOf(t, Thread));
            return;
          }
      if (Screen == PhoneScreen.Closed) Screen = _lastScreen;
    }

    PhoneScreen _lastScreen = PhoneScreen.Home;

    public void Close()
    {
      if (Screen == PhoneScreen.Closed) return;
      _lastScreen = Screen;
      Screen = PhoneScreen.Closed;
      _dwell = 0;
    }

    /// <summary>Q/Backspace: one level back. Returns true if this closed the phone.</summary>
    public bool Back()
    {
      _dwell = 0;
      switch (Screen)
      {
        case PhoneScreen.Closed: return false;
        case PhoneScreen.Home: _lastScreen = PhoneScreen.Home; Screen = PhoneScreen.Closed; return true;
      }
      if (App == PhoneApp.Texts && Thread != null) { Thread = null; Scroll = 0; return false; }
      if (App == PhoneApp.Contacts && CardOpen) { CardOpen = false; return false; }
      Screen = PhoneScreen.Home;
      HomeSel = (int)App;
      return false;
    }

    /// <summary>Arrow/WASD/wheel move. <paramref name="count"/> is the current list length on this screen
    /// (threads, jobs, contacts, thread messages for scrolling); ignored on Home and Settings.</summary>
    public void Move(int dx, int dy, int count)
    {
      if (Screen == PhoneScreen.Home)
      {
        int s = HomeSel + dx + dy * HomeColumns;
        HomeSel = Clamp(s, 0, AppCount - 1);
        return;
      }
      if (Screen != PhoneScreen.App) return;
      switch (App)
      {
        case PhoneApp.Texts:
          if (Thread == null) ThreadSel = Clamp(ThreadSel + dy, 0, count - 1);
          else Scroll = Clamp(Scroll + dy, 0, count - 1);
          break;
        case PhoneApp.Map: JobSel = Clamp(JobSel + dy, 0, count - 1); break;
        case PhoneApp.Contacts: if (!CardOpen) ContactSel = Clamp(ContactSel + dy, 0, count - 1); break;
        case PhoneApp.Stash: Scroll = Clamp(Scroll + dy, 0, count - 1); break;
        case PhoneApp.Settings: SettingsSel = Clamp(SettingsSel + dy, 0, SettingsRows - 1); break;
      }
    }

    /// <summary>Re-clamps selections when lists shrink (a job vanished, a thread aged out).</summary>
    public void ClampLists(int threads, int jobs, int contacts)
    {
      ThreadSel = Clamp(ThreadSel, 0, threads - 1);
      JobSel = Clamp(JobSel, 0, jobs - 1);
      ContactSel = Clamp(ContactSel, 0, contacts - 1);
    }

    /// <summary>E/Enter/LMB. <paramref name="inbox"/> resolves the selected thread; <paramref name="jobCount"/>
    /// and <paramref name="contactCount"/> bound the lists; <paramref name="save"/> greys out Save.</summary>
    public PhoneIntent Select(IReadOnlyList<InboxMessage> inbox, int jobCount, int contactCount, in SaveGateResult save)
    {
      if (Screen == PhoneScreen.Home)
      {
        App = (PhoneApp)HomeSel; Screen = PhoneScreen.App; Thread = null; CardOpen = false; Scroll = 0; _dwell = 0;
        return PhoneIntent.None;
      }
      if (Screen != PhoneScreen.App) return PhoneIntent.None;
      switch (App)
      {
        case PhoneApp.Texts:
          if (Thread == null)
          {
            var t = Threads(inbox);
            if (ThreadSel < t.Count) { Thread = t[ThreadSel]; Scroll = 0; _dwell = 0; }
          }
          return PhoneIntent.None;
        case PhoneApp.Map:
          return JobSel < jobCount ? new PhoneIntent(PhoneIntentKind.SetWaypoint, JobSel) : PhoneIntent.None;
        case PhoneApp.Contacts:
          if (ContactSel < contactCount) CardOpen = true;
          return PhoneIntent.None;
        case PhoneApp.Settings:
          if (SettingsSel == SettingsSave) return save.Ok ? new PhoneIntent(PhoneIntentKind.OpenSave) : PhoneIntent.None;
          if (SettingsSel == SettingsLoad) return new PhoneIntent(PhoneIntentKind.OpenLoad);
          return new PhoneIntent(PhoneIntentKind.OpenSettings);
      }
      return PhoneIntent.None;
    }

    /// <summary>Per frame while open: an open thread on screen for <see cref="ReadDwellSec"/> marks its texts read
    /// (including ones that arrive while it is open).</summary>
    public void Tick(float dt, IReadOnlyList<InboxMessage> inbox, PhoneReadMarks marks)
    {
      if (Screen != PhoneScreen.App || App != PhoneApp.Texts || Thread == null || marks == null) { _dwell = 0; return; }
      _dwell += dt > 0 ? dt : 0;
      if (_dwell >= ReadDwellSec) marks.MarkThreadRead(inbox, Thread);
    }

    /// <summary>New run or load: closed, home, selections cleared.</summary>
    public void Reset()
    {
      Screen = PhoneScreen.Closed; _lastScreen = PhoneScreen.Home; App = PhoneApp.Texts;
      HomeSel = ThreadSel = Scroll = JobSel = ContactSel = SettingsSel = 0; Thread = null; CardOpen = false; _dwell = 0;
    }

    static int IndexOf(IReadOnlyList<string> list, string s)
    {
      for (int i = 0; i < list.Count; i++) if (string.Equals(list[i], s, StringComparison.Ordinal)) return i;
      return -1;
    }

    static int Clamp(int v, int lo, int hi) => hi < lo ? lo : v < lo ? lo : v > hi ? hi : v;
  }
}
