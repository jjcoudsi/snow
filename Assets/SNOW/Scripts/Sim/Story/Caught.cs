// Snow.Sim story (M1-13): getting caught is a sting, not a delete (GAME_PLAN 7.5; tuning.caught).
// Caught (cuffed at 1-2★ or KO'd at 3★): all carried product + 30% of carried dirty cash, never leaving
// you below $50; +6 game hours; wake at the station (arrest) or the motel (KO); stars 0; Known ≥ 0.7.
// Busted on a search at 0★: the found packs and all loose cans + 30% dirty fine (floor $50); +2 game hours;
// Known ≥ 0.5. Never touched: clean cash, stashes, the pistol and its ammo (not inventory), the save.
// No strikes, no game over. Stars and Known belong to Police: the result carries the values to apply.
using System;
using System.Collections.Generic;

namespace Snow.Sim.Story
{
  public enum CaughtKind { Arrest, KnockedOut, Busted }

  public sealed class CaughtRules
  {
    public int CaughtDirtyLossBp = 3000;
    public long CaughtCashFloor = 50;
    public int CaughtHours = 6;
    public float CaughtKnownFloor = 0.7f;
    public string WakeAtArrest = "police_station", WakeAtKo = "motel_room_7";
    public int StarsAfter = 0;

    public int BustedDirtyLossBp = 3000;
    public long BustedCashFloor = 50;
    public int BustedHours = 2;
    public float BustedKnownFloor = 0.5f;

    public static CaughtRules FromDefs(GameDefs defs)
    {
      var r = new CaughtRules();
      if (defs == null) return r;
      Tuning t = defs.Data;
      const string C = "tuning.caught.caught.", B = "tuning.caught.busted.";
      r.CaughtDirtyLossBp = DayRules.Bp(t.Double(C + "dirtyLossFrac", 0.3), EconomyRules.BasisPoints);
      r.CaughtCashFloor = Math.Max(0, t.Long(C + "cashFloor", r.CaughtCashFloor));
      r.CaughtHours = Math.Max(0, t.Int(C + "gameHours", r.CaughtHours));
      r.CaughtKnownFloor = Clamp01(t.Float(C + "knownFloor", r.CaughtKnownFloor));
      r.WakeAtArrest = t.String(C + "wakeAtArrest", r.WakeAtArrest);
      r.WakeAtKo = t.String(C + "wakeAtKo", r.WakeAtKo);
      r.StarsAfter = Math.Max(0, t.Int(C + "starsAfter", r.StarsAfter));
      r.BustedDirtyLossBp = DayRules.Bp(t.Double(B + "dirtyLossFrac", 0.3), EconomyRules.BasisPoints);
      r.BustedCashFloor = Math.Max(0, t.Long(B + "cashFloor", r.BustedCashFloor));
      r.BustedHours = Math.Max(0, t.Int(B + "gameHours", r.BustedHours));
      r.BustedKnownFloor = Clamp01(t.Float(B + "knownFloor", r.BustedKnownFloor));
      return r;
    }

    static float Clamp01(float v) => float.IsNaN(v) || v < 0 ? 0 : v > 1 ? 1 : v;
  }

  public readonly struct CaughtResult
  {
    /// <summary>Busted with nothing found: only a warning, nothing changed.</summary>
    public bool WarningOnly => Kind == CaughtKind.Busted && PacksLost == 0 && CansLost == 0 && Skip.Seconds == 0;
    public readonly CaughtKind Kind;
    public readonly int PacksLost, CansLost;
    public readonly long DirtyLost;
    public readonly TimeSkip Skip;
    /// <summary>Spot id to wake at; null = where you stand (busted).</summary>
    public readonly string WakeAt;
    /// <summary>For Police to apply: stars after (-1 = unchanged) and Known = max(K, KnownAfter).</summary>
    public readonly int StarsAfter;
    public readonly float KnownAfter;

    public CaughtResult(CaughtKind kind, int packs, int cans, long dirty, TimeSkip skip, string wakeAt, int starsAfter, float knownAfter)
    {
      Kind = kind; PacksLost = packs; CansLost = cans; DirtyLost = dirty; Skip = skip; WakeAt = wakeAt; StarsAfter = starsAfter; KnownAfter = knownAfter;
    }
  }

