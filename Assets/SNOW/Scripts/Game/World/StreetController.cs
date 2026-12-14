// PROTOTYPE - NOT FOR PRODUCTION
// M1 street (GAME_PLAN 8.1): a small pool of pedestrians strolling the sidewalk graph around the player,
// the "make a deal" target, and the sale panel. The Sim decides everything that matters: M1Run.Approach
// rolls who the customer really is (buyer, haggler, robber, caller), M1Run.OpenDeal opens the deal (a
// robber grabs at once), the views' SaleModel (UiRouter) drives the panel, and once ReadyToSettle this
// class books it through M1Run.SettleSale. Walking is cosmetic
// (FX RNG). Legacy mode never builds pedestrians.
using System.Collections.Generic;
using UnityEngine;

namespace Snow.Game
{
  using Snow.Sim;
  using Snow.Sim.Customers;
  using Snow.Sim.Nav;
  using Snow.Sim.Story;
  using Snow.Sim.UI;
  using Snow.Sim.Combat;
  using Snow.Sim.Police;

  public sealed class StreetController
  {
    enum PedMode { Walk, Flee, Robber, Down }

    sealed class Ped
    {
      public Person Model; public Spot Spot; public Vector3 Pos, Goal; public int Node, From; public float Pause;
      public int Id; public PedMode Mode; public float T;           // H18: hit registry id, flee/robber/down
      public float HoldUp;                                           // rigged only: seconds of hands-up left (aimed at)
      public readonly List<PackItem> Stolen = new List<PackItem>(2);
    }

    const float FleeSpeed = 3.6f, FleeSec = 6f, DownSec = 8f, EscapeM = 45f, BodyHalf = 0.45f, BodyH = 1.9f;

    const int Pool = 8;
    const float WalkSpeed = 1.3f, ReachM = 4f;
    static readonly PersonLook[] LOOKS = {
      new PersonLook { name = "ped", shirt = "#7fc8a9", hat = "cap" }, new PersonLook { name = "ped", shirt = "#f4a261" },
      new PersonLook { name = "ped", shirt = "#9d8df1", hat = "beanie" }, new PersonLook { name = "ped", shirt = "#e9c46a", hat = "shades" },
    };

    GameContext _x;
    readonly List<Ped> _peds = new List<Ped>(Pool);
    readonly List<int> _near = new List<int>(32);
    readonly List<string> _products = new List<string>(4);
    /// <summary>Pedestrians as interaction spots (kind "ped"), for InteractionSystem.</summary>
    public readonly List<Spot> Spots = new List<Spot>(Pool);
    Ped _dealWith;

    public void Init(GameContext ctx) { _x = ctx; }

    SimHost Sim => _x.Sim;
    static SaleModel Sale => HudOwner.Current != null ? HudOwner.Current.Router.Sale : null;

    /// <summary>New run: clears the pool (and builds it in M1).</summary>
    public void ResetRun()
    {
      foreach (var p in _peds) { if (p.Model != null) Object.Destroy(p.Model.gameObject); Sim.Hits.Remove(p.Id); }
      DropSteve();
      _peds.Clear(); Spots.Clear(); _dealWith = null;
      foreach (var l in Loot) if (l.cans != null) Object.Destroy(l.cans.gameObject);
      Loot.Clear(); _loot.Clear();
      if (Sale != null) Sale.Close();
      for (int i = 0; i < Pool; i++)
      {
        var p = new Ped { Model = Person.Make(_x.Dynamic, LOOKS[i % LOOKS.Length]), Id = Sim.State.World.AllocateId() };
        Sim.Hits.Add(p.Id, TargetKind.Pedestrian);
        p.Spot = new Spot { id = "ped" + i, kind = "ped", name = "", y = 1.6f, model = p.Model };
        Place(p, true);
        _peds.Add(p); Spots.Add(p.Spot);
      }
    }

    /// <summary>The M1 district at p (GAME_PLAN 3: saturation zones, tuning.json). Blocks are i (x) 0..3, j (z)
    /// 0..2, +z toward the sea: Depot Flats is the east column, the Boardwalk the south row plus beach and pier,
    /// Sunrise Row the north-west (motel block and its neighbour), Fountain Square the rest (park, station).</summary>
    public static string ZoneAt(Vector3 p)
    {
      if (p.x > Town.RX[3]) return "depot_flats";       // loc-ok: zone id
      if (p.z > Town.RZ[2]) return "boardwalk";         // loc-ok: zone id
      if (p.z < Town.RZ[1] && p.x < Town.RX[2]) return "sunrise_row";  // loc-ok: zone id
      return "fountain_square";                         // loc-ok: zone id
    }

