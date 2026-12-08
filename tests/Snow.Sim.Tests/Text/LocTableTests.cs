using System;
using System.Collections.Generic;
using System.Globalization;
using NUnit.Framework;
using Snow.Sim.Text;

namespace Snow.Sim.Tests.Text
{
  public class LocTableTests
  {
    const string Fmt = "\"fmt.money\": \"${n}\", \"fmt.group\": \",\", \"fmt.decimal\": \".\", \"fmt.clock\": \"24h\"";

    static LocTable Table(string body, List<string> log = null)
    {
      var t = LocTable.Parse("{ " + Fmt + (body.Length > 0 ? ", " + body : "") + " }");
      if (log != null) t.Log = log.Add;
      return t;
    }

    static string Q(string id, string text) => "\"" + id + "\": \"" + text + "\"";

    // ---- JSON ---------------------------------------------------------------------------------

    [Test]
    public void JsonEscapesAndBom()
    {
      var t = LocTable.Parse("﻿{ \"a\": \"say \\\"hi\\\" \\\\ \\/ \\u00e9\\n\" }");
      Assert.That(t.Get("a"), Is.EqualTo("say \"hi\" \\ / é\n"));
    }

    [TestCase("")]
    [TestCase("[]")]
    [TestCase("{ \"a\": 1 }")]
    [TestCase("{ \"a\": { \"b\": \"c\" } }")]
    [TestCase("{ \"a\": \"x\", }")]
    [TestCase("{ \"a\": \"x\" } extra")]
    [TestCase("{ \"a\": \"x\", \"a\": \"y\" }")]
    [TestCase("{ \"a\": \"bad \\q escape\" }")]
    [TestCase("{ \"a\": \"unterminated }")]
    public void BadJsonThrows(string json)
    {
      Assert.Throws<LocFormatException>(() => LocTable.Parse(json));
    }

    [Test]
    public void EmptyTableIsValid()
    {
      var t = LocTable.Parse("{ }");
      Assert.That(t.Count, Is.EqualTo(0));
    }

    // ---- templates ----------------------------------------------------------------------------

    [TestCase("{")]
    [TestCase("}")]
    [TestCase("a } b")]
    [TestCase("{ }")]
    [TestCase("{1x}")]
    [TestCase("{amount:cash}")]
    [TestCase("{amount:}")]
    [TestCase("{amount:money")]
    [TestCase("{amount money}")]
    [TestCase("{n, plural, one {#}}")]
    [TestCase("{n, plural, one {#} other {#}")]
    [TestCase("{n, plural, bogus {x} other {y}}")]
    [TestCase("{n, plural, one {x} one {y} other {z}}")]
    [TestCase("{n, plural, one x other {y}}")]
    [TestCase("{n, select, a {x} other {y}}")]
    [TestCase("{n, plural other {y}}")]
    [TestCase("{n, plural, =x {a} other {b}}")]
    public void MalformedPlaceholderThrows(string template)
    {
      var ex = Assert.Throws<LocFormatException>(() => Table(Q("bad.id", template)));
      StringAssert.Contains("bad.id", ex.Message);
    }

    [Test]
    public void AllBadStringsReportedTogether()
    {
      var ex = Assert.Throws<LocFormatException>(() => Table(Q("a", "{") + ", " + Q("b", "ok") + ", " + Q("c", "{x:nope}")));
      StringAssert.Contains("'a'", ex.Message);
      StringAssert.Contains("'c'", ex.Message);
      StringAssert.StartsWith("2 bad", ex.Message);
    }

    [Test]
    public void FmtKeysAreSettingsNotTemplates()
    {
      Assert.Throws<LocFormatException>(() => LocTable.Parse("{ \"fmt.money\": \"no number\" }"));
      Assert.Throws<LocFormatException>(() => LocTable.Parse("{ \"fmt.clock\": \"25h\" }"));
    }

    [Test]
    public void PlaceholdersAreListed()
    {
      var t = Table(Q("x", "{a} {b:money} {n, plural, one {# {c:int}} other {# {c:int}}} {a}"));
      Assert.That(t.Placeholders("x").ConvertAll(p => p.Name + ":" + p.Type),
        Is.EqualTo(new[] { "a:Text", "b:Money", "n:Plural", "c:Int" }));
    }

    // ---- Get / Format -------------------------------------------------------------------------

    [Test]
    public void LiteralGetReturnsCachedString()
    {
      var t = Table(Q("ui.pause.title", "Paused"));
      Assert.That(t.Get("ui.pause.title"), Is.EqualTo("Paused"));
      Assert.That(ReferenceEquals(t.Get("ui.pause.title"), t.Get("ui.pause.title")), Is.True);
    }

