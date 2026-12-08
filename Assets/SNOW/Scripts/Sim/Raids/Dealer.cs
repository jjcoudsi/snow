// Snow.Sim raids: the hired dealer (W2-06). Ported from SnowGame.Interact's "dealer" case and the
// dealer block in SnowGame.Play: hire with clean cash once rep is high enough, hand over product packs
// (lowest mix first, up to the stock limit), he sells one every DealerSellSec for the pack value minus
// his cut, a cop near his corner can jail him (stock lost) until the next day, and you collect the box.
using System;
using System.Collections.Generic;

namespace Snow.Sim
{
  public enum DealerAction { Hired, NeedRep, NeedClean, Jailed, Visited, Invalid }

  public readonly struct DealerVisit
  {
    public readonly DealerAction Action;
    /// <summary>Dirty dollars collected from the box.</summary>
    public readonly long Collected;
    /// <summary>Packs handed over (the Runtime reports the deal to Sim/Police when &gt; 0).</summary>
    public readonly int Given;
    public DealerVisit(DealerAction action, long collected, int given) { Action = action; Collected = collected; Given = given; }
  }

  public struct DealerTickResult
  {
    /// <summary>A pack sold this tick (value added to the box).</summary>
    public bool Sold;
    public long Value;
    /// <summary>He was arrested: packs lost including the one he was selling.</summary>
    public bool Arrested;
    public int Lost;
  }

  /// <summary>Rules over <see cref="DealerState"/>.</summary>
  public sealed class Dealer
  {
    public readonly DealerState State;
    public readonly RaidRules Rules;
    readonly List<PackItem> _taken = new List<PackItem>();

    public Dealer(DealerState state, RaidRules rules)
    {
      State = state ?? throw new ArgumentNullException(nameof(state));
      Rules = rules ?? throw new ArgumentNullException(nameof(rules));
    }

    public int StockCount => State.Stock.Count;

    /// <summary>Today's E at the dealer: jailed → nothing; not hired → hire (rep, clean cash); else collect
    /// the box into dirty cash and hand over product packs, lowest mix first, up to the stock limit.</summary>
    public DealerVisit Visit(int rep, Inventory bag, Wallet wallet, EventQueue events = null)
    {
      if (bag == null || wallet == null) return new DealerVisit(DealerAction.Invalid, 0, 0);
      if (State.Jailed) return new DealerVisit(DealerAction.Jailed, 0, 0);
      if (!State.Hired)
      {
        if (rep < Rules.DealerRep) return new DealerVisit(DealerAction.NeedRep, 0, 0);
        if (wallet.TrySpend(Rules.DealerPrice, cleanOnly: true) != MoneyResult.Ok) return new DealerVisit(DealerAction.NeedClean, 0, 0);
        State.Hired = true;
        events?.Push(SimEvent.TextMsg(-1, RaidText.FromDealer, RaidText.DealerHired));
        return new DealerVisit(DealerAction.Hired, 0, 0);
      }
      long collected = 0;
      if (State.Box > 0 && wallet.Earn(State.Box) == MoneyResult.Ok) { collected = State.Box; State.Box = 0; }
      _taken.Clear();
      int given = bag.TakeUpTo(p => p.IsProduct, Math.Max(0, Rules.DealerStock - State.Stock.Count), _taken);
      foreach (var p in _taken) State.Stock.Add(new PackStack { ProductId = p.ProductId, Mix = p.Mix, Count = 1 });
      return new DealerVisit(DealerAction.Visited, collected, given);
    }

    /// <summary>
    /// Advance by <paramref name="dt"/> real seconds. Every DealerSellSec he sells his oldest pack; if a cop
    /// is within DealerCopRadiusM of his corner (Runtime decides, passed in), he is arrested with
    /// DealerArrestChance (one roll per sale, <paramref name="rng"/> = the police stream).
    /// </summary>
    public DealerTickResult Tick(double dt, bool copNear, EconomyRules econ, IRandom rng, EventQueue events = null)
    {
      var r = new DealerTickResult();
      if (!State.Hired || State.Jailed || State.Stock.Count == 0 || econ == null || rng == null) return r;
      if (dt > 0) State.Timer += dt;
      if (State.Timer < Rules.DealerSellSec) return r;
      State.Timer = 0;
      PackStack s = State.Stock[0];
      State.Stock.RemoveAt(0);
      long value = Prices.DealerPayout(econ, s.Mix);
      if (copNear && rng.Next01() < Rules.DealerArrestChance)
      {
        State.Jailed = true;
        r.Arrested = true;
        r.Lost = State.Stock.Count + 1;
        State.Stock.Clear();
        events?.Push(SimEvent.TextMsg(-1, RaidText.FromDealer, RaidText.DealerJailed));
        return r;
      }
      if (value > long.MaxValue - State.Box) value = long.MaxValue - State.Box;
      State.Box += value;
      r.Sold = true;
      r.Value = value;
      return r;
    }

    /// <summary>New day: out of jail.</summary>
    public void NewDay() => State.Jailed = false;
  }
}
