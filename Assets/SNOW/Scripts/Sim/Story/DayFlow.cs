// Snow.Sim story (W2-08 legacy, M1-13 M1 mode): the day on the GameClock.
// Legacy (W2-08): today's SnowGame kept a float hour (8 → 22, hour += dt × 14 / daySeconds); here the window
// is minutes of a 24 h GameClock that runs at LegacyRules.ClockRealSecondsPerDay, so 08:00 → 22:00 still
// takes daySeconds of fixed ticks. Kept unchanged while the game is wired to LegacyRun.
// M1 (GAME_PLAN 6.1, 7.5; tuning.clock/sleep/passOut, police.awareness.lightsOutMul, police.known.sleepMul):
// open-ended 24 h day at 900 real s, 06:00 reset, sleep at the motel bed 20:00-04:00 → 08:00, pass out at
// 04:00 → 11:00 (−10% dirty, floor $50), Lights Out 00:00-06:00 (suspicion ×1.5). Time only moves forward:
// sleep, pass out and caught are clock skips, and every skip is reported to ITimeSkipListener so modules
// with timed events (Walt's 20:00 evening text) deliver them on wake instead of dropping them.
// Stateless: crossings are found from the clock before and after each tick or skip.
using System;
using System.Collections.Generic;

namespace Snow.Sim.Story
{
  /// <summary>Why the clock jumped.</summary>
  public enum SkipCause { Sleep, PassOut, Caught, Busted, Other }

  /// <summary>
  /// Told about every clock skip, after the clock has moved. A module with timed events catches up on
  /// (FromSeconds, ToSeconds]: e.g. Regulars sends Walt's evening-before order text on wake.
  /// </summary>
  public interface ITimeSkipListener
  {
    void OnTimeSkipped(in TimeSkip skip, GameClock clock, EventQueue events);
  }

  /// <summary>One clock jump: absolute game seconds, (From, To].</summary>
  public readonly struct TimeSkip
  {
    public readonly SkipCause Cause;
    public readonly long FromSeconds, ToSeconds;
    /// <summary>Daily resets (06:00) inside the skip.</summary>
    public readonly int Resets;
    public TimeSkip(SkipCause cause, long from, long to, int resets) { Cause = cause; FromSeconds = from; ToSeconds = to; Resets = resets; }
    public long Seconds => ToSeconds - FromSeconds;
    /// <summary>True if the clock read <paramref name="minuteOfDay"/> somewhere in (From, To].</summary>
    public bool Crossed(int minuteOfDay) => DayFlow.Crossings(FromSeconds, ToSeconds, minuteOfDay) > 0;
  }

  /// <summary>One M1 tick: what the clock passed. Pass out is due when 04:00 was crossed by ticking.</summary>
  public struct DayTick
  {
    public int Resets;
    public bool PassOutDue;
    public bool LightsOutStarted, LightsOutEnded;
  }

  public readonly struct SleepResult
  {
    public readonly bool Ok;
    public readonly TimeSkip Skip;
    public readonly bool HealFull, Autosave;
    /// <summary>Multiply Known by this (basis points; 5,000 = ×0.5). Police owns Known.</summary>
    public readonly int KnownMulBp;
    public SleepResult(bool ok, TimeSkip skip, bool heal, bool autosave, int knownMulBp) { Ok = ok; Skip = skip; HealFull = heal; Autosave = autosave; KnownMulBp = knownMulBp; }
  }

  public readonly struct PassOutResult
  {
    public readonly TimeSkip Skip;
    public readonly long DirtyLost;
    public readonly string WakeAt;
    public PassOutResult(TimeSkip skip, long lost, string wakeAt) { Skip = skip; DirtyLost = lost; WakeAt = wakeAt; }
    /// <summary>False when called outside the pass-out window (nothing happened).</summary>
    public bool Ok => WakeAt != null;
  }

