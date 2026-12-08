using NUnit.Framework;

namespace Snow.Sim.Tests.Core
{
  public class GameClockTests
  {
    [Test]
    public void StartsAtDayOneMidnight()
    {
      var c = new GameClock();
      Assert.That(c.Day, Is.EqualTo(1));
      Assert.That(c.Hour, Is.EqualTo(0));
      Assert.That(c.TotalSeconds, Is.EqualTo(0));
      Assert.That(c.ToString(), Is.EqualTo("Day 1 00:00"));
    }

    [Test]
    public void StartAtSetsDayAndTime()
    {
      var c = GameClock.StartAt(2, 21 * 60 + 40);
      Assert.That(c.Day, Is.EqualTo(2));
      Assert.That(c.Hour, Is.EqualTo(21));
      Assert.That(c.Minute, Is.EqualTo(40));
      Assert.That(c.MinuteOfDay, Is.EqualTo(1300));
      Assert.That(c.TotalMinutes, Is.EqualTo(1440 + 1300));
      Assert.That(c.ToString(), Is.EqualTo("Day 2 21:40"));
    }

    [Test]
    public void FullRealDayOfTicksIsExactlyOneGameDay()
    {
      // 900 real seconds at 20 Hz = 18000 ticks; 86400 / 18000 = 4.8 s per tick (not whole).
      var c = GameClock.StartAt(1, 8 * 60);
      Assert.That(c.TicksPerDay, Is.EqualTo(18000));
      for (int i = 0; i < 18000; i++) c.Tick();
      Assert.That(c.Day, Is.EqualTo(2));
      Assert.That(c.MinuteOfDay, Is.EqualTo(8 * 60));
      Assert.That(c.Second, Is.EqualTo(0));
      Assert.That(c.SubTickRemainder, Is.EqualTo(0));
    }

    [Test]
    public void AdvanceInBulkEqualsSingleTicks()
    {
      var a = new GameClock(900);
      var b = new GameClock(900);
      for (int i = 0; i < 12345; i++) a.Tick();
      b.Advance(12345);
      Assert.That(b.TotalSeconds, Is.EqualTo(a.TotalSeconds));
      Assert.That(b.SubTickRemainder, Is.EqualTo(a.SubTickRemainder));
      // 12345 * 4.8 = 59256 exactly
      Assert.That(a.TotalSeconds, Is.EqualTo(59256));
    }

    [Test]
    public void RealSecondsMapToGameMinutes()
    {
      var c = new GameClock(900);
      Assert.That(c.GameSecondsPerRealSecond, Is.EqualTo(96.0));
      c.Advance(20 * 75); // 75 real seconds = 2 game hours
      Assert.That(c.Hour, Is.EqualTo(2));
      Assert.That(c.Minute, Is.EqualTo(0));
    }

    [Test]
    public void SkipIsForwardOnly()
    {
      var c = GameClock.StartAt(1, 10 * 60);
      long before = c.TotalSeconds;
      Assert.That(c.Skip(-1), Is.False);
      Assert.That(c.SkipMinutes(-30), Is.False);
      Assert.That(c.SkipToAbsolute(before - 1), Is.False);
      Assert.That(c.TotalSeconds, Is.EqualTo(before));
      c.Advance(-50);
      Assert.That(c.TotalSeconds, Is.EqualTo(before));
      Assert.That(c.SkipMinutes(90), Is.True);
      Assert.That(c.MinuteOfDay, Is.EqualTo(11 * 60 + 30));
      Assert.That(c.Skip(0), Is.True);
    }

    [Test]
    public void SkipToWrapsToTheNextDay()
    {
      var c = GameClock.StartAt(3, 22 * 60);   // sleep at 22:00
      long skipped = c.SkipTo(8 * 60);         // wake 08:00
      Assert.That(skipped, Is.EqualTo(10 * 3600));
      Assert.That(c.Day, Is.EqualTo(4));
      Assert.That(c.Hour, Is.EqualTo(8));
      Assert.That(c.SkipTo(8 * 60), Is.EqualTo(0), "already there");
      Assert.That(c.SecondsUntil(7 * 60), Is.EqualTo(23 * 3600));
    }

    [Test]
    public void HugeSkipClampsInsteadOfOverflowing()
    {
      var c = new GameClock();
      Assert.That(c.Skip(long.MaxValue), Is.True);
      Assert.That(c.TotalSeconds, Is.EqualTo(GameClock.MaxSeconds));
      c.Advance(int.MaxValue);
      Assert.That(c.TotalSeconds, Is.EqualTo(GameClock.MaxSeconds));
    }

    [Test]
    public void WindowsWrapMidnight()
    {
      Assert.That(GameClock.IsMinuteBetween(23 * 60, 20 * 60, 4 * 60), Is.True);
      Assert.That(GameClock.IsMinuteBetween(3 * 60, 20 * 60, 4 * 60), Is.True);
      Assert.That(GameClock.IsMinuteBetween(4 * 60, 20 * 60, 4 * 60), Is.False, "end exclusive");
      Assert.That(GameClock.IsMinuteBetween(12 * 60, 20 * 60, 4 * 60), Is.False);
      Assert.That(GameClock.IsMinuteBetween(7 * 60, 7 * 60, 23 * 60), Is.True, "start inclusive");
      Assert.That(GameClock.IsMinuteBetween(5, 100, 100), Is.False, "empty window");
      Assert.That(GameClock.StartAt(1, 1 * 60).IsBetween(0, 6 * 60), Is.True);
    }

