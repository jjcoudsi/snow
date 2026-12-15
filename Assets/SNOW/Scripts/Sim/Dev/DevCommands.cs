// Snow.Sim dev (M1-23): text dev commands ("cash 500 dirty", "skipto 12", "stars 2") over a GameState,
// through the public Sim APIs (Dex, Regulars, Wallet, Inventory, WantedSystem, Known, DayFlow, StoryBeats).
// Dev builds only: the Runtime panel that calls this (Game/Debug/DevPanel) is compiled out of release
// builds. Deterministic: no RNG draws, no wall clock; the same commands on the same state give the same
// state. Messages are developer diagnostics, not player text (never shown in a release build).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Snow.Sim.Combat;
using Snow.Sim.Customers;
using Snow.Sim.Nav;
using Snow.Sim.Police;
using Snow.Sim.Story;

namespace Snow.Sim.Dev
{
  /// <summary>What the Runtime must do after a command (the Sim has no positions or bodies).</summary>
  public enum DevRequest
  {
    None,
    /// <summary>Move the player to <see cref="DevResult.Spot"/> (a world spot, drop or building id).</summary>
    Teleport,
    /// <summary>Spawn <see cref="DevResult.Customer"/> near the player (also queued, see DevCommands.TakeSpawn).</summary>
    SpawnStreet,
    /// <summary>The pistol was given: refill its magazine.</summary>
    GivePistol,
    /// <summary>Open the help list.</summary>
    Help,
  }

  public readonly struct DevResult
  {
    public readonly bool Ok;
    public readonly string Message;
    public readonly DevRequest Request;
    public readonly string Spot;
    public readonly StreetCustomer Customer;

    public DevResult(bool ok, string message, DevRequest request = DevRequest.None, string spot = null, StreetCustomer customer = default)
    {
      Ok = ok; Message = message; Request = request; Spot = spot; Customer = customer;
    }

    public override string ToString() => (Ok ? "ok: " : "error: ") + Message;
  }

  /// <summary>The rules a command needs. Null members fall back to code defaults (legacy runtime).</summary>
  public sealed class DevContext
  {
    public GameState State;
    public EventQueue Events;
    public int Player;
    public EconomyRules Econ;
    public DexRules Dex;
    public RegularsRules Regulars;
    public StageGateRules Gate;
    /// <summary>Raid rules are not saved state: "raids on" flips this instance (null = command unavailable).</summary>
    public RaidRules Raids;
    public PerceptionTuning Perception;
    public StreetTuning Street;
    public DayRules Day;
    public CombatRules Combat;

    /// <summary>M1 rules from the loaded defs.</summary>
    public static DevContext FromDefs(GameState state, GameDefs defs, EventQueue events = null) => new DevContext
    {
      State = state, Events = events,
      Econ = EconomyRules.FromDefs(defs), Dex = DexRules.FromDefs(defs), Regulars = RegularsRules.FromDefs(defs),
      Gate = StageGateRules.FromDefs(defs), Raids = new RaidRules(), Perception = PerceptionTuning.FromDefs(defs),
      Street = StreetTuning.FromDefs(defs), Day = DayRules.FromDefs(defs), Combat = CombatRules.FromDefs(defs),
    };

    internal void FillDefaults()
    {
      if (Econ == null) Econ = EconomyRules.FromDefs(null);
      if (Dex == null) Dex = new DexRules();
      if (Regulars == null) Regulars = RegularsRules.Default();
      if (Gate == null) Gate = new StageGateRules();
      if (Perception == null) Perception = new PerceptionTuning();
      if (Street == null) Street = new StreetTuning();
      if (Day == null) Day = new DayRules();
      if (Combat == null) Combat = new CombatRules();
    }
  }

  /// <summary>Parses and runs one dev command line. One instance per game session; holds no game state
  /// except the spawn queue the Runtime drains.</summary>
  public sealed class DevCommands
  {
    /// <summary>World flag for "owns the pistol" (beat 16; M1-04's Lefty shop sets the same flag).</summary>
    public const string PistolFlag = "item.pistol";

    /// <summary>Teleport targets the panel offers as buttons (world spot, drop and building ids).</summary>
    public static readonly IReadOnlyList<string> KeySpots = new[]
    {
      "motel", "dex", "diner", "arcade", "park", "beach", "laundro", "police", "pike", "garage", "depot", "shops",
      "palmstrip", "gas", "driftwood", "oldside", "gullpark", "gullpoint", "quay", "yards",
    };

