// Snow.Sim save: the envelope of one save file (W2-11, ARCHITECTURE §6).
// Times are sim values only (clock seconds, play seconds); the Sim never reads the wall clock.
// SavedUtc and Label are optional text the Runtime may supply for the slot list.
using System.Collections.Generic;

namespace Snow.Sim.Save
{
  public sealed class SaveData
  {
    /// <summary>Schema of the file layout; bump with a migration step and a fixture.</summary>
    public const int CurrentSchema = 1;
    /// <summary>Build that wrote the save (ProjectSettings bundleVersion).</summary>
    public const string CurrentGameVersion = Snow.Sim.GameVersion.Full;
    /// <summary>Files larger than this are refused before parsing.</summary>
    public const int MaxBytes = 2 * 1024 * 1024;

    public int SchemaVersion = CurrentSchema;
    public string GameVersion = CurrentGameVersion;
    /// <summary>Optional, from the Runtime (ISO 8601). Never read by the Sim.</summary>
    public string SavedUtc;
    /// <summary>Whole real seconds played (copy of GameState.PlaySeconds for the slot list).</summary>
    public long PlaySeconds;
    /// <summary>Optional slot label from the Runtime (already localised).</summary>
    public string Label;
    /// <summary>The game, including clock and RNG streams.</summary>
    public GameState State;
    /// <summary>Phone read marks (inbox message ids, sorted, unique; UiRouter.Reads / PhoneReadMarks.ReadIds).
    /// Optional in the file ("readIds"): a save without it loads with none read (M1-16 F5).</summary>
    public List<int> ReadIds = new List<int>();
    /// <summary>Most read ids a save may carry (the inbox keeps 20; anything past this is dropped on load).</summary>
    public const int MaxReadIds = 256;
  }

  /// <summary>Reason ids a failed load returns (string ids, never shown raw).</summary>
  public static class SaveReason
  {
    public const string Empty = "save.empty";
    public const string TooBig = "save.tooBig";
    public const string Parse = "save.parse";
    public const string Crc = "save.crc";
    public const string Newer = "save.newer";
    public const string Migrate = "save.migrate";
    public const string Invalid = "save.invalid";
    public const string Io = "save.io";
  }

  /// <summary>Result of a load: never an exception.</summary>
  public sealed class LoadResult
  {
    public bool Ok;
    /// <summary>One of <see cref="SaveReason"/> when not Ok.</summary>
    public string ReasonKey;
    /// <summary>Developer detail (logs only).</summary>
    public string Detail;
    public SaveData Data;
    /// <summary>The file was migrated from an older schema.</summary>
    public bool Migrated;
    /// <summary>The main file failed and this came from its .bak (SaveStore).</summary>
    public bool FromBackup;
    /// <summary>Values SaveValidator pulled back into range (0 for a clean file).</summary>
    public int Repaired;

    public static LoadResult Fail(string reason, string detail) => new LoadResult { ReasonKey = reason, Detail = detail };
  }
}
