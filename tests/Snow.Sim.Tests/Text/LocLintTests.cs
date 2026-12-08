using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Snow.Sim.Text;

namespace Snow.Sim.Tests.Text
{
  // M1-05 Loc lint (localization-lead). Three checks over Assets/SNOW/Scripts/**/*.cs:
  //  1. Literal player-facing strings (GUI labels/buttons, HUD notes, barks, texts, names) may only go down.
  //     The ratchet is LiteralRatchet below; the M1 exit is 0. Mark a deliberate non-player literal with
  //     a trailing "// loc-ok: <reason>".
  //  2. Every string id referenced in code (Loc.* calls, id constants, event text ids) and in
  //     Resources/Data/*.json values exists in Resources/Data/strings/en.json, and where the code states
  //     its args (inline LocArgs.Set chains, Loc.Get, or a <summary> that quotes the template) the
  //     placeholder names match. Ids already missing when this landed sit in KnownMissing (also a ratchet).
  //  3. en.json ids nothing references are reported (not a failure: text can land before its wiring).
  // Excluded: Sim/Text (the Loc module), Editor/, Game/Debug and Sim/Dev (dev tools), logs and exceptions.
  // The full per-file list, grouped by owner, is docs/studio/wave3/M1-05-lint.md; refresh it from the
  // test output (dotnet test --filter LocLintTests --logger "console;verbosity=detailed").
  public class LocLintTests
  {
    // ---- ratchets ------------------------------------------------------------------------------

    /// <summary>Player-facing literals counted on 2026-12-08. Lower it as code moves to Loc; never raise it.</summary>
    const int LiteralRatchet = 129;

    /// <summary>Ids code references that en.json lacks, as of 2026-12-08 (writer adds them, then delete here).</summary>
    static readonly HashSet<string> KnownMissing = new HashSet<string>(StringComparer.Ordinal)
    {
      "cop.dropIt.a", "cop.patrol.a",                                   // Sim/Police/CopBrain.cs (en.json has cop.3.dropIt.*)
      "note.pikeFiled",                                                 // Sim/Police/Known.cs
      "dex.intro", "dex.payback", "dex.gate",                           // Sim/Story/Opening.cs
      "event.lunch.spotted", "event.lunch.coffee", "event.jackpot.tip", "event.jackpot.grab", "event.frisk.nod", // Sim/Events/StreetEventRules.cs
    };

    // ---- scope -----------------------------------------------------------------------------------

    static bool Excluded(string rel) =>
      rel.StartsWith("Sim/Text/", StringComparison.Ordinal) ||
      rel.StartsWith("Editor/", StringComparison.Ordinal) || rel.Contains("/Editor/") ||
      rel.StartsWith("Game/Debug/", StringComparison.Ordinal) ||
      rel.StartsWith("Sim/Dev/", StringComparison.Ordinal) ||
      rel.StartsWith("Tests/", StringComparison.Ordinal) || rel.Contains("/Tests/");

    static List<string> Files()
    {
      string root = LocTestPaths.ScriptsDir;
      return Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories)
        .Select(f => Path.GetRelativePath(root, f).Replace('\\', '/'))
        .Where(r => !Excluded(r))
        .OrderBy(r => r, StringComparer.Ordinal)
        .ToList();
    }

    static string Read(string rel) => File.ReadAllText(Path.Combine(LocTestPaths.ScriptsDir, rel)).Replace("\r\n", "\n");

    static string DataDir => Path.Combine(LocTestPaths.RepoRoot, "Assets", "SNOW", "Resources", "Data");

    // ---- ownership (ARCHITECTURE §9), so the report can be routed ----------------------------------

