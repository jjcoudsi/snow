// M2a appointments slice 2 (docs/studio/wave8/M2A_APPOINTMENTS.md §3.2-3.6, §7.2-7.4): the hooks in Regulars
// behind tuning.features.m2: rotation over active regulars, the delivery outcome (late pay, loyal tip,
// forgiveness, streak reset), no-show streak losses and breaks, referrals with the Dex fallback, and the
// additive save fields. Flag-on data is the M2Fixture (real data, features.m2 flipped, fixture regulars).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.IO;
using NUnit.Framework;
using Snow.Sim.Save;
using Snow.Sim.Tests.Customers;

namespace Snow.Sim.Tests.M2
{
  public class AppointmentHookTests
  {
    const string A = "fx_a", B = "fx_b";

    static Reg.Rig Rig(GameDefs defs, IEnumerable<string> unlock, ulong seed = 3)
    {
      var rig = Reg.Make(seed, RegularsRules.FromDefs(defs));
      foreach (string id in unlock) Assert.That(rig.Regs.Unlock(id, GameClock.AbsoluteSeconds(1, 6 * 60)), Is.True, id);
      rig.Drain();
      return rig;
    }

    static Reg.Rig One(string id = A) => Rig(M2Fixture.Defs(true, new[] { M2Fixture.Regular(id) }, dropM1: true), new[] { id });

    /// <summary>Σ pack prices at the tier rate for the order (Sat 1.0), as Regulars.Deliver computes it.</summary>
    static long Value(Reg.Rig rig, Order o, int trustBefore) =>
      o.Packs * Prices.PackPrice(rig.Econ, o.ProductId, o.MinMix, EconomyRules.FullPpm, rig.Regs.Rules.Trust.PriceMulBpOf(trustBefore));

    static Order PlaceOn(Reg.Rig rig, string id, int day)
    {
      rig.Tick(Reg.At(day, 10));
      Order o = rig.OrderOf(id);
      Assert.That(o, Is.Not.Null, id + " order on day " + day);
      return o;
    }

    static DealResult DeliverAt(Reg.Rig rig, Order o, GameClock c)
    {
      rig.Give(o.ProductId, o.MinMix, o.Packs);
      return rig.Board.Deliver(o.Id, rig.Bag, rig.Wallet, rig.Econ, c.TotalSeconds, false, rig.Events);
    }

    static void AddLoyalTier(Reg.Rig rig)
    {
      TrustRules t = rig.Regs.Rules.Trust;
      TrustTier top = t.Tiers[t.Tiers.Count - 1];
      t.Tiers.Add(new TrustTier { Id = "loyal", MinTrust = 80, MaxPacks = top.MaxPacks, PriceMulBp = top.PriceMulBp,
        PacksBase = top.PacksBase, PacksPerTrust = top.PacksPerTrust });
    }

    // ---- 1. rotation over active regulars only ----------------------------------------------------

    [Test]
    public void Rotation_OverActiveOnly_LockedRegularsDoNotSkewTheSkip()
    {
      string[] ids = M2Fixture.Ids(10);
      GameDefs defs = M2Fixture.Defs(true, ids.Select(id => M2Fixture.Regular(id)), dropM1: true);
      string[] active = ids.Take(6).ToArray();
      var rig = Rig(defs, active);
      var count = active.ToDictionary(id => id, id => 0);
      for (int day = 1; day <= 12; day++)
      {
        rig.Tick(Reg.At(day, 10));
        Assert.That(rig.Board.Open.Count, Is.EqualTo(5), "cap 5, six active");
        foreach (Order o in rig.Board.Open.ToList())
        {
          count[o.CustomerId]++;
          DeliverAt(rig, o, Reg.At(day, 10, 1));
        }
        rig.Drain();
      }
      foreach (string id in active) Assert.That(count[id], Is.EqualTo(10), id + ": each active regular is skipped twice in 12 days");
    }

    // ---- 2. delivery outcome -----------------------------------------------------------------------

