// M2a appointments first slice (docs/studio/wave8/M2A_APPOINTMENTS.md §3.2-3.7, §4, §7.4 tests 2-5, 9): the
// AppointmentRules formulas, ScheduleEntry parsing, rotation fairness and a flag-on smoke run. Flag-on data is a
// fixture (the real tuning.json with features.m2 flipped, customers.json with fixture regulars), so the pending
// M2 roster in customers.json is never read by these tests.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;
using Snow.Sim.Tests.Customers;

namespace Snow.Sim.Tests.M2
{
  /// <summary>Flag-on defs: real data, features.m2 true, fixture regulars injected into customers.regulars.</summary>
  static class M2Fixture
  {
    public const string Product = Reg.SC;

    /// <summary>A milestone-2 fixture regular: one every-day 10:00-12:00 window at its own place, 1 pack.</summary>
    public static string Regular(string id, string scheduleJson = null, string unlockJson = null)
    {
      var sb = new StringBuilder();
      sb.Append("{\"id\":\"").Append(id).Append("\",\"milestone\":2,\"enabled\":true,\"favoriteProduct\":\"").Append(Product)
        .Append("\",\"minMix\":1,\"packsMin\":1,\"packsMax\":1,\"windows\":[{\"from\":\"10:00\",\"to\":\"12:00\"}],")
        .Append("\"orderTextAt\":\"window_start\",\"places\":[\"fx_place_").Append(id).Append("\"],\"snitchy\":0,")
        .Append("\"unlock\":").Append(unlockJson ?? "{\"rule\":\"street_conversion\",\"zone\":\"boardwalk\"}");
      if (scheduleJson != null) sb.Append(",\"schedule\":").Append(scheduleJson);
      return sb.Append('}').ToString();
    }

    /// <summary>
    /// Defs with features.m2 = <paramref name="m2"/> and <paramref name="regulars"/> prepended to customers.regulars.
    /// <paramref name="dropM1"/> disables the three M1 regulars so the roster is exactly the fixture.
    /// </summary>
    public static GameDefs Defs(bool m2, IEnumerable<string> regulars, bool dropM1 = false)
    {
      string extra = string.Join(",", regulars);
      return DefsLoader.Load(name =>
      {
        string text = Snow.Sim.Tests.Core.TuningTests.ReadData(name);
        if (text == null) return null;
        if (name == "tuning")
        {
          Assert.That(text.Contains("\"m2\": false"), "tuning.json must carry features.m2");
          if (m2) text = text.Replace("\"m2\": false", "\"m2\": true");
        }
        else if (name == "customers")
        {
          const string key = "\"regulars\": [";
          int at = text.IndexOf(key, StringComparison.Ordinal);
          Assert.That(at, Is.GreaterThanOrEqualTo(0), "customers.json regulars");
          string head = text.Substring(0, at + key.Length), tail = text.Substring(at + key.Length);
          if (dropM1) tail = tail.Replace("\"milestone\": 1,\n      \"enabled\": true,", "\"milestone\": 1,\n      \"enabled\": false,");
          text = head + (extra.Length > 0 ? extra + "," : "") + tail;
        }
        return text;
      });
    }

    public static string[] Ids(int n) => Enumerable.Range(0, n).Select(i => "fx_" + i).ToArray();
  }

  public class AppointmentRulesTests
  {
    static AppointmentRules R() => AppointmentRules.FromDefs(M2Fixture.Defs(true, Array.Empty<string>()));

    [Test]
    public void FlagOff_RealData_RulesDisabled_RegularsRulesHaveNoAppointments()
    {
      GameDefs defs = Reg.Defs();
      Assert.That(AppointmentRules.FromDefs(defs).Enabled, Is.False);
      Assert.That(RegularsRules.FromDefs(defs).Appointments, Is.Null);
    }

    [Test]
    public void FlagOn_ReadsTuningAppointments()
    {
      AppointmentRules r = R();
      Assert.That(r.Enabled, Is.True);
      Assert.That(r.MaxOpenTotal, Is.EqualTo(5));
      Assert.That(r.LatePayMul, Is.EqualTo(0.9));
      Assert.That(r.MissedLoss, Is.EqualTo(-15));
      Assert.That(r.DeclineLoss, Is.EqualTo(-2));
      Assert.That(r.LateDeclineLoss, Is.EqualTo(-6));
      Assert.That(r.BondDailyLossCap, Is.EqualTo(-6));
      Assert.That(r.DexCoverPayShare, Is.EqualTo(0.25));
      Assert.That(r.LoyalTipMul, Is.EqualTo(1.15), "loyal tier tipMul from customers.json");
    }

