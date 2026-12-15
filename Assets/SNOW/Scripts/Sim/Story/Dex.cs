// Snow.Sim story (M1-03): Dex — the opening front, payback, the soft deadline (lost supply, vig, take
// cut), the mercy front and Bond. GAME_PLAN 4.2 (Bond), 4.3 beats 3/12, 7.4; data: dex.json.
// Inputs: docs/studio/wave3/M1-03-inputs.md (mercy net worth excludes clean cash; one mercy front per
// limits day while clean >= $130), M1-01 review (G14: any repayment unlocks; A5/A6).
// No strikes, no game over: nothing here ends a run. Money is whole dollars (long), rates basis points.
// Product stays abstract: a "bag" is pre-packed six-packs of a product id.
using System;
using System.Collections.Generic;

namespace Snow.Sim.Story
{
  /// <summary>Dex's saveable state. GameState needs one field for it (owned by GameState's owner):
  /// <c>public Snow.Sim.Story.DexState Dex = new Snow.Sim.Story.DexState();</c></summary>
  [Serializable]
  public sealed class DexState
  {
    /// <summary>The opening front (beat 3) was handed over.</summary>
    public bool FrontGiven;
    /// <summary>Dollars owed to Dex now (0 = square). Never above the mercy cap.</summary>
    public long Owed;
    /// <summary>The part of Owed that is the opening tab ($150 plus vig). Payments go here first; the deadline
    /// and vig look only at this part (systems-designer rulings, D1).</summary>
    public long OpeningOwed;
    /// <summary>Dollars paid to Dex over the run (payments and take-cut shares).</summary>
    public long PaidTotal;
    /// <summary>Hidden Bond 0-100 (GAME_PLAN 4.2), start 50. Tracked in M1, read from M2.</summary>
    public int Bond = 50;

    /// <summary>Absolute game seconds: when the opening front was handed over / is due.</summary>
    public long FrontAt, DueAt;
    public bool Remind50Sent, Remind90Sent;
    /// <summary>The deadline passed with money owed and the tab is not square yet (bags locked).</summary>
    public bool Late;
    /// <summary>Late was ever set (for "repaid on time").</summary>
    public bool WasLate;
    /// <summary>06:00 resets seen since the deadline (vig count; take cut from the 2nd).</summary>
    public int ResetsSinceDue;

    /// <summary>The whole tab first reached 0 after the opening front (stage gate, unlocks). Late counts too.</summary>
    public bool FirstFrontRepaid;
    /// <summary>The opening tab was paid off before the deadline (Bond +10), even with mercy debt left (D1).</summary>
    public bool RepaidOnTime;

    /// <summary>Mercy fronts taken (the opening front is not one).</summary>
    public int MercyCount;
    /// <summary>Limits day (06:00 rollover) of the last mercy front; 0 = none.</summary>
    public int LastMercyLimitsDay;
  }

  /// <summary>Why a Dex action did or did not happen.</summary>
  public enum DexResult
  {
    Ok,
    /// <summary>Outside Dex's hours (07:00-23:00).</summary>
    Away,
    /// <summary>The opening front was already given / not given yet.</summary>
    AlreadyGiven,
    NotYet,
    /// <summary>Not enough pack room for the fronted packs.</summary>
    BagFull,
    /// <summary>Nothing owed.</summary>
    NothingOwed,
    /// <summary>No dirty cash to pay with (bags and Dex take dirty only, GAME_PLAN 7.1).</summary>
    NoCash,
    InvalidAmount,
    /// <summary>Mercy front: net worth is at or above the line.</summary>
    NotBroke,
    /// <summary>Mercy front: the player still holds product (carried or stashed).</summary>
    HasProduct,
    /// <summary>Mercy front: clean ≥ the limit line and one was already taken this limits day.</summary>
    LimitToday,
    /// <summary>Shop: bags are not unlocked yet, or locked while late.</summary>
    ShopLocked,
    UnknownProduct,
    /// <summary>Pay: Dex takes nothing before Day 2 13:00 (M1-24 ruling, dex.front.paybackFrom*).</summary>
    TooEarly,
  }

