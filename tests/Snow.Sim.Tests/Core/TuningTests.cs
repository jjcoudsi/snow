using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;

namespace Snow.Sim.Tests.Core
{
  public class TuningTests
  {
    /// <summary>Assets/SNOW/Resources/Data, found from the SimSourceDir metadata the csproj stamps in.</summary>
    internal static string DataDir()
    {
      var attr = typeof(TuningTests).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>()
        .First(a => a.Key == "SimSourceDir");
      return Path.GetFullPath(Path.Combine(attr.Value, "..", "..", "Resources", "Data"));
    }

    internal static string ReadData(string name)
    {
      string path = Path.Combine(DataDir(), name + ".json");
      if (!File.Exists(path)) return null;
      string text = File.ReadAllText(path);
      // A file that is empty or cut off mid-write (another process saving it) must fail loudly here, by name,
      // not be swallowed by DefsLoader's silent fall-back to code defaults.
      if (string.IsNullOrWhiteSpace(text))
        throw new InvalidDataException("Data file is empty (torn read or concurrent edit?): " + path);
      if (!JsonReader.TryParse(text, out _, out string parseErr))
        throw new InvalidDataException("Data file is truncated or malformed (torn read or concurrent edit?): " + path + ": " + parseErr);
      return text;
    }

    const string Sample = @"{
      ""version"": 1,
      ""escape"": { ""_src"": ""x"", ""hideSec"": { ""1"": 10, ""2"": 18 }, ""lostSightSec"": 0.5 },
      ""clock"": { ""daySec"": 900, ""resetTime"": ""06:00"", ""bad"": ""25:00"" },
      ""items"": [ { ""id"": ""fists"", ""damage"": 25 }, { ""id"": ""pistol"", ""damage"": 34 } ],
      ""names"": [ ""a"", 3, ""b"" ],
      ""nothing"": null
    }";

    static Tuning SampleTuning()
    {
      var t = new Tuning();
      Assert.That(t.TryAddFile("police", Sample, out string err), Is.True, err);
      return t;
    }

    [Test]
    public void GenericPathLookup()
    {
      var t = SampleTuning();
      Assert.That(t.Int("police.escape.hideSec.2"), Is.EqualTo(18));
      Assert.That(t.Double("police.escape.lostSightSec"), Is.EqualTo(0.5));
      Assert.That(t.Int("police.items.pistol.damage"), Is.EqualTo(34));
      Assert.That(t.Int("police.items.0.damage"), Is.EqualTo(25));
      Assert.That(t.ClockMinutes("police.clock.resetTime"), Is.EqualTo(360));
      Assert.That(t.ClockMinutes("police.clock.bad", -1), Is.EqualTo(-1));
      Assert.That(t.StringList("police.names"), Is.EqualTo(new[] { "a", "b" }));
      Assert.That(t.Has("police.nothing"), Is.False);
      Assert.That(t.Has("police.escape"), Is.True);
      Assert.That(t.Int("police.escape.hideSec.9", 77), Is.EqualTo(77));
      Assert.That(t.Int("nofile.a.b", 5), Is.EqualTo(5));
      Assert.That(t.Get("police").IsObject, Is.True);
    }

    [Test]
    public void StrictReaderRecordsMisses()
    {
      var t = SampleTuning();
      var r = new Tuning.Reader(t, null);
      Assert.That(r.Int("police.escape.hideSec.1"), Is.EqualTo(10));
      Assert.That(r.Errors, Is.Empty);
      Assert.That(r.Int("police.escape.hideSec.7", 3), Is.EqualTo(3));
      Assert.That(r.Long("police.escape.lostSightSec", 4), Is.EqualTo(4), "0.5 is not a whole number");
      Assert.That(r.ClockMinutes("police.clock.bad", 1), Is.EqualTo(1));
      Assert.That(r.OptLong("police.nothing", -1), Is.EqualTo(-1));
      Assert.That(r.Errors.Count, Is.EqualTo(3));
      Assert.That(r.Errors[0], Does.StartWith("police.escape.hideSec.7"));
    }

    [Test]
    public void BadFilesAreRejectedWithoutThrowing()
    {
      var t = new Tuning();
      Assert.That(t.TryAddFile("x", "{ broken", out string err), Is.False);
      Assert.That(err, Does.StartWith("x.json: line 1"));
      Assert.That(t.TryAddFile("x", "[1,2]", out err), Is.False);
      Assert.That(err, Does.Contain("root must be an object"));
      Assert.That(t.TryAddFile("a.b", "{}", out _), Is.False);
      Assert.That(t.TryAddFile("x", null, out _), Is.False);
      Assert.That(t.Files, Is.Empty);
    }

    [Test]
    public void LoaderReportsMissingFilesAndKeepsGoing()
    {
      GameDefs defs = null;
      Assert.DoesNotThrow(() => defs = DefsLoader.Load(name => name == "tuning" ? "{\"version\":1}" : null));
      Assert.That(defs.Ok, Is.False);
      Assert.That(defs.Errors, Has.Some.Contains("products.json: missing"));
      Assert.That(defs.Errors, Has.Some.StartsWith("tuning.start.dirty"));
      Assert.That(defs.Clock.DaySec, Is.EqualTo(900), "safe default");
      Assert.DoesNotThrow(() => DefsLoader.Load(_ => throw new IOException("disk")));
      Assert.DoesNotThrow(() => DefsLoader.Load(null));
    }

