// PROTOTYPE - NOT FOR PRODUCTION
// W2-09: owns the plain-C# Sim for the Runtime. Builds today's (legacy) rules from SnowConfig so the
// inspector tuning still works, holds the one GameState, the 20 Hz FixedTicker and the event queue,
// and exposes the commands the controllers call. All game rules run in Sim/**; nothing here decides.
// Two modes (M1 switch-on): Legacy (today's game: LegacyRun + legacy police) and M1 (M1Run owns the
// clock, police, cop brains, combat, Dex, orders and the street; the legacy objects stay as inert views).
// The mode is picked at NewGame from SimHost.NextMode; default M1. Legacy stays reachable from the dev
// toggle (DevPanel / SNOW menu "Toggle Rules") until it is deleted.
using System.Collections.Generic;
using UnityEngine;

namespace Snow.Game
{
  using Snow.Sim;
  using Snow.Sim.Nav;
  using Snow.Sim.Combat;
  using Snow.Sim.Police;
  using Snow.Sim.Story;

  public enum SimMode { Legacy, M1 }

  public sealed class SimHost
  {
    /// <summary>Mode for the next NewGame (dev panel toggles it; the run restarts to apply).</summary>
    public static SimMode NextMode = SimMode.M1;
    /// <summary>This run's mode.</summary>
    public SimMode Mode { get; private set; }
    /// <summary>The M1 orchestrator (M1 mode only, else null).</summary>
    public M1Run M1;
    /// <summary>Data defs (Resources/Data/*.json), loaded once on the first M1 game.</summary>
    public GameDefs Defs;
    public bool IsM1 => M1 != null;

    /// <summary>The town sidewalk graph (M1-11), built once; static for the whole session.</summary>
    public readonly SidewalkGraph Graph = SidewalkGraph.BuildTown();
    public readonly FixedTicker Ticker = new FixedTicker();
    /// <summary>Sim → Runtime events, drained once per frame by SnowGame.</summary>
    public readonly EventQueue Events = new EventQueue();
    // Dealer and raid texts are not in the inbox yet: they go through here and are re-sent by the inbox.
    readonly EventQueue _mod = new EventQueue(64);
    readonly Dictionary<string, Stash> _stashes = new Dictionary<string, Stash>();
    readonly List<int> _packSpecials = new List<int>(8);

    public GameState State;
    public EconomyRules Econ;
    public OrderRules OrderRules;
    public LegacyRules Legacy;
    public RaidRules RaidRules;
    public PoliceRules Law;
    public OrderBoard Orders;
    public LegacyRun Run;
    public RaidSystem Raids;
    public Dealer Dex;
    public PackingStation Bench;
    /// <summary>Combat rules (M1-12) with today's timings from SnowConfig; the player's pistol, fists and health; every target's hp.</summary>
    public CombatRules CombatRules;
    public PlayerCombat Fighter;
    public HitRegistry Hits;
    /// <summary>The opening's beats (only beat 16, the pistol, is driven in legacy mode).</summary>
    public Opening Opening;
    public Wallet Wallet;
    public Inventory Bag;

    public PlayerState Player => State.Players[0];
    public PoliceState Police => State.Police;
    public StoryState Story => State.Story;
    public GameClock Clock => State.Clock;
    public float TickDt => Ticker.TickDtF;

    // ---- rules from SnowConfig ------------------------------------------------------------------

    static int Bp(float share) => Mathf.RoundToInt(share * EconomyRules.BasisPoints);

