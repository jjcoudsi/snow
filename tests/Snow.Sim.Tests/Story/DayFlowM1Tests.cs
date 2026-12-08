// M1-13: the M1 day (GAME_PLAN 6.1): 900 s per 24 h, 06:00 reset, sleep 20:00-04:00 → 08:00, pass out at
// 04:00 → 11:00 (−10% dirty, floor $50), Lights Out 00:00-06:00, skip hook for timed events, clock monotonic.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Snow.Sim.Story;

namespace Snow.Sim.Tests.Story
{
  static class DayRig
  {
    public static GameDefs Defs() => DexRig.Defs();
    public static DayFlow Flow() => new DayFlow(DayRules.FromDefs(Defs()));
    public static GameClock At(int day, int hour, int minute = 0) =>
      GameClock.FromSave(GameClock.AbsoluteSeconds(day, hour * 60 + minute), 0);
    public static Wallet Wallet(long dirty, long clean = 0) =>
      new Wallet(new WalletState { Dirty = dirty, Clean = clean, LimitsDay = 1 }, EconomyRules.FromDefs(Defs()));

    /// <summary>Records every skip; stands in for Regulars' catch-up (Walt's 20:00 evening text).</summary>
    public sealed class Recorder : ITimeSkipListener
    {
      public readonly List<TimeSkip> Skips = new List<TimeSkip>();
      public int EveningTextsCaughtUp;
      public void OnTimeSkipped(in TimeSkip skip, GameClock clock, EventQueue events)
      {
        Skips.Add(skip);
        Assert.That(clock.TotalSeconds, Is.EqualTo(skip.ToSeconds), "listeners run after the clock moved");
        if (skip.Crossed(20 * 60)) EveningTextsCaughtUp++;
      }
    }
  }

  public class DayFlowM1Tests
  {
    [Test]
    public void RulesComeFromData()
    {
      var r = DayRules.FromDefs(DayRig.Defs());
      Assert.That((r.DaySec, r.ResetMinute, r.LightsOutFrom, r.LightsOutTo, r.LightsOutMulBp), Is.EqualTo((900.0, 360, 0, 360, 15000)));
      Assert.That((r.SleepFrom, r.SleepTo, r.SleepWakeMinute, r.SleepKnownMulBp), Is.EqualTo((1200, 240, 480, 5000)));
      Assert.That((r.PassOutAt, r.PassOutWakeMinute, r.PassOutWakeAt, r.PassOutDirtyLossBp, r.PassOutCashFloor),
        Is.EqualTo((240, 660, "motel_room_7", 1000, 50L)));
    }

    [Test]
    public void ADayIs900RealSecondsAndTicksReportTheSixAmResetOnce()
    {
      var f = DayRig.Flow();
      var c = f.NewClock(1, 8 * 60);
      Assert.That(c.TicksPerDay, Is.EqualTo(900 * c.TickHz));
      int resets = 0, passOuts = 0, lightsOn = 0, lightsOff = 0;
      long last = c.TotalSeconds;
      for (int i = 0; i < c.TicksPerDay; i++)
      {
        var t = f.TickM1(c);
        Assert.That(c.TotalSeconds, Is.GreaterThanOrEqualTo(last), "clock monotonic");
        last = c.TotalSeconds;
        resets += t.Resets; passOuts += t.PassOutDue ? 1 : 0;
        lightsOn += t.LightsOutStarted ? 1 : 0; lightsOff += t.LightsOutEnded ? 1 : 0;
      }
      Assert.That((c.Day, c.MinuteOfDay), Is.EqualTo((2, 8 * 60)), "one full day of ticks");
      Assert.That((resets, passOuts, lightsOn, lightsOff), Is.EqualTo((1, 1, 1, 1)));
    }

