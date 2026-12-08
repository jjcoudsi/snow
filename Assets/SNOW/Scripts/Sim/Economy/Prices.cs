// Snow.Sim economy: pack prices and whole-dollar arithmetic (W2-04 legacy, M1-02 M1 formula).
// M1 (GAME_PLAN 5.2): PackPrice = packBase + s × P × Qm × Sat × Deal, rounded to whole dollars (half away
// from zero). All factors are integers (basis points / ppm) and the product is taken exactly in decimal.
using System;

namespace Snow.Sim
{
  public static class Prices
  {
    /// <summary>Pack value at full saturation and a 1.0 deal: legacy priceBase + priceSpecial × mix, or the
    /// M1 price of the default product.</summary>
    public static long PackValue(EconomyRules r, int mix) =>
      r.LegacyRules ? LegacyValue(r, mix) : PackPrice(r, r.ProductId, mix);

    /// <summary>Pack value of one pack at full saturation and a 1.0 deal.</summary>
    public static long PackValue(EconomyRules r, PackItem item) =>
      r.LegacyRules ? LegacyValue(r, item.Mix) : PackPrice(r, item.ProductId, item.Mix);

    static long LegacyValue(EconomyRules r, int mix) => r.PriceBase + r.PricePerSpecial * (mix < 0 ? 0 : mix);

    /// <summary>
    /// M1 pack price for <paramref name="productId"/> at mix <paramref name="mix"/>, saturation
    /// <paramref name="satPpm"/> (1,000,000 = 1.0) and deal ratio <paramref name="dealBp"/> (10,000 = 1.0).
    /// 0 for an unknown product or a mix outside MixMin..MixMax. Legacy rules: today's flat value.
    /// </summary>
    public static long PackPrice(EconomyRules r, string productId, int mix,
      int satPpm = EconomyRules.FullPpm, int dealBp = EconomyRules.BasisPoints)
    {
      if (r.LegacyRules) return LegacyValue(r, mix);
      ProductEconomy p = r.Product(productId);
      if (p == null || !r.IsValidMix(mix)) return 0;
      if (satPpm < 0) satPpm = 0;
      if (dealBp < 0) dealBp = 0;
      decimal variable = (decimal)mix * p.PricePerCan * r.QualityBp(p.Quality) / EconomyRules.BasisPoints
        * satPpm / EconomyRules.FullPpm * dealBp / EconomyRules.BasisPoints;
      decimal price = Math.Round(r.PriceBase + variable, MidpointRounding.AwayFromZero);
      return price >= long.MaxValue ? long.MaxValue : price <= 0 ? 0 : (long)price;
    }

    /// <summary>What the dealer banks for one pack: floor(value × (1 − cut)). Legacy dealer only.</summary>
    public static long DealerPayout(EconomyRules r, int mix) =>
      MulBpFloor(PackValue(r, mix), EconomyRules.BasisPoints - r.DealerCutBp);

    /// <summary>floor(amount × bp / 10,000) for amount ≥ 0, without overflow. Negative input gives 0.</summary>
    public static long MulBpFloor(long amount, int bp)
    {
      if (amount <= 0 || bp <= 0) return 0;
      return (long)decimal.Floor((decimal)amount * bp / EconomyRules.BasisPoints);
    }
  }
}