    [Test]
    public void OnTime_PaysValue_OnTimeGain_ResetsStreak()
    {
      var rig = One();
      RegularState s = rig.S(A);
      s.Trust = 50;
      s.NoShowStreak = 1;
      Order o = PlaceOn(rig, A, 1);
      long v = Value(rig, o, 50);
      int gain = rig.Regs.Rules.Trust.OnTimeGainFor(50, 0);
      DealResult r = DeliverAt(rig, o, Reg.At(1, 10, 30));
      Assert.That((r.Outcome, r.Pay, r.TrustDelta), Is.EqualTo((DealOutcome.Delivered, v, gain)));
      Assert.That(s.NoShowStreak, Is.EqualTo(0));
    }

    [Test]
    public void Late_PaysLatePayMul_TrustLateGain_ResetsStreak()
    {
      var rig = One();
      AppointmentRules ap = rig.Regs.Appointments;
      RegularState s = rig.S(A);
      s.Trust = 50;
      s.NoShowStreak = 1;
      Order o = PlaceOn(rig, A, 1);
      long v = Value(rig, o, 50);
      DealResult r = DeliverAt(rig, o, GameClock.FromSave(o.DueAt + 30 * GameClock.SecondsPerMinute, 0));
      Assert.That(r.Outcome, Is.EqualTo(DealOutcome.DeliveredLate));
      Assert.That(r.Pay, Is.EqualTo(ap.Pay(v, true, false)));
      Assert.That(r.Pay, Is.LessThan(v));
      Assert.That(r.TrustDelta, Is.EqualTo(ap.LateGain));
      Assert.That(s.NoShowStreak, Is.EqualTo(0), "any delivery resets the streak (§3.4)");
      Assert.That(rig.Drain().Any(e => e.Text == "a.late"), "late text");
    }

    [Test]
    public void Loyal_TipOnTime_ForgivesOneLatePerWindow()
    {
      var rig = One();
      AddLoyalTier(rig);
      AppointmentRules ap = rig.Regs.Appointments;
      TrustRules t = rig.Regs.Rules.Trust;
      RegularState s = rig.S(A);

      long LateAt(Order o) => o.DueAt + 30 * GameClock.SecondsPerMinute;

      // Day 1 on time: tip.
      s.Trust = 85;
      Order o1 = PlaceOn(rig, A, 1);
      DealResult r1 = DeliverAt(rig, o1, Reg.At(1, 10, 30));
      Assert.That(r1.Pay, Is.EqualTo(ap.Pay(Value(rig, o1, 85), false, true)));
      Assert.That(r1.Pay, Is.GreaterThan(Value(rig, o1, 85)));
      Assert.That(s.LastForgiveDay, Is.EqualTo(0), "on time uses no forgiveness");

      // Day 2 late: forgiven (treated as on time, tip and on-time gain).
      s.Trust = 85;
      Order o2 = PlaceOn(rig, A, 2);
      DealResult r2 = DeliverAt(rig, o2, GameClock.FromSave(LateAt(o2), 0));
      Assert.That((r2.Outcome, r2.Pay, r2.TrustDelta),
        Is.EqualTo((DealOutcome.Delivered, ap.Pay(Value(rig, o2, 85), false, true), t.OnTimeGainFor(85, 0))));
      Assert.That(s.LastForgiveDay, Is.EqualTo(2));

      // Day 3 late: inside forgiveEveryGameDays, not forgiven.
      s.Trust = 85;
      Order o3 = PlaceOn(rig, A, 3);
      DealResult r3 = DeliverAt(rig, o3, GameClock.FromSave(LateAt(o3), 0));
      Assert.That((r3.Outcome, r3.Pay, r3.TrustDelta),
        Is.EqualTo((DealOutcome.DeliveredLate, ap.Pay(Value(rig, o3, 85), true, true), ap.LateGain)));
      Assert.That(s.LastForgiveDay, Is.EqualTo(2));

      // Day 2 + forgiveEvery: forgiven again.
      int again = 2 + ap.LoyalForgiveEveryGameDays;
      s.Trust = 85;
      Order o4 = PlaceOn(rig, A, again);
      Assert.That(DeliverAt(rig, o4, GameClock.FromSave(LateAt(o4), 0)).Outcome, Is.EqualTo(DealOutcome.Delivered));
      Assert.That(s.LastForgiveDay, Is.EqualTo(again));
    }

