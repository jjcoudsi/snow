// M1-13: caught / busted outcomes (GAME_PLAN 7.5, tuning.caught). Done bar: floor $50, pistol kept,
// clean untouched; plus stashes untouched, time passes forward, Known floors, no game over.
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Snow.Sim.Story;

namespace Snow.Sim.Tests.Story
{
  public class CaughtTests
  {
    const string SC = "street_cut";

    sealed class Rig
    {
      public PlayerState P = new PlayerState();
      public StashState Stash = new StashState { Id = StashState.MotelId, Owned = true };
      public Wallet Wallet;
      public Inventory Bag;
      public Caught Caught = new Caught(CaughtRules.FromDefs(DayRig.Defs()), DayRig.Flow());
      public EventQueue Events = new EventQueue();
      public GameClock Clock = DayRig.At(1, 14);

      public Rig(long dirty, long clean)
      {
        P.Wallet.Dirty = dirty; P.Wallet.Clean = clean; P.Wallet.LimitsDay = 1;
        P.Wallet.LaunderedToday.Add(new MachineUse { MachineId = "v1", Amount = 40 });
        P.Inventory.PackCapacity = 6; P.Inventory.LooseCanCapacity = 24;
        P.SpawnId = "motel_room_7"; P.Health = 77; P.Stars = 2; P.Known = 0.2f; P.PackMix = 4;
        Wallet = new Wallet(P.Wallet, EconomyRules.FromDefs(DayRig.Defs()));
        Bag = new Inventory(P.Inventory);
        Bag.TryAdd(new PackItem(SC, 3)); Bag.TryAdd(new PackItem(SC, 5)); Bag.TryAdd(new PackItem(SC, 0));
        Bag.TryAddCans(SC, 7);
        Stash.Packs.Add(new PackStack { ProductId = SC, Mix = 3, Count = 4 });
        Stash.LooseCans.Add(new CanStack { ProductId = SC, Count = 9 });
      }
    }

    [Test]
    public void RulesComeFromData()
    {
      var r = CaughtRules.FromDefs(DayRig.Defs());
      Assert.That((r.CaughtDirtyLossBp, r.CaughtCashFloor, r.CaughtHours, r.WakeAtArrest, r.WakeAtKo, r.StarsAfter),
        Is.EqualTo((3000, 50L, 6, "police_station", "motel_room_7", 0)));
      Assert.That(r.CaughtKnownFloor, Is.EqualTo(0.7f).Within(1e-6));
      Assert.That((r.BustedDirtyLossBp, r.BustedCashFloor, r.BustedHours), Is.EqualTo((3000, 50L, 2)));
      Assert.That(r.BustedKnownFloor, Is.EqualTo(0.5f).Within(1e-6));
    }

    [Test]
    public void ArrestTakesCarriedProductAnd30PercentDirtyAndSixHours()
    {
      var g = new Rig(1000, 400);
      var res = g.Caught.Apply(CaughtKind.Arrest, g.Wallet, g.Bag, g.Clock, 0.2f, null, g.Events);
      Assert.That((res.PacksLost, res.CansLost, res.DirtyLost), Is.EqualTo((2, 7, 300L)));
      Assert.That(g.Wallet.Dirty, Is.EqualTo(700));
      Assert.That(g.Bag.CarryingProduct, Is.False);
      Assert.That(g.Bag.PackCount, Is.EqualTo(1), "plain soda pack stays");
      Assert.That((g.Clock.Day, g.Clock.MinuteOfDay), Is.EqualTo((1, 20 * 60)));
      Assert.That((res.WakeAt, res.StarsAfter), Is.EqualTo(("police_station", 0)));
      Assert.That(res.KnownAfter, Is.EqualTo(0.7f).Within(1e-6));
      var ev = new List<SimEvent>(); g.Events.Drain(ev);
      Assert.That(ev.Exists(e => e.Kind == SimEventKind.CaughtOutcome && e.Cue == Caught.CueArrest), Is.True);
      Assert.That(ev.Exists(e => e.Text == "tess.bail.01"), Is.True);
    }

    [Test]
    public void KnockedOutWakesAtTheMotelAndKeepsAHigherKnown()
    {
      var g = new Rig(100, 0);
      var res = g.Caught.Apply(CaughtKind.KnockedOut, g.Wallet, g.Bag, g.Clock, 0.9f);
      Assert.That(res.WakeAt, Is.EqualTo("motel_room_7"));
      Assert.That(res.KnownAfter, Is.EqualTo(0.9f).Within(1e-6));
      Assert.That(res.DirtyLost, Is.EqualTo(30));
    }

    [TestCase(1000, 300, 700)]
    [TestCase(60, 10, 50)]
    [TestCase(71, 21, 50)]
    [TestCase(72, 21, 51)]
    [TestCase(50, 0, 50)]
    [TestCase(20, 0, 20)]
    [TestCase(0, 0, 0)]
    public void DirtyLossNeverLeavesYouBelow50AndNeverAddsMoney(long dirty, long lost, long after)
    {
      foreach (var kind in new[] { CaughtKind.Arrest, CaughtKind.KnockedOut, CaughtKind.Busted })
      {
        var g = new Rig(dirty, 0);
        var res = g.Caught.Apply(kind, g.Wallet, g.Bag, g.Clock, 0f);
        Assert.That((res.DirtyLost, g.Wallet.Dirty), Is.EqualTo((lost, after)), kind.ToString());
      }
    }

