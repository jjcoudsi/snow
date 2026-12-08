// Snow.Sim core: the in-game clock. Absolute whole sim-seconds, 24 h days, forward only.
using System;
using System.Globalization;

namespace Snow.Sim
{
  /// <summary>
  /// Absolute game time in whole sim-seconds since Day 1 00:00 (<see cref="TotalSeconds"/>).
  /// One game day lasts <see cref="RealSecondsPerDay"/> real seconds (tuning <c>clock.daySec</c>, 900).
  /// Driven by fixed ticks: each tick adds 86400 / ticksPerDay sim-seconds with an exact integer
  /// remainder, so no time is lost or invented over any number of ticks.
  /// Monotonic: there is no API that moves time backwards; <see cref="Skip"/> refuses negatives.
  /// </summary>
  public sealed class GameClock
  {
    public const long SecondsPerMinute = 60;
    public const long SecondsPerHour = 3600;
    public const long SecondsPerDay = 86400;
    public const int MinutesPerDay = 1440;
    public const double DefaultRealSecondsPerDay = 900;

    /// <summary>Upper bound on TotalSeconds (about 10^8 game days): keeps the maths far from overflow.</summary>
    public const long MaxSeconds = SecondsPerDay * 100_000_000L;

    long _seconds;
    long _remainder; // in units of 1/TicksPerDay sim-second; always 0 <= _remainder < TicksPerDay

    public GameClock(double realSecondsPerDay = DefaultRealSecondsPerDay, int tickHz = FixedTicker.DefaultHz, long startSeconds = 0)
    {
      if (double.IsNaN(realSecondsPerDay) || double.IsInfinity(realSecondsPerDay) || realSecondsPerDay <= 0)
        realSecondsPerDay = DefaultRealSecondsPerDay;
      if (tickHz <= 0) tickHz = FixedTicker.DefaultHz;
      RealSecondsPerDay = realSecondsPerDay;
      TickHz = tickHz;
      TicksPerDay = (int)Math.Max(1, Math.Min(int.MaxValue, Math.Round(realSecondsPerDay * tickHz)));
      _seconds = Clamp(startSeconds);
    }

    /// <summary>A clock that starts on <paramref name="day"/> (1-based) at <paramref name="minuteOfDay"/>.</summary>
    public static GameClock StartAt(int day, int minuteOfDay, double realSecondsPerDay = DefaultRealSecondsPerDay, int tickHz = FixedTicker.DefaultHz)
    {
      if (day < 1) day = 1;
      minuteOfDay = ((minuteOfDay % MinutesPerDay) + MinutesPerDay) % MinutesPerDay;
      return new GameClock(realSecondsPerDay, tickHz, (day - 1) * SecondsPerDay + minuteOfDay * SecondsPerMinute);
    }

    /// <summary>Rebuilds a clock from saved values; bad values are clamped (never throws).</summary>
    public static GameClock FromSave(long totalSeconds, long subTickRemainder, double realSecondsPerDay = DefaultRealSecondsPerDay, int tickHz = FixedTicker.DefaultHz)
    {
      var c = new GameClock(realSecondsPerDay, tickHz, totalSeconds);
      c._remainder = subTickRemainder < 0 || subTickRemainder >= c.TicksPerDay ? 0 : subTickRemainder;
      return c;
    }

    /// <summary>Rebuilds a clock whose remainder was saved in units of <paramref name="savedTicksPerDay"/>.
    /// If clock.daySec (or the tick rate) changed since the save, the remainder is rescaled to the new
    /// units (rounded down), so it always stays below the current TicksPerDay. Never throws.</summary>
    public static GameClock FromSave(long totalSeconds, long subTickRemainder, long savedTicksPerDay,
                                     double realSecondsPerDay, int tickHz = FixedTicker.DefaultHz)
    {
      var c = new GameClock(realSecondsPerDay, tickHz, totalSeconds);
      if (savedTicksPerDay <= 0 || savedTicksPerDay > int.MaxValue || subTickRemainder < 0 || subTickRemainder >= savedTicksPerDay)
        return c; // unknown or corrupt units: drop the (sub-second) remainder
      // remainder < saved <= int.MaxValue and TicksPerDay <= int.MaxValue: product < 2^62, no overflow.
      long r = savedTicksPerDay == c.TicksPerDay ? subTickRemainder : subTickRemainder * c.TicksPerDay / savedTicksPerDay;
      c._remainder = r < c.TicksPerDay ? r : 0;
      return c;
    }

