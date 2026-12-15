// Snow.Sim customers: trusted regulars Jo, Brenda and Walt (M1-07, GAME_PLAN 8.2, customers.json regulars).
// Orders by text inside each regular's window (one open order per customer, max 3 open), trust 0-100 with
// tiers, refusals, misses, cop-seen losses, idle decay, snitching, leaving and Dex's win-back.
// Plain records with ids; the board (OrderBoard) owns the order list, this class owns the regulars' state.
// Decisions (flag to systems-designer): trust is an int, fractional gains round half away from zero; the
// "extra cans" bonus uses the lowest mix delivered; a refusal costs trust once per order (the order stays
// open); regular orders pay Sat 1.0 and do not saturate the zone (Deal = the tier's rate).
using System;
using System.Collections.Generic;

namespace Snow.Sim
{
  public sealed class RegularWindow
  {
    /// <summary>Minutes after midnight; From &lt; To (no window crosses midnight in M1).</summary>
    public int From, To;
  }

  /// <summary>One regular from customers.json.</summary>
  public sealed class RegularDef
  {
    public string Id;
    public string NameKey;
    /// <summary>String id prefix ("jo", "brenda", "walt"): the id's last "_" segment.</summary>
    public string TextPrefix;
    public string ProductId;
    public int MinQuality;
    public int MinMix = 1;
    public int PacksMin = 1, PacksMax = 1;
    public readonly List<RegularWindow> Windows = new List<RegularWindow>();
    /// <summary>True: the order text comes the evening before (at OrderTextMinute) for the next day's window.</summary>
    public bool OrderEveningBefore;
    public int OrderTextMinute = 20 * 60;
    public readonly List<string> Places = new List<string>();
    public int Snitchy;
    /// <summary>"street_conversion", "dex_repaid", "start" or null (unlocked by a direct call).</summary>
    public string UnlockRule;
    public string UnlockZone;
    public double UnlockAfterSec;
    public int UnlockChanceBp;
    public int UnlockGuaranteedBySale;
    /// <summary>customers.json milestone (1 when absent). Flag off loads ≤ 1, M2 flag on ≤ 2.</summary>
    public int Milestone = 1;
    /// <summary>M2a §3.2: the appointments (filled only with tuning.features.m2 on; from <c>schedule[]</c>, else
    /// one every-day entry per window). Empty in M1, which iterates <see cref="Windows"/>.</summary>
    public readonly List<ScheduleEntry> Schedule = new List<ScheduleEntry>();
    /// <summary>M2a §3.5: the referrer's id when <see cref="UnlockRule"/> is "referral".</summary>
    public string ReferredBy;
    /// <summary>M2a §3.7: introduced by Dex (Bond writes on their no-shows).</summary>
    public bool DexIntroduced => UnlockRule == "dex_repaid";

    public static string PrefixOf(string id)
    {
      if (string.IsNullOrEmpty(id)) return id;
      int i = id.LastIndexOf('_');
      return i >= 0 && i < id.Length - 1 ? id.Substring(i + 1) : id;
    }
  }

  public sealed class RegularsRules
  {
    public TrustRules Trust = TrustRules.Default();
    public readonly List<RegularDef> Regulars = new List<RegularDef>();
    public int MaxOpenTotal = 3;
    public int DueMinutes = 180;
    /// <summary>No new orders while the player holds no product and Dex isn't selling (see Regulars.SupplyAvailable).</summary>
    public bool NeedsSupply = true;
    /// <summary>Trust a regular needs for the stage-2 gate (the "regular" tier, 40).</summary>
    public int StageGateTrust = 40;
    /// <summary>M2a appointments; null while tuning.features.m2 is off (every M1 path is then unchanged).</summary>
    public AppointmentRules Appointments;

    public RegularDef Def(string id)
    {
      if (id == null) return null;
      foreach (var d in Regulars) if (string.Equals(d.Id, id, StringComparison.Ordinal)) return d;
      return null;
    }

    /// <summary>The three M1 regulars with GAME_PLAN 8.2 numbers (tests and a missing data file).</summary>
    public static RegularsRules Default()
    {
      var r = new RegularsRules();
      r.Regulars.Add(Make("skater_jo", "street_cut", 2, 1, 1, 2, 13 * 60, 18 * 60, false, 0, "street_conversion",
        new[] { "arcade_front", "boardwalk_billboard" }, "boardwalk", 360, 3400, 3));
      r.Regulars.Add(Make("brenda", "beach_powder", 3, 2, 2, 2, 18 * 60, 21 * 60, false, 0, "dex_repaid",
        new[] { "diner_back_door", "park_fountain" }));
      r.Regulars.Add(Make("old_walt", "beach_powder", 3, 3, 1, 1, 9 * 60, 10 * 60, true, 3, "dex_repaid",
        new[] { "park_bench_fountain" }));
      return r;
    }

    static RegularDef Make(string id, string product, int quality, int minMix, int pMin, int pMax, int from, int to,
      bool eveningBefore, int snitchy, string unlock, string[] places, string zone = null, double afterSec = 0,
      int chanceBp = 0, int guaranteed = 0)
    {
      var d = new RegularDef
      {
        Id = id, NameKey = "customer." + id, TextPrefix = RegularDef.PrefixOf(id), ProductId = product,
        MinQuality = quality, MinMix = minMix, PacksMin = pMin, PacksMax = pMax, OrderEveningBefore = eveningBefore,
        Snitchy = snitchy, UnlockRule = unlock, UnlockZone = zone, UnlockAfterSec = afterSec,
        UnlockChanceBp = chanceBp, UnlockGuaranteedBySale = guaranteed,
      };
      d.Windows.Add(new RegularWindow { From = from, To = to });
      d.Places.AddRange(places);
      return d;
    }

