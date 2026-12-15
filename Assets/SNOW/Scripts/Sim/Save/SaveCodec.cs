// Snow.Sim save: SaveData <-> file text (W2-11, ARCHITECTURE §6).
// Layout: {schemaVersion, gameVersion, savedUtc?, playSeconds, label?, readIds?, rng, clock, state, crc32}.
// rng = SimRandom.ToJson (seed + every stream), clock = GameClock.ToJson, state = every other public
// GameState field via StateJson (police, customers, raids, dealer, story, saturation, ...).
// crc32 covers the compact JSON of everything else, so a hand-edited or damaged file is caught.
// Deterministic: Save(Load(Save(s))) is byte-identical to Save(s). Load never throws.
using System;
using System.Collections.Generic;
using System.Text;

namespace Snow.Sim.Save
{
  public static class SaveCodec
  {
    const string KeyCrc = "crc32";

    // ---- save -------------------------------------------------------------------------------------

    /// <summary>Wraps the game in an envelope (PlaySeconds from the state).
    /// <paramref name="readIds"/> are the phone's read marks (UiRouter.Reads.ReadIds); copied sorted and unique.</summary>
    public static SaveData Capture(GameState s, string savedUtc = null, string label = null, IReadOnlyList<int> readIds = null) => new SaveData
    {
      State = s,
      SavedUtc = savedUtc,
      Label = label,
      PlaySeconds = s == null || double.IsNaN(s.PlaySeconds) || s.PlaySeconds < 0 ? 0 : (long)Math.Floor(s.PlaySeconds),
      ReadIds = SortedUnique(readIds),
    };

    /// <summary>Sorted, de-duplicated copy, capped at <see cref="SaveData.MaxReadIds"/> (highest ids kept).</summary>
    static List<int> SortedUnique(IEnumerable<int> ids)
    {
      var l = new List<int>();
      if (ids == null) return l;
      l.AddRange(ids);
      l.Sort();
      int w = 0;
      for (int i = 0; i < l.Count; i++) if (w == 0 || l[i] != l[w - 1]) l[w++] = l[i];
      l.RemoveRange(w, l.Count - w);
      if (l.Count > SaveData.MaxReadIds) l.RemoveRange(0, l.Count - SaveData.MaxReadIds);
      return l;
    }

    /// <summary>The file text. Returns null with <paramref name="error"/> if the state cannot be written.</summary>
    public static string Write(SaveData d, out string error, bool pretty = true)
    {
      error = null;
      try
      {
        JsonNode root = ToJson(d, out error);
        if (root == null) return null;
        root.Set(KeyCrc, Crc32.Hex(Encoding.UTF8.GetBytes(root.ToJson())));
        return root.ToJson(pretty);
      }
      catch (Exception e)
      {
        error = "write failed: " + e.GetType().Name + ": " + e.Message;
        return null;
      }
    }

    /// <summary>Envelope without the CRC (the CRC input).</summary>
    static JsonNode ToJson(SaveData d, out string error)
    {
      error = null;
      GameState s = d?.State;
      if (s == null || s.Clock == null || s.Rng == null) { error = "no state, clock or rng"; return null; }
      var sj = new StateJson(typeof(GameClock), typeof(SimRandom));
      JsonNode state = sj.Write(s, typeof(GameState), "state");
      if (sj.Errors.Count > 0) { error = string.Join("; ", sj.Errors); return null; }
      var root = JsonNode.NewObject()
        .Set("schemaVersion", d.SchemaVersion)
        .Set("gameVersion", d.GameVersion);
      if (d.SavedUtc != null) root.Set("savedUtc", d.SavedUtc);
      root.Set("playSeconds", d.PlaySeconds);
      if (d.Label != null) root.Set("label", d.Label);
      // Written only when non-empty, so a save with nothing read is byte-identical to the pre-F5 layout.
      if (d.ReadIds != null && d.ReadIds.Count > 0)
      {
        var ids = JsonNode.NewArray();
        foreach (int id in SortedUnique(d.ReadIds)) ids.Add(JsonNode.From(id));
        root.Set("readIds", ids);
      }
      root.Set("rng", s.Rng.ToJson());
      root.Set("clock", s.Clock.ToJson());
      root.Set("state", state);
      return root;
    }

