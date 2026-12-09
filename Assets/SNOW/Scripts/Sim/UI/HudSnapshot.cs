// Snow.Sim UI (M1-16): the per-frame HUD view model (GAME_PLAN 11.2; ARCHITECTURE §7; ui-programmer wave 1 §2).
// Built once per frame from GameState plus the frame facts the Sim can't see (HudFacts). Read-only to
// views, which compare-before-set. The builder double-buffers two snapshots so building allocates
// nothing after warm-up: a snapshot stays unchanged until the build after next.
using System.Collections.Generic;
using Snow.Sim.Police;
using Snow.Sim.Story;

namespace Snow.Sim.UI
{
  /// <summary>Cop eye over a cop's head (shape and colour differ per state).</summary>
  public enum EyeState { None, Sees, Noticing, WantsStop, Chasing, Lost }

  public readonly struct CopEye
  {
    public readonly int CopId;
    public readonly V3 Pos;
    public readonly EyeState State;
    /// <summary>Noticing: that cop's meter 0..1 (eye fills bottom-up).</summary>
    public readonly float Fill01;
    public CopEye(int copId, V3 pos, EyeState state, float fill01) { CopId = copId; Pos = pos; State = state; Fill01 = fill01; }
  }

  public enum HotbarKind { Fists, Pistol, Bag, Cash }

  /// <summary>Why a cop's eye is filling (GAME_PLAN 11.2 reason chips; en.json chip.*). Append only.</summary>
  public enum ReasonChip { None, ProductInHand, Carrying, Pistol, Sprinting, Trespass, Known, LightsOut, SeenDealing }

  /// <summary>Where the compass job points.</summary>
  public readonly struct CompassView
  {
    public readonly bool HasTarget;
    public readonly V3 Target;
    /// <summary>Ground distance from the player, metres.</summary>
    public readonly float Distance;
    /// <summary>World bearing to the target, radians (0 = +Z, clockwise).</summary>
    public readonly float Bearing;
    public CompassView(V3 target, float distance, float bearing) { HasTarget = true; Target = target; Distance = distance; Bearing = bearing; }
  }

  public readonly struct HotbarSlot
  {
    public readonly HotbarKind Kind;
    public readonly string LabelId;
    /// <summary>Not unlocked yet (pistol before Lefty): shows the lock, can't be selected.</summary>
    public readonly bool Locked;
    /// <summary>Nothing in it (no packs in the bag): can't be selected.</summary>
    public readonly bool Empty;
    public readonly bool Selected;
    /// <summary>Packs, ammo or dollars, by slot; 0 = no count shown.</summary>
    public readonly long Count;
    public HotbarSlot(HotbarKind kind, string labelId, bool locked, bool empty, bool selected, long count)
    { Kind = kind; LabelId = labelId; Locked = locked; Empty = empty; Selected = selected; Count = count; }
  }

  public readonly struct ObjectiveView
  {
    public readonly bool Active;
    public readonly JobKind Kind;
    public readonly string TitleId;
    public readonly string SubId;
    public readonly int OrderId;
    public readonly bool Hot;
    public ObjectiveView(JobKind kind, string titleId, string subId, int orderId, bool hot)
    { Active = kind != JobKind.None; Kind = kind; TitleId = titleId; SubId = subId; OrderId = orderId; Hot = hot; }
  }