    /// <summary>A ped somewhere near the player on the graph, out of view when respawning.</summary>
    void Place(Ped p, bool any)
    {
      int node; Vector3 at = NearNode(any, out node);
      p.Node = node; p.From = -1; p.Pos = at; p.Goal = p.Pos; p.Pause = _x.Rng() * 2f;
      p.Model.SetDead(false);  // rigged bodies stand back up (no-op for procedural people)
      Register(p, TargetKind.Pedestrian);  // a fresh body: full hp, walking
      p.Mode = PedMode.Walk; p.T = 0; p.Stolen.Clear(); p.HoldUp = 0;
      if (p.Model != null) p.Model.transform.rotation = Quaternion.identity;
    }

    /// <summary>A graph node within 45 m of the player, out of the camera's view unless <paramref name="any"/>.</summary>
    Vector3 NearNode(bool any, out int node)
    {
      var g = Sim.Graph; var me = GameContext.ToSim(_x.Motor.Pos);
      g.NodesWithin(new V2(me.X, me.Z), 45f, _near);
      node = 0;
      for (int tries = 0; tries < 8; tries++)
      {
        node = _near.Count > 0 ? _near[(int)(_x.Rng() * _near.Count) % _near.Count] : (int)(_x.Rng() * g.NodeCount) % Mathf.Max(1, g.NodeCount);
        if (any || !_x.Cops.View.InView(g.Pos(node))) break;
      }
      V2 v = g.Pos(node);
      return new Vector3(v.X, 0, v.Z);
    }

    void Register(Ped p, TargetKind kind) { Sim.Hits.Remove(p.Id); Sim.Hits.Add(p.Id, kind); }

    // ---- per frame ------------------------------------------------------------------------------

    public void Tick(float dt)
    {
      var g = Sim.Graph; Vector3 me = _x.Motor.Pos;
      for (int i = 0; i < _peds.Count; i++)
      {
        var p = _peds[i]; float sp = 0;
        bool dealing = p == _dealWith;
        // rigged poses (no-ops for procedural people): talk while haggling, hands up while held at gunpoint
        if (p.Mode != PedMode.Walk) { p.HoldUp = 0; p.Model.SetHandsUp(false); p.Model.SetTalking(false); TickHit(p, dt, me); p.Spot.pos = p.Pos; continue; }
        bool held = !dealing && p.Model.Rigged && HeldUp(p, dt);
        p.Model.SetTalking(dealing); p.Model.SetHandsUp(held);
        if (!dealing && !held)
        {
          if ((p.Pos - me).sqrMagnitude > 55f * 55f) Place(p, false);
          if (p.Pause > 0) p.Pause -= dt;
          else
          {
            Vector3 d = p.Goal - p.Pos; d.y = 0; float dist = d.magnitude;
            if (dist < 0.2f)
            {
              int next = g.PatrolStep(p.Node, p.From, _x.FxRng);  // cosmetic walk: FX stream
              p.From = p.Node; p.Node = next; V2 v = g.Pos(next); p.Goal = new Vector3(v.X, 0, v.Z);
              if (_x.Rng() < 0.15f) p.Pause = 1f + _x.Rng() * 3f;
            }
            else { p.Pos += d / dist * Mathf.Min(dist, WalkSpeed * dt); sp = WalkSpeed; p.Model.transform.rotation = Quaternion.LookRotation(d); }
          }
        }
        else { Vector3 f = me - p.Pos; f.y = 0; if (f.sqrMagnitude > 0.01f) p.Model.transform.rotation = Quaternion.LookRotation(f); }
        p.Model.transform.position = p.Pos + Vector3.up * 0.25f;
        p.Model.Animate(sp, dt);
        p.Spot.pos = p.Pos;
      }
      TickSteve(dt, me);
      TickSale(dt);
    }

