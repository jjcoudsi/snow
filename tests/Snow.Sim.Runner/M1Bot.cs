// M1 bot (runner mode "m1", and M1RunTests via a linked compile): a scripted player that plays the M1 rules
// through M1Run in a headless world, at 20 Hz, until the stage-2 gate or a real-time cap (45 min).
// Headless world (assumed, not data): places sit on sidewalk-graph nodes picked by a hash of their id; the
// player jogs in straight lines (6 m/s, sprint 7.5 m/s when fleeing); cops follow their intents; a cop has a
// clear line to the player within 30 m (no walls). Cops spawn when M1Run reports missing patrols or backup.
// The bot only deals with no cop within 25 m, complies with stops, runs from stars, sleeps at 20:00.
// Styles (M1-24): Default (the above), Cautious (40 m cop gap, mix 2, fair asks, safe zones, big pistol
// buffer), Greedy (15 m gap, mix 4, high asks, Depot Flats, sells to 02:00), Fighter (pistol early and shown,
// chases robbers, punches/shoots cops that close in). A soft lock (no product, no bag affordable, no front
// and nothing to pay down, while Dex is open) held for 60 s of play is recorded in the report.
using System;
using System.Collections.Generic;
using Snow.Sim.Customers;
using Snow.Sim.Nav;
using Snow.Sim.Police;
using Snow.Sim.Story;

namespace Snow.Sim.Runner
{
  public enum M1Style { Default, Cautious, Greedy, Fighter }

  public sealed class M1BotReport
  {
    public M1Style Style;
    public int Robbed, RobbedPacks, Recovered, KnockedOut, CopsHit;
    public double DexRepaidSec = -1, PistolSec = -1, SoftLockSec = -1;
    public bool RepaidOnTime;
    public int MercyFronts;
    public string SoftLock;
    /// <summary>Net worth (dirty + clean + product at wholesale) every 5 real minutes, index 0 = minute 0.</summary>
    public readonly List<long> NetWorth = new List<long>();
    public readonly List<long> DirtyAt = new List<long>();
    public ulong Seed;
    public bool ReachedGate;
    public double GateSec = -1, FirstSaleSec = -1;
    public readonly double[] BeatSec = new double[StoryBeats.Count];
    public readonly List<int> BeatOrder = new List<int>();
    public int Caught, Busted, PassedOut, StarEpisodes, StreetSales, Deliveries, Day;
    public long Dirty, Clean;
    public double PlaySec;
    public string Stuck;

    public override string ToString() =>
      $"seed {Seed}: {(ReachedGate ? "GATE" : "no gate")} at {(ReachedGate ? GateSec : PlaySec) / 60:0.0} min, day {Day}, " +
      $"first sale {FirstSaleSec:0}s, sales {StreetSales}, deliveries {Deliveries}, caught {Caught}, busted {Busted}, " +
      $"passed out {PassedOut}, chases {StarEpisodes}, robbed {Robbed}, KO {KnockedOut}, ${Dirty} dirty / ${Clean} clean" +
      $"{(Stuck != null ? ", last goal " + Stuck : "")}{(SoftLock != null ? ", SOFT LOCK " + SoftLock : "")}";
  }

  public sealed class M1Bot
  {
    public const double JogMps = 6, SprintMps = 7.5, ReachM = 2, SightM = 30, SafeDealM = 25;
    const string DexSpot = "dex", Motel = "motel", Lefty = "lefty", SteveZone = "motel_lot";
    static readonly string[] Zones = { "boardwalk", "sunrise_row", "fountain_square", "pier" };

    public readonly M1Run Run;
    public readonly GameState Game;
    readonly SidewalkCopNav _nav;
    readonly Pcg32 _rng;
    readonly EventQueue _events = new EventQueue();
    readonly List<SimEvent> _drain = new List<SimEvent>();
    readonly List<int> _near = new List<int>();
    readonly M1BotReport _rep;
    V3 _pos;
    int _nextCopId = 1000, _zone, _zoneSales;
    double _nextApproachAt;
    bool _sprint, _hiding;
    V3? _fleeTo;
    string _goal;