    [Test]
    public void LightsOutMidnightToSix()
    {
      var f = DayRig.Flow();
      Assert.That(f.IsLightsOut(DayRig.At(2, 0)), Is.True);
      Assert.That(f.IsLightsOut(DayRig.At(2, 5, 59)), Is.True);
      Assert.That(f.IsLightsOut(DayRig.At(2, 6)), Is.False);
      Assert.That(f.IsLightsOut(DayRig.At(1, 23, 59)), Is.False);
      Assert.That(f.SuspicionMulBp(DayRig.At(2, 3)), Is.EqualTo(15000));
      Assert.That(f.SuspicionMulBp(DayRig.At(2, 12)), Is.EqualTo(10000));
    }

    [Test]
    public void SleepOnlyFrom2000To0400AndWakesAt0800()
    {
      var f = DayRig.Flow();
      Assert.That(f.Sleep(DayRig.At(1, 19, 59)).Ok, Is.False);
      Assert.That(f.Sleep(DayRig.At(2, 4)).Ok, Is.False);
      var c = DayRig.At(1, 21);
      var q = new EventQueue();
      var s = f.Sleep(c, null, q);
      Assert.That(s.Ok, Is.True);
      Assert.That((c.Day, c.MinuteOfDay), Is.EqualTo((2, 8 * 60)));
      Assert.That((s.HealFull, s.Autosave, s.KnownMulBp, s.Skip.Resets), Is.EqualTo((true, true, 5000, 1)));
      var late = DayRig.At(3, 3, 30);
      f.Sleep(late);
      Assert.That((late.Day, late.MinuteOfDay), Is.EqualTo((3, 8 * 60)), "after midnight wakes the same morning");
    }

    [Test]
    public void PassOutWakesAt1100AndLosesTenPercentDirtyFloor50()
    {
      var f = DayRig.Flow();
      var c = DayRig.At(2, 4);
      var w = DayRig.Wallet(400, 300);
      var p = f.PassOut(c, w);
      Assert.That((c.Day, c.MinuteOfDay), Is.EqualTo((2, 11 * 60)));
      Assert.That((p.DirtyLost, w.Dirty, w.Clean, p.WakeAt), Is.EqualTo((40L, 360L, 300L, "motel_room_7")));
      var w2 = DayRig.Wallet(52);
      Assert.That(f.PassOut(DayRig.At(3, 4), w2).DirtyLost, Is.EqualTo(2));
      Assert.That(w2.Dirty, Is.EqualTo(50));
      var w3 = DayRig.Wallet(30);
      Assert.That(f.PassOut(DayRig.At(4, 4), w3).DirtyLost, Is.EqualTo(0), "already below $50: lose 0, never gain");
      Assert.That(w3.Dirty, Is.EqualTo(30));
    }

    [Test]
    public void SkipsNeverRewind()
    {
      var f = DayRig.Flow();
      var c = DayRig.At(2, 12);
      long before = c.TotalSeconds;
      var s = f.SkipTo(c, before - 3600, SkipCause.Other);
      Assert.That(c.TotalSeconds, Is.EqualTo(before));
      Assert.That(s.Seconds, Is.EqualTo(0));
      Assert.That(f.SkipFor(c, -50, SkipCause.Other).Seconds, Is.EqualTo(0));
      Assert.That(c.TotalSeconds, Is.EqualTo(before));
    }

    [Test]
    public void ClockIsMonotonicThroughTicksSleepsPassOutsAndSkips()
    {
      var f = DayRig.Flow();
      var c = f.NewClock(1, 8 * 60);
      var w = DayRig.Wallet(500);
      var rng = new SimRandom(7).Street;
      long last = c.TotalSeconds;
      for (int i = 0; i < 20000; i++)
      {
        int roll = rng.Range(0, 1000);
        if (roll == 0) f.Sleep(c);
        else if (roll == 1) f.SkipFor(c, rng.Range(0, 30000), SkipCause.Caught);
        else if (roll == 2) f.SkipTo(c, c.TotalSeconds - rng.Range(0, 30000), SkipCause.Other);
        else if (f.TickM1(c).PassOutDue) f.PassOut(c, w);
        Assert.That(c.TotalSeconds, Is.GreaterThanOrEqualTo(last), "step " + i);
        last = c.TotalSeconds;
      }
    }

