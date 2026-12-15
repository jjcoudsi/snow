// Snow.Sim story (M1 switch-on): the game run (M1 is the only mode). One object owns every M1 module over one
// GameState and runs them in a fixed order each 20 Hz tick, plus the player commands the Runtime calls.
// docs/studio/wave3/M1-wiring.md lists the hooks; each one is marked "wiring:" below.
//
// Tick order (one FixedTicker tick, TickDt real seconds; nothing reads wall time):
//   1. Clock + day      DayFlow.TickM1 (06:00 resets, Lights Out edges); 04:00 crossed awake → PassOut.
//   2. Police rules     PoliceRules.Tick (M1: sight → meters → aim → search → escape → Known decay);
//                       a finished stop → ResolveStop → Caught.Busted.
//   3. Cop brains       CopBrain.Tick (needs an ICopNav) → intents for the Runtime, damage to the player,
//                       a tackle-arrest → Caught (Arrest); backup / missing baseline patrols reported.
//   4. Combat           PlayerCombat.Tick, HitRegistry.Tick (cops kept registered); player down → Caught (KO).
//   5. Street panel     a caller's dial timer; the panel closes on a search or stars.
//   6. Bench            PackingStation.Tick while the pack key is held at the motel bench.
//   7. Dex + orders     Dex.Tick (deadline / vig / cut catch-up); Regulars.SupplyAvailable = Dex.IsSelling or
//                       product held (wiring); OrderBoard.Tick → Regulars.Tick (win-back, idle, new orders).
//   8. Story            Opening.Tick, OnCopNoticed (beat 7, eye starts filling), payback catch-up (beat 12 when
//                       the take cut squared the tab), OnOrdersOpen, StageGate.Check (beat 17; talk held for Dex's lot).
//   9. Street events    EventDirector.Tick on the events stream (blocked on a caught / pass-out tick).
//  10. Routing          events pushed this tick: snitch → Known (wiring), StarsChanged → Opening beats 11 and
//                       OnChaseEnded (wiring), every event → EventDirector.Observe (wiring), module texts → Inbox.
//  11. Mirror           PlayerState.Stars / Known / Health from Police and Combat (saved fields).
// Time skips (sleep, pass out, caught, busted) all go through DayFlow with the same listener list:
// Regulars (Walt's evening text, missed orders) and this run's own hook (a live street event ends, an open
// panel closes). wiring: Caught → Police StarsAfter / KnownAfter,
// sleep → Known ×0.5.
using System;
using System.Collections.Generic;
using Snow.Sim.Combat;
using Snow.Sim.Customers;
using Snow.Sim.Events;
using Snow.Sim.Police;

namespace Snow.Sim.Story
{
  /// <summary>What the Runtime knows about the player and the world this tick (positions, volumes, input).</summary>
  public struct M1Input
  {
    /// <summary>Police inputs (position, product, sprint, crouch, aim, alley, door-hide...). LightsOut is set by the run.</summary>
    public PolicePlayerInput Police;
    /// <summary>Street zone the player stands in (null = none): saturation, pedestrians, Jo's conversion.</summary>
    public string ZoneId;
    /// <summary>Pack key held at the motel bench.</summary>
    public bool PackHeld;
    /// <summary>Product to pack (null = PlayerState.PackProduct).</summary>
    public string PackProduct;
    public float PlayerSpeedMps;
    public bool InCover;
    /// <summary>Camera view test for cop spawns and despawns (null = nothing is in view).</summary>
    public ICopView View;
    /// <summary>Street events: indoors, blocked (a talk, the phone, a cutscene), distances for eligibility.</summary>
    public bool Indoors, Blocked, PatrolNearFood, PistolVisible;
    public double MachineDistM, BeachDistM;
  }

  /// <summary>What one tick asks of the Runtime.</summary>
  public struct M1TickResult
  {
    /// <summary>Spawn one backup cop at BackupPos (then <see cref="M1Run.AddCop"/> with backup = true).</summary>
    public bool SpawnBackup;
    public V3 BackupPos;
    /// <summary>Baseline patrols below the day's number (spawn out of view, then AddCop).</summary>
    public int PatrolsMissing;
    /// <summary>The bench result this tick (default = nothing happened).</summary>
    public PackResult Pack;
    /// <summary>A caught / busted / pass-out outcome ran this tick (move the player to WakeAt, fade).</summary>
    public bool Caught, PassedOut;
    public CaughtResult CaughtResult;
    public PassOutResult PassOut;
    /// <summary>A street event started this tick (id), or null.</summary>
    public string EventStarted;
  }

  public sealed class M1Run
  {
    public const int Player0 = 0;

    public readonly GameState Game;
    public readonly GameDefs Defs;
    public readonly EconomyRules Econ;
    public readonly DayFlow Day;
    public readonly Caught Caught;
    public readonly Inbox Inbox;
    public readonly Opening Opening;
    public readonly StageGate Gate;
    public readonly Dex Dex;
    public readonly Regulars Regulars;
    public readonly OrderBoard Orders;
    public readonly Saturation Saturation;
    public readonly Wallet Wallet;
    public readonly Inventory Bag;
    public readonly PackingStation Bench;
    public readonly Stash Motel;
    public readonly Pedestrians Pedestrians;
    public readonly StreetDeal Street;
    public readonly EventDirector Director;
    public readonly PoliceRules Police;
    /// <summary>Null when the run was made without an ICopNav (cops then only run the perception rules).</summary>
    public readonly CopBrain Brain;
    public readonly CombatRules CombatRules;
    public readonly PlayerCombat Fighter;
    public readonly HitRegistry Hits;
    public readonly JobBoard Jobs = new JobBoard();

