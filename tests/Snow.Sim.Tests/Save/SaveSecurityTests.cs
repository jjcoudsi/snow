#pragma warning disable SYSLIB0050
// M1-15 / W2-11 security review (security-engineer): adversarial and fuzz tests for the save path.
// Threats: slot-id injection and path traversal, oversized / deeply nested JSON, malformed numbers,
// type confusion, nulls where the game needs a collection, partial writes and power loss, corrupt-file
// recovery, settings.json abuse, saving while not calm, IL2CPP stripping, RNG round trip.
// [Ignore("M1-15 Sx ...")] marks a required fix listed in docs/studio/wave3/M1-15.md; remove the Ignore
// once fixed. Every file test uses its own temp dir.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using NUnit.Framework;
using Snow.Game.Save;
using Snow.Sim.Save;
using Snow.Sim.UI;

namespace Snow.Sim.Tests.Save
{
  public class SaveSecurityTests
  {
    static readonly SaveGateInput CalmFrame = new SaveGateInput { Grounded = true };

    // ---- helpers ---------------------------------------------------------------------------------

    static GameState CalmState()
    {
      GameState s = SaveCodecTests.BusyState();
      s.Police.StarLevel = 0; s.Police.Wanted = false; s.Police.Searching = false; s.Police.Cops.Clear();
      s.Police.StopCopId = -1;
      s.Raids.Active = null;
      s.Player(0).Stars = 0;
      return s;
    }

    static string Save(GameState s)
    {
      string text = SaveCodec.Write(SaveCodec.Capture(s), out string err);
      Assert.That(err, Is.Null);
      return text;
    }

    static JsonNode Parse(string text) => JsonReader.ParseOrNull(text);

    /// <summary>Recomputes crc32 the way the codec does (a deliberate hand edit, not damage).</summary>
    static string Resign(JsonNode root)
    {
      var body = JsonNode.NewObject();
      for (int i = 0; i < root.Count; i++) if (root.KeyAt(i) != "crc32") body.Set(root.KeyAt(i), root.ValueAt(i));
      body.Set("crc32", Crc32.Hex(Encoding.UTF8.GetBytes(body.ToJson())));
      return body.ToJson(true);
    }

    /// <summary>Every node under <paramref name="n"/> with its path ("state.Players[0].Wallet").</summary>
    static void Walk(JsonNode n, string path, List<(string path, JsonNode node)> into)
    {
      into.Add((path, n));
      if (n.IsObject) for (int i = 0; i < n.Count; i++) Walk(n.ValueAt(i), path + "." + n.KeyAt(i), into);
      else if (n.IsArray) for (int i = 0; i < n.Count; i++) Walk(n[i], path + "[" + i + "]", into);
    }

    /// <summary>A deep copy of <paramref name="n"/> with the node at <paramref name="target"/> swapped out.</summary>
    static JsonNode With(JsonNode n, string path, string target, Func<JsonNode, JsonNode> swap)
    {
      if (path == target) return swap(n);
      if (n.IsObject)
      {
        var o = JsonNode.NewObject();
        for (int i = 0; i < n.Count; i++) o.Set(n.KeyAt(i), With(n.ValueAt(i), path + "." + n.KeyAt(i), target, swap));
        return o;
      }
      if (n.IsArray)
      {
        var a = JsonNode.NewArray();
        for (int i = 0; i < n.Count; i++) a.Add(With(n[i], path + "[" + i + "]", target, swap));
        return a;
      }
      return n;
    }

    static List<(string path, JsonNode node)> StateNodes(JsonNode root)
    {
      var all = new List<(string, JsonNode)>();
      Walk(root["state"], "state", all);
      return all;
    }

    /// <summary>
    /// What a loaded state must never hold, whatever the file said: a null list/array, a null element in
    /// a list of objects, a NaN or infinite float/double, an enum value with no name.
    /// </summary>
    static List<string> Hazards(object root)
    {
      var bad = new List<string>();
      var seen = new HashSet<object>(ReferenceEqualityComparer.Instance);
      void Visit(object v, Type t, string path, int depth)
      {
        if (depth > 40 || bad.Count > 20) return;
        if (t == typeof(GameClock) || t == typeof(SimRandom) || t == typeof(string)) return;
        if (t == typeof(float)) { float f = (float)v; if (float.IsNaN(f) || float.IsInfinity(f)) bad.Add(path + " = " + f); return; }
        if (t == typeof(double)) { double d = (double)v; if (double.IsNaN(d) || double.IsInfinity(d)) bad.Add(path + " = " + d); return; }
        if (t == typeof(V2)) { var p = (V2)v; Visit(p.X, typeof(float), path + ".X", depth); Visit(p.Z, typeof(float), path + ".Z", depth); return; }
        if (t == typeof(V3)) { var p = (V3)v; Visit(p.X, typeof(float), path + ".X", depth); Visit(p.Y, typeof(float), path + ".Y", depth); Visit(p.Z, typeof(float), path + ".Z", depth); return; }
        if (t.IsEnum)
        {
          if (!t.IsDefined(typeof(FlagsAttribute), false) && !Enum.IsDefined(t, v)) bad.Add(path + " = undefined " + t.Name + " " + Convert.ToInt64(v));
          return;
        }
        if (t.IsPrimitive) return;
        bool coll = t.IsArray || (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(List<>));
        if (v == null) { if (coll) bad.Add(path + " = null collection"); return; }
        if (!t.IsValueType && !seen.Add(v)) return;
        if (coll)
        {
          Type et = t.IsArray ? t.GetElementType() : t.GetGenericArguments()[0];
          int i = 0;
          foreach (object item in (IEnumerable)v)
          {
            if (item == null && et != typeof(string)) bad.Add(path + "[" + i + "] = null element");
            else Visit(item, et, path + "[" + i + "]", depth + 1);
            i++;
          }
          return;
        }
        foreach (FieldInfo f in t.GetFields(BindingFlags.Public | BindingFlags.Instance))
          if (!f.IsNotSerialized) Visit(f.GetValue(v), f.FieldType, path + "." + f.Name, depth + 1);
      }
      Visit(root, root.GetType(), "state", 0);
      return bad;
    }