  public readonly struct DexPayResult
  {
    public readonly DexResult Result;
    public readonly long Paid, OwedAfter;
    /// <summary>This payment squared the tab for the first time (beat 12: unlocks, autosave).</summary>
    public readonly bool FirstRepaid;
    public DexPayResult(DexResult r, long paid, long owedAfter, bool firstRepaid) { Result = r; Paid = paid; OwedAfter = owedAfter; FirstRepaid = firstRepaid; }
    public bool Ok => Result == DexResult.Ok;
  }

  /// <summary>dex.json numbers. Defaults equal the data so a missing key never changes behaviour.</summary>
  public sealed class DexRules
  {
    public int OpenMinute = 7 * 60, CloseMinute = 23 * 60;
    public int ResetMinute = 6 * 60;

    public string FrontProduct = "street_cut";
    public int FrontPacks = 4, FrontMix = 3;
    public long FrontOwed = 150;
    public int DueDay = 2, DueMinute = 22 * 60;
    public int Remind1Bp = 5000, Remind2Bp = 9000;
    public bool PartialPayments = true;
    /// <summary>M1-24 ruling: no payment (full or partial) before this game day and minute.</summary>
    public int PaybackFromDay = 2, PaybackFromMinute = 13 * 60;
    /// <summary>M1-24 ruling (shop.streetCutOpensOn = front_received): this product's bags are on sale from the
    /// front on; every other product waits for the first repayment. Null = all wait.</summary>
    public string EarlyBagProduct = "street_cut";

    public bool LateStopsBagSales = true;
    public int LateBond = -10;
    public long VigPerReset = 25, VigOwedCap = 225;
    public int TakeCutFromReset = 2;
    public int TakeCutBp = 5000;

    public int OnTimeBond = 10;
    public readonly List<string> Unlocks = new List<string> { "beach_powder", "brenda", "old_walt", "lefty" };
    /// <summary>World flag set on the first repayment (the unlock rule id the defs use).</summary>
    public string RepaidFlag = "dex_repaid";

    public long MercyNetWorthBelow = 130;
    public bool MercyCountsClean;
    public bool MercyRequiresNoProduct = true;
    public string MercyProduct = "street_cut";
    public int MercyPacks = 4, MercyMix = 3;
    public long MercyOwedAdd = 150, MercyOwedCap = 450;
    public int MercyBondLossFromNth = 2, MercyBondLoss = -5;
    /// <summary>While clean cash ≥ this, one mercy front per limits day (economy-designer A5).
    /// Data key dex.mercyFront.oncePerDayWhenCleanAtLeast; code default 130 until systems-designer adds it.</summary>
    public long MercyOncePerDayCleanAtLeast = 130;

    public int BondStart = 50, BondMin = 0, BondMax = 100;

