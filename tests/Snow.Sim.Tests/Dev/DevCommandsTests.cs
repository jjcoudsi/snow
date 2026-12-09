// M1-23: dev commands (Sim/Dev/DevCommands.cs). Every M1 beat 0-17 is reachable by "skipto N", under the
// M1 defs and under the legacy runtime's rules; commands are deterministic; the dev panel is compiled out of
// release builds (every Game/Debug file sits inside #if DEVELOPMENT_BUILD || UNITY_EDITOR).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Snow.Sim.Customers;
using Snow.Sim.Dev;
using Snow.Sim.Save;
using Snow.Sim.Story;

namespace Snow.Sim.Tests.Dev
{
  static class DevRig
  {
    static GameDefs _defs;
    public static GameDefs Defs() => _defs ??= DefsLoader.Load(Snow.Sim.Tests.Core.TuningTests.ReadData);

    public static DevCommands M1(ulong seed = 7)
    {
      var defs = Defs();
      var s = GameState.NewGame(seed, defs, EconomyRules.FromDefs(defs));
      return new DevCommands(DevContext.FromDefs(s, defs, new EventQueue()));
    }

    /// <summary>What SimHost builds today: legacy economy, code-default story rules.</summary>
    public static DevCommands Legacy(ulong seed = 7)
    {
      var econ = EconomyRules.FromDefs(null);
      var s = GameState.NewGame(seed, null, econ);
      return new DevCommands(new DevContext { State = s, Econ = econ, Raids = RaidRules.Legacy(), Events = new EventQueue() });
    }

    public static string Snapshot(GameState s)
    {
      string text = SaveCodec.Write(SaveCodec.Capture(s, "2026-01-01T00:00:00Z", "dev"), out string err, pretty: false);
      Assert.That(err, Is.Null.Or.Empty, err);
      return text;
    }

    public static DevResult Ok(this DevCommands d, string line)
    {
      DevResult r = d.Execute(line);
      Assert.That(r.Ok, Is.True, line + " -> " + r.Message);
      return r;
    }
  }

  public class DevBeatTests
  {
    static IEnumerable<int> Beats() => Enumerable.Range(0, StoryBeats.Count);

    static void AssertAtBeat(DevCommands d, int n)
    {
      WorldState w = d.Context.State.World;
      for (int i = 0; i < StoryBeats.Count; i++)
        Assert.That(StoryBeats.HasFired(w, (Beat)i), Is.EqualTo(i <= n), "beat " + i + " after skipto " + n);
      Assert.That(StoryBeats.Latest(w), Is.EqualTo(n));
    }

    [TestCaseSource(nameof(Beats))]
    public void EveryBeatIsReachable_M1Defs(int n)
    {
      Assert.That(DevRig.Defs().Ok, Is.True, string.Join("\n", DevRig.Defs().Errors));
      var d = DevRig.M1();
      d.Ok("skipto " + n);
      AssertAtBeat(d, n);
    }

    [TestCaseSource(nameof(Beats))]
    public void EveryBeatIsReachable_LegacyRuntime(int n)
    {
      var d = DevRig.Legacy();
      d.Ok("skipto " + n);
      AssertAtBeat(d, n);
    }

    [Test]
    public void BeatsCanBeReachedOneAtATime()
    {
      var d = DevRig.M1();
      for (int n = 0; n < StoryBeats.Count; n++) { d.Ok("skipto " + n); AssertAtBeat(d, n); }
    }

    [Test]
    public void BeatStateMatchesTheStory()
    {
      var d = DevRig.M1();
      GameState s = d.Context.State;
      d.Ok("skipto 3");
      Assert.That(s.Dex.FrontGiven, Is.True);
      Assert.That(s.Dex.Owed, Is.EqualTo(d.Context.Dex.FrontOwed));
      Assert.That(new Inventory(s.Players[0].Inventory).PackCount, Is.GreaterThanOrEqualTo(d.Context.Dex.FrontPacks));

      d.Ok("skipto 12");
      Assert.That(s.Dex.FirstFrontRepaid, Is.True);
      Assert.That(s.World.HasFlag(d.Context.Dex.RepaidFlag), Is.True);
      var regs = new Regulars(s.Customers.Regulars, d.Context.Regulars, new Pcg32(1, 1));
      Assert.That(regs.IsActive("skater_jo"), Is.True);
      Assert.That(regs.IsActive("brenda"), Is.True);

      d.Ok("skipto 17");
      Assert.That(s.World.HasFlag(DevCommands.PistolFlag), Is.True);
      Assert.That(s.Clock.Day, Is.GreaterThanOrEqualTo(d.Context.Gate.MinDay));
      Assert.That(StoryBeats.Stage2GateOpen(d.Context.Gate, s.Dex, regs.StageGateTrustMet(), s.Clock.Day), Is.True);
    }