    [Test]
    public void Pay_OnTime_Late_LoyalTip_Forgiven()
    {
      AppointmentRules r = R();
      Assert.That(r.Pay(100, late: false, loyal: false), Is.EqualTo(100));
      Assert.That(r.Pay(100, late: true, loyal: false), Is.EqualTo(90));
      Assert.That(r.Pay(100, late: true, loyal: true), Is.EqualTo(90), "late pays no tip");
      Assert.That(r.Pay(100, late: false, loyal: true), Is.EqualTo(115));
      Assert.That(r.Pay(100, late: true, loyal: true, forgiven: true), Is.EqualTo(115), "a forgiven late is on time");
      Assert.That(r.Pay(25, late: true, loyal: false), Is.EqualTo(23), "22.5 rounds half away from zero");
    }

    [Test]
    public void Late_TrustGainIsLateGain_UnlessForgiven()
    {
      AppointmentRules r = R();
      Assert.That(r.DeliveryTrustGain(late: false, forgiven: false, onTimeGain: 5), Is.EqualTo(5));
      Assert.That(r.DeliveryTrustGain(late: true, forgiven: false, onTimeGain: 5), Is.EqualTo(0));
      Assert.That(r.DeliveryTrustGain(late: true, forgiven: true, onTimeGain: 5), Is.EqualTo(5));
    }

    [Test]
    public void Loyal_ForgivesOneLatePerWindow()
    {
      AppointmentRules r = R();
      Assert.That(r.CanForgive(loyal: false, today: 5, lastForgiveDay: 0), Is.False);
      Assert.That(r.CanForgive(true, 5, 0), Is.True, "never forgiven");
      Assert.That(r.CanForgive(true, 5, 4), Is.False);
      Assert.That(r.CanForgive(true, 6, 4), Is.False);
      Assert.That(r.CanForgive(true, 7, 4), Is.True, "3 game days later");
    }

    [Test]
    public void NoShowLoss_Streak_15_23_30_Capped()
    {
      AppointmentRules r = R();
      Assert.That(r.NoShowLoss(0), Is.EqualTo(-15), "streak below 1 reads as 1");
      Assert.That(r.NoShowLoss(1), Is.EqualTo(-15));
      Assert.That(r.NoShowLoss(2), Is.EqualTo(-23), "-22.5 rounds away from zero");
      Assert.That(r.NoShowLoss(3), Is.EqualTo(-30));
      Assert.That(r.NoShowLoss(9), Is.EqualTo(-30));
    }

    [Test]
    public void NoShowStreak_StartsBreak_ForBreakGameDays()
    {
      AppointmentRules r = R();
      Assert.That(r.StartsBreak(1), Is.False);
      Assert.That(r.StartsBreak(2), Is.True);
      Assert.That(r.StartsBreak(3), Is.True);
      long now = GameClock.AbsoluteSeconds(3, 14 * 60);
      Assert.That(r.BreakUntil(now), Is.EqualTo(now + GameClock.SecondsPerDay));
    }

    [Test]
    public void Decline_ByNotice_EarlyMinus2_LateMinus6()
    {
      AppointmentRules r = R();
      long open = GameClock.AbsoluteSeconds(2, 10 * 60), due = GameClock.AbsoluteSeconds(2, 12 * 60);
      long min = GameClock.SecondsPerMinute;
      // same-day order: notice runs to DueAt
      Assert.That(r.DeclineDelta(open, due, eveningBefore: false, now: due - 60 * min), Is.EqualTo(-2), "exactly 60 min");
      Assert.That(r.DeclineDelta(open, due, false, due - 59 * min), Is.EqualTo(-6));
      // evening-before order: notice runs to OpenAt
      Assert.That(r.DeclineDelta(open, due, true, open - 60 * min), Is.EqualTo(-2));
      Assert.That(r.DeclineDelta(open, due, true, open - 30 * min), Is.EqualTo(-6), "only 30 min before open");
    }