    /// <summary>The load either refuses cleanly or gives a state the game can run: no hazards, and it re-saves.</summary>
    static string Judge(string text)
    {
      LoadResult r;
      try { r = SaveCodec.Load(text); }
      catch (Exception e) { return "Load threw " + e.GetType().Name; }
      if (r == null) return "null result";
      if (!r.Ok) return r.ReasonKey == null ? "failed without a reason" : null;
      List<string> h = Hazards(r.Data.State);
      if (h.Count > 0) return "loaded with " + string.Join(", ", h.Take(3));
      try
      {
        SaveFlow.Calm(r.Data.State, CalmFrame);
        if (SaveCodec.Write(SaveCodec.Capture(r.Data.State), out string err) == null) return "re-save failed: " + err;
      }
      catch (Exception e) { return "after load: " + e.GetType().Name + " " + e.Message; }
      return null;
    }

    static void AssertAll(List<string> failures, string what)
    {
      Assert.That(failures, Is.Empty, what + ": " + failures.Count + " cases, e.g.\n  " + string.Join("\n  ", failures.Take(12)));
    }

    // ---- slot ids and paths ----------------------------------------------------------------------

    static readonly string[] HostileIds =
    {
      null, "", " ", "slot4", "SLOT1", "Slot1", "slot1 ", " slot1", "slot1\0", "slot1.json", "slot1/../slot2",
      "../slot1", "..\\slot1", "../../settings", "saves/slot1", "C:\\Windows\\win", "C:slot1", "/etc/passwd",
      "\\\\server\\share\\x", "auto_c", "auto_a\n", "slot\u0031\u200b", "slot\uff11", "settings", "con", "nul", "slot1:ads",
    };

    [Test]
    public void HostileSlotIdsNeverBecomeAPath()
    {
      string root = Path.Combine(Path.GetTempPath(), "snow-sec-root");
      foreach (string id in HostileIds)
      {
        Assert.That(SaveSlots.IsValid(id), Is.False, Show(id));
        Assert.That(SaveSlots.FileName(id), Is.Null, Show(id));
        Assert.That(SaveStore.TrySlotPath(root, id, out string p, out string e), Is.False, Show(id));
        Assert.That((p, e != null), Is.EqualTo(((string)null, true)), Show(id));
        SaveAttempt a = SaveFlow.TryBuild(CalmState(), id, SaveKind.Manual, CalmFrame);
        Assert.That((a.Ok, a.ReasonId, a.Text), Is.EqualTo((false, SaveFlow.ReasonBadSlot, (string)null)), Show(id));
      }
    }

    static string Show(string id) => id == null ? "<null>" : "\"" + string.Concat(id.Select(c => c < 0x20 || c > 0x7e ? "\\u" + ((int)c).ToString("x4") : c.ToString())) + "\"";

    [Test]
    public void EveryWhitelistedSlotResolvesInsideSavesUnderTheRoot()
    {
      string root = Path.Combine(Path.GetTempPath(), "snow-sec-root");
      string saves = Path.GetFullPath(Path.Combine(root, SaveSlots.Folder)) + Path.DirectorySeparatorChar;
      foreach (string id in SaveSlots.All())
      {
        Assert.That(SaveStore.TrySlotPath(root + Path.DirectorySeparatorChar + Path.DirectorySeparatorChar, id, out string p, out _), Is.True, id);
        Assert.That(p, Does.StartWith(saves));
        Assert.That(Path.GetFileName(p), Is.EqualTo(id + ".json"));
      }
    }

    [TestCase("..\\x")]
    [TestCase("../x")]
    [TestCase("saves/../../x")]
    [TestCase("saves\\..\\..\\..\\Windows\\x")]
    [TestCase("C:x")]
    [TestCase("C:\\x")]
    [TestCase("/x")]
    [TestCase("\\x")]
    [TestCase("\\\\server\\share\\x")]
    [TestCase("")]
    [TestCase(null)]
    public void TryUnderRefusesEscapes(string relative)
    {
      string root = Path.Combine(Path.GetTempPath(), "snow-sec-root");
      Assert.That(SaveStore.TryUnder(root, relative, out string p, out string e), Is.False, relative + " -> " + p);
      Assert.That(e, Is.Not.Null);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("relative\\root")]
    [TestCase("C:", Ignore = "M1-15 S4-d: a drive-relative root (\"C:\") passes Path.IsPathRooted and resolves to the process working directory; use Path.IsPathFullyQualified")]
    public void TryUnderRefusesABadRoot(string root)
    {
      Assert.That(SaveStore.TryUnder(root, "settings.json", out string p, out _), Is.False, root + " -> " + p);
    }

    [Test]
    public void ARootThatIsAPrefixOfASiblingCannotReachTheSibling()
    {
      // "C:\data" must not accept "C:\data2\x" (prefix check needs the trailing separator).
      string root = Path.Combine(Path.GetTempPath(), "snowdata");
      Assert.That(SaveStore.TryUnder(root, "..\\snowdata2\\x", out _, out _), Is.False);
      Assert.That(SaveStore.TryUnder(root, "../snowdata2/x", out _, out _), Is.False);
    }

    // ---- oversized and deeply nested JSON --------------------------------------------------------

    [TestCase(65)]
    [TestCase(10_000)]
    [TestCase(1_000_000)]
    public void DeepNestingIsRefusedWithoutBlowingTheStack(int depth)
    {
      string arr = new string('[', depth) + new string(']', depth);
      string obj = string.Concat(Enumerable.Repeat("{\"a\":", depth)) + "1" + new string('}', depth);
      foreach (string text in new[] { arr, obj })
      {
        if (text.Length > SaveData.MaxBytes)
          Assert.That(SaveCodec.Load(text).ReasonKey, Is.EqualTo(SaveReason.TooBig));
        else
          Assert.That(SaveCodec.Load(text).ReasonKey, Is.EqualTo(SaveReason.Parse));
        SettingsData d = SettingsFile.Read(text, out bool ok, out _);
        Assert.That(ok, Is.False);
        Assert.That(d.Fov, Is.EqualTo(78f));
      }
    }