    static readonly (string Prefix, string Owner)[] Owners =
    {
      ("SnowConfig.cs", "lead-programmer"), ("SnowTypes.cs", "lead-programmer"), ("Sim/Core/", "lead-programmer"),
      ("Sim/GameState.cs", "lead-programmer"), ("Sim/Defs/", "lead-programmer"),
      ("SnowGame.Hud.cs", "unity-ui-specialist"), ("Game/UI/Views/", "unity-ui-specialist"),
      ("SnowGame.cs", "unity-specialist"), ("SnowGame.Play.cs", "unity-specialist"), ("SnowGame.Feel.cs", "unity-specialist"),
      ("SnowInput.cs", "unity-specialist"), ("Game/Settings/", "unity-specialist"),
      ("Sim/UI/", "ui-programmer"),
      ("Sim/Economy/", "gameplay-programmer"), ("Sim/Product/", "gameplay-programmer"),
      ("Sim/Customers/Regulars.cs", "gameplay-programmer"), ("Sim/Customers/OrderBoard.cs", "gameplay-programmer"),
      ("Sim/Customers/Trust.cs", "gameplay-programmer"), ("Sim/Combat/", "gameplay-programmer"), ("Game/Combat/", "gameplay-programmer"),
      ("Game/Player/", "gameplay-programmer"), ("Game/World/Interactable.cs", "gameplay-programmer"),
      ("Game/World/InteractionSystem.cs", "gameplay-programmer"), ("Game/World/WorldView.cs", "gameplay-programmer"),
      ("Sim/Story/", "gameplay-programmer"),
      ("Sim/Customers/StreetDeal.cs", "ai-programmer"), ("Sim/Customers/Pedestrians.cs", "ai-programmer"),
      ("Sim/Police/", "ai-programmer"), ("Sim/Raids/", "ai-programmer"), ("Game/Police/", "ai-programmer"),
      ("Sim/Nav/", "engine-programmer"), ("Game/World/TownNavMesh.cs", "engine-programmer"), ("Town.cs", "engine-programmer"),
      ("Game/Fx/EffectPool.cs", "engine-programmer"), ("Sim/Save/", "engine-programmer"), ("Game/Save/", "engine-programmer"),
      ("Person.cs", "technical-artist"), ("SnowArt.cs", "technical-artist"), ("Shapes.cs", "technical-artist"),
      ("Game/Fx/MoodDirector.cs", "unity-shader-specialist"),
      ("Sfx.cs", "sound-designer"), ("Game/Audio/", "sound-designer"),
      ("Sim/Events/", "live-ops-designer"),
    };

    public static string OwnerOf(string rel)
    {
      if (rel.StartsWith("Game/UI/", StringComparison.Ordinal) && rel.EndsWith("Presenter.cs", StringComparison.Ordinal)) return "ui-programmer";
      if (rel.StartsWith("Data/", StringComparison.Ordinal)) return "systems-designer";
      foreach (var (p, o) in Owners)
        if (p.EndsWith("/", StringComparison.Ordinal) ? rel.StartsWith(p, StringComparison.Ordinal) : rel == p) return o;
      return "unassigned (lead-programmer assigns)";
    }

    // ---- 1. literal player-facing strings ---------------------------------------------------------

    // Lines that never carry player text: logs, exceptions, engine/resource names, attributes, input names.
    static readonly string[] IgnoredLineMarkers =
    {
      "loc-ok",
      "Debug.", "Log(", "LogWarning(", "LogError(", "Log?.", "Console.", "Trace.",
      "throw ", "Exception(", "error =", "Error", "Fail(", "Err(", "Miss(", "Warn(",
      "new GameObject(", "Shader.Find(", ".Find(", "FindObjectOfType", "FindAnyObjectByType", "GetBuiltinResource",
      "Resources.Load", "[Header(", "[Tooltip(", "[MenuItem(", "[CreateAssetMenu(", "[AddComponentMenu(", "CompareTag(", ".tag ==",
      "Shader.PropertyToID", ".SetFloat(", ".SetColor(", ".SetTexture(", ".SetInt(", ".SetVector(", "EnableKeyword(", "DisableKeyword(",
      "GetKey(", "GetButton(", "GetAxis(", "FindAction(", "nameof(", "PlayerPrefs.", "[Obsolete(", "LayerMask.", "Animator.StringToHash",
      ".name =", "new Material(", "AddVolume(", "errors.Add(", "Errors.Add(",
    };