    [Test]
    public void Vouch_Referral_Bond_Cover_Formulas()
    {
      AppointmentRules r = R();
      Assert.That(r.VouchDelta(39), Is.EqualTo(-3));
      Assert.That(r.VouchDelta(40), Is.EqualTo(0));
      long start = GameClock.AbsoluteSeconds(1, 6 * 60);
      Assert.That(r.FallbackDue(start, start + 5L * GameClock.SecondsPerDay - 1), Is.False);
      Assert.That(r.FallbackDue(start, start + 5L * GameClock.SecondsPerDay), Is.True);
      Assert.That(r.BondNoShowDelta(0), Is.EqualTo(-2));
      Assert.That(r.BondNoShowDelta(-4), Is.EqualTo(-2));
      Assert.That(r.BondNoShowDelta(-5), Is.EqualTo(-1), "capped at -6 per day");
      Assert.That(r.BondNoShowDelta(-6), Is.EqualTo(0));
      Assert.That(r.CleanDayBond(3, 0), Is.EqualTo(1));
      Assert.That(r.CleanDayBond(2, 0), Is.EqualTo(0));
      Assert.That(r.CleanDayBond(5, 1), Is.EqualTo(0));
      Assert.That(r.CanCover(40, 0, false), Is.True);
      Assert.That(r.CanCover(39, 0, false), Is.False);
      Assert.That(r.CanCover(40, 1, false), Is.False, "once per game day");
      Assert.That(r.CanCover(40, 0, true), Is.False);
      Assert.That(r.DexCoverPay(100), Is.EqualTo(25));
    }

    [Test]
    public void RotationStart_DayModN_NeverNegative()
    {
      Assert.That(AppointmentRules.RotationStart(1, 8), Is.EqualTo(1));
      Assert.That(AppointmentRules.RotationStart(8, 8), Is.EqualTo(0));
      Assert.That(AppointmentRules.RotationStart(-3, 8), Is.EqualTo(5));
      Assert.That(AppointmentRules.RotationStart(4, 0), Is.EqualTo(0));
    }
  }

  public class ScheduleEntryTests
  {
    static RegularDef Def()
    {
      var d = new RegularDef { Id = "fx", ProductId = M2Fixture.Product, PacksMin = 1, PacksMax = 2, MinMix = 1 };
      d.Places.Add("fx_place");
      return d;
    }

    static ScheduleEntry Read(string json) => ScheduleEntry.Read(JsonReader.ParseOrNull(json), Def());

    [Test]
    public void ScheduledOn_EveryTwoDaysOffset_MatchesFormula()
    {
      ScheduleEntry e0 = Read("{\"from\":\"10:00\",\"to\":\"12:00\",\"everyDays\":2,\"dayOffset\":0}");
      ScheduleEntry e1 = Read("{\"from\":\"10:00\",\"to\":\"12:00\",\"everyDays\":2,\"dayOffset\":1}");
      ScheduleEntry clamped = Read("{\"from\":\"10:00\",\"to\":\"12:00\",\"everyDays\":2,\"dayOffset\":7}");
      int[] days = { 1, 2, 3, 4, 5, 6 };
      Assert.That(days.Where(e0.ScheduledOn), Is.EqualTo(new[] { 1, 3, 5 }));
      Assert.That(days.Where(e1.ScheduledOn), Is.EqualTo(new[] { 2, 4, 6 }));
      Assert.That(clamped.DayOffset, Is.EqualTo(1), "out-of-range offset clamped into [0, everyDays)");
      Assert.That(days.Where(clamped.ScheduledOn), Is.EqualTo(new[] { 2, 4, 6 }));
    }

    [Test]
    public void EveryThreeDays_And_Daily()
    {
      ScheduleEntry e = Read("{\"from\":\"10:00\",\"to\":\"12:00\",\"everyDays\":3,\"dayOffset\":2}");
      Assert.That(Enumerable.Range(1, 9).Where(e.ScheduledOn), Is.EqualTo(new[] { 3, 6, 9 }));
      ScheduleEntry daily = Read("{\"from\":\"10:00\",\"to\":\"12:00\"}");
      Assert.That(daily.EveryDays, Is.EqualTo(1));
      Assert.That(Enumerable.Range(1, 5).All(daily.ScheduledOn), Is.True);
      Assert.That(Read("{\"from\":\"10:00\",\"to\":\"12:00\",\"everyDays\":0}").EveryDays, Is.EqualTo(1));
    }