    public static DexRules FromDefs(GameDefs defs)
    {
      var r = new DexRules();
      if (defs == null) return r;
      Tuning t = defs.Data;
      r.ResetMinute = defs.Clock.ResetMinute;
      r.OpenMinute = t.ClockMinutes("dex.availability.from", r.OpenMinute);
      r.CloseMinute = t.ClockMinutes("dex.availability.to", r.CloseMinute);

      r.FrontProduct = t.String("dex.front.product", r.FrontProduct);
      r.FrontPacks = t.Int("dex.front.prePackedPacks", r.FrontPacks);
      r.FrontMix = t.Int("dex.front.prePackedMix", r.FrontMix);
      r.FrontOwed = t.Long("dex.front.owed", r.FrontOwed);
      r.DueDay = t.Int("dex.front.dueDay", r.DueDay);
      r.DueMinute = t.ClockMinutes("dex.front.dueTime", r.DueMinute);
      r.Remind1Bp = ToBp(t.Double("dex.front.reminderAtFrac.0", r.Remind1Bp / 10000.0));
      r.Remind2Bp = ToBp(t.Double("dex.front.reminderAtFrac.1", r.Remind2Bp / 10000.0));
      r.PartialPayments = t.Bool("dex.front.partialPayments", r.PartialPayments);
      r.PaybackFromDay = t.Int("dex.front.paybackFromDay", r.PaybackFromDay);
      r.PaybackFromMinute = t.ClockMinutes("dex.front.paybackFromTime", r.PaybackFromMinute);
      r.EarlyBagProduct = t.String("dex.shop.streetCutOpensOn", "front_received") == "front_received" ? "street_cut" : null;

      r.LateStopsBagSales = t.Bool("dex.late.atDeadlineStopsBagSales", r.LateStopsBagSales);
      r.LateBond = t.Int("dex.late.atDeadlineBond", r.LateBond);
      r.VigPerReset = t.Long("dex.late.vigPerReset", r.VigPerReset);
      r.VigOwedCap = t.Long("dex.late.vigOwedCap", r.VigOwedCap);
      r.TakeCutFromReset = t.Int("dex.late.takeCutFromReset", r.TakeCutFromReset);
      r.TakeCutBp = ToBp(t.Double("dex.late.takeCutFrac", r.TakeCutBp / 10000.0));

      r.OnTimeBond = t.Int("dex.repaid.onTimeBond", r.OnTimeBond);
      List<string> unlocks = t.StringList("dex.repaid.unlocks");
      if (unlocks.Count > 0) { r.Unlocks.Clear(); r.Unlocks.AddRange(unlocks); }

      r.MercyNetWorthBelow = t.Long("dex.mercyFront.netWorthBelow", r.MercyNetWorthBelow);
      r.MercyCountsClean = t.Bool("dex.mercyFront.netWorthCountsClean", r.MercyCountsClean);
      r.MercyRequiresNoProduct = t.Bool("dex.mercyFront.requiresNoProduct", r.MercyRequiresNoProduct);
      r.MercyProduct = t.String("dex.mercyFront.product", r.MercyProduct);
      r.MercyPacks = t.Int("dex.mercyFront.prePackedPacks", r.MercyPacks);
      r.MercyMix = t.Int("dex.mercyFront.prePackedMix", r.MercyMix);
      r.MercyOwedAdd = t.Long("dex.mercyFront.owedAdd", r.MercyOwedAdd);
      r.MercyOwedCap = t.Long("dex.mercyFront.owedCap", r.MercyOwedCap);
      r.MercyBondLossFromNth = t.Int("dex.mercyFront.bondLossFromNth", r.MercyBondLossFromNth);
      r.MercyBondLoss = t.Int("dex.mercyFront.bondLoss", r.MercyBondLoss);
      r.MercyOncePerDayCleanAtLeast = t.Long("dex.mercyFront.oncePerDayWhenCleanAtLeast", r.MercyOncePerDayCleanAtLeast);

      r.BondStart = t.Int("dex.bond.start", r.BondStart);
      r.BondMin = t.Int("dex.bond.min", r.BondMin);
      r.BondMax = t.Int("dex.bond.max", r.BondMax);
      return r;
    }

    static int ToBp(double frac)
    {
      if (double.IsNaN(frac) || frac < 0) return 0;
      if (frac > 1) return 10000;
      return (int)Math.Round(frac * 10000);
    }

    /// <summary>Limits day for a clock time (day number rolling over at ResetMinute).</summary>
    public int LimitsDayAt(long totalSeconds)
    {
      long shifted = totalSeconds - (long)ResetMinute * GameClock.SecondsPerMinute;
      long day = shifted >= 0 ? shifted / GameClock.SecondsPerDay : -((-shifted + GameClock.SecondsPerDay - 1) / GameClock.SecondsPerDay);
      return (int)(day + 1);
    }

