// Snow.Sim product: what the player carries (W2-04). Ported from SnowGame's invCans/invPacks:
// loose special cans up to a can limit, packs up to a pack limit, deliveries take the cheapest
// qualifying packs, searches take product but leave plain soda.
using System;
using System.Collections.Generic;

namespace Snow.Sim
{
  /// <summary>ARCHITECTURE §4 inventory contract.</summary>
  public interface IInventory
  {
    int Capacity { get; }
    IReadOnlyList<PackItem> Items { get; }
    bool TryAdd(PackItem item);
    bool TryTake(Predicate<PackItem> match, int count, List<PackItem> taken);
    bool CarryingProduct { get; }
  }

  /// <summary>Rules over one player's <see cref="InventoryState"/>. Holds no game state of its own.</summary>
  public sealed class Inventory : IInventory
  {
    public readonly InventoryState State;
    readonly List<PackItem> _items = new List<PackItem>();

    public Inventory(InventoryState state) { State = state ?? throw new ArgumentNullException(nameof(state)); }

    /// <summary>Pack limit.</summary>
    public int Capacity => State.PackCapacity;
    public int CanCapacity => State.LooseCanCapacity;
    public int PackCount => Stacks.Count(State.Packs);
    public int LooseCans => Stacks.Count(State.LooseCans);
    public int LooseCansOf(string productId) => Stacks.Count(State.LooseCans, productId);
    public int PackRoom => Math.Max(0, Capacity - PackCount);
    public int CanRoom => Math.Max(0, CanCapacity - LooseCans);
    /// <summary>Nothing at all in the bag (today's "carrying" test is the opposite).</summary>
    public bool IsEmpty => State.Packs.Count == 0 && State.LooseCans.Count == 0;
    /// <summary>Loose cans or any pack with mix &gt; 0 (today's ProductOnYou).</summary>
    public bool CarryingProduct => LooseCans > 0 || Stacks.AnyProductPack(State.Packs);

    /// <summary>Every pack, lowest mix first within each product. Rebuilt on read; avoid per frame.</summary>
    public IReadOnlyList<PackItem> Items
    {
      get
      {
        _items.Clear();
        foreach (var s in State.Packs) for (int k = 0; k < s.Count; k++) _items.Add(new PackItem(s.ProductId, s.Mix));
        return _items;
      }
    }

    // ---- loose cans -------------------------------------------------------------------------------

    public bool CanAddCans(int count) => count > 0 && count <= CanRoom;

    /// <summary>Adds loose cans if they all fit under the can limit.</summary>
    public bool TryAddCans(string productId, int count)
    {
      if (productId == null || !CanAddCans(count)) return false;
      Stacks.Add(State.LooseCans, productId, count);
      return true;
    }

    /// <summary>Adds loose cans ignoring the limit (moving stock that was already counted). Returns false on bad input.</summary>
    internal bool AddCansUnchecked(string productId, int count)
    {
      if (productId == null || count <= 0) return false;
      Stacks.Add(State.LooseCans, productId, count);
      return true;
    }

    public int TakeCans(string productId, int count) => Stacks.Take(State.LooseCans, productId, count);

    // ---- packs ------------------------------------------------------------------------------------

    /// <summary>Adds one pack if there is room under the pack limit.</summary>
    public bool TryAdd(PackItem item)
    {
      if (item.ProductId == null || item.Mix < 0 || PackCount >= Capacity) return false;
      Stacks.Add(State.Packs, item);
      return true;
    }

    /// <summary>Takes exactly <paramref name="count"/> matching packs, lowest mix first, or nothing.
    /// Today's delivery: the cheapest packs that meet the order's minimum.</summary>
    public bool TryTake(Predicate<PackItem> match, int count, List<PackItem> taken)
    {
      if (count <= 0) return false;
      int have = 0;
      foreach (var s in State.Packs) if (match == null || match(new PackItem(s.ProductId, s.Mix))) have += s.Count;
      if (have < count) return false;
      for (int k = 0; k < count; k++)
      {
        PackItem item = Stacks.TakeAt(State.Packs, Stacks.Pick(State.Packs, match, highest: false));
        taken?.Add(item);
      }
      return true;
    }

    /// <summary>Takes up to <paramref name="max"/> matching packs, lowest mix first; returns how many.
    /// Today's dealer restock uses match = IsProduct.</summary>
    public int TakeUpTo(Predicate<PackItem> match, int max, List<PackItem> taken)
    {
      int n = 0;
      while (n < max)
      {
        int i = Stacks.Pick(State.Packs, match, highest: false);
        if (i < 0) break;
        PackItem item = Stacks.TakeAt(State.Packs, i);
        taken?.Add(item);
        n++;
      }
      return n;
    }

    /// <summary>Today's delivery: <paramref name="count"/> packs with mix ≥ <paramref name="minMix"/>,
    /// cheapest first. Returns the total pack value (M1: each pack's product price at full saturation and
    /// a 1.0 deal), or -1 (and takes nothing) when short.</summary>
    public long TryDeliver(EconomyRules rules, int count, int minMix, List<PackItem> taken = null)
    {
      int start = taken?.Count ?? 0;
      var into = taken ?? new List<PackItem>(count > 0 ? count : 0);
      if (!TryTake(p => p.Mix >= minMix, count, into)) return -1;
      long pay = 0;
      for (int i = start; i < into.Count; i++) pay += Prices.PackValue(rules, into[i]);
      return pay;
    }

    /// <summary>Today's search seizure: every loose can and every pack with mix &gt; 0; soda packs stay.</summary>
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

    /// <summary>True when the bag could have come from these rules (save validator): limits respected,
    /// lists sorted and compact, and (M1) every pack a known product with mix in range.</summary>
    public static bool IsValid(InventoryState s, EconomyRules rules)
    {
      if (s == null || s.Packs == null || s.LooseCans == null) return false;
      if (Stacks.Count(s.Packs) > s.PackCapacity || Stacks.Count(s.LooseCans) > s.LooseCanCapacity) return false;
      for (int i = 0; i < s.Packs.Count; i++)
      {
        PackStack p = s.Packs[i];
        if (p.Count <= 0 || p.ProductId == null) return false;
        if (rules != null && !rules.IsValidPack(new PackItem(p.ProductId, p.Mix))) return false;
        if (i > 0)
        {
          int c = string.CompareOrdinal(s.Packs[i - 1].ProductId, p.ProductId);
          if (c > 0 || (c == 0 && s.Packs[i - 1].Mix >= p.Mix)) return false;
        }
      }
      for (int i = 0; i < s.LooseCans.Count; i++)
      {
        CanStack c = s.LooseCans[i];
        if (c.Count <= 0 || c.ProductId == null) return false;
        if (rules != null && !rules.LegacyRules && rules.Product(c.ProductId) == null) return false;
        if (i > 0 && string.CompareOrdinal(s.LooseCans[i - 1].ProductId, c.ProductId) >= 0) return false;
      }
      return true;
    }

    /// <summary>Today's blackout: the bag is emptied. Returns what was lost.</summary>
    public void Clear(out int packs, out int cans)
    {
      packs = PackCount;
      cans = LooseCans;
      State.Packs.Clear();
      State.LooseCans.Clear();
    }
  }
}