    /// <summary>Real seconds per tick (1 / 20).</summary>
    public readonly double TickDt;
    readonly float _dtF;
    readonly int _player;
    readonly List<ITimeSkipListener> _listeners = new List<ITimeSkipListener>(4);
    readonly List<CopIntent> _intents = new List<CopIntent>(12);
    readonly List<int> _packSpecials = new List<int>(8);
    readonly List<int> _removed = new List<int>(4);
    readonly EventQueue _scratch = new EventQueue(256);
    M1Input _last;
    bool _autosave, _copNoticed;
    int _lastStars;

    /// <summary>The open street sale panel (null = none). Panels are not saved (GAME_PLAN 6.2).</summary>
    public StreetDealState Deal { get; private set; }

    /// <param name="nav">Cop paths (Sim/Nav adapter <see cref="SidewalkCopNav"/>, or a NavMesh one); null = no brains.</param>
    public M1Run(GameState game, GameDefs defs, ICopNav nav = null, int player = Player0)
    {
      Game = game ?? throw new ArgumentNullException(nameof(game));
      Defs = defs ?? throw new ArgumentNullException(nameof(defs));
      _player = player;
      PlayerState p = game.Player(player) ?? throw new ArgumentException("no such player", nameof(player));
      if (game.Rng == null) game.Rng = new SimRandom(game.Seed);

      Econ = EconomyRules.FromDefs(defs);
      var dayRules = DayRules.FromDefs(defs);
      Day = new DayFlow(dayRules);
      if (game.Clock == null) game.Clock = Day.NewClock(defs.Start.Day, defs.Start.TimeMinute);
      TickDt = 1.0 / game.Clock.TickHz;
      _dtF = (float)TickDt;
      Caught = new Caught(CaughtRules.FromDefs(defs), Day);

      Inbox = new Inbox(game.Story, 20, player);
      Opening = new Opening(game.Opening, OpeningRules.FromDefs(defs), game.World, Inbox, player);
      Gate = new StageGate(StageGateRules.FromDefs(defs));
      var dexRules = DexRules.FromDefs(defs);
      Dex = new Dex(game.Dex ?? (game.Dex = Dex.NewState(dexRules)), dexRules, Econ, player);

      Regulars = new Regulars(game.Customers.Regulars, RegularsRules.FromDefs(defs), game.Rng.Street) { BondSink = Dex };
      Orders = new OrderBoard(game.Customers, OrderRules.FromDefs(defs), game.Rng.Street, game.World, Regulars) { Econ = Econ };
      Saturation = new Saturation(game.Saturation, Econ);
      Wallet = new Wallet(p.Wallet, Econ);
      Bag = new Inventory(p.Inventory);
      Bench = new PackingStation(Econ);
      StashState motel = game.World.FindStash(StashState.MotelId);
      if (motel == null) game.World.Stashes.Add(motel = new StashState { Id = StashState.MotelId, Owned = true });
      Motel = new Stash(motel);

      var street = StreetTuning.FromDefs(defs);
      Pedestrians = new Pedestrians(street);
      Street = new StreetDeal(street);
      Director = new EventDirector(EventCatalog.FromDefs(defs), player);

      Police = PoliceRules.ForM1(defs, game.Rng.Police, player);
      if (nav != null) Brain = new CopBrain(Police.M1Tuning, BrainTuning.FromDefs(defs), nav, player);
      CombatRules = CombatRules.FromDefs(defs);
      Fighter = new PlayerCombat(CombatRules, p.Pistol);
      Fighter.RestoreHealth(p.Health); // a loaded game keeps its saved health (NewGame sets it to full)
      Hits = new HitRegistry(CombatRules);

      _listeners.Add(Regulars);
      _listeners.Add(new SkipHook(this));
      _lastStars = game.Police.StarLevel;
    }

    // ---- views -------------------------------------------------------------------------------------

    public GameClock Clock => Game.Clock;
    public PlayerState Player => Game.Player(_player);
    public PoliceState PoliceState => Game.Police;
    public double PlaySec => Game.PlaySeconds;
    /// <summary>The cops' orders from the last tick (move, face, aim, fire, despawn). Read, don't keep.</summary>
    public IReadOnlyList<CopIntent> Intents => _intents;
    public IReadOnlyList<ITimeSkipListener> TimeSkipListeners => _listeners;
    /// <summary>An autosave trigger fired (front, payback, pistol, gate, sleep). Save when calm, then <see cref="ClearAutosave"/>.</summary>
    public bool AutosaveDue => _autosave || Opening.AutosaveDue;
    public void ClearAutosave() { _autosave = false; Opening.AutosaveDue = false; }
    public bool HoldsProduct => Dex.HoldsProduct(Bag.State, Game.World.Stashes);
    public bool StageTwoReached => Opening.Fired(Beat.StageGate);
    public IReadOnlyList<Job> BuildJobs() => Jobs.BuildM1(Opening, Dex.State, Orders);