  /// <summary>What the Runtime knows this frame that GameState doesn't hold.</summary>
  public struct HudFacts
  {
    /// <summary>Selected hotbar slot 0..3 (1 Fists · 2 Pistol · 3 Bag · 4 Cash).</summary>
    public int SelectedSlot;
    public bool PistolOwned;
    public int Ammo;
    /// <summary>Hotbar idle: dims after 5 s (GAME_PLAN 11.2).</summary>
    public bool HotbarIdle;
    /// <summary>Show health (hurt, or for a few seconds after a change).</summary>
    public bool HealthVisible;
    /// <summary>In a hide spot (alley, door-hide).</summary>
    public bool Hidden;
    public bool PhoneOpen;
    /// <summary>The compass job (from SimHost's job board), or null.</summary>
    public Job Objective;
    /// <summary>The save gate this frame (the greyed Save rows read it).</summary>
    public SaveGateResult Gate;
    public V3 PlayerPos;
    /// <summary>The compass job's world position (Job holds only a target id; the Runtime resolves it).</summary>
    public bool HasObjectiveTarget;
    public V3 ObjectiveTarget;
    /// <summary>Real seconds since the last successful save (manual or auto), when <see cref="SavedThisSession"/>.</summary>
    public bool SavedThisSession;
    public float SecondsSinceSaved;
    /// <summary>What the player is doing that a cop can read (sets the reason chips).</summary>
    public bool ProductInHand, CarryingProduct, GunOut, Sprinting, Trespassing, LightsOut;
    /// <summary>A cop saw a deal in the last few seconds.</summary>
    public bool SeenDealing;
  }

  public sealed class HudSnapshot
  {
    public const int HotbarSlots = 4;
    public const int StarCap = 3;
    public const int MaxChips = 2;
    /// <summary>The "Saved" disc shows this long after a save (ux-designer §6).</summary>
    public const float SavedDiscSec = 2f;

    internal readonly HotbarSlot[] _hotbar = new HotbarSlot[HotbarSlots];
    internal readonly List<CopEye> _eyes = new List<CopEye>(16);
    internal readonly List<NoteView> _notes = new List<NoteView>(NoteFeed.Max);
    internal readonly ReasonChip[] _chips = new ReasonChip[MaxChips];

    /// <summary>Increases every build; views can skip work when it hasn't changed.</summary>
    public int Frame { get; internal set; }
    public int Day { get; internal set; }
    public int Minute { get; internal set; }

    public long Dirty { get; internal set; }
    public long Clean { get; internal set; }
    /// <summary>M1 shows dirty only; clean shows once there is any (laundering is later).</summary>
    public bool ShowClean { get; internal set; }

    public int Health { get; internal set; }
    public bool HealthVisible { get; internal set; }

    public int Stars { get; internal set; }
    /// <summary>Grey stars: cops lost sight and work the last known position.</summary>
    public bool StarsGrey { get; internal set; }
    /// <summary>Hide ring 0..1 toward T(W).</summary>
    public float Hide01 { get; internal set; }
    public bool Hidden { get; internal set; }
    public V3 Lkp { get; internal set; }
    public bool InStop { get; internal set; }

    /// <summary>Known K 0..1; the badge shows while Known &gt; 0.</summary>
    public float Known { get; internal set; }
    public bool KnownActive => Known > 0f;
    /// <summary>Real seconds until Known fades to 0 at the current fade rate (0 when not Known).</summary>
    public float KnownSecondsLeft { get; internal set; }

    /// <summary>Reason chips (at most 2) while a cop's eye is filling; None past <see cref="ChipCount"/>.</summary>
    public ReasonChip Chip(int index) => _chips[index];
    public int ChipCount { get; internal set; }
    /// <summary>The fullest noticing/wanting-to-stop cop's meter 0..1 (for the off-screen edge arc).</summary>
    public float TopFill01 { get; internal set; }
    public CompassView Compass { get; internal set; }
    /// <summary>Show the "Saved" disc.</summary>
    public bool SavedDisc { get; internal set; }

    public IReadOnlyList<CopEye> Eyes => _eyes;
    public ObjectiveView Objective { get; internal set; }
    public HotbarSlot Slot(int index) => _hotbar[index];
    public bool HotbarDimmed { get; internal set; }
    public IReadOnlyList<NoteView> Notes => _notes;

    /// <summary>Unread texts (derived from read marks, never stored).</summary>
    public int Unread { get; internal set; }
    public bool PhoneOpen { get; internal set; }
    /// <summary>Why Save is greyed out (string id), or null when calm.</summary>
    public string SaveBlockedId { get; internal set; }
  }

