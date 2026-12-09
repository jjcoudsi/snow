// M1-17: menus as UI Toolkit over the M1-16 MenuModel (GAME_PLAN 11.2, 6.2): main, pause, save/load slots
// (3 manual + 2 autosaves, "Day 2 · 21:40 · $612"), the settings shell (4 tabs; the rows' values belong to
// M1-18, so the shell lists each tab's setting names), and confirm. Disabled rows show their reason.
// Rebuilds only when the model's screen, selection, tab or items changed.
using UnityEngine;
using UnityEngine.UIElements;

namespace Snow.Game
{
  using Snow.Sim.Text;
  using Snow.Sim.UI;
  using static ViewKit;

  public sealed class MenuView
  {
    const int Rows = 9;

    // Settings shell: the setting names per tab (GAME_PLAN 11.2 Settings); values and editing are M1-18.
    static readonly string[][] TabRows =
    {
      new[] { "ui.settings.sensitivity", "ui.settings.adsMult", "ui.settings.invertY", "ui.settings.sprintMode", "ui.settings.crouchMode", "ui.settings.aimMode", "ui.settings.bindings" },
      new[] { "ui.settings.vol.master", "ui.settings.vol.music", "ui.settings.vol.sfx", "ui.settings.vol.ui", "ui.settings.vol.voice" },
      new[] { "ui.settings.fov", "ui.settings.uiScale" },
      new[] { "ui.settings.reduceFlash", "ui.settings.shake", "ui.settings.headBob", "ui.settings.captions", "ui.settings.captionSize" },
    };

    public readonly VisualElement Root;
    readonly LocArgs _args = new LocArgs(4);
    readonly VisualElement _card, _tabsRow;
    readonly Label _title, _hint;
    readonly Label[] _tabs = new Label[MenuModel.SettingsTabs];
    readonly VisualElement[] _rows = new VisualElement[Rows];
    readonly Label[] _rowTitle = new Label[Rows], _rowSub = new Label[Rows];
    int _key = int.MinValue;

    public MenuView()
    {
      Root = El(null, "menu");
      _card = El(Root, "menu-card");
      _title = Txt(_card, "menu-title", null);
      _tabsRow = El(_card, "menu-tabs");
      for (int i = 0; i < _tabs.Length; i++) _tabs[i] = Txt(_tabsRow, null, "menu-tab");
      for (int i = 0; i < Rows; i++)
      {
        var r = El(_card, null, "menu-row");
        _rowTitle[i] = Txt(r, null, "menu-row-title");
        _rowSub[i] = Txt(r, null, "menu-row-sub");
        _rows[i] = r;
      }
      _hint = Txt(_card, "menu-hint", null);
      Root.style.display = DisplayStyle.None;
    }

    public void Invalidate() => _key = int.MinValue;

    public void Tick(MenuModel m)
    {
      bool open = m != null && m.IsOpen;
      Show(Root, open);
      if (!open) return;
      int key = Key(m);
      if (key == _key) return;
      _key = key;
      Rebuild(m);
    }

    static int Key(MenuModel m)
    {
      unchecked
      {
        int h = (int)m.Screen * 7 + m.Sel * 131 + m.Tab * 1031 + (int)m.Mode * 7919 + m.Items.Count * 104729;
        h = h * 31 + (m.ConfirmId != null ? m.ConfirmId.GetHashCode() : 0);
        for (int i = 0; i < m.Items.Count; i++)
        {
          var it = m.Items[i];
          h = h * 31 + (it.LabelId != null ? it.LabelId.GetHashCode() : 0) + (it.Enabled ? 1 : 2);
          h = h * 31 + (it.ReasonId != null ? it.ReasonId.GetHashCode() : 0);
          h = h * 31 + (it.SlotLabel != null ? it.SlotLabel.GetHashCode() : 0);
        }
        return h;
      }
    }

    void Rebuild(MenuModel m)
    {
      int used = 0;
      bool settings = m.Screen == MenuScreen.Settings;
      Show(_tabsRow, settings);
      switch (m.Screen)
      {
        case MenuScreen.Main: _title.text = Loc.Get("ui.title.name"); break;
        case MenuScreen.Pause: _title.text = Loc.Get("ui.pause.title"); break;
        case MenuScreen.Slots: _title.text = Loc.Get(m.Mode == SlotMode.Save ? UiIds.PauseSave : UiIds.PauseLoad); break;
        case MenuScreen.Settings: _title.text = Loc.Get("ui.settings.title"); break;
        // ui.save.overwrite wants the slot number, which MenuModel keeps private (see report)
        case MenuScreen.Confirm: _title.text = Loc.Format(m.ConfirmId, _args.Clear()); break;
      }

      if (settings)
      {
        for (int i = 0; i < _tabs.Length; i++)
        {
          _tabs[i].text = Loc.Get(MenuModel.TabLabelId(i));
          Class(_tabs[i], "menu-tab--selected", i == m.Tab);
        }
        var names = TabRows[Mathf.Clamp(m.Tab, 0, TabRows.Length - 1)];
        for (int i = 0; i < names.Length && used < Rows; i++) Row(used++, Loc.Get(names[i]), null, false, true, true);
      }
      else
      {
        var items = m.Items;
        for (int i = 0; i < items.Count && used < Rows; i++)
        {
          var it = items[i];
          string title;
          if (it.Action == MenuAction.Slot)
          {
            bool isAuto = m.Slot(i).IsAuto; // slot rows are 1:1 with MenuModel.SlotIds
            title = Loc.Format(it.LabelId, _args.Clear().Set("count", isAuto ? 0 : i + 1));
          }
          else title = Loc.Get(it.LabelId);
          string sub = it.Action == MenuAction.Slot && it.SlotLabel != null ? it.SlotLabel : null;
          if (!it.Enabled && it.ReasonId != null) sub = sub != null ? sub + "\n" + Loc.Get(it.ReasonId) : Loc.Get(it.ReasonId);
          Row(used++, title, sub, i == m.Sel, !it.Enabled, false);
        }
      }
      for (int i = used; i < Rows; i++) Show(_rows[i], false);
      Show(_hint, false); // requested: a controls hint id for menus
    }

    void Row(int i, string title, string sub, bool selected, bool disabled, bool isStatic)
    {
      var r = _rows[i];
      Show(r, true);
      _rowTitle[i].text = title ?? "";
      Show(_rowSub[i], !string.IsNullOrEmpty(sub));
      _rowSub[i].text = sub ?? "";
      Class(r, "menu-row--selected", selected);
      Class(r, "menu-row--disabled", disabled && !isStatic);
      Class(r, "menu-row--static", isStatic);
    }
  }
}
