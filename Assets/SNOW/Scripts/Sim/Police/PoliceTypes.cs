// Snow.Sim police (W2-07): plain records the police rules read and write.
// Sim cannot raycast: the Runtime fills each cop's Sees / ClearLine every frame before calling the rules.
using System;

namespace Snow.Sim.Police
{
  /// <summary>What a cop is doing (today's mode strings as an enum). Append only (saved).
  /// Investigate (M1-08): walking to a heard sound or a caller's spot, then looking around.</summary>
  public enum CopMode { Patrol, Search, Hostile, Raid, Down, Investigate }

  /// <summary>Brain state (M1-10, CopBrain), finer than <see cref="CopMode"/>. Append only (saved).</summary>
  public enum BrainState { Patrol, Notice, Investigate, Stop, Frisk, Chase, Engage, Hold, SearchLkp, Return, Despawn, Down, Raid }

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

    // ---- M1-08 perception ----
    /// <summary>Input: ground-plane facing (need not be unit length). Zero = sees only within the near radius.</summary>
    public V2 Facing;
    /// <summary>Input: walls between this cop and the player for hearing (-1 = unknown: 0 if ClearLine, else 1).</summary>
    public int WallsToPlayer = -1;
    /// <summary>Awareness meter 0..MeterMax. Only filled while this cop sees the player.</summary>
    public float Awareness;
    /// <summary>Seconds since this cop last saw the player (drives decay).</summary>
    public float UnseenT;
    /// <summary>Seconds until a heard sound turns into Investigate (-1 = nothing pending).</summary>
    public float HeardT = -1f;
    public V3 HeardPos;
    /// <summary>Where an investigating cop goes (the sound or caller spot, never the live player).</summary>
    public V3 InvestigatePos;
    /// <summary>Look-around seconds left once at <see cref="InvestigatePos"/>.</summary>
    public float InvestigateT;
    /// <summary>Seconds since this investigation started (times out at InvestigateMaxSec).</summary>
    public float InvestigateAge;

    // ---- M1-10 brain (CopBrain) ----
    public BrainState Brain;
    /// <summary>Spawned as backup (walks back and despawns out of view when stars clear).</summary>
    public bool IsBackup;
    /// <summary>Patrol: node walked to / node came from (-1 = none).</summary>
    public int PatrolNode = -1, PatrolFrom = -1;
    /// <summary>Current destination the brain gave the Runtime.</summary>
    public V3 Dest;
    /// <summary>Stuck watchdog: where the cop was when the window started, seconds in the window, strikes.</summary>
    public V3 StuckFrom;
    public float StuckT;
    public int StuckStrikes;
    /// <summary>Holds a shooter token (max 2, CopAccuracy.AssignShooters).</summary>
    public bool Shooter;
    /// <summary>Seconds aimed (telegraph) / until next shot / melee cooldown / arrest contact / look-around.</summary>
    public float AimT, FireT, MeleeT, ArrestT, LookT;
    /// <summary>Lost sight since the last shot: the next shot always misses.</summary>
    public bool Reacquire = true;
    /// <summary>Sweep target around the LKP (valid while SweepSet).</summary>
    public V3 SweepPos;
    public bool SweepSet;
    /// <summary>Saw the player last frame (for Reacquire).</summary>
    public bool SawLast;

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

    // ---- M1-08 inputs (ignored by the legacy rules) ----
    public bool Crouched;
    /// <summary>Inside a trespass volume.</summary>
    public bool Trespassing;
    /// <summary>Lights Out (night) is on.</summary>
    public bool LightsOut;
    /// <summary>Pistol raised (aim held).</summary>
    public bool Aiming;
    /// <summary>Ground-plane aim direction while <see cref="Aiming"/>.</summary>
    public V2 AimDir;

    // ---- M1-09 escape inputs ----
    /// <summary>Inside an alley volume.</summary>
    public bool InAlley;
    /// <summary>Inside an interior via door-hide that no cop saw the player enter (the Runtime tracks the "unseen").</summary>
    public bool DoorHideUnseen;
    /// <summary>Not moving (for crouched-and-still).</summary>
    public bool Still;
  }

  /// <summary>Kinds of crime that can make the player wanted on the spot.
  /// Append only. M1 maps each kind to a star floor (WantedSystem.TriggerFor).</summary>
  public enum CrimeKind { Gunshot, HitCop, PunchCop, PunchCivilian, HitCivilian, AimAtCop, BulletNearCop, ResistArrest, ResistSearch }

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
    /// <summary>Product found: the Runtime applies the busted-on-a-search outcome (GAME_PLAN 7.5).</summary>
    public bool Found;
  }

  /// <summary>String ids (strings/en.json) and sound cues the rules emit.</summary>
  public static class PoliceText
  {
    public const string Stop = "cop.stop.a";
    public const string SearchClean = "cop.search.clean";
    public const string Lost = "note.lost";
    public const string Slipped = "note.slipped";
    public const string Wanted = "note.wanted";
    public const string BackupClosing = "note.backupClosing";
    public const string OfficerDown = "note.officerDown";
    // M1-08
    public const string Investigate = "cop.investigate.a";
    public const string HeardShot = "cop.heard.shot";
    public const string Fled = "cop.flee.a";
    public const string Called = "note.called";
    // M1-09
    public const string LostSight = "cop.lkp.a";
    public const string Resighted = "cop.resight.a";

    public const string CueBad = "bad";
    public const string CueWin = "win";
    // M1-19 cuts: Sfx ids the bridge plays as-is (no Pos: 2D, the player's own ears)
    /// <summary>One pat of the pat-down, at 3/16, 1/2 and 3/4 of the search timer (0.3, 0.8, 1.2 s of 1.6).</summary>
    public const string CueSearchPat = "searchPat";
    /// <summary>The hide ring appears (stars grey: cops lost sight).</summary>
    public const string CueHideEnter = "hideEnter";
    /// <summary>The hide ring passes a quarter; Value = quarters filled (1..4, the 4th drops the star).</summary>
    public const string CueHideTick = "hideTick";
    /// <summary>Re-sighted while the ring was up: the hide is broken.</summary>
    public const string CueHideBroken = "hideBroken";
  }
}
