// M1-18: the pure part of the settings (no UnityEngine, so tests/Snow.Sim.Tests can compile it in).
// What each settings row is (range, step, kind, label id), how a value is read, set, stepped and snapped on a
// SettingsData, how it is shown (a Loc id plus an int), and the binding-override list rules: which actions
// can be rebound, one override per action (removed when it equals the asset default), conflict lookup.
// Ranges and defaults mirror SettingsData.Clamp (Sim/Save/SettingsFile.cs); a test keeps them in step.
using System;
using System.Collections.Generic;
using Snow.Sim.Save;

namespace Snow.Game
{
  /// <summary>Every settings row, in the order of the four tabs (Controls, Audio, Video, Accessibility).</summary>
  public enum SettingId
  {
    Sensitivity, AdsMultiplier, InvertY, SprintMode, CrouchMode, AimMode, Bindings,
    MasterVolume, MusicVolume, SfxVolume, UiVolume, VoiceVolume,
    Fov, UiScale,
    ReduceFlashing, CameraShake, HeadBob, Captions, CaptionSize,
  }

  /// <summary>Slider: a stepped number. Toggle: on/off. Mode: hold/toggle. Choice: a small list. Page: opens a sub-screen.</summary>
  public enum SettingKind { Slider, Toggle, Mode, Choice, Page }

  public readonly struct SettingSpec
  {
    public readonly SettingId Id;
    public readonly SettingKind Kind;
    public readonly string LabelId;
    public readonly float Min, Max, Step, Default;
    /// <summary>Slider shown as a percent of 1 (true) or as a whole number (false, e.g. FOV degrees).</summary>
    public readonly bool Percent;

    public SettingSpec(SettingId id, SettingKind kind, string labelId, float min, float max, float step, float def, bool percent = true)
    { Id = id; Kind = kind; LabelId = labelId; Min = min; Max = max; Step = step; Default = def; Percent = percent; }
  }

  public static class SettingsRules
  {
    static readonly SettingSpec[] Specs =
    {
      new SettingSpec(SettingId.Sensitivity, SettingKind.Slider, "ui.settings.sensitivity", 0.25f, 4f, 0.05f, 1f),
      new SettingSpec(SettingId.AdsMultiplier, SettingKind.Slider, "ui.settings.adsMult", 0.25f, 2f, 0.05f, 1f),
      new SettingSpec(SettingId.InvertY, SettingKind.Toggle, "ui.settings.invertY", 0, 1, 1, 0),
      new SettingSpec(SettingId.SprintMode, SettingKind.Mode, "ui.settings.sprintMode", 0, 1, 1, 1),
      new SettingSpec(SettingId.CrouchMode, SettingKind.Mode, "ui.settings.crouchMode", 0, 1, 1, 1),
      new SettingSpec(SettingId.AimMode, SettingKind.Mode, "ui.settings.aimMode", 0, 1, 1, 1),
      new SettingSpec(SettingId.Bindings, SettingKind.Page, "ui.settings.bindings", 0, 0, 0, 0),
      new SettingSpec(SettingId.MasterVolume, SettingKind.Slider, "ui.settings.vol.master", 0, 1, 0.05f, 1f),
      new SettingSpec(SettingId.MusicVolume, SettingKind.Slider, "ui.settings.vol.music", 0, 1, 0.05f, 0.8f),
      new SettingSpec(SettingId.SfxVolume, SettingKind.Slider, "ui.settings.vol.sfx", 0, 1, 0.05f, 1f),
      new SettingSpec(SettingId.UiVolume, SettingKind.Slider, "ui.settings.vol.ui", 0, 1, 0.05f, 1f),
      new SettingSpec(SettingId.VoiceVolume, SettingKind.Slider, "ui.settings.vol.voice", 0, 1, 0.05f, 1f),
      new SettingSpec(SettingId.Fov, SettingKind.Slider, "ui.settings.fov", 70f, 100f, 1f, 78f, false),
      new SettingSpec(SettingId.UiScale, SettingKind.Slider, "ui.settings.uiScale", 0.8f, 1.5f, 0.05f, 1f),
      new SettingSpec(SettingId.ReduceFlashing, SettingKind.Toggle, "ui.settings.reduceFlash", 0, 1, 1, 0),
      new SettingSpec(SettingId.CameraShake, SettingKind.Slider, "ui.settings.shake", 0, 1, 0.1f, 1f),
      new SettingSpec(SettingId.HeadBob, SettingKind.Slider, "ui.settings.headBob", 0, 1, 0.1f, 1f),
      new SettingSpec(SettingId.Captions, SettingKind.Toggle, "ui.settings.captions", 0, 1, 1, 1),
      new SettingSpec(SettingId.CaptionSize, SettingKind.Choice, "ui.settings.captionSize", 0, 2, 1, 1),
    };

