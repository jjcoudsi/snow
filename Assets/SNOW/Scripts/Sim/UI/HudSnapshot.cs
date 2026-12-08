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
    /// <summary>The save gate this frame (the "Saved" disc and the greyed Save rows read it).</summary>
    public SaveGateResult Gate;
  }

  public sealed class HudSnapshot
  {
    public const int HotbarSlots = 4;
    public const int StarCap = 3;

    internal readonly HotbarSlot[] _hotbar = new HotbarSlot[HotbarSlots];
    internal readonly List<CopEye> _eyes = new List<CopEye>(16);
    internal readonly List<NoteView> _notes = new List<NoteView>(NoteFeed.Max);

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

      int stars = police == null ? 0 : police.StarLevel > 0 ? police.StarLevel : police.Wanted ? 1 : 0;
      o.Stars = stars > HudSnapshot.StarCap ? HudSnapshot.StarCap : stars;
      o.StarsGrey = police != null && stars > 0 && police.Searching;
      float hideT = _t.HideSecFor(stars);
      o.Hide01 = police != null && o.StarsGrey && hideT > 0 ? Clamp01(police.HideE / hideT) : 0f;
      o.Hidden = f.Hidden;
      o.Lkp = police != null ? police.Lkp : default;
      o.InStop = police != null && police.InStop;
      o.Known = police != null ? Clamp01(police.Known) : 0f;

      o._eyes.Clear();
      if (police != null)
        for (int i = 0; i < police.Cops.Count; i++)
        {
          var c = police.Cops[i];
          var st = EyeFor(c, police);
          if (st != EyeState.None)
            o._eyes.Add(new CopEye(c.Id, c.Pos, st, _t.MeterMax > 0 ? Clamp01(c.Awareness / _t.MeterMax) : 0f));
        }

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

    /// <summary>Eye state from the cop's mode and meter (GAME_PLAN 11.2 cop eyes).</summary>
    public static EyeState EyeFor(CopRecord c, PoliceState police)
    {
      if (c == null || c.Mode == CopMode.Down || c.Mode == CopMode.Raid) return EyeState.None;
      if (c.Mode == CopMode.Hostile) return police.Searching && !c.Sees ? EyeState.Lost : EyeState.Chasing;
      if (c.Mode == CopMode.Search) return EyeState.WantsStop;
      if (!c.Sees) return EyeState.None;
      return c.Awareness > 0f ? EyeState.Noticing : EyeState.Sees;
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
