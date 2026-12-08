using System;
using System.Globalization;
using System.Text;
using System.Threading;
using NUnit.Framework;

namespace Snow.Sim.Tests.Core
{
  public class JsonTests
  {
    static JsonNode Parse(string text)
    {
      Assert.That(JsonReader.TryParse(text, out JsonNode n, out string err), Is.True, err);
      return n;
    }

    [Test]
    public void ParsesAllValueKinds()
    {
      var n = Parse("{\"s\":\"hi\",\"i\":-42,\"d\":1.5,\"e\":2e3,\"t\":true,\"f\":false,\"n\":null,\"a\":[1,[2],{}],\"o\":{\"k\":\"v\"}}");
      Assert.That(n["s"].AsString(), Is.EqualTo("hi"));
      Assert.That(n["i"].IsInteger, Is.True);
      Assert.That(n["i"].AsLong(), Is.EqualTo(-42));
      Assert.That(n["d"].IsInteger, Is.False);
      Assert.That(n["d"].AsDouble(), Is.EqualTo(1.5));
      Assert.That(n["e"].AsLong(), Is.EqualTo(2000), "integral double reads as long");
      Assert.That(n["t"].AsBool(), Is.True);
      Assert.That(n["f"].AsBool(true), Is.False);
      Assert.That(n["n"].IsNull, Is.True);
      Assert.That(n["a"].Count, Is.EqualTo(3));
      Assert.That(n["a"][1][0].AsInt(), Is.EqualTo(2));
      Assert.That(n["a"][2].IsObject, Is.True);
      Assert.That(n["o"]["k"].AsString(), Is.EqualTo("v"));
    }

    [Test]
    public void MissingAndWrongKindGiveDefaultsNeverThrow()
    {
      var n = Parse("{\"a\":1.5,\"s\":\"x\",\"arr\":[1]}");
      Assert.That(n["nope"].IsMissing, Is.True);
      Assert.That(n["nope"]["deeper"][3].IsMissing, Is.True);
      Assert.That(n["a"].AsLong(7), Is.EqualTo(7), "fraction is not silently truncated");
      Assert.That(n["s"].AsInt(9), Is.EqualTo(9));
      Assert.That(n["s"].AsBool(true), Is.True);
      Assert.That(n["a"].AsString("def"), Is.EqualTo("def"));
      Assert.That(n["arr"][5].IsMissing, Is.True);
      Assert.That(n["arr"][-1].IsMissing, Is.True);
      Assert.That(n[0].IsMissing, Is.True, "index on an object");
      Assert.That(Parse("3000000000").AsInt(-1), Is.EqualTo(-1), "out of int range");
    }

    [Test]
    public void LongsKeepFullPrecision()
    {
      var n = Parse("[9223372036854775807,-9223372036854775808,9223372036854775808]");
      Assert.That(n[0].AsLong(), Is.EqualTo(long.MaxValue));
      Assert.That(n[1].AsLong(), Is.EqualTo(long.MinValue));
      Assert.That(n[2].IsInteger, Is.False, "too big for long becomes a double");
      Assert.That(n[2].AsLong(-1), Is.EqualTo(-1));
      Assert.That(Parse(n.ToJson()).ToJson(), Is.EqualTo(n.ToJson()));
    }

    [Test]
    public void StringEscapesRoundTrip()
    {
      string tricky = "quote\" back\\ slash/ nl\n cr\r tab\t bs\b ff\f nul\u0000 bell\u0007 ls\u2028";
      string json = JsonNode.From(tricky).ToJson();
      Assert.That(json, Does.Not.Contain("\n"));
      Assert.That(json, Does.Contain("\\u0000"));
      Assert.That(Parse(json).AsString(), Is.EqualTo(tricky));
      Assert.That(Parse("\"\\u0041\\u00e9\\/\"").AsString(), Is.EqualTo("A\u00e9/"));
    }

