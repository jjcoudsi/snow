using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using NUnit.Framework;
using Snow.Game.Save;
using Snow.Sim.Police;
using Snow.Sim.Save;

namespace Snow.Sim.Tests.Save
{
  public class SaveCodecTests
  {
    internal static string FixturePath(string name)
    {
      var attr = typeof(SaveCodecTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().First(a => a.Key == "SimSourceDir");
      return Path.GetFullPath(Path.Combine(attr.Value, "..", "..", "..", "..", "tests", "fixtures", name));
    }

    /// <summary>A mid-game state touching every module, built only through sim rules and fields.</summary>
    internal static GameState BusyState()
    {
      var econ = EconomyRules.FromDefs(DefsLoader.Load(Snow.Sim.Tests.Core.TuningTests.ReadData));
      var s = GameState.NewGame(0x5A0E_2026UL, null, econ);
      s.Clock = GameClock.FromSave(GameClock.AbsoluteSeconds(2, 14 * 60 + 25) + 17, 3);
      s.PlaySeconds = 1834.25;
      PlayerState p = s.Player(0);
      var w = new Wallet(p.Wallet, econ);
      w.Earn(1234);
      w.Launder("snowcap_v2", s.Clock.Day, 150);
      var bag = new Inventory(p.Inventory);
      bag.TryAddCans("street_cut", 7);
      bag.TryAdd(new PackItem("street_cut", 3)); bag.TryAdd(new PackItem("street_cut", 3)); bag.TryAdd(new PackItem("street_cut", 2));
      p.PackMix = 4; p.PackProduct = "street_cut"; p.Health = 73;
      StashState motel = s.World.FindStash("motel");
      motel.Heat = 41.6; motel.LooseCans.Add(new CanStack { ProductId = "street_cut", Count = 5 });
      s.World.SetFlag("dex_repaid"); s.World.SetFlag("a_first");

      var board = new OrderBoard(s.Customers, new OrderRules(), s.Rng.Street, s.World);
      board.Reset(); board.NotifyPacked();
      board.TrySpawn(s.Clock); board.TrySpawn(s.Clock);
      s.Customers.Rep = 4;

      s.Police.Suspicion = 12.5f; s.Police.StarLevel = 2; s.Police.Known = 0.375f; s.Police.StopAnchor = new V3(1.5f, 0, -2.25f);
      s.Police.AddCop(s.World.AllocateId(), new V3(10, 0, 20.5f), CopMode.Patrol);

      var raidRules = RaidRules.Legacy(); raidRules.RaidsEnabled = true;
      var raids = new RaidSystem(s.Raids, raidRules);
      motel.Heat = 120;
      raids.Tick(0.05, s.Clock, s.World, s.Police);
      raids.SpawnSquad(s.World, s.Police, new V3(0, 0, 0), new V3(30, 0, 4));
      s.Raids.Active.OverdueSec = 3.5;

      s.Dealer.Hired = true; s.Dealer.Box = 77; s.Dealer.Timer = 4.25;
      s.Dealer.Stock.Add(new PackStack { ProductId = "street_cut", Mix = 2, Count = 1 });
      s.Saturation.Entries.Add(new SatEntry { ZoneId = "boardwalk", ProductId = "street_cut", Ppm = 960000, AtSec = s.Clock.TotalSeconds });
      s.Story.DebtPaid = 500; s.Story.Stats.Sold = 3;
      s.Story.Inbox.Add(new Snow.Sim.Story.InboxMessage { Id = 1, From = "vince", TextId = "vince.open.02", Day = 1, Minute = 480 });
      s.Rng.Combat.NextUInt(); s.Rng.Events.NextUInt();
      return s;
    }

    static string Save(GameState s, string label = null)
    {
      string text = SaveCodec.Write(SaveCodec.Capture(s, null, label), out string err);
      Assert.That(err, Is.Null);
      return text;
    }

    static LoadResult LoadOk(string text)
    {
      LoadResult r = SaveCodec.Load(text);
      Assert.That(r.Ok, Is.True, r.ReasonKey + ": " + r.Detail);
      return r;
    }

    [Test]
    public void SaveLoadSaveIsByteIdentical()
    {
      string a = Save(BusyState(), "Day 2 · 14:25 · $1,234");
      string b = Save(LoadOk(a).Data.State, "Day 2 · 14:25 · $1,234");
      Assert.That(b, Is.EqualTo(a));
      string compact = SaveCodec.Write(SaveCodec.Capture(BusyState()), out _, pretty: false);
      Assert.That(SaveCodec.Write(SaveCodec.Capture(SaveCodec.Load(compact).Data.State), out _, pretty: false), Is.EqualTo(compact));
    }

    [Test]
    public void RoundTripKeepsModulesClockAndRng()
    {
      GameState s0 = BusyState();
      GameState s = LoadOk(Save(s0)).Data.State;
      Assert.That(s.Clock.TotalSeconds, Is.EqualTo(s0.Clock.TotalSeconds));
      Assert.That(s.Clock.SubTickRemainder, Is.EqualTo(3));
      Assert.That(s.Rng.ToJson().ToJson(), Is.EqualTo(s0.Rng.ToJson().ToJson()));
      Assert.That(s.Rng.Combat.NextUInt(), Is.EqualTo(s0.Rng.Combat.NextUInt())); // same next roll: no save-scumming
      Assert.That(s.PlaySeconds, Is.EqualTo(1834.25));
      Assert.That((s.Player(0).Wallet.Dirty, s.Player(0).Wallet.Clean), Is.EqualTo((s0.Player(0).Wallet.Dirty, s0.Player(0).Wallet.Clean)));
      Assert.That(s.Player(0).Wallet.LaunderedToday.Single().Amount, Is.EqualTo(150));
      Assert.That(s.Player(0).Inventory.Packs.Count, Is.EqualTo(2));
      Assert.That(s.Player(0).PackProduct, Is.EqualTo("street_cut"));
      Assert.That(s.World.Flags, Is.EqualTo(new[] { "a_first", "dex_repaid" }));
      Assert.That(s.Customers.Orders.Select(o => o.Id), Is.EqualTo(s0.Customers.Orders.Select(o => o.Id)));
      Assert.That(s.Police.StarLevel, Is.EqualTo(2));
      Assert.That(s.Police.Known, Is.EqualTo(0.375f));
      Assert.That(s.Police.StopAnchor, Is.EqualTo(new V3(1.5f, 0, -2.25f)));
      Assert.That(s.Police.Cops.Count, Is.EqualTo(s0.Police.Cops.Count));
      Assert.That(s.Raids.Active.Squad, Is.EqualTo(s0.Raids.Active.Squad));
      Assert.That(s.Raids.Active.Targets[1], Is.EqualTo(s0.Raids.Active.Targets[1]));
      Assert.That(s.Dealer.Stock.Single().Mix, Is.EqualTo(2));
      Assert.That(s.Saturation.Entries.Single().ZoneId, Is.EqualTo("boardwalk"));
      Assert.That(s.Story.Inbox.Single().TextId, Is.EqualTo("vince.open.02"));
      Assert.That(s.World.NextId, Is.EqualTo(s0.World.NextId));
    }

    [Test]
    public void EnvelopeHasTheDocumentedKeysInOrder()
    {
      JsonNode root = JsonReader.ParseOrNull(Save(BusyState(), "x"));
      var keys = Enumerable.Range(0, root.Count).Select(root.KeyAt).ToArray();
      Assert.That(keys, Is.EqualTo(new[] { "schemaVersion", "gameVersion", "playSeconds", "label", "rng", "clock", "state", "crc32" }));
      Assert.That(root["schemaVersion"].AsInt(), Is.EqualTo(1));
      Assert.That(root["playSeconds"].AsLong(), Is.EqualTo(1834));
      Assert.That(root.Path("rng.streams").Count, Is.GreaterThanOrEqualTo(6));
      Assert.That(root["state"].Has("Clock"), Is.False);
      Assert.That(root["state"].Has("Rng"), Is.False);
      Assert.That(root.Path("state.Police").Has("StarLevel"), Is.True);
    }

    [Test]
    public void ClockRescalesWhenDayLengthChanged()
    {
      GameState s = LoadOk(Save(BusyState())).Data.State;
      LoadResult r = SaveCodec.Load(Save(s), realSecondsPerDay: 1800);
      Assert.That(r.Ok, Is.True);
      Assert.That(r.Data.State.Clock.TotalSeconds, Is.EqualTo(s.Clock.TotalSeconds));
      Assert.That(r.Data.State.Clock.RealSecondsPerDay, Is.EqualTo(1800));
    }

    // ---- corrupt input ----------------------------------------------------------------------------

    [TestCase(null, SaveReason.Empty)]
    [TestCase("", SaveReason.Empty)]
    [TestCase("   ", SaveReason.Empty)]
    [TestCase("not json", SaveReason.Parse)]
    [TestCase("[1,2,3]", SaveReason.Parse)]
    [TestCase("{\"schemaVersion\":1}", SaveReason.Crc)]
    [TestCase("\u0000\u0001\u0002garbage￿", SaveReason.Parse)]
    public void GarbageGivesACleanReason(string text, string reason)
    {
      LoadResult r = SaveCodec.Load(text);
      Assert.That(r.Ok, Is.False);
      Assert.That(r.ReasonKey, Is.EqualTo(reason));
      Assert.That(r.Data, Is.Null);
    }

    [Test]
    public void EveryTruncationFailsCleanly()
    {
      string text = Save(BusyState());
      for (int len = 0; len < text.Length; len += Math.Max(1, text.Length / 400))
      {
        LoadResult r = SaveCodec.Load(text.Substring(0, len));
        Assert.That(r.Ok, Is.False, "length " + len);
        Assert.That(r.ReasonKey, Is.Not.Null);
      }
    }

    [Test]
    public void FlippedByteIsCaughtByCrc()
    {
      string text = Save(BusyState());
      int at = text.IndexOf("\"Dirty\": ", StringComparison.Ordinal) + 9;
      string tampered = text.Substring(0, at) + "9" + text.Substring(at);
      LoadResult r = SaveCodec.Load(tampered);
      Assert.That((r.Ok, r.ReasonKey), Is.EqualTo((false, SaveReason.Crc)));
    }

    [Test]
    public void RandomMutationsNeverThrow()
    {
      string text = Save(BusyState());
      var rng = new SimRandom(99).World;
      for (int i = 0; i < 300; i++)
      {
        var sb = new StringBuilder(text);
        int n = 1 + rng.NextInt(4);
        for (int k = 0; k < n; k++) sb[rng.NextInt(sb.Length)] = (char)(32 + rng.NextInt(95));
        Assert.DoesNotThrow(() => SaveCodec.Load(sb.ToString()));
      }
    }

    static string Resign(JsonNode root)
    {
      var body = JsonNode.NewObject();
      for (int i = 0; i < root.Count; i++) if (root.KeyAt(i) != "crc32") body.Set(root.KeyAt(i), root.ValueAt(i));
      body.Set("crc32", Crc32.Hex(Encoding.UTF8.GetBytes(body.ToJson())));
      return body.ToJson(true);
    }

    [Test]
    public void ValidCrcButWrongTypesIsInvalidNotAThrow()
    {
      JsonNode root = JsonReader.ParseOrNull(Save(BusyState()));
      root["state"]["Players"][0]["Wallet"].Set("Dirty", "lots");
      LoadResult r = SaveCodec.Load(Resign(root));
      Assert.That((r.Ok, r.ReasonKey), Is.EqualTo((false, SaveReason.Invalid)));
      Assert.That(r.Detail, Does.Contain("Dirty"));
    }

    [Test]
    public void NegativeMoneyWithValidCrcIsRefused()
    {
      JsonNode root = JsonReader.ParseOrNull(Save(BusyState()));
      root["state"]["Players"][0]["Wallet"].Set("Clean", -5);
      Assert.That(SaveCodec.Load(Resign(root)).ReasonKey, Is.EqualTo(SaveReason.Invalid));
    }

    [Test]
    public void MissingFieldsKeepDefaultsAndUnknownKeysAreIgnored()
    {
      JsonNode root = JsonReader.ParseOrNull(Save(BusyState()));
      var state = root["state"];
      var trimmed = JsonNode.NewObject();
      for (int i = 0; i < state.Count; i++) if (state.KeyAt(i) != "Saturation" && state.KeyAt(i) != "Dealer") trimmed.Set(state.KeyAt(i), state.ValueAt(i));
      trimmed.Set("FutureThing", 42);
      root.Set("state", trimmed);
      LoadResult r = SaveCodec.Load(Resign(root));
      Assert.That(r.Ok, Is.True, r.Detail);
      Assert.That(r.Data.State.Saturation.Entries, Is.Empty);
      Assert.That(r.Data.State.Dealer.Hired, Is.False);
    }

    [Test]
    public void TooBigIsRefusedBeforeParsing()
    {
      Assert.That(SaveCodec.Load(new string(' ', 10) + new string('x', SaveData.MaxBytes)).ReasonKey, Is.EqualTo(SaveReason.TooBig));
    }

    // ---- migration --------------------------------------------------------------------------------

    [Test]
    public void NewerSchemaIsRefused()
    {
      JsonNode root = JsonReader.ParseOrNull(Save(BusyState()));
      root.Set("schemaVersion", 2);
      Assert.That(SaveCodec.Load(Resign(root)).ReasonKey, Is.EqualTo(SaveReason.Newer));
    }

    [Test]
    public void V2HookChainsAStepAndMarksMigrated()
    {
      var steps = new Dictionary<int, SaveMigrator.Step>
      {
        [1] = root => { root["state"].Set("World", root["state"]["World"]); return null; },
      };
      var m = new SaveMigrator(2, steps);
      LoadResult r = SaveCodec.Load(Save(BusyState()), migrator: m);
      Assert.That(r.Ok, Is.True, r.Detail);
      Assert.That(r.Migrated, Is.True);
      Assert.That(r.Data.SchemaVersion, Is.EqualTo(2));
    }

    [Test]
    public void MissingOrThrowingStepIsACleanMigrateError()
    {
      string text = Save(BusyState());
      Assert.That(SaveCodec.Load(text, migrator: new SaveMigrator(3, new Dictionary<int, SaveMigrator.Step>())).ReasonKey, Is.EqualTo(SaveReason.Migrate));
      var boom = new SaveMigrator(2, new Dictionary<int, SaveMigrator.Step> { [1] = _ => throw new InvalidOperationException("x") });
      Assert.That(SaveCodec.Load(text, migrator: boom).ReasonKey, Is.EqualTo(SaveReason.Migrate));
    }

    [Test]
    public void FrozenFixtureV1LoadsKeepsValuesAndResavesIdempotently()
    {
      string path = FixturePath("save_v1.json");
      // Frozen: written once by this build (schema 1). Never regenerate; a schema bump adds save_v2.json.
      Assert.That(File.Exists(path), Is.True, path);
      string text = File.ReadAllText(path, new UTF8Encoding(false)).Replace("\r\n", "\n");
      LoadResult r = LoadOk(text);
      Assert.That(r.Data.SchemaVersion, Is.EqualTo(1));
      Assert.That(r.Data.Label, Is.EqualTo("Day 2 · 14:25 · $1,234"));
      // Fields added since the fixture load as defaults, so the re-save may grow; it must keep every value
      // the fixture had and be stable from then on.
      string resaved = Save(r.Data.State, r.Data.Label);
      Assert.That(Save(LoadOk(resaved).Data.State, r.Data.Label), Is.EqualTo(resaved));
      JsonNode before = JsonReader.ParseOrNull(text), after = JsonReader.ParseOrNull(resaved);
      foreach (string key in new[] { "rng", "clock", "state", "playSeconds", "label", "gameVersion" })
        AssertSubset(before[key], after[key], key);
    }

    /// <summary>Exact bytes of today's shape. After a deliberate field change, regenerate with
    /// SNOW_UPDATE_GOLDEN=1 dotnet test tests/Snow.sln -c Release --filter Name=GoldenMatchesCurrentShape
    /// and review the diff. The frozen v1 fixture is never regenerated.</summary>
    [Test]
    public void GoldenMatchesCurrentShape()
    {
      string path = FixturePath("save_golden.json");
      string now = Save(BusyState(), "Day 2 · 14:25 · $1,234");
      if (Environment.GetEnvironmentVariable("SNOW_UPDATE_GOLDEN") == "1")
      {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, now, new UTF8Encoding(false));
      }
      Assert.That(File.Exists(path), Is.True, "missing golden: run with SNOW_UPDATE_GOLDEN=1 (see summary)");
      string golden = File.ReadAllText(path, new UTF8Encoding(false)).Replace("\r\n", "\n");
      Assert.That(now, Is.EqualTo(golden), "save shape changed: if intended, regenerate the golden (see summary)");
    }

