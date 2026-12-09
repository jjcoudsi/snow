// Snow.Sim UI (M1-16): menus (GAME_PLAN 11.2, 6.2; ux-designer §6; ui-programmer wave 1 §6).
//   Main: Continue, New Game, Load, Settings, Quit
//   Pause (anywhere, combat included, D40): Resume, Save, Load, Settings, Quit to menu, Quit to desktop
//   Slots: 3 manual + 2 autosaves (autosaves are load-only), labels like "Day 2 · 21:40 · $612"
//   Settings: a shell with four tabs; the rows belong to M1-18 (Game/Settings)
//   Confirm: overwrite / load / new game / quit, with the action it guards
// Items are rebuilt from a MenuContext each Refresh; disabled items keep their reason id. Select returns
// an intent; the game does the work (save, load, scene change).
using System;
using System.Collections.Generic;

namespace Snow.Sim.UI
{
  public enum MenuScreen { None, Main, Pause, Slots, Settings, Confirm }

  public enum SlotMode { Save, Load }

  public enum MenuAction
  {
    None, Continue, NewGame, OpenLoad, OpenSave, OpenSettings, Quit,
    Resume, QuitToMenu, QuitToDesktop, Slot, Yes, No,
  }

  public enum MenuIntentKind { None, Resume, Continue, NewGame, Save, Load, QuitToMenu, QuitToDesktop }

  public readonly struct MenuIntent
  {
    public readonly MenuIntentKind Kind;
    /// <summary>Save/Load: the slot id (slot1..slot3, auto_a, auto_b).</summary>
    public readonly string SlotId;
    public MenuIntent(MenuIntentKind kind, string slotId = null) { Kind = kind; SlotId = slotId; }
    public static readonly MenuIntent None = new MenuIntent(MenuIntentKind.None);
  }

  public struct MenuItem
  {
    public string LabelId;
    public MenuAction Action;
    public bool Enabled;
    /// <summary>Why it is disabled (string id), or null.</summary>
    public string ReasonId;
    /// <summary>Slot rows: the slot id and the saved label ("Day 2 · 21:40 · $612"; data, already formatted).</summary>
    public string SlotId;
    public string SlotLabel;
  }

  /// <summary>One save slot as the slot list shows it (from the save store's envelopes).</summary>
  public struct SlotInfo
  {
    public string Id;
    public bool IsAuto;
    public bool Exists;
    public string Label;
  }

  /// <summary>What the menus need to know this frame.</summary>
  public struct MenuContext
  {
    public SaveGateResult Gate;
    /// <summary>Real seconds since the last save (load/quit confirms show past 60 s).</summary>
    public double SecondsSinceSave;
  }

  public sealed class MenuModel
  {
    public const int ManualSlots = 3;
    public static readonly string[] SlotIds = { "slot1", "slot2", "slot3", "auto_a", "auto_b" };
    public const double UnsavedConfirmSec = 60;
    public const int SettingsTabs = 4;
    static readonly string[] TabIds = { UiIds.SettingsControls, UiIds.SettingsAudio, UiIds.SettingsVideo, UiIds.SettingsAccess };

    enum ConfirmKind { Overwrite, Load, NewGame, QuitToMenu, QuitToDesktop }

    readonly List<MenuScreen> _stack = new List<MenuScreen>(4);
    readonly List<MenuItem> _items = new List<MenuItem>(8);
    readonly SlotInfo[] _slots = new SlotInfo[5];
    MenuContext _ctx;
    ConfirmKind _confirm;
    string _confirmSlot;

    public MenuScreen Screen => _stack.Count > 0 ? _stack[_stack.Count - 1] : MenuScreen.None;
    public bool IsOpen => _stack.Count > 0;
    public SlotMode Mode { get; private set; }
    public int Sel { get; private set; }
    public int Tab { get; private set; }
    public IReadOnlyList<MenuItem> Items => _items;
    /// <summary>The context from the last Refresh (gate and save age).</summary>
    public MenuContext Context => _ctx;
    /// <summary>Confirm: the question's string id.</summary>
    public string ConfirmId { get; private set; }

    public MenuModel()
    {
      for (int i = 0; i < _slots.Length; i++) _slots[i] = new SlotInfo { Id = SlotIds[i], IsAuto = i >= ManualSlots };
    }

    public static string TabLabelId(int tab) => TabIds[tab];

    public bool AnySave
    {
      get { for (int i = 0; i < _slots.Length; i++) if (_slots[i].Exists) return true; return false; }
    }