    /// <summary>Number of ResetMinute instants t with from &lt; t ≤ to.</summary>
    public long ResetsBetween(long from, long to)
    {
      if (to <= from) return 0;
      long resetSec = (long)ResetMinute * GameClock.SecondsPerMinute;
      long dayStart = from - Mod(from, GameClock.SecondsPerDay);
      long first = dayStart + resetSec;
      if (first <= from) first += GameClock.SecondsPerDay;
      return to < first ? 0 : (to - first) / GameClock.SecondsPerDay + 1;
    }

    static long Mod(long a, long m) { long r = a % m; return r < 0 ? r + m : r; }
  }

  /// <summary>
  /// Rules over one <see cref="DexState"/>. Holds no game state. Location (the motel lot) is the Runtime's
  /// job; this checks hours only. Events carry string ids (dex.*, note.dex.*) and whole-dollar values.
  /// </summary>
  public sealed class Dex : IBondSink
  {
    public readonly DexState State;
    public readonly DexRules Rules;
    public readonly EconomyRules Econ;
    readonly int _player;

    public Dex(DexState state, DexRules rules, EconomyRules econ, int playerIndex = 0)
    {
      State = state ?? throw new ArgumentNullException(nameof(state));
      Rules = rules ?? throw new ArgumentNullException(nameof(rules));
      Econ = econ ?? throw new ArgumentNullException(nameof(econ));
      _player = playerIndex;
    }

    /// <summary>A fresh state with Bond at the data's start value.</summary>
    public static DexState NewState(DexRules rules) => new DexState { Bond = rules != null ? rules.BondStart : 50 };

    // ---- queries ----------------------------------------------------------------------------------

    /// <summary>Dex is at the motel lot (07:00-23:00). By phone he only says "come by".</summary>
    public bool IsAvailable(GameClock clock) => clock != null && clock.IsBetween(Rules.OpenMinute, Rules.CloseMinute);

    /// <summary>Street sales pay Dex 50% until square (from the 2nd 06:00 after the deadline).</summary>
    public bool TakeCutActive => State.Late && State.Owed > 0 && State.ResetsSinceDue >= Rules.TakeCutFromReset;

    /// <summary>Dex sells some bag: Street Cut from the front on (M1-24), every product after the first repayment;
    /// none while late (lost supply).</summary>
    public bool ShopOpen => (State.FirstFrontRepaid || EarlyBagsOpen) && !(Rules.LateStopsBagSales && State.Late);

    bool EarlyBagsOpen => Rules.EarlyBagProduct != null && State.FrontGiven;

    /// <summary>Dex sells this product's bags now (hours aside).</summary>
    public bool SellsBag(string productId) =>
      ShopOpen && (State.FirstFrontRepaid || (EarlyBagsOpen && productId == Rules.EarlyBagProduct));

    /// <summary>Dex takes payments from Day 2 13:00 (M1-24 ruling, data).</summary>
    public bool TakesPayment(GameClock clock) =>
      clock != null && clock.TotalSeconds >= GameClock.AbsoluteSeconds(Rules.PaybackFromDay, Rules.PaybackFromMinute);

    /// <summary>Dex's line when a payment is refused as too early (Note from "dex", Value = minute of day).</summary>
    public const string TooEarlyNoteId = "dex.pay.tooEarly";

    /// <summary>Feeds Regulars.SupplyAvailable together with "player holds product".</summary>
    public bool IsSelling(GameClock clock) => ShopOpen && IsAvailable(clock);

    /// <summary>Mercy net worth: dirty (+ clean only if the data says so) + floor(wholesale of carried and
    /// stashed product). Wholesale per special can = bagCost / cansPerBag, summed, floored once.</summary>
    public long MercyNetWorth(WalletState wallet, InventoryState bag, IReadOnlyList<StashState> stashes)
    {
      // decimal: dirty + clean can't overflow (security review S3-b; a loaded long.MaxValue wallet stays huge).
      decimal cash = wallet == null ? 0m : (decimal)wallet.Dirty + (Rules.MercyCountsClean ? wallet.Clean : 0L);
      decimal wholesale = 0;
      if (bag != null) wholesale += Wholesale(bag.Packs, bag.LooseCans);
      if (stashes != null) foreach (var s in stashes) if (s != null && s.Owned) wholesale += Wholesale(s.Packs, s.LooseCans);
      decimal total = cash + decimal.Floor(wholesale);
      return total >= long.MaxValue ? long.MaxValue : total <= long.MinValue ? long.MinValue : (long)total;
    }