    /// <summary>Hold-up (rigged people only, so the old look behaves as before): the player aims the pistol (ADS) at
    /// this walking pedestrian within characters.json poses.holdUpRangeM / holdUpConeDeg. They stop, face the player and
    /// raise their hands, for holdUpLingerSec after the aim leaves them. Cosmetic: the Sim is not told.</summary>
    bool HeldUp(Ped p, float dt)
    {
      var cat = RiggedCharacters.Catalog; var cam = _x.Cam.transform; Vector3 e = cam.position, f = cam.forward;
      bool aimed = _x.Combat.Slot == 0 && _x.Feel.Aim > 0.5f && !SaleOpen
        && CharacterCatalog.InAimCone(e.x, e.y, e.z, f.x, f.y, f.z, p.Pos.x, p.Pos.y + 1.2f, p.Pos.z, cat.HoldUpRangeM, cat.HoldUpConeDeg);
      p.HoldUp = aimed ? cat.HoldUpLingerSec : Mathf.Max(0f, p.HoldUp - dt);
      return aimed || p.HoldUp > 0f;
    }

    // ---- beat 4: Sandals Steve (review M2) ------------------------------------------------------

    static readonly PersonLook SteveLook = new PersonLook { name = "steve", shirt = "#ff8fc7", pants = "#c9b38a", hat = "shades" };  // loc-ok: look id
    const float SteveStopM = 1.6f, SteveLeaveSec = 8f;
    Person _steve; Vector3 _stevePos; float _steveLeaving = -1f;
    /// <summary>Steve as an interaction spot (kind "steve"), while beat 4 waits for its sale.</summary>
    public Spot SteveSpot;

    /// <summary>Beat 4 fired and no first sale yet (the cue, or a load inside that window): Steve walks up to the
    /// player and waits. E on him sells one pack through M1Run.SellToSteve; then he wanders off.</summary>
    void TickSteve(float dt, Vector3 me)
    {
      var op = Sim.M1.Opening;
      bool wanted = op.Fired(Beat.FirstBuyer) && !op.Fired(Beat.FirstSale);
      if (_steve == null)
      {
        if (!wanted) return;
        _steve = Person.Make(_x.Dynamic, SteveLook);
        int node; _stevePos = NearNode(false, out node); _steveLeaving = -1f;
        SteveSpot = new Spot { id = "steve", kind = "steve", name = "", y = 1.6f, model = _steve, pos = _stevePos };  // loc-ok: spot id
      }
      float sp = 0; Vector3 d = me - _stevePos; d.y = 0; float dist = d.magnitude;
      if (_steveLeaving >= 0f)
      {
        _steveLeaving += dt;
        if (_steveLeaving > SteveLeaveSec) { DropSteve(); return; }
        Vector3 away = dist > 0.01f ? -d / dist : Vector3.forward;
        _stevePos += away * WalkSpeed * dt; sp = WalkSpeed; _steve.transform.rotation = Quaternion.LookRotation(away);
      }
      else
      {
        if (!wanted) { _steveLeaving = 0f; SteveSpot = null; }
        else if (dist > SteveStopM) { _stevePos += d / dist * Mathf.Min(dist - SteveStopM, WalkSpeed * 1.4f * dt); sp = WalkSpeed * 1.4f; }
        if (dist > 0.01f) _steve.transform.rotation = Quaternion.LookRotation(d);
        if (SteveSpot != null) SteveSpot.pos = _stevePos;
      }
      _steve.transform.position = _stevePos + Vector3.up * 0.25f;
      _steve.SetTalking(_steveLeaving < 0f && wanted && dist <= SteveStopM + 0.3f);  // rigged: talks while waiting to buy
      _steve.Animate(sp, dt);
    }

    /// <summary>E on Steve: the guaranteed first sale (cash, beat 5 and the notes are the Sim's).</summary>
    public void SellToSteve()
    {
      if (_steve == null || SteveSpot == null) return;
      long price = Sim.M1.SellToSteve(ZoneAt(_stevePos), Sim.Events);
      if (price <= 0) { _x.Sfx.Play("uiDeny"); return; }  // the prompt needs a pack, so this is rare
      _x.Sfx.Play("cash");
      SteveSpot = null; _steveLeaving = 0f;
    }

    /// <summary>The prompt shows only with a product pack to hand over.</summary>
    public bool CanSellToSteve => SteveSpot != null && HasPack && (Sale == null || !Sale.IsOpen);

    void DropSteve()
    {
      if (_steve != null) Object.Destroy(_steve.gameObject);
      _steve = null; SteveSpot = null; _steveLeaving = -1f;
    }