    /// <summary>The rows of each tab, in the order MenuView lists them.</summary>
    public static readonly SettingId[][] Tabs =
    {
      new[] { SettingId.Sensitivity, SettingId.AdsMultiplier, SettingId.InvertY, SettingId.SprintMode, SettingId.CrouchMode, SettingId.AimMode, SettingId.Bindings },
      new[] { SettingId.MasterVolume, SettingId.MusicVolume, SettingId.SfxVolume, SettingId.UiVolume, SettingId.VoiceVolume },
      new[] { SettingId.Fov, SettingId.UiScale },
      new[] { SettingId.ReduceFlashing, SettingId.CameraShake, SettingId.HeadBob, SettingId.Captions, SettingId.CaptionSize },
    };

    static readonly string[] SizeIds = { "ui.settings.size.small", "ui.settings.size.medium", "ui.settings.size.large" };

    public static SettingSpec Spec(SettingId id) => Specs[(int)id];
    public static int Count => Specs.Length;

    /// <summary>The value as a number: sliders as stored, toggles 1/0, modes 1 = hold / 0 = toggle, caption size 0..2.</summary>
    public static float Get(SettingsData d, SettingId id)
    {
      switch (id)
      {
        case SettingId.Sensitivity: return d.MouseSensitivity;
        case SettingId.AdsMultiplier: return d.AdsMultiplier;
        case SettingId.InvertY: return d.InvertY ? 1 : 0;
        case SettingId.SprintMode: return d.HoldSprint ? 1 : 0;
        case SettingId.CrouchMode: return d.HoldCrouch ? 1 : 0;
        case SettingId.AimMode: return d.HoldAim ? 1 : 0;
        case SettingId.MasterVolume: return d.MasterVolume;
        case SettingId.MusicVolume: return d.MusicVolume;
        case SettingId.SfxVolume: return d.SfxVolume;
        case SettingId.UiVolume: return d.UiVolume;
        case SettingId.VoiceVolume: return d.VoiceVolume;
        case SettingId.Fov: return d.Fov;
        case SettingId.UiScale: return d.UiScale;
        case SettingId.ReduceFlashing: return d.ReduceFlashing ? 1 : 0;
        case SettingId.CameraShake: return d.CameraShake;
        case SettingId.HeadBob: return d.HeadBob;
        case SettingId.Captions: return d.Captions ? 1 : 0;
        case SettingId.CaptionSize: return d.CaptionSize;
        default: return 0;
      }
    }

    /// <summary>Clamps and snaps v to the row's range and step, stores it; true if the value changed.</summary>
    public static bool Set(SettingsData d, SettingId id, float v)
    {
      var s = Spec(id);
      if (s.Kind == SettingKind.Page) return false;
      v = Snap(s, v);
      if (Get(d, id) == v) return false;
      bool b = v >= 0.5f;
      switch (id)
      {
        case SettingId.Sensitivity: d.MouseSensitivity = v; break;
        case SettingId.AdsMultiplier: d.AdsMultiplier = v; break;
        case SettingId.InvertY: d.InvertY = b; break;
        case SettingId.SprintMode: d.HoldSprint = b; break;
        case SettingId.CrouchMode: d.HoldCrouch = b; break;
        case SettingId.AimMode: d.HoldAim = b; break;
        case SettingId.MasterVolume: d.MasterVolume = v; break;
        case SettingId.MusicVolume: d.MusicVolume = v; break;
        case SettingId.SfxVolume: d.SfxVolume = v; break;
        case SettingId.UiVolume: d.UiVolume = v; break;
        case SettingId.VoiceVolume: d.VoiceVolume = v; break;
        case SettingId.Fov: d.Fov = v; break;
        case SettingId.UiScale: d.UiScale = v; break;
        case SettingId.ReduceFlashing: d.ReduceFlashing = b; break;
        case SettingId.CameraShake: d.CameraShake = v; break;
        case SettingId.HeadBob: d.HeadBob = v; break;
        case SettingId.Captions: d.Captions = b; break;
        case SettingId.CaptionSize: d.CaptionSize = (int)v; break;
      }
      return true;
    }

    /// <summary>Left/Right on a row: sliders move one step, toggles and modes flip, choices move and stop at the ends.</summary>
    public static bool Step(SettingsData d, SettingId id, int dir)
    {
      if (dir == 0) return false;
      var s = Spec(id);
      switch (s.Kind)
      {
        case SettingKind.Toggle:
        case SettingKind.Mode: return Set(d, id, Get(d, id) >= 0.5f ? 0 : 1);
        case SettingKind.Page: return false;
        default: return Set(d, id, Get(d, id) + Math.Sign(dir) * s.Step);
      }
    }

    /// <summary>Puts one row back to its default.</summary>
    public static bool Reset(SettingsData d, SettingId id) => Set(d, id, Spec(id).Default);