    // ---- new game ----------------------------------------------------------------------------------

    /// <summary>
    /// A fresh M1 game: $200 dirty, $0 clean, fists only (no pistol, no ammo), Day 1 08:00 at the M1 day length,
    /// M1 carry limits, Street Cut on the bench, motel bench owned, no garage, Dex Bond 50, Known 0.
    /// Economy, orders and police run their M1 rules. Call <see cref="Start"/> after building the run.
    /// </summary>
    public static GameState NewGame(ulong seed, GameDefs defs)
    {
      if (defs == null) throw new ArgumentNullException(nameof(defs));
      EconomyRules econ = EconomyRules.FromDefs(defs);
      GameState g = GameState.NewGame(seed, defs, econ);
      var day = DayRules.FromDefs(defs);
      g.Clock = GameClock.StartAt(defs.Start.Day, defs.Start.TimeMinute, day.DaySec);
      var dexRules = DexRules.FromDefs(defs);
      var combat = CombatRules.FromDefs(defs);
      foreach (PlayerState p in g.Players)
      {
        p.Pistol = new PistolState();
        p.Health = combat.PlayerHp;
        p.Stars = 0;
        p.Known = 0;
        p.PackProduct = dexRules.FrontProduct;
        p.Wallet.LimitsDay = econ.LimitsDayAt(g.Clock.TotalSeconds);
      }
      g.Dex = Dex.NewState(dexRules);
      g.Opening = new OpeningState();
      g.Story = new StoryState();
      return g;
    }

    /// <summary>Beat 0 (in control in Room 7). Safe to call again on a loaded game (no-op once started).</summary>
    public void Start(EventQueue events) => Opening.Start(Clock, events);

    // ---- the tick ----------------------------------------------------------------------------------

    /// <summary>One fixed tick in the documented order. <paramref name="events"/> receives everything the
    /// modules push (null = a scratch queue, cleared after routing).</summary>
    public M1TickResult Tick(in M1Input input, EventQueue events = null)
    {
      EventQueue q = events ?? _scratch;
      int from = q.Count;
      var r = new M1TickResult();
      _last = input;
      _last.Police.LightsOut = Day.IsLightsOut(Clock);
      PolicePlayerInput pin = _last.Police;
      PoliceState ps = Game.Police;

      // 1. clock + day
      DayTick dt = Day.TickM1(Clock);
      Game.PlaySeconds += TickDt;
      if (dt.PassOutDue)
      {
        r.PassOut = Day.PassOut(Clock, Wallet, _listeners, q, _player);
        r.PassedOut = r.PassOut.Ok;
      }

      // 2. police rules
      PoliceTickResult pr = Police.Tick(ps, _dtF, pin, q);
      if (pr.StopDue && !r.PassedOut) RunStop(pin, q, ref r);

      // 3. cop brains
      if (Brain != null && !r.Caught)
      {
        var w = new BrainInput { Day = Clock.Day, PlayerSpeedMps = input.PlayerSpeedMps, PlayerInCover = input.InCover, View = input.View, Rng = Game.Rng.Police };
        BrainResult br = Brain.Tick(ps, _dtF, pin, w, q, _intents);
        if (br.Damage > 0) Fighter.TakeHit(br.Damage);
        if (br.SpawnBackup) { r.SpawnBackup = true; r.BackupPos = br.SpawnPos; }
        if (br.Arrested) RunCaught(CaughtKind.Arrest, q, ref r);
        foreach (CopIntent it in _intents) if (it.Despawn) Hits.Remove(it.CopId);
        r.PatrolsMissing = PatrolTopUp(ps, Brain.Tuning.Baseline(Clock.Day), Brain.Tuning.CopCap);
      }
      else _intents.Clear();

      // 4. combat
      foreach (CopRecord c in ps.Cops) Hits.Add(c.Id, TargetKind.Cop);
      Fighter.Tick(TickDt);
      _removed.Clear();
      Hits.Tick(TickDt, _removed);
      if (Fighter.IsDown && !r.Caught) RunCaught(ps.StarLevel >= 3 ? CaughtKind.KnockedOut : CaughtKind.Arrest, q, ref r);

      // 5. street panel
      if (Deal != null)
      {
        Street.CheckPolice(Deal, ps);
        Street.Tick(Deal, TickDt, Police, ps, q);
        if (Deal.Closed) Deal = null;
      }

      // 6. bench
      if (input.PackHeld) r.Pack = Bench.Tick(TickDt, true, Player, Bag, Wallet, Motel, input.PackProduct ?? Player.PackProduct);
      else Bench.Cancel();
      if (r.Pack.Outcome == PackOutcome.Packed) q.Push(new SimEvent(SimEventKind.Note, _player, null, "note.packed", cue: input.PackProduct ?? Player.PackProduct, value: r.Pack.Mix));

      // 7. Dex + orders (wiring: Dex.IsSelling feeds Regulars.SupplyAvailable)
      Dex.Tick(Clock, q);
      Regulars.SupplyAvailable = Dex.IsSelling(Clock) || HoldsProduct;
      Orders.Tick(TickDt, Clock, q);

      // 8. story
      Opening.Tick(Clock, q);
      if (!_copNoticed && CopEyeFilling(ps)) { _copNoticed = true; Opening.OnCopNoticed(pin.ProductInHand, Clock, q); } // beat 7
      if (!CopEyeFilling(ps)) _copNoticed = false;
      if (Dex.State.FirstFrontRepaid && !Opening.Fired(Beat.PayDex))   // review F3: squared by the take cut
        Opening.OnTabSquared(Regulars, Clock, q);
      Opening.OnOrdersOpen(Orders.Open.Count, q);
      Gate.Check(Opening, Dex.State, Regulars, Clock, q); // beat 17; the talk is derived from saved state (GateTalkPending)

      // 9. street events (wiring: StreetContext + the events stream). Never on a tick the player was caught,
      // busted or passed out (analytics review of M1-22): those ticks count as blocked.
      StreetContext ctx = Context(input, ps);
      if (r.Caught || r.PassedOut) ctx.Blocked = true;
      r.EventStarted = Director.Tick(Game.Customers.Events, ctx, Game.Rng.Events, q);

      // 10. routing, 11. mirror
      Route(q, from);
      Mirror(ps);
      if (events == null) _scratch.Clear();
      return r;
    }