    /// <summary>The sale panel has focus (gameplay input pauses).</summary>
    public bool SaleOpen => Sale != null && Sale.IsOpen;

    /// <summary>Panel keys when the views are off (F9) and UiDriver is not routing: E offer/take, Q walk, A/D ask, W/S product.</summary>
    public void TickSaleInput()
    {
      if (!SaleOpen) return;
      var cmd = UiCommand.None;
      if (SnowInput.Pressed(K.E)) cmd = UiCommand.Select;
      else if (SnowInput.Pressed(K.Q)) cmd = UiCommand.Back;
      else if (SnowInput.Pressed(K.A) || SnowInput.Pressed(K.Left)) cmd = UiCommand.Left;
      else if (SnowInput.Pressed(K.D) || SnowInput.Pressed(K.Right)) cmd = UiCommand.Right;
      else if (SnowInput.Pressed(K.W) || SnowInput.Pressed(K.Up)) cmd = UiCommand.Up;
      else if (SnowInput.Pressed(K.S) || SnowInput.Pressed(K.Down)) cmd = UiCommand.Down;
      if (cmd == UiCommand.None) return;
      var router = HudOwner.Current.Router;
      router.BeginFrame();  // only caller this frame: UiDriver is off while the views are
      router.Handle(cmd, Sim.Story.Inbox, 0, 0, SaveGate.Check(SaveGateInput.From(Sim.State, true, false, false, true)));
      _x.Sfx.Play("click");
    }

    /// <summary>The player carries a sellable pack (the "make a deal" prompt shows).</summary>
    public bool CanDeal => Sim.M1.Deal == null && (Sale == null || !Sale.IsOpen) && HasPack && !Sim.Wanted && !Sim.Police.InStop;

    /// <summary>E on a pedestrian: the Sim rolls the customer and opens the deal; the panel takes focus.</summary>
    public void StartDeal(Spot spot)
    {
      if (!CanDeal) { _x.Sfx.Play("uiDeny"); return; }
      Ped p = null; for (int i = 0; i < _peds.Count; i++) if (_peds[i].Spot == spot) p = _peds[i];
      if (p == null || Sale == null) return;  // no views: OpenDeal would hold a deal no panel can close (review L3)
      var sim = Sim; var m1 = sim.M1;
      PackItem pack; if (!FirstPack(out pack)) return;
      string zone = ZoneAt(p.Pos);
      var customer = m1.Approach(zone, sim.Events);
      bool robber = customer.Type == StreetType.Robber;
      if (robber) Snapshot();
      var state = m1.OpenDeal(customer, pack, zone, GameContext.ToSim(p.Pos), sim.Events);
      if (robber && state == null) { BecomeRobber(p); return; }  // the Sim took the packs; he runs with them
      if (state == null) { Place(p, false); return; }  // refused
      _dealWith = p;
      var sale = Sale;
      _products.Clear(); _products.Add(pack.ProductId);
      sale.Open(m1.Street, state, _products, sim.State.Rng.Street, sim.Wallet);
      HudOwner.Current.Router.SaleOpened();
    }

    bool HasPack { get { PackItem _; return FirstPack(out _); } }

    bool FirstPack(out PackItem pack)
    {
      foreach (var s in Sim.Bag.State.Packs) if (s.Count > 0 && s.Mix > 0) { pack = new PackItem(s.ProductId, s.Mix); return true; }
      pack = default(PackItem); return false;
    }

    /// <summary>Panel upkeep: interrupts (out of reach), the outcome hold, and booking a finished sale.</summary>
    void TickSale(float dt)
    {
      var sale = Sale; if (sale == null || sale.Deal == null) { _dealWith = null; return; }
      var sim = Sim; var m1 = sim.M1;
      if (sale.IsOpen && _dealWith != null && (_dealWith.Pos - _x.Motor.Pos).sqrMagnitude > ReachM * ReachM) sale.Interrupt(WalkReason.OutOfReach);
      // while M1Run still holds this deal it runs the caller's dial timer; the panel only syncs (dt 0)
      sale.Tick(m1.Deal == sale.Deal ? 0f : dt, sim.Law, sim.Police, sim.Events);
      if (sale.ReadyToSettle) Settle(sale.Deal);
      HudOwner.Current.Router.Sync();
      if (!sale.IsOpen && _dealWith != null) { var p = _dealWith; _dealWith = null; p.Pause = 0; Place(p, false); }
    }