    public readonly M1Style Style;
    /// <summary>Keep playing after the gate until the cap (money curve at fixed minutes).</summary>
    public bool PastGate;
    /// <summary>Headless street cadence: false = one walk-up every 6 s anywhere (the original bot); true = a
    /// walk-up every 10 s in busy zones, 18 s in plain zones, 25 s in the risky zone, plus 3 s per sale panel
    /// (assumed from GAME_PLAN 8.1 buyer density; not data).</summary>
    public bool RealCadence;
    readonly double _safeDealM, _askOpen, _askNext;
    readonly int _streetMix;
    readonly string[] _zones;
    readonly long _pistolBuffer;
    double _lockSince = -1, _lastFight;

    public M1Bot(GameDefs defs, ulong seed, M1Style style = M1Style.Default)
    {
      Style = style;
      switch (style)
      {
        case M1Style.Cautious: _safeDealM = 40; _askOpen = 1.00; _askNext = 0.92; _streetMix = 2; _pistolBuffer = 300; _zones = new[] { "sunrise_row", "fountain_square", "boardwalk" }; break;
        case M1Style.Greedy: _safeDealM = 15; _askOpen = 1.15; _askNext = 1.00; _streetMix = 4; _pistolBuffer = 50; _zones = new[] { "boardwalk", "depot_flats", "fountain_square", "sunrise_row" }; break;
        case M1Style.Fighter: _safeDealM = 25; _askOpen = 1.05; _askNext = 0.95; _streetMix = 3; _pistolBuffer = 0; _zones = new[] { "boardwalk", "depot_flats", "fountain_square", "sunrise_row" }; break;
        default: _safeDealM = SafeDealM; _askOpen = 1.05; _askNext = 0.95; _streetMix = 3; _pistolBuffer = 150; _zones = Zones; break;
      }
      Game = M1Run.NewGame(seed, defs);
      _nav = new SidewalkCopNav(SidewalkGraph.BuildTown());
      Run = new M1Run(Game, defs, _nav);
      _rng = new Pcg32(seed, 977);
      _rep = new M1BotReport { Seed = seed, Style = style };
      for (int i = 0; i < _rep.BeatSec.Length; i++) _rep.BeatSec[i] = -1;
      _pos = At(Motel);
    }

    /// <summary>Plays until the gate or <paramref name="maxRealSec"/> of play.</summary>
    /// <summary>Optional trace line every TraceEverySec of play (runner --trace).</summary>
    public Action<string> Trace;
    public double TraceEverySec = 30;

    public M1BotReport Play(double maxRealSec = 45 * 60)
    {
      Run.Start(_events);
      Collect();
      int ticks = (int)(maxRealSec * Game.Clock.TickHz);
      int every = Math.Max(1, (int)(TraceEverySec * Game.Clock.TickHz));
      int sampleEvery = (int)(300 * Game.Clock.TickHz);
      for (int i = 0; i < ticks && (PastGate || !Run.StageTwoReached); i++)
      {
        if (i % sampleEvery == 0) Sample();
        Step();
        if (_rep.DexRepaidSec < 0 && Run.Dex.State.FirstFrontRepaid) { _rep.DexRepaidSec = Run.PlaySec; _rep.RepaidOnTime = Run.Dex.State.RepaidOnTime; }
        if (_rep.PistolSec < 0 && Run.Player.Pistol.Owned) _rep.PistolSec = Run.PlaySec;
        if (i % (int)Game.Clock.TickHz == 0) CheckSoftLock();
        if (Trace != null && i % every == 0) Trace(TraceLine());
      }
      PlayerState p = Run.Player;
      _rep.ReachedGate = Run.StageTwoReached;
      _rep.PlaySec = Run.PlaySec;
      _rep.Day = Game.Clock.Day;
      _rep.Dirty = p.Wallet.Dirty; _rep.Clean = p.Wallet.Clean;
      if (PastGate && ticks % sampleEvery == 0) Sample();
      if (!_rep.ReachedGate) _rep.Stuck = _goal;
      _rep.MercyFronts = Run.Dex.State.MercyCount;
      return _rep;
    }

