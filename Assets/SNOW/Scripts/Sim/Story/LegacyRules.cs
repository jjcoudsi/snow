// Snow.Sim story (W2-08): the numbers today's 7-day debt run uses (SnowConfig defaults and the literals
// in SnowGame.cs / SnowGame.Play.cs). Only LegacyRun and its helpers read this; Wave 3 M1-03 deletes the
// legacy run, M1-13 replaces the day window with the 24 h clock.
namespace Snow.Sim.Story
{
  public sealed class LegacyRules
  {
    /// <summary>SnowConfig.days: the run ends after this day's payment.</summary>
    public int Days = 7;
    /// <summary>Day window: 08:00 to 22:00 (today's float hour 8..22).</summary>
    public int StartMinute = 8 * 60, EndMinute = 22 * 60;
    /// <summary>SnowConfig.daySeconds: real seconds for one day window.</summary>
    public double DaySeconds = 180;

    /// <summary>Debt due at EndMinute on day 2, 4, 6, 7 (SnowConfig.debtDay2/4/6/7). Index = day.</summary>
    public long[] DebtByDay = { 0, 0, 500, 0, 1500, 0, 2500, 3500 };

    /// <summary>SnowConfig.strikes: busted on this strike.</summary>
    public int Strikes = 3;
    /// <summary>SnowConfig.dealerRep: Tess points you at Dex when rep reaches this.</summary>
    public int DealerRep = 3;
    public long DealerPrice = 350;
    public long BrickPrice = 180;
    /// <summary>The launder job shows while dirty cash is above this.</summary>
    public long LaunderJobOver = 250;
    /// <summary>Tess's garage hint arrives on the morning of this day.</summary>
    public int GarageHintDay = 3;

    /// <summary>Blackout: the clock jumps this far, but never past BlackoutLatestMinute (and never back).</summary>
    public int BlackoutSkipMinutes = 120;
    public int BlackoutLatestMinute = 21 * 60 + 30;

    /// <summary>Texts kept on the phone (newest first).</summary>
    public int InboxKeep = 20;

    // Spot ids the jobs point at (Runtime resolves positions).
    public string SupplierSpot = "marco", DealerSpot = "dex";

    public static LegacyRules Legacy() => new LegacyRules();

    /// <summary>Game seconds per real second in the window, as a 24 h <see cref="GameClock"/> day length:
    /// 180 s for 14 h → 308.57 s per 24 h.</summary>
    public double ClockRealSecondsPerDay =>
      DaySeconds * GameClock.MinutesPerDay / System.Math.Max(1, EndMinute - StartMinute);

    /// <summary>Day 1 at StartMinute, running at the legacy rate.</summary>
    public GameClock NewClock(int tickHz = FixedTicker.DefaultHz) =>
      GameClock.StartAt(1, StartMinute, ClockRealSecondsPerDay, tickHz);

    public long DebtOn(int day) => day >= 0 && day < DebtByDay.Length && day <= Days ? DebtByDay[day] : 0;

    public long DebtTotal()
    {
      long t = 0;
      for (int d = 1; d <= Days; d++) t += DebtOn(d);
      return t;
    }

    /// <summary>First day ≥ <paramref name="from"/> with a payment due.</summary>
    public bool NextDebt(int from, out int day, out long amount)
    {
      for (day = System.Math.Max(1, from); day <= Days; day++)
      {
        amount = DebtOn(day);
        if (amount > 0) return true;
      }
      amount = 0;
      return false;
    }
  }
}