    /// <summary>Clamped to the range, rounded to the step (and to 4 decimals so 0.1 steps compare equal).</summary>
    public static float Snap(SettingSpec s, float v)
    {
      if (float.IsNaN(v) || float.IsInfinity(v)) v = s.Default;
      if (s.Kind == SettingKind.Toggle || s.Kind == SettingKind.Mode) return v >= 0.5f ? 1 : 0;
      if (v < s.Min) v = s.Min;
      if (v > s.Max) v = s.Max;
      if (s.Step > 0) v = s.Min + (float)Math.Round((v - s.Min) / s.Step) * s.Step;
      if (v > s.Max) v = s.Max;
      return (float)Math.Round(v, 4);
    }

    /// <summary>
    /// How to show the value: a Loc id and the int for its {count:int}. Percent sliders give
    /// "ui.settings.percent" (100 = 1.0), FOV gives a plain number, toggles on/off, modes hold/toggle,
    /// caption size small/medium/large. Page rows give null.
    /// </summary>
    public static string ValueId(SettingsData d, SettingId id, out int count)
    {
      var s = Spec(id);
      float v = Get(d, id);
      count = 0;
      switch (s.Kind)
      {
        case SettingKind.Slider:
          if (s.Percent) { count = (int)Math.Round(v * 100); return "ui.settings.percent"; }
          count = (int)Math.Round(v); return "hud.phone.badge";  // plain number until the writer adds ui.settings.degrees
        case SettingKind.Toggle: return v >= 0.5f ? "ui.settings.on" : "ui.settings.off";
        case SettingKind.Mode: return v >= 0.5f ? "ui.settings.hold" : "ui.settings.toggle";
        case SettingKind.Choice: return SizeIds[Math.Max(0, Math.Min(2, (int)v))];
        default: return null;
      }
    }

    // ---- bindings

    /// <summary>
    /// Every action the player can rebind: one per K key (same names, same order as the K enum in SnowInput.cs)
    /// plus Fire and Aim. Look and Scroll are axes and stay fixed.
    /// </summary>
    public static readonly string[] RebindableActions =
    {
      "W", "A", "S", "D", "Shift", "Space", "C", "Ctrl", "E", "F", "R", "Q", "Z", "X", "P", "M", "Tab", "Enter", "Escape",
      "Up", "Down", "Left", "Right", "D1", "D2", "D3", "D4", "D5", "D6", "Fire", "Aim",
    };

    public static bool IsRebindable(string action) => action != null && Array.IndexOf(RebindableActions, action) >= 0;

    /// <summary>Loc id of an action's name on the bindings page ("input.action.E" = "Interact").</summary>
    public static string ActionLabelId(string action) => "input.action." + action;

    /// <summary>The saved override path for the action, or null when it uses the asset default.</summary>
    public static string OverrideFor(List<BindingOverride> list, string action)
    {
      if (list == null) return null;
      for (int i = list.Count - 1; i >= 0; i--) if (list[i].Action == action) return list[i].Path;
      return null;
    }

    /// <summary>One entry per action: replaces any earlier one; a null path or the default path removes it.</summary>
    public static void SetOverride(List<BindingOverride> list, string action, string path, string defaultPath)
    {
      list.RemoveAll(b => b.Action == action);
      if (string.IsNullOrEmpty(path) || SamePath(path, defaultPath)) return;
      list.Add(new BindingOverride { Action = action, Path = path });
    }

    /// <summary>The other rebindable action whose effective path is the same control, or null.</summary>
    public static string FindConflict(string action, string path, Func<string, string> effectivePath)
    {
      if (string.IsNullOrEmpty(path)) return null;
      foreach (var other in RebindableActions)
        if (other != action && SamePath(effectivePath(other), path)) return other;
      return null;
    }

    public static bool SamePath(string a, string b) =>
      !string.IsNullOrEmpty(a) && !string.IsNullOrEmpty(b) && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Maps the action names used in strings ({interact:key}) to the input action whose binding they show.
    /// Unknown names that are themselves action names (E, Fire) pass through; anything else gives null.
    /// </summary>
    public static string ActionForKeyName(string name)
    {
      switch (name)
      {
        case "interact": return "E";
        case "back": return "Escape";
        case "pack": return "F";
        case "phone": return "Tab";
        case "mixDown": return "Z";
        case "mixUp": return "X";
        case "cycleProduct": return "Scroll";
        case "reload": return "R";
        case "jump": return "Space";
        case "crouch": return "C";
        case "sprint": return "Shift";
        case "pause": return "P";
        case "mute": return "M";
        case "confirm": return "Enter";
        case "fire": return "Fire";
        case "aim": return "Aim";
        default: return IsRebindable(name) || name == "Scroll" || name == "Look" ? name : null;  // loc-ok: input action names
      }
    }
  }
}