    // ---- 3. no-shows, streak, break ----------------------------------------------------------------

    [Test]
    public void NoShows_StreakLoss_TwoStartBreak_NoOrdersUntilNextDay_StreakReset()
    {
      var rig = One();
      AppointmentRules ap = rig.Regs.Appointments;
      RegularState s = rig.S(A);
      s.Trust = 80;

      PlaceOn(rig, A, 1);
      int before = s.Trust;
      rig.Board.Expire(Reg.At(1, 13, 5).TotalSeconds, rig.Events);
      Assert.That((s.NoShowStreak, s.Trust - before), Is.EqualTo((1, ap.NoShowLoss(1))));
      Assert.That(s.BreakUntilSec, Is.EqualTo(0));
      rig.Drain();

      PlaceOn(rig, A, 2);
      before = s.Trust;
      long missAt = Reg.At(2, 13, 5).TotalSeconds;
      rig.Board.Expire(missAt, rig.Events);
      Assert.That((s.NoShowStreak, s.Trust - before), Is.EqualTo((2, ap.NoShowLoss(2))));
      Assert.That(ap.NoShowLoss(2), Is.LessThan(ap.NoShowLoss(1)), "streak loss grows");
      Assert.That(s.BreakUntilSec, Is.EqualTo(ap.BreakUntil(missAt)));
      Assert.That(rig.Drain().Any(e => e.Text == "a.break"), "break text");

      // Day 3: the window opens inside the break, so no order all day, even after the break ends.
      for (int m = 0; m < 120; m += 10) rig.Tick(Reg.At(3, 10, m));
      Assert.That(rig.Board.Open, Is.Empty, "on a break");
      rig.Tick(Reg.At(3, 13, 6));
      Assert.That(s.NoShowStreak, Is.EqualTo(0), "the streak resets when the break ends");
      Assert.That(rig.Board.Open, Is.Empty);

      PlaceOn(rig, A, 4);
    }

    [Test]
    public void FlagOff_MissIsFlatLoss_NoStreak()
    {
      var rig = Reg.Make(3);
      Assert.That(rig.Regs.Appointments, Is.Null);
      rig.Regs.Unlock(Reg.Jo, GameClock.AbsoluteSeconds(1, 6 * 60));
      RegularState s = rig.S(Reg.Jo);
      s.Trust = 80;
      rig.Tick(Reg.At(1, 13));
      Assert.That(rig.OrderOf(Reg.Jo), Is.Not.Null);
      for (int d = 0; d < 2; d++)
      {
        int before = s.Trust;
        rig.Board.Expire(rig.OrderOf(Reg.Jo).ExpiresAt + 1, rig.Events);
        Assert.That(s.Trust - before, Is.EqualTo(rig.Regs.Rules.Trust.MissedLoss));
        rig.Tick(Reg.At(2 + d, 13));
      }
      Assert.That((s.NoShowStreak, s.BreakUntilSec), Is.EqualTo((0, 0L)));
    }

    // ---- 5. referrals --------------------------------------------------------------------------------

    static Reg.Rig ReferralRig()
    {
      GameDefs defs = M2Fixture.Defs(true, new[]
      {
        M2Fixture.Regular(A),
        M2Fixture.Regular(B, unlockJson: "{\"rule\":\"referral\",\"from\":\"" + A + "\"}"),
      }, dropM1: true);
      var rig = Rig(defs, new[] { A });
      Assert.That(rig.Regs.Rules.Def(B).ReferredBy, Is.EqualTo(A));
      return rig;
    }

