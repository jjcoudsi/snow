// M1-15: calm gate on saving, slots and autosave rotation, autosave triggers, RNG round trip, value
// repair, settings.json, path rules, write cap, corrupt/backup recovery and fuzzing.
using System;
using System.IO;
using System.Text;
using NUnit.Framework;
using Snow.Game.Save;
using Snow.Sim.Police;
using Snow.Sim.Save;
using Snow.Sim.UI;

namespace Snow.Sim.Tests.Save
{
  public class SaveFlowTests
  {
    static readonly SaveGateInput CalmFrame = new SaveGateInput { Grounded = true };

    /// <summary>BusyState with the chase, the stop and the raid taken out (what a calm moment looks like).</summary>
    static GameState CalmState()
    {
      GameState s = SaveCodecTests.BusyState();
      s.Police.StarLevel = 0; s.Police.Wanted = false; s.Police.Searching = false; s.Police.Cops.Clear();
      s.Police.StopCopId = -1;
      s.Raids.Active = null;
      s.Player(0).Stars = 0;
      return s;
    }

    // ---- calm gate -------------------------------------------------------------------------------

    [Test]
    public void MidChaseSaveIsRefusedEvenWithACalmFrame()
    {
      GameState s = SaveCodecTests.BusyState(); // 2 stars, a cop, a raid squad out
      SaveAttempt a = SaveFlow.TryBuild(s, SaveSlots.Slot1, SaveKind.Manual, CalmFrame);
      Assert.That(a.Ok, Is.False);
      Assert.That(a.NotCalm, Is.True);
      Assert.That(a.ReasonId, Is.EqualTo(UiIds.SaveBlockedStars));
      Assert.That(a.Text, Is.Null);
    }

    [Test]
    public void SearchingStopAndRaidAreRefused()
    {
      GameState s = CalmState(); s.Police.Searching = true;
      Assert.That(SaveFlow.TryBuild(s, SaveSlots.Slot1, SaveKind.Manual, CalmFrame).ReasonId, Is.EqualTo(UiIds.SaveBlockedSearch));
      s = CalmState(); s.Police.Wanted = true;
      Assert.That(SaveFlow.TryBuild(s, SaveSlots.Slot1, SaveKind.Manual, CalmFrame).ReasonId, Is.EqualTo(UiIds.SaveBlockedStars));
      s = SaveCodecTests.BusyState(); s.Police.StarLevel = 0; s.Police.Wanted = false; s.Police.Searching = false; s.Player(0).Stars = 0;
      s.Police.Cops.Clear(); s.Police.StopCopId = -1;
      Assert.That(SaveFlow.TryBuild(s, SaveSlots.Slot1, SaveKind.Manual, CalmFrame).ReasonId, Is.EqualTo(UiIds.SaveBlockedRaid));
      s = CalmState(); s.Story.Phase = Snow.Sim.Story.RunPhase.Over;
      Assert.That(SaveFlow.TryBuild(s, SaveSlots.Slot1, SaveKind.Manual, CalmFrame).ReasonId, Is.EqualTo(UiIds.SaveBlockedBusy));
    }

    [Test]
    public void FrameFactsRefuseToo()
    {
      var sale = new SaveGateInput { Grounded = true, InSale = true };
      Assert.That(SaveFlow.TryBuild(CalmState(), SaveSlots.Slot2, SaveKind.Manual, sale).ReasonId, Is.EqualTo(UiIds.SaveBlockedSale));
      var air = new SaveGateInput { Grounded = false };
      Assert.That(SaveFlow.TryBuild(CalmState(), SaveSlots.Slot2, SaveKind.Manual, air).ReasonId, Is.EqualTo(UiIds.SaveBlockedAir));
    }