    // Calls and fields whose string arguments reach the screen.
    static readonly Regex UiContext = new Regex(
      @"\b(Say|AddNote|Note|Label|Wrapped|Button|Toggle|Sign|Prompt|Toast|Bark|Text|TextMsg|Title|Caption|Box|Window|Send)\s*\(|\b(endText|title|sub|text|label|caption|prompt|name|APPS)\s*=",
      RegexOptions.Compiled);

    static readonly Regex TwoWords = new Regex(@"[A-Za-z]{3,} [A-Za-z]{2,}", RegexOptions.Compiled);
    static readonly Regex Word = new Regex(@"[A-Za-z]{2,}", RegexOptions.Compiled);

    public static bool IsPlayerFacing(string text, string line)
    {
      if (text.Length < 2 || text[0] == '#') return false;                                   // hex colours
      foreach (var m in IgnoredLineMarkers) if (line.IndexOf(m, StringComparison.Ordinal) >= 0) return false;
      if (IdShape.IsMatch(text)) return false;                                                // string ids
      if (text.IndexOf(' ') < 0 && (text.IndexOf('/') >= 0 || text.IndexOf('_') >= 0 || text.IndexOf('.') > 0)) return false; // paths, keys
      if (TwoWords.IsMatch(text)) return true;
      return UiContext.IsMatch(line) && Word.IsMatch(text) && char.IsUpper(FirstLetter(text));
    }

    static char FirstLetter(string s)
    {
      foreach (char c in s) if (char.IsLetter(c)) return c;
      return 'a';
    }

    public readonly struct Hit
    {
      public readonly string File; public readonly int Line; public readonly string Text;
      public Hit(string file, int line, string text) { File = file; Line = line; Text = text; }
      public override string ToString() => File + ":" + Line + "  \"" + Text.Replace("\n", "\\n") + "\"";
    }

    public static List<Hit> ScanLiterals()
    {
      var hits = new List<Hit>();
      foreach (var rel in Files())
      {
        string src = Read(rel);
        string[] lines = src.Split('\n');
        foreach (var (line, text) in HardcodedStringRatchetTests.Literals(src))
          if (IsPlayerFacing(text, StatementUpTo(lines, line - 1))) hits.Add(new Hit(rel, line, text));
      }
      return hits;
    }

    // The literal's line plus the earlier lines of the same statement (a log call split over lines).
    static string StatementUpTo(string[] lines, int idx)
    {
      int start = idx;
      while (start > 0 && idx - start < 6)
      {
        string p = lines[start - 1].TrimEnd();
        if (p.Length == 0 || p.EndsWith(";") || p.EndsWith("{") || p.EndsWith("}") || p.TrimStart().StartsWith("//")) break;
        start--;
      }
      return start == idx ? lines[idx] : string.Join("\n", lines, start, idx - start + 1);
    }

    [Test]
    public void PlayerFacingLiteralsDoNotIncrease()
    {
      var hits = ScanLiterals();
      TestContext.WriteLine("player-facing literals: " + hits.Count + " (ratchet " + LiteralRatchet + ")");
      foreach (var g in hits.GroupBy(h => OwnerOf(h.File)).OrderBy(g => g.Key, StringComparer.Ordinal))
      {
        TestContext.WriteLine("## " + g.Key + " (" + g.Count() + ")");
        foreach (var h in g) TestContext.WriteLine("- " + h);
      }
      if (hits.Count > LiteralRatchet)
        Assert.Fail("Player-facing literals went up: " + hits.Count + " > " + LiteralRatchet +
          ". Add the text to Resources/Data/strings/en.json (writer) and use Loc, or mark a non-player literal with // loc-ok: <reason>.\n" +
          string.Join("\n", hits));
      if (hits.Count < LiteralRatchet)
        TestContext.WriteLine("Below the ratchet: lower LiteralRatchet in LocLintTests.cs to " + hits.Count + ".");
    }

