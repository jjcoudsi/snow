// Snow.Sim police (W2-07): saveable police state. Plain data; changed only by PoliceRules.
using System;
using System.Collections.Generic;

namespace Snow.Sim.Police
{
  /// <summary>Street suspicion, wanted, the stop in progress and the cops the rules track.</summary>
  [Serializable]
  public sealed class PoliceState
  {
    /// <summary>Street suspicion 0..SuspMax.</summary>
    public float Suspicion;
    public bool Wanted;
    /// <summary>Seconds no cop has seen or chased the player while wanted.</summary>
    public float LostT;
    /// <summary>Seconds until backup may spawn.</summary>
    public float BackupT;
    /// <summary>Seconds left in the stop (while <see cref="StopCopId"/> >= 0).</summary>
    public float StopT;
    /// <summary>Cop holding the player for a search, or -1.</summary>
    public int StopCopId = -1;
    public List<CopRecord> Cops = new List<CopRecord>();

    /// <summary>Stars shown to the player: today WANTED is one level.</summary>
    public int Stars(PoliceTuning t) => Wanted ? t.WantedStars : 0;

    /// <summary>The player is frozen in a stop-and-search.</summary>
    public bool InStop => StopCopId >= 0;

    public CopRecord AddCop(int id, V3 pos, CopMode mode = CopMode.Patrol)
    {
      var c = new CopRecord { Id = id, Pos = pos, Mode = mode };
      Cops.Add(c);
      return c;
    }

    public CopRecord Cop(int id)
    {
      for (int i = 0; i < Cops.Count; i++) if (Cops[i].Id == id) return Cops[i];
      return null;
    }

    public bool RemoveCop(int id)
    {
      for (int i = 0; i < Cops.Count; i++)
        if (Cops[i].Id == id) { Cops.RemoveAt(i); if (StopCopId == id) StopCopId = -1; return true; }
      return false;
    }

    /// <summary>A cop is running a search on the player (today's "search" mode).</summary>
    public bool AnySearching
    {
      get { for (int i = 0; i < Cops.Count; i++) if (Cops[i].Mode == CopMode.Search) return true; return false; }
    }
  }
}
