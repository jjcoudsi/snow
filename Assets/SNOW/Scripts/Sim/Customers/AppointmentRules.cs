// Snow.Sim customers, M2a appointments (docs/studio/wave8/M2A_APPOINTMENTS.md §3.3-3.7, §4, §8): every
// tuning.appointments value plus the feature flag, and the pure formulas over them. Holds no state. All
// fractions round half away from zero (Trust.cs convention); money is long.
// First slice: rules and schedules/rotation only. The save-backed hooks (streak, break, forgiveness day,
// referrals, Bond, decline/cover actions) call these functions in the next slice.
using System;

namespace Snow.Sim
{
  /// <summary>
  /// M2a §7.3 saved appointments counters (CustomersState.Appointments). Defaults are the "never happened"
  /// values, so a v1 save loads with Started false and the first flag-on Tick starts M2 at that second.
  /// The day counters belong to BondDay (game day, Regulars.RollDay): on a new day the previous day's clean-day
  /// Bond gain is applied, then Bond loss, deliveries, no-shows and covers reset. CoverDay mirrors BondDay.
  /// </summary>
  [Serializable]
  public sealed class AppointmentsState
  {
    public bool Started;
    /// <summary>Game second of the first flag-on Tick (the referral fallback clock, §3.5).</summary>
    public long StartedAtSec;
    public int CoverDay, CoversToday;
    public int BondDay, BondLossToday;
    public int DeliveriesToday, NoShowsToday;
  }

  /// <summary>
  /// M2a §7.1: where Bond writes and reads go (implemented by <see cref="Snow.Sim.Story.Dex"/>). Transient,
  /// set on <see cref="Regulars.BondSink"/> by the owner; null means no Bond writes and no "Dex covers".
  /// </summary>
  public interface IBondSink
  {
    /// <summary>Dex's hidden Bond, 0-100.</summary>
    int Bond { get; }
    /// <summary>Bond += delta through Dex's own clamp.</summary>
    void AddBond(int delta);
    /// <summary>False while Dex is in his "no bags until paid" state (late on the tab); covers need true.</summary>
    bool SellingBags { get; }
  }

  public sealed class AppointmentRules
  {
    /// <summary>tuning.features.m2. False: RegularsRules.Appointments is null and M1 runs unchanged.</summary>
    public bool Enabled;
    public int MaxOpenTotal = 5;
    public int LateGain;
    public double LatePayMul = 0.9;
    /// <summary>customers.trust.missedLoss (the streak-1 no-show loss, −15).</summary>
    public int MissedLoss = -15;
    public double NoShowStreakStep = 0.5, NoShowMaxMul = 2.0;
    public int BreakAfterNoShows = 2, BreakGameDays = 1;
    public int DeclineNoticeGameMin = 60, DeclineLoss = -2, LateDeclineLoss = -6;
    public string ReferralTier = "trusted";
    public int ReferralStartTrust = 30, ReferralFallbackGameDays = 5;
    public int VouchLoss = -3, VouchUntilTrust = 40;
    public int BondDexRegularNoShow = -2, BondDailyLossCap = -6, BondCleanDayGain = 1, BondCleanDayMinDeliveries = 3;
    public bool DexCoverEnabled = true;
    public int DexCoverMinBond = 40, DexCoverPerGameDay = 1, DexCoverBondCost = -3;
    public double DexCoverPayShare = 0.25;
    public int LoyalForgiveEveryGameDays = 3;
    /// <summary>The loyal tier's tipMul (customers.json tiers), paid on time on top of the tier rate.</summary>
    public double LoyalTipMul = 1.15;
    public double CapacityPeakBlockGameHours = 3, CapacityTargetMin = 1.2, CapacityTargetMax = 1.8;

    /// <summary>Spec §8 provisional numbers, flag off.</summary>
    public static AppointmentRules Default() => new AppointmentRules();