  public sealed class HudSnapshotBuilder
  {
    readonly HudSnapshot _a = new HudSnapshot(), _b = new HudSnapshot();
    readonly PerceptionTuning _t;
    int _frame;

    public HudSnapshotBuilder(PerceptionTuning tuning = null) { _t = tuning ?? new PerceptionTuning(); }

    /// <summary>The last snapshot built (null before the first build).</summary>
    public HudSnapshot Current { get; private set; }

    public HudSnapshot Build(GameState s, in HudFacts f, NoteFeed notes, PhoneReadMarks marks, int player = 0)
    {
      var o = Current == _a ? _b : _a;
      o.Frame = ++_frame;
      var p = s?.Player(player);
      var police = s?.Police;

      o.Day = s?.Clock != null ? s.Clock.Day : 1;
      o.Minute = s?.Clock != null ? s.Clock.MinuteOfDay : 0;

      o.Dirty = p != null ? p.Wallet.Dirty : 0;
      o.Clean = p != null ? p.Wallet.Clean : 0;
      o.ShowClean = o.Clean > 0;
      o.Health = p != null ? p.Health : 100;
      o.HealthVisible = f.HealthVisible || (p != null && p.Health < 100);

      int stars = UiRules.Stars(s, null, player);
      o.Stars = stars > HudSnapshot.StarCap ? HudSnapshot.StarCap : stars;
      o.StarsGrey = police != null && stars > 0 && police.Searching;
      float hideT = _t.HideSecFor(stars);
      o.Hide01 = police != null && o.StarsGrey && hideT > 0 ? Clamp01(police.HideE / hideT) : 0f;
      o.Hidden = f.Hidden;
      o.Lkp = police != null ? police.Lkp : default;
      o.InStop = police != null && police.InStop;
      o.Known = police != null ? Clamp01(police.Known) : 0f;
      o.KnownSecondsLeft = o.Known > 0f && _t.KnownFadePerSec > 0f ? o.Known / _t.KnownFadePerSec : 0f;

      o._eyes.Clear();
      if (police != null)
        for (int i = 0; i < police.Cops.Count; i++)
        {
          var c = police.Cops[i];
          var st = EyeFor(c, police);
          if (st != EyeState.None)
            o._eyes.Add(new CopEye(c.Id, c.Pos, st, _t.MeterMax > 0 ? Clamp01(c.Awareness / _t.MeterMax) : 0f));
        }

      float top = 0f;
      for (int i = 0; i < o._eyes.Count; i++)
        if ((o._eyes[i].State == EyeState.Noticing || o._eyes[i].State == EyeState.WantsStop) && o._eyes[i].Fill01 > top) top = o._eyes[i].Fill01;
      o.TopFill01 = top;
      BuildChips(o, f, top > 0f || AnyEye(o, EyeState.WantsStop), o.Known > 0f);

      if (f.HasObjectiveTarget)
      {
        float dx = f.ObjectiveTarget.X - f.PlayerPos.X, dz = f.ObjectiveTarget.Z - f.PlayerPos.Z;
        o.Compass = new CompassView(f.ObjectiveTarget, (float)System.Math.Sqrt(dx * dx + dz * dz), (float)System.Math.Atan2(dx, dz));
      }
      else o.Compass = default;
      o.SavedDisc = f.SavedThisSession && f.SecondsSinceSaved < HudSnapshot.SavedDiscSec;

      var j = f.Objective;
      o.Objective = j != null ? new ObjectiveView(j.Kind, j.TitleId, j.SubId, j.OrderId, j.Hot) : default;

      long bag = p != null ? PackCount(p.Inventory) : 0;
      int sel = f.SelectedSlot;
      o._hotbar[0] = new HotbarSlot(HotbarKind.Fists, UiIds.HotbarFists, false, false, sel == 0, 0);
      o._hotbar[1] = new HotbarSlot(HotbarKind.Pistol, f.PistolOwned ? UiIds.HotbarPistol : UiIds.HotbarLocked, !f.PistolOwned, false,
                                    sel == 1 && f.PistolOwned, f.PistolOwned ? f.Ammo : 0);
      o._hotbar[2] = new HotbarSlot(HotbarKind.Bag, UiIds.HotbarBag, false, bag == 0, sel == 2 && bag > 0, bag);
      o._hotbar[3] = new HotbarSlot(HotbarKind.Cash, UiIds.HotbarCash, false, o.Dirty == 0, sel == 3 && o.Dirty > 0, o.Dirty);
      o.HotbarDimmed = f.HotbarIdle;

      o._notes.Clear();
      if (notes != null) for (int i = 0; i < notes.Notes.Count; i++) o._notes.Add(notes.Notes[i]);

      o.Unread = marks != null && s?.Story != null ? marks.Unread(s.Story.Inbox) : 0;
      o.PhoneOpen = f.PhoneOpen;
      o.SaveBlockedId = f.Gate.Ok ? null : f.Gate.ReasonId;

      Current = o;
      return o;
    }