    /// <summary>The wave 6 district spots (BIGGER_TOWN.md), resolved here from TownLayout rather than from a Runtime
    /// spot or building, so a plain C# test can check them. Each is on a sidewalk walk line in front of its lot (clear
    /// of buildings, cars and furniture by construction) or on the beach walk line over Gull Point's quay.</summary>
    public static readonly IReadOnlyList<string> DistrictSpots = new[] { "palmstrip", "gas", "driftwood", "oldside", "gullpark", "gullpoint", "quay", "yards" };

    /// <summary>World x/z of a district spot (see <see cref="DistrictSpots"/>); false for any other id.</summary>
    public static bool TryDistrictSpot(string id, out float x, out float z)
    {
      switch (id)
      {
        case "palmstrip": return FrontWalk(0, 3, 1, out x, out z);   // Taco Loco on road z 40 (route R8 start)
        case "gas": return FrontWalk(0, 1, 1, out x, out z);         // Gas-N-Go forecourt
        case "driftwood": return FrontWalk(0, 0, 1, out x, out z);   // Driftwood Inn
        case "oldside": return FrontWalk(1, 1, 1, out x, out z);     // houses on road z -40, the Old Side's main street
        case "gullpark": return FrontWalk(TownLayout.GullParkI, TownLayout.GullParkJ, 1, out x, out z);
        case "gullpoint": return FrontWalk(6, 3, 1, out x, out z);   // Gull Point Cold Storage
        case "yards": return FrontWalk(5, 4, -1, out x, out z);      // container yard (5,4): the R6 maze
        case "quay":                                                // beach walk line over the quay, between two container stacks
          x = (TownLayout.RoadX(TownLayout.RoadXCount - 2) + TownLayout.RoadX(TownLayout.RoadXCount - 1)) / 2f;
          z = TownLayout.BeachLineZ;
          return true;
      }
      x = z = 0f;
      return false;
    }

    /// <summary>The walk line in front of full-grid block (i, j), at the block's centre x; face +1 = its south street.</summary>
    static bool FrontWalk(int i, int j, int face, out float x, out float z)
    {
      x = (TownLayout.RoadX(i) + TownLayout.RoadX(i + 1)) / 2f;
      z = face > 0 ? TownLayout.RoadZ(j + 1) - TownLayout.WalkOffset : TownLayout.RoadZ(j) + TownLayout.WalkOffset;
      return true;
    }

    public static readonly IReadOnlyList<string> Help = new[]
    {
      "stars N                 wanted stars 0..cap",                         // loc-ok: dev help
      "cash N [dirty|clean]    add cash (negative removes; default dirty)",  // loc-ok: dev help
      "skipto N|name           fire M1 beats 0..N with their state",         // loc-ok: dev help
      "spawn buyer|haggler|robber|caller",                                    // loc-ok: dev help
      "raids on|off|toggle",                                                  // loc-ok: dev help
      "time HH:MM [day N]      jump forward to that time",                   // loc-ok: dev help
      "give <product> [N] [mix M] | give pistol",                            // loc-ok: dev help
      "known 0..1              set Known",                                    // loc-ok: dev help
      "tp <spot>               teleport (motel, dex, diner, park, ...)",     // loc-ok: dev help
    };

    readonly DevContext _c;
    readonly Queue<StreetCustomer> _spawns = new Queue<StreetCustomer>();

    public DevCommands(DevContext context)
    {
      _c = context ?? throw new ArgumentNullException(nameof(context));
      if (_c.State == null) throw new ArgumentException("DevContext.State is null", nameof(context));
      _c.FillDefaults();
    }

    public DevContext Context => _c;
    GameState S => _c.State;
    PlayerState P => S.Player(_c.Player);

    /// <summary>Next queued street spawn for the Runtime's street controller; false when none.</summary>
    public bool TakeSpawn(out StreetCustomer customer)
    {
      if (_spawns.Count == 0) { customer = default; return false; }
      customer = _spawns.Dequeue();
      return true;
    }

    public int PendingSpawns => _spawns.Count;

    /// <summary>Runs every line in order; returns the results.</summary>
    public List<DevResult> RunAll(IEnumerable<string> lines)
    {
      var list = new List<DevResult>();
      foreach (var l in lines) list.Add(Execute(l));
      return list;
    }