    [Test]
    public void Read_InheritsRegularFields_AndOverrides()
    {
      ScheduleEntry inh = Read("{\"from\":\"09:30\",\"to\":\"11:00\"}");
      Assert.That(inh.From, Is.EqualTo(9 * 60 + 30));
      Assert.That(inh.To, Is.EqualTo(11 * 60));
      Assert.That(inh.ProductId, Is.EqualTo(M2Fixture.Product));
      Assert.That(inh.Places, Is.EqualTo(new[] { "fx_place" }));
      Assert.That((inh.PacksMin, inh.PacksMax), Is.EqualTo((1, 2)));
      Assert.That(inh.OrderEveningBefore, Is.False);

      ScheduleEntry o = Read("{\"from\":\"18:00\",\"to\":\"20:00\",\"product\":\"" + Reg.BP + "\",\"places\":[\"a\",\"b\"]," +
        "\"packsMin\":3,\"packsMax\":2,\"minMix\":2,\"minQuality\":3,\"orderTextAt\":\"evening_before\",\"orderTextTime\":\"21:15\"}");
      Assert.That(o.ProductId, Is.EqualTo(Reg.BP));
      Assert.That(o.Places, Is.EqualTo(new[] { "a", "b" }));
      Assert.That((o.PacksMin, o.PacksMax), Is.EqualTo((3, 3)), "packsMax never below packsMin");
      Assert.That((o.MinMix, o.MinQuality), Is.EqualTo((2, 3)));
      Assert.That(o.OrderEveningBefore, Is.True);
      Assert.That(o.OrderTextMinute, Is.EqualTo(21 * 60 + 15));
    }

    [Test]
    public void Read_InvalidWindow_IsNull()
    {
      Assert.That(Read("{\"from\":\"12:00\",\"to\":\"10:00\"}"), Is.Null, "no midnight crossing");
      Assert.That(Read("{\"from\":\"10:00\",\"to\":\"10:00\"}"), Is.Null);
      Assert.That(Read("{\"to\":\"10:00\"}"), Is.Null);
      Assert.That(Read("{\"from\":\"bad\",\"to\":\"10:00\"}"), Is.Null);
    }
  }

  public class AppointmentSpawnTests
  {
    static Reg.Rig Rig(GameDefs defs, IEnumerable<string> unlock, ulong seed = 3)
    {
      var rig = Reg.Make(seed, RegularsRules.FromDefs(defs));
      foreach (string id in unlock) Assert.That(rig.Regs.Unlock(id, GameClock.AbsoluteSeconds(1, 6 * 60)), Is.True, id);
      rig.Drain();
      return rig;
    }

    /// <summary>Ticks at 10:00 of each day, records the customers with an order, then fills every open order at 10:01.</summary>
    static List<HashSet<string>> RunDays(Reg.Rig rig, int days)
    {
      var perDay = new List<HashSet<string>>();
      for (int day = 1; day <= days; day++)
      {
        rig.Tick(Reg.At(day, 10));
        perDay.Add(new HashSet<string>(rig.Board.Open.Select(o => o.CustomerId)));
        GameClock fill = Reg.At(day, 10, 1);
        foreach (Order o in rig.Board.Open.ToList())
        {
          rig.Give(o.ProductId, o.MinMix, o.Packs);
          rig.Board.Deliver(o.Id, rig.Bag, rig.Wallet, rig.Econ, fill.TotalSeconds, false, rig.Events);
        }
        rig.Drain();
      }
      return perDay;
    }

    [Test]
    public void FlagOn_LoadsMilestone2FixtureRegulars_WithSchedules()
    {
      string[] ids = M2Fixture.Ids(2);
      GameDefs defs = M2Fixture.Defs(true, new[]
      {
        M2Fixture.Regular(ids[0]),
        M2Fixture.Regular(ids[1], "[{\"from\":\"10:00\",\"to\":\"11:00\",\"everyDays\":2},{\"from\":\"15:00\",\"to\":\"16:00\"}]"),
      });
      RegularsRules r = RegularsRules.FromDefs(defs);
      Assert.That(r.Appointments, Is.Not.Null);
      Assert.That(r.Def(Reg.Jo), Is.Not.Null, "M1 regulars stay");
      Assert.That(r.Def(ids[0]).Milestone, Is.EqualTo(2));
      Assert.That(r.Def(ids[0]).Schedule.Count, Is.EqualTo(1), "windows become every-day entries");
      Assert.That(r.Def(ids[1]).Schedule.Count, Is.EqualTo(2));
      Assert.That(r.Def(ids[1]).Schedule[0].EveryDays, Is.EqualTo(2));
      Assert.That(r.Def(Reg.Jo).Schedule.Count, Is.EqualTo(1));

      RegularsRules off = RegularsRules.FromDefs(M2Fixture.Defs(false, new[] { M2Fixture.Regular(ids[0]) }));
      Assert.That(off.Appointments, Is.Null);
      Assert.That(off.Def(ids[0]), Is.Null, "milestone 2 is not loaded with the flag off");
      Assert.That(off.Def(Reg.Jo).Schedule, Is.Empty);
    }

