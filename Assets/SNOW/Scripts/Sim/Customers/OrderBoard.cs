// Snow.Sim customers: phone orders (W2-05). Ported from SnowGame.MakeOrder, the order timer and
// expiry loop in SnowGame.Play, and the "drop" case of SnowGame.Interact. Orders are plain records
// with ids (customer id, drop id, absolute game seconds); the Runtime owns the models at drops.
// Fixes: OJ-01 (orders expire LateGraceMinutes after due, through the same miss penalty, also across
// the night), G-08/OJ-02 (a customer with an open order is never picked again).
// M1-07: with a Regulars object, orders come from the three regulars
// (windows, trust, refusals, snitching; see Regulars.cs) instead of today's random spawner.
using System;
using System.Collections.Generic;

namespace Snow.Sim
{
  /// <summary>One open order. Saved in <see cref="CustomersState.Orders"/>.</summary>
  [Serializable]
  public sealed class Order
  {
    public int Id;
    public string CustomerId;
    public string DropId;
    public int Packs;
    /// <summary>Minimum special cans per pack.</summary>
    public int MinMix;
    /// <summary>Absolute game seconds (GameClock.TotalSeconds).</summary>
    public long PlacedAt, DueAt, ExpiresAt;
    /// <summary>M1: product asked for (null = any, today's orders). A regular's order (product set) is still
    /// deliverable AT ExpiresAt ("late ≤ 1 game hour") and expires one second later; today's are gone at
    /// ExpiresAt. Saved like every public field (StateJson walks them all; null/0/false for orders from older saves).</summary>
    public string ProductId;
    /// <summary>M1: hand-over possible from this game second (Walt's window opens next morning); 0 = at once.</summary>
    public long OpenAt;
    /// <summary>M1: a hand-over was refused once already (the trust loss is not taken twice).</summary>
    public bool Refused;

  }

  public enum DealOutcome
  {
    Delivered, DeliveredLate, NotEnoughPacks, NoSuchOrder, Invalid,
    /// <summary>M1: the regular's window has not opened yet; nothing changed.</summary>
    NotYet,
    /// <summary>M1: short, wrong product or under-mix; no packs taken, the order stays open.</summary>
    Refused,
    /// <summary>M2a §3.4: the player declined the order (trust −2 with notice, −6 without); it is closed.</summary>
    Declined,
    /// <summary>M2a §3.7: Dex covered the order (no packs, payShare of its value, Bond cost); it is closed.</summary>
    Covered,
  }

  /// <summary>ARCHITECTURE §4 customer contract.</summary>
  public interface ICustomerService
  {
    IReadOnlyList<Order> Open { get; }
    void Tick(float dt, GameClock clock);
    DealResult Deliver(int orderId, IInventory bag, IWallet wallet, bool copSaw = false);
    int TrustOf(string customerId);
  }

  public readonly struct DealResult
  {
    public readonly DealOutcome Outcome;
    public readonly int OrderId;
    public readonly string CustomerId;
    public readonly long Pay;
    public readonly int Packs;
    /// <summary>M1: trust change from this hand-over (regulars only).</summary>
    public readonly int TrustDelta;
    /// <summary>M1: the regular snitched (the police glue sets Known = max(K, 0.6)).</summary>
    public readonly bool Snitched;
    public DealResult(DealOutcome outcome, int orderId, string customerId, long pay, int packs)
      : this(outcome, orderId, customerId, pay, packs, 0, false) { }
    public DealResult(DealOutcome outcome, int orderId, string customerId, long pay, int packs, int trustDelta, bool snitched)
    { Outcome = outcome; OrderId = orderId; CustomerId = customerId; Pay = pay; Packs = packs; TrustDelta = trustDelta; Snitched = snitched; }
    public bool Ok => Outcome == DealOutcome.Delivered || Outcome == DealOutcome.DeliveredLate;
  }

  /// <summary>Rules over <see cref="CustomersState"/>. Holds no game state of its own.</summary>
  public sealed class OrderBoard : ICustomerService
  {
    /// <summary>OrderClosed events carry one of these in Cue.</summary>
    public const string CueDelivered = "delivered", CueMissed = "missed";
    /// <summary>M2a §7.1: closed by the Decline / Dex covers phone actions.</summary>
    public const string CueDeclined = "declined", CueCovered = "covered";

    public readonly CustomersState State;
    public readonly OrderRules Rules;
    readonly Pcg32 _rng;
    readonly WorldState _world;
    readonly List<string> _free = new List<string>();
    readonly List<PackItem> _taken = new List<PackItem>();