    long NetWorth() => Run.Dex.MercyNetWorth(Run.Wallet.State, Run.Bag.State, Game.World.Stashes) + Run.Wallet.Clean;

    void Sample() { _rep.NetWorth.Add(NetWorth()); _rep.DirtyAt.Add(Run.Wallet.Dirty); }

    /// <summary>No product anywhere, no bag affordable, no mercy front (other than once-a-day), nothing to pay
    /// down, while Dex is open and the player is free. Held for 60 s of play = soft lock.</summary>
    void CheckSoftLock()
    {
      GameClock c = Game.Clock;
      Dex dx = Run.Dex;
      bool locked = false; string why = null;
      if (dx.State.FrontGiven && dx.IsAvailable(c) && Run.PoliceState.StarLevel == 0 && !Run.HoldsProduct)
      {
        long dirty = Run.Wallet.Dirty;
        bool canBuy = false;
        foreach (string pid in new[] { StreetCut, "beach_powder" })
        {
          ProductEconomy pe = Run.Econ.Product(pid);
          if (pe != null && pe.CanBuyBag && dx.ShopOpen && dirty >= pe.BagCost) canBuy = true;
        }
        DexResult m = dx.MercyEligibility(Run.Wallet.State, Run.Bag.State, Game.World.Stashes, c.TotalSeconds);
        bool canPay = dx.State.Owed > 0 && dirty > 0;
        if (!canBuy && m != DexResult.Ok && m != DexResult.LimitToday && !canPay)
        { locked = true; why = $"day {c.Day} {c.MinuteOfDay / 60:00}:{c.MinuteOfDay % 60:00} dirty {dirty} clean {Run.Wallet.Clean} owed {dx.State.Owed} shop {dx.ShopOpen} mercy {m}"; }
      }
      if (!locked) { _lockSince = -1; return; }
      if (_lockSince < 0) _lockSince = Run.PlaySec;
      if (_rep.SoftLock == null && Run.PlaySec - _lockSince >= 60) { _rep.SoftLock = why; _rep.SoftLockSec = _lockSince; }
    }

    string TraceLine()
    {
      GameClock c = Game.Clock;
      PoliceState ps = Run.PoliceState;
      var sb = new System.Text.StringBuilder();
      sb.AppendFormat(System.Globalization.CultureInfo.InvariantCulture, "{0,7:0}s d{1} {2:00}:{3:00} goal={4} stars={5} K={6:0.00} cops={7} near={8:0}  owed={10} packs={11} cans={12} beat={13} orders=",
        Run.PlaySec, c.Day, c.MinuteOfDay / 60, c.MinuteOfDay % 60, _goal, ps.StarLevel, ps.Known, ps.Cops.Count, NearestCop(),
        Run.Wallet.Dirty, Run.Dex.State.Owed, Run.Bag.PackCount, Run.Bag.LooseCans, StoryBeats.Latest(Game.World));
      sb.Append("trust=").Append(Run.Regulars.TrustOf("skater_jo")).Append('/').Append(Run.Regulars.TrustOf("brenda")).Append('/').Append(Run.Regulars.TrustOf("old_walt")).Append(' ');
      foreach (Order o in Run.Orders.Open) sb.Append(o.CustomerId).Append(':').Append(o.ProductId).Append('x').Append(o.Packs).Append(' ');
      return sb.ToString();
    }

    // ---- one tick -------------------------------------------------------------------------------

