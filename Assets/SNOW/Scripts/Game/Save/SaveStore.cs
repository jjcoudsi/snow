// SNOW save files on disk (W2-11, ARCHITECTURE §6). Plain System.IO, no UnityEngine: the caller passes
// the full path (Application.persistentDataPath/saves/slot1.json). Atomic write: text → "<file>.tmp",
// Flush(true) to disk, then File.Replace(tmp, file, "<file>.bak") (or a move for the first save), so a
// crash mid-save leaves either the old file or the new one, never half of each. Load falls back to .bak.
// Never throws to the game.
// M1-15 path rules: every file lives under one data root (the Runtime passes Application.persistentDataPath):
// <root>/saves/<slot>.json for the whitelisted slot ids, <root>/settings.json beside the folder. Slot ids
// never come from text, and the resolved full path must stay inside the root (no traversal, no other drive).
// Writes are capped at the reader's limit, so the game can never write a file it would refuse to load.
using System;
using System.IO;
using System.Text;
using Snow.Sim.Save;

namespace Snow.Game.Save
{
  public static class SaveStore
  {
    static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);

    public static string TmpPath(string path) => path + ".tmp";
    public static string BakPath(string path) => path + ".bak";
    /// <summary>Where a damaged main file is moved when its .bak is restored (kept for diagnosis, one per slot).</summary>
    public static string CorruptPath(string path) => path + ".corrupt";

    // ---- paths (M1-15) ------------------------------------------------------------------------------

    /// <summary>Full path of a whitelisted slot under dataRoot/saves. False for an unknown slot or a bad root.</summary>
    public static bool TrySlotPath(string dataRoot, string slotId, out string path, out string error)
    {
      path = null;
      string name = SaveSlots.FileName(slotId);
      if (name == null) { error = "unknown slot"; return false; }
      // '/' on every platform: TryUnder refuses backslash (see there); Windows GetFullPath turns '/' into backslash.
      return TryUnder(dataRoot, SaveSlots.Folder + "/" + name, out path, out error);
    }

    /// <summary>dataRoot/settings.json.</summary>
    public static bool TrySettingsPath(string dataRoot, out string path, out string error) =>
      TryUnder(dataRoot, SaveSlots.SettingsFile, out path, out error);

    // Windows compares paths case-insensitively; macOS/Linux compare exactly, so "/data/Snow" never admits "/data/snow".
    static readonly StringComparison PathCompare =
      Path.DirectorySeparatorChar == '\\' ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    /// <summary>Resolves relative under an absolute root and refuses anything that lands outside it.
    /// The relative part may only use '/' as separator: backslash and ':' are refused on every platform. On Windows
    /// they mean separator / drive / alternate data stream; on macOS/Linux they are legal file-name characters,
    /// so "..\\x" would silently become a file literally named "..\\x". One rule everywhere keeps the save layout
    /// identical across platforms and never lets Windows-style escapes through anywhere.</summary>
    public static bool TryUnder(string dataRoot, string relative, out string path, out string error)
    {
      path = null; error = null;
      try
      {
        if (relative != null && (relative.IndexOf('\\') >= 0 || relative.IndexOf(':') >= 0)) { error = "'\\' or ':' in relative path"; return false; }
        // IsPathFullyQualified, not IsPathRooted: "C:" and "\dir" are rooted but resolve against the working directory (M1-15 S4-d)
        if (string.IsNullOrEmpty(dataRoot) || !Path.IsPathFullyQualified(dataRoot)) { error = "data root must be absolute"; return false; }
        if (string.IsNullOrEmpty(relative) || Path.IsPathRooted(relative)) { error = "relative path required"; return false; }
        string root = Path.GetFullPath(dataRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        string full = Path.GetFullPath(Path.Combine(root, relative));
        if (!full.StartsWith(root, PathCompare)) { error = "path escapes the data root"; return false; }
        path = full;
        return true;
      }
      catch (Exception e) when (e is ArgumentException || e is NotSupportedException || e is PathTooLongException || e is System.Security.SecurityException)
      {
        error = "bad path: " + e.GetType().Name;
        return false;
      }
    }

    /// <summary>Last write time (UTC ticks) of a file, or null when missing; feeds SaveSlots.PickAutosave.</summary>
    public static long? LastWriteTicks(string path)
    {
      try { return File.Exists(path) ? File.GetLastWriteTimeUtc(path).Ticks : (long?)null; }
      catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException) { return null; }
    }

    // ---- settings (M1-15) ---------------------------------------------------------------------------

    /// <summary>Reads dataRoot/settings.json; defaults on any problem (detail says why).</summary>
    public static SettingsData LoadSettings(string dataRoot, out string detail)
    {
      if (!TrySettingsPath(dataRoot, out string path, out detail)) return new SettingsData();
      if (!TryRead(path, out string text, out _, out detail, SettingsFile.MaxBytes)) return new SettingsData();
      return SettingsFile.Read(text, out _, out detail);
    }

    public static bool SaveSettings(string dataRoot, SettingsData settings, out string error)
    {
      if (!TrySettingsPath(dataRoot, out string path, out error)) return false;
      return TryWrite(path, SettingsFile.Write(settings), out error, SettingsFile.MaxBytes);
    }