    [Test]
    public void Referral_FiresAtTrusted_NamesRegular_StartsAt30_Once()
    {
      var rig = ReferralRig();
      AppointmentRules ap = rig.Regs.Appointments;
      rig.S(A).Trust = 59;
      rig.Tick(Reg.At(1, 8));
      Assert.That(rig.S(B).Unlocked, Is.False, "below Trusted");
      rig.Drain();

      rig.S(A).Trust = 60;
      rig.Tick(Reg.At(1, 8, 5));
      Assert.That(rig.S(B).Unlocked, Is.True);
      Assert.That(rig.S(B).Trust, Is.EqualTo(ap.ReferralStartTrust));
      Assert.That(rig.S(A).ReferralDone, Is.True);
      List<SimEvent> ev = rig.Drain();
      Assert.That(ev.Count(e => e.Kind == SimEventKind.Text && e.From == A && e.Text == "a.refer." + B), Is.EqualTo(1));

      // Leaving and win-back do not re-trigger it.
      rig.S(B).Left = true;
      rig.S(A).Trust = 90;
      for (int m = 10; m < 60; m += 10) rig.Tick(Reg.At(1, 8, m));
      Assert.That(rig.Drain().Count(e => e.Text != null && e.Text.Contains(".refer.")), Is.EqualTo(0));
    }

    [Test]
    public void Referral_WaitsForProduct_ThenFires_WhateverTheReferrersTier()
    {
      var rig = ReferralRig();
      rig.Regs.ProductAvailable = _ => false;
      rig.S(A).Trust = 60;
      rig.Tick(Reg.At(1, 8));
      Assert.That(rig.S(B).Unlocked, Is.False, "product not available");
      Assert.That(rig.S(A).ReferralDone, Is.True, "the referral is owed");

      rig.S(A).Trust = 25;
      rig.Regs.ProductAvailable = null;
      rig.Tick(Reg.At(1, 8, 5));
      Assert.That(rig.S(B).Unlocked, Is.True);
      Assert.That(rig.Drain().Count(e => e.Text == "a.refer." + B), Is.EqualTo(1));
    }

    [Test]
    public void Referral_Fallback_AfterNDays_DexIntroduces()
    {
      var rig = ReferralRig();
      AppointmentRules ap = rig.Regs.Appointments;
      rig.S(A).Trust = 50;
      GameClock start = Reg.At(1, 8);
      rig.Tick(start);
      AppointmentsState st = rig.Board.State.Appointments;
      Assert.That((st.Started, st.StartedAtSec), Is.EqualTo((true, start.TotalSeconds)));
      long due = start.TotalSeconds + ap.ReferralFallbackGameDays * GameClock.SecondsPerDay;

      rig.S(A).Trust = 50;
      rig.Tick(GameClock.FromSave(due - 1, 0));
      Assert.That(rig.S(B).Unlocked, Is.False);
      rig.Drain();

      rig.S(A).Trust = 50;
      rig.Tick(GameClock.FromSave(due, 0));
      Assert.That(rig.S(B).Unlocked, Is.True);
      Assert.That(rig.S(B).Trust, Is.EqualTo(ap.ReferralStartTrust));
      List<SimEvent> ev = rig.Drain();
      Assert.That(ev.Count(e => e.From == "dex" && e.Text == "dex.refer." + B), Is.EqualTo(1));
      Assert.That(ev.Count(e => e.Text == "a.refer." + B), Is.EqualTo(0));
    }

    [Test]
    public void Referral_FlagOff_NoAppointmentsState_Touched()
    {
      var rig = Reg.Make(3);
      rig.Tick(Reg.At(1, 8));
      Assert.That(rig.Board.State.Appointments.Started, Is.False);
    }

    // ---- 4. save fields --------------------------------------------------------------------------------

    static string Save(GameState s)
    {
      string text = SaveCodec.Write(SaveCodec.Capture(s, null, "x"), out string err);
      Assert.That(err, Is.Null);
      return text;
    }

    static GameState LoadOk(string text)
    {
      LoadResult r = SaveCodec.Load(text);
      Assert.That(r.Ok, Is.True, r.ReasonKey + ": " + r.Detail);
      return r.Data.State;
    }

    static string Resign(JsonNode root)
    {
      var body = JsonNode.NewObject();
      for (int i = 0; i < root.Count; i++) if (root.KeyAt(i) != "crc32") body.Set(root.KeyAt(i), root.ValueAt(i));
      body.Set("crc32", Crc32.Hex(Encoding.UTF8.GetBytes(body.ToJson())));
      return body.ToJson(true);
    }

