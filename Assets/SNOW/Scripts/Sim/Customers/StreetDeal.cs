// Snow.Sim customers (M1-06): one street sale panel (GAME_PLAN 8.1, D18).
// Ask in $5 steps against P0 (the M1 pack price at Deal 1.0, with zone saturation and any risky-zone
// bonus). p_accept = 1 / (1 + exp(k (r - (r50 + offset)))), r = ask / P0; above maxRatio always refused.
// A haggler's refusal counters at P0 (0.85 + 0.2u). Patience 3 rounds; 2 refusals and they walk.
// A robber grabs one pack and runs; a caller refuses, dials for 3 s (talk-down $10) and a completed call
// sends the nearest cop to investigate via PoliceRules.CallerInvestigate (never a star).
// All rolls use the street RNG stream.
using System;
using Snow.Sim.Police;
using Snow.Sim.Story;

namespace Snow.Sim.Customers
{
  /// <summary>Where a sale panel stands. Append only.</summary>
  public enum StreetDealPhase { Open, Countered, Sold, Walked, Robbed, Dialing, Called, TalkedDown }

  /// <summary>Why a panel closed as walked (for barks/notes).</summary>
  public enum WalkReason { None, Refusals, Patience, TooHigh, PlayerLeft, SearchStarted, Stars, Damage, OutOfReach }

  /// <summary>State of one open sale panel (not saved: panels close on save, GAME_PLAN 6.2).</summary>
  public sealed class StreetDealState
  {
    public StreetCustomer Customer;
    public string ProductId;
    public int Mix;
    public string ZoneId;
    /// <summary>Pack price at Deal 1.0 (whole dollars).</summary>
    public long P0;
    public int Rounds, Refusals;
    public long Counter;
    /// <summary>Final price when <see cref="Phase"/> is Sold.</summary>
    public long Price;
    public StreetDealPhase Phase = StreetDealPhase.Open;
    public WalkReason Walk;
    public double DialLeft;
    public V3 Spot;
    /// <summary>Settle has run for this panel (F4: once per panel).</summary>
    public bool Settled;
    /// <summary>Dex's street cut taken at settle (the player banked Price - DexShare).</summary>
    public long DexShare;

    public bool Closed => Phase == StreetDealPhase.Sold || Phase == StreetDealPhase.Walked || Phase == StreetDealPhase.Robbed
                          || Phase == StreetDealPhase.Called || Phase == StreetDealPhase.TalkedDown;
  }

  /// <summary>Street deal rules. Holds tuning only.</summary>
  public sealed class StreetDeal
  {
    readonly StreetTuning _t;

    public StreetDeal(StreetTuning tuning) { _t = tuning ?? new StreetTuning(); }

    public StreetTuning Tuning => _t;

    /// <summary>The logistic acceptance for a ratio r = ask / P0 (0 above maxRatio).</summary>
    public double AcceptChance(double ratio, double r50Offset = 0)
    {
      if (double.IsNaN(ratio) || ratio > _t.MaxRatio + 1e-9) return 0;
      return 1.0 / (1.0 + Math.Exp(_t.K * (ratio - (_t.R50 + r50Offset))));
    }

    /// <summary>P0: M1 pack price with the zone's saturation at Deal 1.0, times (1 + risky bonus), whole dollars.</summary>
    public static long BasePrice(EconomyRules economy, Saturation saturation, string zoneId, string productId, int mix,
                                 long nowSec, double priceBonus = 0)
    {
      int sat = saturation != null ? saturation.Ppm(zoneId, productId, nowSec) : EconomyRules.FullPpm;
      long p = Prices.PackPrice(economy, productId, mix, sat);
      if (priceBonus > 0) p = (long)Math.Round(p * (1.0 + priceBonus), MidpointRounding.AwayFromZero);
      return p;
    }

    /// <summary>Snaps an ask to the $5 grid (nearest step, at least one step).</summary>
    public long SnapAsk(long ask)
    {
      long s = _t.AskStep > 0 ? _t.AskStep : 1;
      long q = (ask + s / 2) / s * s;
      return q < s ? s : q;
    }

    /// <summary>Opens the panel. A robber grabs at once (Robbed: the Runtime takes RobberPacksGrabbed packs
    /// and spawns the runner).</summary>
    public StreetDealState Open(in StreetCustomer customer, string productId, int mix, string zoneId, long p0, V3 spot)
    {
      var s = new StreetDealState { Customer = customer, ProductId = productId, Mix = mix, ZoneId = zoneId, P0 = p0, Spot = spot };
      if (customer.Type == StreetType.Robber) s.Phase = StreetDealPhase.Robbed;
      return s;
    }