    // ---- 2. ids exist, placeholders match ------------------------------------------------------------

    // A whole literal shaped like an id: lower-case namespace, at least one dot, no spaces.
    static readonly Regex IdShape = new Regex(@"^[a-z][A-Za-z0-9]*(\.[A-Za-z0-9_]+)+$", RegexOptions.Compiled);
    // A literal namespace prefix used to build ids at run time ("customer." + id).
    static readonly Regex PrefixShape = new Regex(@"^[a-z][A-Za-z0-9]*(\.[A-Za-z0-9_]+)*\.$", RegexOptions.Compiled);
    // A literal id tail appended to a run-time sender prefix (d.TextPrefix + ".order.").
    static readonly Regex SuffixShape = new Regex(@"^\.[A-Za-z][A-Za-z0-9_]*(\.[A-Za-z0-9_]+)*\.?$", RegexOptions.Compiled);
    // Tuning/JSON key reads that share namespaces with strings ("dex.front.owed"): not string ids.
    static readonly Regex TuningRead = new Regex(
      @"\b(?!Loc\b)\w+\s*\.\s*(Int|Long|Bool|Double|Float|String|StringList|IntList|LongList|ClockMinutes|Bp|Num|Obj|Arr|Has|TryGet\w*)\s*\(\s*$|\[\s*$",
      RegexOptions.Compiled);
    static readonly Regex StartsWithCall = new Regex(@"\.StartsWith\(\s*$", RegexOptions.Compiled);
    static readonly Regex SetArg = new Regex(@"\.Set\(\s*""(\w+)""|\{\s*""(\w+)""\s*,", RegexOptions.Compiled);
    static readonly Regex NoArgCall = new Regex(@"\b(Loc\.Get|NoteId)\(\s*$", RegexOptions.Compiled);
    static readonly Regex SummaryPlaceholder = new Regex(@"\{(\w+)(?::\w+)?(?:,[^}]*)?\}", RegexOptions.Compiled);

    public readonly struct IdRef
    {
      public readonly string File; public readonly int Line; public readonly string Id;
      public readonly HashSet<string> Args;   // names the code supplies, or null when it doesn't say
      public readonly bool NoArgs;            // Loc.Get / NoteId: rendered with no args at all
      public IdRef(string file, int line, string id, HashSet<string> args, bool noArgs) { File = file; Line = line; Id = id; Args = args; NoArgs = noArgs; }
      public string Where => File + ":" + Line;
    }

    static LocTable _table;
    static LocTable Table => _table ??= LocTable.Parse(LocTestPaths.ReadEnJson());

    static HashSet<string> Namespaces() =>
      new HashSet<string>(Table.Ids.Select(id => id.Split('.')[0]), StringComparer.Ordinal);

    static bool Resolves(string id) => Table.Has(id) || Table.VariantCount(id) > 0;

    // Code references: every id-shaped literal in a known namespace, with the args the code states for it.
    public static (List<IdRef> Refs, List<string> Prefixes, List<string> Suffixes) ScanIds()
    {
      var ns = Namespaces();
      var refs = new List<IdRef>();
      var prefixes = new List<string>();
      var suffixes = new List<string>();
      foreach (var rel in Files())
      {
        string src = Read(rel);
        string[] lines = src.Split('\n');
        var summaries = SummaryArgsByLine(lines);
        foreach (var (line, text) in HardcodedStringRatchetTests.Literals(src))
        {
          string lineText = lines[line - 1];
          if (PrefixShape.IsMatch(text) && ns.Contains(text.Split('.')[0])) { prefixes.Add(text); continue; }
          if (SuffixShape.IsMatch(text)) { suffixes.Add(text); continue; }
          if (!IdShape.IsMatch(text) || !ns.Contains(text.Split('.')[0])) continue;
          string before = Before(lineText, text);
          if (before == null || TuningRead.IsMatch(before)) continue;
          if (StartsWithCall.IsMatch(before)) { prefixes.Add(text + "."); continue; }       // id.StartsWith("ui.save.blocked")
          HashSet<string> args = StatementArgs(lines, line - 1);
          if (args == null && summaries.TryGetValue(line, out var perId)) perId.TryGetValue(text, out args);
          refs.Add(new IdRef(rel, line, text, args, NoArgCall.IsMatch(before)));
        }
      }
      return (refs, prefixes, suffixes);
    }