    // ---- the real data files (Assets/SNOW/Resources/Data) ---------------------------

    [Test]
    public void EveryRealDataFileParses()
    {
      foreach (string name in DefsLoader.FileNames)
      {
        string text = ReadData(name);
        Assert.That(text, Is.Not.Null, name + ".json not found in " + DataDir());
        Assert.That(JsonReader.TryParse(text, out JsonNode root, out string err), Is.True, name + ": " + err);
        Assert.That(root.IsObject, Is.True, name);
      }
      string strings = ReadData("strings/en") ?? throw new InvalidDataException("strings/en.json not found in " + DataDir());
      Assert.That(JsonReader.TryParse(strings, out _, out string sErr), Is.True, "strings/en.json: " + sErr);
    }

    [Test]
    public void RealDataLoadsIntoTypedDefs()
    {
      GameDefs defs = DefsLoader.Load(ReadData);
      Assert.That(defs.Errors, Is.Empty, string.Join("\n", defs.Errors));
      Assert.That(defs.Clock.DaySec, Is.GreaterThan(0));
      Assert.That(defs.Start.Day, Is.GreaterThanOrEqualTo(1));
      Assert.That(defs.Products.Enabled.Count, Is.GreaterThan(0));
      foreach (ProductDef p in defs.Products.Enabled)
      {
        Assert.That(p.PricePerCan, Is.GreaterThan(0), p.Id);
        Assert.That(defs.Products.QualityMul(p.Quality), Is.GreaterThan(0), p.Id);
      }
      Assert.That(defs.Economy.MixMin, Is.LessThanOrEqualTo(defs.Economy.MixMax));
      Assert.That(defs.Police.HideSecFor(1), Is.GreaterThan(0));
      Assert.That(defs.Data.Has("police.stars.capM1"), Is.True, "generic path access still works");
    }

    [Test]
    public void LoadingTwiceGivesIdenticalJson()
    {
      foreach (string name in DefsLoader.FileNames)
      {
        var n = JsonReader.ParseOrNull(ReadData(name));
        Assert.That(n, Is.Not.Null, name);
        string once = n.ToJson();
        Assert.That(JsonReader.ParseOrNull(once).ToJson(), Is.EqualTo(once), name);
        Assert.That(JsonNode.DeepEquals(JsonReader.ParseOrNull(once), n), Is.True, name);
      }
    }
  }

  public class GameStateTests
  {
    [Test]
    public void NewGameUsesTuningAndHasOnePlayer()
    {
      GameDefs defs = DefsLoader.Load(TuningTests.ReadData);
      var s = GameState.NewGame(42UL, defs);
      Assert.That(s.Players.Length, Is.EqualTo(GameState.MaxPlayers));
      Assert.That(GameState.MaxPlayers, Is.EqualTo(1));
      Assert.That(s.Player(0).Index, Is.EqualTo(0));
      Assert.That(s.Player(1), Is.Null);
      Assert.That(s.Player(-1), Is.Null);
      Assert.That(s.Player(0).Wallet.Dirty, Is.EqualTo(defs.Start.Dirty));
      Assert.That(s.Player(0).Wallet.Clean, Is.EqualTo(defs.Start.Clean));
      Assert.That(s.Clock.Day, Is.EqualTo(defs.Start.Day));
      Assert.That(s.Clock.MinuteOfDay, Is.EqualTo(defs.Start.TimeMinute));
      Assert.That(s.Clock.RealSecondsPerDay, Is.EqualTo(defs.Clock.DaySec));
      Assert.That(s.Rng.Seed, Is.EqualTo(42UL));
    }

    [Test]
    public void NewGameWithoutDefsIsStillUsable()
    {
      var s = GameState.NewGame(1UL, null);
      Assert.That(s.Clock.ToString(), Is.EqualTo("Day 1 08:00"));
      Assert.That(s.Player(0).Wallet.Dirty, Is.EqualTo(0));
    }

    [Test]
    public void IdsAndFlags()
    {
      var w = new WorldState();
      Assert.That(w.AllocateId(), Is.EqualTo(1));
      Assert.That(w.AllocateId(), Is.EqualTo(2));
      Assert.That(w.SetFlag("dex_repaid"), Is.True);
      Assert.That(w.SetFlag("a_first"), Is.True);
      Assert.That(w.SetFlag("dex_repaid"), Is.False);
      Assert.That(w.HasFlag("dex_repaid"), Is.True);
      Assert.That(w.HasFlag("nope"), Is.False);
      Assert.That(w.Flags, Is.EqualTo(new[] { "a_first", "dex_repaid" }), "sorted for stable saves");
    }

    [Test]
    public void SameSeedSameStreamsAcrossGames()
    {
      var a = GameState.NewGame(9UL, null);
      var b = GameState.NewGame(9UL, null);
      Assert.That(a.Rng.ToJson().ToJson(), Is.EqualTo(b.Rng.ToJson().ToJson()));
    }
  }
}
