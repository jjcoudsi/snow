// Snow.Sim raids: stash heat and stash raids (W2-06). Ported from SnowGame.Play's "stash heat and
// raids" block, ResolveRaid, StartNextDay's night decay and the bribe/search heat changes, with the
// raid bugs fixed:
//   TD-01/C1  a hit on any squad cop turns the whole squad hostile (wanted comes from Sim/Police);
//   TD-02/C2  a wiped squad means Repelled: no seizure;
//   AI-08/H2  90 s after raid time the raid resolves with whoever arrived (a stuck cop can't hang it);
//   G-04/H3   raid time is clamped to 21:30; later heat waits for the next day;
//   G-05/H4   squad cops despawn after the raid instead of patrolling forever.
// Raids only schedule when RaidRules.RaidsEnabled (false by default).
using System;
using System.Collections.Generic;
using Snow.Sim.Police;

namespace Snow.Sim
{
  public enum RaidOutcome
  {
    None,
    /// <summary>Squad reached the stash and took the product.</summary>
    Seized,
    /// <summary>Squad reached the stash and found no product.</summary>
    NothingFound,
    /// <summary>Every squad cop was down before the raid: no seizure (TD-02).</summary>
    Repelled,
    /// <summary>Timed out with nobody at the stash: no seizure (AI-08).</summary>
    Abandoned,
  }

  public struct RaidTickResult
  {
    /// <summary>A raid was scheduled this tick (stash id in <see cref="RaidSystem.Active"/>).</summary>
    public bool Scheduled;
    /// <summary>Squad leaves now: call <see cref="RaidSystem.SpawnSquad"/> with the police door and stash spots.</summary>
    public bool SpawnSquad;
    public RaidOutcome Outcome;
    public string StashId;
    public int SeizedPacks, SeizedCans;
  }

  /// <summary>Rules over <see cref="RaidsState"/> and the stash heat in <see cref="WorldState.Stashes"/>.</summary>
  public sealed class RaidSystem
  {
    public readonly RaidsState State;
    public readonly RaidRules Rules;
    readonly List<int> _despawn = new List<int>();

    public RaidSystem(RaidsState state, RaidRules rules)
    {
      State = state ?? throw new ArgumentNullException(nameof(state));
      Rules = rules ?? throw new ArgumentNullException(nameof(rules));
    }

    public RaidState Active => State.Active;

    /// <summary>Cop ids the Runtime should remove (squad after a raid). Filled by Tick; valid until the next Tick.</summary>
    public IReadOnlyList<int> Despawned => _despawn;

    // ---- heat -------------------------------------------------------------------------------------

    /// <summary>Stored product builds heat: specials × HeatPerSpecialPerGameHour per game hour, owned stashes only.</summary>
    public static void AddStoredHeat(WorldState world, RaidRules r, double gameHours)
    {
      if (world == null || gameHours <= 0) return;
      foreach (var st in world.Stashes)
        if (st.Owned) st.Heat += new Stash(st).Specials * r.HeatPerSpecialPerGameHour * gameHours;
    }

    /// <summary>Overnight: every stash cools by NightDecay (floor 0).</summary>
    public static void NightCooldown(WorldState world, RaidRules r)
    {
      foreach (var st in world.Stashes) st.Heat = Math.Max(0, st.Heat - r.NightDecay);
    }

    /// <summary>Pike's bribe: every stash cools by BribeHeatCut (floor 0).</summary>
    public static void BribeCooldown(WorldState world, RaidRules r)
    {
      foreach (var st in world.Stashes) st.Heat = Math.Max(0, st.Heat - r.BribeHeatCut);
    }

    /// <summary>Product seized on a street search: every stash heats by SearchSeizureHeat.</summary>
    public static void SearchSeizureHeat(WorldState world, RaidRules r)
    {
      foreach (var st in world.Stashes) st.Heat += r.SearchSeizureHeat;
    }

    // ---- tick -------------------------------------------------------------------------------------