    [Test]
    public void SleepingPast2000TellsListenersSoWaltsEveningTextIsCaughtUp()
    {
      var f = DayRig.Flow();
      var rec = new DayRig.Recorder();
      var listeners = new ITimeSkipListener[] { rec };
      var c = DayRig.At(1, 20);   // bed opens exactly at 20:00: the 20:00 text has not been sent by ticking
      long from = c.TotalSeconds - 1;
      c = GameClock.FromSave(from, 0);
      Assert.That(f.Sleep(c, listeners).Ok, Is.False, "19:59:59 is too early");
      f.SkipFor(c, 1, SkipCause.Other, listeners);
      Assert.That(rec.EveningTextsCaughtUp, Is.EqualTo(1), "a skip over 20:00 reports the window");
      var night = DayRig.At(2, 19, 30);
      f.SkipFor(night, 3 * 3600, SkipCause.Caught, listeners); // caught across 20:00
      Assert.That(rec.EveningTextsCaughtUp, Is.EqualTo(2));
      Assert.That(rec.Skips.Last().Cause, Is.EqualTo(SkipCause.Caught));
      Assert.That(rec.Skips.Last().FromSeconds, Is.EqualTo(GameClock.AbsoluteSeconds(2, 19 * 60 + 30)));
      var bed = DayRig.At(3, 21);
      f.Sleep(bed, listeners);
      Assert.That(rec.Skips.Last().Cause, Is.EqualTo(SkipCause.Sleep));
      Assert.That(rec.Skips.Last().Resets, Is.EqualTo(1));
    }

    [Test]
    public void CrossingsCountsEachInstantInTheHalfOpenRange()
    {
      long d2six = GameClock.AbsoluteSeconds(2, 360);
      Assert.That(DayFlow.Crossings(d2six - 1, d2six, 360), Is.EqualTo(1));
      Assert.That(DayFlow.Crossings(d2six, d2six + 1, 360), Is.EqualTo(0));
      Assert.That(DayFlow.Crossings(d2six - 1, d2six + 3 * GameClock.SecondsPerDay, 360), Is.EqualTo(4));
      Assert.That(DayFlow.Crossings(5, 5, 360), Is.EqualTo(0));
    }

    [Test]
    public void LegacyModeStillWorksAndM1ModeRefusesLegacyCalls()
    {
      var legacy = new DayFlow(LegacyRules.Legacy());
      Assert.That(legacy.IsM1, Is.False);
      var c = LegacyRules.Legacy().NewClock();
      Assert.That(legacy.IsDayOver(c), Is.False);
      var m1 = DayRig.Flow();
      Assert.Throws<System.InvalidOperationException>(() => m1.IsDayOver(DayRig.At(1, 9)));
      Assert.Throws<System.InvalidOperationException>(() => legacy.TickM1(DayRig.At(1, 9)));
    }

    [Test]
    public void A1_PassOutOutsideTheFourToElevenWindowIsANoOp()
    {
      var f = DayRig.Flow();
      foreach (var (h, m) in new[] { (12, 0), (3, 59), (11, 0), (22, 0) })
      {
        var c = DayRig.At(2, h, m);
        long before = c.TotalSeconds;
        var w = DayRig.Wallet(500);
        var p = f.PassOut(c, w);
        Assert.That((p.Ok, c.TotalSeconds, w.Dirty), Is.EqualTo((false, before, 500L)), h + ":" + m);
      }
      Assert.That(f.PassOut(DayRig.At(2, 10, 59), DayRig.Wallet(500)).Ok, Is.True);
    }
  }
}