    void Step()
    {
      _sprint = false;
      bool moving = Decide(out V3 target);
      float speed = 0;
      if (moving)
      {
        float max = (float)((_sprint ? SprintMps : JogMps) * Run.TickDt);
        V3 d = target - _pos;
        float len = d.Length;
        if (len > 1e-3f) { _pos = len <= max ? target : _pos + d * (max / len); speed = (float)(_sprint ? SprintMps : JogMps); }
      }
      UpdateCops();
      var input = new M1Input
      {
        Police = new PolicePlayerInput
        {
          Pos = _pos,
          HasProduct = Run.Bag.CarryingProduct,
          Sprinting = _sprint,
          ProductInHand = Run.Deal != null,
          Still = speed <= 0,
          Crouched = _hiding,
          DoorHideUnseen = _hiding,
        },
        ZoneId = _zones[_zone],
        PistolVisible = Style == M1Style.Fighter && Run.Player.Pistol.Owned,
        PackHeld = _goal == "pack" && Near(Motel),
        PlayerSpeedMps = speed,
        Indoors = false,
        MachineDistM = 100,
        BeachDistM = 100,
      };
      M1TickResult r = Run.Tick(input, _events);
      if (r.SpawnBackup) Run.AddCop(_nextCopId++, r.BackupPos, true);
      for (int k = 0; k < r.PatrolsMissing; k++) Run.AddCop(_nextCopId++, SpawnFar(), false);
      if (r.Caught) { if (r.CaughtResult.Kind == CaughtKind.Busted) _rep.Busted++; else if (r.CaughtResult.Kind == CaughtKind.KnockedOut) _rep.KnockedOut++; else _rep.Caught++; _pos = At(r.CaughtResult.WakeAt ?? Motel); }
      if (r.PassedOut) { _rep.PassedOut++; _pos = At(Motel); }
      Collect();
    }

    void Collect()
    {
      _drain.Clear();
      _events.Drain(_drain);
      foreach (SimEvent e in _drain)
      {
        if (e.Kind == SimEventKind.BeatFired && e.Value >= 0 && e.Value < _rep.BeatSec.Length)
        {
          _rep.BeatSec[e.Value] = Run.PlaySec;
          _rep.BeatOrder.Add(e.Value);
          if (e.Value == (int)Beat.FirstSale) _rep.FirstSaleSec = Run.PlaySec;
          if (e.Value == (int)Beat.StageGate) _rep.GateSec = Run.PlaySec;
        }
        if (e.Kind == SimEventKind.Note && e.Text == "note.robbed") { _rep.Robbed++; _rep.RobbedPacks += e.Value; }
        if (e.Kind == SimEventKind.StarsChanged && e.Value > 0 && Run.PoliceState.StarLevel == e.Value && e.Value == 1) _rep.StarEpisodes++;
      }
    }

    // ---- policy ---------------------------------------------------------------------------------