    /// <summary>From customers.json (enabled regulars only) and its orders/trust blocks.</summary>
    public static RegularsRules FromDefs(GameDefs defs)
    {
      if (defs == null || !defs.Data.HasFile("customers")) return Default();
      var r = new RegularsRules { Trust = TrustRules.FromDefs(defs) };
      if (defs.Orders.MaxOpenTotal > 0) r.MaxOpenTotal = defs.Orders.MaxOpenTotal;
      if (defs.Orders.DueGameHours > 0) r.DueMinutes = (int)Math.Round(defs.Orders.DueGameHours * 60);
      r.NeedsSupply = defs.Orders.NeedsSupply;
      foreach (var t in r.Trust.Tiers) if (t.Id == "regular") r.StageGateTrust = t.MinTrust;
      r.StageGateTrust = defs.Data.Int("tuning.stageGate.needsRegularTrust", r.StageGateTrust);
      AppointmentRules appt = AppointmentRules.FromDefs(defs);
      if (appt.Enabled) r.Appointments = appt;
      int maxMilestone = r.Appointments != null ? 2 : 1;

      JsonNode list = defs.Data.Get("customers.regulars");
      for (int i = 0; i < list.Count; i++)
      {
        JsonNode n = list[i];
        if (!n["enabled"].AsBool(false) || n["milestone"].AsInt(1) > maxMilestone) continue;
        string id = n["id"].AsString();
        if (string.IsNullOrEmpty(id) || r.Def(id) != null) continue;
        var d = new RegularDef
        {
          Id = id,
          NameKey = n["nameKey"].AsString("customer." + id),
          TextPrefix = RegularDef.PrefixOf(id),
          ProductId = n["favoriteProduct"].AsString(),
          MinQuality = n["minQuality"].AsInt(0),
          MinMix = Math.Max(1, n["minMix"].AsInt(1)),
          PacksMin = Math.Max(1, n["packsMin"].AsInt(1)),
          Snitchy = Math.Max(0, n["snitchy"].AsInt(0)),
          OrderEveningBefore = n["orderTextAt"].AsString() == "evening_before",
          Milestone = n["milestone"].AsInt(1),
        };
        d.PacksMax = Math.Max(d.PacksMin, n["packsMax"].AsInt(d.PacksMin));
        if (GameClock.TryParseHhMm(n["orderTextTime"].AsString(), out int otm)) d.OrderTextMinute = otm;
        JsonNode wins = n["windows"];
        for (int w = 0; w < wins.Count; w++)
          if (GameClock.TryParseHhMm(wins[w]["from"].AsString(), out int f) && GameClock.TryParseHhMm(wins[w]["to"].AsString(), out int to) && f < to)
            d.Windows.Add(new RegularWindow { From = f, To = to });
        JsonNode places = n["places"];
        for (int p = 0; p < places.Count; p++) if (places[p].TryGetString(out string s)) d.Places.Add(s);
        JsonNode u = n["unlock"];
        d.UnlockRule = u["rule"].AsString();
        d.UnlockZone = u["zone"].AsString();
        d.UnlockAfterSec = u["afterSec"].AsDouble(0);
        d.UnlockChanceBp = (int)Math.Round(u["chancePerSale"].AsDouble(0) * EconomyRules.BasisPoints);
        d.UnlockGuaranteedBySale = u["guaranteedBySale"].AsInt(0);
        if (d.UnlockRule == "referral") d.ReferredBy = u["from"].AsString();
        if (r.Appointments != null)
        {
          JsonNode sched = n["schedule"];
          for (int e = 0; e < sched.Count; e++) if (ScheduleEntry.Read(sched[e], d) is ScheduleEntry se) d.Schedule.Add(se);
          if (sched.Count == 0) foreach (var w in d.Windows) d.Schedule.Add(ScheduleEntry.FromWindow(d, w));
          if (d.ProductId != null && d.Schedule.Count > 0 && d.Places.Count > 0) r.Regulars.Add(d);
        }
        else if (d.ProductId != null && d.Windows.Count > 0 && d.Places.Count > 0) r.Regulars.Add(d);
      }
      return r;
    }
  }

  /// <summary>Saved regulars (needs a GameState home: see the M1-07 report). Sorted by id.</summary>
  [Serializable]
  public sealed class RegularsState
  {
    public List<RegularState> List = new List<RegularState>();
  }

  [Serializable]
  public sealed class RegularState
  {
    public string Id;
    public bool Unlocked;
    public int Trust;
    /// <summary>Trust hit 0: gone until Dex's win-back.</summary>
    public bool Left;
    public long LeftAtSec;
    /// <summary>Idle clock start: unlock, last filled order or win-back (game seconds).</summary>
    public long IdleSinceSec;
    /// <summary>Idle −3 steps already applied since IdleSinceSec.</summary>
    public int IdlePenalties;
    public int WinBacks;
    /// <summary>Day number of the last window an order was placed for (0 = none).</summary>
    public int LastWindowDay;
    /// <summary>Qualifying street sales counted toward a street conversion.</summary>
    public int ConversionSales;
    // M2a §7.3 (additive; the defaults are the "never happened" values, so M1 and v1 saves load unchanged).
    /// <summary>M2a §3.4: consecutive no-shows (any delivery resets it; so does the end of a break).</summary>
    public int NoShowStreak;
    /// <summary>M2a §3.4: game second the current or last break ends (0 = never on a break). Kept after the
    /// break ends so a window that opened during it places no order that day.</summary>
    public long BreakUntilSec;
    /// <summary>M2a §3.5, set on the REFERRER: it reached appointments.referralTier once, so the regulars it
    /// refers are owed their introduction (it fires when their product is available). Never cleared, so a
    /// referrer that leaves and is won back does not refer again.</summary>
    public bool ReferralDone;
    /// <summary>M2a §3.6: game day a Loyal late was last forgiven (0 = never).</summary>
    public int LastForgiveDay;
    /// <summary>M2a §3.5: unlocked by Dex's fallback introduction (counts as Dex-introduced for Bond, no vouch).</summary>
    public bool IntroducedByDex;
  }

