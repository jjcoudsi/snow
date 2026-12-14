// Snow.Sim save (M1-15): settings.json, kept apart from the slots (GAME_PLAN 6.2 / 11.x Settings [M1]).
// Layout: {"schemaVersion":1,"settings":{...SettingsData fields...}}. Same field walker as the save
// state; missing keys keep defaults, unknown keys are ignored, every value is clamped into its range,
// and a missing or damaged file gives defaults (never an exception, never a blocked boot).
// The settings screen and input rebinding (M1-18, Game/Settings) read and write SettingsData.
using System;
using System.Collections.Generic;

namespace Snow.Sim.Save
{
  /// <summary>One rebound action: the input action name and its binding path override.</summary>
  [Serializable]
  public struct BindingOverride
  {
    public string Action;
    public string Path;
  }

  /// <summary>Player settings (GAME_PLAN Settings [M1]). Fractions are 0..1, multipliers as noted.</summary>
  [Serializable]
  public sealed class SettingsData
  {
    public float MouseSensitivity = 1f;   // 0.25..4
    public float AdsMultiplier = 1f;      // 0.25..2
    public bool InvertY;
    public float Fov = 78f;               // 70..100
    public bool HoldSprint = true, HoldCrouch = true, HoldAim = true; // false = toggle
    public float UiScale = 1f;            // 0.8..1.5
    public float MasterVolume = 1f, MusicVolume = 0.8f, SfxVolume = 1f, UiVolume = 1f, VoiceVolume = 1f;
    public bool ReduceFlashing;
    public float CameraShake = 1f;        // 0..1
    public float HeadBob = 1f;            // 0..1
    public bool Captions = true;
    public int CaptionSize = 1;           // 0 small, 1 medium, 2 large
    public string Language = "en";
    public List<BindingOverride> Bindings = new List<BindingOverride>();

    /// <summary>Languages that ship (Resources/Data/strings/&lt;id&gt;.json). Anything else falls back to "en".</summary>
    public static readonly string[] Languages = { "en" };

    public const int MaxBindings = 128;
    public const int MaxTextLength = 256;

    /// <summary>Pulls every value into range; returns how many it changed.</summary>
    public int Clamp()
    {
      int n = 0;
      n += C(ref MouseSensitivity, 0.25f, 4f, 1f);
      n += C(ref AdsMultiplier, 0.25f, 2f, 1f);
      n += C(ref Fov, 70f, 100f, 78f);
      n += C(ref UiScale, 0.8f, 1.5f, 1f);
      n += C(ref MasterVolume, 0f, 1f, 1f); n += C(ref MusicVolume, 0f, 1f, 0.8f); n += C(ref SfxVolume, 0f, 1f, 1f);
      n += C(ref UiVolume, 0f, 1f, 1f); n += C(ref VoiceVolume, 0f, 1f, 1f);
      n += C(ref CameraShake, 0f, 1f, 1f);
      n += C(ref HeadBob, 0f, 1f, 1f);
      if (CaptionSize < 0 || CaptionSize > 2) { CaptionSize = CaptionSize < 0 ? 0 : 2; n++; }
      if (Array.IndexOf(Languages, Language) < 0) { Language = "en"; n++; } // M1-15 S4-a: shipped languages only
      if (Bindings == null) { Bindings = new List<BindingOverride>(); n++; }
      n += Bindings.RemoveAll(b => string.IsNullOrEmpty(b.Action) || b.Action.Length > MaxTextLength || b.Path == null || b.Path.Length > MaxTextLength);
      if (Bindings.Count > MaxBindings) { n += Bindings.Count - MaxBindings; Bindings.RemoveRange(MaxBindings, Bindings.Count - MaxBindings); }
      return n;
    }

    static int C(ref float v, float lo, float hi, float def)
    {
      if (float.IsNaN(v) || float.IsInfinity(v)) { v = def; return 1; }
      if (v < lo) { v = lo; return 1; }
      if (v > hi) { v = hi; return 1; }
      return 0;
    }
  }

  public static class SettingsFile
  {
    public const int CurrentSchema = 1;
    /// <summary>settings.json larger than this is ignored (defaults used).</summary>
    public const int MaxBytes = 64 * 1024;

    public static string Write(SettingsData d)
    {
      d = d ?? new SettingsData();
      var sj = new StateJson();
      JsonNode node = sj.Write(d, typeof(SettingsData), "settings");
      return JsonNode.NewObject().Set("schemaVersion", CurrentSchema).Set("settings", node).ToJson(true);
    }

    /// <summary>
    /// Reads settings text. Always returns usable settings: defaults (ok false, with a detail) when the
    /// text is missing, too big, unparsable, the wrong shape or from a newer build.
    /// </summary>
    public static SettingsData Read(string text, out bool ok, out string detail)
    {
      ok = false; detail = null;
      try
      {
        if (string.IsNullOrWhiteSpace(text)) { detail = "empty"; return new SettingsData(); }
        if (text.Length > MaxBytes) { detail = "too big"; return new SettingsData(); }  // loc-ok: dev detail, logged by SettingsController
        if (!JsonReader.TryParse(text, JsonReader.DefaultMaxDepth, MaxBytes, out JsonNode root, out string perr) || !root.IsObject)
        { detail = perr ?? "root is not an object"; return new SettingsData(); }  // loc-ok: dev detail, logged by SettingsController
        if (!root["schemaVersion"].TryGetInt(out int v) || v < 1 || v > CurrentSchema) { detail = "schema"; return new SettingsData(); }
        JsonNode node = root["settings"];
        if (!node.IsObject) { detail = "settings missing"; return new SettingsData(); }  // loc-ok: dev detail, logged by SettingsController
        var d = new SettingsData();
        var sj = new StateJson();
        sj.Fill(d, node, "settings");
        if (sj.Errors.Count > 0) { detail = string.Join("; ", sj.Errors); return new SettingsData(); }
        int fixedCount = d.Clamp();
        if (fixedCount > 0) detail = fixedCount + " values clamped";  // loc-ok: dev detail, logged by SettingsController
        ok = true;
        return d;
      }
      catch (Exception e)
      {
        detail = e.GetType().Name;
        return new SettingsData();
      }
    }
  }
}