    /// <summary>Picks this tick's goal and acts when in reach. Returns whether to move toward <paramref name="target"/>.</summary>
    bool Decide(out V3 target)
    {
      target = _pos;
      PoliceState ps = Run.PoliceState;
      if (ps.InStop) { _goal = "comply"; return false; }
      if (ps.StarLevel > 0) return Flee(out target);
      _fleeTo = null; _hiding = false;
      if (Avoid(out target)) return true;
      Opening o = Run.Opening;
      if (!o.Fired(Beat.OpeningTexts)) { _goal = "wake"; return false; }
      if (!o.Fired(Beat.DexFront))
      {
        _goal = "meet dex";
        if (!Near(DexSpot)) return Go(DexSpot, out target);
        if (!o.Fired(Beat.MeetDex)) Run.TalkToDex(_events);
        Run.FinishIntro(1, _events);
        return false;
      }
      if (o.Fired(Beat.FirstBuyer) && !o.Fired(Beat.FirstSale))
      {
        _goal = "steve";
        Run.SellToSteve(SteveZone, _events);
        return false;
      }

      GameClock clock = Game.Clock;
      Wallet w = Run.Wallet;
      DexState dex = Run.Dex.State;
      int minute = clock.MinuteOfDay;

      // Night: bed at 20:00 (the bed saves; orders keep till morning).
      bool greedyAwake = Style == M1Style.Greedy && (minute >= 20 * 60 || minute < 2 * 60) && Run.Bag.CarryingProduct;
      if (Run.Day.CanSleep(clock) && Run.Deal == null && !greedyAwake)
      {
        _goal = "sleep";
        if (!Near(Motel)) return Go(Motel, out target);
        Run.Sleep(_events);
        return false;
      }
      if (dex.Owed > 0 && w.Dirty >= dex.Owed && Run.Dex.IsAvailable(clock))
      {
        _goal = "pay dex";
        if (!Near(DexSpot)) return Go(DexSpot, out target);
        Run.PayDex(dex.Owed, _events, out _);
        return false;
      }
      // Late and empty-handed: pay down what we have so the mercy front opens again (no softlock by the bot).
      if (dex.Owed > 0 && w.Dirty > 0 && !Run.Dex.ShopOpen && !Run.HoldsProduct && Run.Dex.IsAvailable(clock))
      {
        _goal = "pay down";
        if (!Near(DexSpot)) return Go(DexSpot, out target);
        Run.PayDex(Math.Min(w.Dirty, dex.Owed), _events, out _);
        return false;
      }
      if (dex.FirstFrontRepaid && !Run.Player.Pistol.Owned && (o.Fired(Beat.SchedulingSqueeze) || Style == M1Style.Fighter || Style == M1Style.Greedy) && w.Dirty >= Run.CombatRules.PistolPrice + _pistolBuffer)
      {
        _goal = "pistol";
        if (!Near(Lefty)) return Go(Lefty, out target);
        Run.BuyPistol(_events);
        return false;
      }

      // Keep packing while at the bench with cans and room (one trip, many packs).
      if (_goal == "pack" && Near(Motel) && Run.Bag.PackRoom > 0 && Run.Player.PackProduct != null
          && Run.Bag.LooseCansOf(Run.Player.PackProduct) + Run.Motel.LooseCansOf(Run.Player.PackProduct) >= Run.Player.PackMix)
        return false;

      // Orders first, earliest due first.
      Order next = null;
      foreach (Order od in Run.Orders.Open)
        if (!od.Refused && (next == null || od.DueAt < next.DueAt)) next = od;
      if (next != null && Serve(next, out target)) return true;
      if (next != null && _goal != "street" && _goal != "stock") { if (_goal == "deliver wait") return false; }

      // Street: sell spare Street Cut packs, else stock up.
      _streetProduct = SpareProduct();
      if (_streetProduct != null) return Street(out target);
      int reserved = Reserved(StreetCut);
      return Stock(StreetCut, _streetMix, Math.Max(reserved + 2, 3), out target);
    }

    const string StreetCut = "street_cut";
    string _streetProduct = StreetCut;

    int Reserved(string product)
    {
      int n = 0;
      foreach (Order od in Run.Orders.Open) if (od.ProductId == product) n += od.Packs;
      return n;
    }

    /// <summary>A product with packs beyond what open orders need (Street Cut first), or null.</summary>
    string SpareProduct()
    {
      if (CountPacks(StreetCut, 1) > Reserved(StreetCut)) return StreetCut;
      foreach (PackStack st in Run.Bag.State.Packs)
        if (st.Mix > 0 && st.Count > 0 && CountPacks(st.ProductId, 1) > Reserved(st.ProductId)) return st.ProductId;
      return null;
    }

    /// <summary>Works toward one order: packs on hand → the drop; cans → the bench; else a bag from Dex.</summary>
    bool Serve(Order od, out V3 target)
    {
      target = _pos;
      long now = Game.Clock.TotalSeconds;
      if (CountPacks(od.ProductId, od.MinMix) >= od.Packs)
      {
        _goal = "deliver";
        string drop = "drop:" + od.DropId;
        if (!Near(drop)) return Go(drop, out target);
        if (now < od.OpenAt) { _goal = "deliver wait"; return false; }
        DealResult r = Run.Deliver(od.Id, _events);
        if (r.Ok) _rep.Deliveries++;
        return false;
      }
      return Stock(od.ProductId, Math.Max(od.MinMix, Math.Min(_streetMix, 3)), od.Packs, out target);
    }