    /// <summary>Eye state for one cop. M1 cops: from the brain's rule-1 icon (CopBrain.Icon, the same value
    /// each CopIntent carries). Legacy cops (brain never left Patrol): from the mode and meter.</summary>
    public static EyeState EyeFor(CopRecord c, PoliceState police)
    {
      if (c == null || c.Mode == CopMode.Down || c.Mode == CopMode.Raid) return EyeState.None;
      bool legacy = c.Brain == BrainState.Patrol && (c.Mode == CopMode.Hostile || c.Mode == CopMode.Search);
      if (!legacy) return EyeFor(CopBrain.Icon(c), c.Sees);
      if (c.Mode == CopMode.Hostile) return police != null && police.Searching && !c.Sees ? EyeState.Lost : EyeState.Chasing;
      return EyeState.WantsStop;
    }

    /// <summary>Brain icon to HUD eye (GAME_PLAN 11.2): noticing fills yellow, stopping is the yellow "!",
    /// alert/aiming the red "!", searching or investigating the grey "?". No icon: a plain eye if it sees you.</summary>
    public static EyeState EyeFor(CopIcon icon, bool sees)
    {
      switch (icon)
      {
        case CopIcon.Noticing: return EyeState.Noticing;
        case CopIcon.Stopping: return EyeState.WantsStop;
        case CopIcon.Alert: case CopIcon.Aiming: return EyeState.Chasing;
        case CopIcon.Searching: case CopIcon.Investigating: return EyeState.Lost;
        default: return sees ? EyeState.Sees : EyeState.None;
      }
    }

    static bool AnyEye(HudSnapshot o, EyeState st)
    {
      for (int i = 0; i < o._eyes.Count; i++) if (o._eyes[i].State == st) return true;
      return false;
    }

    // Most telling cause first; at most two.
    static void BuildChips(HudSnapshot o, in HudFacts f, bool filling, bool known)
    {
      o.ChipCount = 0;
      for (int i = 0; i < HudSnapshot.MaxChips; i++) o._chips[i] = ReasonChip.None;
      if (!filling) return;
      Chip(o, f.SeenDealing, ReasonChip.SeenDealing);
      Chip(o, f.GunOut, ReasonChip.Pistol);
      Chip(o, f.ProductInHand, ReasonChip.ProductInHand);
      Chip(o, f.Trespassing, ReasonChip.Trespass);
      Chip(o, f.Sprinting, ReasonChip.Sprinting);
      Chip(o, f.CarryingProduct && !f.ProductInHand, ReasonChip.Carrying);
      Chip(o, known, ReasonChip.Known);
      Chip(o, f.LightsOut, ReasonChip.LightsOut);
    }

    static void Chip(HudSnapshot o, bool on, ReasonChip c)
    {
      if (on && o.ChipCount < HudSnapshot.MaxChips) o._chips[o.ChipCount++] = c;
    }

    static long PackCount(InventoryState inv)
    {
      long n = 0;
      for (int i = 0; i < inv.Packs.Count; i++) n += inv.Packs[i].Count;
      return n;
    }

    static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
  }
}
