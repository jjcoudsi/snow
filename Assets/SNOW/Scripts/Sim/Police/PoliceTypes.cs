// Snow.Sim police (W2-07): plain records the police rules read and write.
// Sim cannot raycast: the Runtime fills each cop's Sees / ClearLine every frame before calling the rules.
using System;

namespace Snow.Sim.Police
{
  /// <summary>What a cop is doing (today's mode strings as an enum).</summary>
  public enum CopMode { Patrol, Search, Hostile, Raid, Down }

  /// <summary>One cop as the rules see it. The Runtime owns movement; the rules own Mode and Lost.</summary>
  [Serializable]
  public sealed class CopRecord
  {
    /// <summary>Stable id (the Runtime's cop id; WorldState.AllocateId later).</summary>
    public int Id;
    public CopMode Mode = CopMode.Patrol;
    /// <summary>Feet position, written by the Runtime each frame.</summary>
    public V3 Pos;
    /// <summary>Perception input: player inside this cop's sight cone/range AND not blocked (today's CopSees).</summary>
    public bool Sees;
    /// <summary>Perception input: nothing blocks the line from this cop to the player, ignoring the cone (today's !LineBlocked).</summary>
    public bool ClearLine;
    /// <summary>Seconds a searching cop has been out of touch with the player.</summary>
    public float Lost;

    /// <summary>Not down and not on a raid run: counts as a patrol-capable witness in today's rules.</summary>
    public bool Active => Mode != CopMode.Down && Mode != CopMode.Raid;
  }

  /// <summary>What the rules need to know about the player this frame.</summary>
  public struct PolicePlayerInput
  {
    public V3 Pos;
    /// <summary>Any special cans or packs with specials carried (today's ProductOnYou).</summary>
    public bool HasProduct;
    public bool Sprinting;
    /// <summary>Hotbar slot 2 or 3 (product / bench item in hand).</summary>
    public bool ProductInHand;
    /// <summary>Pistol slot selected.</summary>
    public bool GunInHand;
  }

  /// <summary>Kinds of crime that can make the player wanted on the spot.</summary>
  public enum CrimeKind { Gunshot, HitCop, PunchCop }

  /// <summary>What the frame's tick wants the Runtime to do.</summary>
  public struct PoliceTickResult
  {
    /// <summary>The stop timer ran out: call <see cref="PoliceRules.ResolveStop"/> now.</summary>
    public bool StopDue;
    /// <summary>Spawn one hostile backup cop at a node BackupMinDist..BackupMaxDist from the player
    /// (or the police door), then <see cref="PoliceState.AddCop"/> it with <see cref="CopMode.Hostile"/>.</summary>
    public bool SpawnBackup;
  }

  /// <summary>Result of a finished stop-and-search.</summary>
  public struct StopOutcome
  {
    /// <summary>The cop that searched (-1 if there was none).</summary>
    public int CopId;
    /// <summary>Product found: the Runtime seizes loose cans and packs with specials, adds a strike and stash heat.</summary>
    public bool Found;
  }

  /// <summary>String ids and sound cues the rules emit. Ids marked NEW are not in strings/en.json yet.</summary>
  public static class PoliceText
  {
    public const string Stop = "cop.stop.a";
    public const string SearchClean = "cop.search.clean";
    public const string Lost = "note.lost";
    public const string Slipped = "note.slipped";          // NEW: "You slipped away."
    public const string Wanted = "note.wanted";            // NEW: "WANTED: the police are shooting!"
    public const string BackupClosing = "note.backupClosing"; // NEW: "Backup is closing in."
    public const string OfficerDown = "note.officerDown";  // NEW: "Officer down. More are coming."

    public const string CueBad = "bad";
    public const string CueWin = "win";
  }
}
