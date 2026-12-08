// Snow.Sim economy: pack value and whole-dollar arithmetic (W2-04, today's formula).
// M1-02 adds the M1 pack price (quality, saturation, deal ratio) behind EconomyRules.LegacyRules == false.
namespace Snow.Sim
{
  public static class Prices
  {
    /// <summary>Today's pack value: priceBase + priceSpecial × mix (SnowGame.PackValue).</summary>
    public static long PackValue(EconomyRules r, int mix) => r.PriceBase + r.PricePerSpecial * (mix < 0 ? 0 : mix);

    /// <summary>What the dealer banks for one pack: floor(value × (1 − cut)).</summary>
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