    StreetContext Context(in M1Input x, PoliceState ps) => new StreetContext
    {
      PlaySec = Game.PlaySeconds,
      Day = Clock.Day,
      Stars = ps.StarLevel,
      Blocked = x.Blocked || Deal != null || ps.InStop,
      Indoors = x.Indoors,
      HoldingPack = Bag.PackCount > 0,
      Carrying = HoldsProductOnPerson(),
      FreeCops = FreeCops(ps),
      PatrolNearFood = x.PatrolNearFood,
      MachineDistM = x.MachineDistM,
      BeachDistM = x.BeachDistM,
    };

    bool HoldsProductOnPerson() => Bag.CarryingProduct;

    /// <summary>Patrols to add now (M1-26 review F1): back to the baseline, but only while no stars are up
    /// (GAME_PLAN 9.2: backup returns the count to baseline after stars clear) and never past the cop cap, which
    /// counts KO'd bodies still in the world, like the backup cap (CopBrain; raid squads are separate).</summary>
    public static int PatrolTopUp(PoliceState ps, int baseline, int cap)
    {
      if (ps.StarLevel > 0) return 0;
      int total = 0;
      foreach (CopRecord c in ps.Cops) if (c.Mode != CopMode.Raid) total++;
      return Math.Max(0, Math.Min(baseline - Patrols(ps), cap - total));
    }

    static int Patrols(PoliceState ps)
    {
      int n = 0;
      foreach (CopRecord c in ps.Cops) if (!c.IsBackup && c.Mode != CopMode.Down && c.Mode != CopMode.Raid) n++;
      return n;
    }

    static int FreeCops(PoliceState ps)
    {
      int n = 0;
      foreach (CopRecord c in ps.Cops) if (c.Mode == CopMode.Patrol) n++;
      return n;
    }

    void Mirror(PoliceState ps)
    {
      PlayerState p = Player;
      p.Stars = ps.StarLevel;
      p.Known = ps.Known;
      p.Health = Fighter.HealthInt;
    }

    // ---- event routing -------------------------------------------------------------------------------

    /// <summary>Hooks over the events pushed since <paramref name="from"/> (and any pushed while routing).</summary>
    void Route(EventQueue q, int from)
    {
      PoliceState ps = Game.Police;
      EventsState es = Game.Customers.Events;
      for (int i = from; i < q.Count && i < from + 1024; i++)
      {
        SimEvent e = q[i];
        Police.Known.OnEvent(ps, e);              // wiring: snitch → Known = max(K, 0.6)
        Director.Observe(es, e, Game.PlaySeconds); // wiring: organic beats keep the director quiet
        switch (e.Kind)
        {
          case SimEventKind.StarsChanged:
            Opening.OnStars(e.Value, Clock, q);     // beat 11, Known texts
            if (e.Value == 0 && _lastStars > 0) Director.OnChaseEnded(es, Game.PlaySeconds); // wiring
            if (e.Value > 0 && Deal != null) Street.CheckPolice(Deal, ps);
            _lastStars = e.Value;
            break;
          case SimEventKind.Text:
            ToInbox(e);
            break;
          case SimEventKind.OrderClosed:
            StoryState st = Game.Story;
            if (st.ActiveJob == JobKind.Order && st.ActiveOrderId == e.Value) { st.ActiveJob = JobKind.None; st.ActiveOrderId = 0; }
            break;
        }
      }
    }

    /// <summary>Routes one event the Runtime pushed itself (a crime note, a robbery, a sound) through the same
    /// hooks as the tick's own events. The event and any reactions are queued on <paramref name="events"/>.</summary>
    public void Notify(in SimEvent e, EventQueue events)
    {
      EventQueue q = events ?? _scratch;
      int from = q.Count;
      q.Push(e);
      Route(q, from);
      if (events == null) _scratch.Clear();
    }

