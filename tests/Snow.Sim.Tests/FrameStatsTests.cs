// Wave 8 perf bench: Sim/Dev/FrameStats, CounterStats and BenchReport. Deterministic fixtures only.
using NUnit.Framework;
using Snow.Sim.Dev;

namespace Snow.Sim.Tests.Dev
{
  public class FrameStatsTests
  {
    /// <summary>Frames of 1, 2, ..., n ms.</summary>
    static FrameStats Ramp(int n)
    {
      var f = new FrameStats();
      for (int i = 1; i <= n; i++) f.Add(i);
      return f;
    }

    [Test]
    public void Percentiles_use_nearest_rank()
    {
      FrameStats f = Ramp(100);
      Assert.AreEqual(100, f.Count);
      Assert.AreEqual(50.5, f.Avg, 1e-9);
      Assert.AreEqual(50, f.P50);
      Assert.AreEqual(95, f.P95);
      Assert.AreEqual(99, f.P99);
      Assert.AreEqual(100, f.Worst);
    }

    [Test]
    public void Percentiles_ignore_insertion_order()
    {
      var f = new FrameStats();
      for (int i = 100; i >= 1; i--) f.Add(i);
      Assert.AreEqual(95, f.P95);
      Assert.AreEqual(1, f.Percentile(0));
      Assert.AreEqual(100, f.Percentile(100));
    }

    [Test]
    public void Percentiles_refresh_after_more_frames()
    {
      FrameStats f = Ramp(10);
      Assert.AreEqual(10, f.Worst);
      f.Add(50);
      Assert.AreEqual(50, f.Worst);
    }

    [Test]
    public void One_percent_low_is_mean_of_slowest_one_percent()
    {
      // 198 frames at 10 ms and 2 at 40 / 60 ms: slowest 1% of 200 = 2 frames, mean 50 ms -> 20 fps.
      var f = new FrameStats();
      for (int i = 0; i < 198; i++) f.Add(10);
      f.Add(40);
      f.Add(60);
      Assert.AreEqual(20.0, f.OnePercentLowFps, 1e-9);
    }

    [Test]
    public void One_percent_low_uses_at_least_one_frame()
    {
      var f = new FrameStats();
      f.Add(10);
      f.Add(20);
      Assert.AreEqual(50.0, f.OnePercentLowFps, 1e-9);
    }

    [Test]
    public void Hitch_counts_are_strictly_over_the_budget()
    {
      var f = new FrameStats();
      foreach (double ms in new[] { 8.0, 16.7, 16.8, 33.3, 33.4, 100.0 }) f.Add(ms);
      Assert.AreEqual(4, f.Hitches16);
      Assert.AreEqual(2, f.Hitches33);
      Assert.AreEqual(3, f.HitchesOver(30));
    }

    [Test]
    public void Empty_segment_reports_zeros_and_misses_budget()
    {
      var f = new FrameStats();
      Assert.AreEqual(0, f.Count);
      Assert.AreEqual(0, f.Avg);
      Assert.AreEqual(0, f.P95);
      Assert.AreEqual(0, f.Worst);
      Assert.AreEqual(0, f.OnePercentLowFps);
      Assert.AreEqual(0, f.Hitches16);
      Assert.IsFalse(f.Meets60);
    }

    [Test]
    public void Invalid_samples_are_ignored()
    {
      var f = new FrameStats();
      f.Add(double.NaN);
      f.Add(double.PositiveInfinity);
      f.Add(-1);
      f.Add(5);
      Assert.AreEqual(1, f.Count);
      Assert.AreEqual(5, f.Avg);
    }

    [Test]
    public void Meets60_compares_p95_with_16_7()
    {
      var ok = new FrameStats();
      for (int i = 0; i < 100; i++) ok.Add(i < 95 ? 16.7 : 40);
      Assert.IsTrue(ok.Meets60);
      var bad = new FrameStats();
      for (int i = 0; i < 100; i++) bad.Add(i < 94 ? 10 : 20);
      Assert.IsFalse(bad.Meets60);
    }

    [Test]
    public void Counter_tracks_avg_and_max()
    {
      var c = new CounterStats();
      c.Add(100);
      c.Add(300);
      c.Add(200);
      Assert.AreEqual(3, c.Count);
      Assert.AreEqual(200, c.Avg, 1e-9);
      Assert.AreEqual(300, c.Max);
    }

    [Test]
    public void Report_has_header_a_row_per_segment_counters_and_budget_lines()
    {
      var r = new BenchReport();
      r.AddHeader("GPU", "NVIDIA GeForce GTX 1660");
      BenchSegment a = r.Segment("A idle");
      for (int i = 0; i < 100; i++) a.AddFrame(10);
      a.AddCounter("draw calls", 200);
      a.AddCounter("draw calls", 400);
      BenchSegment c = r.Segment("C stress");
      for (int i = 0; i < 100; i++) c.AddFrame(25);
      r.Segment("B empty");

      string md = r.ToMarkdown();
      StringAssert.Contains("- **GPU**: NVIDIA GeForce GTX 1660", md);
      StringAssert.Contains("| draw calls avg / max |", md);
      StringAssert.Contains("| A idle | 100 | 10.00 | 10.00 | 10.00 | 10.00 | 100.0 | 10.00 | 0 | 0 | 300 / 400 |", md);
      StringAssert.Contains("| C stress | 100 | 25.00 |", md);
      StringAssert.Contains("| B empty | 0 | - |", md);
      StringAssert.Contains("- A idle: meets 60 fps budget: yes (p95 <= 16.7 ms", md);
      StringAssert.Contains("- C stress: meets 60 fps budget: no (p95 <= 16.7 ms", md);
      StringAssert.Contains("- B empty: meets 60 fps budget: no (p95 <= 16.7 ms; p95 = no frames)", md);
    }

    [Test]
    public void Segment_returns_the_same_instance_by_name()
    {
      var r = new BenchReport();
      Assert.AreSame(r.Segment("A"), r.Segment("A"));
      Assert.AreEqual(1, r.Segments.Count);
    }
  }
}
