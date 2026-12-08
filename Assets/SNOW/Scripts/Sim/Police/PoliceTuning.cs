// Snow.Sim police (W2-07): the numbers today's police rules use. Defaults are SnowConfig's values
// (and the literals inlined in SnowGame.Play.cs), so a port with default tuning plays the same.
// M1-08 replaces these with police.json (Awareness / WantedSystem / Search).
using System;

namespace Snow.Sim.Police
{
  /// <summary>Tuning for the legacy police rules. Plain data; copy SnowConfig values in on the Runtime side.</summary>
  [Serializable]
  public sealed class PoliceTuning
  {
    // suspicion (SnowConfig)
    /// <summary>Per second, seen close by a cop while carrying product.</summary>
    public float SuspRate = 55f;
    /// <summary>Per second, seen by any cop holding the pistol.</summary>
    public float SuspGun = 20f;
    /// <summary>Instant suspicion when a cop sees a deal (handing Dex packs, an order drop).</summary>
    public float SuspDeal = 70f;
    /// <summary>Per second, while nothing raises suspicion.</summary>
    public float SuspDecay = 16f;
    /// <summary>Metres: cops notice product on you this close.</summary>
    public float NoticeRange = 11f;
    /// <summary>Seconds out of sight to lose a chase or a searching cop.</summary>
    public float LoseSecs = 6f;
    /// <summary>Find chance per pack = special/6 * SearchSkill.</summary>
    public float SearchSkill = 0.95f;
    public float BackupSecs = 5f;
    public int CopMax = 9;

    // literals from SnowGame.Play.cs
    public float SuspMax = 100f;
    public float SprintMul = 1.4f;
    /// <summary>Product or bench item in hand (hotbar slot 2 or 3).</summary>
    public float ProductInHandMul = 1.5f;
    /// <summary>A searching cop this close starts the stop.</summary>
    public float StopReach = 1.9f;
    /// <summary>Length of the frozen stop before the search resolves.</summary>
    public float StopSecs = 1.6f;
    /// <summary>A searching cop only loses you beyond this distance (and without sight).</summary>
    public float SearchLoseDist = 12f;
    /// <summary>A hostile cop with a clear line within this range keeps the chase alive.</summary>
    public float ChaseRange = 40f;
    /// <summary>Cops within this range of the player turn hostile on instant wanted.</summary>
    public float HostileRadius = 60f;
    /// <summary>Suspicion after losing a chase.</summary>
    public float SuspAfterLost = 40f;
    /// <summary>Suspicion after slipping a searching cop.</summary>
    public float SuspAfterSlip = 50f;
    /// <summary>Backup timer after a cop goes down is cut to at most this.</summary>
    public float BackupAfterDown = 1.5f;
    /// <summary>Backup spawns at a node in [BackupMinDist, BackupMaxDist] from the player (Runtime picks the node).</summary>
    public float BackupMinDist = 28f;
    public float BackupMaxDist = 50f;
    /// <summary>Fewer hostile cops than this brings backup.</summary>
    public int BackupBelowHostiles = 2;
    /// <summary>Stars while wanted. Today's game has one level (WANTED); M1-08 brings 1-3.</summary>
    public int WantedStars = 1;
    /// <summary>Specials per pack the find chance divides by.</summary>
    public int PackSize = 6;
  }
}