    // ---- H18: hits, fleeing, robbers ------------------------------------------------------------

    /// <summary>Dropped packs (kind "loot"): a KO'd robber's haul, E picks it up.</summary>
    public readonly List<Spot> Loot = new List<Spot>(2);
    readonly Dictionary<Spot, List<PackItem>> _loot = new Dictionary<Spot, List<PackItem>>();
    readonly Dictionary<long, int> _before = new Dictionary<long, int>();

    static long StackKey(string pid, int mix) => ((long)(pid != null ? pid.GetHashCode() : 0) << 8) ^ mix;

    void Snapshot()
    {
      _before.Clear(); _keyItem.Clear();
      foreach (var st in Sim.Bag.State.Packs)
      {
        long k = StackKey(st.ProductId, st.Mix); int n; _before.TryGetValue(k, out n); _before[k] = n + st.Count;
        _keyItem[k] = new PackItem(st.ProductId, st.Mix);
      }
    }

    /// <summary>The Sim took RobberPacksGrabbed packs (M1Run.OpenDeal): work out which from the bag before and
    /// after, and he runs with them. Knock him out to get them back.</summary>
    void BecomeRobber(Ped p)
    {
      p.Stolen.Clear(); _now.Clear();
      foreach (var st in Sim.Bag.State.Packs) { long k = StackKey(st.ProductId, st.Mix); int n; _now.TryGetValue(k, out n); _now[k] = n + st.Count; }
      foreach (var kv in _before)
      {
        int after; _now.TryGetValue(kv.Key, out after);
        for (int i = after; i < kv.Value; i++) p.Stolen.Add(_keyItem[kv.Key]);
      }
      p.Mode = PedMode.Robber; p.T = 0;
      Register(p, TargetKind.Robber);
      _x.Sfx.Play("robStart"); _x.Sfx.PlayAt("robGrab", p.Pos + Vector3.up * 1.2f);
      _x.Sfx.Captions.PushAt("cap.robbery", p.Pos, true);
    }

    readonly Dictionary<long, PackItem> _keyItem = new Dictionary<long, PackItem>();
    readonly Dictionary<long, int> _now = new Dictionary<long, int>();

    void TickHit(Ped p, float dt, Vector3 me)
    {
      p.T += dt;
      float sp = 0;
      switch (p.Mode)
      {
        case PedMode.Down:
          if (p.T > DownSec) { Place(p, false); return; }
          break;
        case PedMode.Flee:
        case PedMode.Robber:
          {
            Vector3 away = p.Pos - me; away.y = 0;
            if (away.sqrMagnitude < 0.01f) away = Vector3.forward;
            float speed = p.Mode == PedMode.Robber ? (float)Sim.M1.Pedestrians.Tuning.RobberRunSpeedMps : FleeSpeed;
            Vector3 step = away.normalized * speed * dt;
            Vector3 next = p.Pos + step;
            if (!_x.LineBlocked(p.Pos + Vector3.up, next + Vector3.up)) p.Pos = next;
            else p.Pos += Quaternion.Euler(0, 90, 0) * step;  // slide along the wall
            sp = speed; p.Model.transform.rotation = Quaternion.LookRotation(away);
            if (p.Mode == PedMode.Flee && p.T > FleeSec) { p.Mode = PedMode.Walk; p.Goal = p.Pos; }
            if (away.magnitude > EscapeM) { Place(p, false); return; }  // got away (the Sim already said note.robbed)
            break;
          }
      }
      p.Model.transform.position = p.Pos + Vector3.up * 0.25f;
      if (p.Mode != PedMode.Down || p.Model.Rigged) p.Model.Animate(sp, dt);  // rigged: keeps the animator fed while down
    }

    /// <summary>Gun ray against standing peds (box body). Lowers <paramref name="best"/>; returns the ped index or -1.</summary>
    public int RayTest(V3 origin, V3 dir, ref double best)
    {
      int hit = -1;
      for (int i = 0; i < _peds.Count; i++)
      {
        var p = _peds[i]; if (p.Mode == PedMode.Down) continue;
        double t = HitMath.RayBox(origin, dir, GameContext.ToSim(p.Pos + Vector3.up * (BodyH / 2)), new V3(BodyHalf * 2, BodyH, BodyHalf * 2));
        if (t < best) { best = t; hit = i; }
      }
      return hit;
    }