  /// <summary>Rules over <see cref="RegularsState"/>. Holds no game state of its own. Listens to clock skips
  /// (sleep, pass out, caught) so Walt's 20:00 evening-before text is sent on wake, never dropped.</summary>
  public sealed class Regulars : Snow.Sim.Story.ITimeSkipListener
  {
    public const string CueRefused = "refused", CueLeft = "left", CueSnitch = "snitch";

    public readonly RegularsState State;
    public readonly RegularsRules Rules;
    readonly Pcg32 _rng;
    readonly List<string> _free = new List<string>();
    readonly List<PackItem> _taken = new List<PackItem>();
    readonly List<RegularDef> _active = new List<RegularDef>();

    /// <summary>Transient input, set by the caller before Tick: the player holds product or Dex is selling.</summary>
    public bool SupplyAvailable = true;

    /// <summary>M2a §3.2 transient input: can the player get this product (buy it or holds some)? Null = every
    /// product. Read only when <see cref="Appointments"/> is set.</summary>
    public Func<string, bool> ProductAvailable;

    /// <summary>M2a §3.7 transient input: Dex's Bond (Bond writes and "Dex covers"). Null: neither happens.</summary>
    public IBondSink BondSink;

    /// <summary>M2a appointment rules, or null with tuning.features.m2 off.</summary>
    public AppointmentRules Appointments => Rules.Appointments;

    /// <summary>Open-order cap for regulars: the appointments cap with M2 on, else the M1 cap.</summary>
    int OpenCap => Rules.Appointments != null ? Rules.Appointments.MaxOpenTotal : Rules.MaxOpenTotal;

    /// <summary>The board this object places orders on (set by the OrderBoard constructor).</summary>
    public OrderBoard Board { get; internal set; }

    /// <param name="rng">The "street" stream (the same one the OrderBoard uses).</param>
    public Regulars(RegularsState state, RegularsRules rules, Pcg32 rng)
    {
      State = state ?? throw new ArgumentNullException(nameof(state));
      Rules = rules ?? throw new ArgumentNullException(nameof(rules));
      _rng = rng ?? throw new ArgumentNullException(nameof(rng));
      foreach (var d in Rules.Regulars) GetOrAdd(d.Id);
    }

    public RegularState Get(string id)
    {
      if (id == null) return null;
      foreach (var s in State.List) if (string.Equals(s.Id, id, StringComparison.Ordinal)) return s;
      return null;
    }

    RegularState GetOrAdd(string id)
    {
      RegularState s = Get(id);
      if (s != null) return s;
      s = new RegularState { Id = id, Trust = Rules.Trust.Start };
      int at = 0;
      while (at < State.List.Count && string.CompareOrdinal(State.List[at].Id, id) < 0) at++;
      State.List.Insert(at, s);
      return s;
    }

    /// <summary>Trust 0-100 of a regular, or -1 when the id is not a regular.</summary>
    public int TrustOf(string id) => Rules.Def(id) != null && Get(id) is RegularState s ? s.Trust : -1;

    public bool IsActive(string id) => Get(id) is RegularState s && s.Unlocked && !s.Left;

    /// <summary>Stage 2 gate, trust part: an active regular at tier "Regular" (≥ 40).</summary>
    public bool StageGateTrustMet()
    {
      foreach (var s in State.List) if (s.Unlocked && !s.Left && s.Trust >= Rules.StageGateTrust) return true;
      return false;
    }

    // ---- unlocks ----------------------------------------------------------------------------------

    /// <summary>Unlocks a regular at the start trust. False if unknown or already unlocked.</summary>
    public bool Unlock(string id, long now)
    {
      RegularDef d = Rules.Def(id);
      if (d == null) return false;
      RegularState s = GetOrAdd(id);
      if (s.Unlocked) return false;
      s.Unlocked = true;
      s.Trust = Rules.Trust.Start;
      s.IdleSinceSec = now;
      s.IdlePenalties = 0;
      return true;
    }

    /// <summary>Unlocks every regular whose rule is <paramref name="rule"/> ("dex_repaid", "start").
    /// Returns the ids unlocked (in data order) so Story can send the meet texts.</summary>
    public List<string> UnlockByRule(string rule, long now)
    {
      var list = new List<string>();
      foreach (var d in Rules.Regulars)
        if (string.Equals(d.UnlockRule, rule, StringComparison.Ordinal) && Unlock(d.Id, now)) list.Add(d.Id);
      return list;
    }

    /// <summary>
    /// A street sale in <paramref name="zoneId"/> after <paramref name="playSec"/> real seconds of play. A
    /// street-conversion regular (Jo) unlocks on a chance roll, guaranteed by the Nth qualifying sale.
    /// Returns the id unlocked, or null.
    /// </summary>
    public string OnStreetSale(string zoneId, double playSec, long now)
    {
      foreach (var d in Rules.Regulars)
      {
        if (d.UnlockRule != "street_conversion" || !string.Equals(d.UnlockZone, zoneId, StringComparison.Ordinal)) continue;
        RegularState s = GetOrAdd(d.Id);
        if (s.Unlocked || playSec < d.UnlockAfterSec) continue;
        s.ConversionSales++;
        bool hit = (d.UnlockGuaranteedBySale > 0 && s.ConversionSales >= d.UnlockGuaranteedBySale)
                   | _rng.NextUInt(EconomyRules.BasisPoints) < (uint)Math.Max(0, d.UnlockChanceBp);
        if (hit && Unlock(d.Id, now)) return d.Id;
      }
      return null;
    }

    // ---- time -------------------------------------------------------------------------------------

