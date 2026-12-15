// Snow.Sim UI (M1-16): the street sale panel (GAME_PLAN 8.1; ux-designer §5; ui-programmer wave 1 §5).
// Drives Sim/Customers/StreetDeal: the panel never computes acceptance, it only asks the deal.
//   Reading → (E) Offering → (E) offer → Sold / Countered / Walked / Dialing
//   Countered → (E) take the counter · (A/D) change the ask, (E) offer again · (Q) walk
//   Dialing (caller) → (E) talk down for $10 · or the call completes
// Outcome holds for OutcomeHoldSec, then Closed. Robbed closes at once so focus returns to gameplay
// (punch or run). Interrupts close as walked: search, stars, damage, out of reach.
// Settle (cash, saturation, seen dealing) stays with the caller once ReadyToSettle is true: it needs
// the wallet, police input and Dex the Runtime already holds. Not saved; saving is blocked while open.
using System;
using System.Collections.Generic;
using Snow.Sim.Customers;
using Snow.Sim.Police;

namespace Snow.Sim.UI
{
  public enum SalePanel { Closed, Reading, Offering, Countered, Dialing, Outcome }

  public sealed class SaleModel
  {
    public const float OutcomeHoldSec = 1.2f;

    StreetDeal _deal;
    IRandom _rng;
    IWallet _wallet;
    Func<string, long> _p0For;
    readonly List<string> _products = new List<string>(4);
    float _hold;
    WalkReason _closedBy;

    public SalePanel Panel { get; private set; } = SalePanel.Closed;
    public bool IsOpen => Panel != SalePanel.Closed;
    public StreetDealState Deal { get; private set; }
    /// <summary>The ask on the panel, whole dollars on the deal's step grid.</summary>
    public long Ask { get; private set; }
    public int ProductIndex { get; private set; }
    public IReadOnlyList<string> Products => _products;
    /// <summary>Signed A/D steps between the ask and the opening ask (the haggle tick's pitch; M1-19).</summary>
    public int AskStepsFromStart => _deal == null || Deal == null ? 0 : (int)((Ask - _deal.SnapAsk(Deal.P0)) / AskStep);

    /// <summary>Dollars per A/D step (the deal's tuning; 0 before a deal is open).</summary>
    public long AskStep => _deal == null ? 0 : _deal.Tuning.AskStep > 0 ? _deal.Tuning.AskStep : 1;
    /// <summary>The caller talk-down price from the loaded tuning (0 before a deal is open).</summary>
    public long TalkDownCost => _deal == null ? 0 : _deal.Tuning.CallerTalkDownCost;

    public int Patience => _deal == null || Deal == null ? 0 : Math.Max(0, _deal.Tuning.PatienceRounds - Deal.Rounds);
    /// <summary>A sold panel whose cash has not been booked yet: call StreetDeal.Settle, then the panel shows the outcome.</summary>
    public bool ReadyToSettle => Deal != null && Deal.Phase == StreetDealPhase.Sold && !Deal.Settled;
    /// <summary>The player left the panel (Q or an interrupt) while the caller still dials. The deal keeps
    /// going in the world: the Runtime keeps calling StreetDeal.Tick on <see cref="Deal"/> until it is Called
    /// or TalkedDown, and keeps SaveGateInput.CallerDialing true meanwhile.</summary>
    public bool CallerStillDialing => !IsOpen && Deal != null && Deal.Phase == StreetDealPhase.Dialing;

    /// <summary>Why the panel closed as walked (string id), or null.</summary>
    public string ClosedReasonId
    {
      get
      {
        if (Deal == null) return null;
        var why = Deal.Phase == StreetDealPhase.Walked ? Deal.Walk : Deal.Phase == StreetDealPhase.Dialing ? _closedBy : WalkReason.None;
        switch (why)
        {
          case WalkReason.SearchStarted: return UiIds.SaleClosedSearch;
          case WalkReason.Stars: return UiIds.SaleClosedStars;
          case WalkReason.Damage: return UiIds.SaleClosedHurt;
          case WalkReason.OutOfReach: return UiIds.SaleClosedReach;
          case WalkReason.TooHigh: return UiIds.SaleClosedTooHigh;
          default: return null;
        }
      }
    }

    /// <summary>Opens on a deal StreetDeal.Open already made. <paramref name="products"/> are the product ids
    /// the player carries (first is selected); <paramref name="p0For"/> re-prices when the product changes
    /// before the first offer (null keeps the deal's P0).</summary>
    public void Open(StreetDeal deal, StreetDealState state, IReadOnlyList<string> products, IRandom street, IWallet wallet,
                     Func<string, long> p0For = null)
    {
      _deal = deal ?? throw new ArgumentNullException(nameof(deal));
      Deal = state ?? throw new ArgumentNullException(nameof(state));
      _rng = street; _wallet = wallet; _p0For = p0For;
      _products.Clear();
      if (products != null) for (int i = 0; i < products.Count; i++) _products.Add(products[i]);
      ProductIndex = Math.Max(0, _products.IndexOf(state.ProductId));
      Ask = _deal.SnapAsk(state.P0);
      _hold = 0; _closedBy = WalkReason.None;
      if (state.Phase == StreetDealPhase.Robbed) { Panel = SalePanel.Closed; return; }
      Panel = state.Closed ? SalePanel.Outcome : SalePanel.Reading;
    }