    void BuildRules(SnowConfig c)
    {
      Econ = EconomyRules.Legacy();
      Econ.StartDirty = (long)c.startCash; Econ.StartClean = 0;
      Econ.CarryPacks = c.carryPacks; Econ.CarryCans = c.carryCans;
      Econ.BagCost = (long)c.brickPrice; Econ.CansPerBag = c.cansPerBrick;
      Econ.PackCost = (long)c.sodaCost; Econ.PackSeconds = c.packSecs; Econ.StashHeatPerSpecial = c.heatPerSpecial;
      Econ.PriceBase = (long)c.priceBase; Econ.PricePerSpecial = (long)c.priceSpecial; Econ.DealerCutBp = Bp(c.dealerCut);
      Econ.LaunderRateBp = Bp(c.launderRate); Econ.LaunderCapPerMachinePerDay = (long)c.launderCap;
      Econ.GaragePrice = (long)c.garagePrice; Econ.BlackoutDirtyLossBp = Bp(c.deathCashLoss);

      OrderRules = OrderRules.Legacy();
      OrderRules.MaxOpenTotal = c.maxOrders; OrderRules.GapMinSec = c.orderGapMin; OrderRules.GapMaxSec = c.orderGapMax;
      OrderRules.DueMinutes = Mathf.RoundToInt(c.orderHours * 60);

      Legacy = LegacyRules.Legacy();
      Legacy.Days = c.days; Legacy.DaySeconds = c.daySeconds; Legacy.Strikes = c.strikes;
      Legacy.DebtByDay = new long[] { 0, 0, (long)c.debtDay2, 0, (long)c.debtDay4, 0, (long)c.debtDay6, (long)c.debtDay7 };
      Legacy.DealerRep = c.dealerRep; Legacy.DealerPrice = (long)c.dealerPrice; Legacy.BrickPrice = (long)c.brickPrice;

      RaidRules = RaidRules.Legacy(); // RaidsEnabled stays false (W2-06: raids are off until M4)
      RaidRules.HeatPerSpecialPerGameHour = c.heatStoredHour; RaidRules.NightDecay = c.heatNightDecay;
      RaidRules.RaidLine = c.raidLine; RaidRules.BribeHeatCut = c.bribeHeat; RaidRules.WarningMinutes = Mathf.RoundToInt(c.raidWarning * 60);
      RaidRules.DealerPrice = (long)c.dealerPrice; RaidRules.DealerRep = c.dealerRep; RaidRules.DealerSellSec = c.dealerSellSecs;
      RaidRules.DealerStock = c.dealerStock; RaidRules.DealerArrestChance = c.dealerArrest; RaidRules.DealerCopRadiusM = c.copSight * 0.7f;

      var pt = new PoliceTuning
      {
        SuspRate = c.suspRate, SuspGun = c.suspGun, SuspDeal = c.suspDeal, SuspDecay = c.suspDecay,
        NoticeRange = c.noticeRange, LoseSecs = c.loseSecs, SearchSkill = c.searchSkill,
        BackupSecs = c.backupSecs, CopMax = c.copMax,
      };
      Law = new PoliceRules(pt);

      // combat: Sim rules, today's feel (pistol rate, reload, mag, damage; fists; health and regen; cops)
      CombatRules = new CombatRules
      {
        PlayerHp = Mathf.Max(1, Mathf.RoundToInt(c.health)), RegenPerSec = c.regenRate, RegenDelaySec = c.regenDelay,
        CopHp = Mathf.Max(1, Mathf.RoundToInt(c.copHealth)),
        FistDamage = Mathf.RoundToInt(c.punchDamage), FistIntervalSec = c.punchRate, FistReachM = 2, FistConeDeg = 53.13,
        FistNeedsLineOfSight = false,  // today's punch has no wall check
        PistolDamage = Mathf.RoundToInt(c.pistolDamage), PistolHeadMul = 2, PistolIntervalSec = c.pistolRate,
        MagSize = c.pistolMag, StartLoaded = c.pistolMag, ReloadSec = c.reloadSecs, ReloadGrantAt = c.reloadGrantAt,
        CopPistolDamage = Mathf.RoundToInt(c.copDamage), CopPistolIntervalSec = c.copFireRate,
      };
    }

    // ---- new game -------------------------------------------------------------------------------

    public void NewGame(SnowConfig c)
    {
      BuildRules(c);
      Mode = NextMode;
      M1 = null;
      if (Mode == SimMode.M1) { NewGameM1(c); return; }
      State = GameState.NewGame((ulong)Mathf.Max(0, c.seed), null, Econ);
      State.Clock = Legacy.NewClock(Ticker.Hz);
      foreach (var p in State.Players) p.Wallet.LimitsDay = State.Clock.Day;
      Law.Rng = State.Rng.Police;
      Orders = new OrderBoard(State.Customers, OrderRules, State.Rng.Street, State.World);
      Run = new LegacyRun(State, State.Story, Legacy, Econ, Orders);
      Opening = new Opening(State.Opening, new OpeningRules(), State.World, Run.Inbox);
      Raids = new RaidSystem(State.Raids, RaidRules);
      Dex = new Dealer(State.Dealer, RaidRules);
      Bench = new PackingStation(Econ);
      Wallet = new Wallet(Player.Wallet, Econ);
      Bag = new Inventory(Player.Inventory);
      // no pistol at the start: Lefty sells it once Dex's first front is repaid (GAME_PLAN D4)
      Fighter = new PlayerCombat(CombatRules, Player.Pistol);
      Hits = new HitRegistry(CombatRules);
      _stashes.Clear();
      foreach (var st in State.World.Stashes) _stashes[st.Id] = new Stash(st);
      Events.Clear(); _mod.Clear();
      Ticker.Reset();
      Run.NewGame(Events);
    }

