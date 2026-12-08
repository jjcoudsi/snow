// Snow.Sim police (M1-09): Known K, the Lookout Sheet (GAME_PLAN 9.4, D21).
// On stars reaching 0: K = max(K, 0.3 + 0.2 W_peak). While W = 0, K fades 0.0025 per real second.
// Clear it: wait; outfit change unseen (K x 0.3, once per Known episode); Pike's $150 clean filing fee
// (K = 0, needs W = 0, once per game day); sleeping halves it. A regular's snitch sets K = max(K, 0.6).
// K is read by Awareness (sight, fill, recognition). M1 rules only.
namespace Snow.Sim.Police
{
  /// <summary>Result of Pike's filing fee.
  /// NotKnown: K is already 0, so Pike takes nothing (and the day is not used).</summary>
  public enum BribeResult { Ok, Wanted, AlreadyToday, CantAfford, NoWallet, NotKnown }

  /// <summary>Known rules over <see cref="PoliceState.Known"/>.</summary>
  public sealed class Known
  {
    /// <summary>Regulars.ApplyLoss pushes this note id (Value = K floor in basis points) when a regular snitches.</summary>
    public const string SnitchNoteId = "note.snitch";

    readonly PerceptionTuning _t;
    readonly int _player;

    public Known(PerceptionTuning tuning, int playerIndex = 0)
    {
      _t = tuning ?? new PerceptionTuning();
      _player = playerIndex;
    }

    static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;

    /// <summary>K after a wanted episode that peaked at <paramref name="peakStars"/>: 0.5 / 0.7 / 0.9 for 1/2/3.</summary>
    public float OnClearValue(int peakStars) => Clamp01(_t.KnownOnClearBase + _t.KnownOnClearPerPeakStar * peakStars);

    /// <summary>Stars reached 0: raise K and start a new Known episode (the outfit cut is available again).</summary>
    public void OnStarsCleared(PoliceState s, int peakStars)
    {
      float k = OnClearValue(peakStars);
      if (k > s.Known) s.Known = k;
      s.OutfitUsedThisEpisode = false;
    }

    /// <summary>Fade while W = 0 (<paramref name="realDt"/> in real seconds).</summary>
    public void Tick(PoliceState s, float realDt)
    {
      if (!(realDt > 0f) || s.StarLevel > 0 || s.Known <= 0f) return;
      s.Known = System.Math.Max(0f, s.Known - _t.KnownFadePerSec * realDt);
      if (s.Known <= 0f) s.OutfitUsedThisEpisode = false;
    }

    /// <summary>Outfit changed at the wardrobe. Unseen and not yet used this episode: K x 0.3. Returns whether K dropped.</summary>
    public bool OutfitChanged(PoliceState s, bool seen)
    {
      if (seen || s.Known <= 0f) return false;
      if (_t.KnownOutfitOncePerEpisode && s.OutfitUsedThisEpisode) return false;
      s.Known = Clamp01(s.Known * _t.KnownOutfitMul);
      s.OutfitUsedThisEpisode = true;
      return true;
    }

    /// <summary>Sleeping halves K.</summary>
    public void Slept(PoliceState s) => s.Known = Clamp01(s.Known * _t.KnownSleepMul);

    /// <summary>A regular snitched: K = max(K, floor) (floor defaults to customers.snitch.knownFloor).</summary>
    public void Snitched(PoliceState s, float floor = -1f)
    {
      float f = floor >= 0f ? Clamp01(floor) : _t.KnownSnitchFloor;
      if (f > s.Known) s.Known = f;
    }

    /// <summary>Routes sim events: the regulars' snitch note sets the floor from its Value (basis points). Returns true if handled.</summary>
    public bool OnEvent(PoliceState s, in SimEvent e)
    {
      if (e.Kind != SimEventKind.Note || e.Text != SnitchNoteId) return false;
      Snitched(s, e.Value > 0 ? e.Value / 10000f : -1f);
      return true;
    }

    /// <summary>Pike's filing fee: W must be 0, K above 0 (else NotKnown, no charge), once per game day, $150 from
    /// the clean wallet. Sets K to 0.</summary>
    public BribeResult PikeBribe(PoliceState s, IWallet wallet, int gameDay, EventQueue events = null)
    {
      if (wallet == null) return BribeResult.NoWallet;
      if (s.StarLevel > _t.PikeRequiresStars) return BribeResult.Wanted;
      if (_t.PikeOncePerGameDay && s.LastBribeDay == gameDay) return BribeResult.AlreadyToday;
      if (s.Known <= 0f) return BribeResult.NotKnown; // nothing on the sheet: no charge
      if (!wallet.TrySpend(_t.PikeBribeCost, _t.PikeBribeCleanOnly)) return BribeResult.CantAfford;
      s.LastBribeDay = gameDay;
      s.Known = Clamp01(_t.PikeSetsKnown);
      s.OutfitUsedThisEpisode = false;
      events?.Push(new SimEvent(SimEventKind.Note, _player, text: "note.pikeFiled", value: (int)_t.PikeBribeCost));
      return BribeResult.Ok;
    }
  }
}
