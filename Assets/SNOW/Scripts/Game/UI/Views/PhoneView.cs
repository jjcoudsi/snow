// M1-17: the phone as UI Toolkit over the M1-16 PhoneModel (GAME_PLAN 11.2): home grid of 5 apps (Texts,
// Map, Contacts, Stash, Settings/Save), thread list and thread, job list, contacts list and card, stash
// summary, Settings/Save rows (Save greyed with the gate's reason). The view never writes the model; it
// rebuilds its rows only when a cheap change key differs, so an idle open phone builds no strings.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Snow.Game
{
  using Snow.Sim;
  using Snow.Sim.Story;
  using Snow.Sim.Text;
  using Snow.Sim.UI;
  using static ViewKit;

  /// <summary>What the phone shows this frame (the view reads, never writes).</summary>
  public struct PhoneFrame
  {
    public PhoneModel Phone;
    public PhoneReadMarks Reads;
    public IReadOnlyList<InboxMessage> Inbox;
    public IReadOnlyList<Job> Jobs;
    public IReadOnlyList<string> Contacts;
    public HudSnapshot Hud;
    public SaveGateResult Gate;
    public GameState State;
    /// <summary>0 = down, 1 = fully raised.</summary>
    public float Raise;
  }

  public sealed class PhoneView
  {
    const int Rows = 7;
    // Key glyphs as text (the same convention as InteractionSystem) until a binding-backed KeyNameProvider exists.
    const string KeyPhone = "[Tab]", KeyBack = "[Q]";
    const float PhoneH = 760f;

    public readonly VisualElement Root;
    readonly GameContext _x;
    readonly LocArgs _args = new LocArgs(8);
    readonly IdText _ids = new IdText();
    readonly VisualElement _phone, _home, _list;
    readonly Label _clock, _title, _hint;
    readonly VisualElement[] _tiles = new VisualElement[PhoneModel.AppCount];
    readonly Label[] _tileBadge = new Label[PhoneModel.AppCount];
    readonly VisualElement[] _rows = new VisualElement[Rows];
    readonly Label[] _rowTitle = new Label[Rows], _rowSub = new Label[Rows];
    readonly VisualElement[] _rowPips = new VisualElement[Rows];
    readonly VisualElement[][] _pips = new VisualElement[Rows][];
    readonly List<InboxMessage> _thread = new List<InboxMessage>(20);
    int _key = int.MinValue, _clockMin = -1;
    float _raise = -1f;

    public PhoneView(GameContext x)
    {
      _x = x;
      Root = El(null, "phone-layer", "layer");
      _phone = El(Root, "phone");
      _phone.usageHints = UsageHints.DynamicTransform;
      var screen = El(_phone, "phone-screen");
      var status = El(screen, "phone-status");
      _clock = Txt(status, "phone-clock");
      _title = Txt(screen, "phone-title");
      var body = El(screen, "phone-body");

      _home = El(body, null, "home-grid");
      for (int i = 0; i < PhoneModel.AppCount; i++)
      {
        var t = El(_home, null, "app-tile");
        var icon = Add(t, new AppIcon(), "app-icon");
        icon.Set((PhoneApp)i);
        Txt(t, null, "txt app-label").text = Loc.Get(PhoneModel.AppLabelId((PhoneApp)i));  // loc-ok: USS class names
        _tileBadge[i] = Txt(t, null, "txt badge");  // loc-ok: USS class names
        _tileBadge[i].style.display = DisplayStyle.None;
        _tiles[i] = t;
      }

      _list = El(body, "phone-list");
      for (int i = 0; i < Rows; i++)
      {
        var r = El(_list, null, "row");
        _rowTitle[i] = Txt(r, null, "txt row-title");  // loc-ok: USS class names
        _rowSub[i] = Txt(r, null, "txt row-sub");  // loc-ok: USS class names
        _rowPips[i] = El(r, null, "pips");
        _pips[i] = new VisualElement[5];
        for (int k = 0; k < 5; k++) _pips[i][k] = El(_rowPips[i], null, "pip");
        _rows[i] = r;
      }
      _hint = Txt(screen, "phone-hint");
    }

    public void Invalidate() { _ids.Invalidate(); _key = int.MinValue; _clockMin = -1; }

    public void Tick(in PhoneFrame f)
    {
      var ph = f.Phone;
      bool up = ph != null && (ph.IsOpen || f.Raise > 0.02f);
      Show(Root, up);
      if (!up) return;

      float raise = Mathf.Clamp01(f.Raise);
      if (Mathf.Abs(raise - _raise) > 0.001f) { _raise = raise; _phone.style.translate = new Translate(0, (1f - raise) * (PhoneH + 40f)); }

      if (f.Hud != null && f.Hud.Minute != _clockMin)
      {
        _clockMin = f.Hud.Minute;
        _clock.text = Loc.Format("hud.clock", _args.Clear().Set("day", f.Hud.Day).Set("time", f.Hud.Minute));
      }

      int key = Key(f);
      if (key == _key) return;
      _key = key;
      Rebuild(f);
    }

    // ---- change key: everything the phone shows, hashed without allocating ------------------------

    static int Key(in PhoneFrame f)
    {
      var p = f.Phone;
      unchecked
      {
        int h = (int)p.Screen * 7 + (int)p.App * 131 + p.HomeSel * 1031 + p.ThreadSel * 7919 + p.Scroll * 104729
              + p.JobSel * 15485863 + p.ContactSel * 4271 + p.SettingsSel * 613 + (p.CardOpen ? 99991 : 0);
        h = h * 31 + (p.Thread != null ? p.Thread.GetHashCode() : 0);
        var inbox = f.Inbox;
        int n = inbox != null ? inbox.Count : 0;
        h = h * 31 + n;
        if (n > 0) h = h * 31 + inbox[0].Id + inbox[n - 1].Id * 17;
        if (f.Reads != null) h = h * 31 + f.Reads.ReadIds.Count;
        if (p.App == PhoneApp.Map && f.Jobs != null)
        {
          h = h * 31 + f.Jobs.Count;
          for (int i = 0; i < f.Jobs.Count; i++) h = h * 31 + JobKey(f.Jobs[i]);
        }
        if (p.App == PhoneApp.Settings) h = h * 31 + (f.Gate.Ok ? 1 : 2) + (f.Gate.ReasonId != null ? f.Gate.ReasonId.GetHashCode() : 0);
        if (p.App == PhoneApp.Stash && f.Hud != null)
        {
          h = h * 31 + (int)f.Hud.Dirty + (int)f.Hud.Clean * 3 + (int)f.Hud.Slot(2).Count * 5 + Mathf.CeilToInt(f.Hud.Known * 100f) * 7;
          if (f.State != null) h = h * 31 + (int)f.State.Dex.Owed;
        }
        return h;
      }
    }

    // ---- rebuild (only on change) -------------------------------------------------------------------

    int _used;

    void Rebuild(in PhoneFrame f)
    {
      var p = f.Phone;
      bool home = p.Screen == PhoneScreen.Home || p.Screen == PhoneScreen.Closed;
      Show(_home, home);
      Show(_list, !home);
      _used = 0;
      if (home)
      {
        _title.text = "";
        for (int i = 0; i < _tiles.Length; i++) Class(_tiles[i], "app-tile--selected", i == p.HomeSel);
        int unread = f.Reads != null ? f.Reads.Unread(f.Inbox) : 0;
        Show(_tileBadge[0], unread > 0);
        if (unread > 0) _tileBadge[0].text = Loc.Int(unread);
        _hint.text = Loc.Format("ui.phone.close", _args.Clear().Set("phone", KeyPhone));
        return;
      }

      _title.text = Loc.Get(PhoneModel.AppLabelId(p.App));
      _hint.text = Loc.Format("ui.phone.back", _args.Clear().Set("back", KeyBack));
      switch (p.App)
      {
        case PhoneApp.Texts: BuildTexts(f); break;
        case PhoneApp.Map: BuildMap(f); break;
        case PhoneApp.Contacts: BuildContacts(f); break;
        case PhoneApp.Stash: BuildStash(f); break;
        case PhoneApp.Settings: BuildSettings(f); break;
      }
      for (int i = _used; i < Rows; i++) Show(_rows[i], false);
    }

    int Row(string title, string sub = null, bool selected = false, bool disabled = false, string extraCls = null, int pips = -1)
    {
      if (_used >= Rows) return -1;
      int i = _used++;
      var r = _rows[i];
      Show(r, true);
      _rowTitle[i].text = title ?? "";
      Show(_rowSub[i], !string.IsNullOrEmpty(sub));
      _rowSub[i].text = sub ?? "";
      Class(r, "row--selected", selected);
      Class(r, "row--disabled", disabled);
      Class(r, "row--msg", extraCls == "row--msg");
      Class(r, "row--empty", extraCls == "row--empty");
      Class(_rowSub[i], "row-sub--warn", disabled && sub != null);
      Show(_rowPips[i], pips >= 0);
      for (int k = 0; k < 5; k++) Class(_pips[i][k], "pip--on", k < pips);
      return i;
    }

    void BuildTexts(in PhoneFrame f)
    {
      var p = f.Phone;
      if (p.Thread == null)
      {
        var threads = p.Threads(f.Inbox);
        if (threads.Count == 0) { Row(Loc.Get("ui.phone.texts.empty"), null, false, false, "row--empty"); return; }
        int first = Mathf.Clamp(p.ThreadSel - (Rows - 1), 0, Mathf.Max(0, threads.Count - Rows));
        for (int i = first; i < threads.Count && _used < Rows; i++)
        {
          int unread = f.Reads != null ? f.Reads.UnreadFrom(f.Inbox, threads[i]) : 0;
          Row(HudPresenter.FromName(threads[i]), unread > 0 ? Loc.Format("ui.phone.texts.new", _args.Clear().Set("count", unread)) : null, i == p.ThreadSel);
        }
        return;
      }
      _title.text = HudPresenter.FromName(p.Thread);
      _thread.Clear();
      if (f.Inbox != null) for (int i = 0; i < f.Inbox.Count; i++) if (f.Inbox[i].From == p.Thread) _thread.Add(f.Inbox[i]);
      int start = Mathf.Clamp(p.Scroll, 0, Mathf.Max(0, _thread.Count - 1));
      for (int i = start; i < _thread.Count && _used < Rows; i++)
      {
        var m = _thread[i];
        Row(MessageText(_x, m, _args), Loc.Format("hud.clock", _args.Clear().Set("day", m.Day).Set("time", m.Minute)), false, false, "row--msg");
      }
    }

    void BuildMap(in PhoneFrame f)
    {
      var p = f.Phone;
      int n = f.Jobs != null ? f.Jobs.Count : 0;
      if (n == 0) { Row(Loc.Get("ui.phone.map.noJobs"), null, false, false, "row--empty"); return; }
      int first = Mathf.Clamp(p.JobSel - (Rows - 1), 0, Mathf.Max(0, n - Rows));
      for (int i = first; i < n && _used < Rows; i++)
      {
        var j = f.Jobs[i];
        Row(JobText(_x, j, j.TitleId, _args), JobText(_x, j, j.SubId, _args), i == p.JobSel);
      }
      _hint.text = Loc.Get("ui.phone.map.track");
    }

    void BuildContacts(in PhoneFrame f)
    {
      var p = f.Phone;
      int n = f.Contacts != null ? f.Contacts.Count : 0;
      if (n == 0) return;
      if (p.CardOpen && p.ContactSel < n)
      {
        string id = f.Contacts[p.ContactSel];
        _title.text = HudPresenter.FromName(id);
        // Trust, usual hours and wants come from the customer model (M2 data); the card shows the shell.
        Row(Loc.Get("ui.phone.contacts.trust"), null, false, false, null, 0);
        Row(Loc.Get("ui.phone.contacts.favourite"));
        return;
      }
      int first = Mathf.Clamp(p.ContactSel - (Rows - 1), 0, Mathf.Max(0, n - Rows));
      for (int i = first; i < n && _used < Rows; i++) Row(HudPresenter.FromName(f.Contacts[i]), null, i == p.ContactSel);
    }

    void BuildStash(in PhoneFrame f)
    {
      var s = f.Hud;
      if (s == null) return;
      long packs = s.Slot(2).Count;
      Row(Loc.Get("ui.phone.stash.carried"), Loc.Format("ui.phone.stash.packs", _args.Clear().Set("count", packs)));
      Row(Loc.Format("ui.phone.stash.cash", _args.Clear().Set("amount", s.Dirty).Set("clean", s.Clean)));
      long owed = f.State != null ? f.State.Dex.Owed : 0;
      Row(owed > 0 ? Loc.Format("ui.phone.stash.debt", _args.Clear().Set("amount", owed)) : Loc.Get("ui.phone.stash.noDebt"));
      if (s.KnownActive)
        Row(Loc.Format("ui.phone.stash.known", _args.Clear().Set("left", Loc.Int(Mathf.CeilToInt(s.Known * 100f)) + "%")), Loc.Format("ui.phone.stash.knownHow", _args.Clear().Set("amount", _x.C != null ? (long)_x.C.bribePrice : 0)));
      else Row(Loc.Get("ui.phone.stash.notKnown"));
    }

    void BuildSettings(in PhoneFrame f)
    {
      var p = f.Phone;
      Row(Loc.Get(UiIds.PauseSave), f.Gate.Ok ? null : Loc.Get(f.Gate.ReasonId), p.SettingsSel == PhoneModel.SettingsSave, !f.Gate.Ok);
      Row(Loc.Get(UiIds.PauseLoad), null, p.SettingsSel == PhoneModel.SettingsLoad);
      Row(Loc.Get(UiIds.PauseSettings), null, p.SettingsSel == PhoneModel.SettingsSettings);
    }
  }
}