    /// <summary>Texts the modules pushed without the Inbox (Dex, regulars, Tess) go into the phone with their args.</summary>
    void ToInbox(in SimEvent e)
    {
      InboxMessage had = e.Value > 0 ? Inbox.Find(e.Value) : null;
      if (had != null && had.TextId == e.Text && had.From == e.From) return; // sent through the Inbox already
      InboxMessage m = Inbox.Add(e.From, e.Text, Clock);
      string text = e.Text ?? "";
      if (text.IndexOf(".order.", StringComparison.Ordinal) > 0)
      {
        Order o = Orders.Find(e.Value);
        if (o != null)
        {
          m.With("count", o.Packs).With("mix", o.MinMix).With("product", o.ProductId ?? "").With("place", o.DropId ?? "")
           .With("time", o.DueAt % GameClock.SecondsPerDay / GameClock.SecondsPerMinute);
        }
      }
      else if (text == "dex.winback") m.With("name", e.Cue ?? "");
      else if (text == "dex.debt.remind90") m.With("time", e.Value);
      else if (e.Value != 0) m.With("amount", e.Value);
    }

    // ---- caught / busted -----------------------------------------------------------------------------

    void RunStop(in PolicePlayerInput pin, EventQueue q, ref M1TickResult r)
    {
      _packSpecials.Clear();
      foreach (PackStack s in Bag.State.Packs) for (int i = 0; i < s.Count; i++) _packSpecials.Add(s.Mix);
      StopOutcome stop = Police.ResolveStop(Game.Police, Game.Rng.Police, Bag.LooseCans, _packSpecials, pin.Pos, q);
      if (!stop.Found) return;
      CaughtResult c = Caught.Busted(Wallet, Bag, null, Clock, Game.Police.Known, _listeners, q, _player);
      AfterCaught(c, q);
      r.Caught = !c.WarningOnly;
      r.CaughtResult = c;
    }

    void RunCaught(CaughtKind kind, EventQueue q, ref M1TickResult r)
    {
      r.CaughtResult = ApplyCaught(kind, q);
      r.Caught = true;
    }

    /// <summary>Cuffed / KO'd / busted now (also called by the Runtime for outcomes it detects). Applies the
    /// loss and the skip, then (wiring) Police: stars → StarsAfter (chase cleared), Known = max(K, KnownAfter).</summary>
    public CaughtResult ApplyCaught(CaughtKind kind, EventQueue events)
    {
      CaughtResult c = kind == CaughtKind.Busted
        ? Caught.Busted(Wallet, Bag, null, Clock, Game.Police.Known, _listeners, events, _player)
        : Caught.Apply(kind, Wallet, Bag, Clock, Game.Police.Known, _listeners, events, _player);
      AfterCaught(c, events);
      return c;
    }

    void AfterCaught(in CaughtResult c, EventQueue events)
    {
      if (c.WarningOnly) return;
      PoliceState ps = Game.Police;
      if (c.StarsAfter >= 0)
      {
        Police.Clear(ps, events);
        ps.StarLevel = c.StarsAfter;
      }
      if (c.KnownAfter > ps.Known) ps.Known = c.KnownAfter;
      if (c.Kind != CaughtKind.Busted) Fighter.HealFull();
      CloseDeal(WalkReason.SearchStarted);
      Bench.Cancel();
      Mirror(ps);
    }

    // ---- time skips ----------------------------------------------------------------------------------

    /// <summary>This run's own skip listener: a live street event ends (interrupted), an open panel closes. Known is
    /// not decayed over a skip (Police owns it: Caught sets a floor, sleep halves it).</summary>
    sealed class SkipHook : ITimeSkipListener
    {
      readonly M1Run _r;
      public SkipHook(M1Run run) { _r = run; }

      public void OnTimeSkipped(in TimeSkip skip, GameClock clock, EventQueue events)
      {
        EventsState es = _r.Game.Customers.Events;
        if (es.HasLive) _r.Director.End(es, EventEnd.Interrupted, _r.Game.PlaySeconds, events);
        _r.CloseDeal(WalkReason.PlayerLeft);
      }
    }

    // ---- outfits (GAME_PLAN 10.3) ---------------------------------------------------------------------

    /// <summary>Outfits in the Room 7 wardrobe: 0 Starter jacket, 1 Beach tee, 2 Night hoodie.</summary>
    public const int OutfitCount = 3;

    /// <summary>
    /// Change outfit at the Room 7 wardrobe (the Runtime checks the place). <paramref name="seen"/>: a cop sees
    /// the player now. Unseen: Known ×0.3 once per Known episode, and while Searching a one-off escape boost once
    /// per wanted episode (Escape.OutfitChanged). Returns Invalid for a bad index, Same for the worn one.
    /// </summary>
    public OutfitResult ChangeOutfit(int index, bool seen, EventQueue events)
    {
      PlayerState p = Player;
      if (index < 0 || index >= OutfitCount) return new OutfitResult(OutfitOutcome.Invalid, false, false);
      if (index == p.Outfit) return new OutfitResult(OutfitOutcome.Same, false, false);
      PoliceState ps = Game.Police;
      float k = ps.Known;
      p.Outfit = index;
      bool escape = Police.Escape.OutfitChanged(ps, seen); // also runs Known.OutfitChanged
      Mirror(ps);
      return new OutfitResult(OutfitOutcome.Changed, ps.Known < k, escape);
    }