    [Test]
    public void NestingInsideTheStateWithAValidCrcIsRefusedByTheWalker()
    {
      // 60 levels parse (limit 64) but the field walker stops at 32: a clean Invalid, not a throw.
      JsonNode root = Parse(Save(CalmState()));
      JsonNode deep = JsonNode.From(1);
      for (int i = 0; i < 58; i++) deep = JsonNode.NewArray().Add(deep);
      root["state"]["Players"][0]["Inventory"].Set("Packs", deep);
      LoadResult r = SaveCodec.Load(Resign(root));
      Assert.That((r.Ok, r.ReasonKey), Is.EqualTo((false, SaveReason.Invalid)), r.Detail);
    }

    [TestCase("[{}]", 3)]
    [TestCase("[0]", 2)]
    [TestCase("[\"\"]", 3)]
    [TestCase("[[]]", 3)]
    public void AMaxSizeFileOfTinyNodesParsesInBoundedTimeAndMemory(string unit, int perItem)
    {
      // Worst case for the tree: 2 MB of the smallest nodes. Must finish fast and stay well under 1 GB.
      string inner = unit.Substring(1, unit.Length - 2);
      int n = (SaveData.MaxBytes - 2) / perItem;
      var sb = new StringBuilder(SaveData.MaxBytes);
      sb.Append('[');
      for (int i = 0; i < n; i++) { if (i > 0) sb.Append(','); sb.Append(inner); }
      sb.Append(']');
      string text = sb.ToString();
      Assume.That(text.Length, Is.LessThanOrEqualTo(SaveData.MaxBytes));
      GC.Collect();
      long before = GC.GetTotalAllocatedBytes(true);
      var sw = Stopwatch.StartNew();
      LoadResult r = SaveCodec.Load(text);
      sw.Stop();
      long mb = (GC.GetTotalAllocatedBytes(true) - before) / (1024 * 1024);
      TestContext.WriteLine(unit + ": " + n + " nodes, " + sw.ElapsedMilliseconds + " ms, " + mb + " MB allocated");
      Assert.That(r.ReasonKey, Is.EqualTo(SaveReason.Parse)); // root is an array
      Assert.That(sw.Elapsed.TotalSeconds, Is.LessThan(5));
      Assert.That(mb, Is.LessThan(1024));
    }

    [Test]
    public void ThousandsOfExtraRngStreamsLoadInBoundedTime()
    {
      // A crafted file within 2 MB can name ~35k RNG streams (each becomes a live generator).
      JsonNode root = Parse(Save(CalmState()));
      JsonNode streams = root["rng"]["streams"];
      string state = streams.ValueAt(0).AsString();
      for (int i = 0; i < 35_000; i++) streams.Set("x" + i.ToString("d6"), state);
      string text = Resign(root);
      Assume.That(Encoding.UTF8.GetByteCount(text), Is.LessThanOrEqualTo(SaveData.MaxBytes));
      var sw = Stopwatch.StartNew();
      LoadResult r = SaveCodec.Load(text);
      sw.Stop();
      TestContext.WriteLine("35k streams: ok=" + r.Ok + " " + sw.ElapsedMilliseconds + " ms");
      Assert.That(sw.Elapsed.TotalSeconds, Is.LessThan(5));
    }

    [Test]
    [Ignore("M1-15 S4-c: unknown RNG stream names are accepted without limit and saved back forever")]
    public void UnknownRngStreamsAreDroppedOrCapped()
    {
      JsonNode root = Parse(Save(CalmState()));
      JsonNode streams = root["rng"]["streams"];
      string state = streams.ValueAt(0).AsString();
      for (int i = 0; i < 1000; i++) streams.Set("junk" + i, state);
      LoadResult r = SaveCodec.Load(Resign(root));
      Assert.That(!r.Ok || r.Data.State.Rng.Names.Count <= 64, Is.True, "streams kept: " + (r.Ok ? r.Data.State.Rng.Names.Count : 0));
    }

    // ---- malformed numbers -----------------------------------------------------------------------

    static LoadResult LoadWithDirty(string literal)
    {
      string text = Save(CalmState());
      JsonNode root = Parse(text);
      string compact = Resign(root);
      // Splice the literal into the compact text so the number reaches the parser exactly as written.
      JsonNode r2 = Parse(compact);
      r2["state"]["Players"][0]["Wallet"].Set("Dirty", JsonNode.From(424242424242L));
      string marked = Resign(r2).Replace("424242424242", literal);
      JsonNode reparsed = Parse(marked);
      return reparsed == null ? SaveCodec.Load(marked) : SaveCodec.Load(Resign(reparsed));
    }

    [TestCase("9223372036854775808", false)]  // long.MaxValue + 1
    [TestCase("-9223372036854775809", false)]
    [TestCase("99999999999999999999999", false)]
    [TestCase("1e19", false)]
    [TestCase("1e400", false)]               // parser: out of range
    [TestCase("-1e400", false)]
    [TestCase("1.5", false)]                 // money has no fractions
    [TestCase("-1", false)]
    [TestCase("-0.0000001", false)]
    [TestCase("1e3", true)]                  // integral double: 1000
    [TestCase("-0", true)]
    [TestCase("0.0", true)]
    public void MalformedMoneyIsRefusedNotWrapped(string literal, bool loads)
    {
      LoadResult r = LoadWithDirty(literal);
      Assert.That(r.Ok, Is.EqualTo(loads), literal + ": " + r.ReasonKey + " " + r.Detail);
      if (r.Ok) Assert.That(r.Data.State.Player(0).Wallet.Dirty, Is.GreaterThanOrEqualTo(0));
    }

    [TestCase("NaN")]
    [TestCase("Infinity")]
    [TestCase("-Infinity")]
    [TestCase("0x10")]
    [TestCase("+1")]
    [TestCase("01")]
    [TestCase("1.")]
    [TestCase(".5")]
    [TestCase("1e")]
    [TestCase("--1")]
    public void NonJsonNumbersAreAParseError(string literal)
    {
      Assert.That(LoadWithDirty(literal).ReasonKey, Is.EqualTo(SaveReason.Parse), literal);
    }

    [Test]
    [Ignore("M1-15 S3-b: money has no upper cap; long.MaxValue dirty loads and Dex's wallet.Dirty + wallet.Clean overflows")]
    public void AbsurdMoneyIsCappedOrRefused()
    {
      foreach (string literal in new[] { "9223372036854775807", "9000000000000000000" })
      {
        LoadResult r = LoadWithDirty(literal);
        Assert.That(!r.Ok || r.Data.State.Player(0).Wallet.Dirty <= 1_000_000_000_000L, Is.True, literal + " loaded as is");
      }
    }