    decimal Wholesale(List<PackStack> packs, List<CanStack> cans)
    {
      decimal sum = 0;
      if (packs != null) foreach (var p in packs) sum += CanWholesale(p.ProductId) * Math.Max(0, p.Mix) * Math.Max(0, p.Count);
      if (cans != null) foreach (var c in cans) sum += CanWholesale(c.ProductId) * Math.Max(0, c.Count);
      return sum;
    }

    decimal CanWholesale(string productId)
    {
      ProductEconomy p = Econ.Product(productId);
      return p != null && p.CanBuyBag ? (decimal)p.BagCost / p.CansPerBag : 0;
    }

    /// <summary>Product carried (loose cans or a pack with mix &gt; 0) or in an owned stash.</summary>
    public static bool HoldsProduct(InventoryState bag, IReadOnlyList<StashState> stashes)
    {
      if (bag != null && (Stacks.Count(bag.LooseCans) > 0 || Stacks.AnyProductPack(bag.Packs))) return true;
      if (stashes != null)
        foreach (var s in stashes)
          if (s != null && s.Owned && (Stacks.Count(s.LooseCans) > 0 || Stacks.AnyProductPack(s.Packs))) return true;
      return false;
    }

    /// <summary>
    /// Would Dex front a mercy bag now (ignoring his hours)? Needs the opening front given, net worth under
    /// the line and no product held; while clean ≥ the limit line, one per limits day. Ok = offered.
    /// </summary>
    public DexResult MercyEligibility(WalletState wallet, InventoryState bag, IReadOnlyList<StashState> stashes, long now)
    {
      if (!State.FrontGiven) return DexResult.NotYet;
      if (Rules.MercyRequiresNoProduct && HoldsProduct(bag, stashes)) return DexResult.HasProduct;
      if (MercyNetWorth(wallet, bag, stashes) >= Rules.MercyNetWorthBelow) return DexResult.NotBroke;
      long clean = wallet?.Clean ?? 0;
      if (clean >= Rules.MercyOncePerDayCleanAtLeast && State.LastMercyLimitsDay == Rules.LimitsDayAt(now))
        return DexResult.LimitToday;
      return DexResult.Ok;
    }

    // ---- actions ----------------------------------------------------------------------------------

    /// <summary>Beat 3: the opening front. Puts the pre-packed packs in the bag, sets the tab and the
    /// deadline (dueDay at dueTime, never sooner than the next day). Autosave trigger for the caller.</summary>
    public DexResult GiveFront(Inventory bag, GameClock clock, EventQueue events = null)
    {
      if (bag == null || clock == null) return DexResult.InvalidAmount;
      if (State.FrontGiven) return DexResult.AlreadyGiven;
      if (bag.PackRoom < Rules.FrontPacks) return DexResult.BagFull;
      for (int i = 0; i < Rules.FrontPacks; i++) bag.TryAdd(new PackItem(Rules.FrontProduct, Rules.FrontMix));
      long now = clock.TotalSeconds;
      State.FrontGiven = true;
      State.Owed = State.OpeningOwed = Math.Min(Rules.FrontOwed, Rules.MercyOwedCap);
      State.FrontAt = now;
      State.DueAt = GameClock.AbsoluteSeconds(Math.Max(Rules.DueDay, clock.Day + 1), Rules.DueMinute);
      State.Remind50Sent = State.Remind90Sent = false;
      events?.Push(new SimEvent(SimEventKind.Note, _player, "dex", "note.dex.front", value: ToInt(State.Owed), count: Rules.FrontPacks));
      return DexResult.Ok;
    }

