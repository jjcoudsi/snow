// Snow.Sim raids: numbers for stash heat, raids and the dealer (W2-06). Legacy() = SnowConfig defaults.
// Raids are behind RaidsEnabled (false by default: GAME_PLAN keeps raids off until M4).
namespace Snow.Sim
{
  public sealed class RaidRules
  {
    /// <summary>Feature flag. False: heat still builds, but no raid is ever scheduled.</summary>
    public bool RaidsEnabled = false;

    // Stash heat (SnowConfig.heatStoredHour, heatNightDecay, raidLine, bribeHeat; +15 on a street seizure).
    public double HeatPerSpecialPerGameHour = 0.12;
    public double NightDecay = 30;
    public double RaidLine = 100;
    public double BribeHeatCut = 50;
    public double SearchSeizureHeat = 15;

    // Raid timing. Warning in game minutes (raidWarning 2 h); squad leaves 30 game min before.
    public int WarningMinutes = 120;
    public int SquadLeadMinutes = 30;
    /// <summary>G-04: a raid must happen by this minute of the day (21:30, before today's 22:00 day end);
    /// heat that crosses later waits for the next day. -1 = no day end (24 h clock).</summary>
    public int LatestRaidMinute = 21 * 60 + 30;
    /// <summary>AI-08: real seconds after raid time before the raid resolves with whoever arrived.</summary>
    public double TimeoutSec = 90;
    public int SquadSize = 3;
    public double ArriveRadiusM = 1.5;
    /// <summary>Squad cop k stands at stash + ((k − 1) × spacing, 0, depth).</summary>
    public double SquadSpacingM = 1.5, SquadDepthM = 2;

    // Heat after a raid (today: 30 after a seizure, 20 after nothing found).
    public double HeatAfterSeizure = 30;
    public double HeatAfterNothing = 20;
    /// <summary>Repelled or abandoned raids (new outcomes): same as a seizure so a raid does not re-fire at once.</summary>
    public double HeatAfterRepelled = 30;

    // Dealer (SnowConfig.dealerPrice, dealerRep, dealerSellSecs, dealerStock, dealerArrest, copSight × 0.7).
    public long DealerPrice = 350;
    public int DealerRep = 3;
    public double DealerSellSec = 12;
    public int DealerStock = 10;
    public float DealerArrestChance = 0.3f;
    public double DealerCopRadiusM = 14;

    public static RaidRules Legacy() => new RaidRules();
  }

  /// <summary>String ids the raid and dealer rules emit (strings/en.json). The dealer is not Dex (Dex is the M1 supplier).</summary>
  public static class RaidText
  {
    public const string FromPike = "pike";
    public const string FromScanner = "scanner";
    public const string FromDealer = "dealer";
    public const string Warning = "raid.warning";
    public const string SquadMoving = "raid.squadMoving";
    public const string Seized = "raid.seized";
    public const string Nothing = "raid.nothing";
    public const string Repelled = "raid.repelled";
    public const string Abandoned = "raid.abandoned";
    public const string DealerHired = "dealer.hired";
    public const string DealerJailed = "dealer.jailed";
  }
}