    [Test]
    public void IntFieldOverflowAndFractionsAreRefused()
    {
      foreach (string v in new[] { "2147483648", "-2147483649", "50.5", "1e10" })
      {
        string text = Resign(Parse(Save(CalmState())));
        JsonNode root = Parse(text);
        root["state"]["Players"][0].Set("Health", JsonNode.From(777777L));
        string t2 = Resign(root).Replace("777777", v);
        JsonNode re = Parse(t2);
        Assert.That(SaveCodec.Load(Resign(re)).ReasonKey, Is.EqualTo(SaveReason.Invalid), v);
      }
    }

    [Test]
    [Ignore("M1-15 S3-a: NaN/Infinity reach float and double fields (JSON null → NaN, 1e300 → +Inf after the float cast); only Known/PlaySeconds are repaired")]
    public void NoFloatOrDoubleFieldLoadsNonFinite()
    {
      JsonNode root = Parse(Save(SaveCodecTests.BusyState()));
      var failures = new List<string>();
      foreach (var (path, node) in StateNodes(root))
      {
        if (!node.IsNumber || node.IsInteger) continue;
        foreach (JsonNode bad in new[] { JsonNode.NewNull(), JsonNode.From(1e300), JsonNode.From(-1e300) })
        {
          string why = Judge(Resign(Wrap(With(root["state"], "state", path, _ => bad), root)));
          if (why != null) failures.Add(path + " := " + bad.ToJson() + " -> " + why);
        }
      }
      AssertAll(failures, "non-finite floats");
    }

    // ---- type confusion and nulls ----------------------------------------------------------------

    static JsonNode Wrap(JsonNode stateCopy, JsonNode root)
    {
      var o = JsonNode.NewObject();
      for (int i = 0; i < root.Count; i++) o.Set(root.KeyAt(i), root.KeyAt(i) == "state" ? stateCopy : root.ValueAt(i));
      return o;
    }

    static IEnumerable<JsonNode> Confusions(JsonNode n)
    {
      if (!n.IsString) yield return JsonNode.From("x");
      if (!n.IsNumber) yield return JsonNode.From(7);
      if (!n.IsBool) yield return JsonNode.From(true);
      if (!n.IsArray) yield return JsonNode.NewArray();
      if (!n.IsObject) yield return JsonNode.NewObject();
      if (n.IsNumber) yield return JsonNode.From(0.5);
    }

    [Test]
    public void TypeConfusionAnywhereInTheStateNeverThrows()
    {
      // Every node of a busy save swapped for every other JSON type, CRC re-signed: never a throw, and
      // a load that succeeds re-saves. (Null-safety and NaN are judged separately below.)
      JsonNode root = Parse(Save(SaveCodecTests.BusyState()));
      var failures = new List<string>();
      int cases = 0;
      foreach (var (path, node) in StateNodes(root))
        foreach (JsonNode swap in Confusions(node))
        {
          cases++;
          JsonNode state = With(root["state"], "state", path, _ => swap);
          string text = Resign(Wrap(state, root));
          LoadResult r;
          try { r = SaveCodec.Load(text); }
          catch (Exception e) { failures.Add(path + " := " + swap.ToJson() + " -> threw " + e.GetType().Name); continue; }
          if (!r.Ok) { if (r.ReasonKey == null) failures.Add(path + " -> no reason"); continue; }
          try { if (SaveCodec.Write(SaveCodec.Capture(r.Data.State), out string err) == null) failures.Add(path + " re-save: " + err); }
          catch (Exception e) { failures.Add(path + " re-save threw " + e.GetType().Name); }
        }
      TestContext.WriteLine(cases + " confusions tried");
      Assert.That(cases, Is.GreaterThan(200));
      AssertAll(failures, "type confusion");
    }

    [Test]
    [Ignore("M1-15 S2-a: a null list (e.g. Police.Cops) or a null element in a list loads Ok, then SaveGate/OrderBoard/ticks throw NullReferenceException")]
    public void NullCollectionsAndNullElementsAreRefusedOrRepaired()
    {
      JsonNode root = Parse(Save(SaveCodecTests.BusyState()));
      var failures = new List<string>();
      foreach (var (path, node) in StateNodes(root))
      {
        if (path == "state") continue;
        var swaps = new List<JsonNode>();
        if (node.IsArray) swaps.Add(JsonNode.NewNull());
        if (node.IsArray && node.Count > 0 && node[0].IsObject)
        {
          var withNull = JsonNode.NewArray();
          for (int i = 0; i < node.Count; i++) withNull.Add(node[i]);
          withNull.Add(JsonNode.NewNull());
          swaps.Add(withNull);
        }
        foreach (JsonNode swap in swaps)
        {
          JsonNode state = With(root["state"], "state", path, _ => swap);
          string why = Judge(Resign(Wrap(state, root)));
          if (why != null) failures.Add(path + (swap.IsNull ? " := null" : " += null") + " -> " + why);
        }
      }
      AssertAll(failures, "nulls");
    }

    [Test]
    public void NullPoliceCopsIsAConcreteCrashAfterLoad()
    {
      // Documents S2-a with one concrete case: the file loads "Ok", then the calm check throws.
      JsonNode root = Parse(Save(CalmState()));
      root["state"]["Police"].Set("Cops", JsonNode.NewNull());
      LoadResult r = SaveCodec.Load(Resign(root));
      if (!r.Ok) Assert.Pass("refused: " + r.Detail);
      bool threw = false;
      try { SaveFlow.Calm(r.Data.State, CalmFrame); } catch (NullReferenceException) { threw = true; }
      if (threw) Assert.Warn("S2-a still open: Police.Cops = null loads Ok and SaveFlow.Calm throws NullReferenceException");
    }

    [Test]
    [Ignore("M1-15 S3-c: enum fields accept any integer (Enum.ToObject), e.g. Story.Phase = 99")]
    public void UndefinedEnumValuesAreRefusedOrRepaired()
    {
      JsonNode root = Parse(Save(SaveCodecTests.BusyState()));
      var failures = new List<string>();
      foreach (var (path, node) in StateNodes(root))
      {
        if (!node.IsString) continue;
        // Enum fields are written by name; try the integer forms.
        foreach (long v in new[] { 99L, -1L, int.MaxValue + 1L })
        {
          JsonNode state = With(root["state"], "state", path, _ => JsonNode.From(v));
          string why = Judge(Resign(Wrap(state, root)));
          if (why != null && why.Contains("undefined")) failures.Add(path + " := " + v + " -> " + why);
        }
      }
      AssertAll(failures, "enums");
    }