    /// <summary>Runs one command line. Never throws for bad input.</summary>
    public DevResult Execute(string line)
    {
      string[] t = Tokens(line);
      if (t.Length == 0) return Fail("empty command");
      if (P == null) return Fail("no player " + _c.Player);
      switch (t[0])
      {
        case "help": case "?": return new DevResult(true, string.Join("\n", Help), DevRequest.Help);
        case "stars": return Stars(t);
        case "cash": case "money": return Cash(t);
        case "skipto": case "beat": return SkipTo(t);
        case "spawn": return Spawn(t);
        case "raids": return RaidsCmd(t);
        case "time": return Time(t);
        case "give": return Give(t);
        case "known": return KnownCmd(t);
        case "tp": case "teleport": return Teleport(t);
        default: return Fail("unknown command '" + t[0] + "' (try help)");
      }
    }

    // ---- commands ---------------------------------------------------------------------------------

    DevResult Stars(string[] t)
    {
      if (t.Length < 2 || !Int(t[1], out int n)) return Fail("usage: stars N");
      int cap = Math.Max(0, _c.Perception.StarsCap);
      n = Math.Max(0, Math.Min(cap, n));
      PoliceState ps = S.Police;
      if (n == 0)
      {
        int peak = ps.PeakStars;
        bool was = ps.StarLevel > 0 || ps.Wanted;
        new WantedSystem(_c.Perception, _c.Player).Clear(ps, _c.Events);
        if (was) new Known(_c.Perception, _c.Player).OnStarsCleared(ps, peak);
        ps.PeakStars = 0;
      }
      else
      {
        ps.StarLevel = n;
        ps.Wanted = true;
        ps.LostT = 0f;
        ps.StopCopId = -1; ps.StopT = 0f;
        if (n > ps.PeakStars) ps.PeakStars = n;
        _c.Events?.Push(SimEvent.StarsChanged(_c.Player, n));
      }
      P.Stars = n;
      return Done("stars " + n);
    }

    DevResult Cash(string[] t)
    {
      long amount = 0; bool haveAmount = false, clean = false;
      for (int i = 1; i < t.Length; i++)
      {
        if (t[i] == "dirty") clean = false;
        else if (t[i] == "clean") clean = true;
        else if (!haveAmount && Long(t[i], out amount)) haveAmount = true;
        else return Fail("usage: cash N [dirty|clean]");
      }
      if (!haveAmount) return Fail("usage: cash N [dirty|clean]");
      WalletState w = P.Wallet;
      if (clean) w.Clean = AddClamped(w.Clean, amount); else w.Dirty = AddClamped(w.Dirty, amount);
      return Done((clean ? "clean " : "dirty ") + (clean ? w.Clean : w.Dirty).ToString(CultureInfo.InvariantCulture));
    }

    DevResult SkipTo(string[] t)
    {
      if (t.Length < 2 || !ParseBeat(t[1], out Beat target)) return Fail("usage: skipto 0-17 or a beat name");
      var log = new StringBuilder();
      for (int i = 0; i <= (int)target; i++)
      {
        var b = (Beat)i;
        if (StoryBeats.HasFired(S.World, b)) continue;
        string err = Prepare(b, log);
        if (err != null) return Fail("beat " + i + " (" + b + "): " + err);
        StoryBeats.Fire(S.World, b, _c.Events, _c.Player);
      }
      return Done("at beat " + (int)target + " (" + target + ")" + (log.Length > 0 ? "; " + log : ""));
    }

    DevResult Spawn(string[] t)
    {
      if (t.Length < 2) return Fail("usage: spawn buyer|haggler|robber|caller");
      StreetTypeDef def = null;
      foreach (var d in _c.Street.Types) if (d != null && d.Id == t[1]) def = d;
      if (def == null && Enum.TryParse(t[1], true, out StreetType st) && Enum.IsDefined(typeof(StreetType), st)) def = _c.Street.Def(st);
      if (def == null) return Fail("unknown street type '" + t[1] + "'");
      string[] tells = def.Tells ?? Array.Empty<string>();
      var c = new StreetCustomer
      {
        Type = def.Type,
        Tell1 = tells.Length > 0 ? tells[0] : null,
        Tell2 = tells.Length > 1 && _c.Street.TellsPerBuyer > 1 ? tells[1] : null,
      };
      _spawns.Enqueue(c);
      return new DevResult(true, "spawn " + def.Id, DevRequest.SpawnStreet, customer: c);
    }

