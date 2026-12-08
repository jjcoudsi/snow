using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using NUnit.Framework;
using Snow.Sim.Text;

namespace Snow.Sim.Tests.Text
{
  // The real string table (Assets/SNOW/Resources/Data/strings/en.json), loaded from disk.
  public class EnStringsTests
  {
    static LocTable Load(List<string> log)
    {
      var t = LocTable.Parse(LocTestPaths.ReadEnJson()); // throws listing every malformed string
      t.Log = log.Add;
      t.KeyNameProvider = action => "K";
      return t;
    }

    static LocArgs SampleArgs(LocTable t, string id, long count)
    {
      var args = new LocArgs();
      foreach (var p in t.Placeholders(id))
      {
        switch (p.Type)
        {
          case LocArgType.Money: args.Set(p.Name, 1200); break;
          case LocArgType.Clock: args.Set(p.Name, 22 * 60); break;
          case LocArgType.Int: if (args.IndexOfForTest(p.Name) < 0) args.Set(p.Name, 3); break;
          case LocArgType.Plural: args.Set(p.Name, count); break;
          case LocArgType.Key: break; // provider
          default: args.Set(p.Name, "txt"); break;
        }
      }
      return args;
    }

    [Test]
    public void LoadsAndHasTheWritersIds()
    {
      var t = Load(new List<string>());
      TestContext.WriteLine("en.json ids: " + t.Count);
      Assert.That(t.Count, Is.GreaterThanOrEqualTo(600));
      foreach (var id in new[] { "fmt.money", "fmt.group", "fmt.decimal", "fmt.clock", "hud.clock", "name.dex" })
        Assert.That(t.Has(id), Is.True, id);
    }

    [Test]
    public void IdsAreWellFormed()
    {
      var t = Load(new List<string>());
      var bad = t.Ids.Where(id => !System.Text.RegularExpressions.Regex.IsMatch(id, @"^[A-Za-z][A-Za-z0-9_]*(\.[A-Za-z0-9_]+)+$")).ToList();
      Assert.That(bad, Is.Empty, "ids must be dotted words: " + string.Join(", ", bad));
    }

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(0)]
    [TestCase(1500)]
    public void EveryIdFormatsWithSampleArgs(long count)
    {
      var log = new List<string>();
      var t = Load(log);
      var failures = new List<string>();
      foreach (var id in t.Ids)
      {
        if (id.StartsWith("fmt.", StringComparison.Ordinal)) continue;
        string s;
        try { s = t.Format(id, SampleArgs(t, id, count)); }
        catch (Exception ex) { failures.Add(id + ": threw " + ex.GetType().Name + " " + ex.Message); continue; }
        if (s.IndexOf('{') >= 0 || s.IndexOf('}') >= 0 || s.Contains("[["))
          failures.Add(id + ": unresolved -> " + s);
        if (string.IsNullOrWhiteSpace(s)) failures.Add(id + ": empty");
      }
      Assert.That(failures, Is.Empty, string.Join("\n", failures));
      Assert.That(log, Is.Empty, string.Join("\n", log));
    }

    [Test]
    public void EveryIdFormatsUnderPseudo()
    {
      var log = new List<string>();
      var t = Load(log);
      t.Pseudo = true;
      var failures = new List<string>();
      foreach (var id in t.Ids)
      {
        if (id.StartsWith("fmt.", StringComparison.Ordinal)) continue;
        string s = t.Format(id, SampleArgs(t, id, 2));
        if (!s.StartsWith("[", StringComparison.Ordinal) || !s.EndsWith("]", StringComparison.Ordinal)) failures.Add(id + ": not bracketed -> " + s);
        if (s.IndexOf('{') >= 0 || s.IndexOf('}') >= 0) failures.Add(id + ": unresolved -> " + s);
        if (t.Placeholders(id).Count == 0)
        {
          t.Pseudo = false;
          int plain = t.Get(id).Length;
          t.Pseudo = true;
          if (s.Length < Math.Ceiling(plain * 1.35)) failures.Add(id + ": pseudo shorter than +35% -> " + s);
        }
        foreach (char c in s)
          if (c >= 'A' && c <= 'Z' && c != 'B' && c != 'F' && c != 'M' && c != 'Q' && c != 'V' && c != 'X' && c != 'K')
          { failures.Add(id + ": unaccented letter '" + c + "' -> " + s); break; }
      }
      Assert.That(failures, Is.Empty, string.Join("\n", failures));
      Assert.That(log, Is.Empty, string.Join("\n", log));
    }