    /// <summary>Makes <paramref name="packs"/> packs of a product at a mix: pack from cans, or buy a bag.</summary>
    bool Stock(string product, int mix, int packs, out V3 target)
    {
      target = _pos;
      Wallet w = Run.Wallet;
      int cans = Run.Bag.LooseCansOf(product) + Run.Motel.LooseCansOf(product);
      if (cans >= mix && CountPacks(product, mix) < packs && Run.Bag.PackRoom > 0)
      {
        _goal = "pack";
        if (!Near(Motel)) return Go(Motel, out target);
        Run.Player.PackProduct = product;
        while (Run.Player.PackMix < mix && Run.MixUp() > 0 && Run.Player.PackMix < mix) { }
        while (Run.Player.PackMix > mix && Run.MixDown() > 0 && Run.Player.PackMix > mix) { }
        return false;
      }
      ProductEconomy pe = Run.Econ.Product(product);
      if (pe != null && pe.CanBuyBag && Run.Dex.IsSelling(Game.Clock) && w.Dirty >= pe.BagCost && Run.Bag.CanAddCans(pe.CansPerBag))
      {
        _goal = "buy " + product;
        if (!Near(DexSpot)) return Go(DexSpot, out target);
        Run.BuyBag(product, _events);
        return false;
      }
      // Leftover cans of any product: pack them for the street.
      foreach (CanStack cs in Run.Bag.State.LooseCans)
      {
        if (cs.Count < 1 || Run.Bag.PackRoom <= 0) continue;
        int m = Math.Min(_streetMix, cs.Count);
        _goal = "pack";
        if (!Near(Motel)) return Go(Motel, out target);
        Run.Player.PackProduct = cs.ProductId;
        while (Run.Player.PackMix < m && Run.MixUp() > 0 && Run.Player.PackMix < m) { }
        while (Run.Player.PackMix > m && Run.MixDown() > 0 && Run.Player.PackMix > m) { }
        return false;
      }
      if (!Run.HoldsProduct && Run.Dex.IsAvailable(Game.Clock))
      {
        _goal = "mercy";
        if (!Near(DexSpot)) return Go(DexSpot, out target);
        Run.MercyFront(_events);
        return false;
      }
      _goal = "stock";
      return false;
    }

    /// <summary>Street selling in a zone: one walk-up every few seconds when no cop is near.</summary>
    bool Street(out V3 target)
    {
      _goal = "street";
      string zone = _zones[_zone];
      if (!Near("zone:" + zone)) return Go("zone:" + zone, out target);
      target = _pos;
      if (Run.Deal == null)
      {
        if (Run.PlaySec < _nextApproachAt || NearestCop() < _safeDealM) return false;
        _nextApproachAt = Run.PlaySec + ApproachGap(zone);
        PackItem pack = LowestPack(_streetProduct ?? StreetCut);
        if (!pack.IsProduct) return false;
        StreetCustomer c = Run.Approach(zone, _events);
        Run.OpenDeal(c, pack, zone, _pos, _events);
        if (Run.Deal == null) { if (c.Type == StreetType.Robber) ChaseRobber(pack); return false; }
        long ask = (long)(Run.Deal.P0 * _askOpen);
        AfterAsk(Run.Ask(ask, _events));
        return false;
      }
      StreetDealState d = Run.Deal;
      if (d.Phase == StreetDealPhase.Countered) { if (Run.AcceptCounter(_events)) Sold(); }
      else if (d.Phase == StreetDealPhase.Dialing) Run.TalkDown();
      else if (d.Phase == StreetDealPhase.Open) AfterAsk(Run.Ask((long)(d.P0 * _askNext), _events));
      return false;
    }