    [Test]
    public void FormatsTypedArgs()
    {
      var t = Table(Q("hud.clock", "Day {day:int} · {time:clock}") + ", " + Q("owe", "Owe {name} {amount:money}"));
      Assert.That(t.Format("hud.clock", new LocArgs { { "day", 3 }, { "time", 22 * 60 } }), Is.EqualTo("Day 3 · 22:00"));
      Assert.That(t.Format("owe", new LocArgs { { "name", "Dex" }, { "amount", 1200 } }), Is.EqualTo("Owe Dex $1,200"));
    }

    [Test]
    public void TextArgIsInsertedVerbatimEvenForTypedPlaceholder()
    {
      var t = Table(Q("k", "KNOWN {left} / {amount:money}"));
      Assert.That(t.Format("k", new LocArgs { { "left", "1:05" }, { "amount", "lots" } }), Is.EqualTo("KNOWN 1:05 / lots"));
    }

    [Test]
    public void LocArgsReuse()
    {
      var t = Table(Q("a", "{x:int}"));
      var args = new LocArgs(1);
      Assert.That(t.Format("a", args.Clear().Set("x", 1)), Is.EqualTo("1"));
      Assert.That(t.Format("a", args.Clear().Set("x", 2).Set("y", 5).Set("z", "q")), Is.EqualTo("2"));
      Assert.That(args.Count, Is.EqualTo(3));
      args.Set("x", 9);
      Assert.That(args.Count, Is.EqualTo(3));
      Assert.That(t.Format("a", args), Is.EqualTo("9"));
    }

    [Test]
    public void MissingIdShowsBracketsAndLogsOnce()
    {
      var log = new List<string>();
      var t = Table("", log);
      Assert.That(t.Get("no.such.id"), Is.EqualTo("[[no.such.id]]"));
      Assert.That(t.Format("no.such.id", new LocArgs { { "a", 1 } }), Is.EqualTo("[[no.such.id]]"));
      Assert.That(log.Count, Is.EqualTo(1));
      StringAssert.Contains("no.such.id", log[0]);
      Assert.That(t.Get(null), Is.EqualTo("[[]]"));
    }

    [Test]
    public void MissingArgStaysVisibleAndLogsOnce()
    {
      var log = new List<string>();
      var t = Table(Q("a", "Owe {amount:money} for {count, plural, one {# pack} other {# packs}}"), log);
      Assert.That(t.Get("a"), Is.EqualTo("Owe {amount} for {count}"));
      t.Get("a");
      Assert.That(log.Count, Is.EqualTo(2));
    }

    [Test]
    public void FallbackTableIsUsedForMissingIds()
    {
      var en = Table(Q("a", "English {x:int}") + ", " + Q("b", "Both"));
      var de = LocTable.Parse("{ \"b\": \"Beide\" }", en);
      Assert.That(de.Get("b"), Is.EqualTo("Beide"));
      Assert.That(de.Format("a", new LocArgs { { "x", 5 } }), Is.EqualTo("English 5"));
      Assert.That(de.Get("c"), Is.EqualTo("[[c]]"));
    }

    [Test]
    public void KeyPlaceholderUsesProvider()
    {
      var log = new List<string>();
      var t = Table(Q("prompt.talk", "{interact:key} Talk"), log);
      Assert.That(t.Get("prompt.talk"), Is.EqualTo("[interact] Talk"));
      Assert.That(log.Count, Is.EqualTo(1));
      t.KeyNameProvider = a => a == "interact" ? "E" : null;
      Assert.That(t.Get("prompt.talk"), Is.EqualTo("E Talk"));
      Assert.That(t.Format("prompt.talk", new LocArgs { { "interact", "LMB" } }), Is.EqualTo("LMB Talk"));
    }

    [Test]
    public void KeyProviderMayCallBackIntoLoc()
    {
      var t = Table(Q("p", "{interact:key} then {n:int}") + ", " + Q("key.e", "E-key"));
      t.KeyNameProvider = a => t.Get("key.e");
      Assert.That(t.Format("p", new LocArgs { { "n", 1500 } }), Is.EqualTo("E-key then 1,500"));
    }

    [Test]
    public void PickCyclesVariants()
    {
      var t = Table(Q("cop.stop.a", "A {n:int}") + ", " + Q("cop.stop.b", "B {n:int}") + ", " + Q("cop.stop.c", "C {n:int}") + ", " + Q("solo", "S"));
      var args = new LocArgs { { "n", 1 } };
      Assert.That(t.VariantCount("cop.stop"), Is.EqualTo(3));
      Assert.That(t.Pick("cop.stop", 0, args), Is.EqualTo("A 1"));
      Assert.That(t.Pick("cop.stop", 4, args), Is.EqualTo("B 1"));
      Assert.That(t.Pick("cop.stop", 5, args), Is.EqualTo("C 1"));
      Assert.That(t.Pick("solo", 7), Is.EqualTo("S"));
    }

