// M1-23 review (qa-tester, not the author): adversarial tests for Sim/Dev/DevCommands and the release strip of
// Game/Debug/DevPanel. Malformed input never throws (fuzz + extreme numbers), skipto every beat leaves a
// consistent and saveable state, commands are deterministic, and no release-build file names the panel
// outside a DEVELOPMENT_BUILD guard at any #if nesting depth.
// Tests marked [Ignore("M1-23 Fn ...")] describe required fixes in docs/studio/wave3/M1-23.md; remove the
// Ignore once fixed.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using Snow.Sim.Dev;
using Snow.Sim.Save;
using Snow.Sim.Story;

namespace Snow.Sim.Tests.Dev
{
  static class DevReview
  {
    /// <summary>Invariants any dev command must keep. Returns null when consistent.</summary>
    public static string Broken(DevCommands d, long clockBefore)
    {
      GameState s = d.Context.State;
      PlayerState p = s.Players[0];
      if (p.Wallet.Dirty < 0 || p.Wallet.Clean < 0) return "negative wallet " + p.Wallet.Dirty + "/" + p.Wallet.Clean;
      int cap = d.Context.Perception.StarsCap;
      if (s.Police.StarLevel < 0 || s.Police.StarLevel > cap) return "stars " + s.Police.StarLevel;
      if (p.Stars != s.Police.StarLevel) return "player stars " + p.Stars + " != police " + s.Police.StarLevel;
      if (float.IsNaN(s.Police.Known) || s.Police.Known < 0 || s.Police.Known > 1) return "known " + s.Police.Known;
      if (s.Clock.TotalSeconds < clockBefore) return "clock went back " + clockBefore + " -> " + s.Clock.TotalSeconds;
      if (s.Clock.TotalSeconds > GameClock.MaxSeconds) return "clock past max";
      var bag = new Inventory(p.Inventory);
      if (bag.PackCount < 0 || bag.PackCount > bag.Capacity) return "bag " + bag.PackCount + "/" + bag.Capacity;
      if (s.Dex.Owed < 0) return "dex owed " + s.Dex.Owed;
      int latest = StoryBeats.Latest(s.World);
      for (int i = 0; i <= latest; i++) if (!StoryBeats.HasFired(s.World, (Beat)i)) return "beat gap at " + i + " below latest " + latest;
      return null;
    }

    public static void AssertSaveable(GameState s)
    {
      string text = DevRig.Snapshot(s);
      LoadResult r = SaveCodec.Load(text, s.Clock.RealSecondsPerDay, s.Clock.TickHz);
      Assert.That(r.Ok, Is.True, r.ReasonKey + ": " + r.Detail);
    }
  }

  public class DevMalformedInputReviewTests
  {
    static readonly string[] Words =
    {
      "stars", "cash", "money", "skipto", "beat", "spawn", "raids", "time", "give", "known", "tp", "teleport", "help", "?",
      "dirty", "clean", "day", "mix", "pistol", "gun", "on", "off", "toggle", "buyer", "haggler", "robber", "caller",
      "street_cut", "beach_powder", "motel", "dex", "paydex", "stagegate", "beat17", "beat-1",
      "0", "1", "-1", "3", "17", "18", "99", "2147483647", "-2147483648", "2147483648", "9223372036854775807",
      "-9223372036854775808", "99999999999999999999", "$500", "-$500", "$", "-$", "1e999", "-1e999", "nan", "NaN",
      "infinity", "-infinity", "0.5", "1.5", "-0.5", ",", "1,000", "08:00", "23:59", "24:00", "7:5", "12:60", "-1:00",
      "00:00", ":", "::", "a:b", "\0", "é", "٣", "１", "😀", "\t", "null", "<script>", "%s", "{0}",
    };

    [Test]
    public void TenThousandRandomLinesNeverThrowAndKeepInvariants()
    {
      var rng = new Pcg32(2026, 12);
      var d = DevRig.M1(11);
      for (int i = 0; i < 10000; i++)
      {
        int n = rng.Range(0, 6);
        var sb = new StringBuilder();
        for (int k = 0; k < n; k++)
        {
          if (k > 0) sb.Append(rng.Range(0, 8) == 0 ? "\t" : " ");
          string w = Words[rng.Range(0, Words.Length)];
          sb.Append(rng.Range(0, 5) == 0 ? w.ToUpperInvariant() : w);
        }
        string line = sb.ToString();
        long before = d.Context.State.Clock.TotalSeconds;
        DevResult r = default;
        Assert.DoesNotThrow(() => r = d.Execute(line), "line " + i + ": '" + line + "'");
        Assert.That(r.Message, Is.Not.Null, line);
        string broken = DevReview.Broken(d, before);
        Assert.That(broken, Is.Null, "after '" + line + "'");
      }
      DevReview.AssertSaveable(d.Context.State);
    }