    double ApproachGap(string zone)
    {
      if (!RealCadence) return 6;
      double gap = zone == "fountain_square" || zone == "boardwalk" ? 10 : zone == "depot_flats" ? 25 : 18;
      return gap + 3;
    }

    /// <summary>Cautious: carrying product with a cop inside 14 m, step straight away from him.</summary>
    bool Avoid(out V3 target)
    {
      target = _pos;
      if (Style != M1Style.Cautious || !Run.Bag.CarryingProduct || Run.Deal != null) return false;
      V3 cop = default; float bd = float.MaxValue;
      foreach (CopRecord c in Run.PoliceState.Cops)
      {
        if (c.Mode == CopMode.Down) continue;
        float d = V3.Distance(c.Pos, _pos);
        if (d < bd) { bd = d; cop = c.Pos; }
      }
      if (bd > 14f) return false;
      V3 away = _pos - cop;
      if (away.Length < 1e-3f) away = new V3(1, 0, 0);
      target = _pos + away * (10f / away.Length);
      _goal = "avoid";
      return true;
    }

    void AfterAsk(StreetDealPhase ph)
    {
      if (ph != StreetDealPhase.Sold) return;
      Sold();
    }

    void Sold()
    {
      _rep.StreetSales++;
      if (++_zoneSales >= 4) { _zoneSales = 0; _zone = (_zone + 1) % _zones.Length; } // spread saturation
    }

    /// <summary>Fighter: run the robber down (sprint 7.5 vs 4.5 m/s, three punches) and take the pack back.
    /// A cop within sight sees a civilian punched (crime). Costs ~8 s before the next approach.</summary>
    void ChaseRobber(PackItem pack)
    {
      if (Style != M1Style.Fighter) return;
      _nextApproachAt = Run.PlaySec + 8;
      if (NearestCop() <= SightM) Run.Police.ReportCrime(Run.PoliceState, CrimeKind.PunchCivilian, new PolicePlayerInput { Pos = _pos, HasProduct = Run.Bag.CarryingProduct }, _events);
      if (Run.Bag.TryAdd(pack)) _rep.Recovered++;
    }

    /// <summary>Fighter under stars: punch a cop within 2 m (fist rate), shoot one within 20 m at 2+ stars with
    /// the pistol (one shot per 0.5 s, half the shots hit).</summary>
    void Fight()
    {
      if (Style != M1Style.Fighter || Run.PlaySec - _lastFight < 0.45) return;
      CopRecord best = null; float bd = float.MaxValue;
      foreach (CopRecord c in Run.PoliceState.Cops)
      {
        if (c.Mode == CopMode.Down) continue;
        float d = V3.Distance(c.Pos, _pos);
        if (d < bd) { bd = d; best = c; }
      }
      if (best == null) return;
      bool gun = Run.Player.Pistol.Owned && Run.PoliceState.StarLevel >= 2 && bd <= 20 && Run.PlaySec - _lastFight >= 0.5;
      if (bd <= 2f || gun)
      {
        _lastFight = Run.PlaySec;
        if (gun && _rng.NextUInt(2) == 0) return; // missed
        Run.HitTarget(best.Id, gun ? Run.CombatRules.PistolDamage : Run.CombatRules.FistDamage, true, _events);
        _rep.CopsHit++;
      }
    }

    // ---- world helpers ----------------------------------------------------------------------------

    int CountPacks(string product, int minMix)
    {
      int n = 0;
      foreach (PackStack s in Run.Bag.State.Packs) if (s.ProductId == product && s.Mix >= minMix) n += s.Count;
      return n;
    }

    PackItem LowestPack(string product)
    {
      PackStack best = default; bool found = false;
      foreach (PackStack s in Run.Bag.State.Packs)
        if (s.ProductId == product && s.Mix > 0 && s.Count > 0 && (!found || s.Mix < best.Mix)) { best = s; found = true; }
      return found ? new PackItem(best.ProductId, best.Mix) : default;
    }

