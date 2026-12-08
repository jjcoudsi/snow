// Snow.Sim defs: products (products.json). Abstract content only: ids, prices, quality, heat.
using System.Collections.Generic;

namespace Snow.Sim
{
  /// <summary>One product from products.json → products[]. Read-only after loading.</summary>
  public sealed class ProductDef
  {
    public string Id;
    public string NameKey;
    public int Milestone;
    public bool Enabled;
    public int Stage;
    /// <summary>Supplier id ("dex") or null.</summary>
    public string Supplier;
    /// <summary>Unlock rule id ("start", "dex_repaid") or null.</summary>
    public string Unlock;
    /// <summary>Price of one bag in whole dollars, or -1 when the product is not bought (produced).</summary>
    public long BagCost;
    public int CansPerBag;
    /// <summary>P in the pack price formula, whole dollars.</summary>
    public long PricePerCan;
    /// <summary>Base quality 1-5.</summary>
    public int Quality;
    public double StreetDemand;
    public double HeatMul;
    public double SellSpeedMul;
    public bool OrdersOnly;
    public string BandColor;

    public bool CanBuyBag => BagCost >= 0;

    public override string ToString() => Id;
  }

  /// <summary>All products plus the shared pricing block. Lookup by id; ids never object references.</summary>
  public sealed class ProductCatalog
  {
    readonly List<ProductDef> _all = new List<ProductDef>();
    readonly List<ProductDef> _enabled = new List<ProductDef>();
    readonly Dictionary<string, ProductDef> _byId = new Dictionary<string, ProductDef>(System.StringComparer.Ordinal);
    readonly double[] _qualityMul = new double[6]; // index 1..5

    /// <summary>pricing.packBase: flat part of every pack price, whole dollars.</summary>
    public long PackBase { get; internal set; }

    /// <summary>Every def in file order, including disabled later-milestone content.</summary>
    public IReadOnlyList<ProductDef> All => _all;
    /// <summary>Defs with enabled = true (what M1 loads).</summary>
    public IReadOnlyList<ProductDef> Enabled => _enabled;

    public bool TryGet(string id, out ProductDef def)
    {
      def = null;
      return id != null && _byId.TryGetValue(id, out def);
    }

    /// <summary>The def, or null.</summary>
    public ProductDef Get(string id) => TryGet(id, out ProductDef d) ? d : null;

    /// <summary>Qm for a quality 1-5; 0 outside that range.</summary>
    public double QualityMul(int quality) => quality >= 1 && quality <= 5 ? _qualityMul[quality] : 0;

    internal void SetQualityMul(int quality, double mul) { if (quality >= 1 && quality <= 5) _qualityMul[quality] = mul; }

    /// <summary>Adds a def; false if the id is empty or already used.</summary>
    internal bool Add(ProductDef def)
    {
      if (def == null || string.IsNullOrEmpty(def.Id) || _byId.ContainsKey(def.Id)) return false;
      _all.Add(def);
      _byId[def.Id] = def;
      if (def.Enabled) _enabled.Add(def);
      return true;
    }
  }
}
