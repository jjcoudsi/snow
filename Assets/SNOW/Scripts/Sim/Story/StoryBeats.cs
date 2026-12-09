// Snow.Sim story (M1-03 skeleton; M1-04 fills it): the 18 M1 beats of GAME_PLAN 4.3 and the stage-2
// gate hook (GAME_PLAN 2, tuning.stageGate). Fired beats are world flags "beat.NN", so they save with
// WorldState.Flags and need no new state. Triggers, texts and conversations are M1-04's (Opening.cs).
using System;
using System.Globalization;

namespace Snow.Sim.Story
{
  /// <summary>GAME_PLAN 4.3 beat numbers (values are the table's #). Append only.</summary>
  public enum Beat
  {
    Wake = 0,
    OpeningTexts = 1,
    MeetDex = 2,
    DexFront = 3,
    FirstBuyer = 4,
    FirstSale = 5,
    StreetHustle = 6,
    PatrolCrosses = 7,
    FirstRisk = 8,
    SleepHint = 9,
    FirstRegular = 10,
    FirstChase = 11,
    PayDex = 12,
    SecondProduct = 13,
    VinceCameo = 14,
    SchedulingSqueeze = 15,
    Pistol = 16,
    StageGate = 17,
  }

  /// <summary>tuning.stageGate numbers.</summary>
  public sealed class StageGateRules
  {
    public bool NeedsDexFirstFrontRepaid = true;
    public int NeedsRegularTrust = 40;
    public int MinDay = 2;
    public bool Autosave = true;

    public static StageGateRules FromDefs(GameDefs defs)
    {
      var r = new StageGateRules();
      if (defs == null) return r;
      Tuning t = defs.Data;
      r.NeedsDexFirstFrontRepaid = t.Bool("tuning.stageGate.needsDexFirstFrontRepaid", r.NeedsDexFirstFrontRepaid);
      r.NeedsRegularTrust = t.Int("tuning.stageGate.needsRegularTrust", r.NeedsRegularTrust);
      r.MinDay = t.Int("tuning.stageGate.minDay", r.MinDay);
      r.Autosave = t.Bool("tuning.stageGate.autosave", r.Autosave);
      return r;
    }
  }

  /// <summary>Beat bookkeeping and the stage-2 gate. Stateless: fired beats live in WorldState.Flags.</summary>
  public static class StoryBeats
  {
    public const int Count = 18;

    /// <summary>"beat.03" for beat 3 (flag id; also the BeatFired event cue).</summary>
    public static string FlagId(Beat b) =>
      IsValid(b) ? FlagIds[(int)b] : "beat." + ((int)b).ToString("00", CultureInfo.InvariantCulture);

    // Built once (immutable): HasFired runs every frame through the job list, so no string per call.
    static readonly string[] FlagIds = BuildFlagIds();
    static string[] BuildFlagIds()
    {
      var a = new string[Count];
      for (int i = 0; i < Count; i++) a[i] = "beat." + i.ToString("00", CultureInfo.InvariantCulture);
      return a;
    }

    public static bool IsValid(Beat b) => (int)b >= 0 && (int)b < Count;

    public static bool HasFired(WorldState world, Beat b) => world != null && IsValid(b) && world.HasFlag(FlagId(b));

    /// <summary>Marks the beat fired and pushes BeatFired (cue = flag id, value = beat #). False if it had fired.</summary>
    public static bool Fire(WorldState world, Beat b, EventQueue events = null, int player = -1)
    {
      if (world == null || !IsValid(b) || !world.SetFlag(FlagId(b))) return false;
      events?.Push(new SimEvent(SimEventKind.BeatFired, player, cue: FlagId(b), value: (int)b));
      return true;
    }

    /// <summary>Highest beat fired so far, or -1.</summary>
    public static int Latest(WorldState world)
    {
      for (int i = Count - 1; i >= 0; i--) if (HasFired(world, (Beat)i)) return i;
      return -1;
    }

    /// <summary>Stage-2 gate hook (GAME_PLAN 2): Dex's first front repaid, one regular at trust ≥ 40
    /// (pass Regulars.StageGateTrustMet()), and day ≥ 2. M1-04's StageGate fires beat 17 when true.</summary>
    public static bool Stage2GateOpen(StageGateRules rules, DexState dex, bool regularAtTrust, int day)
    {
      if (rules == null) throw new ArgumentNullException(nameof(rules));
      if (rules.NeedsDexFirstFrontRepaid && (dex == null || !dex.FirstFrontRepaid)) return false;
      if (rules.NeedsRegularTrust > 0 && !regularAtTrust) return false;
      return day >= rules.MinDay;
    }
  }
}