    /// <summary>Pay Dex from dirty cash: min(amount, owed, dirty). Partial payments allowed (data). Squaring
    /// the tab the first time unlocks Beach Powder bags, Brenda, Walt and Lefty (on time or late, G14) and
    /// sets the repaid world flag; on time also gives Bond +10.</summary>
    public DexPayResult Pay(Wallet wallet, long amount, GameClock clock, WorldState world = null, EventQueue events = null)
    {
      if (wallet == null || clock == null || amount <= 0) return new DexPayResult(DexResult.InvalidAmount, 0, State.Owed, false);
      if (!IsAvailable(clock)) return new DexPayResult(DexResult.Away, 0, State.Owed, false);
      if (State.Owed <= 0) return new DexPayResult(DexResult.NothingOwed, 0, 0, false);
      if (!TakesPayment(clock))
      {
        events?.Push(new SimEvent(SimEventKind.Note, _player, "dex", TooEarlyNoteId, value: Rules.PaybackFromMinute));
        return new DexPayResult(DexResult.TooEarly, 0, State.Owed, false);
      }
      long now = clock.TotalSeconds;
      Advance(now, events); // F2: a payment after the deadline with no Tick between still applies it first
      long pay = Math.Min(Math.Min(amount, State.Owed), wallet.Dirty);
      if (pay <= 0) return new DexPayResult(DexResult.NoCash, 0, State.Owed, false);
      if (!Rules.PartialPayments && pay < State.Owed) return new DexPayResult(DexResult.NoCash, 0, State.Owed, false);
      if (wallet.TrySpend(pay) != MoneyResult.Ok) return new DexPayResult(DexResult.NoCash, 0, State.Owed, false);
      bool first = ApplyPayment(pay, now, world, events);
      return new DexPayResult(DexResult.Ok, pay, State.Owed, first);
    }

    /// <summary>Takes <paramref name="amount"/> (≤ Owed) off the tab, opening part first. Paying the opening tab
    /// off before the deadline is "on time" (Bond +10) even with mercy debt left (D1). Returns true when this
    /// squared the whole tab for the first time.</summary>
    bool ApplyPayment(long amount, long now, WorldState world, EventQueue events)
    {
      long toOpening = Math.Min(amount, State.OpeningOwed);
      State.OpeningOwed -= toOpening;
      State.Owed -= amount;
      State.PaidTotal += amount;
      if (toOpening > 0 && State.OpeningOwed == 0 && !State.WasLate && !State.RepaidOnTime && now < State.DueAt)
      {
        State.RepaidOnTime = true;
        AddBond(Rules.OnTimeBond);
      }
      return State.Owed == 0 && OnSquare(world, events);
    }

    /// <summary>A street sale while the take cut is on: Dex's share = floor(price × 50%), at most what is
    /// owed. Returns Dex's share (0 when no cut); the caller banks price − share. May square the tab.</summary>
    public long TakeStreetCut(long salePrice, long now, WorldState world = null, EventQueue events = null)
    {
      if (salePrice <= 0) return 0;
      Advance(now, events);
      if (!TakeCutActive) return 0;
      long share = Math.Min(Prices.MulBpFloor(salePrice, Rules.TakeCutBp), State.Owed);
      if (share <= 0) return 0;
      ApplyPayment(share, now, world, events);
      return share;
    }

