// M1-18 review (accessibility-specialist): extra pure checks on Game/Settings/SettingsRules.cs and the data it
// leans on: bad numbers fall back to defaults, a conflict swap and swap-back leave a clean override list,
// every rebindable action exists in Snow.inputactions (and every button action there is rebindable), every
// label/value id the settings screen shows exists in en.json, and MenuView's hard-coded tab rows stay in step
// with SettingsRules.Tabs.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Snow.Sim.Save;
using Snow.Sim.Tests.Text;

namespace Snow.Sim.Tests.Settings
{
#if SNOW_GAME_SETTINGS
  public class SettingsReviewTests
  {
    static string InputActionsJson() =>
      File.ReadAllText(Path.Combine(LocTestPaths.RepoRoot, "Assets", "SNOW", "Resources", "Input", "Snow.inputactions"));

    [Test]
    public void Snap_turns_nan_and_infinity_into_the_default()
    {
      foreach (Snow.Game.SettingId id in Enum.GetValues(typeof(Snow.Game.SettingId)))
      {
        var s = Snow.Game.SettingsRules.Spec(id);
        if (s.Kind == Snow.Game.SettingKind.Page) continue;
        Assert.AreEqual(Snow.Game.SettingsRules.Snap(s, s.Default), Snow.Game.SettingsRules.Snap(s, float.NaN), id + " NaN");
        Assert.AreEqual(Snow.Game.SettingsRules.Snap(s, s.Default), Snow.Game.SettingsRules.Snap(s, float.PositiveInfinity), id + " +inf");
      }
    }

    [Test]
    public void Every_slider_reaches_both_ends_by_stepping()
    {
      foreach (Snow.Game.SettingId id in Enum.GetValues(typeof(Snow.Game.SettingId)))
      {
        var s = Snow.Game.SettingsRules.Spec(id);
        if (s.Kind != Snow.Game.SettingKind.Slider) continue;
        var d = new SettingsData();
        for (int i = 0; i < 200; i++) Snow.Game.SettingsRules.Step(d, id, -1);
        Assert.AreEqual(s.Min, Snow.Game.SettingsRules.Get(d, id), 1e-4, id + " min");
        for (int i = 0; i < 200; i++) Snow.Game.SettingsRules.Step(d, id, 1);
        Assert.AreEqual(s.Max, Snow.Game.SettingsRules.Get(d, id), 1e-4, id + " max");
      }
    }

    [Test]
    public void Conflict_swap_then_swap_back_leaves_no_overrides()
    {
      // what SettingsController.ResolveConflict(true) does: E takes F's key, F takes E's old key
      var list = new List<BindingOverride>();
      const string e = "<Keyboard>/e", f = "<Keyboard>/f";
      Snow.Game.SettingsRules.SetOverride(list, "E", f, e);
      Snow.Game.SettingsRules.SetOverride(list, "F", e, f);
      Assert.AreEqual(f, Snow.Game.SettingsRules.OverrideFor(list, "E"));
      Assert.AreEqual(e, Snow.Game.SettingsRules.OverrideFor(list, "F"));
      var paths = new Dictionary<string, string> { { "E", f }, { "F", e } };
      Assert.IsNull(Snow.Game.SettingsRules.FindConflict("E", f, a => paths.TryGetValue(a, out var p) ? p : null), "swapped keys no longer clash");
      // swap back
      Snow.Game.SettingsRules.SetOverride(list, "E", e, e);
      Snow.Game.SettingsRules.SetOverride(list, "F", f, f);
      Assert.AreEqual(0, list.Count);
    }

    [Test]
    public void A_hand_edited_file_with_duplicate_overrides_uses_the_last_and_one_set_clears_all()
    {
      var list = new List<BindingOverride>
      {
        new BindingOverride { Action = "E", Path = "<Keyboard>/g" },
        new BindingOverride { Action = "E", Path = "<Keyboard>/h" },
      };
      Assert.AreEqual("<Keyboard>/h", Snow.Game.SettingsRules.OverrideFor(list, "E"));
      Snow.Game.SettingsRules.SetOverride(list, "E", "<Keyboard>/j", "<Keyboard>/e");
      Assert.AreEqual(1, list.Count);
      Assert.IsNull(Snow.Game.SettingsRules.OverrideFor(null, "E"));
    }