    DevResult RaidsCmd(string[] t)
    {
      if (_c.Raids == null) return Fail("no raid rules bound");
      string mode = t.Length > 1 ? t[1] : "toggle";
      if (mode == "on") _c.Raids.RaidsEnabled = true;
      else if (mode == "off") _c.Raids.RaidsEnabled = false;
      else if (mode == "toggle") _c.Raids.RaidsEnabled = !_c.Raids.RaidsEnabled;
      else return Fail("usage: raids on|off|toggle");
      return Done("raids " + (_c.Raids.RaidsEnabled ? "on" : "off"));
    }

    DevResult Time(string[] t)
    {
      if (t.Length < 2 || !GameClock.TryParseHhMm(t[1], out int minute)) return Fail("usage: time HH:MM [day N]");
      GameClock clock = S.Clock;
      long target;
      if (t.Length >= 4 && t[2] == "day" && Int(t[3], out int day) && day >= 1)
      {
        target = GameClock.AbsoluteSeconds(day, minute);
        if (target < clock.TotalSeconds) return Fail("the clock only runs forward (now " + clock + ")");
      }
      else if (t.Length == 2) target = NextAt(clock, minute);
      else return Fail("usage: time HH:MM [day N]");
      SkipClockTo(target);
      return Done("now " + clock);
    }

    DevResult Give(string[] t)
    {
      if (t.Length < 2) return Fail("usage: give <product> [N] [mix M] | give pistol");
      if (t[1] == "pistol" || t[1] == "gun")
      {
        string err = ArmPistol();
        if (err != null) return Fail(err);
        return new DevResult(true, "pistol given", DevRequest.GivePistol); // loc-ok: dev diagnostic
      }
      string product = t[1];
      int count = 1, mix = _c.Econ.MixDefault;
      for (int i = 2; i < t.Length; i++)
      {
        if (t[i] == "mix" && i + 1 < t.Length && Int(t[i + 1], out int m)) { mix = m; i++; }
        else if (Int(t[i], out int n) && n > 0) count = n;
        else return Fail("usage: give <product> [N] [mix M]");
      }
      if (_c.Econ.Products.Count > 0 && _c.Econ.Product(product) == null) return Fail("unknown product '" + product + "'");
      var item = new PackItem(product, mix);
      if (!_c.Econ.IsValidPack(item)) return Fail("invalid pack " + item);
      var bag = new Inventory(P.Inventory);
      int added = 0;
      while (added < count && bag.TryAdd(item)) added++;
      if (added == 0) return Fail("bag full (" + bag.PackCount + "/" + bag.Capacity + ")");
      return Done("gave " + added + " x " + item + (added < count ? " (bag full)" : "")); // loc-ok: dev diagnostic
    }