    /// <summary>Mercy front (no softlock, ever): another pre-packed bag for +$150 on the tab, owed capped at
    /// $450 (past the cap the bag is free). Bond −5 from the 2nd mercy front on. Needs Dex's hours.</summary>
    public DexResult TakeMercyFront(Wallet wallet, Inventory bag, IReadOnlyList<StashState> stashes, GameClock clock, EventQueue events = null)
    {
      if (wallet == null || bag == null || clock == null) return DexResult.InvalidAmount;
      if (!IsAvailable(clock)) return DexResult.Away;
      long now = clock.TotalSeconds;
      Advance(now, events);
      DexResult ok = MercyEligibility(wallet.State, bag.State, stashes, now);
      if (ok != DexResult.Ok) return ok;
      if (bag.PackRoom < Rules.MercyPacks) return DexResult.BagFull;
      for (int i = 0; i < Rules.MercyPacks; i++) bag.TryAdd(new PackItem(Rules.MercyProduct, Rules.MercyMix));
      long room = Math.Max(0, Rules.MercyOwedCap - State.Owed);
      long add = Math.Min(Rules.MercyOwedAdd, room);
      State.Owed += add;
      State.MercyCount++;
      State.LastMercyLimitsDay = Rules.LimitsDayAt(now);
      if (State.MercyCount >= Rules.MercyBondLossFromNth) AddBond(Rules.MercyBondLoss);
      string text = add <= 0 ? "dex.mercy.cap" : State.MercyCount <= 1 ? "dex.mercy.01" : State.MercyCount == 2 ? "dex.mercy.02" : "dex.mercy.03";
      events?.Push(new SimEvent(SimEventKind.Text, _player, "dex", text, value: ToInt(add)));
      return DexResult.Ok;
    }

    /// <summary>Buys one bag from Dex with dirty cash (Street Cut from the front on, others after the first
    /// repayment; not while late; in hours).
    /// Puts the bag's cans into the bag as loose cans. Price = the product's wholesale bag cost.</summary>
    public DexResult BuyBag(string productId, Wallet wallet, Inventory bag, GameClock clock, EventQueue events = null)
    {
      if (wallet == null || bag == null || clock == null) return DexResult.InvalidAmount;
      if (!IsAvailable(clock)) return DexResult.Away;
      Advance(clock.TotalSeconds, events);
      ProductEconomy p = Econ.Product(productId);
      if (p == null || !p.CanBuyBag) return DexResult.UnknownProduct;
      if (!SellsBag(productId)) return DexResult.ShopLocked;
      if (!bag.CanAddCans(p.CansPerBag)) return DexResult.BagFull;
      // F1: dirty only, whatever the wallet's mode (a legacy wallet would take the shortfall from clean).
      if (wallet.Dirty < p.BagCost || wallet.TrySpend(p.BagCost) != MoneyResult.Ok) return DexResult.NoCash;
      bag.TryAddCans(productId, p.CansPerBag);
      events?.Push(new SimEvent(SimEventKind.ItemBought, _player, "dex", cue: productId, value: ToInt(p.BagCost)));
      return DexResult.Ok;
    }

    /// <summary>Clock-driven rules; safe after any time skip (counts are from absolute seconds): reminders at
    /// 50% / 90% of the time left, the deadline (bags locked, Bond −10), vig +$25 per 06:00 after it (owed
    /// capped $225 for vig), take cut from the 2nd 06:00 after. Pay, the cut, mercy and the shop run the same
    /// catch-up first, so the outcome never depends on whether Tick ran in between (F2).</summary>
    public void Tick(GameClock clock, EventQueue events = null)
    {
      if (clock != null) Advance(clock.TotalSeconds, events);
    }

    /// <summary>The one deadline boundary: at or after DueAt is past due (22:00:00 counts as late).</summary>
    public bool IsPastDue(long now) => State.FrontGiven && now >= State.DueAt;