    [Test]
    public void CalmSaveBuildsALoadableFile()
    {
      SaveAttempt a = SaveFlow.TryBuild(CalmState(), SaveSlots.Slot3, SaveKind.Manual, CalmFrame, "2026-12-08T20:14:03Z", "Day 2");
      Assert.That(a.Ok, Is.True, a.ReasonId + " " + a.Detail);
      LoadResult r = SaveCodec.Load(a.Text);
      Assert.That(r.Ok && r.Repaired == 0, Is.True, r.ReasonKey + " " + r.Detail);
      Assert.That(r.Data.Label, Is.EqualTo("Day 2"));
    }

    // ---- slots -----------------------------------------------------------------------------------

    [Test]
    public void SlotKindsAndWhitelist()
    {
      GameState s = CalmState();
      Assert.That(SaveFlow.TryBuild(s, SaveSlots.AutoA, SaveKind.Manual, CalmFrame).ReasonId, Is.EqualTo(SaveFlow.ReasonBadSlot));
      Assert.That(SaveFlow.TryBuild(s, SaveSlots.Slot1, SaveKind.Auto, CalmFrame).ReasonId, Is.EqualTo(SaveFlow.ReasonBadSlot), "autosave never writes a manual slot");
      foreach (string bad in new[] { null, "", "slot4", "../slot1", "slot1.json", "SLOT1", "settings" })
        Assert.That(SaveFlow.TryBuild(s, bad, SaveKind.Manual, CalmFrame).ReasonId, Is.EqualTo(SaveFlow.ReasonBadSlot), bad ?? "null");
      Assert.That(SaveFlow.TryBuild(s, SaveSlots.AutoB, SaveKind.Auto, CalmFrame).Ok, Is.True);
      Assert.That(SaveSlots.All(), Is.EqualTo(new[] { "slot1", "slot2", "slot3", "auto_a", "auto_b" }));
      Assert.That(SaveSlots.FileName("../x"), Is.Null);
    }

    [Test]
    public void AutosaveRollsBetweenAAndB()
    {
      Assert.That(SaveSlots.PickAutosave(null, null), Is.EqualTo(SaveSlots.AutoA));
      Assert.That(SaveSlots.PickAutosave(100, null), Is.EqualTo(SaveSlots.AutoB));
      Assert.That(SaveSlots.PickAutosave(100, 200), Is.EqualTo(SaveSlots.AutoA));
      Assert.That(SaveSlots.PickAutosave(300, 200), Is.EqualTo(SaveSlots.AutoB));
      Assert.That(SaveSlots.PickAutosave(null, 200), Is.EqualTo(SaveSlots.AutoA));
    }

    // ---- autosave triggers -----------------------------------------------------------------------

    [Test]
    public void SleepWhileHotWaitsForCalmThenSavesOnce()
    {
      var policy = new AutosavePolicy();
      GameState hot = SaveCodecTests.BusyState(), calm = CalmState();
      Assert.That(policy.OnTrigger(AutosaveTrigger.Sleep, hot, CalmFrame), Is.True);
      Assert.That(policy.TryTake(hot, CalmFrame, out _), Is.False, "not while the chase is on");
      Assert.That(policy.TryTake(calm, new SaveGateInput { Grounded = true, InTalk = true }, out _), Is.False);
      Assert.That(policy.TryTake(calm, CalmFrame, out string reason), Is.True);
      Assert.That(reason, Is.EqualTo("sleep"));
      Assert.That(policy.TryTake(calm, CalmFrame, out _), Is.False, "one autosave per trigger");
    }