    [Test]
    public void Save_M2Fields_RoundTrip()
    {
      GameState s = Snow.Sim.Tests.Save.SaveCodecTests.BusyState(); // a writable state (clock, rng); new GameState() is refused
      s.Customers.Regulars.List.Clear();
      s.Customers.Regulars.List.Add(new RegularState
      {
        Id = A, Unlocked = true, Trust = 42, NoShowStreak = 2, BreakUntilSec = 123456, ReferralDone = true, LastForgiveDay = 7,
      });
      AppointmentsState ap = s.Customers.Appointments;
      ap.Started = true; ap.StartedAtSec = 999; ap.CoverDay = 3; ap.CoversToday = 1; ap.BondDay = 3; ap.BondLossToday = -4;
      ap.DeliveriesToday = 5; ap.NoShowsToday = 1;
      GameState back = LoadOk(Save(s));
      RegularState r = back.Customers.Regulars.List.Single();
      Assert.That((r.NoShowStreak, r.BreakUntilSec, r.ReferralDone, r.LastForgiveDay), Is.EqualTo((2, 123456L, true, 7)));
      AppointmentsState b = back.Customers.Appointments;
      Assert.That((b.Started, b.StartedAtSec, b.CoverDay, b.CoversToday, b.BondDay, b.BondLossToday, b.DeliveriesToday, b.NoShowsToday),
        Is.EqualTo((true, 999L, 3, 1, 3, -4, 5, 1)));
    }

    [Test]
    public void Save_V1Fixture_And_OldRegularRows_LoadWithDefaults()
    {
      string text = File.ReadAllText(Snow.Sim.Tests.Save.SaveCodecTests.FixturePath("save_v1.json"), new UTF8Encoding(false)).Replace("\r\n", "\n");
      GameState v1 = LoadOk(text);
      AppointmentsState ap = v1.Customers.Appointments;
      Assert.That(ap, Is.Not.Null);
      Assert.That((ap.Started, ap.StartedAtSec), Is.EqualTo((false, 0L)));

      // An M1-shaped regular row (none of the M2 keys) loads with the "never happened" defaults.
      v1.Customers.Regulars.List.Add(new RegularState { Id = A, Unlocked = true, Trust = 33, LastWindowDay = 2 });
      JsonNode root = JsonReader.ParseOrNull(Save(v1));
      JsonNode row = root["state"]["Customers"]["Regulars"]["List"][0];
      var old = JsonNode.NewObject();
      var m2Keys = new HashSet<string> { "NoShowStreak", "BreakUntilSec", "ReferralDone", "LastForgiveDay" };
      for (int i = 0; i < row.Count; i++) if (!m2Keys.Contains(row.KeyAt(i))) old.Set(row.KeyAt(i), row.ValueAt(i));
      var list = JsonNode.NewArray();
      list.Add(old);
      root["state"]["Customers"]["Regulars"].Set("List", list);
      var customers = root["state"]["Customers"];
      var trimmed = JsonNode.NewObject();
      for (int i = 0; i < customers.Count; i++) if (customers.KeyAt(i) != "Appointments") trimmed.Set(customers.KeyAt(i), customers.ValueAt(i));
      root["state"].Set("Customers", trimmed);
      GameState back = LoadOk(Resign(root));
      RegularState r = back.Customers.Regulars.List.Single();
      Assert.That((r.Trust, r.LastWindowDay), Is.EqualTo((33, 2)));
      Assert.That((r.NoShowStreak, r.BreakUntilSec, r.ReferralDone, r.LastForgiveDay), Is.EqualTo((0, 0L, false, 0)));
      Assert.That(back.Customers.Appointments.Started, Is.False);
    }

    [Test]
    public void IsValid_RejectsNegativeM2Fields()
    {
      var st = new RegularsState();
      st.List.Add(new RegularState { Id = A, NoShowStreak = -1 });
      Assert.That(Regulars.IsValid(st, null), Is.False);
      st.List[0].NoShowStreak = 0;
      st.List[0].BreakUntilSec = -1;
      Assert.That(Regulars.IsValid(st, null), Is.False);
      st.List[0].BreakUntilSec = 0;
      Assert.That(Regulars.IsValid(st, null), Is.True);
    }
  }
}
