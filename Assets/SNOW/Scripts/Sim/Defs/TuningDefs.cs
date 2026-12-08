// Snow.Sim defs: typed views of the tuning blocks the Wave 2 ports (W2-04..08) read.
// Everything else stays reachable by path through GameDefs.Data (see Tuning).
using System.Collections.Generic;

namespace Snow.Sim
{
  /// <summary>tuning.start: new-game values.</summary>
  public sealed class StartDefs
  {
    public long Dirty;
    public long Clean;
    public int Day;
    /// <summary>Minutes after midnight.</summary>
    public int TimeMinute;
    public string Spawn;
  }

  /// <summary>tuning.clock. Times are minutes after midnight.</summary>
  public sealed class ClockDefs
  {
    /// <summary>Real seconds per 24 h game day (900).</summary>
    public double DaySec;
    public int ResetMinute;
    public int LightsOutFrom, LightsOutTo;
    public int NightFrom, NightTo;
  }

  /// <summary>tuning.sleep and tuning.passOut. Times are minutes after midnight.</summary>
  public sealed class RestDefs
  {
    public int SleepFrom, SleepTo, SleepWakeMinute;
    public bool SleepHealFull, SleepAutosave;
    public int PassOutAt, PassOutWakeMinute;
    public string PassOutWakeAt;
    public double PassOutDirtyLossFrac;
    public long PassOutCashFloor;
  }

  /// <summary>tuning.carry, tuning.packing and tuning.laundering (W2-04).</summary>
  public sealed class EconomyDefs
  {
    public int CarryPacks;
    public int CarryLooseCans;
    public long PackingCost;
    public double PackingSecPerPack;
    public int MixMin, MixMax, MixDefault;
    public bool PackingBenchOnly;
    public readonly List<string> LaunderMachines = new List<string>();
    /// <summary>Clean dollars per dirty dollar (0.85). Callers round to whole dollars.</summary>
    public double CleanPerDirty;
    public long LaunderCapPerMachinePerDay;
    public long LaunderMinDirty;
  }

  /// <summary>customers.orders and customers.trust (W2-05).</summary>
  public sealed class OrderDefs
  {
    public int MaxOpenTotal;
    public int MaxOpenPerCustomer;
    public double DueGameHours;
    public bool NeedsSupply;
    public int TrustStart, TrustMax;
    public int TrustOnTimeGain, TrustGainScale;
    public int TrustLateGain;
    public double TrustLateWindowGameHours;
    public int TrustRefusedLoss, TrustMissedLoss;
  }

  /// <summary>police.json basics (W2-07). Star-indexed arrays are sized max+1; index 0 unused.</summary>
  public sealed class PoliceDefs
  {
    public int StarsCap;
    public int StarsMax;
    public double SightRangeM, SightHalfAngleDeg, SightNearRadiusM;
    public double StopSearchSec, StopFleeDistanceM;
    public double FindBase, FindPerSpecial, FindMax;
    public double LostSightSec;
    /// <summary>escape.hideSec by star level; 0 where the data has none.</summary>
    public double[] HideSec = new double[1];
    public long PikeBribeCost;

    public double HideSecFor(int stars) => stars >= 0 && stars < HideSec.Length ? HideSec[stars] : 0;
  }
}