    [Test]
    public void ParsesAndFormatsHhMm()
    {
      Assert.That(GameClock.TryParseHhMm("08:00", out int m), Is.True); Assert.That(m, Is.EqualTo(480));
      Assert.That(GameClock.TryParseHhMm("8:05", out m), Is.True); Assert.That(m, Is.EqualTo(485));
      Assert.That(GameClock.TryParseHhMm("23:59", out m), Is.True); Assert.That(m, Is.EqualTo(1439));
      foreach (string bad in new[] { null, "", "24:00", "12:60", "1200", "12:5", "-1:00", "ab:cd", " 8:00", "08:00:00" })
        Assert.That(GameClock.TryParseHhMm(bad, out _), Is.False, bad ?? "null");
      Assert.That(GameClock.FormatHhMm(485), Is.EqualTo("08:05"));
      Assert.That(GameClock.FormatHhMm(-60), Is.EqualTo("23:00"));
      Assert.That(GameClock.FormatHhMm(1440 + 61), Is.EqualTo("01:01"));
    }

    [Test]
    public void SaveRestoreKeepsSubTickContinuity()
    {
      var a = GameClock.StartAt(1, 8 * 60);
      a.Advance(7);
      var b = GameClock.FromSave(a.TotalSeconds, a.SubTickRemainder);
      a.Advance(1003);
      b.Advance(1003);
      Assert.That(b.TotalSeconds, Is.EqualTo(a.TotalSeconds));
      Assert.That(b.SubTickRemainder, Is.EqualTo(a.SubTickRemainder));
    }

    [Test]
    public void JsonTextRoundTripContinuesExactly()
    {
      var a = GameClock.StartAt(2, 21 * 60 + 13);
      a.Advance(7); // leaves a non-zero sub-tick remainder
      Assert.That(a.SubTickRemainder, Is.Not.EqualTo(0));
      string text = a.ToJson().ToJson();
      Assert.That(text, Is.EqualTo("{\"totalSeconds\":" + a.TotalSeconds + ",\"subTick\":" + a.SubTickRemainder + ",\"ticksPerDay\":18000}"));

      Assert.That(JsonReader.TryParse(text, out JsonNode node, out string err), Is.True, err);
      Assert.That(GameClock.TryFromJson(node, 900, 20, out GameClock b, out err), Is.True, err);
      Assert.That(b.ToJson().ToJson(), Is.EqualTo(text), "save -> load -> save is byte-identical");

      a.Advance(1003);
      b.Advance(1003);
      Assert.That(b.TotalSeconds, Is.EqualTo(a.TotalSeconds));
      Assert.That(b.SubTickRemainder, Is.EqualTo(a.SubTickRemainder));
    }

    [Test]
    public void RetunedDayLengthRescalesTheRemainder()
    {
      var a = new GameClock(900);
      a.Advance(1); // 4.8 s: remainder 14400 of 18000 (= 0.8 s)
      Assert.That(a.SubTickRemainder, Is.EqualTo(14400));
      JsonNode saved = JsonReader.ParseOrNull(a.ToJson().ToJson());

      Assert.That(GameClock.TryFromJson(saved, 1800, 20, out GameClock b, out string err), Is.True, err);
      Assert.That(b.TicksPerDay, Is.EqualTo(36000));
      Assert.That(b.TotalSeconds, Is.EqualTo(a.TotalSeconds));
      Assert.That(b.SubTickRemainder, Is.EqualTo(28800), "still 0.8 s, now in 1/36000 units");

      Assert.That(GameClock.TryFromJson(saved, 60, 20, out GameClock c, out err), Is.True, err);
      Assert.That(c.SubTickRemainder, Is.LessThan(c.TicksPerDay));
      Assert.That(c.SubTickRemainder, Is.EqualTo(960), "14400 * 1200 / 18000");
    }

    [TestCase("[]")]
    [TestCase("{}")]
    [TestCase("{\"totalSeconds\":-1,\"subTick\":0,\"ticksPerDay\":18000}")]
    [TestCase("{\"totalSeconds\":1.5,\"subTick\":0,\"ticksPerDay\":18000}")]
    [TestCase("{\"totalSeconds\":10,\"subTick\":-2,\"ticksPerDay\":18000}")]
    [TestCase("{\"totalSeconds\":10,\"subTick\":18000,\"ticksPerDay\":18000}")]
    [TestCase("{\"totalSeconds\":10,\"subTick\":0,\"ticksPerDay\":0}")]
    [TestCase("{\"totalSeconds\":10,\"subTick\":0,\"ticksPerDay\":\"x\"}")]
    public void TryFromJsonRejectsBadData(string text)
    {
      JsonNode n = JsonReader.ParseOrNull(text);
      bool ok = true;
      string err = null;
      Assert.DoesNotThrow(() => ok = GameClock.TryFromJson(n, 900, 20, out _, out err));
      Assert.That(ok, Is.False);
      Assert.That(err, Does.StartWith("clock:"));
      Assert.That(GameClock.TryFromJson(null, 900, 20, out _, out _), Is.False);
    }

    [Test]
    public void FromSaveClampsBadValues()
    {
      var c = GameClock.FromSave(-500, -3);
      Assert.That(c.TotalSeconds, Is.EqualTo(0));
      Assert.That(c.SubTickRemainder, Is.EqualTo(0));
      var d = GameClock.FromSave(100, 999999999);
      Assert.That(d.SubTickRemainder, Is.EqualTo(0));
      var e = new GameClock(double.NaN, 0);
      Assert.That(e.RealSecondsPerDay, Is.EqualTo(900));
      Assert.That(e.TickHz, Is.EqualTo(20));
    }
  }
}