    static GameDefs LoadDefs()
    {
      var defs = DefsLoader.Load(name => { var ta = Resources.Load<TextAsset>("Data/" + name); return ta != null ? ta.text : null; });
      foreach (var e in defs.Errors) Debug.LogWarning("SNOW defs: " + e);
      return defs;
    }

    /// <summary>M1: M1Run builds the state and every module; the shared fields point at its instances so the
    /// controllers keep working. LegacyRun / Dealer / RaidSystem are built over the same state as views only
    /// (inbox, stats, job board fallback); they are never ticked.</summary>
    void NewGameM1(SnowConfig c)
    {
      if (Defs == null) Defs = LoadDefs();
      AdoptM1(M1Run.NewGame((ulong)Mathf.Max(0, c.seed), Defs), true);
    }

    /// <summary>The M1 day length (DayRules), for SaveCodec.Load so a loaded clock keeps the M1 day.</summary>
    public double M1DaySec { get { if (Defs == null) Defs = LoadDefs(); return DayRules.FromDefs(Defs).DaySec; } }

    /// <summary>Load: a state SaveCodec rebuilt becomes the live M1 run (no opening Start: it is mid-run).</summary>
    public void LoadM1(SnowConfig c, GameState loaded)
    {
      BuildRules(c);
      Mode = SimMode.M1;
      if (Defs == null) Defs = LoadDefs();
      AdoptM1(loaded, false);
    }

    void AdoptM1(GameState state, bool start)
    {
      State = state;
      M1 = new M1Run(State, Defs, new SidewalkCopNav(Graph));
      Law = M1.Police; Econ = M1.Econ; Orders = M1.Orders; Opening = M1.Opening;
      Bench = M1.Bench; Wallet = M1.Wallet; Bag = M1.Bag;
      Fighter = M1.Fighter; Hits = M1.Hits; CombatRules = M1.CombatRules;
      Run = new LegacyRun(State, State.Story, Legacy, Econ, Orders);
      Raids = new RaidSystem(State.Raids, RaidRules);
      Dex = new Dealer(State.Dealer, RaidRules);
      _stashes.Clear();
      foreach (var st in State.World.Stashes) _stashes[st.Id] = new Stash(st);
      Events.Clear(); _mod.Clear();
      Ticker.Reset();
      if (start) M1.Start(Events);
    }

    /// <summary>Brain fallback spot (backup spawn, stuck reposition, despawn walk): outside the station door.</summary>
    public void SetPoliceDoor(V3 door) { if (M1 != null && M1.Brain != null) M1.Brain.Tuning.PoliceDoor = door; }

    /// <summary>The run is live (legacy: until the summary / end screen; M1 has no run end yet).</summary>
    public bool Playing => IsM1 || Run.Playing;

    /// <summary>The phone's job list owner (selection and the compass job).</summary>
    public JobBoard Board => IsM1 ? M1.Jobs : Run.Board;

    public Stash Stash(string id) { Stash s; return id != null && _stashes.TryGetValue(id, out s) ? s : null; }
    public IEnumerable<Stash> Stashes => _stashes.Values;

    // ---- commands -------------------------------------------------------------------------------

    string _bribeFlag; int _bribeFlagDay = -1;
    string BribeFlag()
    {
      if (_bribeFlagDay != Clock.Day) { _bribeFlagDay = Clock.Day; _bribeFlag = "legacy_bribed_day_" + _bribeFlagDay; }
      return _bribeFlag;
    }

    /// <summary>Pike took his fee today.</summary>
    public bool Bribed => State.World.HasFlag(BribeFlag());

    /// <summary>Today's bribe: clean cash, once per day, cools every stash.</summary>
    public MoneyResult Bribe(long price)
    {
      if (Bribed) return MoneyResult.InvalidAmount;
      var r = Wallet.TrySpend(price, cleanOnly: true);
      if (r != MoneyResult.Ok) return r;
      State.World.SetFlag(BribeFlag());
      RaidSystem.BribeCooldown(State.World, RaidRules);
      Run.RecordSpent(price);
      return r;
    }

    public DealerVisit VisitDealer()
    {
      var v = Dex.Visit(Orders.Rep, Bag, Wallet, _mod);
      if (v.Action == DealerAction.Hired) Run.RecordSpent(RaidRules.DealerPrice);
      if (v.Collected > 0) Run.RecordEarned(v.Collected);
      Forward();
      return v;
    }

    /// <summary>Dealer sales for one fixed tick (copNear: a cop is near his corner, decided by the Runtime).</summary>
    public DealerTickResult TickDealer(double dt, bool copNear)
    {
      var r = Dex.Tick(dt, copNear, Econ, State.Rng.Police, _mod);
      if (r.Sold) Run.RecordDealerSale();
      if (r.Arrested) Run.RecordSeized(r.Lost);
      Forward();
      return r;
    }

