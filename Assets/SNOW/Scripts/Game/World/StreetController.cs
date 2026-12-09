// PROTOTYPE - NOT FOR PRODUCTION
// M1 street (GAME_PLAN 8.1): a small pool of pedestrians strolling the sidewalk graph around the player,
// the "make a deal" target, and the sale panel. The Sim decides everything that matters: M1Run.Approach
// rolls who the customer really is (buyer, haggler, robber, caller), M1Run.OpenDeal opens the deal (a
// robber grabs at once), the views' SaleModel (UiRouter) drives the panel, and once ReadyToSettle this
// class books the sale (pack out of the bag, StreetDeal.Settle, the M1 story hooks). Walking is cosmetic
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

  public sealed class StreetController
  {
    sealed class Ped
    {
      public Person Model; public Spot Spot; public Vector3 Pos, Goal; public int Node, From; public float Pause;
    }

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
      foreach (var p in _peds) if (p.Model != null) Object.Destroy(p.Model.gameObject);
      _peds.Clear(); Spots.Clear(); _dealWith = null;
      if (Sale != null) Sale.Close();
      if (!Sim.IsM1) return;
      for (int i = 0; i < Pool; i++)
      {
        var p = new Ped { Model = Person.Make(_x.Dynamic, LOOKS[i % LOOKS.Length]) };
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
      var g = Sim.Graph; var me = GameContext.ToSim(_x.Motor.Pos);
      g.NodesWithin(new V2(me.X, me.Z), 45f, _near);
      int node = 0;
      for (int tries = 0; tries < 8; tries++)
      {
        node = _near.Count > 0 ? _near[(int)(_x.Rng() * _near.Count) % _near.Count] : (int)(_x.Rng() * g.NodeCount) % Mathf.Max(1, g.NodeCount);
        if (any || !_x.Cops.View.InView(g.Pos(node))) break;
      }
      V2 v = g.Pos(node);
      p.Node = node; p.From = -1; p.Pos = new Vector3(v.X, 0, v.Z); p.Goal = p.Pos; p.Pause = _x.Rng() * 2f;
    }

    // ---- per frame ------------------------------------------------------------------------------

    public void Tick(float dt)
    {
      if (!Sim.IsM1) return;
      var g = Sim.Graph; Vector3 me = _x.Motor.Pos;
      for (int i = 0; i < _peds.Count; i++)
      {
        var p = _peds[i]; float sp = 0;
        bool dealing = p == _dealWith;
        if (!dealing)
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
      TickSale(dt);
    }

    /// <summary>The sale panel has focus (gameplay input pauses).</summary>
    public bool SaleOpen => Sim.IsM1 && Sale != null && Sale.IsOpen;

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
    public bool CanDeal => Sim.IsM1 && Sim.M1.Deal == null && (Sale == null || !Sale.IsOpen) && HasPack && !Sim.Wanted && !Sim.Police.InStop;

    /// <summary>E on a pedestrian: the Sim rolls the customer and opens the deal; the panel takes focus.</summary>
    public void StartDeal(Spot spot)
    {
      if (!CanDeal) { _x.Sfx.Play("uiDeny"); return; }
      Ped p = null; for (int i = 0; i < _peds.Count; i++) if (_peds[i].Spot == spot) p = _peds[i];
      if (p == null) return;
      var sim = Sim; var m1 = sim.M1;
      PackItem pack; if (!FirstPack(out pack)) return;
      string zone = ZoneAt(p.Pos);
      var customer = m1.Approach(zone, sim.Events);
      var state = m1.OpenDeal(customer, pack, zone, GameContext.ToSim(p.Pos), sim.Events);
      if (state == null) { Place(p, false); return; }  // robbed (the Sim took the packs and said so) or refused
      _dealWith = p;
      var sale = Sale; if (sale == null) return;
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

    /// <summary>Books a sold deal like M1Run's own settle: the pack leaves the bag, then StreetDeal.Settle (cash,
    /// Dex's cut, saturation, seen-dealing), the sale note and the story hooks.</summary>
    void Settle(StreetDealState d)
    {
      var sim = Sim; var m1 = sim.M1; var ev = sim.Events;
      string pid = d.ProductId; int mix = d.Mix;
      if (!sim.Bag.TryTake(pk => pk.ProductId == pid && pk.Mix == mix, 1, null)) { m1.Street.WalkAway(d, WalkReason.PlayerLeft); return; }
      long now = sim.Clock.TotalSeconds;
      _x.Cops.FillPerception();
      var input = _x.Cops.PlayerInput();
      bool seen = m1.Street.Settle(d, sim.Wallet, m1.Saturation, sim.State.Street, now, sim.Law, sim.Police, input, ev, m1.Dex, sim.State.World);
      ev.Push(new SimEvent(SimEventKind.Note, 0, null, d.DexShare > 0 ? "note.sale.dexCut" : "note.sale", cue: d.ProductId, value: (int)System.Math.Min(int.MaxValue, d.Price - d.DexShare)));
      m1.Opening.OnSale(sim.Clock, ev);
      m1.Director.NoteBeat(sim.State.Customers.Events, sim.State.PlaySeconds);
      m1.Opening.OnRegularUnlocked(m1.Regulars.OnStreetSale(d.ZoneId, sim.State.PlaySeconds, now), sim.Clock, ev);
      _x.Sfx.Play("cash");
      if (seen) _x.Hud.NoteId("chip.dealSeen", Palette.Alert);
    }
  }
}
