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

    // ---- M1-08 (PoliceRules.LegacyRules == false) ----
    /// <summary>M1 stars 0..cap (W). Legacy rules leave it 0 and use <see cref="Wanted"/>.</summary>
    public int StarLevel;
    /// <summary>Known K 0..1 (written by M1-09 Known; read here for sight, fill and recognition).</summary>
    public float Known;
    /// <summary>Where the player stood when the searching cop called "Hold it" (flee distance is measured from here).</summary>
    public V3 StopAnchor;
    /// <summary>Seconds since the current "Hold it" (sprint-flee grace).</summary>
    public float StopCallT;

    // ---- M1-09 escape and Known ----
    /// <summary>Stars are grey: no cop has seen the player for lostSightSec; cops work the LKP.</summary>
    public bool Searching;
    /// <summary>Last known position (the ghost marker). Follows the player while seen and during the grace.</summary>
    public V3 Lkp;
    /// <summary>Seconds no cop has seen the player while wanted.</summary>
    public float EscapeUnseenT;
    /// <summary>Seconds a cop has seen the player continuously while Searching (re-sight after seenSec).</summary>
    public float ResightT;
    /// <summary>Hide progress E toward T(W).</summary>
    public float HideE;
    /// <summary>Highest stars this wanted episode (sets K on clear).</summary>
    public int PeakStars;
    /// <summary>The outfit change already cut K this Known episode.</summary>
    public bool OutfitUsedThisEpisode;
    /// <summary>The outfit escape bonus (E += 0.4 T) was used this wanted episode (M1-09 F1: once per episode).</summary>
    public bool OutfitEscapeUsed;
    /// <summary>Game day of the last Pike filing fee (-1 = never).</summary>
    public int LastBribeDay = -1;

    /// <summary>Search radius for the HUD and the brains (15 + 10W m), 0 when not wanted.</summary>
    public float SearchRadius(PerceptionTuning t) => StarLevel > 0 && t != null ? t.SearchRadius(StarLevel) : 0f;

    /// <summary>Stars shown to the player: M1 stars, else today's single WANTED level.</summary>
    public int Stars(PoliceTuning t) => StarLevel > 0 ? StarLevel : Wanted ? t.WantedStars : 0;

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