    /// <summary>Win-backs, idle decay, then new orders on <paramref name="board"/>.</summary>
    public void Tick(GameClock clock, OrderBoard board, EventQueue events = null)
    {
      if (clock == null || board == null) return;
      long now = clock.TotalSeconds;
      TrustRules t = Rules.Trust;
      foreach (var d in Rules.Regulars)
      {
        RegularState s = GetOrAdd(d.Id);
        if (!s.Unlocked) continue;
        if (s.Left)
        {
          if (now - s.LeftAtSec >= t.WinBackAfterDays * GameClock.SecondsPerDay && (!t.WinBackOncePerRegular || s.WinBacks == 0))
          {
            s.Left = false;
            s.Trust = t.Clamp(t.WinBackTrust);
            s.WinBacks++;
            s.IdleSinceSec = now;
            s.IdlePenalties = 0;
            events?.Push(new SimEvent(SimEventKind.Text, -1, "dex", "dex.winback", cue: d.Id));
            events?.Push(SimEvent.TextMsg(-1, d.Id, d.TextPrefix + ".winback"));
          }
          continue;
        }
        long idleDays = (now - s.IdleSinceSec) / GameClock.SecondsPerDay;
        long due = Math.Max(0, idleDays - t.IdleAfterDays + 1);
        while (s.IdlePenalties < due)
        {
          s.IdlePenalties++;
          if (s.Trust > t.IdleFloor) s.Trust = Math.Max(t.IdleFloor, s.Trust + t.IdleLossPerDay);
        }
        // M2a §3.4: the streak that started a break resets when the break ends.
        if (Rules.Appointments != null && Rules.Appointments.StartsBreak(s.NoShowStreak) && s.BreakUntilSec > 0 && now >= s.BreakUntilSec)
          s.NoShowStreak = 0;
      }
      if (Rules.Appointments != null) { RollDay(board, now); TickReferrals(now, board, events); }
      SpawnOrders(clock, board, events);
    }

    void SpawnOrders(GameClock clock, OrderBoard board, EventQueue events)
    {
      if (Rules.NeedsSupply && !SupplyAvailable) return;
      if (Rules.Appointments != null) { SpawnAppointments(clock, board, events); return; }
      long now = clock.TotalSeconds;
      int today = clock.Day, minute = clock.MinuteOfDay;
      foreach (var d in Rules.Regulars)
      {
        if (board.Open.Count >= Rules.MaxOpenTotal) return;
        RegularState s = GetOrAdd(d.Id);
        if (!s.Unlocked || s.Left || board.OpenFor(d.Id) > 0) continue;
        foreach (var w in d.Windows)
        {
          int windowDay;
          long openAt, dueAt;
          if (d.OrderEveningBefore)
          {
            if (minute < d.OrderTextMinute) continue;
            windowDay = today + 1;
            openAt = GameClock.AbsoluteSeconds(windowDay, w.From);
            dueAt = GameClock.AbsoluteSeconds(windowDay, w.To);
          }
          else
          {
            if (minute < w.From || minute >= w.To) continue;
            windowDay = today;
            openAt = now;
            dueAt = Math.Min(now + Rules.DueMinutes * GameClock.SecondsPerMinute, GameClock.AbsoluteSeconds(today, w.To));
          }
          if (s.LastWindowDay >= windowDay) continue;
          Place(d, s, windowDay, openAt, dueAt, now, board, events);
          break;
        }
      }
    }

    /// <summary>
    /// M2a §3.2 spawn: regulars from index <c>day mod n</c> (wrapping), one appointment per regular per game
    /// day (first scheduled entry wins), only while the product is available; the appointments cap applies.
    /// </summary>
    void SpawnAppointments(GameClock clock, OrderBoard board, EventQueue events)
    {
      long now = clock.TotalSeconds;
      int today = clock.Day, minute = clock.MinuteOfDay;
      List<RegularDef> active = ActiveDefs();
      int n = active.Count;
      int start = AppointmentRules.RotationStart(today, n);
      for (int k = 0; k < n; k++)
      {
        if (board.Open.Count >= OpenCap) return;
        RegularDef d = active[(start + k) % n];
        RegularState s = GetOrAdd(d.Id);
        if (board.OpenFor(d.Id) > 0) continue;
        foreach (var e in d.Schedule)
        {
          int windowDay;
          long openAt, dueAt;
          if (e.OrderEveningBefore)
          {
            if (minute < e.OrderTextMinute) continue;
            windowDay = today + 1;
            openAt = GameClock.AbsoluteSeconds(windowDay, e.From);
            dueAt = GameClock.AbsoluteSeconds(windowDay, e.To);
          }
          else
          {
            if (minute < e.From || minute >= e.To) continue;
            windowDay = today;
            openAt = now;
            dueAt = Math.Min(now + Rules.DueMinutes * GameClock.SecondsPerMinute, GameClock.AbsoluteSeconds(today, e.To));
          }
          if (s.LastWindowDay >= windowDay || !e.ScheduledOn(windowDay)) continue;
          if (OnBreak(s, windowDay, e.From)) continue; // §3.4: a window that opens inside a break places nothing
          if (ProductAvailable != null && !ProductAvailable(e.ProductId)) break; // not placed, nothing charged
          Place(d.Id, d.TextPrefix, e.Places, e.ProductId, e.PacksMin, e.PacksMax, e.MinMix, s, windowDay, openAt, dueAt, now, board, events);
          break;
        }
      }
    }

    /// <summary>M2a §3.2: the active regulars (unlocked, not left) in data order; the rotation runs over these
    /// only, so locked regulars do not skew which one the cap skips.</summary>
    List<RegularDef> ActiveDefs()
    {
      _active.Clear();
      foreach (var d in Rules.Regulars)
      {
        RegularState s = GetOrAdd(d.Id);
        if (s.Unlocked && !s.Left) _active.Add(d);
      }
      return _active;
    }