    [Test]
    public void CleanBusyStateHasNoHazards()
    {
      // Baseline for the hazard checks above: a real save carries none.
      LoadResult r = SaveCodec.Load(Save(SaveCodecTests.BusyState()));
      Assert.That(r.Ok, Is.True, r.Detail);
      Assert.That(Hazards(r.Data.State), Is.Empty);
    }

    [Test]
    public void EnvelopeFieldsWithWrongTypesNeverThrow()
    {
      JsonNode root = Parse(Save(CalmState()));
      var failures = new List<string>();
      for (int i = 0; i < root.Count; i++)
      {
        string key = root.KeyAt(i);
        if (key == "crc32") continue;
        foreach (JsonNode swap in Confusions(root.ValueAt(i)).Append(JsonNode.NewNull()))
        {
          var o = JsonNode.NewObject();
          for (int k = 0; k < root.Count; k++) o.Set(root.KeyAt(k), k == i ? swap : root.ValueAt(k));
          try { LoadResult r = SaveCodec.Load(Resign(o)); if (!r.Ok && r.ReasonKey == null) failures.Add(key + " no reason"); }
          catch (Exception e) { failures.Add(key + " := " + swap.ToJson() + " threw " + e.GetType().Name); }
        }
      }
      AssertAll(failures, "envelope");
    }

    [Test]
    public void HugeLabelIsCappedBeforeTheSlotList()
    {
      // label/savedUtc are free text shown in the slot list; a crafted file can make them 1.9 MB.
      JsonNode root = Parse(Save(CalmState()));
      root.Set("label", new string('W', 1_500_000));
      LoadResult r = SaveCodec.Load(Resign(root));
      if (r.Ok && r.Data.Label != null && r.Data.Label.Length > 256)
        Assert.Warn("A2: a " + r.Data.Label.Length + "-char label loads as is (cap and strip rich text before the slot list)");
    }

    // ---- RNG determinism -------------------------------------------------------------------------

    [Test]
    public void RngRoundTripIsExactForEveryStreamIncludingOnesMadeAtRuntime()
    {
      GameState s = CalmState();
      s.Rng.Stream("m115.extra").NextUInt();
      for (int i = 0; i < 37; i++) s.Rng.Police.NextUInt();
      string a = Save(s);
      GameState l = SaveCodec.Load(a).Data.State;
      Assert.That(l.Rng.Names, Is.EqualTo(s.Rng.Names));
      foreach (string name in s.Rng.Names)
        for (int i = 0; i < 256; i++)
          Assert.That(l.Rng.Stream(name).NextUInt(), Is.EqualTo(s.Rng.Stream(name).NextUInt()), name + " #" + i);
      // and the advanced generators save the same again
      Assert.That(Save(l), Is.EqualTo(Save(s)));
    }

    [Test]
    public void LoadingTheSameFileTwiceGivesTheSameFuture()
    {
      string text = Save(CalmState());
      GameState a = SaveCodec.Load(text).Data.State, b = SaveCodec.Load(text).Data.State;
      foreach (string name in a.Rng.Names)
        for (int i = 0; i < 64; i++) Assert.That(a.Rng.Stream(name).NextUInt(), Is.EqualTo(b.Rng.Stream(name).NextUInt()));
    }

    [TestCase("0000000000000000:0000000000000002")] // even increment
    [TestCase("000000000000000:00000000000000001")]
    [TestCase("zzzzzzzzzzzzzzzz:0000000000000001")]
    [TestCase(" 000000000000000:0000000000000001")]
    [TestCase("")]
    public void BadRngStateIsRefused(string st)
    {
      JsonNode root = Parse(Save(CalmState()));
      JsonNode streams = root["rng"]["streams"];
      streams.Set(streams.KeyAt(0), st);
      Assert.That(SaveCodec.Load(Resign(root)).ReasonKey, Is.EqualTo(SaveReason.Invalid), st);
    }

    [TestCase("123")]
    [TestCase("00000000000000000")]
    [TestCase(" 000000000000001")]
    [TestCase("-00000000000001")]
    public void BadSeedIsRefused(string seed)
    {
      JsonNode root = Parse(Save(CalmState()));
      root["rng"].Set("seed", seed);
      Assert.That(SaveCodec.Load(Resign(root)).ReasonKey, Is.EqualTo(SaveReason.Invalid), seed);
    }

    [Test]
    public void SeedThatDisagreesWithTheStateIsRefused()
    {
      JsonNode root = Parse(Save(CalmState()));
      root["rng"].Set("seed", "0123456789abcdef");
      Assert.That(SaveCodec.Load(Resign(root)).ReasonKey, Is.EqualTo(SaveReason.Invalid));
    }

    [Test]
    [Ignore("M1-15 S4-b: a default RNG stream missing from the file silently restarts from (seed, name), breaking replay determinism")]
    public void MissingDefaultStreamIsRefused()
    {
      JsonNode root = Parse(Save(CalmState()));
      JsonNode streams = root["rng"]["streams"], kept = JsonNode.NewObject();
      for (int i = 1; i < streams.Count; i++) kept.Set(streams.KeyAt(i), streams.ValueAt(i));
      root["rng"].Set("streams", kept);
      Assert.That(SaveCodec.Load(Resign(root)).Ok, Is.False);
    }

    // ---- calm gate -------------------------------------------------------------------------------

