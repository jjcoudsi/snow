// Snow.Sim UI (M1-16): shared readings of GameState so the HUD and the save gate never disagree.
using Snow.Sim.Police;

namespace Snow.Sim.UI
{
  public static class UiRules
  {
    static readonly PoliceTuning DefaultPolice = new PoliceTuning();

    /// <summary>Stars shown and gated on: the police's stars (M1 stars, else the legacy WANTED level) or the
    /// player's own (dev "stars N"), whichever is higher.</summary>
    public static int Stars(GameState s, PoliceTuning t = null, int player = 0)
    {
      if (s == null) return 0;
      int n = s.Police != null ? s.Police.Stars(t ?? DefaultPolice) : 0;
      var p = s.Player(player);
      return p != null && p.Stars > n ? p.Stars : n;
    }
  }
}
