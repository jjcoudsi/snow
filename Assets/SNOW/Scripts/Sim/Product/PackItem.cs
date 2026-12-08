// Snow.Sim product: one pack, and the sorted stack lists bags and stashes keep (W2-04).
// Product stays abstract: a pack is a product id and a mix (special cans in a six-pack), nothing more.
using System;
using System.Collections.Generic;

namespace Snow.Sim
{
  /// <summary>One six-pack: product id plus mix (special cans in it).</summary>
  public readonly struct PackItem : IEquatable<PackItem>
  {
    public readonly string ProductId;
    public readonly int Mix;
    public PackItem(string productId, int mix) { ProductId = productId; Mix = mix; }

    /// <summary>A mix-0 pack is plain soda: not product (today's ProductOnYou and search rules).</summary>
    public bool IsProduct => Mix > 0;

    public bool Equals(PackItem o) => Mix == o.Mix && string.Equals(ProductId, o.ProductId, StringComparison.Ordinal);
    public override bool Equals(object obj) => obj is PackItem o && Equals(o);
    public override int GetHashCode() => (ProductId == null ? 0 : ProductId.GetHashCode()) * 31 + Mix;
    public override string ToString() => ProductId + "x" + Mix;
  }

  /// <summary>Helpers over the saved stack lists. Lists stay sorted by (product id, mix) with no zero counts.</summary>
  public static class Stacks
  {
    static int Cmp(string a, int am, string b, int bm)
    {
      int c = string.CompareOrdinal(a, b);
      return c != 0 ? c : am.CompareTo(bm);
    }

    public static int Count(List<PackStack> packs)
    {
      int n = 0;
      foreach (var p in packs) n += p.Count;
      return n;
    }

    public static int Count(List<CanStack> cans)
    {
      int n = 0;
      foreach (var c in cans) n += c.Count;
      return n;
    }

    public static int Count(List<CanStack> cans, string productId)
    {
      foreach (var c in cans) if (string.Equals(c.ProductId, productId, StringComparison.Ordinal)) return c.Count;
      return 0;
    }

    /// <summary>Special cans in packs (sum of mix × count).</summary>
    public static int Specials(List<PackStack> packs)
    {
      int n = 0;
      foreach (var p in packs) n += p.Mix * p.Count;
      return n;
    }

    public static bool AnyProductPack(List<PackStack> packs)
    {
      foreach (var p in packs) if (p.Mix > 0 && p.Count > 0) return true;
      return false;
    }

    public static void Add(List<PackStack> packs, PackItem item, int count = 1)
    {
      if (count <= 0) return;
      int i = 0;
      for (; i < packs.Count; i++)
      {
        int c = Cmp(packs[i].ProductId, packs[i].Mix, item.ProductId, item.Mix);
        if (c == 0) { var s = packs[i]; s.Count += count; packs[i] = s; return; }
        if (c > 0) break;
      }
      packs.Insert(i, new PackStack { ProductId = item.ProductId, Mix = item.Mix, Count = count });
    }

    /// <summary>Removes one pack from stack index i.</summary>
    public static PackItem TakeAt(List<PackStack> packs, int i)
    {
      var s = packs[i];
      var item = new PackItem(s.ProductId, s.Mix);
      s.Count--;
      if (s.Count <= 0) packs.RemoveAt(i); else packs[i] = s;
      return item;
    }

    public static void Add(List<CanStack> cans, string productId, int count)
    {
      if (count <= 0) return;
      int i = 0;
      for (; i < cans.Count; i++)
      {
        int c = string.CompareOrdinal(cans[i].ProductId, productId);
        if (c == 0) { var s = cans[i]; s.Count += count; cans[i] = s; return; }
        if (c > 0) break;
      }
      cans.Insert(i, new CanStack { ProductId = productId, Count = count });
    }

    /// <summary>Takes up to <paramref name="count"/> cans of one product; returns how many.</summary>
    public static int Take(List<CanStack> cans, string productId, int count)
    {
      if (count <= 0) return 0;
      for (int i = 0; i < cans.Count; i++)
      {
        if (!string.Equals(cans[i].ProductId, productId, StringComparison.Ordinal)) continue;
        var s = cans[i];
        int n = Math.Min(count, s.Count);
        s.Count -= n;
        if (s.Count <= 0) cans.RemoveAt(i); else cans[i] = s;
        return n;
      }
      return 0;
    }

    /// <summary>Index of the matching stack with the lowest (highest when <paramref name="highest"/>) mix, or -1.</summary>
    public static int Pick(List<PackStack> packs, Predicate<PackItem> match, bool highest)
    {
      int best = -1;
      for (int i = 0; i < packs.Count; i++)
      {
        var s = packs[i];
        if (s.Count <= 0 || (match != null && !match(new PackItem(s.ProductId, s.Mix)))) continue;
        if (best < 0 || (highest ? s.Mix > packs[best].Mix : s.Mix < packs[best].Mix)) best = i;
      }
      return best;
    }
  }
}