    /// <summary>Fields deliberately deleted since schema 1 (a v1 save still loads; the old value is dropped).</summary>
    static readonly HashSet<string> RemovedSinceV1 = new HashSet<string>
    {
      "state.Story.Strikes", // M1 legacy removal: strikes are gone (Caught outcomes replace them)
      "state.Story.End", "state.Story.EndAmount", "state.Story.SummaryDue", // TD C3: legacy run end / debt due
    };

    /// <summary>Every key and value in <paramref name="a"/> exists, equal, in <paramref name="b"/>
    /// (except <see cref="RemovedSinceV1"/>).</summary>
    static void AssertSubset(JsonNode a, JsonNode b, string path)
    {
      if (a.IsObject)
      {
        Assert.That(b.IsObject, Is.True, path);
        for (int i = 0; i < a.Count; i++)
        {
          string sub = path + "." + a.KeyAt(i);
          if (RemovedSinceV1.Contains(sub)) continue;
          AssertSubset(a.ValueAt(i), b[a.KeyAt(i)], sub);
        }
        return;
      }
      if (a.IsArray)
      {
        Assert.That(b.IsArray && b.Count == a.Count, Is.True, path);
        for (int i = 0; i < a.Count; i++) AssertSubset(a[i], b[i], path + "[" + i + "]");
        return;
      }
      Assert.That(JsonNode.DeepEquals(a, b), Is.True, path + ": " + a.ToJson() + " vs " + b.ToJson());
    }
  }