    [Test]
    public void NoSaveOrAutosaveWhileNotCalmWhateverTheFrameSays()
    {
      var hot = new List<(string what, Action<GameState> make)>
      {
        ("police stars", s => s.Police.StarLevel = 2),
        ("player stars only", s => s.Player(0).Stars = 1),
        ("searching", s => s.Police.Searching = true),
        ("stop", s => s.Police.StopCopId = 1),
        ("summary screen", s => s.Story.Phase = Snow.Sim.Story.RunPhase.Summary),
        ("run over", s => s.Story.Phase = Snow.Sim.Story.RunPhase.Over),
      };
      foreach (var (what, make) in hot)
      {
        GameState s = CalmState(); make(s);
        foreach (string slot in SaveSlots.All())
        {
          SaveAttempt a = SaveFlow.TryBuild(s, slot, SaveSlots.IsAuto(slot) ? SaveKind.Auto : SaveKind.Manual, CalmFrame);
          Assert.That((a.Ok, a.Text), Is.EqualTo((false, (string)null)), what + " " + slot);
        }
        var policy = new AutosavePolicy();
        policy.OnTrigger(AutosaveTrigger.Sleep, s, CalmFrame);
        Assert.That(policy.OnTrigger(AutosaveTrigger.DealSettled, CalmState().Let(c => { make(c); return c; }), CalmFrame), Is.True, "sleep still pending");
        for (int i = 0; i < 50; i++) Assert.That(policy.TryTake(s, CalmFrame, out _), Is.False, what);
        Assert.That(policy.TryTake(CalmState(), CalmFrame, out string reason), Is.True, what);
        Assert.That(reason, Is.EqualTo("sleep"));
      }
    }

    [Test]
    public void FrameFactsEachBlockTheSave()
    {
      var frames = new[]
      {
        new SaveGateInput { Grounded = true, InSale = true }, new SaveGateInput { Grounded = true, InTalk = true },
        new SaveGateInput { Grounded = true, CallerDialing = true }, new SaveGateInput { Grounded = false },
        new SaveGateInput { Grounded = true, RaidLive = true }, new SaveGateInput { Grounded = true, Busy = true },
      };
      foreach (SaveGateInput f in frames)
        Assert.That(SaveFlow.TryBuild(CalmState(), SaveSlots.AutoA, SaveKind.Auto, f).Ok, Is.False);
    }

    // ---- files: partial writes, power loss, corrupt recovery -------------------------------------

