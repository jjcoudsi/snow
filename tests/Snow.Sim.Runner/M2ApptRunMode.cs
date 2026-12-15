// Runner mode "m2appt": M2a appointments balance run (docs/studio/wave8/M2A_APPOINTMENTS.md §4.9, §4.10, §8).
// Real defs with features.m2 flipped on in memory, plus five synthetic milestone-2 regulars (sx_*, shaped like §3.8:
// gus, lil_tony, dr_feld, mrs_pham, chad) so the book holds 8 regulars. A delivery bot (greedy or cautious) runs K game
// days per seed against OrderBoard/Regulars only: no street sales, no police, no supply cost, infinite stash.
// Travel is synthetic: each drop id hashes to a fixed point in a unit square, stash at the centre,
// travel = distance x --cross game minutes. Observations only; the doc compares them to the spec's targets.
// Usage: dotnet run --project tests/Snow.Sim.Runner -c Release -- m2appt [--seeds 125] [--first 1] [--days 14]
//          [--style greedy|cautious|all] [--book progression|full|all] [--trust 60] [--m1-trust 40]
//          [--cross 60] [--carry 6] [--quiet] [--price-m2-products]
// --price-m2-products flips products.json milestone-2 products (rock, fishscale) to enabled in memory so they are priced.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Snow.Sim.Runner
{
  public enum M2Style { Greedy, Cautious }
  public enum M2Book { Progression, Full }

  /// <summary>One run's observations.</summary>
  public sealed class M2Report
  {
    public M2Style Style; public M2Book Book; public ulong Seed; public int Days;
    public long Pay; public int Placed, OnTime, Late, Missed, Refused, Deliveries;
    public double OpenSum; public long OpenSamples, AtCapSamples; public int Cap;
    public readonly List<double> PeakLoadPerDay = new List<double>();
    public readonly List<double> MeanTrustEndOfDay = new List<double>();
    public readonly List<int> ActiveEndOfDay = new List<int>();
    public readonly List<long> PayPerDay = new List<long>();
    public readonly Dictionary<string, double> UnlockDay = new Dictionary<string, double>();
    public readonly Dictionary<string, int> FinalTrust = new Dictionary<string, int>();
    public int MaxCarried;
    public readonly Dictionary<string, long> PayBy = new Dictionary<string, long>();
  }

  /// <summary>Delivery bot over the appointments board. Greedy: fills the bag to the carry limit (order packs, then
  /// mix-4 spares), delivers the nearest covered order. Cautious: at most half the carry limit, only packs for orders
  /// opening within 3 game hours, delivers the earliest-due covered order.</summary>
  public sealed class M2ApptBot
  {
    public const string Stash = "__stash";
    readonly M2Style _style; readonly M2Book _book; readonly ulong _seed;
    readonly int _carry, _trust, _m1Trust; readonly double _cross;
    readonly GameDefs _defs;
    OrderBoard _board; Regulars _regs; EconomyRules _econ; Inventory _bag; Wallet _wallet;
    readonly EventQueue _events = new EventQueue();
    readonly List<SimEvent> _drain = new List<SimEvent>();

    public M2ApptBot(GameDefs defs, ulong seed, M2Style style, M2Book book, int carry, double crossMin, int trust, int m1Trust)
    { _defs = defs; _seed = seed; _style = style; _book = book; _carry = carry; _cross = crossMin; _trust = trust; _m1Trust = m1Trust; }

    static (double x, double y) Pos(string place)
    {
      if (place == null || place == Stash) return (0.5, 0.5);
      uint h = 2166136261;
      foreach (char c in place) { h ^= c; h *= 16777619; }
      return ((h & 0xFFFF) / 65535.0, ((h >> 16) & 0xFFFF) / 65535.0);
    }

    long Travel(string a, string b)
    {
      var p = Pos(a); var q = Pos(b);
      double d = Math.Sqrt((p.x - q.x) * (p.x - q.x) + (p.y - q.y) * (p.y - q.y));
      return (long)Math.Round(d * _cross) * GameClock.SecondsPerMinute;
    }

    /// <summary>Open orders the bag can cover, matched by due time, lowest sufficient mix first.</summary>
    HashSet<int> Covered(long now)
    {
      var pool = _bag.Items.Where(i => i.IsProduct).Select(i => (i.ProductId, i.Mix)).ToList();
      var set = new HashSet<int>();
      foreach (Order o in _board.Open.Where(o => o.ExpiresAt > now).OrderBy(o => o.DueAt))
      {
        var pick = pool.Select((it, ix) => (it, ix)).Where(z => z.it.ProductId == o.ProductId && z.it.Mix >= o.MinMix)
          .OrderBy(z => z.it.Mix).Take(o.Packs).ToList();
        if (pick.Count < o.Packs) continue;
        foreach (int ix in pick.Select(z => z.ix).OrderByDescending(i => i)) pool.RemoveAt(ix);
        set.Add(o.Id);
      }
      return set;
    }

    public M2Report Play(int days, IReadOnlyList<string> m1Ids, IReadOnlyList<string> sxIds)
    {
      var rules = RegularsRules.FromDefs(_defs);
      if (rules.Appointments == null) throw new InvalidOperationException("m2appt: features.m2 did not switch on Appointments");
      var rng = new SimRandom(_seed).Street;
      _regs = new Regulars(new RegularsState(), rules, rng);
      _econ = EconomyRules.FromDefs(_defs);
      _board = new OrderBoard(new CustomersState(), OrderRules.FromDefs(_defs), rng, new WorldState(), _regs) { Econ = _econ };
      _bag = new Inventory(new InventoryState { PackCapacity = _carry, LooseCanCapacity = 24 });
      _wallet = new Wallet(new WalletState { LimitsDay = 1 }, _econ);
      var rep = new M2Report { Style = _style, Book = _book, Seed = _seed, Days = days, Cap = rules.Appointments.MaxOpenTotal };

      long start = GameClock.AbsoluteSeconds(1, 6 * 60), end = GameClock.AbsoluteSeconds(days + 1, 6 * 60);
      foreach (string id in m1Ids) { _regs.Unlock(id, start); _regs.Get(id).Trust = _book == M2Book.Full ? _trust : _m1Trust; }
      if (_book == M2Book.Full)
        foreach (string id in sxIds) { _regs.Unlock(id, start); _regs.Get(id).Trust = _trust; }
      foreach (string id in sxIds) if (_regs.IsActive(id)) rep.UnlockDay[id] = 1.0;
      _events.Drain(_drain); _drain.Clear();

      var known = new Dictionary<int, Order>();
      var delivered = new HashSet<int>();
      var windows = new List<(long open, long due, int packs)>();
      string pos = Stash; long busyUntil = start; int? target = null;
      long payAtDayStart = 0; int dayIdx = 1;
      var spareProducts = rules.Regulars.Where(d => _regs.IsActive(d.Id) || sxIds.Contains(d.Id))
        .SelectMany(d => Enumerable.Repeat(d.ProductId, Math.Max(1, d.PacksMax))).Where(p => p != null).ToList();
      int spareRr = 0;
      int maxWaitMin = _style == M2Style.Greedy ? 30 : 60;
      int cautiousCarry = Math.Max(1, _carry / 2);

      for (long t = start; t < end; t += GameClock.SecondsPerMinute)
      {
        _board.Tick(60, GameClock.FromSave(t, 0), _events);
        _events.Drain(_drain); _drain.Clear();
        foreach (Order o in _board.Open)
          if (!known.ContainsKey(o.Id)) { known[o.Id] = o; rep.Placed++; windows.Add((o.OpenAt, o.DueAt, o.Packs)); }
        var openIds = new HashSet<int>(_board.Open.Select(o => o.Id));
        foreach (int id in known.Keys.ToList())
          if (!openIds.Contains(id)) { if (!delivered.Contains(id)) rep.Missed++; known.Remove(id); }
        rep.OpenSum += _board.Open.Count; rep.OpenSamples++;
        if (_board.Open.Count >= rep.Cap) rep.AtCapSamples++;
        foreach (string id in sxIds)
          if (!rep.UnlockDay.ContainsKey(id) && _regs.IsActive(id)) rep.UnlockDay[id] = 1.0 + (double)(t - start) / GameClock.SecondsPerDay;
        if ((t - start) % GameClock.SecondsPerDay == GameClock.SecondsPerDay - GameClock.SecondsPerMinute)
        {
          var act = rules.Regulars.Where(d => _regs.IsActive(d.Id)).Select(d => _regs.Get(d.Id).Trust).ToList();
          rep.MeanTrustEndOfDay.Add(act.Count > 0 ? act.Average() : 0); rep.ActiveEndOfDay.Add(act.Count);
          rep.PayPerDay.Add(rep.Pay - payAtDayStart); payAtDayStart = rep.Pay; dayIdx++;
        }
        if (t < busyUntil) continue;

        // 1. At the target drop: hand off, or wait for the window.
        if (target != null)
        {
          Order o = _board.Find(target.Value);
          if (o != null && o.DropId == pos)
          {
            if (t < o.OpenAt) { busyUntil = o.OpenAt; continue; }
            DealResult r = _board.Deliver(o.Id, _bag, _wallet, _econ, t, false, _events);
            _events.Drain(_drain); _drain.Clear();
            if (r.Ok)
            {
              delivered.Add(o.Id); rep.Deliveries++; rep.Pay += r.Pay;
              rep.PayBy[o.CustomerId] = (rep.PayBy.TryGetValue(o.CustomerId, out long pb) ? pb : 0) + r.Pay;
              if (r.Outcome == DealOutcome.DeliveredLate) rep.Late++; else rep.OnTime++;
            }
            else rep.Refused++;
            target = null; busyUntil = t + 2 * GameClock.SecondsPerMinute; continue;
          }
          target = null;
        }

        // 2. Pick the next covered order reachable before it expires.
        HashSet<int> cov = Covered(t);
        var cands = _board.Open.Where(o => cov.Contains(o.Id))
          .Select(o => (o, tr: Travel(pos, o.DropId)))
          .Where(z => t + z.tr < z.o.ExpiresAt && z.o.OpenAt <= t + z.tr + maxWaitMin * GameClock.SecondsPerMinute).ToList();
        if (cands.Count > 0)
        {
          var pick = _style == M2Style.Greedy ? cands.OrderBy(z => z.tr).First() : cands.OrderBy(z => z.o.DueAt).First();
          target = pick.o.Id; busyUntil = t + Math.Max(GameClock.SecondsPerMinute, pick.tr); pos = pick.o.DropId; continue;
        }

        // 3. Restock: go to the stash if uncovered orders exist (greedy also tops up spares).
        var uncovered = _board.Open.Where(o => !cov.Contains(o.Id) && o.ExpiresAt > t)
          .Where(o => _style == M2Style.Greedy || o.OpenAt <= t + 3 * 3600).OrderBy(o => o.DueAt).ToList();
        int limit = _style == M2Style.Greedy ? _carry : cautiousCarry;
        bool wantSpares = _style == M2Style.Greedy && _bag.PackCount < limit;
        if (pos != Stash)
        {
          if (uncovered.Count > 0 || (wantSpares && _bag.PackCount == 0)) { busyUntil = t + Math.Max(GameClock.SecondsPerMinute, Travel(pos, Stash)); pos = Stash; }
          continue;
        }
        bool loaded = false;
        if (uncovered.Count > 0)
        {
          // At the stash the bot repacks: everything back, then packs for every open order by due time, then spares.
          _bag.TakeUpTo(_ => true, _bag.PackCount, new List<PackItem>());
          uncovered = _board.Open.Where(o => o.ExpiresAt > t)
            .Where(o => _style == M2Style.Greedy || o.OpenAt <= t + 3 * 3600).OrderBy(o => o.DueAt).ToList();
        }
        foreach (Order o in uncovered)
        {
          if (_bag.PackCount + o.Packs > limit) continue;
          for (int i = 0; i < o.Packs; i++) _bag.TryAdd(new PackItem(o.ProductId, Math.Max(o.MinMix, 1)));
          loaded = true;
        }
        if (wantSpares && spareProducts.Count > 0)
          while (_bag.PackCount < limit) { _bag.TryAdd(new PackItem(spareProducts[spareRr++ % spareProducts.Count], 4)); loaded = true; }
        rep.MaxCarried = Math.Max(rep.MaxCarried, _bag.PackCount);
        if (loaded) busyUntil = t + 5 * GameClock.SecondsPerMinute;
      }

      // Peak load: per game day, the busiest 3-hour block (hourly starts) of placed packs / carry limit (§4.9).
      for (int d = 1; d <= days; d++)
      {
        double best = 0;
        for (int h = 0; h < 24; h++)
        {
          long b0 = GameClock.AbsoluteSeconds(d, h * 60), b1 = b0 + 3 * 3600;
          int packs = windows.Where(w => w.open < b1 && w.due > b0).Sum(w => w.packs);
          best = Math.Max(best, (double)packs / _carry);
        }
        rep.PeakLoadPerDay.Add(best);
      }
      foreach (RegularDef d in rules.Regulars) if (_regs.IsActive(d.Id)) rep.FinalTrust[d.Id] = _regs.Get(d.Id).Trust;
      return rep;
    }
  }

  public static class M2ApptRunMode
  {
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static readonly string[] M1Ids = { "skater_jo", "brenda", "old_walt" };
    static readonly string[] SxIds = { "sx_gus", "sx_tony", "sx_feld", "sx_pham", "sx_chad" };

    /// <summary>Synthetic milestone-2 regular, §3.8 numbers. Products use today's ids (rock = quick, fishscale = premium).</summary>
    static string Regular(string id, string product, int mix, int pMin, int pMax, string from, string to, int every, int offset,
      bool eveningBefore, string[] places, string referrer, int snitchy)
    {
      var sb = new StringBuilder();
      sb.Append("{\"id\":\"").Append(id).Append("\",\"milestone\":2,\"enabled\":true,\"favoriteProduct\":\"").Append(product)
        .Append("\",\"minMix\":").Append(mix).Append(",\"packsMin\":").Append(pMin).Append(",\"packsMax\":").Append(pMax)
        .Append(",\"windows\":[{\"from\":\"").Append(from).Append("\",\"to\":\"").Append(to).Append("\"}],")
        .Append(eveningBefore ? "\"orderTextAt\":\"evening_before\",\"orderTextTime\":\"20:00\"," : "\"orderTextAt\":\"window_start\",")
        .Append("\"places\":[").Append(string.Join(",", places.Select(p => "\"" + p + "\""))).Append("],\"snitchy\":").Append(snitchy)
        .Append(",\"unlock\":{\"rule\":\"referral\",\"from\":\"").Append(referrer).Append("\"}")
        .Append(",\"schedule\":[{\"from\":\"").Append(from).Append("\",\"to\":\"").Append(to).Append("\",\"everyDays\":").Append(every)
        .Append(",\"dayOffset\":").Append(offset).Append("}]}");
      return sb.ToString();
    }

    static IEnumerable<string> Roster() => new[]
    {
      Regular("sx_gus", "rock", 1, 2, 3, "07:00", "09:00", 1, 0, false, new[] { "pier_bait_shack" }, "brenda", 0),
      Regular("sx_tony", "rock", 1, 1, 3, "11:00", "15:00", 1, 0, false, new[] { "seaview_steps", "garage_alley" }, "skater_jo", 1),
      Regular("sx_feld", "fishscale", 2, 1, 2, "12:00", "13:00", 2, 0, true, new[] { "palm_apts_lobby" }, "sx_pham", 0),
      Regular("sx_pham", "beach_powder", 4, 2, 2, "15:00", "16:00", 2, 1, true, new[] { "suds_back_door" }, "old_walt", 2),
      Regular("sx_chad", "fishscale", 3, 1, 2, "21:00", "23:30", 2, 1, false, new[] { "beach_huts" }, "sx_feld", 0),
    };

    /// <summary>Real data with features.m2 on and the synthetic roster prepended to customers.regulars (as M2Fixture).</summary>
    public static GameDefs LoadDefs(string dataDir, bool priceM2Products, out string error)
    {
      error = null; string err = null;
      string extra = string.Join(",", Roster());
      GameDefs defs = DefsLoader.Load(name =>
      {
        string p = Path.Combine(dataDir, name + ".json");
        if (!File.Exists(p)) return null;
        string text = File.ReadAllText(p);
        if (name == "tuning")
        {
          if (!text.Contains("\"m2\": false")) err = "tuning.json has no \"m2\": false";
          text = text.Replace("\"m2\": false", "\"m2\": true");
        }
        else if (name == "products" && priceM2Products)
        {
          // rock/fishscale (spec: quick/premium) are milestone 2, enabled false today, so EconomyRules prices them at $0.
          text = System.Text.RegularExpressions.Regex.Replace(text, "(\"milestone\":\\s*2,\\s*\"enabled\":\\s*)false", "${1}true");
        }
        else if (name == "customers")
        {
          const string key = "\"regulars\": [";
          int at = text.IndexOf(key, StringComparison.Ordinal);
          if (at < 0) { err = "customers.json has no regulars"; return text; }
          text = text.Substring(0, at + key.Length) + extra + "," + text.Substring(at + key.Length);
        }
        return text;
      });
      if (err != null) error = err;
      else if (!defs.Ok) error = string.Join("; ", defs.Errors);
      return defs;
    }

    public static int Run(string[] args)
    {
      int seeds = 125, days = 14, carry = 6, trust = 60, m1Trust = 40; ulong first = 1; double cross = 60; bool quiet = false, priceM2 = false;
      string styleArg = "all", bookArg = "all";
      for (int i = 1; i < args.Length; i++)
      {
        string a = args[i]; bool has = i + 1 < args.Length;
        if (a == "--seeds" && has) seeds = int.Parse(args[++i], Inv);
        else if (a == "--first" && has) first = ulong.Parse(args[++i], Inv);
        else if (a == "--days" && has) days = int.Parse(args[++i], Inv);
        else if (a == "--carry" && has) carry = int.Parse(args[++i], Inv);
        else if (a == "--trust" && has) trust = int.Parse(args[++i], Inv);
        else if (a == "--m1-trust" && has) m1Trust = int.Parse(args[++i], Inv);
        else if (a == "--cross" && has) cross = double.Parse(args[++i], Inv);
        else if (a == "--style" && has) styleArg = args[++i].ToLowerInvariant();
        else if (a == "--book" && has) bookArg = args[++i].ToLowerInvariant();
        else if (a == "--quiet") quiet = true;
        else if (a == "--price-m2-products") priceM2 = true;
      }
      string dataDir = FindDataDir();
      if (dataDir == null) { Console.Error.WriteLine("m2appt: Assets/SNOW/Resources/Data not found"); return 2; }
      GameDefs defs = LoadDefs(dataDir, priceM2, out string error);
      if (error != null) { Console.Error.WriteLine("m2appt: " + error); return 2; }

      var styles = styleArg == "all" ? new[] { M2Style.Greedy, M2Style.Cautious } : new[] { (M2Style)Enum.Parse(typeof(M2Style), styleArg, true) };
      var books = bookArg == "all" ? new[] { M2Book.Full, M2Book.Progression } : new[] { (M2Book)Enum.Parse(typeof(M2Book), bookArg, true) };
      double realMinPerDay = GameClock.DefaultRealSecondsPerDay / 60.0;
      Console.WriteLine(string.Format(Inv, "m2appt: {0} seeds x {1} days, carry {2}, cross {3} game min, full-book trust {4}, progression M1 trust {5}; real min/game day {6}; m2 products priced {7}",
        seeds, days, carry, cross, trust, m1Trust, realMinPerDay, priceM2));
      int total = 0;
      foreach (M2Book book in books)
        foreach (M2Style style in styles)
        {
          var reps = new List<M2Report>();
          for (int k = 0; k < seeds; k++)
          {
            M2Report r = new M2ApptBot(defs, first + (ulong)k, style, book, carry, cross, trust, m1Trust).Play(days, M1Ids, SxIds);
            reps.Add(r);
            if (!quiet) Console.WriteLine(string.Format(Inv, "  {0}/{1} seed {2}: pay {3} placed {4} on {5} late {6} missed {7}", book, style, r.Seed, r.Pay, r.Placed, r.OnTime, r.Late, r.Missed));
          }
          total += reps.Count;
          Summary(book, style, reps, days, carry, realMinPerDay);
        }
      Console.WriteLine("m2appt: " + total + " runs done");
      return 0;
    }

    static void Summary(M2Book book, M2Style style, List<M2Report> reps, int days, int carry, double realMinPerDay)
    {
      Console.WriteLine(string.Format(Inv, "== m2appt [{0} / {1}] n={2}", book, style, reps.Count));
      int half = days / 2;
      Console.WriteLine("  order $/real-min (all days)     " + Stat(reps.Select(r => r.Pay / (days * realMinPerDay))));
      Console.WriteLine("  order $/real-min (days " + (half + 1) + "-" + days + ")     " + Stat(reps.Select(r => r.PayPerDay.Skip(half).Sum() / ((days - half) * realMinPerDay))));
      Console.WriteLine("  order $/game-day (all days)     " + Stat(reps.Select(r => (double)r.Pay / days), true));
      Console.WriteLine("  order $/game-minute (all days)  " + Stat(reps.Select(r => r.Pay / (days * 1440.0))));
      double placed = reps.Sum(r => r.Placed), res = reps.Sum(r => r.OnTime + r.Late + r.Missed);
      Console.WriteLine(string.Format(Inv, "  orders/run {0:0.0}; resolved: on time {1:0.0}%  late {2:0.0}%  missed {3:0.0}%  refused handoffs {4}",
        placed / reps.Count, 100 * reps.Sum(r => r.OnTime) / res, 100 * reps.Sum(r => r.Late) / res, 100 * reps.Sum(r => r.Missed) / res, reps.Sum(r => r.Refused)));
      Console.WriteLine(string.Format(Inv, "  open orders: mean {0:0.00} vs cap {1}; minutes at cap {2:0.0}%; max carried {3}",
        reps.Sum(r => r.OpenSum) / reps.Sum(r => r.OpenSamples), reps[0].Cap, 100.0 * reps.Sum(r => r.AtCapSamples) / reps.Sum(r => r.OpenSamples), reps.Max(r => r.MaxCarried)));
      var peaks = reps.SelectMany(r => r.PeakLoadPerDay).ToList();
      var peaksLate = reps.SelectMany(r => r.PeakLoadPerDay.Skip(half)).ToList();
      Console.WriteLine("  peak 3h load / carry, per day   " + Stat(peaks) + string.Format(Inv, "  <1.2 {0:0.0}%  in [1.2,1.8] {1:0.0}%  >1.8 {2:0.0}%",
        Pct(peaks, p => p < 1.2), Pct(peaks, p => p >= 1.2 && p <= 1.8), Pct(peaks, p => p > 1.8)));
      Console.WriteLine("  peak load, days " + (half + 1) + "-" + days + "          " + Stat(peaksLate) + string.Format(Inv, "  in [1.2,1.8] {0:0.0}%", Pct(peaksLate, p => p >= 1.2 && p <= 1.8)));
      var sb = new StringBuilder("  mean trust end of day (median of runs) / active regulars:");
      for (int d = 0; d < days; d++)
      {
        int dd = d;
        var tr = reps.Where(r => r.MeanTrustEndOfDay.Count > dd).Select(r => r.MeanTrustEndOfDay[dd]).OrderBy(x => x).ToList();
        var ac = reps.Where(r => r.ActiveEndOfDay.Count > dd).Select(r => (double)r.ActiveEndOfDay[dd]).OrderBy(x => x).ToList();
        if (tr.Count > 0) sb.Append(string.Format(Inv, " d{0} {1:0}/{2:0}", d + 1, Q(tr, 0.5), Q(ac, 0.5)));
      }
      Console.WriteLine(sb.ToString());
      foreach (string id in SxIds)
      {
        var u = reps.Where(r => r.UnlockDay.ContainsKey(id)).Select(r => r.UnlockDay[id]).ToList();
        Console.WriteLine(string.Format(Inv, "  referral {0,-8} unlocked {1,5:0.0}%  game day {2}", id, 100.0 * u.Count / reps.Count, Stat(u)));
      }
      var ft = reps.SelectMany(r => r.FinalTrust).GroupBy(kv => kv.Key)
        .Select(g => string.Format(Inv, "{0} {1:0}", g.Key, Q(g.Select(kv => (double)kv.Value).OrderBy(x => x).ToList(), 0.5)));
      Console.WriteLine("  final trust (median): " + string.Join(", ", ft));
      var pb = reps.SelectMany(r => r.PayBy).GroupBy(kv => kv.Key)
        .Select(g => string.Format(Inv, "{0} {1:0}", g.Key, g.Sum(kv => (double)kv.Value) / reps.Count / days));
      Console.WriteLine("  order $/game-day by regular (mean): " + string.Join(", ", pb));
    }

    static double Pct(List<double> v, Func<double, bool> f) => v.Count == 0 ? 0 : 100.0 * v.Count(f) / v.Count;

    static string Stat(IEnumerable<double> src, bool money = false)
    {
      var v = src.OrderBy(x => x).ToList();
      if (v.Count == 0) return "n/a";
      string f = money ? "0" : "0.00";
      return string.Format(Inv, "mean {0} | p10 {1} median {2} p90 {3} (min {4} max {5})", v.Average().ToString(f, Inv),
        Q(v, 0.10).ToString(f, Inv), Q(v, 0.5).ToString(f, Inv), Q(v, 0.9).ToString(f, Inv), v[0].ToString(f, Inv), v[v.Count - 1].ToString(f, Inv));
    }

    static double Q(List<double> sorted, double q)
    {
      double pos = q * (sorted.Count - 1);
      int lo = (int)Math.Floor(pos), hi = Math.Min(sorted.Count - 1, lo + 1);
      return sorted[lo] + (sorted[hi] - sorted[lo]) * (pos - lo);
    }

    static string FindDataDir()
    {
      var d = new DirectoryInfo(AppContext.BaseDirectory);
      while (d != null)
      {
        string p = Path.Combine(d.FullName, "Assets", "SNOW", "Resources", "Data");
        if (Directory.Exists(p)) return p;
        d = d.Parent;
      }
      return null;
    }
  }
}