    [Test]
    public void BeatNamesAndBadBeatsParse()
    {
      var d = DevRig.M1();
      d.Ok("skipto PayDex");
      Assert.That(StoryBeats.Latest(d.Context.State.World), Is.EqualTo(12));
      Assert.That(d.Execute("skipto 18").Ok, Is.False);
      Assert.That(d.Execute("skipto -1").Ok, Is.False);
      Assert.That(d.Execute("skipto nope").Ok, Is.False);
      Assert.That(DevCommands.ParseBeat("beat17", out Beat b) && b == Beat.StageGate, Is.True);
    }

    [Test]
    public void SkipToPushesBeatFiredEventsInOrder()
    {
      var d = DevRig.M1();
      d.Ok("skipto 5");
      var list = new List<SimEvent>();
      d.Context.Events.Drain(list);
      var beats = list.Where(e => e.Kind == SimEventKind.BeatFired).Select(e => e.Value).ToArray();
      Assert.That(beats, Is.EqualTo(new[] { 0, 1, 2, 3, 4, 5 }));
    }
  }

  public class DevCommandTests
  {
    static readonly string[] Script =
    {
      "cash 500 dirty", "cash clean 250", "stars 2", "known 0.6", "give street_cut 2 mix 4", "spawn robber",
      "raids on", "time 21:30", "skipto 17", "stars 0", "give pistol", "tp dex", "cash -100",
    };

    [Test]
    public void SameCommandsSameState()
    {
      var a = DevRig.M1(42); var b = DevRig.M1(42);
      a.RunAll(Script); b.RunAll(Script);
      Assert.That(DevRig.Snapshot(a.Context.State), Is.EqualTo(DevRig.Snapshot(b.Context.State)));
      var ra = new List<SimEvent>(); var rb = new List<SimEvent>();
      a.Context.Events.Drain(ra); b.Context.Events.Drain(rb);
      Assert.That(ra.Select(e => e.ToString()), Is.EqualTo(rb.Select(e => e.ToString())));
    }

    [Test]
    public void CommandsDrawNoRandomness()
    {
      var d = DevRig.M1(42);
      string before = d.Context.State.Rng.Street.State.ToString() + d.Context.State.Rng.Police.State + d.Context.State.Rng.Story.State;
      d.RunAll(Script);
      string after = d.Context.State.Rng.Street.State.ToString() + d.Context.State.Rng.Police.State + d.Context.State.Rng.Story.State;
      Assert.That(after, Is.EqualTo(before));
    }

    [Test]
    public void LegacyScriptIsDeterministicToo()
    {
      var a = DevRig.Legacy(3); var b = DevRig.Legacy(3);
      a.RunAll(Script); b.RunAll(Script);
      Assert.That(DevRig.Snapshot(a.Context.State), Is.EqualTo(DevRig.Snapshot(b.Context.State)));
    }

    [Test]
    public void Cash()
    {
      var d = DevRig.M1();
      WalletState w = d.Context.State.Players[0].Wallet;
      long dirty = w.Dirty, clean = w.Clean;
      d.Ok("cash 500"); d.Ok("cash dirty 25"); d.Ok("cash 70 clean"); d.Ok("cash $5");
      Assert.That((w.Dirty, w.Clean), Is.EqualTo((dirty + 530, clean + 70)));
      d.Ok("cash -999999 dirty");
      Assert.That(w.Dirty, Is.EqualTo(0));
      Assert.That(d.Execute("cash lots").Ok, Is.False);
      Assert.That(d.Execute("cash").Ok, Is.False);
    }

    [Test]
    public void StarsClampToCapAndClear()
    {
      var d = DevRig.M1();
      var ps = d.Context.State.Police;
      d.Ok("stars 9");
      Assert.That(ps.StarLevel, Is.EqualTo(d.Context.Perception.StarsCap));
      Assert.That(ps.Wanted, Is.True);
      d.Ok("stars 0");
      Assert.That((ps.StarLevel, ps.Wanted), Is.EqualTo((0, false)));
      Assert.That(ps.Known, Is.GreaterThan(0f), "clearing stars starts Known like a real escape");
    }

    [Test]
    public void SpawnQueuesEachType()
    {
      var d = DevRig.M1();
      foreach (var (cmd, type) in new[] { ("buyer", StreetType.Buyer), ("haggler", StreetType.Haggler), ("robber", StreetType.Robber), ("caller", StreetType.Caller) })
      {
        DevResult r = d.Ok("spawn " + cmd);
        Assert.That(r.Request, Is.EqualTo(DevRequest.SpawnStreet));
        Assert.That(r.Customer.Type, Is.EqualTo(type));
        Assert.That(d.TakeSpawn(out StreetCustomer c) && c.Type == type, Is.True);
      }
      Assert.That(d.TakeSpawn(out _), Is.False);
      Assert.That(d.Execute("spawn dragon").Ok, Is.False);
    }

    [Test]
    public void RaidsToggleTheBoundRules()
    {
      var d = DevRig.Legacy();
      Assert.That(d.Context.Raids.RaidsEnabled, Is.False);
      d.Ok("raids on"); Assert.That(d.Context.Raids.RaidsEnabled, Is.True);
      d.Ok("raids"); Assert.That(d.Context.Raids.RaidsEnabled, Is.False);
      var noRules = new DevCommands(new DevContext { State = GameState.NewGame(1, null) });
      Assert.That(noRules.Execute("raids on").Ok, Is.False);
    }