    // One name, one meaning: {amount} is always money, {time} always clock, and so on.
    // A number name may appear both as :int and as a plural selector.
    [Test]
    public void PlaceholderNamesHaveOneTypeAcrossTheTable()
    {
      var t = Load(new List<string>());
      var types = new Dictionary<string, HashSet<LocArgType>>();
      var where = new Dictionary<string, string>();
      foreach (var id in t.Ids)
        foreach (var p in t.Placeholders(id))
        {
          if (!types.TryGetValue(p.Name, out var set)) types[p.Name] = set = new HashSet<LocArgType>();
          set.Add(p.Type == LocArgType.Plural ? LocArgType.Int : p.Type);
          where[p.Name + ":" + p.Type] = id;
        }
      var conflicts = types.Where(kv => kv.Value.Count > 1)
        .Select(kv => kv.Key + " used as " + string.Join(" and ", kv.Value) + " (e.g. " +
          string.Join(", ", where.Where(w => w.Key.StartsWith(kv.Key + ":", StringComparison.Ordinal)).Select(w => w.Value)) + ")")
        .ToList();
      Assert.That(conflicts, Is.Empty, string.Join("\n", conflicts));
    }

    [Test]
    public void EnglishFormatSettings()
    {
      var t = Load(new List<string>());
      Assert.That(t.Money(1200), Is.EqualTo("$1,200"));
      Assert.That(t.Clock(22 * 60), Is.EqualTo("22:00"));
      Assert.That(t.Clock(6 * 60), Is.EqualTo("06:00"));
      Assert.That(t.DecimalSeparator, Is.EqualTo("."));
    }

    [TestCase("de-DE")]
    [TestCase("fr-FR")]
    public void EnglishOutputIsTheSameUnderOtherCultures(string culture)
    {
      var log = new List<string>();
      var t = Load(log);
      var expected = t.Ids.Where(id => !id.StartsWith("fmt.", StringComparison.Ordinal))
        .ToDictionary(id => id, id => t.Format(id, SampleArgs(t, id, 1500)));
      var oldC = CultureInfo.CurrentCulture;
      var oldU = CultureInfo.CurrentUICulture;
      try
      {
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = new CultureInfo(culture);
        var t2 = Load(log);
        Assert.That(t2.Money(1200), Is.EqualTo("$1,200"));
        Assert.That(t2.Clock(22 * 60), Is.EqualTo("22:00"));
        foreach (var kv in expected)
          Assert.That(t2.Format(kv.Key, SampleArgs(t2, kv.Key, 1500)), Is.EqualTo(kv.Value), kv.Key);
      }
      finally
      {
        CultureInfo.CurrentCulture = oldC;
        CultureInfo.CurrentUICulture = oldU;
      }
    }

    [Test]
    public void KnownStringsRenderExactly()
    {
      var t = Load(new List<string>());
      Assert.That(t.Format("hud.clock", new LocArgs { { "day", 2 }, { "time", 22 * 60 } }), Is.EqualTo("Day 2 · 22:00"));
      Assert.That(t.Format("note.stashed", new LocArgs { { "count", 1 } }), Is.EqualTo("Stashed 1 pack."));
      Assert.That(t.Format("note.stashed", new LocArgs { { "count", 4 } }), Is.EqualTo("Stashed 4 packs."));
      t.KeyNameProvider = a => a == "interact" ? "E" : "?";
      StringAssert.StartsWith("E ", t.Format("pike.prompt", new LocArgs { { "amount", 50 } }));
      StringAssert.Contains("$50", t.Format("pike.prompt", new LocArgs { { "amount", 50 } }));
    }
  }

  static class LocArgsTestExt
  {
    public static int IndexOfForTest(this LocArgs a, string name)
    {
      foreach (var n in a) if (n == name) return 0;
      return -1;
    }
  }
}
