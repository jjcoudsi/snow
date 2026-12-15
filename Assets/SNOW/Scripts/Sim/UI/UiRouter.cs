// Snow.Sim UI (M1-16): routes UI commands (from the Runtime's input facade) to the layer on top of the
// FocusStack, keeps the stack in step with the phone, sale panel and menus, and exposes the cursor
// policy. Rules: Esc closes the phone before pausing (GAME_PLAN 11.2); pause works anywhere (D40);
// Tab toggles the phone only from gameplay; a cop stop closes the phone (UI-07); a transition consumes
// the frame. The game reads intents back (PhoneIntent, MenuIntent) and does the work.
using System.Collections.Generic;
using Snow.Sim.Story;

namespace Snow.Sim.UI
{
  public enum UiCommand { None, Escape, Phone, Back, Select, Up, Down, Left, Right }

  /// <summary>The sound the frame's command earned (M1-19). The game maps it to an Sfx id; phone open/close
  /// stays on <see cref="UiResult.PhoneToggled"/>. Open/Close: a menu (pause) appeared or went away.</summary>
  public enum UiCue { None, Nav, Select, Back, Deny, Open, Close, SaleOffer, HaggleUp, HaggleDown }

  /// <summary>What the frame's command produced for the game.</summary>
  public struct UiResult
  {
    public PhoneIntent Phone;
    public MenuIntent Menu;
    /// <summary>The phone opened or closed this frame (sound cue).</summary>
    public bool PhoneToggled;
    public bool Paused;
    /// <summary>The UI sound for this command (None when silent or when PhoneToggled covers it).</summary>
    public UiCue Cue;
    /// <summary>HaggleUp/HaggleDown: signed ask steps from the opening ask (pitch +4% a step).</summary>
    public int CueSteps;
  }

  public sealed class UiRouter
  {
    public readonly FocusStack Focus = new FocusStack();
    public readonly PhoneModel Phone = new PhoneModel();
    public readonly MenuModel Menus = new MenuModel();
    public readonly SaleModel Sale = new SaleModel();
    public readonly SaveGate Gate = new SaveGate();
    public PhoneReadMarks Reads = new PhoneReadMarks();

    /// <summary>Called with a short reason ("tab", "esc", "back", "sale", "talk", "copStop", "screen", "reset")
    /// every time an open phone closes. The Runtime logs it so a phone that shuts by itself can be traced.</summary>
    public System.Action<string> PhoneClosed;
    /// <summary>Called every time a closed phone opens (the Runtime logs it, paired with <see cref="PhoneClosed"/>,
    /// so the log shows how long it stayed open).</summary>
    public System.Action PhoneOpened;
    /// <summary>Why the phone last closed, or null if it has not closed yet.</summary>
    public string LastPhoneCloseReason { get; private set; }

    public CursorPolicy Cursor => Focus.Cursor;

    /// <summary>Gate and save age; the Runtime sets it once per frame. Pause and the phone's menus open with it.</summary>
    public MenuContext Context
    {
      get => Menus.Context;
      set => Menus.Refresh(value);
    }

    // Keeps the save age, takes this frame's gate.
    void RefreshGate(in SaveGateResult gate)
    {
      var c = Menus.Context; c.Gate = gate;
      Menus.Refresh(c);
    }

    public void BeginFrame() => Focus.BeginFrame();

    /// <summary>A sale panel is open.</summary>
    public bool InSale => Sale.IsOpen;
    /// <summary>A conversation holds focus.</summary>
    public bool InTalk => Focus.Has(UiLayer.Talk);
    /// <summary>A caller is dialling, with the panel open or after the player walked off.</summary>
    public bool CallerDialing => Sale.Deal != null && Sale.Deal.Phase == Snow.Sim.Customers.StreetDealPhase.Dialing;

    /// <summary>The calm-gate input for this frame: saved state plus the UI's live sale/talk/caller facts.
    /// <paramref name="grounded"/> comes from the player motor.</summary>
    public SaveGateInput BuildGateInput(GameState s, bool grounded = true) =>
      SaveGateInput.From(s, InSale, InTalk, CallerDialing, grounded);

    /// <summary>Back to gameplay with everything closed (new run, load, title): focus, phone, menus, the sale
    /// deal (so a dialling caller no longer blocks saving) and the pending autosave. Call Reset(true) on new game;
    /// on load call Reset(false), then put the loaded read marks in <see cref="Reads"/>.</summary>
    public void Reset(bool clearReads)
    {
      bool wasOpen = Phone.IsOpen;
      Focus.Reset(); Phone.Reset(); Menus.CloseAll(); Sale.Close(); Gate.Clear();
      if (wasOpen) NotePhoneClosed("reset");
      if (clearReads) Reads = new PhoneReadMarks();
    }

    public void ShowMainMenu() { bool wasOpen = Phone.IsOpen; Focus.Reset(); Phone.Reset(); if (wasOpen) NotePhoneClosed("mainMenu"); Sale.Close(); Menus.OpenMain(); Focus.Push(UiLayer.Menu); }