    [TestCase("cash 9223372036854775807")]
    [TestCase("cash 9223372036854775807 clean")]
    [TestCase("cash -9223372036854775808")]
    [TestCase("cash -9223372036854775808 clean")]
    [TestCase("cash 99999999999999999999")]
    [TestCase("cash 5 5")]
    [TestCase("cash dirty clean")]
    [TestCase("stars 2147483647")]
    [TestCase("stars -2147483648")]
    [TestCase("stars 99999999999")]
    [TestCase("known 1e999")]
    [TestCase("known -1e999")]
    [TestCase("known infinity")]
    [TestCase("known 1e-320")]
    [TestCase("give street_cut 2147483647")]
    [TestCase("give street_cut 3 mix 2147483647")]
    [TestCase("give street_cut 3 mix -2147483648")]
    [TestCase("give street_cut 0")]
    [TestCase("give street_cut -5")]
    [TestCase("give street_cut mix")]
    [TestCase("give ../../etc/passwd")]
    [TestCase("skipto 2147483647")]
    [TestCase("skipto beat")]
    [TestCase("skipto beat99999999999")]
    [TestCase("time 08:00 day 0")]
    [TestCase("time 08:00 day -5")]
    [TestCase("time 08:00 day")]
    [TestCase("time 08:00 night 3")]
    [TestCase("time 24:00")]
    [TestCase("time 99:99")]
    [TestCase("spawn 0")]
    [TestCase("spawn 999")]
    [TestCase("spawn -1")]
    [TestCase("raids maybe")]
    [TestCase("tp ")]
    [TestCase("tp MOTEL")]
    [TestCase("tp a/b")]
    public void ExtremeArgumentsNeverThrowAndKeepInvariants(string line)
    {
      var d = DevRig.M1(5);
      d.Execute("cash 1000 dirty");
      long before = d.Context.State.Clock.TotalSeconds;
      DevResult r = default;
      Assert.DoesNotThrow(() => r = d.Execute(line));
      Assert.DoesNotThrow(() => r = d.Execute(line), "twice");
      Assert.That(DevReview.Broken(d, before), Is.Null, line + " -> " + r);
      DevReview.AssertSaveable(d.Context.State);
    }

    [Test]
    public void CashSaturatesInsteadOfWrapping()
    {
      var d = DevRig.M1();
      WalletState w = d.Context.State.Players[0].Wallet;
      d.Ok("cash 9223372036854775807");
      d.Ok("cash 9223372036854775807");
      Assert.That(w.Dirty, Is.EqualTo(long.MaxValue));
      d.Ok("cash -9223372036854775808");
      Assert.That(w.Dirty, Is.EqualTo(0), "MaxValue + MinValue = -1 → floored at 0");
      d.Ok("cash -$50 clean");
      Assert.That(w.Clean, Is.GreaterThanOrEqualTo(0));
    }

    [Test]
    public void FarFutureTimeIsBoundedAndFast()
    {
      var d = DevRig.M1();
      var sw = Stopwatch.StartNew();
      DevResult r = d.Execute("time 08:00 day 2147483647");
      sw.Stop();
      Assert.That(sw.ElapsedMilliseconds, Is.LessThan(5000), "a far jump must not iterate day by day");
      Assert.That(DevReview.Broken(d, 0), Is.Null, r.ToString());
      Assert.That(d.Context.State.Clock.TotalSeconds, Is.LessThanOrEqualTo(GameClock.MaxSeconds));
      Assert.DoesNotThrow(() => d.Execute("skipto 17"));
      Assert.DoesNotThrow(() => d.Execute("time 09:00"));
      DevReview.AssertSaveable(d.Context.State);
    }

