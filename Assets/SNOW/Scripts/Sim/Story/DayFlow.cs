// Snow.Sim story (W2-08): the legacy day window on the GameClock. Today's SnowGame kept a float hour
// (8 → 22, hour += dt × 14 / daySeconds); here the window is minutes of a 24 h GameClock that runs at
// LegacyRules.ClockRealSecondsPerDay, so 08:00 → 22:00 still takes daySeconds of fixed ticks.
// Time only moves forward: the night and the blackout are GameClock skips. M1-13 replaces this with
// the 24 h day (900 s, 06:00 reset, sleep, pass out).
using System;

namespace Snow.Sim.Story
{
  public sealed class DayFlow
  {
    readonly LegacyRules _r;

    public DayFlow(LegacyRules rules) { _r = rules ?? throw new ArgumentNullException(nameof(rules)); }

    /// <summary>True once the clock reads EndMinute (22:00) or later on its day.</summary>
    public bool IsDayOver(GameClock clock) => clock != null && clock.SecondOfDay >= _r.EndMinute * GameClock.SecondsPerMinute;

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
      clock.SkipToAbsolute(GameClock.AbsoluteSeconds(clock.Day + 1, _r.StartMinute));
      return clock.TotalSeconds - before;
    }

    /// <summary>Today's blackout skip: min(now + 2 h, 21:30). Today's float version could move the
    /// clock back if you blacked out after 21:30; this one skips nothing then.</summary>
    public long BlackoutSkip(GameClock clock)
    {
      if (clock == null) return 0;
      long now = clock.TotalSeconds;
      long latest = now - clock.SecondOfDay + _r.BlackoutLatestMinute * GameClock.SecondsPerMinute;
      long target = Math.Min(now + _r.BlackoutSkipMinutes * GameClock.SecondsPerMinute, latest);
      return clock.SkipToAbsolute(target) ? target - now : 0;
    }
  }
}