    // ---- numbers, money, clock ----------------------------------------------------------------

    [TestCase(0, "$0")]
    [TestCase(5, "$5")]
    [TestCase(999, "$999")]
    [TestCase(1000, "$1,000")]
    [TestCase(1200, "$1,200")]
    [TestCase(1234567, "$1,234,567")]
    [TestCase(-50, "-$50")]
    [TestCase(-1200, "-$1,200")]
    public void Money(long v, string expected)
    {
      Assert.That(Table("").Money(v), Is.EqualTo(expected));
    }

    [Test]
    public void ExtremeNumbersDoNotThrow()
    {
      var t = Table("");
      Assert.That(t.Int(long.MinValue), Is.EqualTo("-9,223,372,036,854,775,808"));
      Assert.That(t.Int(long.MaxValue), Is.EqualTo("9,223,372,036,854,775,807"));
    }

    [Test]
    public void MoneyPatternAndGroupComeFromFmtKeys()
    {
      var t = LocTable.Parse("{ \"fmt.money\": \"{n} $\", \"fmt.group\": \".\", \"m\": \"{a:money}\" }");
      Assert.That(t.Money(1200), Is.EqualTo("1.200 $"));
      Assert.That(t.Format("m", new LocArgs { { "a", -1234567 } }), Is.EqualTo("-1.234.567 $"));
      Assert.That(t.GroupSeparator, Is.EqualTo("."));
    }

    [TestCase(0, "00:00")]
    [TestCase(6 * 60, "06:00")]
    [TestCase(22 * 60, "22:00")]
    [TestCase(23 * 60 + 59, "23:59")]
    [TestCase(1440 + 90, "01:30")]
    [TestCase(5 * 1440 + 20 * 60 + 5, "20:05")]
    [TestCase(-60, "23:00")]
    public void Clock24(long minutes, string expected)
    {
      Assert.That(Table("").Clock(minutes), Is.EqualTo(expected));
    }

    [TestCase(0, "12am")]
    [TestCase(9 * 60, "9am")]
    [TestCase(12 * 60, "12pm")]
    [TestCase(13 * 60 + 5, "1:05pm")]
    [TestCase(22 * 60, "10pm")]
    public void Clock12(long minutes, string expected)
    {
      var t = LocTable.Parse("{ \"fmt.clock\": \"12h\" }");
      Assert.That(t.Clock(minutes), Is.EqualTo(expected));
    }

    [TestCase("de-DE")]
    [TestCase("fr-FR")]
    public void FormattingIgnoresCurrentCulture(string culture)
    {
      var t = Table(Q("bust", "Fined {amount:money} at {time:clock}, {count, plural, one {# pack} other {# packs}}"));
      var oldC = CultureInfo.CurrentCulture;
      var oldU = CultureInfo.CurrentUICulture;
      try
      {
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = new CultureInfo(culture);
        Assert.That(1200.ToString("N0"), Is.Not.EqualTo("1,200"), "culture switch had no effect, test proves nothing");
        Assert.That(t.Money(1200), Is.EqualTo("$1,200"));
        Assert.That(t.Money(-1234567), Is.EqualTo("-$1,234,567"));
        Assert.That(t.Int(12000), Is.EqualTo("12,000"));
        Assert.That(t.Clock(22 * 60), Is.EqualTo("22:00"));
        Assert.That(t.Format("bust", new LocArgs { { "amount", 1200 }, { "time", 7 * 60 + 5 }, { "count", 1500 } }),
          Is.EqualTo("Fined $1,200 at 07:05, 1,500 packs"));
      }
      finally
      {
        CultureInfo.CurrentCulture = oldC;
        CultureInfo.CurrentUICulture = oldU;
      }
    }

    // ---- plurals ------------------------------------------------------------------------------

    [TestCase(0, "You have none.")]
    [TestCase(1, "You have 1 pack.")]
    [TestCase(2, "You have 2 packs.")]
    [TestCase(1000, "You have 1,000 packs.")]
    [TestCase(-1, "You have -1 packs.")]
    public void EnglishPlural(long n, string expected)
    {
      var t = Table(Q("p", "You have {count, plural, =0 {none} one {# pack} other {# packs}}."));
      Assert.That(t.Format("p", new LocArgs { { "count", n } }), Is.EqualTo(expected));
    }

    [Test]
    public void PluralBranchesCanHoldPlaceholdersAndNestedPlurals()
    {
      var t = Table(Q("p", "{count, plural, one {# pack for {amount:money}} other {# packs, {b, plural, one {# bag} other {# bags}}}}"));
      Assert.That(t.Format("p", new LocArgs { { "count", 1 }, { "amount", 40 } }), Is.EqualTo("1 pack for $40"));
      Assert.That(t.Format("p", new LocArgs { { "count", 3 }, { "b", 1 } }), Is.EqualTo("3 packs, 1 bag"));
    }