    string _dir;
    [SetUp] public void SetUp() { _dir = Path.Combine(Path.GetTempPath(), "snow-sec-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(_dir); }
    [TearDown]
    public void TearDown()
    {
      try
      {
        foreach (string f in Directory.GetFiles(_dir, "*", SearchOption.AllDirectories)) File.SetAttributes(f, FileAttributes.Normal);
        Directory.Delete(_dir, true);
      }
      catch (Exception) { }
    }

    string Slot => Path.Combine(_dir, "slot1.json");
    static LoadResult Decode(string t) => SaveCodec.Load(t);
    static byte[] Bytes(string p) => File.Exists(p) ? File.ReadAllBytes(p) : null;

    string GoodText(long cash)
    {
      GameState s = CalmState();
      new Wallet(s.Player(0).Wallet, EconomyRules.Legacy()).Earn(cash);
      return Save(s);
    }

    [Test]
    public void CrashBeforeTheRenameLeavesTheOldSave()
    {
      // Power cut after the .tmp was half written: main is untouched and still loads.
      string a = GoodText(1);
      Assert.That(SaveStore.TryWrite(Slot, a, out _), Is.True);
      File.WriteAllText(SaveStore.TmpPath(Slot), GoodText(2).Substring(0, 500));
      LoadResult r = SaveStore.Load(Slot, Decode);
      Assert.That((r.Ok, r.FromBackup), Is.EqualTo((true, false)));
      Assert.That(SaveStore.TryWrite(Slot, GoodText(3), out string err), Is.True, err);
      Assert.That(File.Exists(SaveStore.TmpPath(Slot)), Is.False);
      Assert.That(SaveCodec.Load(File.ReadAllText(SaveStore.BakPath(Slot))).Ok, Is.True, "bak is the old good save");
    }

    [Test]
    public void FirstSaveCrashLeavesOnlyATmpAndLoadIsACleanMiss()
    {
      File.WriteAllText(SaveStore.TmpPath(Slot), GoodText(1));
      LoadResult r = SaveStore.Load(Slot, Decode);
      Assert.That((r.Ok, r.ReasonKey), Is.EqualTo((false, SaveReason.Io)));
      Assert.That(File.Exists(SaveStore.TmpPath(Slot)), Is.True, "load must not delete anything");
    }

    [TestCase(0)]
    [TestCase(1)]
    [TestCase(100)]
    [TestCase(-1)]
    public void TornMainWithAGoodBakRecoversAndKeepsBothCopies(int cut)
    {
      string older = GoodText(10), newer = GoodText(20);
      SaveStore.TryWrite(Slot, older, out _);
      SaveStore.TryWrite(Slot, newer, out _);
      string torn = cut < 0 ? newer.Replace("\"crc32\"", "\"crc33\"") : newer.Substring(0, cut);
      File.WriteAllText(Slot, torn);
      byte[] bak = Bytes(SaveStore.BakPath(Slot));
      LoadResult r = SaveStore.Load(Slot, Decode);
      Assert.That((r.Ok, r.FromBackup), Is.EqualTo((true, true)), r.Detail);
      Assert.That(Bytes(SaveStore.BakPath(Slot)), Is.EqualTo(bak), ".bak untouched");
      Assert.That(Bytes(Slot), Is.EqualTo(bak), "main restored from .bak");
      Assert.That(File.ReadAllText(SaveStore.CorruptPath(Slot)), Is.EqualTo(torn), "damaged file kept");
      // a later save now rotates a GOOD file into .bak
      SaveStore.TryWrite(Slot, GoodText(30), out _);
      Assert.That(SaveCodec.Load(File.ReadAllText(SaveStore.BakPath(Slot))).Ok, Is.True);
    }

    [Test]
    public void BothCopiesBadChangesNothingOnDisk()
    {
      File.WriteAllText(Slot, "{ broken");
      File.WriteAllText(SaveStore.BakPath(Slot), "also broken");
      File.WriteAllText(SaveStore.CorruptPath(Slot), "older evidence");
      var before = Directory.GetFiles(_dir).ToDictionary(f => f, File.ReadAllBytes);
      for (int i = 0; i < 3; i++)
      {
        LoadResult r = SaveStore.Load(Slot, Decode);
        Assert.That((r.Ok, r.ReasonKey), Is.EqualTo((false, SaveReason.Parse)));
      }
      var after = Directory.GetFiles(_dir).ToDictionary(f => f, File.ReadAllBytes);
      Assert.That(after.Keys, Is.EquivalentTo(before.Keys));
      foreach (var kv in before) Assert.That(after[kv.Key], Is.EqualTo(kv.Value), kv.Key);
    }

    [Test]
    public void GoodMainWithABadBakLeavesTheBakAlone()
    {
      SaveStore.TryWrite(Slot, GoodText(1), out _);
      File.WriteAllText(SaveStore.BakPath(Slot), "junk");
      LoadResult r = SaveStore.Load(Slot, Decode);
      Assert.That((r.Ok, r.FromBackup), Is.EqualTo((true, false)));
      Assert.That(File.ReadAllText(SaveStore.BakPath(Slot)), Is.EqualTo("junk"));
      Assert.That(File.Exists(SaveStore.CorruptPath(Slot)), Is.False);
    }

    [Test]
    public void RandomBinaryOnDiskIsACleanFailure()
    {
      var rng = new Random(115);
      for (int i = 0; i < 40; i++)
      {
        var b = new byte[rng.Next(0, 5000)];
        rng.NextBytes(b);
        File.WriteAllBytes(Slot, b);
        LoadResult r = SaveStore.Load(Slot, Decode);
        Assert.That(r.Ok, Is.False);
        Assert.That(r.ReasonKey, Is.Not.Null);
      }
    }

    [Test]
    [Ignore("M1-15 S2-b: a save from a NEWER build fails to load, so SaveStore restores the older .bak over it; the newer file survives only as .corrupt until the next restore overwrites it")]
    public void NewerSchemaMainIsNeverReplacedByTheBak()
    {
      SaveStore.TryWrite(Slot, GoodText(10), out _);
      SaveStore.TryWrite(Slot, GoodText(20), out _);
      JsonNode root = Parse(File.ReadAllText(Slot));
      root.Set("schemaVersion", SaveData.CurrentSchema + 1);
      string newer = Resign(root);
      File.WriteAllText(Slot, newer);
      LoadResult r = SaveStore.Load(Slot, Decode);
      Assert.That(r.Ok && !r.FromBackup ? true : r.ReasonKey == SaveReason.Newer, Is.True, "refuse with save.newer, do not fall back silently");
      Assert.That(File.ReadAllText(Slot), Is.EqualTo(newer), "the newer save must stay in place");
    }

    [Test]
    public void ReadOnlyOrLockedMainFailsTheWriteAndKeepsTheOldSave()
    {
      string a = GoodText(1);
      SaveStore.TryWrite(Slot, a, out _);
      File.SetAttributes(Slot, FileAttributes.ReadOnly);
      bool wrote = SaveStore.TryWrite(Slot, GoodText(2), out string err);
      File.SetAttributes(Slot, FileAttributes.Normal);
      if (wrote) Assert.Warn("read-only main was replaced (platform allows it)");
      else
      {
        Assert.That(err, Is.Not.Null);
        Assert.That(File.ReadAllText(Slot), Is.EqualTo(a));
      }
      Assert.That(File.Exists(SaveStore.TmpPath(Slot)), Is.False, "no .tmp left behind");

      using (new FileStream(Slot, FileMode.Open, FileAccess.Read, FileShare.None))
      {
        Assert.That(SaveStore.TryWrite(Slot, GoodText(3), out err), Is.False);
      }
      Assert.That(SaveCodec.Load(File.ReadAllText(Slot)).Ok, Is.True);
      Assert.That(File.Exists(SaveStore.TmpPath(Slot)), Is.False);
    }

    [Test]
    public void ATmpPathThatIsADirectoryFailsCleanly()
    {
      SaveStore.TryWrite(Slot, GoodText(1), out _);
      Directory.CreateDirectory(SaveStore.TmpPath(Slot));
      Assert.That(SaveStore.TryWrite(Slot, GoodText(2), out string err), Is.False);
      Assert.That(err, Is.Not.Null);
      Assert.That(SaveCodec.Load(File.ReadAllText(Slot)).Ok, Is.True);
    }

    [Test]
    public void FileOverTheCapOnDiskIsRefusedAndFallsBack()
    {
      SaveStore.TryWrite(Slot, GoodText(1), out _);
      SaveStore.TryWrite(Slot, GoodText(2), out _);
      using (var fs = new FileStream(Slot, FileMode.Create)) fs.SetLength(SaveData.MaxBytes + 1L);
      LoadResult r = SaveStore.Load(Slot, Decode);
      Assert.That((r.Ok, r.FromBackup), Is.EqualTo((true, true)));
    }

    // ---- settings.json abuse ---------------------------------------------------------------------

    static string SettingsWith(Action<JsonNode> edit)
    {
      JsonNode root = Parse(SettingsFile.Write(new SettingsData()));
      edit(root["settings"]);
      return root.ToJson();
    }

    [Test]
    public void SettingsExtremesAreClamped()
    {
      string text = SettingsWith(s =>
      {
        s.Set("MouseSensitivity", 1e300); s.Set("Fov", JsonNode.NewNull()); s.Set("UiScale", -1e300);
        s.Set("MasterVolume", 1e-300); s.Set("CaptionSize", int.MaxValue); s.Set("HeadBob", JsonNode.NewNull());
      });
      SettingsData d = SettingsFile.Read(text, out bool ok, out string detail);
      Assert.That(ok, Is.True, detail);
      // 1e300 becomes +Inf after the float cast, and non-finite values fall back to the default.
      Assert.That((d.MouseSensitivity, d.Fov, d.UiScale, d.CaptionSize, d.HeadBob), Is.EqualTo((1f, 78f, 1f, 2, 1f)));
      Assert.That(d.MasterVolume, Is.InRange(0f, 1f));
    }

    [Test]
    public void SettingsBindingFloodIsCappedAndBadEntriesDropped()
    {
      string text = SettingsWith(s =>
      {
        var arr = JsonNode.NewArray();
        for (int i = 0; i < 900; i++) arr.Add(JsonNode.NewObject().Set("Action", "a" + i).Set("Path", "<Keyboard>/k"));
        arr.Add(JsonNode.NewObject().Set("Action", new string('A', 300)).Set("Path", "x"));
        arr.Add(JsonNode.NewObject().Set("Action", JsonNode.NewNull()).Set("Path", "x"));
        s.Set("Bindings", arr);
      });
      Assume.That(text.Length, Is.LessThanOrEqualTo(SettingsFile.MaxBytes));
      SettingsData d = SettingsFile.Read(text, out bool ok, out _);
      Assert.That(ok, Is.True);
      Assert.That(d.Bindings.Count, Is.EqualTo(SettingsData.MaxBindings));
      Assert.That(d.Bindings.All(b => !string.IsNullOrEmpty(b.Action) && b.Action.Length <= SettingsData.MaxTextLength), Is.True);
    }

    [Test]
    public void SettingsWrongShapesGiveDefaultsNeverThrow()
    {
      string[] texts =
      {
        "{\"schemaVersion\":1,\"settings\":[]}", "{\"schemaVersion\":1,\"settings\":{\"Bindings\":{}}}",
        "{\"schemaVersion\":1,\"settings\":{\"Bindings\":[1,2]}}", "{\"schemaVersion\":1,\"settings\":{\"Bindings\":null}}",
        "{\"schemaVersion\":\"1\",\"settings\":{}}", "{\"schemaVersion\":1.5,\"settings\":{}}", "{\"schemaVersion\":2,\"settings\":{}}",
        "{\"schemaVersion\":1,\"settings\":{\"Fov\":NaN}}", "{\"schemaVersion\":1,\"settings\":{\"Fov\":1e999}}",
        "\ufeff{\"schemaVersion\":1,\"settings\":{}}", "{\"schemaVersion\":1,\"settings\":{},\"settings\":{}}",
        "{\"schemaVersion\":1,\"settings\":{\"Language\":12}}", new string(' ', SettingsFile.MaxBytes + 1),
      };
      foreach (string t in texts)
      {
        SettingsData d = null;
        Assert.DoesNotThrow(() => d = SettingsFile.Read(t, out _, out _), t);
        Assert.That(d, Is.Not.Null);
        Assert.That(d.Clamp(), Is.EqualTo(0), "already in range: " + t);
      }
    }

    [Test]
    [Ignore("M1-15 S4-a: Settings.Language accepts any 1-16 char string (\"../../x\"); whitelist it before Loc builds a path from it")]
    public void SettingsLanguageIsWhitelisted()
    {
      foreach (string lang in new[] { "../../x", "..\\en", "en/../../a", "C:x", "en\0", " " })
      {
        SettingsData d = SettingsFile.Read(SettingsWith(s => s.Set("Language", lang)), out _, out _);
        Assert.That(d.Language, Is.EqualTo("en"), Show(lang));
      }
    }

    [Test]
    public void SettingsOnDiskOverTheCapIsIgnored()
    {
      string root = _dir;
      Assert.That(SaveStore.TrySettingsPath(root, out string p, out _), Is.True);
      File.WriteAllText(p, "{\"schemaVersion\":1,\"settings\":{\"Fov\":95}}" + new string(' ', SettingsFile.MaxBytes));
      SettingsData d = SaveStore.LoadSettings(root, out string detail);
      Assert.That(d.Fov, Is.EqualTo(78f));
      Assert.That(detail, Is.Not.Null);
      Assert.That(SaveStore.SaveSettings(root, new SettingsData { Fov = 90 }, out string err), Is.True, err);
      Assert.That(SaveStore.LoadSettings(root, out _).Fov, Is.EqualTo(90f));
    }

    // ---- IL2CPP stripping ------------------------------------------------------------------------

    static IEnumerable<Type> Reachable(Type root)
    {
      var seen = new HashSet<Type>();
      var queue = new Queue<Type>();
      queue.Enqueue(root);
      while (queue.Count > 0)
      {
        Type t = queue.Dequeue();
        if (t.IsArray) { queue.Enqueue(t.GetElementType()); continue; }
        if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(List<>)) { queue.Enqueue(t.GetGenericArguments()[0]); continue; }
        if (t.IsPrimitive || t.IsEnum || t == typeof(string) || t == typeof(GameClock) || t == typeof(SimRandom) || !seen.Add(t)) continue;
        foreach (FieldInfo f in t.GetFields(BindingFlags.Public | BindingFlags.Instance)) if (!f.IsNotSerialized) queue.Enqueue(f.FieldType);
      }
      return seen;
    }

    [Test]
    public void EverySavedTypeLivesInSnowSimWhichLinkXmlPreserves()
    {
      var attr = typeof(SaveCodecTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().First(a => a.Key == "SimSourceDir");
      string sim = attr.Value;
      string link = File.ReadAllText(Path.GetFullPath(Path.Combine(sim, "..", "..", "link.xml")));
      string asmdef = File.ReadAllText(Path.Combine(sim, "Snow.Sim.asmdef"));
      Assert.That(asmdef, Does.Contain("\"name\": \"Snow.Sim\"").Or.Contain("\"name\":\"Snow.Sim\""));
      Assert.That(link, Does.Contain("<assembly fullname=\"Snow.Sim\" preserve=\"all\""));
      var problems = new List<string>();
      foreach (Type root in new[] { typeof(GameState), typeof(SettingsData) })
        foreach (Type t in Reachable(root))
        {
          if (t.Assembly != typeof(GameState).Assembly) problems.Add(t.FullName + " is outside Snow.Sim (link.xml does not cover it)");
          if (t == typeof(V2) || t == typeof(V3)) continue;
          if (!t.IsDefined(typeof(SerializableAttribute), false)) problems.Add(t.FullName + " not [Serializable]");
          if (t.IsAbstract || t.IsInterface || t == typeof(object)) problems.Add(t.FullName + " abstract/interface");
          if (t.IsGenericType) problems.Add(t.FullName + " generic (Dictionary/HashSet are not saved)");
          if (!t.IsValueType && t.GetConstructor(Type.EmptyTypes) == null) problems.Add(t.FullName + " has no public parameterless constructor");
          foreach (PropertyInfo p in t.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            if (p.CanWrite && p.GetSetMethod() != null && p.GetIndexParameters().Length == 0)
              problems.Add(t.FullName + "." + p.Name + " is a settable property (the walker saves fields only, so it is silently lost)");
        }
      AssertAll(problems, "saved types");
    }
  }

  static class SecurityTestExt
  {
    public static TOut Let<TIn, TOut>(this TIn v, Func<TIn, TOut> f) => f(v);
  }
}
