// Snow.Sim UI (M1-16): the calm gate (GAME_PLAN 6.2, D8). Save anywhere when calm: 0 stars, not being
// searched, not in a sale panel or conversation, no caller dialling, on the ground. Otherwise Save is
// greyed out with the reason. Autosave triggers that fire while not calm wait until calm.
using Snow.Sim.Story;

namespace Snow.Sim.UI
{
  /// <summary>Everything the gate looks at. The Runtime fills the frame facts the Sim can't see.</summary>
  public struct SaveGateInput
  {
    public int Stars;
    /// <summary>Grey stars (cops working the last known position) or any cop in search mode.</summary>
    public bool Searching;
    /// <summary>Held in a stop-and-search.</summary>
    public bool InStop;
    public bool InSale;
    public bool InTalk;
    public bool CallerDialing;
    public bool Grounded;
    public bool RaidLive;
    /// <summary>A result screen is up or the run is not in Playing.</summary>
    public bool Busy;

    /// <summary>Reads the saved state; the frame facts (sale, talk, caller, ground) come from the caller.</summary>
    public static SaveGateInput From(GameState s, bool inSale, bool inTalk, bool callerDialing, bool grounded)
    {
      var i = new SaveGateInput { InSale = inSale, InTalk = inTalk, CallerDialing = callerDialing, Grounded = grounded };
      if (s == null) { i.Busy = true; return i; }
      var p = s.Police;
      if (p != null)
      {
        i.Stars = p.StarLevel > 0 ? p.StarLevel : p.Wanted ? 1 : 0;
        i.Searching = p.Searching || p.AnySearching;
        i.InStop = p.InStop;
      }
      var pl = s.Player(0);
      if (pl != null && pl.Stars > i.Stars) i.Stars = pl.Stars;
      i.RaidLive = s.Raids != null && s.Raids.Active != null && s.Raids.Active.SquadSent;
      i.Busy = s.Story != null && s.Story.Phase != RunPhase.Playing;
      return i;
    }
  }

  public readonly struct SaveGateResult
  {
    public readonly bool Ok;
    /// <summary>Why saving is refused (string id), or null when Ok.</summary>
    public readonly string ReasonId;

    SaveGateResult(bool ok, string reason) { Ok = ok; ReasonId = reason; }

    public static readonly SaveGateResult Calm = new SaveGateResult(true, null);
    public static SaveGateResult No(string reasonId) => new SaveGateResult(false, reasonId);
  }

  /// <summary>The calm check plus the pending-autosave latch. Not saved: a pending autosave is lost on quit.</summary>
  public sealed class SaveGate
  {
    /// <summary>Most urgent reason first.</summary>
    public static SaveGateResult Check(in SaveGateInput i)
    {
      if (i.Stars > 0) return SaveGateResult.No(UiIds.SaveBlockedStars);
      if (i.InStop || i.Searching) return SaveGateResult.No(UiIds.SaveBlockedSearch);
      if (i.InSale) return SaveGateResult.No(UiIds.SaveBlockedSale);
      if (i.InTalk) return SaveGateResult.No(UiIds.SaveBlockedTalk);
      if (i.CallerDialing) return SaveGateResult.No(UiIds.SaveBlockedCaller);
      if (!i.Grounded) return SaveGateResult.No(UiIds.SaveBlockedAir);
      if (i.RaidLive) return SaveGateResult.No(UiIds.SaveBlockedRaid);
      if (i.Busy) return SaveGateResult.No(UiIds.SaveBlockedBusy);
      return SaveGateResult.Calm;
    }

    /// <summary>The autosave trigger waiting for calm (story beat id, "sleep", ...), or null.</summary>
    public string PendingAutosave { get; private set; }

    /// <summary>An autosave trigger fired. A newer trigger replaces an older pending one (one autosave covers both).</summary>
    public void RequestAutosave(string reason) => PendingAutosave = string.IsNullOrEmpty(reason) ? "auto" : reason;

    /// <summary>Call every frame: returns true (and clears the latch) once the pending autosave may run.</summary>
    public bool TryTakeAutosave(in SaveGateInput now, out string reason)
    {
      reason = PendingAutosave;
      if (reason == null || !Check(now).Ok) { reason = null; return false; }
      PendingAutosave = null;
      return true;
    }

    public void Clear() => PendingAutosave = null;
  }
}