    /// <summary>E. Returns the deal phase after the press.</summary>
    public StreetDealPhase Select()
    {
      if (Deal == null) return StreetDealPhase.Walked;
      switch (Panel)
      {
        case SalePanel.Reading: Panel = SalePanel.Offering; break;
        case SalePanel.Offering: _deal.Ask(Deal, Ask, _rng); Sync(); break;
        case SalePanel.Countered:
          // The ask still on his number takes the counter; a changed ask is a new offer.
          if (Ask == Deal.Counter) _deal.AcceptCounter(Deal);
          else _deal.Ask(Deal, Ask, _rng);
          Sync();
          break;
        case SalePanel.Dialing: _deal.TalkDown(Deal, _wallet); Sync(); break;
      }
      return Deal.Phase;
    }

    /// <summary>A/D: the ask in deal steps. On a counter the ask starts from the counter. True if the ask moved.</summary>
    public bool StepAsk(int steps)
    {
      if (Deal == null || (Panel != SalePanel.Offering && Panel != SalePanel.Countered)) return false;
      long step = _deal.Tuning.AskStep > 0 ? _deal.Tuning.AskStep : 1;
      long before = Ask;
      Ask = _deal.SnapAsk(Ask + steps * step);
      return Ask != before;
    }

    /// <summary>W/S: product, only before the first offer. True if the product changed.</summary>
    public bool StepProduct(int delta)
    {
      if (Deal == null || Deal.Rounds > 0 || _products.Count < 2 || (Panel != SalePanel.Reading && Panel != SalePanel.Offering)) return false;
      ProductIndex = ((ProductIndex + delta) % _products.Count + _products.Count) % _products.Count;
      Deal.ProductId = _products[ProductIndex];
      if (_p0For != null) { Deal.P0 = _p0For(Deal.ProductId); Ask = _deal.SnapAsk(Deal.P0); }
      return true;
    }

    /// <summary>Q: walk away. A dialling caller keeps dialling.</summary>
    public void WalkAway() => Interrupt(WalkReason.PlayerLeft);

    /// <summary>Damage, out of reach, search, stars. A dialling caller keeps dialling, but the panel closes so the
    /// player is free (GAME_PLAN 8.1); see <see cref="CallerStillDialing"/>.</summary>
    public void Interrupt(WalkReason why)
    {
      if (Deal == null || !IsOpen || Panel == SalePanel.Outcome) return;
      _deal.WalkAway(Deal, why);
      if (Deal.Phase == StreetDealPhase.Dialing) { _closedBy = why; Panel = SalePanel.Closed; _hold = 0; return; }
      Sync();
    }

    static WalkReason PoliceReason(PoliceState p)
    {
      if (p == null) return WalkReason.None;
      if (p.InStop || p.AnySearching) return WalkReason.SearchStarted;
      if (p.StarLevel > 0 || p.Wanted) return WalkReason.Stars;
      return WalkReason.None;
    }

    /// <summary>Per frame: police interrupts, the caller's dial timer, the outcome hold.</summary>
    public void Tick(float dt, PoliceRules police, PoliceState policeState, EventQueue events)
    {
      if (Deal == null || !IsOpen) return;
      if (Panel == SalePanel.Outcome)
      {
        if (ReadyToSettle) return; // hold until the caller books it
        _hold += dt > 0 ? dt : 0;
        if (_hold >= OutcomeHoldSec) Panel = SalePanel.Closed;
        return;
      }
      var why = PoliceReason(policeState);
      if (why != WalkReason.None) { Interrupt(why); return; }
      if (Deal.Phase == StreetDealPhase.Dialing) { _deal.Tick(Deal, dt, police, policeState, events); Sync(); }
    }

    /// <summary>Drops the panel and its deal (new run, load, title): a dialling caller stops counting.</summary>
    public void Close()
    {
      Panel = SalePanel.Closed; _hold = 0; _closedBy = WalkReason.None;
      Deal = null; _deal = null; _rng = null; _wallet = null; _p0For = null; _products.Clear();
    }

    void Sync()
    {
      switch (Deal.Phase)
      {
        case StreetDealPhase.Open: Panel = SalePanel.Offering; break;
        case StreetDealPhase.Countered: Panel = SalePanel.Countered; Ask = Deal.Counter; break;
        case StreetDealPhase.Dialing: Panel = SalePanel.Dialing; break;
        case StreetDealPhase.Robbed: Panel = SalePanel.Closed; break;
        default: Panel = SalePanel.Outcome; _hold = 0; break;
      }
    }
  }
}
