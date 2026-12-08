// Snow.Sim save (M1-15): value repair after a load (ARCHITECTURE §6 "SaveValidator clamps/repairs").
// SaveCodec refuses what the game cannot run without (missing modules, bad wallet, wrong seed); this
// pulls everything else back into range so a hand-edited or old file plays instead of failing:
// stars 0-3, Known 0-1, health 1-100, no empty or negative stacks, sane play time. In-range values are
// never touched, so a valid save loads byte-identical.
using System.Collections.Generic;

namespace Snow.Sim.Save
{
  public static class SaveValidator
  {
    public const int MaxStars = 3;

    /// <summary>Repairs <paramref name="s"/> in place and returns how many values it changed.</summary>
    public static int Repair(GameState s)
    {
      if (s == null) return 0;
      int n = 0;
      if (double.IsNaN(s.PlaySeconds) || double.IsInfinity(s.PlaySeconds) || s.PlaySeconds < 0) { s.PlaySeconds = 0; n++; }
      if (s.Players != null)
        foreach (PlayerState p in s.Players)
        {
          if (p == null) continue;
          n += ClampInt(ref p.Stars, 0, MaxStars);
          n += Clamp01(ref p.Known);
          n += ClampInt(ref p.Health, 1, 100);
          if (p.Inventory != null) { n += Packs(p.Inventory.Packs); n += Cans(p.Inventory.LooseCans); }
        }
      if (s.Police != null)
      {
        n += ClampInt(ref s.Police.StarLevel, 0, MaxStars);
        n += Clamp01(ref s.Police.Known);
      }
      if (s.World?.Stashes != null)
        foreach (StashState st in s.World.Stashes)
          if (st != null) { n += Packs(st.Packs); n += Cans(st.LooseCans); }
      return n;
    }

    static int ClampInt(ref int v, int lo, int hi)
    {
      if (v < lo) { v = lo; return 1; }
      if (v > hi) { v = hi; return 1; }
      return 0;
    }

    static int Clamp01(ref float v)
    {
      if (float.IsNaN(v) || v < 0f) { v = 0f; return 1; }
      if (v > 1f) { v = 1f; return 1; }
      return 0;
    }

    static int Packs(List<PackStack> list)
    {
      if (list == null) return 0;
      return list.RemoveAll(p => p.Count <= 0 || string.IsNullOrEmpty(p.ProductId));
    }

    static int Cans(List<CanStack> list)
    {
      if (list == null) return 0;
      return list.RemoveAll(c => c.Count <= 0 || string.IsNullOrEmpty(c.ProductId));
    }
  }
}