    V3 At(string placeId)
    {
      uint h = 2166136261;
      foreach (char ch in placeId ?? "") h = (h ^ ch) * 16777619;
      return new V3(_nav.Graph.Pos((int)(h % (uint)_nav.Graph.NodeCount)), 0);
    }

    bool Near(string placeId) => V3.Distance(_pos, At(placeId)) <= ReachM;

    bool Go(string placeId, out V3 target) { target = At(placeId); return true; }

    float NearestCop()
    {
      float best = float.MaxValue;
      foreach (CopRecord c in Run.PoliceState.Cops) if (c.Mode != CopMode.Down) best = Math.Min(best, V3.Distance(c.Pos, _pos));
      return best;
    }

    /// <summary>Stars: sprint to one far spot (picked once per leg); on arrival duck into a doorway if no cop is
    /// within 12 m (unseen door-hide, Escape's rules), else pick the next leg.</summary>
    bool Flee(out V3 target)
    {
      _goal = _hiding ? "hide" : "flee";
      Run.CloseDeal(WalkReason.Stars);
      Fight();
      target = _pos;
      if (_hiding) return false;
      if (_fleeTo == null || V3.Distance(_pos, _fleeTo.Value) <= ReachM)
      {
        if (_fleeTo != null && NearestCop() > 12f) { _hiding = true; return false; }
        _fleeTo = FleeTarget();
      }
      target = _fleeTo.Value;
      _sprint = true;
      return true;
    }

    V3 FleeTarget()
    {
      V3 cop = _pos; float bd = float.MaxValue;
      foreach (CopRecord c in Run.PoliceState.Cops)
      {
        if (c.Mode == CopMode.Down) continue;
        float d = V3.Distance(c.Pos, _pos);
        if (d < bd) { bd = d; cop = c.Pos; }
      }
      V3 best = _pos; float far = -1;
      foreach (string z in Zones)
      {
        V3 q = At("zone:" + z);
        float d = V3.Distance(q, cop) - 0.5f * V3.Distance(q, _pos);
        if (d > far) { far = d; best = q; }
      }
      foreach (string s in new[] { Motel, DexSpot, Lefty })
      {
        V3 q = At(s);
        float d = V3.Distance(q, cop) - 0.5f * V3.Distance(q, _pos);
        if (d > far) { far = d; best = q; }
      }
      return best;
    }

    V3 SpawnFar()
    {
      for (int tries = 0; tries < 40; tries++)
      {
        V2 q = _nav.Graph.Pos((int)_rng.NextUInt((uint)_nav.Graph.NodeCount));
        if ((q - _pos.XZ).Length >= 60) return new V3(q, 0);
      }
      return new V3(_nav.Graph.Pos(0), 0);
    }

    /// <summary>Moves cops along their intents (headless agents) and sets their line to the player.</summary>
    void UpdateCops()
    {
      float dt = (float)Run.TickDt;
      foreach (CopIntent it in Run.Intents)
      {
        CopRecord c = Run.PoliceState.Cop(it.CopId);
        if (c == null || it.Despawn) continue;
        if (it.Move)
        {
          V3 d = it.MoveTo - c.Pos;
          float len = d.Length, step = Math.Min(len - it.StopAt, it.Speed * dt);
          if (step > 0 && len > 1e-3f) { c.Pos = c.Pos + d * (step / len); c.Facing = d.XZ; }
        }
        if (it.Face) { V3 f = it.FaceAt - c.Pos; if (f.Length > 1e-3f) c.Facing = f.XZ; }
      }
      foreach (CopRecord c in Run.PoliceState.Cops)
      {
        bool clear = !_hiding && c.Mode != CopMode.Down && V3.Distance(c.Pos, _pos) <= SightM;
        c.ClearLine = clear;
        c.WallsToPlayer = clear ? 0 : 1;
      }
    }
  }
}