    [Test]
    public void NullContextOrMissingPlayerFailCleanly()
    {
      Assert.Throws<ArgumentNullException>(() => new DevCommands(null));
      Assert.Throws<ArgumentException>(() => new DevCommands(new DevContext()));
      var s = GameState.NewGame(1, DevRig.Defs(), EconomyRules.FromDefs(DevRig.Defs()));
      foreach (int player in new[] { -1, 1, int.MaxValue, int.MinValue })
      {
        var d = new DevCommands(new DevContext { State = s, Player = player });
        DevResult r = default;
        Assert.DoesNotThrow(() => r = d.Execute("stars 2"), "player " + player);
        Assert.That(r.Ok, Is.False);
      }
    }

    [Test]
    public void RunAllWithNullsInsideNeverThrows()
    {
      var d = DevRig.M1();
      List<DevResult> rs = null;
      Assert.DoesNotThrow(() => rs = d.RunAll(new[] { null, "", "stars 1", null }));
      Assert.That(rs.Select(x => x.Ok), Is.EqualTo(new[] { false, false, true, false }));
    }
  }

  public class DevSkipToReviewTests
  {
    static IEnumerable<int> Beats() => Enumerable.Range(0, StoryBeats.Count);

    [TestCaseSource(nameof(Beats))]
    public void SkipToLeavesAConsistentSaveableState(int n)
    {
      foreach (var d in new[] { DevRig.M1(31), DevRig.Legacy(31) })
      {
        GameState s = d.Context.State;
        d.Ok("skipto " + n);
        Assert.That(DevReview.Broken(d, 0), Is.Null);
        Assert.That(StoryBeats.Latest(s.World), Is.EqualTo(n));
        if (n >= (int)Beat.DexFront) Assert.That(s.Dex.FrontGiven, Is.True, "front given by beat 3");
        if (n >= (int)Beat.PayDex)
        {
          Assert.That(s.Dex.FirstFrontRepaid, Is.True);
          Assert.That(s.World.HasFlag(d.Context.Dex.RepaidFlag), Is.True);
        }
        if (n >= (int)Beat.Pistol) Assert.That(s.World.HasFlag(DevCommands.PistolFlag), Is.True);
        else Assert.That(s.World.HasFlag(DevCommands.PistolFlag), Is.False, "no pistol before beat 16");
        DevReview.AssertSaveable(s);
      }
    }

    [TestCaseSource(nameof(Beats))]
    public void SkipToIsIdempotentAndNeverGoesBack(int n)
    {
      var d = DevRig.M1(8);
      d.Ok("skipto " + n);
      string once = DevRig.Snapshot(d.Context.State);
      d.Ok("skipto " + n);
      Assert.That(DevRig.Snapshot(d.Context.State), Is.EqualTo(once), "second skipto to the same beat changes nothing");
      if (n > 0)
      {
        d.Ok("skipto " + (n - 1));
        Assert.That(DevRig.Snapshot(d.Context.State), Is.EqualTo(once), "skipto an earlier beat is a no-op");
        Assert.That(StoryBeats.Latest(d.Context.State.World), Is.EqualTo(n));
      }
    }

    [Test]
    public void SkipToFromAnyClockTimeWorks()
    {
      // start every hour of day 1 and day 3, then skipto 17: the gate must open from any starting time.
      foreach (int day in new[] { 1, 3 })
      for (int h = 0; h < 24; h++)
      {
        var d = DevRig.M1(4);
        string t = h.ToString("00") + ":17";
        if (day == 1) d.Execute("time " + t); else d.Ok("time " + t + " day " + day);
        DevResult r = d.Execute("skipto 17");
        Assert.That(r.Ok, Is.True, "from day " + day + " " + t + ": " + r.Message);
        Assert.That(DevReview.Broken(d, 0), Is.Null);
      }
    }

    [Test]
    public void SkipToAfterPlayerSpentDexMoneyStillSquaresTheTab()
    {
      var d = DevRig.M1(6);
      d.Ok("skipto 3");
      d.Ok("cash -9999999 dirty");
      d.Ok("cash 5000 clean");
      long clean = d.Context.State.Players[0].Wallet.Clean;
      d.Ok("skipto 12");
      Assert.That(d.Context.State.Dex.FirstFrontRepaid, Is.True);
      Assert.That(d.Context.State.Players[0].Wallet.Clean, Is.EqualTo(clean), "dev pay tops up dirty; clean untouched");
    }