    /// <summary>M2a §3.4: the window (day, from-minute) opens before the regular's break ends.</summary>
    static bool OnBreak(RegularState s, int windowDay, int fromMinute) =>
      s.BreakUntilSec > 0 && GameClock.AbsoluteSeconds(windowDay, fromMinute) < s.BreakUntilSec;

    /// <summary>
    /// M2a §3.5 referrals (flag on). The first call starts the M2 clock. A referrer reaching referralTier marks
    /// itself ReferralDone (once, never cleared); each locked "referral" regular whose referrer is done is then
    /// introduced by the referrer once its product is available, whatever the referrer's tier by then. If
    /// referralFallbackGameDays passed since M2 started, Dex introduces it instead. Both start at referralStartTrust.
    /// </summary>
    void TickReferrals(long now, OrderBoard board, EventQueue events)
    {
      AppointmentRules ap = Rules.Appointments;
      AppointmentsState st = board.State.Appointments;
      if (st == null) board.State.Appointments = st = new AppointmentsState();
      if (!st.Started) { st.Started = true; st.StartedAtSec = now; }
      TrustRules t = Rules.Trust;
      int tierAt = -1;
      for (int i = 0; i < t.Tiers.Count; i++)
        if (string.Equals(t.Tiers[i].Id, ap.ReferralTier, StringComparison.Ordinal)) { tierAt = i; break; }
      foreach (var d in Rules.Regulars)
      {
        if (d.ReferredBy == null) continue;
        RegularState r = Get(d.ReferredBy);
        if (r != null && !r.ReferralDone && tierAt >= 0 && r.Unlocked && !r.Left && t.TierIndex(r.Trust) >= tierAt)
          r.ReferralDone = true;
      }
      bool fallback = ap.FallbackDue(st.StartedAtSec, now);
      foreach (var d in Rules.Regulars)
      {
        if (d.ReferredBy == null) continue;
        RegularState s = GetOrAdd(d.Id);
        if (s.Unlocked) continue;
        RegularState r = Get(d.ReferredBy);
        bool byReferrer = r != null && r.ReferralDone;
        if (!byReferrer && !fallback) continue;
        if (ProductAvailable != null && !ProductAvailable(d.ProductId)) continue;
        if (!Unlock(d.Id, now)) continue;
        s.Trust = t.Clamp(ap.ReferralStartTrust);
        if (!byReferrer) s.IntroducedByDex = true;
        RegularDef from = byReferrer ? Rules.Def(d.ReferredBy) : null;
        events?.Push(from != null
          ? SimEvent.TextMsg(-1, from.Id, from.TextPrefix + ".refer." + d.Id)
          : SimEvent.TextMsg(-1, "dex", "dex.refer." + d.Id));
      }
    }

    /// <summary>Places one order (free place, packs from trust) and sends the order text. False if no place is free.</summary>
    bool Place(RegularDef d, RegularState s, int windowDay, long openAt, long dueAt, long now, OrderBoard board, EventQueue events) =>
      Place(d.Id, d.TextPrefix, d.Places, d.ProductId, d.PacksMin, d.PacksMax, d.MinMix, s, windowDay, openAt, dueAt, now, board, events);

    bool Place(string id, string prefix, List<string> places, string product, int packsMin, int packsMax, int minMix,
      RegularState s, int windowDay, long openAt, long dueAt, long now, OrderBoard board, EventQueue events)
    {
      _free.Clear();
      foreach (string p in places) if (!board.DropBusy(p)) _free.Add(p);
      if (_free.Count == 0) return false;
      string place = _free.Count == 1 ? _free[0] : _free[_rng.NextInt(_free.Count)];
      int packs = Rules.Trust.PacksFor(s.Trust, packsMin, packsMax);
      long expires = dueAt + Rules.Trust.LateWindowMinutes * GameClock.SecondsPerMinute;
      Order o = board.AddOrder(id, place, product, packs, minMix, now, openAt, dueAt, expires, events);
      s.LastWindowDay = windowDay;
      events?.Push(new SimEvent(SimEventKind.Text, -1, id, prefix + ".order." + (char)('a' + o.Id % 3), value: o.Id));
      return true;
    }

    /// <summary>
    /// A clock skip (M1-13). For an evening-before regular whose text time (20:00) fell inside the skip, the
    /// order for the following window is placed on wake, with its text, if that window has not ended yet.
    /// A skip over the whole window (e.g. caught at 19:00 → 01:00 next night) drops nothing silently either:
    /// the window is gone, so no order is placed and no miss is charged. Win-backs and idle catch up on the
    /// next Tick as usual.
    /// </summary>
    public void OnTimeSkipped(in Snow.Sim.Story.TimeSkip skip, GameClock clock, EventQueue events)
    {
      OrderBoard board = Board;
      if (board == null || clock == null || !board.M1) return;
      if (Rules.NeedsSupply && !SupplyAvailable) return;
      long now = clock.TotalSeconds;
      if (Rules.Appointments != null) { SkipAppointments(skip, now, board, events); return; }
      foreach (var d in Rules.Regulars)
      {
        if (!d.OrderEveningBefore || !skip.Crossed(d.OrderTextMinute)) continue;
        if (board.Open.Count >= Rules.MaxOpenTotal) return;
        RegularState s = GetOrAdd(d.Id);
        if (!s.Unlocked || s.Left || board.OpenFor(d.Id) > 0) continue;
        // Day of the last text-time crossing inside the skip; its window is the next day.
        int toDay = (int)(skip.ToSeconds / GameClock.SecondsPerDay) + 1;
        int toMinute = (int)(skip.ToSeconds % GameClock.SecondsPerDay / GameClock.SecondsPerMinute);
        int windowDay = (toMinute >= d.OrderTextMinute ? toDay : toDay - 1) + 1;
        if (s.LastWindowDay >= windowDay) continue;
        foreach (var w in d.Windows)
        {
          long openAt = GameClock.AbsoluteSeconds(windowDay, w.From), dueAt = GameClock.AbsoluteSeconds(windowDay, w.To);
          if (now >= dueAt) continue;
          if (Place(d, s, windowDay, openAt, dueAt, now, board, events)) break;
        }
      }
    }