  public class SaveStoreTests
  {
    string _dir;

    [SetUp] public void SetUp() { _dir = Path.Combine(Path.GetTempPath(), "snow-save-" + Guid.NewGuid().ToString("N")); }
    [TearDown] public void TearDown() { try { Directory.Delete(_dir, true); } catch (Exception) { } }

    static string Text(int dirty)
    {
      GameState s = SaveCodecTests.BusyState();
      s.Player(0).Wallet.Dirty = dirty;
      return SaveCodec.Write(SaveCodec.Capture(s), out _);
    }

    [Test]
    public void FirstWriteThenReplaceKeepsBackupAndNoTmp()
    {
      string path = Path.Combine(_dir, "saves", "slot1.json");
      Assert.That(SaveStore.TryWrite(path, Text(100), out string e1), Is.True, e1);
      Assert.That(File.Exists(SaveStore.BakPath(path)), Is.False);
      Assert.That(SaveStore.TryWrite(path, Text(200), out string e2), Is.True, e2);
      Assert.That(File.Exists(SaveStore.TmpPath(path)), Is.False);
      LoadResult main = SaveStore.Load(path, t => SaveCodec.Load(t));
      Assert.That(main.Ok && !main.FromBackup, Is.True);
      Assert.That(main.Data.State.Player(0).Wallet.Dirty, Is.EqualTo(200));
      LoadResult bak = SaveCodec.Load(File.ReadAllText(SaveStore.BakPath(path)));
      Assert.That(bak.Data.State.Player(0).Wallet.Dirty, Is.EqualTo(100));
      Assert.That(File.ReadAllBytes(path).Take(3), Is.Not.EqualTo(new byte[] { 0xEF, 0xBB, 0xBF })); // no BOM
    }