    /// <summary>Updates what the save store reports for a slot (by id).</summary>
    public void SetSlot(string id, bool exists, string label)
    {
      for (int i = 0; i < _slots.Length; i++)
        if (_slots[i].Id == id) { _slots[i].Exists = exists; _slots[i].Label = exists ? label : null; }
      Rebuild();
    }

    public SlotInfo Slot(int index) => _slots[index];

    /// <summary>Per frame (or when anything changes): gate and save age.</summary>
    public void Refresh(in MenuContext ctx)
    {
      _ctx = ctx;
      Rebuild();
    }

    public void OpenMain() { _stack.Clear(); Push(MenuScreen.Main); }
    public void OpenPause() { _stack.Clear(); Push(MenuScreen.Pause); }
    /// <summary>Straight to a slot list (the phone's Settings/Save app).</summary>
    public void OpenSlots(SlotMode mode) { _stack.Clear(); Mode = mode; Push(MenuScreen.Slots); }
    public void OpenSettings() { _stack.Clear(); Tab = 0; Push(MenuScreen.Settings); }
    public void CloseAll() { _stack.Clear(); _items.Clear(); }

    /// <summary>Confirm: the slot the guarded save/load targets, or null.</summary>
    public string ConfirmSlotId => Screen == MenuScreen.Confirm ? _confirmSlot : null;

    /// <summary>Pointer hover/click: selects a row directly (clamped).</summary>
    public void SetSel(int index)
    {
      if (Screen == MenuScreen.Settings) return;
      Sel = Clamp(index, 0, _items.Count - 1);
    }

    public void Move(int dy)
    {
      if (Screen == MenuScreen.Settings) return;
      Sel = Clamp(Sel + dy, 0, _items.Count - 1);
    }

    /// <summary>Left/Right on the settings shell.</summary>
    public void MoveTab(int dx)
    {
      if (Screen == MenuScreen.Settings) Tab = Clamp(Tab + dx, 0, SettingsTabs - 1);
    }

    /// <summary>Esc/Q/Backspace. Back on the Pause root resumes; on Main it does nothing.</summary>
    public MenuIntent Back()
    {
      switch (Screen)
      {
        case MenuScreen.None: case MenuScreen.Main: return MenuIntent.None;
        case MenuScreen.Pause: CloseAll(); return new MenuIntent(MenuIntentKind.Resume);
      }
      Pop();
      return MenuIntent.None;
    }

    public MenuIntent Select()
    {
      if (Sel < 0 || Sel >= _items.Count) return MenuIntent.None;
      var it = _items[Sel];
      if (!it.Enabled) return MenuIntent.None;
      bool unsaved = _ctx.SecondsSinceSave > UnsavedConfirmSec;
      switch (it.Action)
      {
        case MenuAction.Resume: CloseAll(); return new MenuIntent(MenuIntentKind.Resume);
        case MenuAction.Continue: return new MenuIntent(MenuIntentKind.Continue);
        case MenuAction.NewGame:
          if (AnySave) { Confirm(ConfirmKind.NewGame, null, UiIds.NewGameConfirm); return MenuIntent.None; }
          return new MenuIntent(MenuIntentKind.NewGame);
        case MenuAction.OpenLoad: Mode = SlotMode.Load; Push(MenuScreen.Slots); return MenuIntent.None;
        case MenuAction.OpenSave: Mode = SlotMode.Save; Push(MenuScreen.Slots); return MenuIntent.None;
        case MenuAction.OpenSettings: Tab = 0; Push(MenuScreen.Settings); return MenuIntent.None;
        case MenuAction.Quit:
        case MenuAction.QuitToDesktop:
          if (Screen == MenuScreen.Pause && unsaved) { Confirm(ConfirmKind.QuitToDesktop, null, UiIds.QuitConfirm); return MenuIntent.None; }
          return new MenuIntent(MenuIntentKind.QuitToDesktop);
        case MenuAction.QuitToMenu:
          if (unsaved) { Confirm(ConfirmKind.QuitToMenu, null, UiIds.QuitMenuConfirm); return MenuIntent.None; }
          return new MenuIntent(MenuIntentKind.QuitToMenu);
        case MenuAction.Slot:
          if (Mode == SlotMode.Save)
          {
            if (!SlotExists(it.SlotId)) return SaveIntent(it.SlotId);
            Confirm(ConfirmKind.Overwrite, it.SlotId, UiIds.SaveOverwrite);
            return MenuIntent.None;
          }
          if (unsaved && _stack.Contains(MenuScreen.Pause)) { Confirm(ConfirmKind.Load, it.SlotId, UiIds.LoadConfirm); return MenuIntent.None; }
          return new MenuIntent(MenuIntentKind.Load, it.SlotId);
        case MenuAction.No: Pop(); return MenuIntent.None;
        case MenuAction.Yes:
          {
            var kind = _confirm; var slot = _confirmSlot;
            Pop();
            switch (kind)
            {
              case ConfirmKind.Overwrite: return SaveIntent(slot);
              case ConfirmKind.Load: return new MenuIntent(MenuIntentKind.Load, slot);
              case ConfirmKind.NewGame: return new MenuIntent(MenuIntentKind.NewGame);
              case ConfirmKind.QuitToMenu: return new MenuIntent(MenuIntentKind.QuitToMenu);
              default: return new MenuIntent(MenuIntentKind.QuitToDesktop);
            }
          }
      }
      return MenuIntent.None;
    }