    /// <summary>M2a twin of the evening-before catch-up: per schedule entry, rotation order, scheduled days only.</summary>
    void SkipAppointments(in Snow.Sim.Story.TimeSkip skip, long now, OrderBoard board, EventQueue events)
    {
      List<RegularDef> active = ActiveDefs();
      int n = active.Count;
      int toDay = (int)(skip.ToSeconds / GameClock.SecondsPerDay) + 1;
      int toMinute = (int)(skip.ToSeconds % GameClock.SecondsPerDay / GameClock.SecondsPerMinute);
      int start = AppointmentRules.RotationStart(toDay, n);
      for (int k = 0; k < n; k++)
      {
        if (board.Open.Count >= OpenCap) return;
        RegularDef d = active[(start + k) % n];
        RegularState s = GetOrAdd(d.Id);
        if (board.OpenFor(d.Id) > 0) continue;
        foreach (var e in d.Schedule)
        {
          if (!e.OrderEveningBefore || !skip.Crossed(e.OrderTextMinute)) continue;
          int windowDay = (toMinute >= e.OrderTextMinute ? toDay : toDay - 1) + 1;
          if (s.LastWindowDay >= windowDay || !e.ScheduledOn(windowDay)) continue;
          long openAt = GameClock.AbsoluteSeconds(windowDay, e.From), dueAt = GameClock.AbsoluteSeconds(windowDay, e.To);
          if (now >= dueAt || OnBreak(s, windowDay, e.From)) continue;
          if (ProductAvailable != null && !ProductAvailable(e.ProductId)) break;
          if (Place(d.Id, d.TextPrefix, e.Places, e.ProductId, e.PacksMin, e.PacksMax, e.MinMix, s, windowDay, openAt, dueAt, now, board, events)) break;
        }
      }
    }

    // ---- outcomes ---------------------------------------------------------------------------------

    /// <summary>Missed order (expired): −15, may snitch or leave. Called by the board's Expire.</summary>
    public void OnMissed(Order o, long now, OrderBoard board, EventQueue events = null)
    {
      RegularDef d = Rules.Def(o?.CustomerId);
      if (d == null) return;
      events?.Push(SimEvent.TextMsg(-1, d.Id, d.TextPrefix + ".missed"));
      AppointmentRules ap = Rules.Appointments;
      if (ap == null) { ApplyLoss(d, Rules.Trust.MissedLoss, now, board, events); return; }
      // M2a §3.4 / §4.4: the loss grows with the no-show streak; breakAfterNoShows in a row starts a break.
      RegularState s = GetOrAdd(d.Id);
      AppointmentsState st = RollDay(board, now);
      int trustBefore = s.Trust; // §4.6 vouch reads the referred regular's trust before this miss
      s.NoShowStreak++;
      st.NoShowsToday++;
      ApplyLoss(d, ap.NoShowLoss(s.NoShowStreak), now, board, events);
      // §3.5 vouch: a real referral (not Dex's fallback) costs the referrer while the referred trust is low.
      if (d.ReferredBy != null && !s.IntroducedByDex && Rules.Def(d.ReferredBy) is RegularDef from
          && Get(from.Id) is RegularState r && r.Unlocked && !r.Left)
      {
        int v = ap.VouchDelta(trustBefore);
        if (v != 0) ApplyLoss(from, v, now, board, events);
      }
      // §3.7 Bond: Dex-introduced no-shows, capped per game day.
      if (BondSink != null && (d.DexIntroduced || s.IntroducedByDex))
      {
        int b = ap.BondNoShowDelta(st.BondLossToday);
        if (b != 0) { BondSink.AddBond(b); st.BondLossToday += b; }
      }
      if (ap.StartsBreak(s.NoShowStreak) && !s.Left)
      {
        s.BreakUntilSec = ap.BreakUntil(now);
        events?.Push(SimEvent.TextMsg(-1, d.Id, d.TextPrefix + ".break"));
      }
    }