    void Advance(long now, EventQueue events)
    {
      if (!State.FrontGiven || State.FirstFrontRepaid) return;
      long span = Math.Max(0, State.DueAt - State.FrontAt);
      bool openingDue = State.OpeningOwed > 0;
      if (openingDue && !State.Remind50Sent && now >= State.FrontAt + span * Rules.Remind1Bp / 10000 && !IsPastDue(now))
      {
        State.Remind50Sent = true;
        events?.Push(new SimEvent(SimEventKind.Text, _player, "dex", "dex.debt.remind50", value: ToInt(State.OpeningOwed)));
      }
      if (openingDue && !State.Remind90Sent && now >= State.FrontAt + span * Rules.Remind2Bp / 10000 && !IsPastDue(now))
      {
        State.Remind50Sent = State.Remind90Sent = true;
        events?.Push(new SimEvent(SimEventKind.Text, _player, "dex", "dex.debt.remind90", value: Rules.DueMinute));
      }
      if (!IsPastDue(now)) return;
      if (!State.WasLate)
      {
        if (!openingDue) return; // opening tab paid by the deadline: on time, no deadline rules (D1)
        State.Late = State.WasLate = true;
        State.Remind50Sent = State.Remind90Sent = true;
        AddBond(Rules.LateBond);
        events?.Push(new SimEvent(SimEventKind.Text, _player, "dex", "dex.debt.late", value: ToInt(State.Owed)));
      }
      if (!State.Late) return;
      long resets = Rules.ResetsBetween(State.DueAt, now);
      while (State.ResetsSinceDue < resets && State.Owed > 0)
      {
        State.ResetsSinceDue++;
        // Vig only on the opening tab (mercy debt carries none), capped against the whole tab at $225.
        if (State.OpeningOwed > 0 && State.Owed < Rules.VigOwedCap)
        {
          long vig = Math.Min(Rules.VigPerReset, Rules.VigOwedCap - State.Owed);
          State.Owed += vig;
          State.OpeningOwed += vig;
          events?.Push(new SimEvent(SimEventKind.Text, _player, "dex", "dex.debt.vig", value: ToInt(vig)));
        }
        if (State.ResetsSinceDue == Rules.TakeCutFromReset)
          events?.Push(new SimEvent(SimEventKind.Text, _player, "dex", "dex.debt.cut", value: Rules.TakeCutBp));
      }
    }

    // ---- helpers ----------------------------------------------------------------------------------

    /// <summary>IBondSink (M2a §3.7): Dex's Bond.</summary>
    public int Bond => State.Bond;

    /// <summary>IBondSink (M2a §3.7): false only in the "no bags until paid" state (late with bag sales stopped).</summary>
    public bool SellingBags => !(Rules.LateStopsBagSales && State.Late);

    /// <summary>Bond += delta, clamped to min..max.</summary>
    public void AddBond(int delta)
    {
      long b = (long)State.Bond + delta;
      State.Bond = (int)Math.Max(Rules.BondMin, Math.Min(Rules.BondMax, b));
    }

    bool OnSquare(WorldState world, EventQueue events)
    {
      bool wasLate = State.Late;
      State.Late = false;
      if (wasLate) events?.Push(SimEvent.TextMsg(_player, "dex", "dex.debt.square"));
      if (State.FirstFrontRepaid) return false;
      State.FirstFrontRepaid = true;
      world?.SetFlag(Rules.RepaidFlag);
      events?.Push(SimEvent.Note(_player, "note.dex.paid"));
      return true;
    }

    static int ToInt(long v) => v > int.MaxValue ? int.MaxValue : v < int.MinValue ? int.MinValue : (int)v;

    /// <summary>True when the state could have come from these rules (save validator).</summary>
    public static bool IsValid(DexState s, DexRules r)
    {
      if (s == null || r == null) return false;
      if (s.Owed < 0 || s.Owed > r.MercyOwedCap || s.PaidTotal < 0 || s.MercyCount < 0 || s.ResetsSinceDue < 0) return false;
      if (s.Bond < r.BondMin || s.Bond > r.BondMax) return false;
      if (!s.FrontGiven && (s.Owed != 0 || s.FirstFrontRepaid || s.Late)) return false;
      if (s.FrontGiven && s.DueAt < s.FrontAt) return false;
      if (s.OpeningOwed < 0 || s.OpeningOwed > s.Owed) return false;
      if (s.RepaidOnTime && (s.WasLate || s.OpeningOwed != 0)) return false;
      return true;
    }
  }
}