    // Text before the literal on its line (null when the literal spans lines or isn't found verbatim).
    static string Before(string line, string text)
    {
      int i = line.IndexOf("\"" + text + "\"", StringComparison.Ordinal);
      return i < 0 ? null : line.Substring(0, i);
    }

    // Arg names set in the same statement (up to the next ';'), or null when none are.
    static HashSet<string> StatementArgs(string[] lines, int from)
    {
      var sb = new StringBuilder();
      for (int i = from; i < lines.Length && i < from + 6; i++) { sb.Append(lines[i]).Append('\n'); if (lines[i].IndexOf(';') >= 0) break; }
      HashSet<string> set = null;
      foreach (Match m in SetArg.Matches(sb.ToString()))
        (set ??= new HashSet<string>(StringComparer.Ordinal)).Add(m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value);
      return set;
    }

    // "/// <summary>"English {name:type}"</summary>" right above an id constant states its placeholders.
    // With several ids on the line, quoted segments pair with ids in order.
    static Dictionary<int, Dictionary<string, HashSet<string>>> SummaryArgsByLine(string[] lines)
    {
      var result = new Dictionary<int, Dictionary<string, HashSet<string>>>();
      var idLit = new Regex(@"=\s*""([^""]+)""");
      for (int i = 1; i < lines.Length; i++)
      {
        string prev = lines[i - 1].Trim();
        if (!prev.StartsWith("/// <summary>", StringComparison.Ordinal) || !prev.EndsWith("</summary>", StringComparison.Ordinal)) continue;
        if (!SummaryPlaceholder.IsMatch(prev) || prev.IndexOf("Missing", StringComparison.Ordinal) >= 0) continue;
        var ids = idLit.Matches(lines[i]).Select(m => m.Groups[1].Value).Where(t => IdShape.IsMatch(t)).ToList();
        if (ids.Count == 0) continue;
        string body = prev.Substring(13, prev.Length - 13 - 10);
        var quoted = Regex.Matches(body, "\"([^\"]*)\"").Select(m => m.Groups[1].Value).ToList();
        var map = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        if (ids.Count > 1 && quoted.Count == ids.Count)
          for (int k = 0; k < ids.Count; k++) map[ids[k]] = Names(quoted[k]);
        else if (ids.Count == 1)
          map[ids[0]] = Names(body);
        else continue;
        result[i + 1] = map;
      }
      return result;
    }

    static HashSet<string> Names(string s) =>
      new HashSet<string>(SummaryPlaceholder.Matches(s).Select(m => m.Groups[1].Value), StringComparer.Ordinal);