    [Test]
    public void Rebindable_actions_match_the_button_actions_in_Snow_inputactions()
    {
      string json = InputActionsJson();
      var buttons = new HashSet<string>();
      foreach (Match m in Regex.Matches(json, "\"name\"\\s*:\\s*\"([^\"]+)\"\\s*,\\s*\"type\"\\s*:\\s*\"Button\""))
        buttons.Add(m.Groups[1].Value);
      Assert.That(buttons.Count, Is.GreaterThan(0), "no Button actions parsed from Snow.inputactions");
      foreach (var a in Snow.Game.SettingsRules.RebindableActions)
      {
        Assert.IsTrue(buttons.Contains(a), a + " is rebindable but not a Button action in Snow.inputactions");
        Assert.That(json, Does.Contain("\"action\": \"" + a + "\"").Or.Contain("\"action\":\"" + a + "\""), a + " has no binding");
      }
      foreach (var b in buttons) Assert.IsTrue(Snow.Game.SettingsRules.IsRebindable(b), b + " is a Button action but cannot be rebound");
    }

    [Test]
    public void Every_key_name_maps_to_a_real_action()
    {
      foreach (var n in new[] { "interact", "back", "pack", "phone", "mixDown", "mixUp", "cycleProduct", "reload", "jump", "crouch", "sprint", "pause", "mute", "confirm", "fire", "aim" })
      {
        string a = Snow.Game.SettingsRules.ActionForKeyName(n);
        Assert.IsNotNull(a, n);
        Assert.IsTrue(Snow.Game.SettingsRules.IsRebindable(a) || a == "Scroll", n + " -> " + a);
      }
    }

    [Test]
    public void Every_id_the_settings_screen_shows_exists_in_en_json()
    {
      string en = LocTestPaths.ReadEnJson();
      var ids = new List<string> { "ui.settings.percent", "ui.settings.on", "ui.settings.off", "ui.settings.hold", "ui.settings.toggle",
        "ui.settings.size.small", "ui.settings.size.medium", "ui.settings.size.large" };
      foreach (Snow.Game.SettingId id in Enum.GetValues(typeof(Snow.Game.SettingId))) ids.Add(Snow.Game.SettingsRules.Spec(id).LabelId);
      foreach (var a in Snow.Game.SettingsRules.RebindableActions) ids.Add(Snow.Game.SettingsRules.ActionLabelId(a));
      foreach (var id in ids) Assert.That(en, Does.Contain("\"" + id + "\""), id + " missing from en.json");
    }

    [Test]
    public void MenuView_tab_rows_match_SettingsRules_Tabs()
    {
      // MenuView keeps its own string table of row labels (TabRows); drift would show the wrong row names.
      string src = File.ReadAllText(Path.Combine(LocTestPaths.ScriptsDir, "Game", "UI", "Views", "MenuView.cs"));
      int start = src.IndexOf("TabRows", StringComparison.Ordinal);
      if (start < 0) Assert.Ignore("MenuView no longer keeps TabRows; it should read SettingsRules.Tabs directly");
      int end = src.IndexOf("};", start, StringComparison.Ordinal);
      var rows = Regex.Matches(src.Substring(start, end - start), "new\\[\\]\\s*\\{([^}]*)\\}");
      Assert.AreEqual(Snow.Game.SettingsRules.Tabs.Length, rows.Count, "tab count");
      for (int t = 0; t < rows.Count; t++)
      {
        var got = new List<string>();
        foreach (Match m in Regex.Matches(rows[t].Groups[1].Value, "\"([^\"]+)\"")) got.Add(m.Groups[1].Value);
        var want = new List<string>();
        foreach (var id in Snow.Game.SettingsRules.Tabs[t]) want.Add(Snow.Game.SettingsRules.Spec(id).LabelId);
        CollectionAssert.AreEqual(want, got, "tab " + t);
      }
    }
  }
#endif
}