    /// <summary>Save form: {"totalSeconds":long,"subTick":long,"ticksPerDay":int}.</summary>
    public JsonNode ToJson() =>
      JsonNode.NewObject()
        .Set("totalSeconds", _seconds)
        .Set("subTick", _remainder)
        .Set("ticksPerDay", TicksPerDay);

    /// <summary>Reads <see cref="ToJson"/> output with the current day length and tick rate
    /// (rescaling the remainder if they changed). Never throws; false plus a reason on bad data.</summary>
    public static bool TryFromJson(JsonNode node, double realSecondsPerDay, int tickHz, out GameClock clock, out string error)
    {
      clock = null;
      error = null;
      if (node == null || !node.IsObject) { error = "clock: not an object"; return false; }
      if (!node["totalSeconds"].TryGetLong(out long total) || total < 0 || total > MaxSeconds)
      { error = "clock: bad totalSeconds"; return false; }
      if (!node["subTick"].TryGetLong(out long sub) || sub < 0)
      { error = "clock: bad subTick"; return false; }
      if (!node["ticksPerDay"].TryGetLong(out long tpd) || tpd <= 0 || tpd > int.MaxValue || sub >= tpd)
      { error = "clock: bad ticksPerDay"; return false; }
      clock = FromSave(total, sub, tpd, realSecondsPerDay, tickHz);
      return true;
    }

    // ---- configuration ---------------------------------------------------------------

    public double RealSecondsPerDay { get; }
    public int TickHz { get; }
    /// <summary>Fixed ticks in one game day (18000 for 900 s at 20 Hz).</summary>
    public int TicksPerDay { get; }
    /// <summary>Game seconds per real second (96 for a 900 s day).</summary>
    public double GameSecondsPerRealSecond => SecondsPerDay / RealSecondsPerDay;

    // ---- absolute time ---------------------------------------------------------------

    public long TotalSeconds => _seconds;
    public long TotalMinutes => _seconds / SecondsPerMinute;
    /// <summary>Sub-second progress to save alongside TotalSeconds (exact continuity).</summary>
    public long SubTickRemainder => _remainder;

    // ---- calendar helpers ------------------------------------------------------------

    /// <summary>1-based day number.</summary>
    public int Day => (int)(_seconds / SecondsPerDay) + 1;
    public int SecondOfDay => (int)(_seconds % SecondsPerDay);
    public int MinuteOfDay => SecondOfDay / 60;
    public int Hour => SecondOfDay / 3600;
    public int Minute => SecondOfDay / 60 % 60;
    public int Second => SecondOfDay % 60;
    /// <summary>Hours since midnight as a fraction, e.g. 21.5 at 21:30 (for lighting, not rules).</summary>
    public double HourOfDay => SecondOfDay / 3600.0;

    /// <summary>True when the time of day is in [fromMinute, toMinute); wraps midnight when from &gt; to
    /// (22:00-04:00). from == to is an empty window.</summary>
    public bool IsBetween(int fromMinute, int toMinute) => IsMinuteBetween(MinuteOfDay, fromMinute, toMinute);

    public static bool IsMinuteBetween(int minute, int fromMinute, int toMinute)
    {
      if (fromMinute == toMinute) return false;
      return fromMinute < toMinute
        ? minute >= fromMinute && minute < toMinute
        : minute >= fromMinute || minute < toMinute;
    }