    // ---- load -------------------------------------------------------------------------------------

    /// <summary>
    /// Parses, checks the CRC, migrates to the current schema and rebuilds the game. Clock units come from
    /// the current tuning (remainder rescaled if the day length changed). Never throws.
    /// </summary>
    public static LoadResult Load(string text, double realSecondsPerDay = GameClock.DefaultRealSecondsPerDay,
                                  int tickHz = FixedTicker.DefaultHz, SaveMigrator migrator = null)
    {
      try { return LoadInner(text, realSecondsPerDay, tickHz, migrator ?? SaveMigrator.Default); }
      catch (Exception e) { return LoadResult.Fail(SaveReason.Invalid, "load failed: " + e.GetType().Name + ": " + e.Message); }
    }

    static LoadResult LoadInner(string text, double daySec, int tickHz, SaveMigrator migrator)
    {
      if (string.IsNullOrWhiteSpace(text)) return LoadResult.Fail(SaveReason.Empty, "no text");
      if (text.Length > SaveData.MaxBytes) return LoadResult.Fail(SaveReason.TooBig, "over " + SaveData.MaxBytes + " chars");
      if (!JsonReader.TryParse(text, JsonReader.DefaultMaxDepth, SaveData.MaxBytes, out JsonNode root, out string perr))
        return LoadResult.Fail(SaveReason.Parse, perr);
      if (!root.IsObject) return LoadResult.Fail(SaveReason.Parse, "root is not an object");

      // CRC over the compact form of every key except crc32 (in file order).
      string crc = root[KeyCrc].AsString();
      if (crc == null) return LoadResult.Fail(SaveReason.Crc, "crc32 missing");
      var body = JsonNode.NewObject();
      for (int i = 0; i < root.Count; i++) if (root.KeyAt(i) != KeyCrc) body.Set(root.KeyAt(i), root.ValueAt(i));
      if (!string.Equals(Crc32.Hex(Encoding.UTF8.GetBytes(body.ToJson())), crc, StringComparison.OrdinalIgnoreCase))
        return LoadResult.Fail(SaveReason.Crc, "crc32 mismatch");

      if (!migrator.TryMigrate(body, out bool migrated, out string reason, out string detail))
        return LoadResult.Fail(reason, detail);

      string serr = CheckStreams(body["rng"]["streams"]);
      if (serr != null) return LoadResult.Fail(SaveReason.Invalid, serr);
      if (!SimRandom.TryFromJson(body["rng"], out SimRandom rng, out string rerr)) return LoadResult.Fail(SaveReason.Invalid, rerr);
      if (!GameClock.TryFromJson(body["clock"], daySec, tickHz, out GameClock clock, out string cerr)) return LoadResult.Fail(SaveReason.Invalid, cerr);
      JsonNode stateNode = body["state"];
      if (!stateNode.IsObject) return LoadResult.Fail(SaveReason.Invalid, "state missing");

      GameState s = GameState.NewGame(rng.Seed, null);
      var sj = new StateJson(typeof(GameClock), typeof(SimRandom));
      sj.Fill(s, stateNode, "state");
      if (sj.Errors.Count > 0) return LoadResult.Fail(SaveReason.Invalid, string.Join("; ", sj.Errors));
      s.Rng = rng;
      s.Clock = clock;
      string verr = Validate(s);
      if (verr != null) return LoadResult.Fail(SaveReason.Invalid, verr);
      int repaired = SaveValidator.Repair(s);

      var d = new SaveData
      {
        SchemaVersion = body["schemaVersion"].AsInt(),
        GameVersion = body["gameVersion"].AsString(),
        SavedUtc = body["savedUtc"].AsString(),
        PlaySeconds = body["playSeconds"].AsLong(),
        Label = body["label"].AsString(),
        State = s,
        ReadIds = ReadIdsFrom(body["readIds"]),
      };
      return new LoadResult { Ok = true, Data = d, Migrated = migrated, Repaired = repaired };
    }

