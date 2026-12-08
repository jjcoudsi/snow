// Static front door for player-facing text. The Unity side loads Resources/Data/strings/en.json as a
// TextAsset and calls Loc.Load(text); Sim never touches Resources. Holds presentation data only (the
// active string table and its hooks), never game state, so a run or a save is unaffected by it.
//   Loc.Get("ui.pause.title")
//   Loc.Format("hud.clock", args.Clear().Set("day", 3).Set("time", 22 * 60))
//   Loc.KeyNameProvider = action => bindings.GlyphFor(action);   // {interact:key}
// Tests should use LocTable instances directly instead of the shared table.
using System;

namespace Snow.Sim.Text
{
  public static class Loc
  {
    static LocTable _table = LocTable.Parse("{}");

    public static LocTable Table => _table;

    /// <summary>Parses and activates a table. Hooks and the pseudo switch carry over. Throws LocFormatException.</summary>
    public static void Load(string json, string fallbackJson = null)
    {
      var fallback = string.IsNullOrEmpty(fallbackJson) ? null : LocTable.Parse(fallbackJson);
      Use(LocTable.Parse(json, fallback));
    }

    /// <summary>Activates an already parsed table, carrying hooks and the pseudo switch over.</summary>
    public static void Use(LocTable table)
    {
      if (table == null) throw new ArgumentNullException(nameof(table));
      var old = _table;
      table.Pseudo = old.Pseudo;
      if (table.KeyNameProvider == null) table.KeyNameProvider = old.KeyNameProvider;
      if (table.Log == null) table.Log = old.Log;
      _table = table;
    }

    public static bool Pseudo { get => _table.Pseudo; set => _table.Pseudo = value; }
    public static Func<string, string> KeyNameProvider { get => _table.KeyNameProvider; set => _table.KeyNameProvider = value; }
    public static Action<string> Log { get => _table.Log; set => _table.Log = value; }

    public static bool Has(string id) => _table.Has(id);
    public static string Get(string id) => _table.Get(id);
    public static string Format(string id, LocArgs args) => _table.Format(id, args);
    public static string T(string id, LocArgs args = null) => _table.Format(id, args);
    public static string Pick(string baseId, uint roll, LocArgs args = null) => _table.Pick(baseId, roll, args);

    public static string Money(long dollars) => _table.Money(dollars);
    public static string Int(long n) => _table.Int(n);
    public static string Clock(long simMinutes) => _table.Clock(simMinutes);
  }
}
