// PROTOTYPE - NOT FOR PRODUCTION
// W2-09 / M1: owns the plain-C# Sim for the Runtime: the one GameState, M1Run (clock, police, cop brains,
// combat, Dex, orders, the street, the opening), the 20 Hz FixedTicker and the event queue. The shared
// fields (Econ, Wallet, Bag, ...) point at M1Run's modules so controllers read them directly. All game
// rules run in Sim/**; nothing here decides. M1 is the only rule set (legacy removal, M1-legacy-removal.md).
using System.Collections.Generic;
using UnityEngine;

namespace Snow.Game
{
  using Snow.Sim;
  using Snow.Sim.Nav;
  using Snow.Sim.Combat;
  using Snow.Sim.Police;
  using Snow.Sim.Story;

  public sealed class SimHost
  {
    /// <summary>The M1 orchestrator.</summary>
    public M1Run M1;
    /// <summary>Data defs (Resources/Data/*.json), loaded once.</summary>
    public GameDefs Defs;

    /// <summary>The town sidewalk graph (M1-11), built once; static for the whole session.</summary>
    public readonly SidewalkGraph Graph = SidewalkGraph.BuildTown();
    public readonly FixedTicker Ticker = new FixedTicker();
    /// <summary>Sim → Runtime events, drained once per frame by SnowGame.</summary>
    public readonly EventQueue Events = new EventQueue();
    readonly Dictionary<string, Stash> _stashes = new Dictionary<string, Stash>();

    public GameState State;
    public EconomyRules Econ;
    public PoliceRules Law;
    public OrderBoard Orders;
    /// <summary>Raids stay off until M4 (RaidsEnabled false): built over the state so views can read Active.</summary>
    public RaidRules RaidRules = RaidRules.Legacy();
    public RaidSystem Raids;
    public PackingStation Bench;
    public CombatRules CombatRules;
    public PlayerCombat Fighter;
    public HitRegistry Hits;
    public Opening Opening;
    public Wallet Wallet;
    public Inventory Bag;

    public PlayerState Player => State.Players[0];
    public PoliceState Police => State.Police;
    public StoryState Story => State.Story;
    public GameClock Clock => State.Clock;
    public float TickDt => Ticker.TickDtF;

    // ---- new game / load ------------------------------------------------------------------------

    public void NewGame(SnowConfig c)
    {
      if (Defs == null) Defs = LoadDefs();
      Adopt(M1Run.NewGame((ulong)Mathf.Max(0, c.seed), Defs));
    }

    /// <summary>Load: a state SaveCodec rebuilt becomes the live run. Start runs too: it does nothing on a started
    /// opening, and starts one a migrated or Opening-less save never began (review M1).</summary>
    public void Load(GameState loaded)
    {
      if (Defs == null) Defs = LoadDefs();
      Adopt(loaded);
    }

    /// <summary>The M1 day length (DayRules), for SaveCodec.Load so a loaded clock keeps the M1 day.</summary>
    public double DaySec { get { if (Defs == null) Defs = LoadDefs(); return DayRules.FromDefs(Defs).DaySec; } }

    static GameDefs LoadDefs()
    {
      var defs = DefsLoader.Load(name => { var ta = Resources.Load<TextAsset>("Data/" + name); return ta != null ? ta.text : null; });
      foreach (var e in defs.Errors) Debug.LogWarning("SNOW defs: " + e);
      return defs;
    }

    void Adopt(GameState state)
    {
      State = state;
      M1 = new M1Run(State, Defs, new SidewalkCopNav(Graph));
      Law = M1.Police; Econ = M1.Econ; Orders = M1.Orders; Opening = M1.Opening;
      Bench = M1.Bench; Wallet = M1.Wallet; Bag = M1.Bag;
      Fighter = M1.Fighter; Hits = M1.Hits; CombatRules = M1.CombatRules;
      Raids = new RaidSystem(State.Raids, RaidRules);
      _stashes.Clear();
      foreach (var st in State.World.Stashes) _stashes[st.Id] = new Stash(st);
      Events.Clear();
      Ticker.Reset();
      M1.Start(Events);
    }

    /// <summary>Brain fallback spot (backup spawn, stuck reposition, despawn walk): outside the station door.</summary>
    public void SetPoliceDoor(V3 door) { if (M1 != null && M1.Brain != null) M1.Brain.Tuning.PoliceDoor = door; }

    /// <summary>The phone's job list owner (selection and the compass job).</summary>
    public JobBoard Board => M1.Jobs;

    public Stash Stash(string id) { Stash s; return id != null && _stashes.TryGetValue(id, out s) ? s : null; }

    // ---- view helpers ---------------------------------------------------------------------------

    public bool Wanted => Police.StarLevel > 0;
    public float Suspicion01 => Police.Suspicion / 100f;
    public float HourOfDay => (float)Clock.HourOfDay;

    // ---- Lefty (pistol and ammo, dirty cash) ----------------------------------------------------------

    /// <summary>Lefty deals once Dex's first front is repaid (unlock list: "lefty").</summary>
    public bool LeftyOpen => State != null && State.Dex != null && State.Dex.FirstFrontRepaid;

    /// <summary>Buys the pistol (loaded); opening beat 16.</summary>
    public CombatBuy BuyPistol() => M1.BuyPistol(Events);

    public CombatBuy BuyAmmo() => M1.BuyAmmo();

    /// <summary>The order open at a drop, or null.</summary>
    public Order OrderAt(string dropId)
    {
      var open = Orders.Open;
      for (int i = 0; i < open.Count; i++) if (open[i].DropId == dropId) return open[i];
      return null;
    }
  }
}