    [Test, Ignore("M1-23 F1: 'give pistol' and skipto 16 set only the item.pistol flag; PlayerState.Pistol (M1-12) stays unowned, so the Sim hotbar keeps slot 2 locked")]
    public void GivePistolOwnsTheSimPistol()
    {
      var d = DevRig.M1();
      PlayerState p = d.Context.State.Players[0];
      d.Ok("give pistol");
      Assert.That(p.Pistol.Owned, Is.True);
      Assert.That(p.Pistol.Mag, Is.EqualTo(12));
      var d2 = DevRig.M1();
      d2.Ok("skipto 16");
      Assert.That(d2.Context.State.Players[0].Pistol.Owned, Is.True);
    }
  }

  public class DevDeterminismReviewTests
  {
    static readonly string[] Script =
    {
      "time 03:30", "skipto 9", "cash -50", "stars 3", "known 0.95", "time 05:00 day 3", "stars 0", "skipto 17",
      "give beach_powder 9 mix 1", "raids toggle", "spawn caller", "spawn haggler", "time 23:59", "known 0",
    };

    [TestCase(1UL)] [TestCase(77UL)] [TestCase(ulong.MaxValue)]
    public void SameSeedSameScriptSameBytesAndEvents(ulong seed)
    {
      var a = DevRig.M1(seed); var b = DevRig.M1(seed);
      var ra = a.RunAll(Script).Select(r => r.ToString()).ToList();
      var rb = b.RunAll(Script).Select(r => r.ToString()).ToList();
      Assert.That(ra, Is.EqualTo(rb));
      Assert.That(DevRig.Snapshot(a.Context.State), Is.EqualTo(DevRig.Snapshot(b.Context.State)));
      var ea = new List<SimEvent>(); var eb = new List<SimEvent>();
      a.Context.Events.Drain(ea); b.Context.Events.Drain(eb);
      Assert.That(ea.Select(e => e.ToString()), Is.EqualTo(eb.Select(e => e.ToString())));
      Assert.That(a.PendingSpawns, Is.EqualTo(2));
      Assert.That(a.TakeSpawn(out var c1) && b.TakeSpawn(out var c2) && c1.Type == c2.Type, Is.True);
    }

    [Test]
    public void ResultIsIndependentOfCaseAndWhitespace()
    {
      var a = DevRig.M1(9); var b = DevRig.M1(9);
      a.RunAll(new[] { "cash 300 dirty", "skipto 12", "stars 2" });
      b.RunAll(new[] { "  CASH\t300   Dirty ", "SkipTo PAYDEX", "\tstars 2\t" });
      Assert.That(DevRig.Snapshot(b.Context.State), Is.EqualTo(DevRig.Snapshot(a.Context.State)));
    }

    [Test]
    public void FailedCommandsChangeNothing()
    {
      var d = DevRig.M1(3);
      d.Ok("skipto 5");
      string before = DevRig.Snapshot(d.Context.State);
      foreach (var line in new[] { "stars x", "cash", "cash 5 euros", "skipto 99", "time 25:00", "time 00:00 day 1", "give nothing_real",
                                   "known abc", "spawn dragon", "raids maybe", "tp", "frobnicate", "give street_cut 3 mix" })
      {
        DevResult r = d.Execute(line);
        Assert.That(r.Ok, Is.False, line);
        Assert.That(DevRig.Snapshot(d.Context.State), Is.EqualTo(before), "failed '" + line + "' mutated state");
      }
    }
  }

  public class DevStripReviewTests
  {
    static string ScriptsDir => Snow.Sim.Tests.Text.LocTestPaths.ScriptsDir;

