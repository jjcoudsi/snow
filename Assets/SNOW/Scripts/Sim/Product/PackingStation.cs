// Snow.Sim product: the packing bench (W2-04). Ported from SnowGame.Play's "mix and packing at a
// bench" block: hold to fill a timer; each full timer packs one six-pack with the chosen mix, using
// carried cans first and then the bench stash's cans, paying the per-pack cost, raising stash heat.
// Abstract by design: a timer, a mix number and can counts. No production steps.
// M1 (GAME_PLAN 5.2): mix 1-6 only, packing is free (cost 0 from data), the bench packs the chosen product
// from that product's loose cans, and the mix keys work only at the bench.
namespace Snow.Sim
{
  public enum PackOutcome
  {
    /// <summary>Timer still filling (or not packing).</summary>
    None,
    /// <summary>A pack was made.</summary>
    Packed,
    /// <summary>Mix is higher than the special cans in the bag plus this stash.</summary>
    NotEnoughCans,
    /// <summary>Could not pay the per-pack cost.</summary>
    CantPay,
    Invalid,
  }

  public readonly struct PackResult
  {
    public readonly PackOutcome Outcome;
    public readonly int Mix;
    /// <summary>Special cans that were available (bag + stash) when the timer completed.</summary>
    public readonly int Available;
    /// <summary>The bag was full, so the new pack went into the stash.</summary>
    public readonly bool ToStash;
    public readonly double HeatAdded;
    public PackResult(PackOutcome outcome, int mix, int available, bool toStash, double heatAdded)
    { Outcome = outcome; Mix = mix; Available = available; ToStash = toStash; HeatAdded = heatAdded; }
  }

  /// <summary>One player's bench. Only the timer lives here (transient: a load starts it at 0, like
  /// releasing the key); the mix is saved in <see cref="PlayerState.PackMix"/>.</summary>
  public sealed class PackingStation
  {
    public readonly EconomyRules Rules;
    /// <summary>0..1 timer for the current pack (today's packT, drawn as the HUD bar).</summary>
    public double Progress { get; private set; }

    public PackingStation(EconomyRules rules) { Rules = rules ?? throw new System.ArgumentNullException(nameof(rules)); }

    /// <summary>Z: one less special can per pack. Under bench-only rules nothing changes away from the bench.</summary>
    public int MixDown(PlayerState p, bool atBench = true) => ChangeMix(p, -1, atBench);

    /// <summary>X: one more special can per pack. Under bench-only rules nothing changes away from the bench.</summary>
    public int MixUp(PlayerState p, bool atBench = true) => ChangeMix(p, +1, atBench);

    int ChangeMix(PlayerState p, int delta, bool atBench)
    {
      if (Rules.MixKeysBenchOnly && !atBench) return Rules.ClampMix(p.PackMix);
      return p.PackMix = Rules.ClampMix(p.PackMix + delta);
    }

    public void Cancel() => Progress = 0;

    /// <summary>
    /// Advance the bench by <paramref name="dt"/> real seconds. Not holding resets the timer. When the
    /// timer completes it resets and one pack attempt resolves (today's rules, in today's order):
    /// mix &gt; cans available → NotEnoughCans; cost not paid → CantPay; else pack it.
    /// </summary>
    public PackResult Tick(double dt, bool holding, PlayerState player, Inventory bag, Wallet wallet, Stash stash,
      string productId = null)
    {
      if (!holding || player == null || bag == null || wallet == null || stash == null || !stash.State.Owned)
      {
        Progress = 0;
        return default;
      }
      if (dt > 0) Progress += Rules.PackSeconds > 0 ? dt / Rules.PackSeconds : 1;
      if (Progress < 1 - 1e-9) return default; // tolerance: 26 × (0.05 / 1.3) must complete on tick 26
      Progress = 0;
      return PackOne(player, bag, wallet, stash, productId);
    }

    /// <summary>One pack attempt with no timer (tests, dev tools). <paramref name="productId"/> null = the
    /// default product (legacy: the only one). M1: an unknown product, or a mix that is not 1-6, is Invalid.</summary>
    public PackResult PackOne(PlayerState player, Inventory bag, Wallet wallet, Stash stash, string productId = null)
    {
      if (player == null || bag == null || wallet == null || stash == null) return new PackResult(PackOutcome.Invalid, 0, 0, false, 0);
      int mix = Rules.ClampMix(player.PackMix);
      string id = productId ?? Rules.ProductId;
      if (!Rules.IsValidPack(new PackItem(id, mix))) return new PackResult(PackOutcome.Invalid, mix, 0, false, 0);
      int fromBag = bag.LooseCansOf(id);
      int available = fromBag + stash.LooseCansOf(id);
      if (mix > available) return new PackResult(PackOutcome.NotEnoughCans, mix, available, false, 0);
      if (Rules.PackCost > 0 && wallet.TrySpend(Rules.PackCost) != MoneyResult.Ok)
        return new PackResult(PackOutcome.CantPay, mix, available, false, 0);

      int need = mix;
      need -= bag.TakeCans(id, need < fromBag ? need : fromBag);
      if (need > 0) stash.TakeCans(id, need);

      var pack = new PackItem(id, mix);
      bool toStash = !bag.TryAdd(pack);
      if (toStash) stash.AddPack(pack);
      double heat = Rules.StashHeatPerSpecial * mix;
      stash.State.Heat += heat;
      return new PackResult(PackOutcome.Packed, mix, available, toStash, heat);
    }
  }
}