  /// <summary>M1 day numbers (tuning.json, police.json). Times are minutes after midnight.</summary>
  public sealed class DayRules
  {
    public double DaySec = GameClock.DefaultRealSecondsPerDay;
    public int ResetMinute = 6 * 60;
    public int LightsOutFrom = 0, LightsOutTo = 6 * 60;
    public int LightsOutMulBp = 15000;
    public int SleepFrom = 20 * 60, SleepTo = 4 * 60, SleepWakeMinute = 8 * 60;
    public bool SleepHealFull = true, SleepAutosave = true;
    public int SleepKnownMulBp = 5000;
    public int PassOutAt = 4 * 60, PassOutWakeMinute = 11 * 60;
    public string PassOutWakeAt = "motel_room_7";
    public int PassOutDirtyLossBp = 1000;
    public long PassOutCashFloor = 50;

    public static DayRules FromDefs(GameDefs defs)
    {
      var r = new DayRules();
      if (defs == null) return r;
      ClockDefs c = defs.Clock;
      RestDefs s = defs.Rest;
      if (c.DaySec > 0) r.DaySec = c.DaySec;
      r.ResetMinute = c.ResetMinute;
      r.LightsOutFrom = c.LightsOutFrom;
      r.LightsOutTo = c.LightsOutTo;
      r.LightsOutMulBp = Bp(defs.Data.Double("police.awareness.lightsOutMul", 1.5), 100000);
      r.SleepFrom = s.SleepFrom;
      r.SleepTo = s.SleepTo;
      r.SleepWakeMinute = s.SleepWakeMinute;
      r.SleepHealFull = s.SleepHealFull;
      r.SleepAutosave = s.SleepAutosave;
      r.SleepKnownMulBp = Bp(defs.Data.Double("police.known.sleepMul", 0.5), EconomyRules.BasisPoints);
      r.PassOutAt = s.PassOutAt;
      r.PassOutWakeMinute = s.PassOutWakeMinute;
      if (!string.IsNullOrEmpty(s.PassOutWakeAt)) r.PassOutWakeAt = s.PassOutWakeAt;
      r.PassOutDirtyLossBp = Bp(s.PassOutDirtyLossFrac, EconomyRules.BasisPoints);
      r.PassOutCashFloor = Math.Max(0, s.PassOutCashFloor);
      return r;
    }

    internal static int Bp(double v, int max)
    {
      if (double.IsNaN(v) || v <= 0) return 0;
      double bp = Math.Round(v * EconomyRules.BasisPoints);
      return bp >= max ? max : (int)bp;
    }
  }

  public sealed class DayFlow
  {
    readonly LegacyRules _r;
    readonly DayRules _m1;

    public DayFlow(LegacyRules rules) { _r = rules ?? throw new ArgumentNullException(nameof(rules)); }

    /// <summary>M1 mode (GAME_PLAN 6.1). The legacy members below need the legacy constructor.</summary>
    public DayFlow(DayRules rules) { _m1 = rules ?? throw new ArgumentNullException(nameof(rules)); }

    public bool IsM1 => _m1 != null;
    public DayRules M1Rules => _m1;

    LegacyRules Legacy => _r ?? throw new InvalidOperationException();
    DayRules M1 => _m1 ?? throw new InvalidOperationException();

    // ======== legacy (W2-08) ========================================================================

    /// <summary>True once the clock reads EndMinute (22:00) or later on its day.</summary>
    public bool IsDayOver(GameClock clock) => clock != null && clock.SecondOfDay >= Legacy.EndMinute * GameClock.SecondsPerMinute;

    /// <summary>One fixed tick of the day. Returns true when the day is over (the tick is not taken
    /// if it already was), so nothing runs past 22:00.</summary>
    public bool Tick(GameClock clock)
    {
      if (clock == null) return false;
      if (IsDayOver(clock)) return true;
      clock.Tick();
      return IsDayOver(clock);
    }

    /// <summary>Night: jump to the next day's StartMinute. Returns the seconds skipped.</summary>
    public long NextMorning(GameClock clock)
    {
      if (clock == null) return 0;
      long before = clock.TotalSeconds;
      clock.SkipToAbsolute(GameClock.AbsoluteSeconds(clock.Day + 1, Legacy.StartMinute));
      return clock.TotalSeconds - before;
    }