    /// <summary>Read marks from the file: missing (older saves) or malformed gives none; non-integer items are skipped.</summary>
    static List<int> ReadIdsFrom(JsonNode n)
    {
      if (!n.IsArray) return new List<int>();
      var raw = new List<int>(Math.Min(n.Count, SaveData.MaxReadIds * 2));
      for (int i = 0; i < n.Count && raw.Count < SaveData.MaxReadIds * 4; i++)
        if (n[i].IsInteger && n[i].TryGetInt(out int id)) raw.Add(id);
      return SortedUnique(raw);
    }

    /// <summary>Structural checks the game cannot run without. Value clamping/repair is SaveValidator.Repair, run after.</summary>
    static string Validate(GameState s)
    {
      if (s.Seed != s.Rng.Seed) return Err("state.Seed does not match rng seed");
      if (s.Players == null || s.Players.Length != GameState.MaxPlayers) return Err("players: expected " + GameState.MaxPlayers);
      for (int i = 0; i < s.Players.Length; i++)
      {
        PlayerState p = s.Players[i];
        if (p == null || p.Index != i) return Err("players[" + i + "] missing or misnumbered");
        if (!Wallet.IsValid(p.Wallet)) return Err("players[" + i + "].Wallet invalid");
        if (p.Inventory == null || p.Inventory.Packs == null || p.Inventory.LooseCans == null) return Err("players[" + i + "].Inventory missing");
      }
      if (s.World == null || s.World.Flags == null || s.World.Stashes == null) return Err("world missing");
      if (s.Customers == null || !OrderBoard.IsValid(s.Customers, null)) return Err("customers invalid");
      if (s.Police == null || s.Raids == null || s.Dealer == null || s.Story == null || s.Saturation == null || s.Street == null)
        return Err("module state missing");
      return null;
    }

    /// <summary>Most RNG streams a save may name (the defaults plus runtime streams; M1-15 S4-c).</summary>
    public const int MaxRngStreams = 64;

    /// <summary>
    /// M1-15 S4-b/c: every default stream must be in the file (a missing one would silently restart from
    /// (seed, name) and break determinism), and the stream count is capped.
    /// </summary>
    static string CheckStreams(JsonNode streams)
    {
      if (!streams.IsObject) return null; // SimRandom.TryFromJson reports the shape
      if (streams.Count > MaxRngStreams) return Err("rng: " + streams.Count + " streams (max " + MaxRngStreams + ")");
      foreach (string name in RngStreams.Default)
        if (!streams.Has(name)) return Err("rng: default stream '" + name + "' missing");
      return null;
    }

    /// <summary>Developer detail for logs (never shown to the player).</summary>
    static string Err(string detail) => detail;
  }

  /// <summary>CRC-32 (IEEE 802.3, reflected 0xEDB88320), as zip and PNG use.</summary>
  public static class Crc32
  {
    static readonly uint[] Table = Build();

    static uint[] Build()
    {
      var t = new uint[256];
      for (uint i = 0; i < 256; i++)
      {
        uint c = i;
        for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
        t[i] = c;
      }
      return t;
    }

    public static uint Compute(byte[] data)
    {
      uint c = 0xFFFFFFFFu;
      foreach (byte b in data) c = Table[(c ^ b) & 0xFF] ^ (c >> 8);
      return c ^ 0xFFFFFFFFu;
    }

    public static string Hex(byte[] data) => Compute(data).ToString("x8", System.Globalization.CultureInfo.InvariantCulture);
  }
}