    [Test]
    public void DealOnlyAutosavesWhenCalmAndBeatsCarryTheirId()
    {
      var policy = new AutosavePolicy();
      Assert.That(policy.OnTrigger(AutosaveTrigger.DealSettled, SaveCodecTests.BusyState(), CalmFrame), Is.False, "a hot deal is not queued");
      Assert.That(policy.Gate.PendingAutosave, Is.Null);
      Assert.That(policy.OnTrigger(AutosaveTrigger.DealSettled, CalmState(), CalmFrame), Is.True);
      Assert.That(policy.OnTrigger(AutosaveTrigger.StoryBeat, CalmState(), CalmFrame, "dex_repaid"), Is.True);
      Assert.That(policy.TryTake(CalmState(), CalmFrame, out string r), Is.True);
      Assert.That(r, Is.EqualTo("dex_repaid"), "the newer trigger covers the older");
      Assert.That(policy.OnTrigger(AutosaveTrigger.DayStart, CalmState(), CalmFrame), Is.True);
      Assert.That(policy.Gate.PendingAutosave, Is.EqualTo("day_start"));
    }

    // ---- rng and repair --------------------------------------------------------------------------

    [Test]
    public void RngStreamsContinueIdenticallyAfterLoad()
    {
      GameState s = CalmState();
      SaveAttempt a = SaveFlow.TryBuild(s, SaveSlots.Slot1, SaveKind.Manual, CalmFrame);
      GameState l = SaveCodec.Load(a.Text).Data.State;
      foreach (string name in s.Rng.Names)
        for (int i = 0; i < 64; i++)
          Assert.That(l.Rng.Stream(name).NextUInt(), Is.EqualTo(s.Rng.Stream(name).NextUInt()), name + " draw " + i);
      Assert.That(l.Rng.Seed, Is.EqualTo(s.Rng.Seed));
    }

    [Test]
    public void OutOfRangeValuesAreRepairedNotRefused()
    {
      GameState s = CalmState();
      PlayerState p = s.Player(0);
      p.Health = 500; p.Known = 7f;
      p.Inventory.LooseCans.Add(new CanStack { ProductId = "street_cut", Count = -4 });
      s.Police.Known = -1f;
      string text = SaveCodec.Write(SaveCodec.Capture(s), out _);
      LoadResult r = SaveCodec.Load(text);
      Assert.That(r.Ok, Is.True, r.Detail);
      PlayerState q = r.Data.State.Player(0);
      Assert.That((q.Health, q.Known, r.Data.State.Police.Known), Is.EqualTo((100, 1f, 0f)));
      Assert.That(q.Inventory.LooseCans.Exists(c => c.Count <= 0), Is.False);
      Assert.That(r.Repaired, Is.EqualTo(4));
    }

    // ---- settings --------------------------------------------------------------------------------

    [Test]
    public void SettingsRoundTripAndClamp()
    {
      var d = new SettingsData { MouseSensitivity = 2.5f, InvertY = true, Fov = 95, HoldAim = false, CaptionSize = 2 };
      d.Bindings.Add(new BindingOverride { Action = "Fire", Path = "<Mouse>/leftButton" });
      SettingsData back = SettingsFile.Read(SettingsFile.Write(d), out bool ok, out string detail);
      Assert.That(ok, Is.True, detail);
      Assert.That(SettingsFile.Write(back), Is.EqualTo(SettingsFile.Write(d)));
      string wild = "{\"schemaVersion\":1,\"settings\":{\"Fov\":500,\"MouseSensitivity\":0,\"MasterVolume\":-3,\"CaptionSize\":9,\"Extra\":1}}";
      SettingsData c = SettingsFile.Read(wild, out ok, out _);
      Assert.That(ok, Is.True);
      Assert.That((c.Fov, c.MouseSensitivity, c.MasterVolume, c.CaptionSize), Is.EqualTo((100f, 0.25f, 0f, 2)));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("not json")]
    [TestCase("[1,2]")]
    [TestCase("{\"schemaVersion\":99,\"settings\":{}}")]
    [TestCase("{\"schemaVersion\":1,\"settings\":{\"Fov\":\"wide\"}}")]
    [TestCase("{\"schemaVersion\":1}")]
    public void BadSettingsGiveDefaults(string text)
    {
      SettingsData d = SettingsFile.Read(text, out bool ok, out _);
      Assert.That(ok, Is.False);
      Assert.That(SettingsFile.Write(d), Is.EqualTo(SettingsFile.Write(new SettingsData())));
    }