    [Test]
    public void TimeOnlyRunsForward()
    {
      var d = DevRig.M1();
      GameClock c = d.Context.State.Clock;
      int day = c.Day;
      d.Ok("time 21:00");
      Assert.That((c.Day, c.MinuteOfDay), Is.EqualTo((day, 21 * 60)));
      d.Ok("time 07:30");
      Assert.That((c.Day, c.MinuteOfDay), Is.EqualTo((day + 1, 7 * 60 + 30)));
      Assert.That(d.Context.State.Players[0].Wallet.LimitsDay, Is.EqualTo(day + 1), "06:00 rollover resets the limits day");
      d.Ok("time 12:00 day 5");
      Assert.That((c.Day, c.MinuteOfDay), Is.EqualTo((5, 12 * 60)));
      Assert.That(d.Execute("time 12:00 day 2").Ok, Is.False);
      Assert.That(d.Execute("time 25:00").Ok, Is.False);
    }

    [Test]
    public void GiveProductAndPistol()
    {
      var d = DevRig.M1();
      var bag = new Inventory(d.Context.State.Players[0].Inventory);
      d.Ok("give beach_powder 2 mix 5");
      Assert.That(bag.Items.Count(i => i.ProductId == "beach_powder" && i.Mix == 5), Is.EqualTo(2));
      Assert.That(d.Execute("give unobtainium").Ok, Is.False);
      Assert.That(d.Execute("give street_cut 1 mix 99").Ok, Is.False);
      DevResult r = d.Ok("give pistol");
      Assert.That(r.Request, Is.EqualTo(DevRequest.GivePistol));
      Assert.That(d.Context.State.World.HasFlag(DevCommands.PistolFlag), Is.True);
    }

    [Test]
    public void TeleportAsksTheRuntime()
    {
      var d = DevRig.M1();
      foreach (var spot in DevCommands.KeySpots)
      {
        DevResult r = d.Ok("tp " + spot);
        Assert.That((r.Request, r.Spot), Is.EqualTo((DevRequest.Teleport, spot)));
      }
      Assert.That(d.Execute("tp ../etc").Ok, Is.False);
      Assert.That(d.Execute("tp").Ok, Is.False);
    }

    [Test]
    public void BadInputNeverThrows()
    {
      var d = DevRig.M1();
      foreach (var line in new[] { null, "", "   ", "frobnicate", "stars", "stars x", "known", "known nan", "give", "time", "spawn", "HELP" })
        Assert.DoesNotThrow(() => d.Execute(line), line ?? "null");
      Assert.That(d.Execute("HELP").Request, Is.EqualTo(DevRequest.Help));
    }
  }

  public class DevPanelStrippingTests
  {
    static string ScriptsDir => Snow.Sim.Tests.Text.LocTestPaths.ScriptsDir;

    [Test]
    public void EveryDebugFileIsDevBuildOnly()
    {
      string dir = Path.Combine(ScriptsDir, "Game", "Debug");
      Assert.That(Directory.Exists(dir), Is.True, dir);
      string[] files = Directory.GetFiles(dir, "*.cs", SearchOption.AllDirectories);
      Assert.That(files, Is.Not.Empty);
      foreach (var f in files)
      {
        var code = File.ReadAllLines(f).Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith("//", StringComparison.Ordinal)).ToList();
        Assert.That(code.First(), Is.EqualTo("#if DEVELOPMENT_BUILD || UNITY_EDITOR"), Path.GetFileName(f) + " must open with the dev-build guard");
        Assert.That(code.Last(), Is.EqualTo("#endif"), Path.GetFileName(f) + " must close the dev-build guard last");
      }
    }

    [Test]
    public void NothingOutsideDebugAndEditorNamesThePanel()
    {
      // A release-build file that referenced DevPanel would not compile once it is stripped; keep every
      // caller inside a guard (the SnowGame hook is wrapped in the same #if).
      var hits = new List<string>();
      foreach (var f in Directory.GetFiles(ScriptsDir, "*.cs", SearchOption.AllDirectories))
      {
        string rel = Path.GetRelativePath(ScriptsDir, f).Replace('\\', '/');
        if (rel.StartsWith("Game/Debug/", StringComparison.Ordinal) || rel.StartsWith("Editor/", StringComparison.Ordinal)) continue;
        string[] lines = File.ReadAllLines(f);
        int depth = 0;
        for (int i = 0; i < lines.Length; i++)
        {
          string l = lines[i].Trim();
          if (l.StartsWith("#if", StringComparison.Ordinal) && l.Contains("DEVELOPMENT_BUILD")) depth++;
          else if (l.StartsWith("#endif", StringComparison.Ordinal) && depth > 0) depth--;
          else if (depth == 0 && l.Contains("DevPanel") && !l.StartsWith("//", StringComparison.Ordinal)) hits.Add(rel + ":" + (i + 1));
        }
      }
      Assert.That(hits, Is.Empty, "unguarded DevPanel references:\n" + string.Join("\n", hits));
    }
  }
}