    /// <summary>The player asks <paramref name="ask"/> dollars. Returns the phase after the round.</summary>
    public StreetDealPhase Ask(StreetDealState s, long ask, IRandom street)
    {
      if (s == null || s.Closed || s.Phase == StreetDealPhase.Dialing) return s?.Phase ?? StreetDealPhase.Walked;
      s.Rounds++;
      if (s.Customer.Type == StreetType.Caller)
      {
        s.Phase = StreetDealPhase.Dialing; s.DialLeft = _t.CallerDialSec; s.Refusals++;
        return s.Phase;
      }
      StreetTypeDef def = _t.Def(s.Customer.Type);
      // F1/F2: a non-positive ask or nothing worth selling (P0 <= 0) is refused without a roll and never countered.
      bool unsellable = ask <= 0 || s.P0 <= 0;
      double r = unsellable ? double.PositiveInfinity : ask / (double)s.P0;
      bool tooHigh = r > _t.MaxRatio + 1e-9;
      // Over the cap: refused without a roll.
      if (!tooHigh && street.Next01() < AcceptChance(r, def.R50Offset))
      {
        s.Phase = StreetDealPhase.Sold; s.Price = ask;
        return s.Phase;
      }
      s.Refusals++;
      if (s.Refusals >= _t.RefusalsToWalk) return WalkAway(s, tooHigh ? WalkReason.TooHigh : WalkReason.Refusals);
      if (s.Rounds >= _t.PatienceRounds) return WalkAway(s, WalkReason.Patience);
      s.Counter = 0;
      s.Phase = StreetDealPhase.Open;
      if (def.Counters && !unsellable)
      {
        double u = street.Next01();
        long counter = (long)Math.Round(s.P0 * (_t.CounterBase + _t.CounterSpread * u), MidpointRounding.AwayFromZero);
        long cap = ask - (_t.AskStep > 0 ? _t.AskStep : 1); // F3: never above the ask he refused
        if (counter > cap) counter = cap;
        if (counter > 0) { s.Counter = counter; s.Phase = StreetDealPhase.Countered; }
      }
      return s.Phase;
    }

    /// <summary>The player takes the counter offer.</summary>
    public bool AcceptCounter(StreetDealState s)
    {
      if (s == null || s.Phase != StreetDealPhase.Countered || s.Counter <= 0 || s.P0 <= 0) return false;
      s.Phase = StreetDealPhase.Sold; s.Price = s.Counter;
      return true;
    }

    /// <summary>The panel closes as walked (Q, a search starts, stars &gt; 0, damage, out of reach).</summary>
    public StreetDealPhase WalkAway(StreetDealState s, WalkReason why)
    {
      if (s == null || s.Closed) return s?.Phase ?? StreetDealPhase.Walked;
      if (s.Phase == StreetDealPhase.Dialing) return s.Phase; // a caller keeps dialling after you leave
      s.Phase = StreetDealPhase.Walked; s.Walk = why;
      return s.Phase;
    }

    /// <summary>Closes an open panel if the police state says so (search started or stars above 0).</summary>
    public bool CheckPolice(StreetDealState s, PoliceState police)
    {
      if (s == null || s.Closed || police == null) return false;
      if (police.InStop || police.AnySearching) { WalkAway(s, WalkReason.SearchStarted); return s.Phase == StreetDealPhase.Walked; }
      if (police.StarLevel > 0 || police.Wanted) { WalkAway(s, WalkReason.Stars); return s.Phase == StreetDealPhase.Walked; }
      return false;
    }

    /// <summary>E while a caller dials: pays the talk-down from the wallet. False if not dialling or unaffordable.</summary>
    public bool TalkDown(StreetDealState s, IWallet wallet)
    {
      if (s == null || s.Phase != StreetDealPhase.Dialing || wallet == null) return false;
      if (!wallet.TrySpend(_t.CallerTalkDownCost)) return false;
      s.Phase = StreetDealPhase.TalkedDown;
      return true;
    }

    /// <summary>Runs the caller's dial timer. When the call completes the nearest free cop investigates the spot
    /// (PoliceRules.CallerInvestigate: meter +callerInvestigateGain, never a star). Returns the cop id sent, or -1.</summary>
    public int Tick(StreetDealState s, double dt, PoliceRules police, PoliceState policeState, EventQueue events)
    {
      if (s == null || s.Phase != StreetDealPhase.Dialing || !(dt > 0)) return -1;
      s.DialLeft -= dt;
      if (s.DialLeft > 0) return -1;
      s.DialLeft = 0; s.Phase = StreetDealPhase.Called;
      return police != null && policeState != null ? police.CallerInvestigate(policeState, s.Spot, events) : -1;
    }

    /// <summary>Books a finished sale once: Dex's street cut (Dex.TakeStreetCut, when given), dirty cash for the
    /// rest, saturation, the usual-price counter, and "seen dealing" (PoliceRules.ReportDeal). The Runtime
    /// removes the pack. Returns whether a cop saw it.</summary>
    public bool Settle(StreetDealState s, IWallet wallet, Saturation saturation, StreetState street, long nowSec,
                       PoliceRules police, PoliceState policeState, in PolicePlayerInput player, EventQueue events,
                       Dex dex = null, WorldState world = null)
    {
      if (s == null || s.Phase != StreetDealPhase.Sold || s.Settled || s.Price <= 0) return false;
      s.Settled = true;
      s.DexShare = dex != null ? dex.TakeStreetCut(s.Price, nowSec, world, events) : 0;
      if (s.Price - s.DexShare > 0) wallet?.Earn(s.Price - s.DexShare);
      saturation?.RecordSale(s.ZoneId, s.ProductId, nowSec);
      street?.AddSale(s.ProductId);
      return police != null && policeState != null && police.ReportDeal(policeState, player, events);
    }

    /// <summary>The "usual price" range shows after usualPriceAfterSales street sales of the product.</summary>
    public bool ShowsUsualPrice(StreetState street, string productId) =>
      street != null && street.SalesOf(productId) >= _t.UsualPriceAfterSales;
  }
}