    /// <summary>The sale panel was opened on a deal (call after Sale.Open).</summary>
    public void SaleOpened() { if (Phone.IsOpen) ClosePhone("sale"); if (Sale.IsOpen) Focus.Push(UiLayer.Sale); }
    public void TalkStarted() { if (Phone.IsOpen) ClosePhone("talk"); Focus.Push(UiLayer.Talk); }
    public void TalkEnded() => Focus.Remove(UiLayer.Talk);
    /// <summary>A cop stop started: the phone goes away, the sale is interrupted by the Sim.</summary>
    public void StopStarted() { if (Phone.IsOpen) ClosePhone("copStop"); Focus.Push(UiLayer.Search); }
    public void StopEnded() => Focus.Remove(UiLayer.Search);
    public void ScreenShown() { if (Phone.IsOpen) ClosePhone("screen"); Focus.Push(UiLayer.Screen); }
    public void ScreenClosed() => Focus.Remove(UiLayer.Screen);

    /// <summary>Per frame: keeps the stack in step with models that close themselves (sale outcome, menus).</summary>
    public void Sync()
    {
      if (!Sale.IsOpen && Focus.Has(UiLayer.Sale)) Focus.Remove(UiLayer.Sale);
      if (!Menus.IsOpen && Focus.Has(UiLayer.Menu)) Focus.Remove(UiLayer.Menu);
      if (!Phone.IsOpen && Focus.Has(UiLayer.Phone)) Focus.Remove(UiLayer.Phone);
    }

    /// <summary>One command for this frame. <paramref name="inbox"/>, <paramref name="jobCount"/> and
    /// <paramref name="contactCount"/> size the phone lists; <paramref name="gate"/> greys Save rows.</summary>
    public UiResult Handle(UiCommand cmd, IReadOnlyList<InboxMessage> inbox, int jobCount, int contactCount, in SaveGateResult gate)
    {
      var r = new UiResult { Phone = PhoneIntent.None, Menu = MenuIntent.None };
      if (cmd == UiCommand.None || Focus.Consumed) return r;
      var top = Focus.Top;

      if (cmd == UiCommand.Escape)
      {
        switch (top)
        {
          case UiLayer.Menu: r.Menu = Menus.Back(); r.Cue = Menus.IsOpen ? UiCue.Back : UiCue.Close; Sync(); return r;
          case UiLayer.Phone: ClosePhone("esc"); r.PhoneToggled = true; return r;
          case UiLayer.Screen: return r;
          default: Pause(gate); r.Paused = true; r.Cue = UiCue.Open; return r; // gameplay, sale, talk, search: pause anywhere
        }
      }

      switch (top)
      {
        case UiLayer.Gameplay:
          if (cmd == UiCommand.Phone) { OpenPhone(inbox); r.PhoneToggled = true; }
          break;

        case UiLayer.Phone:
          switch (cmd)
          {
            case UiCommand.Phone: ClosePhone("tab"); r.PhoneToggled = true; break;
            case UiCommand.Back:
              if (Phone.Back()) { Focus.Remove(UiLayer.Phone); r.PhoneToggled = true; NotePhoneClosed("back"); }
              else r.Cue = UiCue.Back;
              break;
            case UiCommand.Select:
              r.Cue = UiCue.Select;
              r.Phone = Phone.Select(inbox, jobCount, contactCount, gate);
              if (r.Phone.Kind != PhoneIntentKind.None && r.Phone.Kind != PhoneIntentKind.SetWaypoint) RefreshGate(gate);
              if (r.Phone.Kind == PhoneIntentKind.OpenSave) { Menus.OpenSlots(SlotMode.Save); Focus.Push(UiLayer.Menu); }
              else if (r.Phone.Kind == PhoneIntentKind.OpenLoad) { Menus.OpenSlots(SlotMode.Load); Focus.Push(UiLayer.Menu); }
              else if (r.Phone.Kind == PhoneIntentKind.OpenSettings) { Menus.OpenSettings(); Focus.Push(UiLayer.Menu); }
              break;
            case UiCommand.Up: Phone.Move(0, -1, ListCount(inbox, jobCount, contactCount)); r.Cue = UiCue.Nav; break;
            case UiCommand.Down: Phone.Move(0, 1, ListCount(inbox, jobCount, contactCount)); r.Cue = UiCue.Nav; break;
            case UiCommand.Left: Phone.Move(-1, 0, 0); r.Cue = UiCue.Nav; break;
            case UiCommand.Right: Phone.Move(1, 0, 0); r.Cue = UiCue.Nav; break;
          }
          break;

        case UiLayer.Sale:
          switch (cmd)
          {
            case UiCommand.Select: r.Cue = SaleSelectCue(); Sale.Select(); break;
            case UiCommand.Back: Sale.WalkAway(); r.Cue = UiCue.Back; break;
            case UiCommand.Left: Haggle(ref r, Sale.StepAsk(-1), UiCue.HaggleDown); break;
            case UiCommand.Right: Haggle(ref r, Sale.StepAsk(1), UiCue.HaggleUp); break;
            case UiCommand.Up: r.Cue = Sale.StepProduct(-1) ? UiCue.Nav : UiCue.None; break;
            case UiCommand.Down: r.Cue = Sale.StepProduct(1) ? UiCue.Nav : UiCue.None; break;
          }
          if (!Sale.IsOpen) Focus.Remove(UiLayer.Sale);
          break;

        case UiLayer.Menu:
          switch (cmd)
          {
            case UiCommand.Back: r.Menu = Menus.Back(); r.Cue = UiCue.Back; break;
            case UiCommand.Select:
              {
                bool on = Menus.Sel >= 0 && Menus.Sel < Menus.Items.Count && Menus.Items[Menus.Sel].Enabled;
                r.Menu = Menus.Select(); r.Cue = on ? UiCue.Select : UiCue.Deny;
                break;
              }
            case UiCommand.Up: Menus.Move(-1); r.Cue = UiCue.Nav; break;
            case UiCommand.Down: Menus.Move(1); r.Cue = UiCue.Nav; break;
            case UiCommand.Left: Menus.MoveTab(-1); r.Cue = UiCue.Nav; break;
            case UiCommand.Right: Menus.MoveTab(1); r.Cue = UiCue.Nav; break;
          }
          if (r.Menu.Kind != MenuIntentKind.None && r.Menu.Kind != MenuIntentKind.Resume) Menus.CloseAll();
          if (!Menus.IsOpen && (cmd == UiCommand.Back || r.Menu.Kind == MenuIntentKind.Resume)) r.Cue = UiCue.Close;
          Sync();
          break;
      }
      return r;
    }