    /// <summary>Stored heat for the game time that passed, then the raid step (raids are off in M1).</summary>
    public RaidTickResult TickRaids(double dt, long gameSecondsPassed)
    {
      if (gameSecondsPassed > 0) RaidSystem.AddStoredHeat(State.World, RaidRules, gameSecondsPassed / 3600.0);
      var r = Raids.Tick(dt, Clock, State.World, Police, _mod);
      if (r.Scheduled) Run.FocusRaid();
      if (r.Outcome == RaidOutcome.Seized)
      {
        Run.RecordSeized(r.SeizedPacks + CansAsBricks(r.SeizedCans));
        Run.AddStrike(StrikeCause.Raid, Events);
      }
      Forward();
      return r;
    }

    public IReadOnlyList<int> SpawnSquad(Vector3 policeDoor, Vector3 stashPos)
    {
      var ids = Raids.SpawnSquad(State.World, Police, GameContext.ToSim(policeDoor), GameContext.ToSim(stashPos), _mod);
      Forward();
      return ids;
    }

    public int CansAsBricks(int cans) => Mathf.CeilToInt(cans / (float)Mathf.Max(1, Econ.CansPerBag));

    /// <summary>Ends a stop-and-search: rolls the search (police stream) and, if found, seizes the bag and
    /// adds a strike. Returns whether product was found.</summary>
    public bool ResolveStop(Vector3 playerPos)
    {
      _packSpecials.Clear();
      foreach (var p in Bag.Items) _packSpecials.Add(p.Mix);
      var o = Law.ResolveStop(Police, State.Rng.Police, Bag.LooseCans, _packSpecials, GameContext.ToSim(playerPos), null);
      if (!o.Found) return false;
      Bag.SeizeProduct(out int packs, out int cans);
      Run.RecordSeized(packs + CansAsBricks(cans));
      RaidSystem.SearchSeizureHeat(State.World, RaidRules);
      Run.AddStrike(StrikeCause.Search, Events);
      return true;
    }

    /// <summary>Health ran out: lose cash and the bag, the clock jumps, the police stand down.</summary>
    public long Blackout()
    {
      long lost = Run.Blackout(Bag, Wallet, Events);
      Law.Clear(Police, Events);
      return lost;
    }

    /// <summary>Summary screen → next morning: story, stash cooling, dealer bail, police reset.</summary>
    public void NextDay()
    {
      Raids.ResolveNow(State.World, Police, _mod);
      RaidSystem.NightCooldown(State.World, RaidRules);
      Dex.NewDay();
      Law.NewDay(Police);
      Run.ContinueToNextDay(Events);
      Forward();
    }

    /// <summary>Moves dealer/raid events into the main queue; their texts are added to the inbox first.</summary>
    void Forward()
    {
      for (int i = 0; i < _mod.Count; i++)
      {
        SimEvent e = _mod[i];
        if (e.Kind == SimEventKind.Text && e.Value == 0) Run.Inbox.Send(e.From, e.Text, Clock, Events);
        else Events.Push(e);
      }
      _mod.Clear();
    }

    // ---- view helpers ---------------------------------------------------------------------------

    public bool Wanted => IsM1 ? Police.StarLevel > 0 : Police.Wanted;
    public float Suspicion01 => Police.Suspicion / 100f;
    public float HourOfDay => (float)Clock.HourOfDay;

    // ---- Lefty (pistol and ammo, dirty cash) ----------------------------------------------------------

    /// <summary>Lefty deals once Dex's first front is repaid (unlock list: "lefty").</summary>
    public bool LeftyOpen => State.Dex.FirstFrontRepaid;

    /// <summary>Buys the pistol (loaded); on success records the spend and fires opening beat 16.</summary>
    public CombatBuy BuyPistol()
    {
      if (IsM1) return M1.BuyPistol(Events);
      var r = Fighter.BuyPistol(Wallet, LeftyOpen);
      if (r == CombatBuy.Ok) { Run.RecordSpent(CombatRules.PistolPrice); Opening.OnPistolBought(Clock, Events); }
      return r;
    }

    public CombatBuy BuyAmmo()
    {
      if (IsM1) return M1.BuyAmmo();
      var r = Fighter.BuyAmmo(Wallet);
      if (r == CombatBuy.Ok) Run.RecordSpent(CombatRules.AmmoPrice);
      return r;
    }

    /// <summary>The order open at a drop, or null.</summary>
    public Order OrderAt(string dropId)
    {
      var open = Orders.Open;
      for (int i = 0; i < open.Count; i++) if (open[i].DropId == dropId) return open[i];
      return null;
    }
  }
}