    [Test]
    public void SettingsFuzzNeverThrows()
    {
      string good = SettingsFile.Write(new SettingsData());
      var rng = new Pcg32Shim(11);
      for (int i = 0; i < 2000; i++)
      {
        var sb = new StringBuilder(good);
        int edits = 1 + rng.Next(4);
        for (int k = 0; k < edits; k++) sb[rng.Next(sb.Length)] = (char)(32 + rng.Next(95));
        SettingsData d = SettingsFile.Read(sb.ToString(), out _, out _);
        Assert.That(d, Is.Not.Null);
        Assert.That(d.Clamp(), Is.EqualTo(0), "whatever is returned is already in range");
      }
    }

    /// <summary>Test-only deterministic ints (System.Random is fine in tests, but keep runs reproducible everywhere).</summary>
    sealed class Pcg32Shim
    {
      readonly Pcg32 _r;
      public Pcg32Shim(ulong seed) { _r = new SimRandom(seed).Stream("test"); }
      public int Next(int max) => _r.NextInt(max);
    }
  }

  public class SaveStorePathTests
  {
    string _root;

    [SetUp] public void SetUp() { _root = Path.Combine(Path.GetTempPath(), "snow-m115-" + Guid.NewGuid().ToString("N")); }
    [TearDown] public void TearDown() { try { Directory.Delete(_root, true); } catch (Exception) { } }

    static string CalmText(long dirty)
    {
      GameState s = SaveCodecTests.BusyState();
      s.Player(0).Wallet.Dirty = dirty;
      return SaveCodec.Write(SaveCodec.Capture(s), out _);
    }

    [Test]
    public void SlotPathsStayUnderTheRoot()
    {
      Assert.That(SaveStore.TrySlotPath(_root, SaveSlots.Slot1, out string p, out string e), Is.True, e);
      Assert.That(p, Is.EqualTo(Path.Combine(Path.GetFullPath(_root), "saves", "slot1.json")));
      Assert.That(SaveStore.TrySettingsPath(_root, out string sp, out _), Is.True);
      Assert.That(sp, Is.EqualTo(Path.Combine(Path.GetFullPath(_root), "settings.json")));
      Assert.That(SaveStore.TrySlotPath(_root, "../../evil", out _, out _), Is.False);
      Assert.That(SaveStore.TrySlotPath("relative/root", SaveSlots.Slot1, out _, out _), Is.False);
      Assert.That(SaveStore.TrySlotPath(null, SaveSlots.Slot1, out _, out _), Is.False);
      Assert.That(SaveStore.TryUnder(_root, Path.Combine("..", "outside.json"), out _, out _), Is.False);
      Assert.That(SaveStore.TryUnder(_root, Path.Combine("saves", "..", "..", "x.json"), out _, out _), Is.False);
      Assert.That(SaveStore.TryUnder(_root, Path.GetFullPath(Path.Combine(_root, "abs.json")), out _, out _), Is.False, "absolute relative part");
      Assert.That(SaveStore.TryUnder(_root, "bad\0name", out _, out _), Is.False);
    }

    [Test]
    public void OversizeWriteIsRefusedAndLeavesNothing()
    {
      SaveStore.TrySlotPath(_root, SaveSlots.Slot1, out string path, out _);
      string huge = new string('x', SaveData.MaxBytes + 1);
      Assert.That(SaveStore.TryWrite(path, huge, out string err), Is.False);
      Assert.That(err, Does.Contain("cap"));
      Assert.That(File.Exists(path) || File.Exists(SaveStore.TmpPath(path)), Is.False);
    }