    [Test]
    public void HashIsLiteralOutsidePlural()
    {
      var t = Table(Q("p", "Room #7"));
      Assert.That(t.Get("p"), Is.EqualTo("Room #7"));
    }

    [Test]
    public void CustomPluralRuleSelectsCategory()
    {
      var t = Table(Q("p", "{n, plural, one {# one} few {# few} many {# many} other {# other}}"));
      t.PluralRule = n => n == 1 ? "one" : (n % 10 >= 2 && n % 10 <= 4 && (n % 100 < 12 || n % 100 > 14)) ? "few" : "many";
      Assert.That(t.Format("p", new LocArgs { { "n", 1 } }), Is.EqualTo("1 one"));
      Assert.That(t.Format("p", new LocArgs { { "n", 3 } }), Is.EqualTo("3 few"));
      Assert.That(t.Format("p", new LocArgs { { "n", 12 } }), Is.EqualTo("12 many"));
      t.PluralRule = n => "two"; // no 'two' branch -> other
      Assert.That(t.Format("p", new LocArgs { { "n", 2 } }), Is.EqualTo("2 other"));
    }

    // ---- pseudo-locale ------------------------------------------------------------------------

    [Test]
    public void PseudoAccentsBracketsAndPads()
    {
      var t = Table(Q("a", "Hand Dex packs") + ", " + Q("b", "Owe {amount:money} for {count, plural, one {# pack} other {# packs}}"));
      t.Pseudo = true;
      string a = t.Get("a");
      Assert.That(a, Does.StartWith("[Ĥàñđ Ðéx þàçķš"));
      Assert.That(a, Does.EndWith("]"));
      Assert.That(a.Length, Is.GreaterThanOrEqualTo((int)Math.Ceiling("Hand Dex packs".Length * 1.35)));
      string b = t.Format("b", new LocArgs { { "amount", 1200 }, { "count", 2 } });
      Assert.That(b, Does.StartWith("[Öŵé $1,200 föŕ 2 þàçķš"));
      Assert.That(b, Does.EndWith("]"));
      t.Pseudo = false;
      Assert.That(t.Get("a"), Is.EqualTo("Hand Dex packs"));
    }

    [Test]
    public void PseudoUsesOnlyLatin1AndExtendedA()
    {
      string s = LocPseudo.Apply("The quick brown fox jumps over the lazy dog THE QUICK BROWN FOX JUMPS OVER THE LAZY DOG");
      foreach (char c in s) Assert.That((int)c, Is.LessThanOrEqualTo(0x17F), "glyph U+" + ((int)c).ToString("X4") + " outside the M1 font budget");
      Assert.That(LocPseudo.Accent("abcdefghijklmnopqrstuvwxyz").Length, Is.EqualTo(26));
    }

    // ---- static facade ------------------------------------------------------------------------

    [Test]
    public void FacadeLoadsAndCarriesHooks()
    {
      var before = Loc.Table;
      try
      {
        Loc.KeyNameProvider = a => "F";
        Loc.Load("{ " + Fmt + ", " + Q("p", "{interact:key} {amount:money}") + " }");
        Assert.That(Loc.Format("p", new LocArgs { { "amount", 5000 } }), Is.EqualTo("F $5,000"));
        Assert.That(Loc.T("nope"), Is.EqualTo("[[nope]]"));
        Assert.That(Loc.Money(1200), Is.EqualTo("$1,200"));
        Loc.Pseudo = true;
        Loc.Load("{ " + Q("p", "Hi") + " }");
        Assert.That(Loc.Get("p"), Does.StartWith("[Ĥî"));
      }
      finally
      {
        Loc.Use(before);
        Loc.Pseudo = false;
        Loc.KeyNameProvider = null;
      }
    }

    // ---- allocation ---------------------------------------------------------------------------

    [Test]
    public void FormatAllocatesOnlyTheResultString()
    {
      var t = Table(Q("hud.clock", "Day {day:int} · {time:clock} {count, plural, one {# pack} other {# packs}}"));
      var args = new LocArgs();
      for (int i = 0; i < 50; i++) t.Format("hud.clock", args.Clear().Set("day", 3).Set("time", 1320).Set("count", i));
      long before = GC.GetAllocatedBytesForCurrentThread();
      const int N = 1000;
      for (int i = 0; i < N; i++) t.Format("hud.clock", args.Clear().Set("day", 3).Set("time", 1320).Set("count", 2));
      long perCall = (GC.GetAllocatedBytesForCurrentThread() - before) / N;
      // "Day 3 · 22:00 2 packs" is 21 chars: a string of ~64 bytes. Anything well above that is waste.
      Assert.That(perCall, Is.LessThanOrEqualTo(96), "bytes per Format call");
    }
  }
}