    [Test]
    public void SpawnRotation_CapFive_EightRegulars_NoRegularStarvedOver8Days()
    {
      string[] ids = M2Fixture.Ids(8);
      GameDefs defs = M2Fixture.Defs(true, ids.Select(id => M2Fixture.Regular(id)), dropM1: true);
      var rig = Rig(defs, ids);
      Assert.That(rig.Regs.Rules.Regulars.Select(d => d.Id), Is.EqualTo(ids), "roster is exactly the fixture");
      List<HashSet<string>> perDay = RunDays(rig, 8);
      foreach (var day in perDay) Assert.That(day.Count, Is.EqualTo(5), "cap 5 fills every day");
      foreach (string id in ids)
        Assert.That(perDay.Count(d => d.Contains(id)), Is.GreaterThanOrEqualTo(1), id + " starved over 8 days");
      Assert.That(perDay[0], Is.Not.EquivalentTo(perDay[1]), "the start index rotates with the day");
    }

    [Test]
    public void FlagOn_EveryTwoDays_OrdersOnlyOnScheduledDays()
    {
      string id = "fx_alt";
      GameDefs defs = M2Fixture.Defs(true, new[]
      {
        M2Fixture.Regular(id, "[{\"from\":\"10:00\",\"to\":\"12:00\",\"everyDays\":2,\"dayOffset\":1}]"),
      }, dropM1: true);
      var rig = Rig(defs, new[] { id });
      List<HashSet<string>> perDay = RunDays(rig, 6);
      int[] orderDays = Enumerable.Range(1, 6).Where(d => perDay[d - 1].Contains(id)).ToArray();
      Assert.That(orderDays, Is.EqualTo(new[] { 2, 4, 6 }));
      Assert.That(rig.S(id).Trust, Is.GreaterThan(0), "filled orders earned trust");
    }

    [Test]
    public void ProductUnavailable_NoOrder_NoPenalty()
    {
      string[] ids = M2Fixture.Ids(2);
      GameDefs defs = M2Fixture.Defs(true, ids.Select(id => M2Fixture.Regular(id)), dropM1: true);
      var rig = Rig(defs, ids);
      int trust0 = rig.S(ids[0]).Trust;
      rig.Regs.ProductAvailable = p => p != M2Fixture.Product;
      for (int m = 0; m < 120; m += 5) rig.Tick(Reg.At(1, 10, m));
      for (int m = 0; m < 120; m += 5) rig.Tick(Reg.At(2, 10, m));
      Assert.That(rig.Board.Open, Is.Empty);
      Assert.That(rig.Drain().Count(e => e.Kind == SimEventKind.Text), Is.EqualTo(0), "no order texts");
      Assert.That(rig.S(ids[0]).Trust, Is.EqualTo(trust0));
      Assert.That(rig.S(ids[0]).Left, Is.False);

      rig.Regs.ProductAvailable = null;
      rig.Tick(Reg.At(3, 10));
      Assert.That(rig.Board.Open.Select(o => o.CustomerId), Is.EquivalentTo(ids), "orders resume with the product");
    }

    [Test]
    public void FlagOn_Smoke_TwoDays_M1AndFixtureRegulars()
    {
      string[] ids = M2Fixture.Ids(3);
      GameDefs defs = M2Fixture.Defs(true, ids.Select(id => M2Fixture.Regular(id)));
      var rig = Rig(defs, ids.Concat(new[] { Reg.Jo, Reg.Brenda, Reg.Walt }));
      int delivered = 0;
      for (long t = GameClock.AbsoluteSeconds(1, 8 * 60); t < GameClock.AbsoluteSeconds(3, 8 * 60); t += 5 * GameClock.SecondsPerMinute)
      {
        rig.Tick(GameClock.FromSave(t, 0));
        Assert.That(rig.Board.Open.Count, Is.LessThanOrEqualTo(5), "appointments cap");
        foreach (Order o in rig.Board.Open.ToList())
        {
          if (t < o.OpenAt) continue;
          rig.Give(o.ProductId, o.MinMix, o.Packs);
          rig.Board.Deliver(o.Id, rig.Bag, rig.Wallet, rig.Econ, t, false, rig.Events);
          delivered++;
        }
        rig.Drain();
      }
      Assert.That(delivered, Is.GreaterThanOrEqualTo(6), "every fixture regular ordered on both days");
      foreach (string id in ids) Assert.That(rig.S(id).Trust, Is.GreaterThan(0), id);
    }
  }
}
