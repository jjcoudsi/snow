// Snow.Sim product: bench stashes and the supplier (W2-04). Ported from SnowGame.Interact's
// "stash" and "supplier" cases: E stores the whole bag, or takes stock back when the bag is empty;
// the garage is bought with clean cash; a bag of special cans is bought with any cash before closing.
using System;
using System.Collections.Generic;

namespace Snow.Sim
{
  public enum StashAction
  {
    /// <summary>Whole bag moved into the stash.</summary>
    Stored,
    /// <summary>Bag was empty: stock moved back (counts may be 0 when the stash is empty too).</summary>
    Took,
    Bought,
    /// <summary>Not owned and not enough clean cash to buy it.</summary>
    NeedClean,
    Invalid,
  }

  public readonly struct StashResult
  {
    public readonly StashAction Action;
    public readonly int Packs, Cans;
    public StashResult(StashAction action, int packs, int cans) { Action = action; Packs = packs; Cans = cans; }
  }

  /// <summary>Rules over one <see cref="StashState"/>.</summary>
  public sealed class Stash
  {
    public readonly StashState State;

    public Stash(StashState state) { State = state ?? throw new ArgumentNullException(nameof(state)); }

    public int PackCount => Stacks.Count(State.Packs);
    public int LooseCans => Stacks.Count(State.LooseCans);
    public int LooseCansOf(string productId) => Stacks.Count(State.LooseCans, productId);
    public bool IsEmpty => State.Packs.Count == 0 && State.LooseCans.Count == 0;
    /// <summary>Product stored here (loose cans or a pack with mix &gt; 0): what a raid finds.</summary>
    public bool HasProduct => LooseCans > 0 || Stacks.AnyProductPack(State.Packs);
    /// <summary>Special cans stored, loose plus inside packs (today's stored-heat basis).</summary>
    public int Specials => LooseCans + Stacks.Specials(State.Packs);

    public void AddPack(PackItem item) { if (item.ProductId != null && item.Mix >= 0) Stacks.Add(State.Packs, item); }

    public int TakeCans(string productId, int count) => Stacks.Take(State.LooseCans, productId, count);

    /// <summary>Today's E at a bench: buy if unowned, store all if carrying anything, else take stock.</summary>
    public StashResult Interact(Inventory bag, Wallet wallet, EconomyRules rules)
    {
      if (bag == null || wallet == null || rules == null) return new StashResult(StashAction.Invalid, 0, 0);
      if (!State.Owned)
      {
        if (wallet.TrySpend(rules.GaragePrice, cleanOnly: true) != MoneyResult.Ok) return new StashResult(StashAction.NeedClean, 0, 0);
        State.Owned = true;
        return new StashResult(StashAction.Bought, 0, 0);
      }
      return bag.IsEmpty ? TakeInto(bag) : StoreAll(bag);
    }

    /// <summary>Moves the whole bag into the stash (no stash limit).</summary>
    public StashResult StoreAll(Inventory bag)
    {
      int packs = bag.PackCount, cans = bag.LooseCans;
      foreach (var s in bag.State.Packs) Stacks.Add(State.Packs, new PackItem(s.ProductId, s.Mix), s.Count);
      foreach (var c in bag.State.LooseCans) Stacks.Add(State.LooseCans, c.ProductId, c.Count);
      bag.State.Packs.Clear();
      bag.State.LooseCans.Clear();
      return new StashResult(StashAction.Stored, packs, cans);
    }

    /// <summary>Takes loose cans up to the bag's can room, then packs highest mix first up to its pack room.</summary>
    public StashResult TakeInto(Inventory bag)
    {
      int cans = 0;
      while (bag.CanRoom > 0 && State.LooseCans.Count > 0)
      {
        string id = State.LooseCans[0].ProductId;
        int n = Stacks.Take(State.LooseCans, id, bag.CanRoom);
        bag.AddCansUnchecked(id, n);
        cans += n;
      }
      int packs = 0;
      while (bag.PackRoom > 0)
      {
        int i = Stacks.Pick(State.Packs, null, highest: true);
        if (i < 0) break;
        bag.TryAdd(Stacks.TakeAt(State.Packs, i));
        packs++;
      }
      return new StashResult(StashAction.Took, packs, cans);
    }

    /// <summary>Today's raid on a stash with product: loose cans and product packs go, soda packs stay.</summary>
    public void SeizeProduct(out int packs, out int cans)
    {
      cans = LooseCans;
      State.LooseCans.Clear();
      packs = 0;
      for (int i = State.Packs.Count - 1; i >= 0; i--)
      {
        if (State.Packs[i].Mix <= 0) continue;
        packs += State.Packs[i].Count;
        State.Packs.RemoveAt(i);
      }
    }
  }

  public enum SupplyResult { Bought, Closed, BagFull, Insufficient, Invalid }

  /// <summary>Buying a bag of special cans. Legacy: Marco, one product, any cash (dirty first), closed from
  /// 20:00. M1 (GAME_PLAN 7.2): any product with a bag cost, dirty cash only; who sells and when (Dex,
  /// unlocks, the front) is Sim/Story's call, so M1 never reports Closed here.</summary>
  public static class Supply
  {
    /// <summary>The cans must fit under the can limit. <paramref name="productId"/> null = default product.</summary>
    public static SupplyResult TryBuyBag(Wallet wallet, Inventory bag, EconomyRules rules, int minuteOfDay, string productId = null)
    {
      if (wallet == null || bag == null || rules == null) return SupplyResult.Invalid;
      string id = productId ?? rules.ProductId;
      long cost; int cans;
      if (rules.LegacyRules)
      {
        if (!string.Equals(id, rules.ProductId, StringComparison.Ordinal)) return SupplyResult.Invalid;
        cost = rules.BagCost; cans = rules.CansPerBag;
      }
      else
      {
        ProductEconomy p = rules.Product(id);
        if (p == null || !p.CanBuyBag) return SupplyResult.Invalid;
        cost = p.BagCost; cans = p.CansPerBag;
      }
      if (cans <= 0) return SupplyResult.Invalid;
      if (minuteOfDay >= rules.SupplierClosesMinute) return SupplyResult.Closed;
      if (!bag.CanAddCans(cans)) return SupplyResult.BagFull;
      if (cost > 0 && wallet.TrySpend(cost) != MoneyResult.Ok) return SupplyResult.Insufficient;
      bag.TryAddCans(id, cans);
      return SupplyResult.Bought;
    }

    /// <summary>Bag price for a product (dirty dollars), or -1 when it is not sold as a bag.</summary>
    public static long BagCost(EconomyRules rules, string productId = null)
    {
      if (rules == null) return -1;
      string id = productId ?? rules.ProductId;
      if (rules.LegacyRules) return string.Equals(id, rules.ProductId, StringComparison.Ordinal) ? rules.BagCost : -1;
      ProductEconomy p = rules.Product(id);
      return p != null && p.CanBuyBag ? p.BagCost : -1;
    }
  }
}