    [Test]
    public void CorruptMainFallsBackToBak()
    {
      string path = Path.Combine(_dir, "slot2.json");
      SaveStore.TryWrite(path, Text(100), out _);
      SaveStore.TryWrite(path, Text(200), out _);
      File.WriteAllText(path, "{\"schemaVersion\":1,\"trunc");
      LoadResult r = SaveStore.Load(path, t => SaveCodec.Load(t));
      Assert.That(r.Ok, Is.True);
      Assert.That(r.FromBackup, Is.True);
      Assert.That(r.Data.State.Player(0).Wallet.Dirty, Is.EqualTo(100));
    }

    [Test]
    public void MissingFilesAndBadPathsAreCleanErrors()
    {
      LoadResult r = SaveStore.Load(Path.Combine(_dir, "nope.json"), t => SaveCodec.Load(t));
      Assert.That((r.Ok, r.ReasonKey), Is.EqualTo((false, SaveReason.Io)));
      Assert.That(SaveStore.TryWrite("", "x", out string err), Is.False);
      Assert.That(err, Is.Not.Null);
      Assert.That(SaveStore.TryWrite(Path.Combine(_dir, "bad\0name.json"), "x", out _), Is.False);
    }

    [Test]
    public void HugeFileIsRefusedWithoutReading()
    {
      string path = Path.Combine(_dir, "big.json");
      Directory.CreateDirectory(_dir);
      using (var fs = new FileStream(path, FileMode.Create)) fs.SetLength(SaveData.MaxBytes + 1L);
      Assert.That(SaveStore.Load(path, t => SaveCodec.Load(t)).ReasonKey, Is.EqualTo(SaveReason.TooBig));
    }
    // ---- M1-16 F5: phone read marks ---------------------------------------------------------------

    [Test]
    public void ReadIdsRoundTripSortedAndUnique()
    {
      var s = SaveCodecTests.BusyState();
      string text = SaveCodec.Write(SaveCodec.Capture(s, null, null, new List<int> { 9, 3, 9, 5 }), out string err);
      Assert.That(err, Is.Null);
      LoadResult r = SaveCodec.Load(text);
      Assert.That(r.Ok, Is.True, r.Detail);
      Assert.That(r.Data.ReadIds, Is.EqualTo(new[] { 3, 5, 9 }));
      string again = SaveCodec.Write(SaveCodec.Capture(r.Data.State, null, null, r.Data.ReadIds), out _);
      Assert.That(again, Is.EqualTo(text), "deterministic with read marks");
    }

    [Test]
    public void SaveWithoutReadIdsLoadsWithNoneRead()
    {
      string text = SaveCodec.Write(SaveCodec.Capture(SaveCodecTests.BusyState()), out _);
      Assert.That(text, Does.Not.Contain("readIds"), "nothing read keeps the old layout");
      LoadResult r = SaveCodec.Load(text);
      Assert.That(r.Ok, Is.True, r.Detail);
      Assert.That(r.Data.ReadIds, Is.Not.Null.And.Empty);
    }
  }
}