    /// <summary>Reads tuning.features.m2 and, only when it is on, tuning.appointments.</summary>
    public static AppointmentRules FromDefs(GameDefs defs)
    {
      var r = Default();
      if (defs == null || !defs.Data.HasFile("tuning")) return r;
      Tuning t = defs.Data;
      r.Enabled = t.Bool("tuning.features.m2", false);
      if (!r.Enabled) return r;
      const string A = "tuning.appointments.";
      r.MaxOpenTotal = Math.Max(1, t.Int(A + "maxOpenTotal", r.MaxOpenTotal));
      r.LateGain = t.Int(A + "lateGain", r.LateGain);
      r.LatePayMul = Math.Max(0, t.Double(A + "latePayMul", r.LatePayMul));
      r.MissedLoss = t.Int("customers.trust.missedLoss", r.MissedLoss);
      r.NoShowStreakStep = Math.Max(0, t.Double(A + "noShowStreakStep", r.NoShowStreakStep));
      r.NoShowMaxMul = Math.Max(1, t.Double(A + "noShowMaxMul", r.NoShowMaxMul));
      r.BreakAfterNoShows = Math.Max(1, t.Int(A + "breakAfterNoShows", r.BreakAfterNoShows));
      r.BreakGameDays = Math.Max(0, t.Int(A + "breakGameDays", r.BreakGameDays));
      r.DeclineNoticeGameMin = Math.Max(0, t.Int(A + "declineNoticeGameMin", r.DeclineNoticeGameMin));
      r.DeclineLoss = t.Int(A + "declineLoss", r.DeclineLoss);
      r.LateDeclineLoss = t.Int(A + "lateDeclineLoss", r.LateDeclineLoss);
      r.ReferralTier = t.Get(A + "referralTier").AsString(r.ReferralTier);
      r.ReferralStartTrust = t.Int(A + "referralStartTrust", r.ReferralStartTrust);
      r.ReferralFallbackGameDays = Math.Max(1, t.Int(A + "referralFallbackGameDays", r.ReferralFallbackGameDays));
      r.VouchLoss = t.Int(A + "vouchLoss", r.VouchLoss);
      r.VouchUntilTrust = t.Int(A + "vouchUntilTrust", r.VouchUntilTrust);
      r.BondDexRegularNoShow = t.Int(A + "bond.dexRegularNoShow", r.BondDexRegularNoShow);
      r.BondDailyLossCap = t.Int(A + "bond.dailyLossCap", r.BondDailyLossCap);
      r.BondCleanDayGain = t.Int(A + "bond.cleanDayGain", r.BondCleanDayGain);
      r.BondCleanDayMinDeliveries = Math.Max(0, t.Int(A + "bond.cleanDayMinDeliveries", r.BondCleanDayMinDeliveries));
      r.DexCoverEnabled = t.Bool(A + "dexCover.enabled", r.DexCoverEnabled);
      r.DexCoverMinBond = t.Int(A + "dexCover.minBond", r.DexCoverMinBond);
      r.DexCoverPerGameDay = Math.Max(0, t.Int(A + "dexCover.perGameDay", r.DexCoverPerGameDay));
      r.DexCoverPayShare = Math.Max(0, t.Double(A + "dexCover.payShare", r.DexCoverPayShare));
      r.DexCoverBondCost = t.Int(A + "dexCover.bondCost", r.DexCoverBondCost);
      r.LoyalForgiveEveryGameDays = Math.Max(1, t.Int(A + "loyal.forgiveEveryGameDays", r.LoyalForgiveEveryGameDays));
      r.CapacityPeakBlockGameHours = t.Double(A + "capacityTarget.peakBlockGameHours", r.CapacityPeakBlockGameHours);
      r.CapacityTargetMin = t.Double(A + "capacityTarget.min", r.CapacityTargetMin);
      r.CapacityTargetMax = t.Double(A + "capacityTarget.max", r.CapacityTargetMax);
      JsonNode tiers = t.Get("customers.tiers");
      for (int i = 0; i < tiers.Count; i++)
        if (tiers[i]["id"].AsString() == "loyal") r.LoyalTipMul = Math.Max(1, tiers[i]["tipMul"].AsDouble(r.LoyalTipMul));
      return r;
    }

    static long Round(double v) => (long)Math.Round(v, MidpointRounding.AwayFromZero);

    // ---- §3.3 / §4.3 pay and lateness ----------------------------------------------------------------

    /// <summary>
    /// §4.3 order pay from value V (Σ pack prices at the tier rate). On time (or a forgiven late):
    /// <c>round(V × tipMul)</c> for Loyal, else V. Late: <c>round(V × latePayMul)</c>, no tip.
    /// </summary>
    public long Pay(long value, bool late, bool loyal, bool forgiven = false)
    {
      if (late && !forgiven) return Round(value * LatePayMul);
      return loyal ? Round(value * LoyalTipMul) : value;
    }

