// Snow.Sim core: fixed-rate tick accumulator (ARCHITECTURE §2 rule 5, network rule R6).
using System;

namespace Snow.Sim
{
  /// <summary>
  /// Turns variable real frame times into a whole number of fixed sim ticks (20 Hz by default).
  /// Time is accumulated in integer microseconds, so 3 frames of 1/60 s give exactly one tick and
  /// the result never drifts. A frame longer than <see cref="MaxFrameDt"/> is clamped, and at most
  /// <see cref="MaxTicksPerAdvance"/> ticks run per call; any further backlog is dropped
  /// (the game slows down instead of spiralling). While paused nothing accumulates.
  /// </summary>
  public sealed class FixedTicker
  {
    public const int DefaultHz = 20;
    public const double DefaultMaxFrameDt = 0.25;

    readonly long _tickUs;
    readonly long _maxFrameUs;
    long _accUs;

    public FixedTicker(int hz = DefaultHz, double maxFrameDt = DefaultMaxFrameDt, int maxTicksPerAdvance = 0)
    {
      Hz = hz > 0 ? hz : DefaultHz;
      _tickUs = Math.Max(1L, 1_000_000L / Hz);
      if (double.IsNaN(maxFrameDt) || maxFrameDt <= 0) maxFrameDt = DefaultMaxFrameDt;
      _maxFrameUs = (long)Math.Round(maxFrameDt * 1_000_000.0);
      MaxFrameDt = _maxFrameUs / 1_000_000.0;
      // Default cap: whatever one clamped frame can produce (5 at 20 Hz / 0.25 s).
      MaxTicksPerAdvance = maxTicksPerAdvance > 0 ? maxTicksPerAdvance : (int)Math.Max(1L, (_maxFrameUs + _tickUs - 1) / _tickUs);
    }

    public int Hz { get; }
    /// <summary>Seconds per tick (0.05 at 20 Hz). Pass this to sim Tick(dt).</summary>
    public double TickDt => _tickUs / 1_000_000.0;
    public float TickDtF => (float)TickDt;
    public double MaxFrameDt { get; }
    public int MaxTicksPerAdvance { get; }

    /// <summary>Menu pause / focus loss: Advance returns 0 and nothing accumulates.</summary>
    public bool Paused { get; set; }

    /// <summary>Ticks run since construction or <see cref="Reset"/>.</summary>
    public long TotalTicks { get; private set; }

    /// <summary>Backlog dropped by the clamps, in ticks (diagnostics).</summary>
    public long DroppedTicks { get; private set; }

    /// <summary>Fraction of the next tick already accumulated, 0..1 (for render interpolation).</summary>
    public float Alpha => (float)((double)_accUs / _tickUs);

    /// <summary>Adds one frame of real time and returns how many ticks to run now.
    /// NaN, negative or paused frames add nothing.</summary>
    public int Advance(double realDt)
    {
      if (Paused || double.IsNaN(realDt) || realDt <= 0) return 0;
      long us = realDt >= MaxFrameDt ? _maxFrameUs : (long)Math.Round(realDt * 1_000_000.0);
      _accUs += us;
      long ticks = _accUs / _tickUs;
      _accUs -= ticks * _tickUs;
      if (ticks > MaxTicksPerAdvance)
      {
        DroppedTicks += ticks - MaxTicksPerAdvance;
        ticks = MaxTicksPerAdvance;
      }
      TotalTicks += ticks;
      return (int)ticks;
    }

    /// <summary>Drops any partial tick (e.g. after loading a save).</summary>
    public void Reset()
    {
      _accUs = 0;
      TotalTicks = 0;
      DroppedTicks = 0;
    }
  }
}
