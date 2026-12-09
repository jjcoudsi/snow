// M1-18: settings rows and binding-override rules (Game/Settings/SettingsRules.cs, pure C#) plus the
// settings.json round trip of rebinding (Sim/Save/SettingsFile.cs). The SettingsRules tests compile only
// when the csproj links SettingsRules.cs and defines SNOW_GAME_SETTINGS.
using System;
using System.Collections.Generic;
using NUnit.Framework;
using Snow.Sim.Save;

namespace Snow.Sim.Tests.Settings
{
  public class SettingsFileBindingTests
  {
    [Test]
    public void Bindings_and_modes_survive_a_write_and_read()
    {
      var d = new SettingsData { InvertY = true, HoldCrouch = false, HoldAim = false, MouseSensitivity = 1.5f, Fov = 90, ReduceFlashing = true, CameraShake = 0.3f, HeadBob = 0f };
      d.Bindings.Add(new BindingOverride { Action = "E", Path = "<Keyboard>/g" });
      d.Bindings.Add(new BindingOverride { Action = "Fire", Path = "<Mouse>/middleButton" });
      var back = SettingsFile.Read(SettingsFile.Write(d), out bool ok, out string detail);
      Assert.IsTrue(ok, detail);
      Assert.IsTrue(back.InvertY); Assert.IsFalse(back.HoldCrouch); Assert.IsFalse(back.HoldAim); Assert.IsTrue(back.HoldSprint);
      Assert.AreEqual(1.5f, back.MouseSensitivity); Assert.AreEqual(90f, back.Fov);
      Assert.IsTrue(back.ReduceFlashing); Assert.AreEqual(0.3f, back.CameraShake, 1e-5); Assert.AreEqual(0f, back.HeadBob);
      Assert.AreEqual(2, back.Bindings.Count);
      Assert.AreEqual("E", back.Bindings[0].Action); Assert.AreEqual("<Keyboard>/g", back.Bindings[0].Path);
      Assert.AreEqual("<Mouse>/middleButton", back.Bindings[1].Path);
    }

    [Test]
    public void Out_of_range_values_are_clamped_on_read()
    {
      var d = new SettingsData { MouseSensitivity = 9f, Fov = 10f, CameraShake = -1f };
      d.Bindings.Add(new BindingOverride { Action = "", Path = "<Keyboard>/g" });
      var back = SettingsFile.Read(SettingsFile.Write(d), out bool ok, out _);
      Assert.IsTrue(ok);
      Assert.AreEqual(4f, back.MouseSensitivity); Assert.AreEqual(70f, back.Fov); Assert.AreEqual(0f, back.CameraShake);
      Assert.AreEqual(0, back.Bindings.Count);
    }
  }

#if SNOW_GAME_SETTINGS
  public class SettingsRulesTests
  {
    [Test]
    public void Every_row_default_matches_SettingsData()
    {
      var d = new SettingsData();
      foreach (Snow.Game.SettingId id in Enum.GetValues(typeof(Snow.Game.SettingId)))
      {
        var s = Snow.Game.SettingsRules.Spec(id);
        Assert.AreEqual(id, s.Id, "spec order");
        if (s.Kind == Snow.Game.SettingKind.Page) continue;
        Assert.AreEqual(s.Default, Snow.Game.SettingsRules.Get(d, id), 1e-5, id.ToString());
      }
    }

    [Test]
    public void Row_ranges_match_SettingsData_Clamp()
    {
      foreach (Snow.Game.SettingId id in Enum.GetValues(typeof(Snow.Game.SettingId)))
      {
        var s = Snow.Game.SettingsRules.Spec(id);
        if (s.Kind != Snow.Game.SettingKind.Slider) continue;
        var d = new SettingsData();
        Snow.Game.SettingsRules.Set(d, id, s.Max);
        Assert.AreEqual(0, d.Clamp(), id + " max inside SettingsData range");
        Snow.Game.SettingsRules.Set(d, id, s.Min);
        Assert.AreEqual(0, d.Clamp(), id + " min inside SettingsData range");
      }
    }

    [Test]
    public void Tabs_list_every_row_once()
    {
      var seen = new HashSet<Snow.Game.SettingId>();
      foreach (var tab in Snow.Game.SettingsRules.Tabs) foreach (var id in tab) Assert.IsTrue(seen.Add(id), id.ToString());
      Assert.AreEqual(Snow.Game.SettingsRules.Count, seen.Count);
      Assert.AreEqual(4, Snow.Game.SettingsRules.Tabs.Length);
    }

    [Test]
    public void Set_clamps_snaps_and_reports_change()
    {
      var d = new SettingsData();
      Assert.IsTrue(Snow.Game.SettingsRules.Set(d, Snow.Game.SettingId.Sensitivity, 99f));
      Assert.AreEqual(4f, d.MouseSensitivity);
      Assert.IsFalse(Snow.Game.SettingsRules.Set(d, Snow.Game.SettingId.Sensitivity, 4f));
      Snow.Game.SettingsRules.Set(d, Snow.Game.SettingId.Fov, 83.6f);
      Assert.AreEqual(84f, d.Fov);
      Snow.Game.SettingsRules.Set(d, Snow.Game.SettingId.CameraShake, float.NaN);
      Assert.AreEqual(1f, d.CameraShake);
      Snow.Game.SettingsRules.Set(d, Snow.Game.SettingId.CaptionSize, 7);
      Assert.AreEqual(2, d.CaptionSize);
      Assert.IsFalse(Snow.Game.SettingsRules.Set(d, Snow.Game.SettingId.Bindings, 1));
    }

