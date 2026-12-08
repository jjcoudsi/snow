// Snow.Sim core: generic access to the content/tuning JSON files by dotted path.
using System;
using System.Collections.Generic;

namespace Snow.Sim
{
  /// <summary>
  /// Holds the parsed data files (products, police, tuning, ...) and answers path lookups such as
  /// <c>"police.escape.hideSec.1"</c> or <c>"products.products.street_cut.bagCost"</c>: the first
  /// segment is the file name, the rest is <see cref="JsonNode.Path"/>. Reads never throw; a miss
  /// returns the default. Keys starting with "_" are comments (see data-schema.md) and are simply
  /// never asked for. Read-only after loading: holds definitions, not game state.
  /// </summary>
  public sealed class Tuning
  {
    readonly List<string> _names = new List<string>();
    readonly List<JsonNode> _roots = new List<JsonNode>();

    /// <summary>File names loaded so far, in load order.</summary>
    public IReadOnlyList<string> Files => _names;

    /// <summary>Parses <paramref name="jsonText"/> (e.g. TextAsset.text) and registers it as <paramref name="fileName"/>.
    /// The root must be a JSON object. Never throws.</summary>
    public bool TryAddFile(string fileName, string jsonText, out string error)
    {
      if (string.IsNullOrEmpty(fileName) || fileName.IndexOf('.') >= 0)
      {
        error = "bad data file name '" + fileName + "'";
        return false;
      }
      if (!JsonReader.TryParse(jsonText, out JsonNode root, out string parseError))
      {
        error = fileName + ".json: " + parseError;
        return false;
      }
      if (!root.IsObject)
      {
        error = fileName + ".json: root must be an object";
        return false;
      }
      AddFile(fileName, root);
      error = null;
      return true;
    }

    /// <summary>Registers an already-parsed root (replaces a file of the same name).</summary>
    public void AddFile(string fileName, JsonNode root)
    {
      if (string.IsNullOrEmpty(fileName)) throw new ArgumentException("file name required", nameof(fileName));
      int i = _names.IndexOf(fileName);
      if (i >= 0) _roots[i] = root ?? JsonNode.Missing;
      else { _names.Add(fileName); _roots.Add(root ?? JsonNode.Missing); }
    }

    public bool HasFile(string fileName) => _names.IndexOf(fileName) >= 0;

    /// <summary>Root object of a file, or Missing.</summary>
    public JsonNode Root(string fileName)
    {
      int i = _names.IndexOf(fileName);
      return i >= 0 ? _roots[i] : JsonNode.Missing;
    }

    /// <summary>"file.a.b.c" → node, or Missing.</summary>
    public JsonNode Get(string path)
    {
      if (string.IsNullOrEmpty(path)) return JsonNode.Missing;
      int dot = path.IndexOf('.');
      if (dot < 0) return Root(path);
      return Root(path.Substring(0, dot)).Path(path.Substring(dot + 1));
    }

    /// <summary>True if the path exists and is not JSON null.</summary>
    public bool Has(string path) => !Get(path).IsNullOrMissing;

    public long Long(string path, long def = 0) => Get(path).AsLong(def);
    public int Int(string path, int def = 0) => Get(path).AsInt(def);
    public double Double(string path, double def = 0) => Get(path).AsDouble(def);
    public float Float(string path, float def = 0) => Get(path).AsFloat(def);
    public bool Bool(string path, bool def = false) => Get(path).AsBool(def);
    public string String(string path, string def = null) => Get(path).AsString(def);

    /// <summary>An "HH:MM" value as minutes after midnight, or def.</summary>
    public int ClockMinutes(string path, int def = 0) =>
      GameClock.TryParseHhMm(Get(path).AsString(), out int m) ? m : def;

    /// <summary>A string array as a list (non-strings skipped); empty when missing.</summary>
    public List<string> StringList(string path)
    {
      var list = new List<string>();
      JsonNode n = Get(path);
      for (int i = 0; i < n.Count; i++)
        if (n[i].TryGetString(out string s)) list.Add(s);
      return list;
    }

    /// <summary>
    /// Strict reader that records every missing or wrong-typed key instead of silently defaulting.
    /// Use it in loaders so a renamed key in the data shows up as an error, not as a 0.
    /// </summary>
    public sealed class Reader
    {
      readonly Tuning _t;
      public readonly List<string> Errors;

      public Reader(Tuning t, List<string> errors)
      {
        _t = t;
        Errors = errors ?? new List<string>();
      }

      public Tuning Tuning => _t;

      void Miss(string path, string what) => Errors.Add(path + ": " + what);

      public long Long(string path, long def = 0)
      {
        if (_t.Get(path).TryGetLong(out long v)) return v;
        Miss(path, "whole number expected");
        return def;
      }

      public int Int(string path, int def = 0)
      {
        if (_t.Get(path).TryGetInt(out int v)) return v;
        Miss(path, "int expected");
        return def;
      }

      public double Double(string path, double def = 0)
      {
        if (_t.Get(path).TryGetDouble(out double v)) return v;
        Miss(path, "number expected");
        return def;
      }

      public float Float(string path, float def = 0) => (float)Double(path, def);

      public bool Bool(string path, bool def = false)
      {
        if (_t.Get(path).TryGetBool(out bool v)) return v;
        Miss(path, "true/false expected");
        return def;
      }

      public string String(string path, string def = null)
      {
        if (_t.Get(path).TryGetString(out string v)) return v;
        Miss(path, "string expected");
        return def;
      }

      public int ClockMinutes(string path, int def = 0)
      {
        if (GameClock.TryParseHhMm(_t.Get(path).AsString(), out int m)) return m;
        Miss(path, "\"HH:MM\" expected");
        return def;
      }

      /// <summary>Optional value: JSON null or missing gives def without an error.</summary>
      public long OptLong(string path, long def)
      {
        JsonNode n = _t.Get(path);
        if (n.IsNullOrMissing) return def;
        if (n.TryGetLong(out long v)) return v;
        Miss(path, "whole number or null expected");
        return def;
      }

      /// <summary>Range check helper: records an error when v is outside [min, max].</summary>
      public double InRange(string path, double v, double min, double max)
      {
        if (v < min || v > max)
          Miss(path, "out of range [" + JsonWriter.FormatDouble(min) + ", " + JsonWriter.FormatDouble(max) + "]: " + JsonWriter.FormatDouble(v));
        return v;
      }
    }
  }
}