    /// <summary>Lines naming <paramref name="needle"/> that a release build (no DEVELOPMENT_BUILD, no UNITY_EDITOR)
    /// would compile. Tracks a stack, so a nested #if inside the guard does not end it early.</summary>
    static List<string> Unguarded(string needle, Func<string, bool> skipFile)
    {
      var hits = new List<string>();
      foreach (var f in Directory.GetFiles(ScriptsDir, "*.cs", SearchOption.AllDirectories))
      {
        string rel = Path.GetRelativePath(ScriptsDir, f).Replace('\\', '/');
        if (skipFile(rel)) continue;
        var stack = new Stack<bool>(); // true = this region is dev/editor-only
        string[] lines = File.ReadAllLines(f);
        for (int i = 0; i < lines.Length; i++)
        {
          string l = lines[i].Trim();
          if (l.StartsWith("#if", StringComparison.Ordinal))
          {
            string cond = l.Substring(3);
            bool devOnly = (cond.Contains("DEVELOPMENT_BUILD") || cond.Contains("UNITY_EDITOR")) && !cond.Contains("!") && !cond.Contains("&&");
            stack.Push(devOnly);
          }
          else if (l.StartsWith("#elif", StringComparison.Ordinal) || l.StartsWith("#else", StringComparison.Ordinal))
          {
            if (stack.Count > 0) { stack.Pop(); stack.Push(false); } // the other branch is what release compiles
          }
          else if (l.StartsWith("#endif", StringComparison.Ordinal)) { if (stack.Count > 0) stack.Pop(); }
          else if (!l.StartsWith("//", StringComparison.Ordinal) && l.Contains(needle) && !stack.Contains(true))
            hits.Add(rel + ":" + (i + 1) + ": " + l);
        }
      }
      return hits;
    }

    [Test]
    public void NoReleaseFileNamesThePanelOrItsNamespaceAtAnyNesting()
    {
      Func<string, bool> skip = rel => rel.StartsWith("Editor/", StringComparison.Ordinal);
      foreach (var needle in new[] { "DevPanel", "Snow.Game.DevTools", "DevTools." })
      {
        var hits = Unguarded(needle, skip);
        Assert.That(hits, Is.Empty, "unguarded '" + needle + "':\n" + string.Join("\n", hits));
      }
    }

    [Test]
    public void SnowGameHookIfPresentIsGuarded()
    {
      string game = Directory.GetFiles(ScriptsDir, "SnowGame*.cs", SearchOption.AllDirectories).FirstOrDefault();
      Assert.That(game, Is.Not.Null);
      var hits = Unguarded("DevPanel", rel => !rel.EndsWith(Path.GetFileName(game), StringComparison.Ordinal));
      Assert.That(hits, Is.Empty, string.Join("\n", hits));
    }

    [Test]
    public void EditorAssemblyIsEditorOnlyAndHoldsTheMenu()
    {
      string dir = Path.Combine(ScriptsDir, "Editor");
      string asmdef = Directory.GetFiles(dir, "*.asmdef").Single();
      string json = File.ReadAllText(asmdef);
      Assert.That(System.Text.RegularExpressions.Regex.IsMatch(json, "\"includePlatforms\"\\s*:\\s*\\[\\s*\"Editor\"\\s*\\]"), Is.True, "Editor asmdef must include only the Editor platform");
      Assert.That(File.Exists(Path.Combine(dir, "SnowDevMenu.cs")), Is.True);
    }

    [Test]
    public void DebugFilesKeepEveryLineInsideTheGuard()
    {
      // Stronger than "first and last code line": the outer guard must not close before the end of the file.
      foreach (var f in Directory.GetFiles(Path.Combine(ScriptsDir, "Game", "Debug"), "*.cs", SearchOption.AllDirectories))
      {
        int depth = 0; bool opened = false;
        var lines = File.ReadAllLines(f).Select(l => l.Trim()).ToArray();
        for (int i = 0; i < lines.Length; i++)
        {
          string l = lines[i];
          if (l.Length == 0 || l.StartsWith("//", StringComparison.Ordinal)) continue;
          if (l.StartsWith("#if", StringComparison.Ordinal)) { if (!opened) { Assert.That(l, Is.EqualTo("#if DEVELOPMENT_BUILD || UNITY_EDITOR")); opened = true; } depth++; continue; }
          if (l.StartsWith("#endif", StringComparison.Ordinal)) { depth--; continue; }
          if (l.StartsWith("#else", StringComparison.Ordinal) || l.StartsWith("#elif", StringComparison.Ordinal))
          {
            Assert.That(depth, Is.GreaterThan(1), Path.GetFileName(f) + ":" + (i + 1) + " #else on the outer guard compiles into release");
            continue;
          }
          Assert.That(opened && depth >= 1, Is.True, Path.GetFileName(f) + ":" + (i + 1) + " outside the dev guard: " + l);
        }
        Assert.That(depth, Is.EqualTo(0), Path.GetFileName(f) + " unbalanced #if");
      }
    }
  }
}
