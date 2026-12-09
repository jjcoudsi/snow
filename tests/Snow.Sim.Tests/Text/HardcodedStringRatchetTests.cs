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
  // Ratchet lint: player-facing string literals in Assets/SNOW/Scripts/**/*.cs (excluding Sim/Text and
  // Editor/) may only go down. The count lives in loc-baseline.txt; lower it when code moves to Loc ids.
  // Mark a deliberate, non-player-facing literal with a trailing "// loc-ok: <reason>".
  public class HardcodedStringRatchetTests
  {
    // Lines that never carry player text (engine names, logs, shader/resource lookups, attributes).
    static readonly string[] IgnoredLineMarkers =
    {
      "loc-ok", "Debug.Log", "Debug.Assert", "new GameObject(", "Shader.Find(", ".Find(", "FindObjectOfType", "GetBuiltinResource",
      "Resources.Load", "[Header(", "[Tooltip(", "[MenuItem(", "[CreateAssetMenu(", "[AddComponentMenu(", "CompareTag(", ".tag ==",
      "Shader.PropertyToID", ".SetFloat(", ".SetColor(", ".SetTexture(", ".SetInt(", ".SetVector(", "EnableKeyword(", "DisableKeyword(",
      "GetKey(", "GetButton(", "GetAxis(", "nameof(", "PlayerPrefs.", "[Obsolete(", "LayerMask.", "Animator.StringToHash",
      // Developer diagnostics (parse/validation errors), not shown to players.
      "throw ", "Exception(", "error =", "Error", "Fail(", "Err(", "Miss(", "Warn(",
      // Engine object names (display names in object initialisers, "{ name = ...", do count).
      ".name =", "new Material(",
    };

    // Calls and fields whose string arguments are shown to the player.
    static readonly Regex UiContext = new Regex(
      @"\b(Say|AddNote|Label|Wrapped|Button|Toggle|Sign|Prompt|Toast|Bark|Text|Title|Caption)\s*\(|\b(endText|title|sub|text|label|caption|prompt|name|APPS)\s*=",
      RegexOptions.Compiled);

    static readonly Regex TwoWords = new Regex(@"[A-Za-z]{3,} [A-Za-z]{2,}", RegexOptions.Compiled);
    static readonly Regex Word = new Regex(@"[A-Za-z]{2,}", RegexOptions.Compiled);
    static readonly Regex LocCall = new Regex(@"\bLoc\.(Get|Format|T|Pick|Has)\(\s*""([^""\\]+)""", RegexOptions.Compiled);

    public readonly struct Hit
    {
      public readonly string File; public readonly int Line; public readonly string Text;
      public Hit(string file, int line, string text) { File = file; Line = line; Text = text; }
      public override string ToString() => File + ":" + Line + "  \"" + Text + "\"";
    }

    public static List<string> ScannedFiles()
    {
      string root = LocTestPaths.ScriptsDir;
      return Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories)
        .Select(f => Path.GetRelativePath(root, f).Replace('\\', '/'))
        .Where(r => !r.StartsWith("Sim/Text/", StringComparison.Ordinal))
        .Where(r => !r.StartsWith("Editor/", StringComparison.Ordinal) && !r.Contains("/Editor/"))
        .Where(r => !r.Contains("/Tests/") && !r.StartsWith("Tests/", StringComparison.Ordinal))
        .OrderBy(r => r, StringComparer.Ordinal)
        .ToList();
    }

    public static List<Hit> Scan()
    {
      var hits = new List<Hit>();
      foreach (var rel in ScannedFiles())
      {
        string src = File.ReadAllText(Path.Combine(LocTestPaths.ScriptsDir, rel));
        string[] lines = src.Split('\n');
        foreach (var (line, text) in Literals(src))
        {
          string lineText = lines[line - 1];
          if (IsPlayerFacing(text, lineText)) hits.Add(new Hit(rel, line, text));
        }
      }
      return hits;
    }

    static bool IsPlayerFacing(string text, string line)
    {
      if (text.Length < 2 || text[0] == '#') return false;                       // hex colours
      foreach (var m in IgnoredLineMarkers) if (line.IndexOf(m, StringComparison.Ordinal) >= 0) return false;
      if (text.IndexOf(' ') < 0 && (text.IndexOf('/') >= 0 || text.IndexOf('_') >= 0 || text.IndexOf('.') > 0)) return false; // paths, ids
      if (TwoWords.IsMatch(text)) return true;
      return UiContext.IsMatch(line) && Word.IsMatch(text) && char.IsUpper(FirstLetter(text));
    }

    static char FirstLetter(string s)
    {
      foreach (char c in s) if (char.IsLetter(c)) return c;
      return 'a';
    }

    // Minimal C# 9 lexer: yields (line, text) for every string literal, skipping comments and chars.
    // Interpolated holes are replaced by a space so "Day " + "{day}" reads as one phrase.
    public static IEnumerable<(int, string)> Literals(string s)
    {
      int i = 0, line = 1, n = s.Length;
      var sb = new StringBuilder();
      while (i < n)
      {
        char c = s[i];
        if (c == '\n') { line++; i++; continue; }
        if (c == '/' && i + 1 < n && s[i + 1] == '/') { while (i < n && s[i] != '\n') i++; continue; }
        if (c == '/' && i + 1 < n && s[i + 1] == '*')
        {
          i += 2;
          while (i < n && !(s[i] == '*' && i + 1 < n && s[i + 1] == '/')) { if (s[i] == '\n') line++; i++; }
          i += 2;
          continue;
        }
        if (c == '\'')
        {
          i++;
          while (i < n && s[i] != '\'') { if (s[i] == '\\') i++; i++; }
          i++;
          continue;
        }
        bool interp = false, verbatim = false;
        int j = i;
        while (j < n && (s[j] == '$' || s[j] == '@')) { if (s[j] == '$') interp = true; else verbatim = true; j++; }
        if (j < n && s[j] == '"' && (j == i || j - i <= 2))
        {
          int startLine = line;
          i = j + 1;
          sb.Clear();
          while (i < n)
          {
            char d = s[i];
            if (d == '\n') line++;
            if (verbatim && d == '"') { if (i + 1 < n && s[i + 1] == '"') { sb.Append('"'); i += 2; continue; } i++; break; }
            if (!verbatim && d == '"') { i++; break; }
            if (!verbatim && d == '\\' && i + 1 < n) { sb.Append(s[i + 1] == 'n' ? '\n' : s[i + 1]); i += 2; continue; }
            if (interp && d == '{')
            {
              if (i + 1 < n && s[i + 1] == '{') { sb.Append('{'); i += 2; continue; }
              int depth = 1; i++;
              while (i < n && depth > 0)
              {
                if (s[i] == '{') depth++;
                else if (s[i] == '}') depth--;
                else if (s[i] == '"') { i++; while (i < n && s[i] != '"') { if (s[i] == '\\') i++; i++; } }
                i++;
              }
              sb.Append(' ');
              continue;
            }
            if (interp && d == '}' && i + 1 < n && s[i + 1] == '}') { sb.Append('}'); i += 2; continue; }
            sb.Append(d);
            i++;
          }
          yield return (startLine, sb.ToString());
          continue;
        }
        i++;
      }
    }

    static int ReadBaseline()
    {
      Assert.That(File.Exists(LocTestPaths.Baseline), Is.True, "missing " + LocTestPaths.Baseline);
      foreach (var raw in File.ReadAllLines(LocTestPaths.Baseline))
      {
        var l = raw.Trim();
        if (l.Length == 0 || l.StartsWith("#", StringComparison.Ordinal)) continue;
        return int.Parse(l, System.Globalization.CultureInfo.InvariantCulture);
      }
      Assert.Fail("no number in " + LocTestPaths.Baseline);
      return 0;
    }

    [Test]
    public void HardcodedPlayerStringsDoNotIncrease()
    {
      var hits = Scan();
      int baseline = ReadBaseline();
      var perFile = hits.GroupBy(h => h.File).Select(g => g.Key + ": " + g.Count());
      TestContext.WriteLine("hardcoded player-facing literals: " + hits.Count + " (baseline " + baseline + ")\n" + string.Join("\n", perFile));
      if (hits.Count > baseline)
        Assert.Fail("Hardcoded player-facing strings went up: " + hits.Count + " > baseline " + baseline +
          ". Put the text in Resources/Data/strings/en.json and use Loc, or mark a non-player literal with // loc-ok: <reason>.\n" +
          string.Join("\n", perFile) + "\n\n" + string.Join("\n", hits));
      if (hits.Count < baseline)
        TestContext.WriteLine("Count dropped below the baseline: lower tests/Snow.Sim.Tests/Text/loc-baseline.txt to " + hits.Count + ".");
    }

    [Test]
    public void LexerFindsLiteralsAndSkipsComments()
    {
      string src = "// \"no\"\nvar a = \"Hello there\"; /* \"no\" */ char q = '\"';\nvar b = $\"Day {d.ToString(\"0\")} left\"; var c = @\"a \"\"b\"\"\";";
      var lits = Literals(src).ToList();
      Assert.That(lits.Select(l => l.Item2), Is.EqualTo(new[] { "Hello there", "Day   left", "a \"b\"" }));
      Assert.That(lits.Select(l => l.Item1), Is.EqualTo(new[] { 2, 3, 3 }));
    }

    [TestCase("Label(\"Paused\", 1, 2);", "Paused", true)]
    [TestCase("Say(\"Dex\", \"Got it\");", "Got it", true)]
    [TestCase("x = \"hostile\";", "hostile", false)]
    [TestCase("new PersonLook { name = \"Brenda\", shirt = \"#ff7f6e\" }", "Brenda", true)]
    [TestCase("go.name = \"Cop\";", "Cop", false)]
    [TestCase("var g = new GameObject(\"Cop Car\");", "Cop Car", false)]
    [TestCase("Shapes.Hex(\"#ff00aa\")", "#ff00aa", false)]
    [TestCase("Debug.Log(\"Spawned the cop\");", "Spawned the cop", false)]
    [TestCase("note = \"Stashed the bag\"; // loc-ok: test", "Stashed the bag", false)]
    [TestCase("string s = \"You owe money\";", "You owe money", true)]
    [TestCase("Load(\"Data/strings/en\")", "Data/strings/en", false)]
    [TestCase("if (bad) return Fail(\"unexpected end of text\");", "unexpected end of text", false)]
    [TestCase("r.Errors.Add(\"products: array expected\");", "products: array expected", false)]
    [TestCase("var m = new Material(sh) { name = \"SNOW sign text\" };", "SNOW sign text", false)]
    public void Classifier(string line, string literal, bool expected)
    {
      Assert.That(IsPlayerFacing(literal, line), Is.EqualTo(expected));
    }

    // Companion check: every literal id passed to Loc in game code exists in en.json.
    [Test]
    public void LocCallIdsExistInEnJson()
    {
      var t = LocTable.Parse(LocTestPaths.ReadEnJson());
      string root = LocTestPaths.ScriptsDir;
      var missing = new List<string>();
      foreach (var f in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories))
      {
        string rel = Path.GetRelativePath(root, f).Replace('\\', '/');
        if (rel.StartsWith("Sim/Text/", StringComparison.Ordinal)) continue;
        var lines = File.ReadAllLines(f);
        for (int i = 0; i < lines.Length; i++)
          foreach (Match m in LocCall.Matches(lines[i]))
          {
            string id = m.Groups[2].Value;
            bool ok = m.Groups[1].Value == "Pick" ? (t.VariantCount(id) > 0 || t.Has(id)) : t.Has(id);
            if (!ok && !LocLintTests.KnownMissing.Contains(id)) missing.Add(rel + ":" + (i + 1) + " " + id); // writer backlog (M1-05)
          }
      }
      Assert.That(missing, Is.Empty, "ids not in en.json:\n" + string.Join("\n", missing));
    }
  }
}