    /// <summary>Today's blackout skip: min(now + 2 h, 21:30). Today's float version could move the
    /// clock back if you blacked out after 21:30; this one skips nothing then.</summary>
    public long BlackoutSkip(GameClock clock)
    {
      if (clock == null) return 0;
      LegacyRules r = Legacy;
      long now = clock.TotalSeconds;
      long latest = now - clock.SecondOfDay + r.BlackoutLatestMinute * GameClock.SecondsPerMinute;
      long target = Math.Min(now + r.BlackoutSkipMinutes * GameClock.SecondsPerMinute, latest);
      return clock.SkipToAbsolute(target) ? target - now : 0;
    }

    // ======== M1 (M1-13) ============================================================================

    /// <summary>A new M1 clock at the given start (tuning.start), running at DaySec per 24 h.</summary>
    public GameClock NewClock(int day, int minuteOfDay, int tickHz = FixedTicker.DefaultHz) =>
      GameClock.StartAt(day, minuteOfDay, M1.DaySec, tickHz);

    /// <summary>Lights Out (00:00-06:00).</summary>
    public bool IsLightsOut(GameClock clock) => clock != null && clock.IsBetween(M1.LightsOutFrom, M1.LightsOutTo);

    /// <summary>Suspicion gain multiplier now, basis points (15,000 in Lights Out, else 10,000).</summary>
    public int SuspicionMulBp(GameClock clock) => IsLightsOut(clock) ? M1.LightsOutMulBp : EconomyRules.BasisPoints;

    /// <summary>The bed takes you (20:00-04:00). Location (motel Room 7) and "calm" are the caller's checks.</summary>
    public bool CanSleep(GameClock clock) => clock != null && clock.IsBetween(M1.SleepFrom, M1.SleepTo);

    /// <summary>Limits day for a time (day number rolling over at 06:00).</summary>
    public int LimitsDayAt(long totalSeconds)
    {
      long shifted = totalSeconds - (long)M1.ResetMinute * GameClock.SecondsPerMinute;
      long day = shifted >= 0 ? shifted / GameClock.SecondsPerDay : -((-shifted + GameClock.SecondsPerDay - 1) / GameClock.SecondsPerDay);
      return (int)(day + 1);
    }

    /// <summary>How many times the clock read <paramref name="minuteOfDay"/>:00 in (from, to].</summary>
    public static int Crossings(long from, long to, int minuteOfDay)
    {
      if (to <= from) return 0;
      long at = (((long)minuteOfDay % GameClock.MinutesPerDay + GameClock.MinutesPerDay) % GameClock.MinutesPerDay) * GameClock.SecondsPerMinute;
      long mod = from % GameClock.SecondsPerDay;
      if (mod < 0) mod += GameClock.SecondsPerDay;
      long first = from - mod + at;
      if (first <= from) first += GameClock.SecondsPerDay;
      if (to < first) return 0;
      long n = (to - first) / GameClock.SecondsPerDay + 1;
      return n > int.MaxValue ? int.MaxValue : (int)n;
    }

    /// <summary>One fixed tick. Reports 06:00 resets, Lights Out edges and a due pass out (04:00 crossed while
    /// awake; the caller then calls <see cref="PassOut"/>). Never ends the day: M1 is open-ended.</summary>
    public DayTick TickM1(GameClock clock)
    {
      var t = new DayTick();
      if (clock == null) return t;
      DayRules r = M1;
      long before = clock.TotalSeconds;
      clock.Tick();
      long after = clock.TotalSeconds;
      t.Resets = Crossings(before, after, r.ResetMinute);
      t.PassOutDue = Crossings(before, after, r.PassOutAt) > 0;
      t.LightsOutStarted = r.LightsOutFrom != r.LightsOutTo && Crossings(before, after, r.LightsOutFrom) > 0;
      t.LightsOutEnded = r.LightsOutFrom != r.LightsOutTo && Crossings(before, after, r.LightsOutTo) > 0;
      return t;
    }