    [Test]
    public void CorruptMainIsRestoredFromBakSoTheNextSaveKeepsAGoodBackup()
    {
      SaveStore.TrySlotPath(_root, SaveSlots.Slot2, out string path, out _);
      SaveStore.TryWrite(path, CalmText(100), out _);
      SaveStore.TryWrite(path, CalmText(200), out _);
      File.WriteAllText(path, "{\"schemaVersion\":1,\"trunc");
      LoadResult r = SaveStore.Load(path, t => SaveCodec.Load(t));
      Assert.That(r.Ok && r.FromBackup, Is.True);
      Assert.That(File.Exists(SaveStore.CorruptPath(path)), Is.True, "damaged file kept for diagnosis");
      Assert.That(File.Exists(SaveStore.TmpPath(path)), Is.False);
      LoadResult again = SaveStore.Load(path, t => SaveCodec.Load(t));
      Assert.That(again.Ok && !again.FromBackup, Is.True, "main restored");
      Assert.That(again.Data.State.Player(0).Wallet.Dirty, Is.EqualTo(100));
      SaveStore.TryWrite(path, CalmText(300), out _);
      Assert.That(SaveCodec.Load(File.ReadAllText(SaveStore.BakPath(path))).Ok, Is.True, "the .bak is a good file, not the damaged one");
    }

    [Test]
    public void StaleTmpFromACrashDoesNotBreakTheNextSave()
    {
      SaveStore.TrySlotPath(_root, SaveSlots.Slot3, out string path, out _);
      SaveStore.TryWrite(path, CalmText(100), out _);
      File.WriteAllText(SaveStore.TmpPath(path), "half a sa");
      Assert.That(SaveStore.TryWrite(path, CalmText(200), out string e), Is.True, e);
      Assert.That(File.Exists(SaveStore.TmpPath(path)), Is.False);
      Assert.That(SaveStore.Load(path, t => SaveCodec.Load(t)).Data.State.Player(0).Wallet.Dirty, Is.EqualTo(200));
    }

    [Test]
    public void FuzzedFilesOnDiskNeverThrow()
    {
      SaveStore.TrySlotPath(_root, SaveSlots.AutoA, out string path, out _);
      byte[] good = Encoding.UTF8.GetBytes(CalmText(100));
      Pcg32 rng = new SimRandom(5).Stream("fuzz");
      Directory.CreateDirectory(Path.GetDirectoryName(path));
      for (int i = 0; i < 300; i++)
      {
        byte[] b = (byte[])good.Clone();
        int len = rng.NextInt(4) == 0 ? rng.NextInt(b.Length) : b.Length;
        for (int k = 0; k < 1 + rng.NextInt(6); k++) b[rng.NextInt(b.Length)] = (byte)rng.NextInt(256);
        Array.Resize(ref b, len);
        File.WriteAllBytes(path, b);
        try { File.Delete(SaveStore.BakPath(path)); } catch (IOException) { }
        LoadResult r = null;
        Assert.DoesNotThrow(() => r = SaveStore.Load(path, t => SaveCodec.Load(t)));
        Assert.That(r, Is.Not.Null);
        if (!r.Ok) Assert.That(r.ReasonKey, Is.Not.Null);
      }
    }

    [Test]
    public void SettingsOnDiskMissingDamagedAndSaved()
    {
      Assert.That(SaveStore.LoadSettings(_root, out _).Fov, Is.EqualTo(78f), "missing file → defaults");
      var d = new SettingsData { Fov = 90, MusicVolume = 0.25f };
      Assert.That(SaveStore.SaveSettings(_root, d, out string e), Is.True, e);
      Assert.That(SaveStore.LoadSettings(_root, out _).Fov, Is.EqualTo(90f));
      SaveStore.TrySettingsPath(_root, out string sp, out _);
      File.WriteAllText(sp, "{oops");
      Assert.That(SaveStore.LoadSettings(_root, out string detail).Fov, Is.EqualTo(78f));
      Assert.That(detail, Is.Not.Null);
      Assert.That(SaveStore.LoadSettings("not/rooted", out _).Fov, Is.EqualTo(78f));
    }
  }
}