    /// <summary>Sleep (Room 7 bed, 20:00-04:00, calm is the caller's check): skip to 08:00, heal, Known ×0.5
    /// (wiring), autosave.</summary>
    public SleepResult Sleep(EventQueue events)
    {
      if (Game.Police.StarLevel > 0 || Game.Police.InStop) return new SleepResult(false, default, false, false, EconomyRules.BasisPoints);
      SleepResult s = Day.Sleep(Clock, _listeners, events, _player);
      if (!s.Ok) return s;
      Police.Known.Slept(Game.Police);
      if (s.HealFull) Fighter.HealFull();
      if (s.Autosave) _autosave = true;
      Mirror(Game.Police);
      return s;
    }

    // ---- Dex and the opening -----------------------------------------------------------------------

    /// <summary>Talk to Dex. Beat 2 the first time (the intro talk; finish it with <see cref="FinishIntro"/>).
    /// Null when there is no scripted talk now (the Runtime then shows pay / shop prompts).</summary>
    public Conversation TalkToDex(EventQueue events)
    {
      Conversation c = Opening.TalkToDex(events);
      if (c != null) return c;
      if (PaybackTalkPending) { Opening.State.PaybackTalkShown = true; return Conversation.Payback; }
      // Review F4c: the gate talk is "sunset at the motel lot": held until Dex is talked to from 17:00.
      if (GateTalkPending && Clock.MinuteOfDay >= GateTalkFromMinute) return Conversation.Gate;
      return null;
    }

    /// <summary>The sunset gate talk is waiting for the player at Dex's lot (beat 17 fired, not yet finished).
    /// Derived from saved state, so it survives a save/load (wiring review C2).</summary>
    public bool GateTalkPending => Opening.Fired(Beat.StageGate) && Opening.State.GateChoice == 0;

    /// <summary>Beat 12 fired (by payment or the take cut) and the payback talk has not been handed out yet.</summary>
    public bool PaybackTalkPending => Opening.Fired(Beat.PayDex) && !Opening.State.PaybackTalkShown;

    /// <summary>Review F4c: the gate talk plays from this minute (sunset).</summary>
    public const int GateTalkFromMinute = 17 * 60;

    /// <summary>The gate talk ended with reply 1 or 2: chapter one done (review F4a).</summary>
    public void FinishGate(int choice, EventQueue events)
    {
      Opening.FinishGate(choice, events);
    }

    /// <summary>Review F5: the number args of a talk's lines (Loc arg name and value), appended to
    /// <paramref name="into"/>. Returns how many were added.</summary>
    public int TalkArgs(Conversation talk, List<TalkArg> into)
    {
      if (talk == null || into == null) return 0;
      int n = into.Count;
      if (talk == Conversation.Intro)
      {
        into.Add(new TalkArg("dex.intro.03", "amount", Dex.Rules.FrontOwed));
        into.Add(new TalkArg("dex.intro.05", "cash", Wallet.Dirty));
        into.Add(new TalkArg("dex.intro.05", "amount", Wallet.Dirty)); // until the writer's T6 rename lands
      }
      else if (talk == Conversation.Payback)
      {
        foreach (ProductEconomy pe in Econ.Products)
          if (pe.CanBuyBag && pe.Id != Dex.Rules.FrontProduct) { into.Add(new TalkArg("dex.payback.02", "amount", pe.BagCost)); break; }
      }
      return into.Count - n;
    }

    static bool CopEyeFilling(PoliceState ps)
    {
      foreach (CopRecord c in ps.Cops) if (c.Mode != CopMode.Down && c.Awareness > 0f) return true;
      return false;
    }

    /// <summary>Beat 3: the front (4 packs, mix 3, owe $150). Autosave.</summary>
    public DexResult FinishIntro(int choice, EventQueue events) => Opening.FinishIntro(choice, Dex, Bag, Clock, events);

    /// <summary>Pay Dex from dirty cash. The first square fires beat 12 (Brenda and Walt unlock, Lefty opens) and
    /// returns the payback talk through <paramref name="talk"/>.</summary>
    public DexPayResult PayDex(long amount, EventQueue events, out Conversation talk)
    {
      DexPayResult paid = Dex.Pay(Wallet, amount, Clock, Game.World, events);
      talk = paid.Result == DexResult.Ok ? Opening.OnDexPaid(paid, Regulars, Clock, events) : null;
      if (talk != null) Opening.State.PaybackTalkShown = true;
      return paid;
    }

    /// <summary>Buy one bag from Dex (beat 13 on the first second-product bag).</summary>
    public DexResult BuyBag(string productId, EventQueue events)
    {
      DexResult r = Dex.BuyBag(productId, Wallet, Bag, Clock, events);
      if (r == DexResult.Ok) Opening.OnBagBought(productId, events);
      return r;
    }