  /// <summary>Applies caught / busted outcomes. Holds no state.</summary>
  public sealed class Caught
  {
    public const string CueArrest = "caught.arrest", CueKo = "caught.ko", CueBusted = "caught.busted", CueWarning = "caught.warning";

    public readonly CaughtRules Rules;
    readonly DayFlow _day;

    public Caught(CaughtRules rules, DayFlow day)
    {
      Rules = rules ?? throw new ArgumentNullException(nameof(rules));
      _day = day ?? throw new ArgumentNullException(nameof(day));
    }

    /// <summary>
    /// Cuffed (Arrest) or knocked out: takes every carried product (loose cans and packs with mix &gt; 0;
    /// plain soda packs stay), 30% of dirty (floor $50), skips 6 game hours. <paramref name="known"/> is the
    /// current Known; the result's KnownAfter = max(known, 0.7).
    /// </summary>
    public CaughtResult Apply(CaughtKind kind, Wallet wallet, Inventory bag, GameClock clock, float known,
      IReadOnlyList<ITimeSkipListener> listeners = null, EventQueue events = null, int player = 0)
    {
      if (kind == CaughtKind.Busted) return Busted(wallet, bag, null, clock, known, listeners, events, player);
      int packs = 0, cans = 0;
      bag?.SeizeProduct(out packs, out cans);
      long lost = wallet != null ? wallet.LoseDirtyShare(Rules.CaughtDirtyLossBp, Rules.CaughtCashFloor) : 0;
      TimeSkip skip = _day.SkipFor(clock, (long)Rules.CaughtHours * GameClock.SecondsPerHour, SkipCause.Caught, listeners, events);
      bool arrest = kind == CaughtKind.Arrest;
      events?.Push(new SimEvent(SimEventKind.CaughtOutcome, player, cue: arrest ? CueArrest : CueKo, value: ToInt(lost)));
      if (arrest) events?.Push(SimEvent.TextMsg(player, "tess", "tess.bail.01"));
      return new CaughtResult(kind, packs, cans, lost, skip, arrest ? Rules.WakeAtArrest : Rules.WakeAtKo,
        Rules.StarsAfter, Math.Max(known, Rules.CaughtKnownFloor));
    }

    /// <summary>
    /// Busted on a search (0★): takes the packs the search found (<paramref name="foundPacks"/>; null = every
    /// product pack) and all loose cans, a 30% dirty fine (floor $50), skips 2 game hours. Stars unchanged.
    /// </summary>
    public CaughtResult Busted(Wallet wallet, Inventory bag, IReadOnlyList<PackItem> foundPacks, GameClock clock, float known,
      IReadOnlyList<ITimeSkipListener> listeners = null, EventQueue events = null, int player = 0)
    {
      int packs = 0, cans = 0;
      if (bag != null)
      {
        if (foundPacks == null) bag.SeizeProduct(out packs, out cans);
        else
        {
          foreach (var c in new List<CanStack>(bag.State.LooseCans)) cans += bag.TakeCans(c.ProductId, c.Count);
          foreach (var f in foundPacks)
          {
            PackItem want = f;
            if (bag.TryTake(p => p.ProductId == want.ProductId && p.Mix == want.Mix, 1, null)) packs++;
          }
        }
      }
      if (packs == 0 && cans == 0)
      {
        // A2: busted means product was found (GAME_PLAN 7.5). Nothing taken: no fine, no skip, a warning only.
        events?.Push(new SimEvent(SimEventKind.CaughtOutcome, player, cue: CueWarning));
        return new CaughtResult(CaughtKind.Busted, 0, 0, 0, default, null, -1, known);
      }
      long lost = wallet != null ? wallet.LoseDirtyShare(Rules.BustedDirtyLossBp, Rules.BustedCashFloor) : 0;
      TimeSkip skip = _day.SkipFor(clock, (long)Rules.BustedHours * GameClock.SecondsPerHour, SkipCause.Busted, listeners, events);
      events?.Push(new SimEvent(SimEventKind.CaughtOutcome, player, cue: CueBusted, value: ToInt(lost)));
      events?.Push(new SimEvent(SimEventKind.Note, player, text: "note.busted.search", value: ToInt(lost), count: packs));
      return new CaughtResult(CaughtKind.Busted, packs, cans, lost, skip, null, -1, Math.Max(known, Rules.BustedKnownFloor));
    }

    static int ToInt(long v) => v > int.MaxValue ? int.MaxValue : (int)v;
  }
}