    // ---- files --------------------------------------------------------------------------------------

    /// <summary>Writes atomically. False plus a developer detail on any IO problem.</summary>
    public static bool TryWrite(string path, string text, out string error, int maxBytes = SaveData.MaxBytes)
    {
      error = null;
      if (string.IsNullOrEmpty(path) || text == null) { error = "path or text missing"; return false; }
      string tmp = TmpPath(path);
      try
      {
        byte[] bytes = Utf8NoBom.GetBytes(text);
        if (bytes.Length > maxBytes) { error = "text is " + bytes.Length + " bytes (cap " + maxBytes + ")"; return false; }
        string dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
        {
          fs.Write(bytes, 0, bytes.Length);
          fs.Flush(true);
        }
        if (File.Exists(path))
        {
          // Windows' File.Replace refuses a read-only or locked main file; a POSIX rename ignores both. Probe
          // for write access with an exclusive open first (.NET backs FileShare.None with flock on Unix), so a
          // read-only save or one held by another game instance is kept on every platform.
          using (new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.None)) { }
          File.Replace(tmp, path, BakPath(path), true);
        }
        else File.Move(tmp, path);
        return true;
      }
      catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException || e is System.Security.SecurityException)
      {
        error = "write failed: " + e.GetType().Name + ": " + e.Message;
        try { if (File.Exists(tmp)) File.Delete(tmp); } catch (Exception) { /* best effort */ }
        return false;
      }
    }

    /// <summary>Reads a file up to <paramref name="maxBytes"/>. False plus a reason id on a missing, huge or unreadable file.</summary>
    public static bool TryRead(string path, out string text, out string reason, out string error, int maxBytes = SaveData.MaxBytes)
    {
      text = null; reason = null; error = null;
      try
      {
        var fi = new FileInfo(path);
        if (!fi.Exists) { reason = SaveReason.Io; error = "missing: " + path; return false; }
        if (fi.Length > maxBytes) { reason = SaveReason.TooBig; error = "file is " + fi.Length + " bytes"; return false; }
        text = File.ReadAllText(path, Utf8NoBom);
        return true;
      }
      catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException || e is System.Security.SecurityException)
      {
        reason = SaveReason.Io;
        error = "read failed: " + e.GetType().Name + ": " + e.Message;
        return false;
      }
    }

    /// <summary>Loads <paramref name="path"/> with <paramref name="decode"/> (usually SaveCodec.Load). The result
    /// says FromBackup; on double failure the main file's reason is returned. M1-15 S2-b, by the main file's reason:
    ///   damaged (empty, parse, crc, tooBig, io/missing): load the .bak and restore it over the main file;
    ///   invalid (well-formed but refused, maybe a validator bug in this build): load the .bak, touch nothing;
    ///   newer / migrate (written by another build): refuse, touch nothing, so the newer save survives.</summary>
    public static LoadResult Load(string path, Func<string, LoadResult> decode)
    {
      if (decode == null) return LoadResult.Fail(SaveReason.Invalid, "no decoder");
      LoadResult main = LoadOne(path, decode);
      if (main.Ok) return main;
      if (main.ReasonKey == SaveReason.Newer || main.ReasonKey == SaveReason.Migrate) return main;
      LoadResult bak = LoadOne(BakPath(path), decode);
      if (!bak.Ok) return main;
      bak.FromBackup = true;
      if (main.ReasonKey != SaveReason.Invalid) RestoreFromBak(path);
      return bak;
    }

    /// <summary>A free name for a damaged main file: .corrupt, then .corrupt1 .. .corrupt9; null when all are taken
    /// (the restore is then skipped, so no earlier damaged copy is ever overwritten).</summary>
    static string FreeCorruptPath(string path)
    {
      string c = CorruptPath(path);
      if (!File.Exists(c)) return c;
      for (int i = 1; i <= 9; i++) if (!File.Exists(c + i)) return c + i;
      return null;
    }

    /// <summary>
    /// The main file is damaged and its .bak is good: copy the .bak back over the main file (the damaged
    /// one moves to .corrupt). Without this the next save would rotate the damaged file into .bak and
    /// throw the good backup away. Best effort: a failure here leaves the files as they were.
    /// </summary>
    static void RestoreFromBak(string path)
    {
      string tmp = TmpPath(path);
      try
      {
        string corrupt = File.Exists(path) ? FreeCorruptPath(path) : null;
        if (File.Exists(path) && corrupt == null) return;
        File.Copy(BakPath(path), tmp, true);
        if (File.Exists(path)) File.Replace(tmp, path, corrupt, true);
        else File.Move(tmp, path);
      }
      catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException)
      {
        try { if (File.Exists(tmp)) File.Delete(tmp); } catch (Exception) { /* best effort */ }
      }
    }

    static LoadResult LoadOne(string path, Func<string, LoadResult> decode)
    {
      if (!TryRead(path, out string text, out string reason, out string error)) return LoadResult.Fail(reason, error);
      try { return decode(text) ?? LoadResult.Fail(SaveReason.Invalid, "decoder returned null"); }
      catch (Exception e) { return LoadResult.Fail(SaveReason.Invalid, "decode threw " + e.GetType().Name); }
    }
  }
}