    public DexResult MercyFront(EventQueue events) => Dex.TakeMercyFront(Wallet, Bag, Game.World.Stashes, Clock, events);

    /// <summary>Beat 4's guaranteed sale to Sandals Steve (counts as a street beat for the director).</summary>
    public long SellToSteve(string zoneId, EventQueue events)
    {
      long price = Opening.SellToSteve(Bag, Wallet, Econ, Saturation, zoneId, Clock, events);
      if (price > 0) Director.NoteBeat(Game.Customers.Events, Game.PlaySeconds);
      return price;
    }

    // ---- street deals ------------------------------------------------------------------------------

    /// <summary>A pedestrian walks up to buy (the Runtime picked who). Rolls the type on the street stream.</summary>
    public StreetCustomer Approach(string zoneId, EventQueue events)
    {
      var ctx = new StreetRollContext
      {
        PlaySec = Game.PlaySeconds,
        PistolVisible = _last.PistolVisible,
        Night = Day.IsLightsOut(Clock),
        Known = Game.Police.Known > 0f,
        ZoneId = zoneId,
      };
      StreetCustomer c = Pedestrians.Roll(Game.Street, ctx, Game.Rng.Street);
      Opening.OnApproach(Clock, events);
      if (c.Type == StreetType.Robber || c.Type == StreetType.Caller) Opening.OnRiskyBuyer(c.Type == StreetType.Robber, events);
      return c;
    }

    /// <summary>Opens the sale panel for one carried pack. A robber grabs at once (the packs leave the bag).</summary>
    public StreetDealState OpenDeal(in StreetCustomer customer, PackItem pack, string zoneId, V3 spot, EventQueue events)
    {
      if (Deal != null || !pack.IsProduct || !Carries(pack)) return null;
      long p0 = StreetDeal.BasePrice(Econ, Saturation, zoneId, pack.ProductId, pack.Mix, Clock.TotalSeconds, customer.PriceBonus);
      Deal = Street.Open(customer, pack.ProductId, pack.Mix, zoneId, p0, spot);
      if (Deal.Phase == StreetDealPhase.Robbed)
      {
        int n = Bag.TakeUpTo(p => p.IsProduct, Pedestrians.Tuning.RobberPacksGrabbed, null);
        events?.Push(new SimEvent(SimEventKind.Note, _player, null, "note.robbed", value: n));
        Deal = null;
      }
      return Deal;
    }

    bool Carries(PackItem pack)
    {
      foreach (PackStack s in Bag.State.Packs) if (s.Count > 0 && s.Mix == pack.Mix && s.ProductId == pack.ProductId) return true;
      return false;
    }

    /// <summary>The player asks a price. A sale settles at once (cash, Dex's cut, saturation, seen-dealing).</summary>
    public StreetDealPhase Ask(long ask, EventQueue events)
    {
      if (Deal == null) return StreetDealPhase.Walked;
      StreetDealPhase ph = Street.Ask(Deal, Street.SnapAsk(ask), Game.Rng.Street);
      if (ph == StreetDealPhase.Sold) SettleSale(Deal, _last.Police, events);
      else if (Deal.Closed) Deal = null;
      return ph;
    }

    public bool AcceptCounter(EventQueue events)
    {
      if (Deal == null || !Street.AcceptCounter(Deal)) return false;
      SettleSale(Deal, _last.Police, events);
      return true;
    }

    public bool TalkDown() => Deal != null && Street.TalkDown(Deal, Wallet);

    public void CloseDeal(WalkReason why)
    {
      if (Deal == null) return;
      Street.WalkAway(Deal, why);
      if (Deal.Closed) Deal = null; // a caller keeps dialling: the panel stays until the call ends
    }

    /// <summary>
    /// Books a sold street deal (wiring review M3: the one place a street sale is settled): the pack leaves the
    /// bag, then StreetDeal.Settle (cash, Dex's cut, saturation, seen-dealing), the sale note, Opening.OnSale
    /// (first sale, beat 5), the director beat and regulars' conversion. If the pack is no longer in the bag the
    /// buyer walks off and nothing is booked. Returns whether a cop saw the sale.
    /// </summary>
    public bool SettleSale(StreetDealState d, in PolicePlayerInput pin, EventQueue events)
    {
      if (d == null) return false;
      if (d == Deal) Deal = null;
      string pid = d.ProductId; int mix = d.Mix;
      if (!Bag.TryTake(p => p.ProductId == pid && p.Mix == mix, 1, null)) { Street.WalkAway(d, WalkReason.PlayerLeft); return false; }
      long now = Clock.TotalSeconds;
      bool seen = Street.Settle(d, Wallet, Saturation, Game.Street, now, Police, Game.Police, pin, events, Dex, Game.World);
      events?.Push(new SimEvent(SimEventKind.Note, _player, null, d.DexShare > 0 ? "note.sale.dexCut" : "note.sale",
        cue: d.ProductId, value: (int)Math.Min(int.MaxValue, d.Price - d.DexShare), count: (int)Math.Min(int.MaxValue, d.DexShare)));
      Opening.OnSale(Clock, events);
      Director.NoteBeat(Game.Customers.Events, Game.PlaySeconds); // wiring: street sales are beats
      Opening.OnRegularUnlocked(Regulars.OnStreetSale(d.ZoneId, Game.PlaySeconds, now), Clock, events);
      return seen;
    }