    /// <summary>§3.6: a Loyal regular forgives one late per forgiveEveryGameDays (lastForgiveDay 0 = never).</summary>
    public bool CanForgive(bool loyal, int today, int lastForgiveDay) =>
      loyal && (lastForgiveDay <= 0 || today - lastForgiveDay >= LoyalForgiveEveryGameDays);

    /// <summary>§3.3: trust delta for a delivery. Late and not forgiven: lateGain (0); otherwise the M1 on-time gain.</summary>
    public int DeliveryTrustGain(bool late, bool forgiven, int onTimeGain) => late && !forgiven ? LateGain : onTimeGain;

    // ---- §3.4 / §4.4 no-shows, breaks, declines ------------------------------------------------------

    /// <summary>§4.4: <c>round(missedLoss × min(noShowMaxMul, 1 + step × (s − 1)))</c>, s = streak including
    /// this miss (s &lt; 1 is read as 1). Defaults: −15, −23, −30, −30 …</summary>
    public int NoShowLoss(int streak)
    {
      int s = Math.Max(1, streak);
      double mul = Math.Min(NoShowMaxMul, 1 + NoShowStreakStep * (s - 1));
      return (int)Round(MissedLoss * mul);
    }

    /// <summary>§3.4: a no-show streak at or past breakAfterNoShows starts a break.</summary>
    public bool StartsBreak(int streak) => streak >= BreakAfterNoShows;

    /// <summary>§3.4: game second the break ends.</summary>
    public long BreakUntil(long now) => now + (long)BreakGameDays * GameClock.SecondsPerDay;

    /// <summary>
    /// §4.5 decline delta. Notice runs to OpenAt for evening-before orders, to DueAt otherwise:
    /// notice ≥ declineNoticeGameMin → declineLoss (−2), else lateDeclineLoss (−6).
    /// </summary>
    public int DeclineDelta(long openAt, long dueAt, bool eveningBefore, long now)
    {
      long notice = (eveningBefore ? openAt : dueAt) - now;
      return notice >= (long)DeclineNoticeGameMin * GameClock.SecondsPerMinute ? DeclineLoss : LateDeclineLoss;
    }

    // ---- §3.5 / §4.6 referrals and vouch -------------------------------------------------------------

    /// <summary>§4.6: the referrer's delta when the referred regular (trust <paramref name="referredTrust"/>) no-shows.</summary>
    public int VouchDelta(int referredTrust) => referredTrust < VouchUntilTrust ? VouchLoss : 0;

    /// <summary>§3.5: the fallback (Dex introduces) is due once referralFallbackGameDays passed since M2 started.</summary>
    public bool FallbackDue(long startedAtSec, long now) =>
      now - startedAtSec >= (long)ReferralFallbackGameDays * GameClock.SecondsPerDay;

    // ---- §3.7 / §4.7-4.8 Bond and Dex covers ---------------------------------------------------------

    /// <summary>§4.7: Bond delta for one Dex-introduced no-show, given the loss already taken today (≤ 0),
    /// so today's total never goes below dailyLossCap. Never positive.</summary>
    public int BondNoShowDelta(int bondLossToday)
    {
      int room = BondDailyLossCap - Math.Min(0, bondLossToday); // ≤ 0 while under the cap
      return Math.Min(0, Math.Max(room, BondDexRegularNoShow));
    }

    /// <summary>§4.7: the 06:00 clean-day gain for the previous day.</summary>
    public int CleanDayBond(int deliveries, int noShows) =>
      deliveries >= BondCleanDayMinDeliveries && noShows == 0 ? BondCleanDayGain : 0;

    /// <summary>§3.7: Dex can cover now.</summary>
    public bool CanCover(int bond, int coversToday, bool dexNoBagsUntilPaid) =>
      DexCoverEnabled && bond >= DexCoverMinBond && coversToday < DexCoverPerGameDay && !dexNoBagsUntilPaid;

    /// <summary>§4.8: <c>round(payShare × V)</c>.</summary>
    public long DexCoverPay(long value) => Round(value * DexCoverPayShare);

    // ---- §3.2 spawn fairness -------------------------------------------------------------------------

    /// <summary>§3.2: regulars are iterated from index <c>day mod n</c>, wrapping, so a cap never starves the last ones.</summary>
    public static int RotationStart(int day, int n)
    {
      if (n <= 0) return 0;
      int m = day % n;
      return m < 0 ? m + n : m;
    }
  }
}