    /// <summary>M1 regulars (null under legacy rules).</summary>
    public readonly Regulars Regulars;
    /// <summary>Economy rules for the ICustomerService Deliver overload (set by the owner).</summary>
    public EconomyRules Econ;
    long _lastNow;

    /// <param name="rng">The "street" stream (GameState.Rng.Street).</param>
    /// <param name="world">Hands out order ids; null uses a local counter in State.</param>
    /// <param name="regulars">M1 regulars (null = the W2-05 random spawner, kept for tests and the dev rig).</param>
    public OrderBoard(CustomersState state, OrderRules rules, Pcg32 rng, WorldState world = null, Regulars regulars = null)
    {
      State = state ?? throw new ArgumentNullException(nameof(state));
      Rules = rules ?? throw new ArgumentNullException(nameof(rules));
      _rng = rng ?? throw new ArgumentNullException(nameof(rng));
      _world = world;
      Regulars = regulars;
      if (regulars != null) regulars.Board = this;
    }

    /// <summary>M1 mode: regulars place the orders.</summary>
    public bool M1 => Regulars != null;

    /// <summary>Trust of a regular 0-100; -1 for anyone else (and under legacy rules).</summary>
    public int TrustOf(string customerId) => Regulars != null ? Regulars.TrustOf(customerId) : -1;

    void ICustomerService.Tick(float dt, GameClock clock) => Tick(dt, clock);

    DealResult ICustomerService.Deliver(int orderId, IInventory bag, IWallet wallet, bool copSaw) =>
      bag is Inventory inv && wallet is Wallet w && Econ != null
        ? Deliver(orderId, inv, w, Econ, _lastNow, copSaw)
        : new DealResult(DealOutcome.Invalid, orderId, null, 0, 0);

    public IReadOnlyList<Order> Open => State.Orders;
    public int Rep => State.Rep;

    public Order Find(int orderId)
    {
      foreach (var o in State.Orders) if (o.Id == orderId) return o;
      return null;
    }

    /// <summary>A2: an order is deliverable while now &lt; ExpiresAt, the same test Deliver uses. Lists shown to
    /// the player (phone, compass, drop prompt) filter with this so they never offer an order Deliver refuses;
    /// the next Tick removes it with the miss penalty.</summary>
    public static bool IsLive(Order o, long now) =>
      o != null && (now < o.ExpiresAt || (o.ProductId != null && now == o.ExpiresAt));

    /// <summary>The order if it is listed and still deliverable at <paramref name="now"/>, else null.</summary>
    public Order FindLive(int orderId, long now)
    {
      Order o = Find(orderId);
      return IsLive(o, now) ? o : null;
    }

    public int OpenFor(string customerId)
    {
      int n = 0;
      foreach (var o in State.Orders) if (string.Equals(o.CustomerId, customerId, StringComparison.Ordinal)) n++;
      return n;
    }

    public bool DropBusy(string dropId)
    {
      foreach (var o in State.Orders) if (string.Equals(o.DropId, dropId, StringComparison.Ordinal)) return true;
      return false;
    }

    // ---- timer and day flow ------------------------------------------------------------------------

    /// <summary>New game: orders start FirstDelaySec after the first pack.</summary>
    public void Reset()
    {
      State.Orders.Clear();
      State.Started = false;
      State.Rep = 0;
      State.NextOrderSec = Rules.FirstDelaySec;
    }

    /// <summary>Today: the first pack ever packed starts the orders one second later.</summary>
    public void NotifyPacked()
    {
      if (State.Started) return;
      State.Started = true;
      State.NextOrderSec = Rules.AfterFirstPackSec;
    }

    /// <summary>Morning: next order in DayStartDelaySec. Orders left over from yesterday are not deleted
    /// silently (OJ-01): they expire here, with the miss penalty, once past due + grace.</summary>
    public void StartDay(long now, EventQueue events = null)
    {
      State.NextOrderSec = Rules.DayStartDelaySec;
      Expire(now, events);
    }

    /// <summary>
    /// Advance by <paramref name="dt"/> real seconds. Today's order: the spawn timer first (spawns only
    /// when orders have started, fewer than MaxOpenTotal are open and it is before LastSpawnMinute), then
    /// expiry of orders past due + grace.
    /// </summary>
    public void Tick(double dt, GameClock clock, EventQueue events = null)
    {
      if (clock == null) return;
      _lastNow = clock.TotalSeconds;
      if (M1)
      {
        Expire(clock.TotalSeconds, events);
        Regulars.Tick(clock, this, events);
        return;
      }
      if (dt > 0) State.NextOrderSec -= dt;
      if (State.Started && State.NextOrderSec <= 0)
      {
        if (State.Orders.Count < Rules.MaxOpenTotal && clock.MinuteOfDay < Rules.LastSpawnMinute) TrySpawn(clock, events);
        double gap = Rules.GapMinSec + _rng.Next01() * (Rules.GapMaxSec - Rules.GapMinSec);
        State.NextOrderSec = gap * Math.Max(Rules.GapRepFloor, 1 - State.Rep * Rules.GapPerRep);
      }
      Expire(clock.TotalSeconds, events);
    }