    /// <summary>
    /// Hand-over of order <paramref name="o"/> (the board has checked it is listed and live). Not yet open →
    /// NotYet, nothing changes. Short, wrong product or under-mix → Refused: no packs taken, trust −6 once per
    /// order, the order stays open. Otherwise the cheapest matching packs go, pay = Σ pack price at the
    /// tier's rate (Sat 1.0), trust + on-time gain (or +2 late), then −5 if a cop saw it.
    /// </summary>
    public DealResult Deliver(OrderBoard board, Order o, Inventory bag, Wallet wallet, EconomyRules econ, long now,
      bool copSaw = false, EventQueue events = null)
    {
      RegularDef d = Rules.Def(o.CustomerId);
      RegularState s = Get(o.CustomerId);
      if (d == null || s == null) return new DealResult(DealOutcome.Invalid, o.Id, o.CustomerId, 0, 0);
      if (now < o.OpenAt) return new DealResult(DealOutcome.NotYet, o.Id, o.CustomerId, 0, 0);
      TrustRules t = Rules.Trust;
      int before = s.Trust;

      string product = o.ProductId;
      int minMix = o.MinMix;
      Predicate<PackItem> match = p => string.Equals(p.ProductId, product, StringComparison.Ordinal) && p.Mix >= minMix;
      _taken.Clear();
      if (!bag.TryTake(match, o.Packs, _taken))
      {
        bool snitched = false;
        events?.Push(SimEvent.TextMsg(-1, d.Id, d.TextPrefix + ".wrong"));
        if (!o.Refused)
        {
          o.Refused = true;
          snitched = ApplyLoss(d, t.RefusedLoss, now, board, events);
        }
        return new DealResult(DealOutcome.Refused, o.Id, o.CustomerId, 0, 0, s.Trust - before, snitched);
      }

      int rateBp = t.PriceMulBpOf(before);
      long pay = 0;
      int lowest = int.MaxValue;
      foreach (var p in _taken)
      {
        pay += Prices.PackPrice(econ, p.ProductId, p.Mix, EconomyRules.FullPpm, rateBp);
        if (p.Mix < lowest) lowest = p.Mix;
      }
      bool late = now > o.DueAt, forgiven = false;
      AppointmentRules ap = Rules.Appointments;
      if (ap != null)
      {
        // M2a §3.3 / §3.6 / §4.3: late pays latePayMul; Loyal tips on time and forgives one late per window.
        bool loyal = string.Equals(t.Tiers.Count > 0 ? t.Tiers[t.TierIndex(before)].Id : null, "loyal", StringComparison.Ordinal);
        int today = (int)(now / GameClock.SecondsPerDay) + 1;
        if (late && ap.CanForgive(loyal, today, s.LastForgiveDay)) forgiven = true;
        pay = ap.Pay(pay, late, loyal, forgiven);
      }
      if (pay > 0 && wallet.Earn(pay) != MoneyResult.Ok)
      {
        foreach (var p in _taken) bag.TryAdd(p);
        return new DealResult(DealOutcome.Invalid, o.Id, o.CustomerId, 0, 0);
      }

      if (forgiven) { s.LastForgiveDay = (int)(now / GameClock.SecondsPerDay) + 1; late = false; }
      int gain = ap != null ? ap.DeliveryTrustGain(late, false, t.OnTimeGainFor(before, lowest - minMix))
        : late ? t.LateGain : t.OnTimeGainFor(before, lowest - minMix);
      if (ap != null) { s.NoShowStreak = 0; RollDay(board, now).DeliveriesToday++; } // §3.4: any delivery resets the streak
      int tierBefore = t.TierIndex(before);
      s.Trust = t.Clamp(before + gain);
      s.IdleSinceSec = now;
      s.IdlePenalties = 0;
      board.RemoveDelivered(o, events);
      events?.Push(SimEvent.TextMsg(-1, d.Id, d.TextPrefix + (late ? ".late" : o.Id % 2 == 0 ? ".happy.a" : ".happy.b")));
      if (t.TierIndex(s.Trust) > tierBefore) events?.Push(SimEvent.TextMsg(-1, d.Id, d.TextPrefix + ".trustUp"));

      bool snitch = false;
      if (copSaw)
      {
        events?.Push(SimEvent.TextMsg(-1, d.Id, d.TextPrefix + ".copSaw"));
        snitch = ApplyLoss(d, t.CopSeenLoss, now, board, events);
      }
      return new DealResult(late ? DealOutcome.DeliveredLate : DealOutcome.Delivered, o.Id, o.CustomerId, pay, o.Packs,
        s.Trust - before, snitch);
    }

    // ---- M2a §3.4 / §3.7 phone actions and the day roll -------------------------------------------------

    /// <summary>
    /// M2a §3.7 day roll (game day = now / SecondsPerDay + 1). On the first call of a new day the last recorded
    /// day's clean-day Bond gain is applied (≥ cleanDayMinDeliveries deliveries and 0 no-shows), then the Bond
    /// loss, delivery, no-show and cover counters reset. The very first call only records the day.
    /// </summary>
    AppointmentsState RollDay(OrderBoard board, long now)
    {
      AppointmentsState st = board.State.Appointments;
      if (st == null) board.State.Appointments = st = new AppointmentsState();
      int today = (int)(now / GameClock.SecondsPerDay) + 1;
      if (st.BondDay == today) return st;
      if (st.BondDay > 0 && st.BondDay < today && BondSink != null)
      {
        int gain = Rules.Appointments.CleanDayBond(st.DeliveriesToday, st.NoShowsToday);
        if (gain != 0) BondSink.AddBond(gain);
      }
      if (st.BondDay < today)
      {
        st.BondDay = today;
        st.BondLossToday = st.DeliveriesToday = st.NoShowsToday = 0;
      }
      if (st.CoverDay != today) { st.CoverDay = today; st.CoversToday = 0; }
      return st;
    }

    /// <summary>
    /// M2a §3.4 / §4.5 phone action: decline a live order. Notice runs to OpenAt for an evening-before order
    /// (texted before its window opened, PlacedAt &lt; OpenAt) and to DueAt otherwise; ≥ declineNoticeGameMin
    /// gives declineLoss (−2), less gives lateDeclineLoss (−6), through ApplyLoss (snitch/leave apply). The
    /// order closes with cue "declined". No streak change, no idle-clock reset. Invalid with the flag off.
    /// </summary>
    public DealResult Decline(int orderId, long now, EventQueue events = null)
    {
      AppointmentRules ap = Rules.Appointments;
      OrderBoard board = Board;
      if (ap == null || board == null) return new DealResult(DealOutcome.Invalid, orderId, null, 0, 0);
      Order o = board.Find(orderId);
      if (!OrderBoard.IsLive(o, now)) return new DealResult(DealOutcome.NoSuchOrder, orderId, o?.CustomerId, 0, 0);
      RegularDef d = Rules.Def(o.CustomerId);
      if (d == null) return new DealResult(DealOutcome.Invalid, orderId, o.CustomerId, 0, 0);
      RegularState s = GetOrAdd(d.Id);
      int before = s.Trust;
      int delta = ap.DeclineDelta(o.OpenAt, o.DueAt, o.PlacedAt < o.OpenAt, now);
      board.RemoveOrder(o, OrderBoard.CueDeclined, events);
      events?.Push(SimEvent.TextMsg(-1, d.Id, d.TextPrefix + ".declined"));
      bool snitched = ApplyLoss(d, delta, now, board, events);
      return new DealResult(DealOutcome.Declined, o.Id, o.CustomerId, 0, 0, s.Trust - before, snitched);
    }

