// Snow.Sim save: schema migrations (W2-11). Each step turns the JSON of schema v into v+1 in place.
// v1 is the first schema, so the default chain is empty; adding v2 = one entry in DefaultSteps plus a
// fixture (tests/fixtures/save_v2.json) and a migration test.
using System;
using System.Collections.Generic;

namespace Snow.Sim.Save
{
  public sealed class SaveMigrator
  {
    /// <summary>Migrates the root JSON from schema N to N+1 in place; returns null or a failure detail.</summary>
    public delegate string Step(JsonNode root);

    /// <summary>Steps keyed by the schema they upgrade FROM. Empty while the current schema is 1.</summary>
    static IReadOnlyDictionary<int, Step> DefaultSteps() => new Dictionary<int, Step>
    {
      // [1] = root => { /* v1 → v2 */ return null; },
    };

    public static readonly SaveMigrator Default = new SaveMigrator(SaveData.CurrentSchema, DefaultSteps());

    public int Current { get; }
    readonly IReadOnlyDictionary<int, Step> _steps;

    public SaveMigrator(int current, IReadOnlyDictionary<int, Step> steps)
    {
      Current = current;
      _steps = steps ?? new Dictionary<int, Step>();
    }

    /// <summary>Brings <paramref name="root"/> to <see cref="Current"/>. Never throws.</summary>
    public bool TryMigrate(JsonNode root, out bool migrated, out string reason, out string detail)
    {
      migrated = false; reason = null; detail = null;
      if (root == null || !root.IsObject) return Fail(SaveReason.Invalid, "root is not an object", out reason, out detail);
      if (!root["schemaVersion"].TryGetInt(out int v) || v < 1) return Fail(SaveReason.Invalid, "bad schemaVersion", out reason, out detail);
      if (v > Current) return Fail(SaveReason.Newer, "schema " + v + " is newer than " + Current, out reason, out detail);
      while (v < Current)
      {
        if (!_steps.TryGetValue(v, out Step step)) return Fail(SaveReason.Migrate, "no step from schema " + v, out reason, out detail);
        string err;
        try { err = step(root); }
        catch (Exception e) { err = e.GetType().Name + ": " + e.Message; }
        if (err != null) return Fail(SaveReason.Migrate, "v" + v + " step failed: " + err, out reason, out detail);
        v++;
        root.Set("schemaVersion", v);
        migrated = true;
      }
      return true;
    }

    /// <summary>Developer detail for logs (never shown to the player).</summary>
    static bool Fail(string reasonKey, string what, out string reason, out string detail)
    {
      reason = reasonKey;
      detail = what;
      return false;
    }
  }
}