    /// <summary>Removes every order past its expiry: rep − RepPerMiss (floor 0), OrderClosed (missed) and the
    /// customer's leave text. Returns how many expired.</summary>
    public int Expire(long now, EventQueue events = null)
    {
      int n = 0;
      for (int i = State.Orders.Count - 1; i >= 0; i--)
      {
        Order o = State.Orders[i];
        if (IsLive(o, now)) continue;
        State.Orders.RemoveAt(i);
        State.Rep = Math.Max(0, State.Rep - Rules.RepPerMiss);
        events?.Push(new SimEvent(SimEventKind.OrderClosed, -1, o.CustomerId, cue: CueMissed, value: o.Id));
        if (M1) Regulars.OnMissed(o, now, this, events);
        else if (Rules.MissTextId != null) events?.Push(SimEvent.TextMsg(-1, o.CustomerId, Rules.MissTextId));
        n++;
        if (i > State.Orders.Count) i = State.Orders.Count; // OnMissed may close the regular's orders
      }
      return n;
    }

    // ---- spawning ---------------------------------------------------------------------------------

    /// <summary>
    /// Today's MakeOrder: a free drop (no open order there), then a free customer (G-08), then size and
    /// minimum mix from rep and day. Returns the new order, or null when no drop or customer is free
    /// (the roll for a skipped customer is still spent, so the stream stays in step).
    /// </summary>
    public Order TrySpawn(GameClock clock, EventQueue events = null)
    {
      if (clock == null || State.Orders.Count >= Rules.MaxOpenTotal) return null; // A1: the cap holds for every caller
      _free.Clear();
      foreach (string d in Rules.Drops) if (!DropBusy(d)) _free.Add(d);
      if (_free.Count == 0) return null;
      string drop = Pick(_free);

      _free.Clear();
      foreach (string c in Rules.Customers) if (OpenFor(c) < Rules.MaxOpenPerCustomer) _free.Add(c);
      if (_free.Count == 0) return null;
      string customer = Pick(_free);

      int rep = State.Rep, day = clock.Day;
      int packs = 1 + (int)(_rng.Next01() * Math.Min(Rules.PacksCap, 1 + rep * Rules.PacksPerRep + (day - 1) * Rules.PacksPerDay));
      int minMix = Math.Min(Rules.MinMixMax, 1 + (int)(_rng.Next01() * (Rules.MinMixBase + rep * Rules.MinMixPerRep)));

      long now = clock.TotalSeconds;
      long due = now + Rules.DueMinutes * GameClock.SecondsPerMinute;
      if (Rules.DueCapMinute >= 0) // today: min(22:00, now + 3.5 h), never before now
        due = Math.Max(now, Math.Min(due, now - clock.SecondOfDay + Rules.DueCapMinute * GameClock.SecondsPerMinute));

      var o = new Order
      {
        Id = _world != null ? _world.AllocateId() : State.NextLocalId++,
        CustomerId = customer,
        DropId = drop,
        Packs = packs,
        MinMix = minMix,
        PlacedAt = now,
        DueAt = due,
        ExpiresAt = due + Rules.LateGraceMinutes * GameClock.SecondsPerMinute,
      };
      State.Orders.Add(o);
      events?.Push(new SimEvent(SimEventKind.OrderAdded, -1, customer, value: o.Id));
      return o;
    }

    /// <summary>Adds an order placed by the M1 regulars (ids from the world counter, OrderAdded event).</summary>
    internal Order AddOrder(string customer, string drop, string productId, int packs, int minMix, long placed,
      long openAt, long due, long expires, EventQueue events)
    {
      var o = new Order
      {
        Id = _world != null ? _world.AllocateId() : State.NextLocalId++,
        CustomerId = customer, DropId = drop, ProductId = productId, Packs = packs, MinMix = minMix,
        PlacedAt = placed, OpenAt = openAt, DueAt = due, ExpiresAt = expires,
      };
      State.Orders.Add(o);
      events?.Push(new SimEvent(SimEventKind.OrderAdded, -1, customer, value: o.Id));
      return o;
    }