    // The gate is checked again at the moment of saving (it may have closed while a confirm was up).
    MenuIntent SaveIntent(string slot) => _ctx.Gate.Ok ? new MenuIntent(MenuIntentKind.Save, slot) : MenuIntent.None;

    bool SlotExists(string id)
    {
      for (int i = 0; i < _slots.Length; i++) if (_slots[i].Id == id) return _slots[i].Exists;
      return false;
    }

    void Confirm(ConfirmKind kind, string slot, string questionId)
    {
      _confirm = kind; _confirmSlot = slot; ConfirmId = questionId;
      Push(MenuScreen.Confirm);
    }

    void Push(MenuScreen s) { _stack.Add(s); Sel = 0; Rebuild(); }

    void Pop()
    {
      if (_stack.Count > 0) _stack.RemoveAt(_stack.Count - 1);
      Sel = 0;
      Rebuild();
    }

    void Rebuild()
    {
      _items.Clear();
      bool any = AnySave;
      switch (Screen)
      {
        case MenuScreen.Main:
          Add(UiIds.MenuContinue, MenuAction.Continue, any, any ? null : UiIds.LoadNone);
          Add(UiIds.MenuNewGame, MenuAction.NewGame, true, null);
          Add(UiIds.MenuLoad, MenuAction.OpenLoad, any, any ? null : UiIds.LoadNone);
          Add(UiIds.MenuSettings, MenuAction.OpenSettings, true, null);
          Add(UiIds.MenuQuit, MenuAction.Quit, true, null);
          break;
        case MenuScreen.Pause:
          Add(UiIds.PauseResume, MenuAction.Resume, true, null);
          Add(UiIds.PauseSave, MenuAction.OpenSave, _ctx.Gate.Ok, _ctx.Gate.ReasonId);
          Add(UiIds.PauseLoad, MenuAction.OpenLoad, any, any ? null : UiIds.LoadNone);
          Add(UiIds.PauseSettings, MenuAction.OpenSettings, true, null);
          Add(UiIds.PauseQuitMenu, MenuAction.QuitToMenu, true, null);
          Add(UiIds.PauseQuitDesktop, MenuAction.QuitToDesktop, true, null);
          break;
        case MenuScreen.Slots:
          for (int i = 0; i < _slots.Length; i++)
          {
            var s = _slots[i];
            bool ok; string why = null;
            if (Mode == SlotMode.Save)
            {
              ok = !s.IsAuto && _ctx.Gate.Ok;
              if (s.IsAuto) why = UiIds.SlotAutoLoadOnly; else if (!_ctx.Gate.Ok) why = _ctx.Gate.ReasonId;
            }
            else { ok = s.Exists; if (!ok) why = UiIds.SlotEmpty; }
            _items.Add(new MenuItem
            {
              LabelId = s.Exists ? (s.IsAuto ? UiIds.SlotAuto : UiIds.SlotManual) : UiIds.SlotEmpty,
              Action = MenuAction.Slot, Enabled = ok, ReasonId = ok ? null : why, SlotId = s.Id, SlotLabel = s.Label,
            });
          }
          break;
        case MenuScreen.Confirm:
          Add(UiIds.ConfirmYes, MenuAction.Yes, true, null);
          Add(UiIds.ConfirmNo, MenuAction.No, true, null);
          break;
      }
      Sel = Clamp(Sel, 0, _items.Count - 1);
    }

    void Add(string label, MenuAction a, bool enabled, string reason) =>
      _items.Add(new MenuItem { LabelId = label, Action = a, Enabled = enabled, ReasonId = enabled ? null : reason });

    static int Clamp(int v, int lo, int hi) => hi < lo ? lo : v < lo ? lo : v > hi ? hi : v;
  }
}