    /// <summary>Seconds from now until the clock next reads <paramref name="minuteOfDay"/>:00
    /// (0 if it reads exactly that now).</summary>
    public long SecondsUntil(int minuteOfDay)
    {
      long target = (((long)minuteOfDay % MinutesPerDay + MinutesPerDay) % MinutesPerDay) * SecondsPerMinute;
      long diff = target - SecondOfDay;
      return diff < 0 ? diff + SecondsPerDay : diff;
    }

    /// <summary>Absolute second at which <paramref name="day"/> (1-based) reads <paramref name="minuteOfDay"/>.</summary>
    public static long AbsoluteSeconds(int day, int minuteOfDay) =>
      (Math.Max(1, day) - 1) * SecondsPerDay + (long)minuteOfDay * SecondsPerMinute;

    // ---- moving forward --------------------------------------------------------------

    /// <summary>Advances by one fixed tick.</summary>
    public void Tick() => Advance(1);

    /// <summary>Advances by whole fixed ticks; negative or zero does nothing.</summary>
    public void Advance(int ticks)
    {
      if (ticks <= 0) return;
      // remainder < TicksPerDay <= int.MaxValue and ticks * 86400 < 2^47: no overflow.
      long total = _remainder + ticks * SecondsPerDay;
      _seconds = Clamp(_seconds + total / TicksPerDay);
      _remainder = total % TicksPerDay;
    }

    /// <summary>Jumps forward (sleep, caught, pass out). Returns false and does nothing for negative input.</summary>
    public bool Skip(long seconds)
    {
      if (seconds < 0) return false;
      _seconds = Clamp(seconds > MaxSeconds ? MaxSeconds : _seconds + seconds);
      return true;
    }

    public bool SkipMinutes(long minutes) =>
      minutes >= 0 && Skip(minutes > MaxSeconds / SecondsPerMinute ? MaxSeconds : minutes * SecondsPerMinute);

    /// <summary>Jumps to the next time the clock reads <paramref name="minuteOfDay"/>:00 and returns the
    /// seconds skipped (0 if already there).</summary>
    public long SkipTo(int minuteOfDay)
    {
      long s = SecondsUntil(minuteOfDay);
      Skip(s);
      return s;
    }

    /// <summary>Jumps to an absolute time; returns false (and does nothing) if that is in the past.</summary>
    public bool SkipToAbsolute(long totalSeconds) => totalSeconds >= _seconds && Skip(totalSeconds - _seconds);

    // ---- text ------------------------------------------------------------------------

    /// <summary>"HH:MM" (24 h) to minutes after midnight. Accepts "8:05" and "08:05"; rejects "24:00".</summary>
    public static bool TryParseHhMm(string s, out int minuteOfDay)
    {
      minuteOfDay = 0;
      if (s == null) return false;
      int colon = s.IndexOf(':');
      if (colon < 1 || colon > 2 || s.Length != colon + 3) return false;
      if (!int.TryParse(s.Substring(0, colon), NumberStyles.None, CultureInfo.InvariantCulture, out int h)) return false;
      if (!int.TryParse(s.Substring(colon + 1, 2), NumberStyles.None, CultureInfo.InvariantCulture, out int m)) return false;
      if (h > 23 || m > 59) return false;
      minuteOfDay = h * 60 + m;
      return true;
    }

    /// <summary>Minutes after midnight to "HH:MM" (wraps outside 0..1439).</summary>
    public static string FormatHhMm(int minuteOfDay)
    {
      int m = ((minuteOfDay % MinutesPerDay) + MinutesPerDay) % MinutesPerDay;
      return (m / 60).ToString("00", CultureInfo.InvariantCulture) + ":" + (m % 60).ToString("00", CultureInfo.InvariantCulture);
    }

    /// <summary>"Day 2 21:40" (debug only; UI goes through Loc).</summary>
    public override string ToString() => "Day " + Day.ToString(CultureInfo.InvariantCulture) + " " + FormatHhMm(MinuteOfDay);

    static long Clamp(long s) => s < 0 ? 0 : s > MaxSeconds ? MaxSeconds : s;
  }
}