    internal void RemoveDelivered(Order o, EventQueue events)
    {
      State.Orders.Remove(o);
      State.Rep += Rules.RepPerDelivery;
      events?.Push(new SimEvent(SimEventKind.OrderClosed, -1, o.CustomerId, cue: CueDelivered, value: o.Id));
    }

    /// <summary>M2a: closes one order with <paramref name="cue"/> (declined / covered). No rep change.</summary>
    internal void RemoveOrder(Order o, string cue, EventQueue events)
    {
      if (!State.Orders.Remove(o)) return;
      events?.Push(new SimEvent(SimEventKind.OrderClosed, -1, o.CustomerId, cue: cue, value: o.Id));
    }

    /// <summary>Closes every open order of a customer with <paramref name="cue"/> (a regular who left).</summary>
    internal void RemoveOrdersOf(string customerId, string cue, EventQueue events)
    {
      for (int i = State.Orders.Count - 1; i >= 0; i--)
      {
        Order o = State.Orders[i];
        if (!string.Equals(o.CustomerId, customerId, StringComparison.Ordinal)) continue;
        State.Orders.RemoveAt(i);
        events?.Push(new SimEvent(SimEventKind.OrderClosed, -1, o.CustomerId, cue: cue, value: o.Id));
      }
    }

    string Pick(List<string> list) => list[Math.Min(list.Count - 1, (int)(_rng.Next01() * list.Count))];

    // ---- delivery ---------------------------------------------------------------------------------

    /// <summary>
    /// Today's hand-over at the drop: Packs packs with mix ≥ MinMix, cheapest first, paid at pack value
    /// in dirty cash, rep + RepPerDelivery. Allowed until the order expires; after DueAt it is DeliveredLate.
    /// Short or unknown order: nothing changes.
    /// </summary>
    public DealResult Deliver(int orderId, Inventory bag, Wallet wallet, EconomyRules econ, long now, EventQueue events = null) =>
      Deliver(orderId, bag, wallet, econ, now, copSaw: false, events);

    /// <summary>As above; M1 regulars also take −5 trust when <paramref name="copSaw"/> (see Regulars.Deliver).</summary>
    public DealResult Deliver(int orderId, Inventory bag, Wallet wallet, EconomyRules econ, long now, bool copSaw, EventQueue events = null)
    {
      if (bag == null || wallet == null || econ == null) return new DealResult(DealOutcome.Invalid, orderId, null, 0, 0);
      Order o = Find(orderId);
      if (!IsLive(o, now)) return new DealResult(DealOutcome.NoSuchOrder, orderId, o?.CustomerId, 0, 0);
      if (M1 && Regulars.Rules.Def(o.CustomerId) != null) return Regulars.Deliver(this, o, bag, wallet, econ, now, copSaw, events);
      _taken.Clear();
      long pay = bag.TryDeliver(econ, o.Packs, o.MinMix, _taken);
      if (pay < 0) return new DealResult(DealOutcome.NotEnoughPacks, o.Id, o.CustomerId, 0, 0);
      if (pay > 0 && wallet.Earn(pay) != MoneyResult.Ok)
      {
        foreach (var p in _taken) bag.TryAdd(p); // overflow: give the packs back, refuse the deal
        return new DealResult(DealOutcome.Invalid, o.Id, o.CustomerId, 0, 0);
      }
      State.Orders.Remove(o);
      State.Rep += Rules.RepPerDelivery;
      events?.Push(new SimEvent(SimEventKind.OrderClosed, -1, o.CustomerId, cue: CueDelivered, value: o.Id));
      return new DealResult(now > o.DueAt ? DealOutcome.DeliveredLate : DealOutcome.Delivered, o.Id, o.CustomerId, pay, o.Packs);
    }

    /// <summary>True when the state could have come from these rules (for the save validator).</summary>
    public static bool IsValid(CustomersState s, OrderRules r)
    {
      if (s == null || s.Orders == null || s.Rep < 0) return false;
      var ids = new HashSet<int>();
      var perCustomer = new Dictionary<string, int>(StringComparer.Ordinal);
      foreach (var o in s.Orders)
      {
        if (o == null || o.CustomerId == null || o.DropId == null || o.Packs < 1 || o.MinMix < 0) return false;
        if (o.DueAt < o.PlacedAt || o.ExpiresAt < o.DueAt || !ids.Add(o.Id)) return false;
        perCustomer.TryGetValue(o.CustomerId, out int c);
        perCustomer[o.CustomerId] = ++c;
        if (r != null && c > r.MaxOpenPerCustomer) return false;
      }
      if (r != null && s.Orders.Count > r.MaxOpenTotal) return false;
      return true;
    }
  }
}
