// Snow.Sim save (M1-15): slot names and file-name rules (GAME_PLAN 6.2, ARCHITECTURE §6).
// Three manual slots and two rolling autosaves; an autosave never writes a manual slot. Slot ids are a
// closed whitelist, so a file name can never come from player or file text (no path traversal).
using System;

namespace Snow.Sim.Save
{
  public static class SaveSlots
  {
    public const string Slot1 = "slot1", Slot2 = "slot2", Slot3 = "slot3";
    public const string AutoA = "auto_a", AutoB = "auto_b";

    /// <summary>Folder under the data root that holds the slots; settings.json sits beside it.</summary>
    public const string Folder = "saves";
    public const string Extension = ".json";
    public const string SettingsFile = "settings.json";

    static readonly string[] ManualIds = { Slot1, Slot2, Slot3 };
    static readonly string[] AutoIds = { AutoA, AutoB };
    static readonly string[] AllIds = { Slot1, Slot2, Slot3, AutoA, AutoB };

    /// <summary>Slot list order: manual slots, then autosaves (copies; callers may not edit them).</summary>
    public static string[] All() => (string[])AllIds.Clone();
    public static string[] Manual() => (string[])ManualIds.Clone();
    public static string[] Auto() => (string[])AutoIds.Clone();

    public static bool IsManual(string id) => Array.IndexOf(ManualIds, id) >= 0;
    public static bool IsAuto(string id) => Array.IndexOf(AutoIds, id) >= 0;
    public static bool IsValid(string id) => id != null && Array.IndexOf(AllIds, id) >= 0;

    /// <summary>"slot1" → "slot1.json"; null for anything not on the whitelist.</summary>
    public static string FileName(string id) => IsValid(id) ? id + Extension : null;

    /// <summary>
    /// Which autosave to overwrite: an empty one first (A before B), else the one written longer ago.
    /// Pass each file's last-write time in any monotonic unit (UTC ticks), or null when it is missing or
    /// unreadable. Ties go to A.
    /// </summary>
    public static string PickAutosave(long? autoAWritten, long? autoBWritten)
    {
      if (!autoAWritten.HasValue) return AutoA;
      if (!autoBWritten.HasValue) return AutoB;
      return autoBWritten.Value < autoAWritten.Value ? AutoB : AutoA;
    }
  }
}
