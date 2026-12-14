// M1-17/M1-18: the Settings screen inside the menu card. Tabs and rows come from SettingsRules.Tabs, values
// from SettingsController.ValueText, edits go through Step/Set, plus Reset (with a confirm) and a Bindings
// page listing every rebindable action (input.action.* + BindingText). Rebind shows "press a key", a key
// another action uses asks Swap / Cancel (ResolveConflict), Esc cancels (handled by the rebind itself;
// leaving the screen calls CancelRebind). MenuModel only knows the Settings screen exists; row focus, tabs
// and the sub-pages live here (MenuModel.Move returns early on Settings).
//
// Keys (while the Settings screen is on top): Up/Down row, Left/Right change value, E/Enter/Space activate,
// Z/X or 1-4 tab, R row default, Q/Esc back (bindings page → settings; settings → MenuModel.Back).
// Mouse: click a tab, click a row to focus it, click the focused row to activate or step it up.
// HudOwner.HandleSettingsInput() must run before UiRouter.Handle in the same frame (see report).
using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Snow.Game
{
  using Snow.Sim.Text;
  using Snow.Sim.UI;
  using static ViewKit;

  public sealed class SettingsView
  {
    enum Page { Rows, Bindings, Waiting, Conflict, ConfirmReset }

    const int Window = 10;
    const string KeyCancel = "[Esc]";

    public readonly VisualElement Root;
    readonly LocArgs _args = new LocArgs(4);
    readonly Label[] _tabs = new Label[MenuModel.SettingsTabs];
    readonly VisualElement _tabsRow;
    readonly VisualElement[] _rows = new VisualElement[Window];
    readonly Label[] _rowTitle = new Label[Window], _rowValue = new Label[Window];
    readonly Label _prompt;
    readonly Action<RebindResult> _onRebind;

    Page _page;
    int _tab, _sel, _bindSel, _confirmSel, _first;
    string _conflictAction, _conflictWith;
    int _version, _drawnKey = int.MinValue;
    SettingsController _hooked;

    /// <summary>True while this screen wants the frame's input (the menu's Settings screen is on top).</summary>
    public bool Active { get; private set; }
    /// <summary>The title the menu card should show (settings, or the bindings page).</summary>
    public string TitleId => _page == Page.Rows || _page == Page.ConfirmReset ? "ui.settings.title" : "ui.settings.bindings";

    public SettingsView()
    {
      Root = El(null, "settings");
      _tabsRow = El(Root, "menu-tabs");
      for (int i = 0; i < _tabs.Length; i++)
      {
        var t = Txt(_tabsRow, null, "menu-tab");
        t.pickingMode = PickingMode.Position;
        int tab = i;
        t.RegisterCallback<PointerDownEvent>(e => { if (_page == Page.Rows) { _tab = tab; _sel = 0; _version++; } });
        _tabs[i] = t;
      }
      for (int i = 0; i < Window; i++)
      {
        var r = El(Root, null, "menu-row settings-row");  // loc-ok: USS class names
        r.pickingMode = PickingMode.Position;
        _rowTitle[i] = Txt(r, null, "menu-row-title");
        _rowValue[i] = Txt(r, null, "settings-value");
        int slot = i;
        r.RegisterCallback<PointerDownEvent>(e => Click(slot));
        _rows[i] = r;
      }
      _prompt = Txt(Root, "settings-prompt", null);
      _onRebind = OnRebind;
    }

    SettingsController S => SettingsController.Current;

    void Hook()
    {
      var s = S;
      if (s == _hooked) return;
      if (_hooked != null) _hooked.Changed -= Bump;
      _hooked = s;
      if (s != null) s.Changed += Bump;
    }

    void Bump() => _version++;

    public void Invalidate() => _drawnKey = int.MinValue;

    /// <summary>The menu left the Settings screen (or closed): stop any rebind and drop a pending conflict.</summary>
    public void Leave()
    {
      if (!Active && _page == Page.Rows) return;
      var s = S;
      if (s != null)
      {
        if (s.Rebinding) s.CancelRebind();
        if (s.HasConflict) s.ResolveConflict(false);
      }
      _page = Page.Rows; _sel = 0; Active = false; _version++;
    }

    // ---- input ---------------------------------------------------------------------------------------

    /// <summary>Reads this frame's keys while the Settings screen is on top. Returns true when it used the
    /// frame (the router must then skip it); Back on the root rows is left to the router (MenuModel.Back).</summary>
    public bool Handle(MenuModel menus)
    {
      Active = menus != null && menus.Screen == MenuScreen.Settings;
      if (!Active) { if (_page != Page.Rows) Leave(); return false; }
      Hook();
      var s = S;
      if (s != null && s.Rebinding) return true; // the map is off; Esc is the rebind's own cancel

      bool back = SnowInput.Pressed(K.Q) || SnowInput.Pressed(K.Escape) || SnowInput.Pressed(K.P);
      bool ok = SnowInput.Pressed(K.E) || SnowInput.Pressed(K.Enter) || SnowInput.Pressed(K.Space);
      int dy = (SnowInput.Pressed(K.Down) || SnowInput.Pressed(K.S) ? 1 : 0) - (SnowInput.Pressed(K.Up) || SnowInput.Pressed(K.W) ? 1 : 0);
      float wheel = SnowInput.Scroll();
      if (wheel > 0) dy = -1; else if (wheel < 0) dy = 1;
      int dx = (SnowInput.Pressed(K.Right) || SnowInput.Pressed(K.D) ? 1 : 0) - (SnowInput.Pressed(K.Left) || SnowInput.Pressed(K.A) ? 1 : 0);
      int dt = (SnowInput.Pressed(K.X) ? 1 : 0) - (SnowInput.Pressed(K.Z) ? 1 : 0);
      int jump = SnowInput.Pressed(K.D1) ? 0 : SnowInput.Pressed(K.D2) ? 1 : SnowInput.Pressed(K.D3) ? 2 : SnowInput.Pressed(K.D4) ? 3 : -1;
      bool reset = SnowInput.Pressed(K.R);
      bool any = back || ok || dy != 0 || dx != 0 || dt != 0 || jump >= 0 || reset;
      if (!any) return false;

      switch (_page)
      {
        case Page.Rows:
          if (back) return false; // MenuModel.Back pops the Settings screen
          if (dt != 0 || jump >= 0) { _tab = jump >= 0 ? jump : Mathf.Clamp(_tab + dt, 0, SettingsRules.Tabs.Length - 1); _sel = 0; }
          int n = RowCount();
          if (dy != 0) _sel = Mathf.Clamp(_sel + dy, 0, n - 1);
          if (s != null)
          {
            if (_sel == n - 1) { if (ok) { _page = Page.ConfirmReset; _confirmSel = 1; } }
            else
            {
              var id = SettingsRules.Tabs[_tab][_sel];
              var spec = SettingsRules.Spec(id);
              if (spec.Kind == SettingKind.Page) { if (ok) { _page = Page.Bindings; _bindSel = 0; } }
              else
              {
                if (dx != 0) s.Step(id, dx);
                else if (ok) s.Step(id, 1);
                if (reset) s.Set(id, spec.Default);
              }
            }
          }
          break;

        case Page.Bindings:
          if (back) { _page = Page.Rows; break; }
          int bn = SettingsRules.RebindableActions.Length + 1; // + "reset all keys"
          if (dy != 0) _bindSel = Mathf.Clamp(_bindSel + dy, 0, bn - 1);
          if (s == null) break;
          if (_bindSel == bn - 1) { if (ok) s.ResetBindings(); }
          else
          {
            string action = SettingsRules.RebindableActions[_bindSel];
            if (reset) s.ResetBinding(action);
            else if (ok && s.Rebind(action, _onRebind)) _page = Page.Waiting;
          }
          break;

        case Page.Conflict:
          if (dy != 0 || dx != 0) _confirmSel = _confirmSel == 0 ? 1 : 0;
          if (back) { s?.ResolveConflict(false); _page = Page.Bindings; }
          else if (ok) { s?.ResolveConflict(_confirmSel == 0); _page = Page.Bindings; }
          break;

        case Page.ConfirmReset:
          if (dy != 0 || dx != 0) _confirmSel = _confirmSel == 0 ? 1 : 0;
          if (back) _page = Page.Rows;
          else if (ok) { if (_confirmSel == 0) s?.ResetAll(false); _page = Page.Rows; }
          break;
      }
      _version++;
      return true;
    }

    void OnRebind(RebindResult r)
    {
      if (r.Status == RebindStatus.Conflict) { _page = Page.Conflict; _conflictAction = r.Action; _conflictWith = r.ConflictWith; _confirmSel = 1; }
      else _page = Page.Bindings;
      _version++;
    }

    void Click(int slot)
    {
      var s = S;
      if (s == null || !Active) return;
      int index = _first + slot;
      switch (_page)
      {
        case Page.Rows:
          if (index != _sel) { _sel = index; break; }
          if (index == RowCount() - 1) { _page = Page.ConfirmReset; _confirmSel = 1; break; }
          var id = SettingsRules.Tabs[_tab][index];
          if (SettingsRules.Spec(id).Kind == SettingKind.Page) { _page = Page.Bindings; _bindSel = 0; }
          else s.Step(id, 1);
          break;
        case Page.Bindings:
          if (index != _bindSel) { _bindSel = index; break; }
          if (index == SettingsRules.RebindableActions.Length) s.ResetBindings();
          else if (s.Rebind(SettingsRules.RebindableActions[index], _onRebind)) _page = Page.Waiting;
          break;
        case Page.Conflict:
          s.ResolveConflict(index == 0); _page = Page.Bindings;
          break;
        case Page.ConfirmReset:
          if (index == 0) s.ResetAll(false);
          _page = Page.Rows;
          break;
      }
      _version++;
    }

    int RowCount() => SettingsRules.Tabs[Mathf.Clamp(_tab, 0, SettingsRules.Tabs.Length - 1)].Length + 1; // + reset

    // ---- draw (rebuilds only when something changed) -------------------------------------------------

    public void Tick()
    {
      var s = S;
      if (s != null && s.Rebinding && _page != Page.Waiting) { _page = Page.Waiting; _version++; }
      int key;
      unchecked { key = _version * 397 ^ ((int)_page * 31 + _tab * 7 + _sel * 131 + _bindSel * 1031 + _confirmSel * 7919 + (s != null ? 1 : 0)); }
      if (key == _drawnKey) return;
      _drawnKey = key;
      Rebuild(s);
    }

    void Rebuild(SettingsController s)
    {
      Show(_tabsRow, _page == Page.Rows || _page == Page.ConfirmReset);
      for (int i = 0; i < _tabs.Length; i++)
      {
        _tabs[i].text = Loc.Get(MenuModel.TabLabelId(i));
        Class(_tabs[i], "menu-tab--selected", i == _tab);
      }
      int used = 0;
      _first = 0;
      Show(_prompt, false);
      switch (_page)
      {
        case Page.Rows:
          {
            var ids = SettingsRules.Tabs[_tab];
            for (int i = 0; i < ids.Length && used < Window; i++)
            {
              var spec = SettingsRules.Spec(ids[i]);
              Row(used++, Loc.Get(spec.LabelId), s != null && spec.Kind != SettingKind.Page ? s.ValueText(ids[i]) : "", i == _sel);
            }
            if (used < Window) Row(used++, Loc.Get("ui.settings.reset"), "", _sel == ids.Length);
            break;
          }
        case Page.Bindings:
        case Page.Waiting:
          {
            var acts = SettingsRules.RebindableActions;
            int n = acts.Length + 1;
            _first = Mathf.Clamp(_bindSel - Window / 2, 0, Mathf.Max(0, n - Window));
            for (int i = _first; i < n && used < Window; i++)
            {
              if (i == acts.Length) { Row(used++, Loc.Get("ui.settings.reset"), "", i == _bindSel); continue; }
              string value = s != null ? s.BindingText(acts[i]) : "";
              Row(used++, Loc.Get(SettingsRules.ActionLabelId(acts[i])), value, i == _bindSel);
            }
            if (_page == Page.Waiting)
            {
              Show(_prompt, true);
              _prompt.text = Loc.Format("ui.settings.rebind.press", _args.Clear().Set("back", KeyCancel));
            }
            break;
          }
        case Page.Conflict:
          Show(_prompt, true);
          _prompt.text = Loc.Format("ui.settings.rebind.taken", _args.Clear().Set("action", _conflictWith != null ? Loc.Get(SettingsRules.ActionLabelId(_conflictWith)) : ""));
          Row(used++, Loc.Get("ui.confirm.yes"), "", _confirmSel == 0);
          Row(used++, Loc.Get("ui.confirm.cancel"), "", _confirmSel == 1);
          break;
        case Page.ConfirmReset:
          Show(_prompt, true);
          _prompt.text = Loc.Get("ui.settings.reset.confirm");
          Row(used++, Loc.Get("ui.confirm.yes"), "", _confirmSel == 0);
          Row(used++, Loc.Get("ui.confirm.no"), "", _confirmSel == 1);
          break;
      }
      for (int i = used; i < Window; i++) Show(_rows[i], false);
    }

    void Row(int i, string title, string value, bool selected)
    {
      var r = _rows[i];
      Show(r, true);
      _rowTitle[i].text = title ?? "";
      _rowValue[i].text = value ?? "";
      Show(_rowValue[i], !string.IsNullOrEmpty(value));
      Class(r, "menu-row--selected", selected);
    }
  }
}