    /// <summary>True when Dex would cover an order now (§3.7: sink set, enabled, Bond ≥ minBond, under
    /// perGameDay covers today, Dex selling bags). For the phone's reason text.</summary>
    public bool CanDexCover(long now)
    {
      AppointmentRules ap = Rules.Appointments;
      if (ap == null || BondSink == null || Board == null) return false;
      AppointmentsState st = RollDay(Board, now);
      return ap.CanCover(BondSink.Bond, st.CoversToday, !BondSink.SellingBags);
    }

    /// <summary>
    /// M2a §3.7 / §4.8 phone action: Dex covers a live order. No packs are taken; the player earns
    /// round(payShare × V) (V = packs × pack price at the regular's tier rate, as Deliver computes it);
    /// trust is unchanged; the streak resets; Bond += bondCost; one more cover today. The order closes with cue
    /// "covered" and Dex texts "dex.cover.ok". When Dex will not cover, nothing changes, Dex texts
    /// "dex.cover.no" and the outcome is Invalid.
    /// </summary>
    public DealResult DexCover(int orderId, long now, EconomyRules econ, Wallet wallet, EventQueue events = null)
    {
      AppointmentRules ap = Rules.Appointments;
      OrderBoard board = Board;
      if (ap == null || board == null || econ == null || wallet == null) return new DealResult(DealOutcome.Invalid, orderId, null, 0, 0);
      Order o = board.Find(orderId);
      if (!OrderBoard.IsLive(o, now)) return new DealResult(DealOutcome.NoSuchOrder, orderId, o?.CustomerId, 0, 0);
      RegularDef d = Rules.Def(o.CustomerId);
      if (d == null) return new DealResult(DealOutcome.Invalid, orderId, o.CustomerId, 0, 0);
      if (!CanDexCover(now))
      {
        events?.Push(SimEvent.TextMsg(-1, "dex", "dex.cover.no"));
        return new DealResult(DealOutcome.Invalid, orderId, o.CustomerId, 0, 0);
      }
      RegularState s = GetOrAdd(d.Id);
      long value = o.Packs * Prices.PackPrice(econ, o.ProductId, o.MinMix, EconomyRules.FullPpm, Rules.Trust.PriceMulBpOf(s.Trust));
      long pay = ap.DexCoverPay(value);
      if (pay > 0 && wallet.Earn(pay) != MoneyResult.Ok) return new DealResult(DealOutcome.Invalid, orderId, o.CustomerId, 0, 0);
      AppointmentsState st = RollDay(board, now);
      st.CoversToday++;
      BondSink.AddBond(ap.DexCoverBondCost);
      s.NoShowStreak = 0;
      s.IdleSinceSec = now;
      s.IdlePenalties = 0;
      board.RemoveOrder(o, OrderBoard.CueCovered, events);
      events?.Push(SimEvent.TextMsg(-1, "dex", "dex.cover.ok"));
      return new DealResult(DealOutcome.Covered, o.Id, o.CustomerId, pay, 0);
    }

    /// <summary>Applies a trust loss: tier-down texts, the snitch roll when Tr ends below 20, leaving at 0
    /// (the regular's open order closes). Returns true when they snitched.</summary>
    bool ApplyLoss(RegularDef d, int delta, long now, OrderBoard board, EventQueue events)
    {
      RegularState s = GetOrAdd(d.Id);
      TrustRules t = Rules.Trust;
      int before = s.Trust;
      s.Trust = t.Clamp(before + delta);
      bool snitched = false;
      if (s.Trust < t.SnitchBelowTrust)
      {
        int p = t.SnitchChanceBp(s.Trust, d.Snitchy);
        if (_rng.NextUInt(EconomyRules.BasisPoints) < (uint)p)
        {
          snitched = true;
          events?.Push(new SimEvent(SimEventKind.Note, -1, d.Id, "note.snitch", CueSnitch, t.SnitchKnownFloorBp));
          events?.Push(SimEvent.TextMsg(-1, d.Id, d.TextPrefix + ".snitch"));
        }
      }
      if (s.Trust <= t.LeaveAt)
      {
        s.Left = true;
        s.LeftAtSec = now;
        board?.RemoveOrdersOf(d.Id, CueLeft, events);
        events?.Push(SimEvent.TextMsg(-1, d.Id, d.TextPrefix + ".leave"));
      }
      else if (t.TierIndex(s.Trust) < t.TierIndex(before))
      {
        events?.Push(SimEvent.TextMsg(-1, d.Id, d.TextPrefix + (s.Trust < t.SnitchBelowTrust ? ".cold" : ".trustDown")));
      }
      return snitched;
    }

    /// <summary>True when the state could have come from these rules (save validator).</summary>
    public static bool IsValid(RegularsState st, RegularsRules r)
    {
      if (st == null || st.List == null) return false;
      for (int i = 0; i < st.List.Count; i++)
      {
        RegularState s = st.List[i];
        if (s == null || s.Id == null || s.Trust < 0 || s.IdlePenalties < 0 || s.WinBacks < 0 || s.ConversionSales < 0) return false;
        if (s.NoShowStreak < 0 || s.BreakUntilSec < 0 || s.LastForgiveDay < 0) return false;
        if (r != null && s.Trust > r.Trust.Max) return false;
        if (i > 0 && string.CompareOrdinal(st.List[i - 1].Id, s.Id) >= 0) return false;
      }
      return true;
    }
  }
}
