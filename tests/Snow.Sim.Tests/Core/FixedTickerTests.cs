using System.Collections.Generic;
using NUnit.Framework;

namespace Snow.Sim.Tests.Core
{
  public class FixedTickerTests
  {
    [Test]
    public void SixtyFpsGivesTwentyTicksPerSecond()
    {
      var t = new FixedTicker();
      int ticks = 0;
      for (int i = 0; i < 600; i++) ticks += t.Advance(1.0 / 60.0);
      Assert.That(ticks, Is.EqualTo(200));
      Assert.That(t.TotalTicks, Is.EqualTo(200));
      Assert.That(t.TickDt, Is.EqualTo(0.05));
    }

    [Test]
    public void ThreeFramesAtSixtyMakeExactlyOneTick()
    {
      var t = new FixedTicker();
      Assert.That(t.Advance(1.0 / 60.0), Is.EqualTo(0));
      Assert.That(t.Advance(1.0 / 60.0), Is.EqualTo(0));
      Assert.That(t.Advance(1.0 / 60.0), Is.EqualTo(1));
    }

    [Test]
    public void OddFrameRatesDoNotDrift()
    {
      var t = new FixedTicker();
      int ticks = 0;
      for (int i = 0; i < 144 * 100; i++) ticks += t.Advance(1.0 / 144.0); // 100 s at 144 fps
      Assert.That(ticks, Is.InRange(1999, 2000));
    }

    [Test]
    public void AlphaTracksTheRemainder()
    {
      var t = new FixedTicker();
      t.Advance(0.075);
      Assert.That(t.Alpha, Is.EqualTo(0.5f).Within(1e-4f));
    }

    [Test]
    public void LongFrameIsClampedAndBacklogDropped()
    {
      var t = new FixedTicker();
      Assert.That(t.MaxTicksPerAdvance, Is.EqualTo(5));
      Assert.That(t.Advance(10.0), Is.EqualTo(5), "a 10 s hitch runs at most 0.25 s of sim");
      Assert.That(t.Advance(0.001), Is.EqualTo(0), "nothing left over from the hitch");

      var capped = new FixedTicker(20, 1.0, 3);
      Assert.That(capped.Advance(1.0), Is.EqualTo(3));
      Assert.That(capped.DroppedTicks, Is.EqualTo(17));
      Assert.That(capped.Advance(0.04), Is.EqualTo(0), "dropped backlog is not replayed");
    }

    [Test]
    public void BadOrPausedFramesAddNothing()
    {
      var t = new FixedTicker();
      Assert.That(t.Advance(double.NaN), Is.EqualTo(0));
      Assert.That(t.Advance(-1), Is.EqualTo(0));
      Assert.That(t.Advance(double.PositiveInfinity), Is.EqualTo(5), "infinity clamps like any long frame");
      t.Paused = true;
      Assert.That(t.Advance(0.2), Is.EqualTo(0));
      t.Paused = false;
      Assert.That(t.Advance(0.04), Is.EqualTo(0), "paused time did not accumulate");
      Assert.That(t.Advance(0.01), Is.EqualTo(1));
    }

    [Test]
    public void ResetClearsPartialTick()
    {
      var t = new FixedTicker();
      t.Advance(0.049);
      t.Reset();
      Assert.That(t.Advance(0.002), Is.EqualTo(0));
      Assert.That(t.TotalTicks, Is.EqualTo(0));
    }

    [Test]
    public void TickerDrivesClockAtTuningRate()
    {
      // 900 real seconds of 60 fps frames = exactly one game day.
      var t = new FixedTicker();
      var c = GameClock.StartAt(1, 6 * 60);
      for (int i = 0; i < 900 * 60; i++) c.Advance(t.Advance(1.0 / 60.0));
      Assert.That(c.Day, Is.EqualTo(2));
      Assert.That(c.MinuteOfDay, Is.EqualTo(6 * 60));
    }
  }

  public class EventQueueTests
  {
    [Test]
    public void DrainReturnsEventsInOrderAndEmpties()
    {
      var q = new EventQueue();
      q.Push(SimEvent.Note(0, "note.a"));
      q.Push(SimEvent.TextMsg(0, "name.dex", "dex.open.01"));
      q.Push(SimEvent.StarsChanged(0, 2));
      var into = new List<SimEvent>();
      Assert.That(q.Drain(into), Is.EqualTo(3));
      Assert.That(q.Count, Is.EqualTo(0));
      Assert.That(into[0].Kind, Is.EqualTo(SimEventKind.Note));
      Assert.That(into[1].From, Is.EqualTo("name.dex"));
      Assert.That(into[2].Value, Is.EqualTo(2));
      Assert.That(q.Drain(into), Is.EqualTo(0));
      Assert.That(into.Count, Is.EqualTo(3), "drain appends, caller clears");
    }

    [Test]
    public void FullQueueDropsAndCounts()
    {
      var q = new EventQueue(2);
      q.Push(SimEvent.Sound("cue.a", V2.Zero));
      q.Push(SimEvent.Sound("cue.b", V2.Zero));
      q.Push(SimEvent.Sound("cue.c", V2.Zero));
      Assert.That(q.Count, Is.EqualTo(2));
      Assert.That(q.Dropped, Is.EqualTo(1));
      Assert.That(q[1].Cue, Is.EqualTo("cue.b"));
      Assert.That(q.Drain(null), Is.EqualTo(2));
    }
  }

  public class VectorTests
  {
    [Test]
    public void V2Basics()
    {
      var a = new V2(3, 4);
      Assert.That(a.Length, Is.EqualTo(5f));
      Assert.That(V2.Zero.Normalized, Is.EqualTo(V2.Zero), "zero normalises to zero, not NaN");
      Assert.That(V2.Distance(a, V2.Zero), Is.EqualTo(5f));
      Assert.That(V2.MoveTowards(V2.Zero, a, 10f), Is.EqualTo(a));
      Assert.That(V2.MoveTowards(V2.Zero, a, 2.5f).Length, Is.EqualTo(2.5f).Within(1e-5f));
      Assert.That(new V3(1, 2, 3).XZ, Is.EqualTo(new V2(1, 3)));
      Assert.That(V3.Cross(new V3(1, 0, 0), new V3(0, 1, 0)), Is.EqualTo(new V3(0, 0, 1)));
    }
  }
}
