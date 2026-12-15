// Wave 8 perf bench: plain-C# frame statistics and the markdown report the F8 bench (Game/Debug/PerfBench) writes.
// Observations only: the report states numbers and whether p95 sits inside the 60 fps budget; it decides nothing.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Snow.Sim.Dev
{
  /// <summary>Frame-time samples for one bench segment (milliseconds per frame).</summary>
  public sealed class FrameStats
  {
    /// <summary>The 60 fps frame budget in ms.</summary>
    public const double Budget60Ms = 16.7;
    /// <summary>The 30 fps frame budget in ms (a frame over this is a visible hitch).</summary>
    public const double Budget30Ms = 33.3;

    readonly List<double> _ms = new List<double>();
    double[] _sorted;
    double _sum;

    /// <summary>Number of frames recorded.</summary>
    public int Count => _ms.Count;

    /// <summary>Adds one frame time in ms. Negative, NaN and infinite values are ignored.</summary>
    public void Add(double frameMs)
    {
      if (double.IsNaN(frameMs) || double.IsInfinity(frameMs) || frameMs < 0) return;
      _ms.Add(frameMs);
      _sum += frameMs;
      _sorted = null;
    }

    /// <summary>Mean frame time in ms (0 when empty).</summary>
    public double Avg => _ms.Count == 0 ? 0 : _sum / _ms.Count;
    /// <summary>Median frame time (nearest rank).</summary>
    public double P50 => Percentile(50);
    /// <summary>95th percentile frame time (nearest rank).</summary>
    public double P95 => Percentile(95);
    /// <summary>99th percentile frame time (nearest rank).</summary>
    public double P99 => Percentile(99);
    /// <summary>Slowest frame in ms (0 when empty).</summary>
    public double Worst => _ms.Count == 0 ? 0 : Sorted()[_ms.Count - 1];

    /// <summary>Nearest-rank percentile in ms: the smallest sample with at least p% of samples at or below it. 0 when empty.</summary>
    public double Percentile(double p)
    {
      if (_ms.Count == 0) return 0;
      double[] s = Sorted();
      int rank = (int)Math.Ceiling(Math.Max(0, Math.Min(100, p)) / 100.0 * s.Length);
      if (rank < 1) rank = 1;
      return s[rank - 1];
    }

    /// <summary>"1% low" fps: 1000 / the mean of the slowest 1% of frames (at least one frame). 0 when empty.</summary>
    public double OnePercentLowFps
    {
      get
      {
        if (_ms.Count == 0) return 0;
        double[] s = Sorted();
        int n = Math.Max(1, (int)Math.Ceiling(s.Length * 0.01));
        double sum = 0;
        for (int i = s.Length - n; i < s.Length; i++) sum += s[i];
        double mean = sum / n;
        return mean <= 0 ? 0 : 1000.0 / mean;
      }
    }

    /// <summary>Frames strictly slower than <paramref name="ms"/>.</summary>
    public int HitchesOver(double ms)
    {
      int c = 0;
      foreach (double v in _ms) if (v > ms) c++;
      return c;
    }

    /// <summary>Frames over 16.7 ms (missed 60 fps).</summary>
    public int Hitches16 => HitchesOver(Budget60Ms);
    /// <summary>Frames over 33.3 ms (missed 30 fps).</summary>
    public int Hitches33 => HitchesOver(Budget30Ms);
    /// <summary>True when there are frames and p95 is at or under 16.7 ms.</summary>
    public bool Meets60 => _ms.Count > 0 && P95 <= Budget60Ms;

    double[] Sorted()
    {
      if (_sorted == null) { _sorted = _ms.ToArray(); Array.Sort(_sorted); }
      return _sorted;
    }
  }

  /// <summary>Running average and max of one extra per-frame counter (draw calls, GC bytes, ...).</summary>
  public sealed class CounterStats
  {
    double _sum;
    /// <summary>Samples added.</summary>
    public int Count { get; private set; }
    /// <summary>Largest sample (0 when empty).</summary>
    public double Max { get; private set; }
    /// <summary>Mean sample (0 when empty).</summary>
    public double Avg => Count == 0 ? 0 : _sum / Count;

    /// <summary>Adds one sample; NaN and infinities are ignored.</summary>
    public void Add(double v)
    {
      if (double.IsNaN(v) || double.IsInfinity(v)) return;
      Max = Count == 0 ? v : Math.Max(Max, v);
      _sum += v;
      Count++;
    }
  }

  /// <summary>One named bench segment: frame times plus extra counters in insertion order.</summary>
  public sealed class BenchSegment
  {
    readonly List<string> _order = new List<string>();
    readonly Dictionary<string, CounterStats> _counters = new Dictionary<string, CounterStats>(StringComparer.Ordinal);

    /// <summary>Creates a segment called <paramref name="name"/>.</summary>
    public BenchSegment(string name) { Name = name ?? ""; }

    /// <summary>Segment label (first column of the report).</summary>
    public string Name { get; }
    /// <summary>Frame times of this segment.</summary>
    public FrameStats Frames { get; } = new FrameStats();
    /// <summary>Counter names in first-added order.</summary>
    public IReadOnlyList<string> CounterNames => _order;

    /// <summary>Adds one frame time in ms.</summary>
    public void AddFrame(double frameMs) => Frames.Add(frameMs);

    /// <summary>Adds a sample to the named counter, creating it on first use.</summary>
    public void AddCounter(string name, double value) => Counter(name).Add(value);

    /// <summary>The named counter (created empty on first use).</summary>
    public CounterStats Counter(string name)
    {
      name = name ?? "";
      if (!_counters.TryGetValue(name, out CounterStats c))
      {
        c = new CounterStats();
        _counters[name] = c;
        _order.Add(name);
      }
      return c;
    }

    /// <summary>True when the segment has this counter.</summary>
    public bool HasCounter(string name) => name != null && _counters.ContainsKey(name);
  }

  /// <summary>Builds the bench markdown: header lines, one table row per segment, one budget line per segment.</summary>
  public sealed class BenchReport
  {
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    readonly List<KeyValuePair<string, string>> _header = new List<KeyValuePair<string, string>>();
    readonly List<BenchSegment> _segments = new List<BenchSegment>();

    /// <summary>Report title.</summary>
    public string Title { get; set; } = "SNOW frame benchmark"; // loc-ok: dev report
    /// <summary>Segments in run order.</summary>
    public IReadOnlyList<BenchSegment> Segments => _segments;

    /// <summary>Adds a "key: value" header line (GPU, resolution, quality, Unity version...).</summary>
    public void AddHeader(string key, string value) => _header.Add(new KeyValuePair<string, string>(key ?? "", value ?? ""));

    /// <summary>The segment with this name, appended if new.</summary>
    public BenchSegment Segment(string name)
    {
      foreach (BenchSegment s in _segments) if (s.Name == name) return s;
      var seg = new BenchSegment(name);
      _segments.Add(seg);
      return seg;
    }

    /// <summary>The markdown report.</summary>
    public string ToMarkdown()
    {
      var sb = new StringBuilder();
      sb.Append("# ").Append(Title).Append('\n').Append('\n');
      foreach (KeyValuePair<string, string> h in _header) sb.Append("- **").Append(h.Key).Append("**: ").Append(h.Value).Append('\n'); // loc-ok: dev report
      if (_header.Count > 0) sb.Append('\n');

      var counters = new List<string>();
      foreach (BenchSegment s in _segments)
        foreach (string c in s.CounterNames)
          if (!counters.Contains(c)) counters.Add(c);

      sb.Append("| Segment | Frames | Avg ms | P50 ms | P95 ms | P99 ms | 1% low fps | Worst ms | >16.7 ms | >33.3 ms |"); // loc-ok: dev report
      foreach (string c in counters) sb.Append(' ').Append(c).Append(" avg / max |"); // loc-ok: dev report
      sb.Append('\n').Append("|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|"); // loc-ok: dev report
      foreach (string _ in counters) sb.Append("---:|"); // loc-ok: dev report
      sb.Append('\n');

      foreach (BenchSegment s in _segments)
      {
        FrameStats f = s.Frames;
        bool any = f.Count > 0;
        sb.Append("| ").Append(s.Name).Append(" | ").Append(f.Count.ToString(Inv)).Append(" | ")
          .Append(Ms(any, f.Avg)).Append(" | ").Append(Ms(any, f.P50)).Append(" | ").Append(Ms(any, f.P95)).Append(" | ")
          .Append(Ms(any, f.P99)).Append(" | ").Append(any ? f.OnePercentLowFps.ToString("0.0", Inv) : "-").Append(" | ")
          .Append(Ms(any, f.Worst)).Append(" | ").Append(f.Hitches16.ToString(Inv)).Append(" | ").Append(f.Hitches33.ToString(Inv)).Append(" |");
        foreach (string c in counters)
        {
          if (s.HasCounter(c) && s.Counter(c).Count > 0)
          {
            CounterStats cs = s.Counter(c);
            sb.Append(' ').Append(Num(cs.Avg)).Append(" / ").Append(Num(cs.Max)).Append(" |");
          }
          else sb.Append(" - |");
        }
        sb.Append('\n');
      }
      sb.Append('\n');

      foreach (BenchSegment s in _segments)
      {
        FrameStats f = s.Frames;
        sb.Append("- ").Append(s.Name).Append(": meets 60 fps budget: ").Append(f.Meets60 ? "yes" : "no") // loc-ok: dev report
          .Append(" (p95 <= 16.7 ms; p95 = ").Append(f.Count > 0 ? f.P95.ToString("0.00", Inv) + " ms" : "no frames").Append(")\n"); // loc-ok: dev report
      }
      return sb.ToString();
    }

    static string Ms(bool any, double v) => any ? v.ToString("0.00", Inv) : "-";

    static string Num(double v) => Math.Abs(v) >= 100 ? v.ToString("0", Inv) : v.ToString("0.##", Inv);
  }
}