    /// <summary>
    /// One sim step. <paramref name="dt"/> is real seconds (for the timeout); time comes from the clock.
    /// Stored heat is added by the caller with <see cref="AddStoredHeat"/> (it needs game hours elapsed).
    /// </summary>
    public RaidTickResult Tick(double dt, GameClock clock, WorldState world, PoliceState police, EventQueue events = null)
    {
      var res = new RaidTickResult();
      _despawn.Clear();
      if (clock == null || world == null || police == null) return res;
      long now = clock.TotalSeconds;

      DespawnLeftovers(police);

      if (State.Active == null) { TrySchedule(clock, world, events, ref res); return res; }

      RaidState raid = State.Active;
      res.StashId = raid.StashId;
      if (!raid.SquadSent)
      {
        if (now >= raid.At - Rules.SquadLeadMinutes * GameClock.SecondsPerMinute) res.SpawnSquad = true;
        // F3: if the squad is never sent, the same timeout still ends the raid (nobody arrived).
        if (now >= raid.At)
        {
          if (dt > 0) raid.OverdueSec += dt;
          if (raid.OverdueSec >= Rules.TimeoutSec) Resolve(RaidOutcome.Abandoned, world, police, events, ref res);
        }
        return res;
      }

      // TD-01: one hostile squad cop (hit, or made hostile by Sim/Police) turns the whole squad.
      bool anyHostile = false;
      foreach (int id in raid.Squad) { var c = police.Cop(id); if (c != null && c.Mode == CopMode.Hostile) anyHostile = true; }
      if (anyHostile)
        foreach (int id in raid.Squad) { var c = police.Cop(id); if (c != null && c.Mode != CopMode.Down) c.Mode = CopMode.Hostile; }

      int live = 0, raiding = 0, arrived = 0, raidingArrived = 0;
      for (int k = 0; k < raid.Squad.Count; k++)
      {
        var c = police.Cop(raid.Squad[k]);
        if (c == null || c.Mode == CopMode.Down) continue;
        live++;
        bool at = V3.Distance(c.Pos, raid.Targets[k]) <= Rules.ArriveRadiusM;
        if (at) arrived++;
        if (c.Mode == CopMode.Raid) { raiding++; if (at) raidingArrived++; }
      }

      // TD-02: nobody left standing → repelled, whenever it happens.
      if (live == 0) { Resolve(RaidOutcome.Repelled, world, police, events, ref res); return res; }
      if (now < raid.At) return res;

      if (raiding > 0 && raidingArrived == raiding) { Search(world, police, events, ref res); return res; }

      // AI-08: past raid time and not everyone is in place: give it TimeoutSec, then go with who's there.
      if (dt > 0) raid.OverdueSec += dt;
      if (raid.OverdueSec >= Rules.TimeoutSec)
      {
        if (arrived > 0) Search(world, police, events, ref res);
        else Resolve(RaidOutcome.Abandoned, world, police, events, ref res);
      }
      return res;
    }

    void TrySchedule(GameClock clock, WorldState world, EventQueue events, ref RaidTickResult res)
    {
      if (!Rules.RaidsEnabled) return;
      foreach (var st in world.Stashes)
      {
        if (!st.Owned || st.Heat < Rules.RaidLine) continue;
        long now = clock.TotalSeconds;
        long at = now + Rules.WarningMinutes * GameClock.SecondsPerMinute;
        if (Rules.LatestRaidMinute >= 0)
        {
          // G-04: never past LatestRaidMinute today; too late today → wait (heat stays, next day re-checks).
          long latest = now - clock.SecondOfDay + Rules.LatestRaidMinute * GameClock.SecondsPerMinute;
          if (now > latest) return;
          at = Math.Min(at, latest);
        }
        State.Active = new RaidState { StashId = st.Id, At = at };
        res.Scheduled = true;
        res.StashId = st.Id;
        events?.Push(SimEvent.TextMsg(-1, RaidText.FromPike, RaidText.Warning));
        return;
      }
    }

    /// <summary>
    /// Sends the squad (after <see cref="RaidTickResult.SpawnSquad"/>): SquadSize cops in
    /// <see cref="CopMode.Raid"/> at the police door, each with a spot in front of the stash. Ids come
    /// from the world counter; the Runtime spawns models for them.
    /// </summary>
    public IReadOnlyList<int> SpawnSquad(WorldState world, PoliceState police, V3 policeDoor, V3 stashPos, EventQueue events = null)
    {
      RaidState raid = State.Active;
      if (raid == null || raid.SquadSent || world == null || police == null) return Array.Empty<int>();
      raid.SquadSent = true;
      for (int k = 0; k < Rules.SquadSize; k++)
      {
        float off = (float)((k - (Rules.SquadSize - 1) / 2.0) * Rules.SquadSpacingM);
        int id = world.AllocateId();
        police.AddCop(id, policeDoor + new V3(off, 0, 0), CopMode.Raid);
        raid.Squad.Add(id);
        raid.Targets.Add(stashPos + new V3(off, 0, (float)Rules.SquadDepthM));
      }
      events?.Push(SimEvent.Note(-1, RaidText.SquadMoving));
      return raid.Squad;
    }