    /// <summary>Jumps the clock forward to <paramref name="targetSeconds"/> (never back) and tells every
    /// listener. A target in the past skips nothing and reports an empty skip.</summary>
    public TimeSkip SkipTo(GameClock clock, long targetSeconds, SkipCause cause,
      IReadOnlyList<ITimeSkipListener> listeners = null, EventQueue events = null)
    {
      if (clock == null) return default;
      long from = clock.TotalSeconds;
      if (targetSeconds < from) targetSeconds = from;
      clock.SkipToAbsolute(targetSeconds);
      long to = clock.TotalSeconds;
      var skip = new TimeSkip(cause, from, to, IsM1 ? Crossings(from, to, M1.ResetMinute) : 0);
      if (to > from && listeners != null)
        foreach (var l in listeners) l?.OnTimeSkipped(in skip, clock, events);
      return skip;
    }

    /// <summary>Skips <paramref name="seconds"/> forward (caught +6 h, busted +2 h).</summary>
    public TimeSkip SkipFor(GameClock clock, long seconds, SkipCause cause,
      IReadOnlyList<ITimeSkipListener> listeners = null, EventQueue events = null) =>
      clock == null ? default : SkipTo(clock, seconds > 0 ? SatAdd(clock.TotalSeconds, seconds) : clock.TotalSeconds, cause, listeners, events);

    /// <summary>Sleep: in 20:00-04:00, skip to the next 08:00; full heal, Known ×0.5 and autosave are for the
    /// caller to apply (flags in the result). Outside the window nothing happens (Ok = false).</summary>
    public SleepResult Sleep(GameClock clock, IReadOnlyList<ITimeSkipListener> listeners = null, EventQueue events = null, int player = 0)
    {
      DayRules r = M1;
      if (!CanSleep(clock)) return new SleepResult(false, default, false, false, EconomyRules.BasisPoints);
      long target = clock.TotalSeconds + clock.SecondsUntil(r.SleepWakeMinute);
      TimeSkip skip = SkipTo(clock, target, SkipCause.Sleep, listeners, events);
      if (r.SleepKnownMulBp < EconomyRules.BasisPoints) events?.Push(SimEvent.Note(player, "note.known.halved"));
      return new SleepResult(true, skip, r.SleepHealFull, r.SleepAutosave, r.SleepKnownMulBp);
    }

    /// <summary>Pass out (04:00 while awake): wake at the motel at the next 11:00, lose 10% of dirty cash but
    /// never below $50. Clean, stash and carried items are untouched.</summary>
    public PassOutResult PassOut(GameClock clock, Wallet wallet, IReadOnlyList<ITimeSkipListener> listeners = null, EventQueue events = null, int player = 0)
    {
      DayRules r = M1;
      if (!CanPassOut(clock)) return default; // A1: only in [04:00, 11:00), otherwise a no-op
      long lost = wallet != null ? wallet.LoseDirtyShare(r.PassOutDirtyLossBp, r.PassOutCashFloor) : 0;
      long target = clock.TotalSeconds + clock.SecondsUntil(r.PassOutWakeMinute);
      TimeSkip skip = SkipTo(clock, target, SkipCause.PassOut, listeners, events);
      events?.Push(new SimEvent(SimEventKind.Text, player, "tess", "tess.passout", value: lost > int.MaxValue ? int.MaxValue : (int)lost));
      return new PassOutResult(skip, lost, r.PassOutWakeAt);
    }

    /// <summary>Pass out applies only between PassOutAt (04:00) and the wake time (11:00).</summary>
    public bool CanPassOut(GameClock clock) => clock != null && clock.IsBetween(M1.PassOutAt, M1.PassOutWakeMinute);

    static long SatAdd(long a, long b) => b > long.MaxValue - a ? long.MaxValue : a + b;
  }
}