    [Test]
    public void UnicodeRoundTrips()
    {
      string text = "Gr\u00fc\u00dfe \u00b7 caf\u00e9 \u00b7 \u65e5\u672c\u8a9e \u00b7 emoji \ud83d\ude00 \u00b7 \u03a9mega";
      var obj = JsonNode.NewObject().Set("t", text).Set("\u043a\u043b\u044e\u0447", "\u0437\u043d\u0430\u0447\u0435\u043d\u0438\u0435");
      string json = obj.ToJson();
      Assert.That(json, Does.Contain("\ud83d\ude00"), "non-ASCII is written raw");
      var back = Parse(json);
      Assert.That(back["t"].AsString(), Is.EqualTo(text));
      Assert.That(back["\u043a\u043b\u044e\u0447"].AsString(), Is.EqualTo("\u0437\u043d\u0430\u0447\u0435\u043d\u0438\u0435"));
      // Also survives a UTF-8 byte round trip, as a file would.
      string viaBytes = Encoding.UTF8.GetString(Encoding.UTF8.GetBytes(json));
      Assert.That(Parse(viaBytes)["t"].AsString(), Is.EqualTo(text));
      // Escaped surrogate pair reads as the same character.
      Assert.That(Parse("\"\\ud83d\\ude00\"").AsString(), Is.EqualTo("\ud83d\ude00"));
    }

    [Test]
    public void LoneSurrogatesAreEscapedAndSurvive()
    {
      string lone = "a\ud800b";
      string json = JsonNode.From(lone).ToJson();
      Assert.That(json, Is.EqualTo("\"a\\ud800b\""));
      Assert.That(Parse(json).AsString(), Is.EqualTo(lone));
    }

    [Test]
    public void NumbersUseInvariantCultureUnderGermanLocale()
    {
      CultureInfo saved = Thread.CurrentThread.CurrentCulture;
      CultureInfo savedUi = Thread.CurrentThread.CurrentUICulture;
      try
      {
        Thread.CurrentThread.CurrentCulture = new CultureInfo("de-DE");
        Thread.CurrentThread.CurrentUICulture = new CultureInfo("de-DE");
        Assert.That(1.5.ToString(CultureInfo.CurrentCulture), Is.EqualTo("1,5"), "sanity: the culture really is German");

        var obj = JsonNode.NewObject().Set("d", 1.5).Set("f", 0.7f).Set("big", 1234567.25).Set("neg", -0.001).Set("l", 1234567L);
        string json = obj.ToJson();
        Assert.That(json, Is.EqualTo("{\"d\":1.5,\"f\":0.7,\"big\":1234567.25,\"neg\":-0.001,\"l\":1234567}"));

        var back = Parse("{\"x\":2.25,\"y\":1e-3,\"z\":-12.5E2}");
        Assert.That(back["x"].AsDouble(), Is.EqualTo(2.25));
        Assert.That(back["y"].AsDouble(), Is.EqualTo(0.001));
        Assert.That(back["z"].AsDouble(), Is.EqualTo(-1250.0));
        Assert.That(back["x"].AsFloat(), Is.EqualTo(2.25f));

        var w = new JsonWriter();
        w.BeginArray().Value(3.14159f).Value(0.1).Value(1e21).EndArray();
        var arr = Parse(w.ToString());
        Assert.That(arr[0].AsFloat(), Is.EqualTo(3.14159f));
        Assert.That(arr[1].AsDouble(), Is.EqualTo(0.1));
        Assert.That(arr[2].AsDouble(), Is.EqualTo(1e21));
        Assert.That(GameClock.FormatHhMm(485), Is.EqualTo("08:05"));
      }
      finally
      {
        Thread.CurrentThread.CurrentCulture = saved;
        Thread.CurrentThread.CurrentUICulture = savedUi;
      }
    }

    [Test]
    public void DoublesRoundTripBitExact()
    {
      double[] values = { 0.1, 1.0 / 3.0, Math.PI, 1e-300, 1.7976931348623157e308, -2.5e-8, 123456789.123456789, 5e-324 };
      foreach (double d in values)
      {
        string text = JsonWriter.FormatDouble(d);
        Assert.That(Parse(text).AsDouble(), Is.EqualTo(d), text);
      }
    }