    [Test]
    public void Step_moves_sliders_flips_toggles_and_stops_at_ends()
    {
      var d = new SettingsData();
      for (int i = 0; i < 3; i++) Snow.Game.SettingsRules.Step(d, Snow.Game.SettingId.HeadBob, -1);
      Assert.AreEqual(0.7f, d.HeadBob, 1e-5);
      for (int i = 0; i < 20; i++) Snow.Game.SettingsRules.Step(d, Snow.Game.SettingId.HeadBob, -1);
      Assert.AreEqual(0f, d.HeadBob);
      Assert.IsFalse(Snow.Game.SettingsRules.Step(d, Snow.Game.SettingId.HeadBob, -1));
      Assert.IsTrue(Snow.Game.SettingsRules.Step(d, Snow.Game.SettingId.CrouchMode, 1));
      Assert.IsFalse(d.HoldCrouch);
      Assert.IsTrue(Snow.Game.SettingsRules.Step(d, Snow.Game.SettingId.InvertY, -1));
      Assert.IsTrue(d.InvertY);
      Assert.IsTrue(Snow.Game.SettingsRules.Reset(d, Snow.Game.SettingId.InvertY));
      Assert.IsFalse(d.InvertY);
    }

    [Test]
    public void Value_ids_and_counts()
    {
      var d = new SettingsData { MusicVolume = 0.8f, Fov = 90, HoldAim = false, CaptionSize = 2 };
      Assert.AreEqual("ui.settings.percent", Snow.Game.SettingsRules.ValueId(d, Snow.Game.SettingId.MusicVolume, out int c)); Assert.AreEqual(80, c);
      Assert.AreEqual("hud.phone.badge", Snow.Game.SettingsRules.ValueId(d, Snow.Game.SettingId.Fov, out c)); Assert.AreEqual(90, c);
      Assert.AreEqual("ui.settings.toggle", Snow.Game.SettingsRules.ValueId(d, Snow.Game.SettingId.AimMode, out _));
      Assert.AreEqual("ui.settings.hold", Snow.Game.SettingsRules.ValueId(d, Snow.Game.SettingId.SprintMode, out _));
      Assert.AreEqual("ui.settings.off", Snow.Game.SettingsRules.ValueId(d, Snow.Game.SettingId.ReduceFlashing, out _));
      Assert.AreEqual("ui.settings.size.large", Snow.Game.SettingsRules.ValueId(d, Snow.Game.SettingId.CaptionSize, out _));
      Assert.IsNull(Snow.Game.SettingsRules.ValueId(d, Snow.Game.SettingId.Bindings, out _));
    }

    [Test]
    public void Rebindable_actions_are_every_K_key_plus_fire_and_aim()
    {
      var a = Snow.Game.SettingsRules.RebindableActions;
      Assert.AreEqual(31, a.Length);
      Assert.AreEqual(a.Length, new HashSet<string>(a).Count);
      Assert.Contains("Fire", a); Assert.Contains("Aim", a); Assert.Contains("D6", a);
      Assert.IsFalse(Snow.Game.SettingsRules.IsRebindable("Look"));
      Assert.IsFalse(Snow.Game.SettingsRules.IsRebindable(null));
    }

    [Test]
    public void SetOverride_keeps_one_per_action_and_drops_defaults()
    {
      var list = new List<BindingOverride>();
      Snow.Game.SettingsRules.SetOverride(list, "E", "<Keyboard>/g", "<Keyboard>/e");
      Snow.Game.SettingsRules.SetOverride(list, "E", "<Keyboard>/h", "<Keyboard>/e");
      Assert.AreEqual(1, list.Count);
      Assert.AreEqual("<Keyboard>/h", Snow.Game.SettingsRules.OverrideFor(list, "E"));
      Snow.Game.SettingsRules.SetOverride(list, "E", "<keyboard>/E", "<Keyboard>/e");
      Assert.AreEqual(0, list.Count);
      Assert.IsNull(Snow.Game.SettingsRules.OverrideFor(list, "E"));
      Snow.Game.SettingsRules.SetOverride(list, "R", "<Keyboard>/t", "<Keyboard>/r");
      Snow.Game.SettingsRules.SetOverride(list, "R", null, "<Keyboard>/r");
      Assert.AreEqual(0, list.Count);
    }

    [Test]
    public void FindConflict_names_the_other_action()
    {
      var paths = new Dictionary<string, string> { { "E", "<Keyboard>/e" }, { "F", "<Keyboard>/f" } };
      Func<string, string> eff = a => paths.TryGetValue(a, out var p) ? p : "<Keyboard>/none-" + a;
      Assert.AreEqual("F", Snow.Game.SettingsRules.FindConflict("E", "<Keyboard>/F", eff));
      Assert.IsNull(Snow.Game.SettingsRules.FindConflict("E", "<Keyboard>/e", eff));
      Assert.IsNull(Snow.Game.SettingsRules.FindConflict("E", "<Keyboard>/k", eff));
      Assert.IsNull(Snow.Game.SettingsRules.FindConflict("E", null, eff));
    }

    [Test]
    public void Key_names_in_strings_map_to_actions()
    {
      Assert.AreEqual("E", Snow.Game.SettingsRules.ActionForKeyName("interact"));
      Assert.AreEqual("Escape", Snow.Game.SettingsRules.ActionForKeyName("back"));
      Assert.AreEqual("Tab", Snow.Game.SettingsRules.ActionForKeyName("phone"));
      Assert.AreEqual("Fire", Snow.Game.SettingsRules.ActionForKeyName("Fire"));
      Assert.IsNull(Snow.Game.SettingsRules.ActionForKeyName("nope"));
    }
  }
#endif
}