    // Data references: string values (not keys) in Resources/Data/*.json that are en.json-shaped ids.
    public static List<IdRef> ScanDataIds()
    {
      var ns = Namespaces();
      var refs = new List<IdRef>();
      var value = new Regex(@"""([^""\\]+)""(?!\s*:)");
      foreach (var path in Directory.GetFiles(DataDir, "*.json").OrderBy(p => p, StringComparer.Ordinal))
      {
        var lines = File.ReadAllLines(path);
        string rel = "Data/" + Path.GetFileName(path);
        for (int i = 0; i < lines.Length; i++)
          foreach (Match m in value.Matches(lines[i]))
          {
            string t = m.Groups[1].Value;
            if (IdShape.IsMatch(t) && ns.Contains(t.Split('.')[0])) refs.Add(new IdRef(rel, i + 1, t, null, false));
          }
      }
      return refs;
    }

    static List<string> PlaceholderNames(string id)
    {
      string real = Table.Has(id) ? id : id + ".a";
      return Table.Placeholders(real).Select(p => p.Name).Distinct().ToList();
    }

    [Test]
    public void ReferencedIdsExistInEnJson()
    {
      var (refs, _, _) = ScanIds();
      var all = refs.Concat(ScanDataIds()).ToList();
      var missing = all.Where(r => !Resolves(r.Id)).ToList();
      var fresh = missing.Where(r => !KnownMissing.Contains(r.Id)).ToList();
      var stale = KnownMissing.Where(Resolves).OrderBy(s => s, StringComparer.Ordinal).ToList();
      TestContext.WriteLine("id references: " + all.Count + " (" + all.Select(r => r.Id).Distinct().Count() + " distinct); missing from en.json: " +
        missing.Select(r => r.Id).Distinct().Count() + " (known " + KnownMissing.Count + ")");
      foreach (var r in missing) TestContext.WriteLine("- missing " + r.Id + "  " + r.Where + "  [" + OwnerOf(r.File) + "]");
      if (stale.Count > 0) TestContext.WriteLine("Now in en.json, delete from KnownMissing: " + string.Join(", ", stale));
      Assert.That(fresh.Select(r => r.Id + "  " + r.Where), Is.Empty,
        "ids referenced but not in Resources/Data/strings/en.json (ask the writer to add them, or fix the id)");
    }

    [Test]
    public void StatedArgsMatchPlaceholders()
    {
      var (refs, _, _) = ScanIds();
      var bad = new List<string>();
      var extra = new List<string>();
      foreach (var r in refs)
      {
        if (!Resolves(r.Id)) continue;
        var need = PlaceholderNames(r.Id);
        if (r.NoArgs)
        {
          if (need.Count > 0) bad.Add(r.Where + " " + r.Id + ": rendered with no args but needs {" + string.Join("}, {", need) + "}");
          continue;
        }
        if (r.Args == null) continue;
        var lacking = need.Where(n => !r.Args.Contains(n)).ToList();
        if (lacking.Count > 0) bad.Add(r.Where + " " + r.Id + ": code gives {" + string.Join(", ", r.Args.OrderBy(a => a)) + "}, en.json also needs {" + string.Join(", ", lacking) + "}");
        var unused = r.Args.Where(a => !need.Contains(a)).ToList();
        if (unused.Count > 0) extra.Add(r.Where + " " + r.Id + ": en.json does not use {" + string.Join(", ", unused) + "}");
      }
      TestContext.WriteLine("refs with stated args: " + refs.Count(r => r.Args != null || r.NoArgs) + "; placeholder mismatches: " + bad.Count + "; args en.json ignores: " + extra.Count);
      foreach (var e in extra) TestContext.WriteLine("- extra " + e);
      Assert.That(bad, Is.Empty, "placeholders in en.json that the code never supplies (shown raw as {name} in game)");
    }

    // ---- 3. unused ids (report only) ----------------------------------------------------------------

    [Test]
    public void ReportUnusedIds()
    {
      var (refs, prefixes, suffixes) = ScanIds();
      // Regular customers text as "<PrefixOf(id)>.<tail>": customer.skater_jo -> jo.* (Sim/Customers/Regulars.cs).
      var senders = new HashSet<string>(Table.Ids.Where(i => i.StartsWith("customer.", StringComparison.Ordinal))
        .Select(i => { var c = i.Substring(9); int u = c.LastIndexOf('_'); return u >= 0 ? c.Substring(u + 1) : c; }), StringComparer.Ordinal);
      var used = new HashSet<string>(refs.Concat(ScanDataIds()).Select(r => r.Id), StringComparer.Ordinal);
      // Ids the Loc module itself reads, and texts the Sim sends as "<sender>.<suffix>" (RegularDef.PrefixOf).
      var unused = new List<string>();
      foreach (var id in Table.Ids)
      {
        if (id.StartsWith("fmt.", StringComparison.Ordinal) || id.StartsWith("key.", StringComparison.Ordinal)) continue;
        if (used.Contains(id)) continue;
        int dot = id.LastIndexOf('.');
        if (dot > 0 && id.Length - dot == 2 && used.Contains(id.Substring(0, dot))) continue;   // Pick variant .a/.b/...
        if (prefixes.Any(p => id.StartsWith(p, StringComparison.Ordinal))) continue;              // built at run time
        if (senders.Contains(id.Split('.')[0]) && suffixes.Any(x => SuffixCovers(id, x))) continue; // sender prefix + tail
        unused.Add(id);
      }
      TestContext.WriteLine("en.json ids: " + Table.Count + "; not referenced by code or data: " + unused.Count +
        " (dynamic prefixes: " + string.Join(" ", prefixes.Distinct().OrderBy(p => p, StringComparer.Ordinal)) + ")");
      foreach (var g in unused.GroupBy(id => id.Split('.')[0]).OrderBy(g => g.Key, StringComparer.Ordinal))
        TestContext.WriteLine("- " + g.Key + " (" + g.Count() + "): " + string.Join(", ", g));
      Assert.Pass("report only: " + unused.Count + " unused ids");
    }

    static bool SuffixCovers(string id, string suffix)
    {
      if (!suffix.EndsWith(".", StringComparison.Ordinal)) return id.EndsWith(suffix, StringComparison.Ordinal);
      int i = id.IndexOf(suffix, StringComparison.Ordinal);
      return i > 0 && id.IndexOf('.', i + suffix.Length) < 0;
    }

    // ---- self-tests -----------------------------------------------------------------------------------

    [TestCase("GUI.Label(r, \"Paused\");", "Paused", true)]
    [TestCase("Say(\"Dex\", \"Got it\");", "Got it", true)]
    [TestCase("x = \"hostile\";", "hostile", false)]
    [TestCase("go.name = \"Cop\";", "Cop", false)]
    [TestCase("Debug.Log(\"Spawned the cop\");", "Spawned the cop", false)]
    [TestCase("Log?.Invoke(\"Loaded the save\");", "Loaded the save", false)]
    [TestCase("note = \"Stashed the bag\"; // loc-ok: test", "Stashed the bag", false)]
    [TestCase("string s = \"You owe money\";", "You owe money", true)]
    [TestCase("public const string X = \"note.dex.paid\";", "note.dex.paid", false)]
    [TestCase("hud.Note(\"Sold\");", "Sold", true)]
    public void Classifier(string line, string literal, bool expected)
    {
      Assert.That(IsPlayerFacing(literal, line), Is.EqualTo(expected));
    }

    [TestCase("Game/UI/HudPresenter.cs", "ui-programmer")]
    [TestCase("SnowGame.cs", "unity-specialist")]
    [TestCase("Sim/Story/Dex.cs", "gameplay-programmer")]
    [TestCase("Sim/Police/Known.cs", "ai-programmer")]
    [TestCase("Data/events.json", "systems-designer")]
    public void Owner(string rel, string owner) => Assert.That(OwnerOf(rel), Is.EqualTo(owner));

    [Test]
    public void TuningReadsAreNotIds()
    {
      Assert.That(TuningRead.IsMatch("      r.OpenMinute = t.ClockMinutes("), Is.True);
      Assert.That(TuningRead.IsMatch("      n["), Is.True);
      Assert.That(TuningRead.IsMatch("      return Loc.Has("), Is.False);
      Assert.That(TuningRead.IsMatch("      events?.Push(SimEvent.Note(player, "), Is.False);
    }
  }
}