    DevResult KnownCmd(string[] t)
    {
      if (t.Length < 2 || !double.TryParse(t[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double k) || double.IsNaN(k))
        return Fail("usage: known 0..1");
      float v = (float)Math.Max(0.0, Math.Min(1.0, k));
      S.Police.Known = v;
      P.Known = v;
      return Done("known " + v.ToString("0.00", CultureInfo.InvariantCulture));
    }

    DevResult Teleport(string[] t)
    {
      if (t.Length < 2 || !IsId(t[1])) return Fail("usage: tp <spot> (" + string.Join(", ", KeySpots) + ")");
      return new DevResult(true, "tp " + t[1], DevRequest.Teleport, spot: t[1]);
    }

    // ---- beats ------------------------------------------------------------------------------------

    /// <summary>Puts the state where beat <paramref name="b"/> fires in play. Null on success, else why not.</summary>
    string Prepare(Beat b, StringBuilder log)
    {
      switch (b)
      {
        case Beat.DexFront: return EnsureFront(log);
        case Beat.FirstSale:
          S.Street.AddSale(_c.Dex.FrontProduct);
          if (S.Street.Approaches < 1) S.Street.Approaches = 1;
          return null;
        case Beat.StreetHustle:
          if (S.Street.Approaches < 2) S.Street.Approaches = 2; // the 2nd approach is the forced haggler
          return null;
        case Beat.SleepHint:
        {
          GameClock c = S.Clock;
          int at = 20 * 60;
          if (c.MinuteOfDay >= _c.Day.ResetMinute && c.MinuteOfDay < at) SkipClockTo(NextAt(c, at));
          return null;
        }
        case Beat.FirstRegular:
        {
          string jo = FirstRegularId();
          if (jo == null) return "no regulars in the rules"; // loc-ok: dev diagnostic
          NewRegulars().Unlock(jo, S.Clock.TotalSeconds);
          return null;
        }
        case Beat.FirstChase:
          new Known(_c.Perception, _c.Player).OnStarsCleared(S.Police, 1);
          return null;
        case Beat.PayDex: return EnsureRepaid(log);
        case Beat.SecondProduct:
        {
          string p = _c.Dex.Unlocks.Count > 0 ? _c.Dex.Unlocks[0] : "beach_powder";
          var item = new PackItem(p, _c.Dex.FrontMix);
          if (_c.Econ.IsValidPack(item)) new Inventory(P.Inventory).TryAdd(item);
          return null;
        }
        case Beat.Pistol: return ArmPistol();
        case Beat.StageGate: return EnsureGate(log);
        default: return null; // 0, 1, 2, 4, 7, 8, 14, 15: no state of their own
      }
    }

    /// <summary>Owns the Sim pistol through PlayerCombat.BuyPistol (the dev tops up the price first, so it
    /// costs nothing) and sets the item flag; an owned pistol gets a full magazine. Null on success.</summary>
    string ArmPistol()
    {
      PistolState gun = P.Pistol ?? (P.Pistol = new PistolState());
      var combat = new PlayerCombat(_c.Combat, gun);
      if (!gun.Owned)
      {
        WalletState w = P.Wallet;
        long price = Math.Max(0, _c.Combat.PistolPrice);
        w.Dirty = AddClamped(w.Dirty, price);
        CombatBuy r = combat.BuyPistol(new Wallet(w, _c.Econ), unlocked: true);
        if (r != CombatBuy.Ok) { w.Dirty = Math.Max(0, w.Dirty - price); return "pistol: " + r; }
      }
      gun.Mag = Math.Max(gun.Mag, _c.Combat.StartLoaded);
      S.World.SetFlag(PistolFlag);
      return null;
    }

    Story.Dex NewDex() => new Story.Dex(S.Dex, _c.Dex, _c.Econ, _c.Player);

    Regulars NewRegulars() => new Regulars(S.Customers.Regulars, _c.Regulars, new Pcg32(S.Seed, 0x0DE7));

    string FirstRegularId()
    {
      foreach (var d in _c.Regulars.Regulars) if (d.UnlockRule == "street_conversion") return d.Id;
      return _c.Regulars.Regulars.Count > 0 ? _c.Regulars.Regulars[0].Id : null;
    }

    /// <summary>Within Dex's hours; jumps to his next opening otherwise.</summary>
    void EnsureDexHours(Story.Dex dex, StringBuilder log)
    {
      if (dex.IsAvailable(S.Clock)) return;
      SkipClockTo(NextAt(S.Clock, _c.Dex.OpenMinute));
      Note(log, "clock to " + S.Clock); // loc-ok: dev diagnostic
    }

    string EnsureFront(StringBuilder log)
    {
      var dex = NewDex();
      if (S.Dex.FrontGiven) return null;
      EnsureDexHours(dex, log);
      DexResult r = dex.GiveFront(new Inventory(P.Inventory), S.Clock, _c.Events);
      return r == DexResult.Ok || r == DexResult.AlreadyGiven ? null : "Dex front: " + r; // loc-ok: dev diagnostic
    }

    string EnsureRepaid(StringBuilder log)
    {
      string err = EnsureFront(log);
      if (err != null) return err;
      var dex = NewDex();
      if (!S.Dex.FirstFrontRepaid && S.Dex.Owed > 0)
      {
        if (!dex.TakesPayment(S.Clock)) // M1-24: Dex takes payback from Day 2 13:00 (dex.front.paybackFrom*)
        {
          SkipClockTo(GameClock.AbsoluteSeconds(_c.Dex.PaybackFromDay, _c.Dex.PaybackFromMinute));
          Note(log, "clock to " + S.Clock); // loc-ok: dev diagnostic
        }
        EnsureDexHours(dex, log);
        WalletState w = P.Wallet;
        if (w.Dirty < S.Dex.Owed) { Note(log, "+" + (S.Dex.Owed - w.Dirty) + " dirty to pay Dex"); w.Dirty = S.Dex.Owed; } // loc-ok: dev diagnostic
        DexPayResult pay = dex.Pay(new Wallet(w, _c.Econ), S.Dex.Owed, S.Clock, S.World, _c.Events);
        if (!pay.Ok) return "Dex pay: " + pay.Result; // loc-ok: dev diagnostic
      }
      if (!S.Dex.FirstFrontRepaid) return "Dex tab not square"; // loc-ok: dev diagnostic
      NewRegulars().UnlockByRule(_c.Dex.RepaidFlag, S.Clock.TotalSeconds);
      return null;
    }

    string EnsureGate(StringBuilder log)
    {
      string err = EnsureRepaid(log);
      if (err != null) return err;
      if (S.Clock.Day < _c.Gate.MinDay)
      {
        SkipClockTo(GameClock.AbsoluteSeconds(_c.Gate.MinDay, 8 * 60));
        Note(log, "clock to " + S.Clock); // loc-ok: dev diagnostic
      }
      var regs = NewRegulars();
      string jo = FirstRegularId();
      if (jo != null)
      {
        regs.Unlock(jo, S.Clock.TotalSeconds);
        RegularState rs = regs.Get(jo);
        int need = Math.Max(_c.Gate.NeedsRegularTrust, _c.Regulars.StageGateTrust);
        if (rs != null && rs.Trust < need) rs.Trust = Math.Min(100, need);
      }
      if (!StoryBeats.Stage2GateOpen(_c.Gate, S.Dex, regs.StageGateTrustMet(), S.Clock.Day)) return "stage-2 gate still closed"; // loc-ok: dev diagnostic
      return null;
    }

    // ---- clock ------------------------------------------------------------------------------------

    /// <summary>Next absolute time the clock reads <paramref name="minute"/> (today if still ahead).</summary>
    static long NextAt(GameClock c, int minute)
    {
      long today = GameClock.AbsoluteSeconds(c.Day, minute);
      return today > c.TotalSeconds ? today : GameClock.AbsoluteSeconds(c.Day + 1, minute);
    }

    /// <summary>Forward skip through DayFlow, then the day-change bookkeeping a skip owes: wallet limits
    /// day (06:00 rollover) and Dex's clock catch-up. Regulars' skipped-evening catch-up is not run.</summary>
    void SkipClockTo(long target)
    {
      GameClock clock = S.Clock;
      new DayFlow(_c.Day).SkipTo(clock, target, SkipCause.Other, null, _c.Events);
      int limitsDay = new DayFlow(_c.Day).LimitsDayAt(clock.TotalSeconds);
      new Wallet(P.Wallet, _c.Econ).NewDay(limitsDay);
      NewDex().Tick(clock, _c.Events);
    }

    // ---- parsing ----------------------------------------------------------------------------------

    static string[] Tokens(string line)
    {
      if (string.IsNullOrWhiteSpace(line)) return Array.Empty<string>();
      return line.Trim().ToLowerInvariant().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
    }

    /// <summary>"12", "beat12", "PayDex", "paydex" or "stagegate" → the beat.</summary>
    public static bool ParseBeat(string s, out Beat beat)
    {
      beat = Beat.Wake;
      if (string.IsNullOrEmpty(s)) return false;
      string n = s.StartsWith("beat", StringComparison.OrdinalIgnoreCase) && s.Length > 4 && char.IsDigit(s[4]) ? s.Substring(4) : s;
      if (Int(n, out int i))
      {
        if (i < 0 || i >= StoryBeats.Count) return false;
        beat = (Beat)i;
        return true;
      }
      foreach (Beat b in Enum.GetValues(typeof(Beat)))
        if (string.Equals(b.ToString(), s, StringComparison.OrdinalIgnoreCase)) { beat = b; return StoryBeats.IsValid(b); }
      return false;
    }

    static bool Int(string s, out int v) => int.TryParse(s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out v);

    static bool Long(string s, out long v)
    {
      if (s != null && s.StartsWith("$", StringComparison.Ordinal)) s = s.Substring(1);
      if (s != null && s.StartsWith("-$", StringComparison.Ordinal)) s = "-" + s.Substring(2);
      return long.TryParse(s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out v);
    }

    static bool IsId(string s)
    {
      if (string.IsNullOrEmpty(s) || s.Length > 32) return false;
      foreach (char ch in s) if (!(ch >= 'a' && ch <= 'z' || ch >= '0' && ch <= '9' || ch == '_')) return false;
      return true;
    }

    static long AddClamped(long a, long b)
    {
      if (b > 0 && a > long.MaxValue - b) return long.MaxValue;
      long r = a + b;
      return r < 0 ? 0 : r;
    }

    static void Note(StringBuilder log, string s) { if (log.Length > 0) log.Append("; "); log.Append(s); }

    static DevResult Done(string message) => new DevResult(true, message);
    static DevResult Fail(string message) => new DevResult(false, message);
  }
}