    [Test]
    public void NonFiniteNumbersAreWrittenAsNull()
    {
      var w = new JsonWriter();
      w.BeginArray().Value(double.NaN).Value(double.PositiveInfinity).Value(float.NegativeInfinity).EndArray();
      Assert.That(w.ToString(), Is.EqualTo("[null,null,null]"));
      Assert.That(JsonNode.From(double.NaN).IsNull, Is.True);
    }

    [Test]
    public void DomRoundTripIsStableAndKeepsKeyOrder()
    {
      var root = JsonNode.NewObject()
        .Set("zeta", 1)
        .Set("alpha", JsonNode.NewArray().Add(JsonNode.From("a")).Add(JsonNode.From(2.5)).Add(JsonNode.NewNull()))
        .Set("mid", JsonNode.NewObject().Set("k", true));
      for (int i = 0; i < 20; i++) root.Set("k" + i, i); // crosses the index threshold
      root.Set("zeta", 99);                              // replace keeps position

      string compact = root.ToJson();
      Assert.That(compact, Does.StartWith("{\"zeta\":99,\"alpha\":[\"a\",2.5,null],\"mid\":{\"k\":true},\"k0\":0"));
      var back = Parse(compact);
      Assert.That(JsonNode.DeepEquals(root, back), Is.True);
      Assert.That(back.ToJson(), Is.EqualTo(compact), "parse -> write is byte-identical");
      Assert.That(back["k17"].AsInt(), Is.EqualTo(17));

      string pretty = root.ToJson(pretty: true);
      Assert.That(pretty, Does.Contain("\n  \"alpha\": ["));
      Assert.That(Parse(pretty).ToJson(), Is.EqualTo(compact));
    }

    [Test]
    public void EmptyContainersAndScalarRoots()
    {
      Assert.That(Parse("{}").ToJson(), Is.EqualTo("{}"));
      Assert.That(Parse("[]").ToJson(), Is.EqualTo("[]"));
      Assert.That(Parse("  \"x\"  ").AsString(), Is.EqualTo("x"));
      Assert.That(Parse("\uFEFF{\"a\":1}")["a"].AsInt(), Is.EqualTo(1), "UTF-8 BOM is skipped");
      Assert.That(JsonNode.NewObject().ToJson(pretty: true), Is.EqualTo("{}"));
    }

    [TestCase("", TestName = "Malformed_Empty")]
    [TestCase("   ", TestName = "Malformed_Whitespace")]
    [TestCase("{", TestName = "Malformed_UnclosedObject")]
    [TestCase("[1,2", TestName = "Malformed_UnclosedArray")]
    [TestCase("{\"a\":1,}", TestName = "Malformed_TrailingCommaObject")]
    [TestCase("[1,]", TestName = "Malformed_TrailingCommaArray")]
    [TestCase("{\"a\" 1}", TestName = "Malformed_MissingColon")]
    [TestCase("{a:1}", TestName = "Malformed_UnquotedKey")]
    [TestCase("{'a':1}", TestName = "Malformed_SingleQuotes")]
    [TestCase("\"abc", TestName = "Malformed_UnterminatedString")]
    [TestCase("\"a\nb\"", TestName = "Malformed_RawNewlineInString")]
    [TestCase("\"\\x\"", TestName = "Malformed_BadEscape")]
    [TestCase("\"\\u12G4\"", TestName = "Malformed_BadUnicodeEscape")]
    [TestCase("\"\\u12\"", TestName = "Malformed_ShortUnicodeEscape")]
    [TestCase("01", TestName = "Malformed_LeadingZero")]
    [TestCase("1.", TestName = "Malformed_DotNoDigits")]
    [TestCase(".5", TestName = "Malformed_NoLeadingDigit")]
    [TestCase("-", TestName = "Malformed_LoneMinus")]
    [TestCase("1e", TestName = "Malformed_EmptyExponent")]
    [TestCase("+1", TestName = "Malformed_PlusSign")]
    [TestCase("1e999", TestName = "Malformed_InfiniteNumber")]
    [TestCase("NaN", TestName = "Malformed_NaN")]
    [TestCase("Infinity", TestName = "Malformed_Infinity")]
    [TestCase("tru", TestName = "Malformed_ShortLiteral")]
    [TestCase("nul", TestName = "Malformed_ShortNull")]
    [TestCase("{} {}", TestName = "Malformed_TwoRoots")]
    [TestCase("[1] x", TestName = "Malformed_TrailingGarbage")]
    [TestCase("{\"a\":1,\"a\":2}", TestName = "Malformed_DuplicateKey")]
    [TestCase("// c\n{}", TestName = "Malformed_Comment")]
    [TestCase("{\"$type\":\"System.IO.File\",", TestName = "Malformed_HostileTruncated")]
    public void MalformedInputReturnsErrorWithoutThrowing(string text)
    {
      bool ok = true;
      JsonNode node = null;
      string error = null;
      Assert.DoesNotThrow(() => ok = JsonReader.TryParse(text, out node, out error));
      Assert.That(ok, Is.False);
      Assert.That(node.IsMissing, Is.True);
      Assert.That(error, Does.StartWith("line "));
    }