    /// <summary>Fist cone against standing peds; the nearest index or -1.</summary>
    public int PunchTest(CombatRules rules, V3 at, V3 fwd, Vector3 pos)
    {
      int hit = -1; float bd = float.MaxValue;
      for (int i = 0; i < _peds.Count; i++)
      {
        var p = _peds[i]; if (p.Mode == PedMode.Down) continue;
        bool los = !rules.FistNeedsLineOfSight || !_x.LineBlocked(pos, p.Pos);
        if (!HitMath.InPunchCone(rules, at, fwd, GameContext.ToSim(p.Pos), los)) continue;
        float d = (p.Pos - pos).sqrMagnitude; if (d < bd) { bd = d; hit = i; }
      }
      return hit;
    }

    /// <summary>Lands a hit on ped <paramref name="i"/> through the registry and reports the crime (cops who see it
    /// decide the stars). KO: the ped drops (a robber drops the packs); otherwise they run.</summary>
    public void Hurt(int i, int dmg, double stagger, Vector3 at, bool gun)
    {
      var p = _peds[i];
      var r = Sim.Hits.Hit(p.Id, dmg, false, stagger);
      if (!r.Hit) return;
      _x.Fx.Puff(at, "#ff5d5d", 8, 0.07f);
      _x.Cops.ReportCrime(gun ? CrimeKind.HitCivilian : CrimeKind.PunchCivilian, -1);
      if (p == _dealWith && Sale != null) Sale.Interrupt(WalkReason.Damage);
      p.Model.Hit();  // rigged hit reaction (ignored once dead, no-op for procedural people)
      if (r.KnockedOut)
      {
        if (p.Mode == PedMode.Robber && p.Stolen.Count > 0) DropLoot(p);
        p.Mode = PedMode.Down; p.T = 0;
        p.Model.SetDead(true);  // rigged: die clip instead of the tip-over below
        if (!p.Model.Rigged) p.Model.transform.rotation = Quaternion.LookRotation(p.Pos - _x.Motor.Pos == Vector3.zero ? Vector3.forward : new Vector3(p.Pos.x - _x.Motor.Pos.x, 0, p.Pos.z - _x.Motor.Pos.z)) * Quaternion.Euler(90, 0, 0);
        return;
      }
      if (p.Mode == PedMode.Walk) { p.Mode = PedMode.Flee; p.T = 0; }
    }

    void DropLoot(Ped p)
    {
      var items = new List<PackItem>(p.Stolen); p.Stolen.Clear();
      var model = Town.SixPack(_x.Dynamic, 0, items[0].ProductId);
      model.position = p.Pos + Vector3.up * 0.15f;
      var spot = new Spot { id = "loot", kind = "loot", name = "", pos = p.Pos, y = 0.4f, cans = model };
      Loot.Add(spot); _loot[spot] = items;
    }

    /// <summary>E on dropped packs: back into the bag (as many as fit).</summary>
    public void PickUp(Spot s)
    {
      List<PackItem> items; if (!_loot.TryGetValue(s, out items)) return;
      for (int i = items.Count - 1; i >= 0; i--) if (Sim.Bag.TryAdd(items[i])) items.RemoveAt(i);
      if (items.Count > 0) { _x.Hud.NoteId("note.bagFull", Palette.Bad); _x.Sfx.Play("uiDeny"); return; }
      _x.Sfx.Play("robRecovered");
      if (s.cans != null) Object.Destroy(s.cans.gameObject);
      Loot.Remove(s); _loot.Remove(s);
    }

    /// <summary>Books a sold deal through M1Run.SettleSale (bag, StreetDeal.Settle, note, story hooks; review M3).
    /// The Runtime only supplies this frame's cop perception and plays the feedback.</summary>
    void Settle(StreetDealState d)
    {
      var sim = Sim; long before = sim.Wallet.Dirty;
      _x.Cops.FillPerception();
      var input = _x.Cops.PlayerInput();
      bool seen = sim.M1.SettleSale(d, input, sim.Events);
      if (sim.Wallet.Dirty != before) _x.Sfx.Play("cash");  // booked (a missing pack walks the buyer off instead)
      if (seen) _x.Hud.NoteId("chip.dealSeen", Palette.Alert);
    }
  }
}
