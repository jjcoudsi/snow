// SNOW save files on disk (W2-11, ARCHITECTURE §6). Plain System.IO, no UnityEngine: the caller passes
// the full path (Application.persistentDataPath/saves/slot1.json). Atomic write: text → "<file>.tmp",
// Flush(true) to disk, then File.Replace(tmp, file, "<file>.bak") (or a move for the first save), so a
// crash mid-save leaves either the old file or the new one, never half of each. Load falls back to .bak.
// Never throws to the game.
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

    /// <summary>Writes atomically. False plus a developer detail on any IO problem.</summary>
    public static bool TryWrite(string path, string text, out string error)
    {
      error = null;
      if (string.IsNullOrEmpty(path) || text == null) { error = "path or text missing"; return false; }
      string tmp = TmpPath(path);
      try
      {
        string dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        byte[] bytes = Utf8NoBom.GetBytes(text);
        using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
        {
          fs.Write(bytes, 0, bytes.Length);
          fs.Flush(true);
        }
        if (File.Exists(path)) File.Replace(tmp, path, BakPath(path), true);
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

    /// <summary>Loads <paramref name="path"/> with <paramref name="decode"/> (usually SaveCodec.Load); if that fails,
    /// tries the .bak. The result says FromBackup; on double failure the main file's reason is returned.</summary>
    public static LoadResult Load(string path, Func<string, LoadResult> decode)
    {
      if (decode == null) return LoadResult.Fail(SaveReason.Invalid, "no decoder");
      LoadResult main = LoadOne(path, decode);
      if (main.Ok) return main;
      LoadResult bak = LoadOne(BakPath(path), decode);
      if (bak.Ok) { bak.FromBackup = true; return bak; }
      return main;
    }

    static LoadResult LoadOne(string path, Func<string, LoadResult> decode)
    {
      if (!TryRead(path, out string text, out string reason, out string error)) return LoadResult.Fail(reason, error);
      try { return decode(text) ?? LoadResult.Fail(SaveReason.Invalid, "decoder returned null"); }
      catch (Exception e) { return LoadResult.Fail(SaveReason.Invalid, "decode threw " + e.GetType().Name); }
    }
  }
}