    [Test]
    public void CleanStashPistolAndEverythingElseOnThePlayerUntouched()
    {
      foreach (var kind in new[] { CaughtKind.Arrest, CaughtKind.KnockedOut, CaughtKind.Busted })
      {
        var g = new Rig(500, 321);
        Dictionary<string, string> before = Snapshot(g.P);
        int stashPacks = Stacks.Count(g.Stash.Packs), stashCans = Stacks.Count(g.Stash.LooseCans);
        g.Caught.Apply(kind, g.Wallet, g.Bag, g.Clock, 0.1f);
        Assert.That(g.Wallet.Clean, Is.EqualTo(321), kind + ": clean untouched");
        Assert.That(g.P.Wallet.LaunderedToday[0].Amount, Is.EqualTo(40));
        Assert.That((Stacks.Count(g.Stash.Packs), Stacks.Count(g.Stash.LooseCans)), Is.EqualTo((stashPacks, stashCans)), kind + ": stash untouched");
        // Pistol and ammo: every PlayerState field other than dirty cash and the bag must survive. Caught
        // never receives PlayerState, so a weapons field added later is covered by this check too.
        Dictionary<string, string> after = Snapshot(g.P);
        foreach (var kv in before) Assert.That(after[kv.Key], Is.EqualTo(kv.Value), kind + ": " + kv.Key);
      }
    }

    static Dictionary<string, string> Snapshot(PlayerState p)
    {
      var d = new Dictionary<string, string>();
      foreach (FieldInfo f in typeof(PlayerState).GetFields(BindingFlags.Public | BindingFlags.Instance))
      {
        if (f.Name == nameof(PlayerState.Inventory)) continue;
        object v = f.GetValue(p);
        if (v is WalletState w) { d["Wallet.Clean"] = w.Clean.ToString(); d["Wallet.LimitsDay"] = w.LimitsDay.ToString(); continue; }
        d[f.Name] = v?.ToString() ?? "null";
      }
      return d;
    }

    [Test]
    public void BustedTakesFoundPacksAndAllLooseCansAndTwoHours()
    {
      var g = new Rig(200, 0);
      var found = new[] { new PackItem(SC, 5) };
      var res = g.Caught.Busted(g.Wallet, g.Bag, found, g.Clock, 0.1f, null, g.Events);
      Assert.That((res.PacksLost, res.CansLost, res.DirtyLost), Is.EqualTo((1, 7, 60L)));
      Assert.That(g.Bag.LooseCans, Is.EqualTo(0));
      Assert.That(g.Bag.PackCount, Is.EqualTo(2), "mix 3 pack was not found; soda stays");
      Assert.That((g.Clock.Day, g.Clock.MinuteOfDay), Is.EqualTo((1, 16 * 60)));
      Assert.That((res.WakeAt, res.StarsAfter), Is.EqualTo(((string)null, -1)));
      Assert.That(res.KnownAfter, Is.EqualTo(0.5f).Within(1e-6));
    }

    [Test]
    public void CaughtSkipIsForwardAndReportedToListeners()
    {
      var g = new Rig(200, 0);
      var rec = new DayRig.Recorder();
      g.Clock = DayRig.At(2, 23);
      long before = g.Clock.TotalSeconds;
      var res = g.Caught.Apply(CaughtKind.Arrest, g.Wallet, g.Bag, g.Clock, 0f, new ITimeSkipListener[] { rec });
      Assert.That(g.Clock.TotalSeconds, Is.EqualTo(before + 6 * 3600));
      Assert.That(res.Skip.Resets, Is.EqualTo(0), "23:00 + 6 h = 05:00, before the reset");
      Assert.That(rec.Skips.Count, Is.EqualTo(1));
      Assert.That(rec.Skips[0].Cause, Is.EqualTo(SkipCause.Caught));
    }

    [Test]
    public void A2_BustedWithNothingFoundIsAWarningOnly()
    {
      var g = new Rig(500, 0);
      g.Bag.State.LooseCans.Clear();
      long t = g.Clock.TotalSeconds;
      var res = g.Caught.Busted(g.Wallet, g.Bag, new PackItem[0], g.Clock, 0.1f, null, g.Events);
      Assert.That(res.WarningOnly, Is.True);
      Assert.That((res.DirtyLost, g.Wallet.Dirty, g.Clock.TotalSeconds, g.Bag.PackCount), Is.EqualTo((0L, 500L, t, 3)));
      Assert.That(res.KnownAfter, Is.EqualTo(0.1f).Within(1e-6), "Known unchanged");
      var ev = new List<SimEvent>(); g.Events.Drain(ev);
      Assert.That(ev.Exists(e => e.Cue == Caught.CueWarning), Is.True);
    }
  }
}