    [Test]
    public void NullTextAndLimits()
    {
      Assert.That(JsonReader.TryParse(null, out _, out string err), Is.False);
      Assert.That(err, Is.Not.Null);
      string deep = new string('[', 200) + new string(']', 200);
      Assert.That(JsonReader.TryParse(deep, out _, out err), Is.False);
      Assert.That(err, Does.Contain("nesting"));
      Assert.That(JsonReader.TryParse(new string('[', 100000), out _, out _), Is.False, "deep hostile input does not overflow the stack");
      Assert.That(JsonReader.TryParse("[1,2,3]", 64, 5, out _, out err), Is.False);
      Assert.That(err, Does.Contain("too long"));
      Assert.That(JsonReader.ParseOrNull("{"), Is.Null);
    }

    [Test]
    public void ErrorsReportLineAndColumn()
    {
      Assert.That(JsonReader.TryParse("{\n  \"a\": 1\n  \"b\": 2\n}", out _, out string err), Is.False);
      Assert.That(err, Does.StartWith("line 3, col 3"));
    }

    [Test]
    public void RandomGarbageNeverThrows()
    {
      var rng = new SimRandom(1UL).World;
      const string alphabet = "{}[]:,\"\\ntrufalse0123456789.-+eE \tuabc\u00e9";
      for (int i = 0; i < 3000; i++)
      {
        var sb = new StringBuilder();
        int len = rng.Range(0, 40);
        for (int k = 0; k < len; k++) sb.Append(alphabet[rng.NextInt(alphabet.Length)]);
        string text = sb.ToString();
        Assert.DoesNotThrow(() => JsonReader.TryParse(text, out _, out _), text);
      }
    }

    [Test]
    public void PathLookup()
    {
      var n = Parse("{\"escape\":{\"hideSec\":{\"1\":10,\"2\":18}},\"list\":[{\"id\":\"a\",\"v\":1},{\"id\":\"b\",\"v\":2}]}");
      Assert.That(n.Path("escape.hideSec.2").AsInt(), Is.EqualTo(18));
      Assert.That(n.Path("list.1.v").AsInt(), Is.EqualTo(2));
      Assert.That(n.Path("list.b.v").AsInt(), Is.EqualTo(2), "array lookup by id");
      Assert.That(n.Path("list.c.v").IsMissing, Is.True);
      Assert.That(n.Path("escape.nope.x").IsMissing, Is.True);
      Assert.That(n.Path("escape.").IsMissing, Is.True);
      Assert.That(n.Path(""), Is.SameAs(n));
    }

    [Test]
    public void WriterMisuseThrowsAndMissingIsReadOnly()
    {
      Assert.Throws<InvalidOperationException>(() => new JsonWriter().BeginObject().Value(1));
      Assert.Throws<InvalidOperationException>(() => new JsonWriter().BeginArray().EndObject());
      Assert.Throws<InvalidOperationException>(() => new JsonWriter().Value(1).Value(2));
      Assert.Throws<InvalidOperationException>(() => new JsonWriter().Name("x"));
      Assert.Throws<InvalidOperationException>(() => JsonNode.Missing.Set("a", 1));
      Assert.Throws<InvalidOperationException>(() => JsonNode.NewArray().Set("a", 1));
    }
  }
}