    /// <summary>A squad cop was hit (TD-01). Reports the crime through Sim/Police (the victim witnesses it)
    /// and turns the whole squad hostile. Returns true if the player is wanted after the call.</summary>
    public bool SquadCopHit(int copId, PoliceRules policeRules, PoliceState police, in PolicePlayerInput player, CrimeKind kind, EventQueue events = null)
    {
      if (policeRules == null || police == null) return false;
      bool wanted = policeRules.ReportCrime(police, kind, player, events, copId);
      RaidState raid = State.Active;
      if (raid != null && raid.Squad.Contains(copId))
        foreach (int id in raid.Squad) { var c = police.Cop(id); if (c != null && c.Mode != CopMode.Down) c.Mode = CopMode.Hostile; }
      return wanted;
    }

    /// <summary>
    /// Day end / new day with a raid still open: resolve it now with whoever arrived (no raid is carried
    /// across the night or dropped silently). Returns the outcome (None when no raid was open).
    /// </summary>
    public RaidOutcome ResolveNow(WorldState world, PoliceState police, EventQueue events = null)
    {
      _despawn.Clear();
      var res = new RaidTickResult();
      RaidState raid = State.Active;
      if (raid == null || world == null || police == null) return RaidOutcome.None;
      // F1: not sent yet (e.g. sleep before the squad leaves) is Abandoned like any other: heat reset and text.
      if (!raid.SquadSent) { Resolve(RaidOutcome.Abandoned, world, police, events, ref res); return res.Outcome; }
      int live = 0, arrived = 0;
      for (int k = 0; k < raid.Squad.Count; k++)
      {
        var c = police.Cop(raid.Squad[k]);
        if (c == null || c.Mode == CopMode.Down) continue;
        live++;
        if (V3.Distance(c.Pos, raid.Targets[k]) <= Rules.ArriveRadiusM) arrived++;
      }
      if (live == 0) Resolve(RaidOutcome.Repelled, world, police, events, ref res);
      else if (arrived > 0) Search(world, police, events, ref res);
      else Resolve(RaidOutcome.Abandoned, world, police, events, ref res);
      return res.Outcome;
    }

    void Search(WorldState world, PoliceState police, EventQueue events, ref RaidTickResult res)
    {
      StashState st = world.FindStash(State.Active.StashId);
      var stash = st != null ? new Stash(st) : null;
      if (stash != null && stash.HasProduct)
      {
        stash.SeizeProduct(out res.SeizedPacks, out res.SeizedCans);
        Resolve(RaidOutcome.Seized, world, police, events, ref res);
      }
      else Resolve(RaidOutcome.NothingFound, world, police, events, ref res);
    }

    void Resolve(RaidOutcome outcome, WorldState world, PoliceState police, EventQueue events, ref RaidTickResult res)
    {
      RaidState raid = State.Active;
      res.Outcome = outcome;
      res.StashId = raid.StashId;
      StashState st = world.FindStash(raid.StashId);
      if (st != null)
        st.Heat = outcome == RaidOutcome.Seized ? Rules.HeatAfterSeizure
          : outcome == RaidOutcome.NothingFound ? Rules.HeatAfterNothing
          : Rules.HeatAfterRepelled;
      // G-05: the squad goes home. Cops still chasing the player stay until they stand down.
      foreach (int id in raid.Squad)
      {
        var c = police.Cop(id);
        if (c == null || c.Mode == CopMode.Down) continue;
        if (c.Mode == CopMode.Hostile || c.Mode == CopMode.Search) State.Leftover.Add(id);
        else { police.RemoveCop(id); _despawn.Add(id); }
      }
      State.Active = null;
      string text = outcome == RaidOutcome.Seized ? RaidText.Seized
        : outcome == RaidOutcome.NothingFound ? RaidText.Nothing
        : outcome == RaidOutcome.Repelled ? RaidText.Repelled : RaidText.Abandoned;
      events?.Push(SimEvent.TextMsg(-1, RaidText.FromScanner, text));
    }

    void DespawnLeftovers(PoliceState police)
    {
      for (int i = State.Leftover.Count - 1; i >= 0; i--)
      {
        int id = State.Leftover[i];
        var c = police.Cop(id);
        if (c == null || c.Mode == CopMode.Down) { State.Leftover.RemoveAt(i); continue; }
        if (c.Mode == CopMode.Hostile || c.Mode == CopMode.Search) continue;
        police.RemoveCop(id);
        _despawn.Add(id);
        State.Leftover.RemoveAt(i);
      }
    }
  }
}