    // ---- orders, packing, money, gear ----------------------------------------------------------------

    /// <summary>Hand an order over at its drop. Seen-dealing is reported first (a cop seeing it costs trust).</summary>
    public DealResult Deliver(int orderId, EventQueue events)
    {
      bool copSaw = Police.ReportDeal(Game.Police, _last.Police, events);
      return Orders.Deliver(orderId, Bag, Wallet, Econ, Clock.TotalSeconds, copSaw, events);
    }

    public int MixUp() => Bench.MixUp(Player);
    public int MixDown() => Bench.MixDown(Player);
    /// <summary>Drops the bench's pack-in-progress (the Tick also does this whenever the pack key is up).</summary>
    public void CancelPack() => Bench.Cancel();

    public LaunderResult Launder(string machineId) => Wallet.LaunderAt(machineId, Clock.TotalSeconds);

    /// <summary>Lefty's pistol ($400 dirty, after Dex is repaid). Beat 16 and an autosave on success.</summary>
    public CombatBuy BuyPistol(EventQueue events)
    {
      CombatBuy r = Fighter.BuyPistol(Wallet, Dex.State.FirstFrontRepaid);
      if (r == CombatBuy.Ok) Opening.OnPistolBought(Clock, events);
      return r;
    }

    public CombatBuy BuyAmmo() => Fighter.BuyAmmo(Wallet);

    public BribeResult BribePike(EventQueue events) => Police.Known.PikeBribe(Game.Police, Wallet, Clock.Day, events);

    /// <summary>The player hit something registered (fist landed or a pistol hit). Hitting a cop is a crime
    /// (Police.ReportCrime); a KO'd cop goes Down.</summary>
    public HitResult HitTarget(int targetId, int damage, bool copSaw, EventQueue events, double staggerSec = 0)
    {
      HitResult h = Hits.Hit(targetId, damage, copSaw, staggerSec);
      if (!h.Hit || h.Kind != TargetKind.Cop) return h;
      Police.ReportCrime(Game.Police, damage >= CombatRules.PistolDamage ? CrimeKind.HitCop : CrimeKind.PunchCop, _last.Police, events, targetId);
      if (h.KnockedOut) Police.CopDowned(Game.Police, targetId, events);
      return h;
    }

    /// <summary>Adds a cop the Runtime spawned (patrol or backup) and registers it as a hit target.</summary>
    public CopRecord AddCop(int id, V3 pos, bool backup)
    {
      CopRecord c = Brain != null && backup ? Brain.AddBackup(Game.Police, id, pos) : Game.Police.AddCop(id, pos);
      Hits.Add(id, TargetKind.Cop);
      return c;
    }
  }

  /// <summary>ICopNav over the Sim/Nav sidewalk graph (corners are the intersections cops hold at 3 stars).</summary>
  public enum OutfitOutcome { Changed, Same, Invalid }

  /// <summary>An outfit change: whether Known dropped (×0.3) and whether the escape got its one-off boost.</summary>
  public readonly struct OutfitResult
  {
    public readonly OutfitOutcome Outcome;
    public readonly bool KnownCut, EscapeBoost;
    public OutfitResult(OutfitOutcome outcome, bool knownCut, bool escapeBoost) { Outcome = outcome; KnownCut = knownCut; EscapeBoost = escapeBoost; }
  }

  public sealed class SidewalkCopNav : ICopNav
  {
    readonly Snow.Sim.Nav.SidewalkGraph _g;
    readonly List<int> _corners = new List<int>();

    public SidewalkCopNav(Snow.Sim.Nav.SidewalkGraph graph)
    {
      _g = graph ?? throw new ArgumentNullException(nameof(graph));
      for (int i = 0; i < _g.NodeCount; i++) if (_g.Kind(i) == Snow.Sim.Nav.NavNodeKind.Corner) _corners.Add(i);
    }

    public Snow.Sim.Nav.SidewalkGraph Graph => _g;
    public int Nearest(V2 p) => _g.Nearest(p);
    public V2 NodePos(int node) => _g.Pos(node);
    public int PatrolStep(int node, int cameFrom, IRandom rng) => _g.PatrolStep(node, cameFrom, rng);
    public int NodesWithin(V2 centre, float radius, List<int> into) => _g.NodesWithin(centre, radius, into);

    public int NearestIntersections(V2 p, int count, List<V2> into)
    {
      into.Clear();
      for (int k = 0; k < count; k++)
      {
        int best = -1; float bd = float.MaxValue;
        foreach (int c in _corners)
        {
          V2 q = _g.Pos(c);
          float d = (q - p).SqrLength;
          if (d >= bd || Taken(into, q)) continue;
          bd = d; best = c;
        }
        if (best < 0) break;
        into.Add(_g.Pos(best));
      }
      return into.Count;
    }

    static bool Taken(List<V2> list, V2 q)
    {
      foreach (V2 v in list) if (v.Equals(q)) return true;
      return false;
    }
  }
}