    // E on the sale panel: an offer (the first, or a changed ask on a counter) is the can-handling "offer" sound;
    // reading -> offering, taking his counter and the caller talk-down are plain selects.
    UiCue SaleSelectCue()
    {
      var d = Sale.Deal;
      if (d == null) return UiCue.None;
      if (Sale.Panel == SalePanel.Offering) return UiCue.SaleOffer;
      if (Sale.Panel == SalePanel.Countered && Sale.Ask != d.Counter) return UiCue.SaleOffer;
      return UiCue.Select;
    }

    // A/D on the sale panel: a tick per step (pitch from the opening ask), the soft "nope" when the ask is at its floor.
    void Haggle(ref UiResult r, bool moved, UiCue cue)
    {
      if (!moved) { r.Cue = Sale.IsOpen && Sale.Deal != null && (Sale.Panel == SalePanel.Offering || Sale.Panel == SalePanel.Countered) ? UiCue.Deny : UiCue.None; return; }
      r.Cue = cue; r.CueSteps = Sale.AskStepsFromStart;
    }

    /// <summary>Per play frame (the Runtime calls it whether or not the phone is open): an open thread left on
    /// screen for <see cref="PhoneModel.ReadDwellSec"/> marks its texts read in <see cref="Reads"/>. Only read marks
    /// change: it never opens, closes or moves the phone, touches the focus stack, or pushes a Sim event. No allocation
    /// once the marks list has grown to the inbox size. Returns the unread count after marking.</summary>
    public int Tick(float dt, IReadOnlyList<InboxMessage> inbox)
    {
      Phone.Tick(dt, inbox, Reads);
      return Reads != null ? Reads.Unread(inbox) : 0;
    }

    public void OpenPhone(IReadOnlyList<InboxMessage> inbox)
    {
      bool wasOpen = Phone.IsOpen;
      Phone.Open(inbox, Reads);
      Focus.Push(UiLayer.Phone);
      if (!wasOpen) PhoneOpened?.Invoke();
    }

    /// <summary>Closes the phone. <paramref name="reason"/> goes to <see cref="PhoneClosed"/> when it was open.</summary>
    public void ClosePhone(string reason = "code")
    {
      bool wasOpen = Phone.IsOpen;
      Phone.Close();
      Focus.Remove(UiLayer.Phone);
      if (wasOpen) NotePhoneClosed(reason);
    }

    void NotePhoneClosed(string reason)
    {
      LastPhoneCloseReason = reason;
      PhoneClosed?.Invoke(reason);
    }

    void Pause(in SaveGateResult gate)
    {
      RefreshGate(gate);
      Menus.OpenPause();
      Focus.Push(UiLayer.Menu);
    }

    int ListCount(IReadOnlyList<InboxMessage> inbox, int jobs, int contacts)
    {
      switch (Phone.App)
      {
        case PhoneApp.Texts:
          if (Phone.Thread == null) return Phone.Threads(inbox).Count;
          int n = 0;
          if (inbox != null) for (int i = 0; i < inbox.Count; i++) if (inbox[i].From == Phone.Thread) n++;
          return n;
        case PhoneApp.Map: return jobs;
        case PhoneApp.Contacts: return contacts;
        default: return 1;
      }
    }
  }
}
