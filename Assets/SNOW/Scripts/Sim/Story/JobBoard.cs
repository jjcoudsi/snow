// Snow.Sim story (W2-08): the phone's job list and the compass target. Ported from SnowGame.Jobs and
// SnowGame.ActiveTarget. Today's version built a new List<Job> plus new Job objects and strings every
// frame (twice: phone and compass); this one fills a pooled list in place, with string ids and typed
// args, so building it allocates nothing once the pool is warm (ARCHITECTURE §2 rule 10).
using System;
using System.Collections.Generic;
using Snow.Sim.Text;

namespace Snow.Sim.Story
{
  /// <summary>Kinds in today's list order. None = no job picked.</summary>
  public enum JobKind { None, Raid, Order, Buy, Pack, VisitDex, HireDex, Launder, Debt, MeetDex, SellPayDex }
  // Append only: StoryState.ActiveJob saves the number. MeetDex / SellPayDex are the M1 opening jobs (M1-04).

  /// <summary>
  /// One row of the job list. Reused between builds: read it, don't keep it. TargetId is a spot, stash or
  /// drop id the Runtime turns into a position. Text: TitleId + SubId formatted with <see cref="FillArgs"/>.
  /// </summary>
  public sealed class Job
  {
    public JobKind Kind;
    /// <summary>Order jobs: the order id.</summary>
    public int OrderId;
    public string TitleId, SubId;
    public string TargetId;
    public bool HasTarget, Hot;

    // Arg values (which ones are set depends on Kind).
    public string Name, Place, Product;
    public long Amount, Cash;
    public int Count, Mix, Day, TimeMinute;

    public bool Is(JobKind kind, int orderId) => Kind == kind && (kind != JobKind.Order || OrderId == orderId);

    internal void Clear()
    {
      Kind = JobKind.None; OrderId = 0; TitleId = SubId = TargetId = null; HasTarget = Hot = false;
      Name = Place = Product = null; Amount = Cash = 0; Count = Mix = Day = TimeMinute = 0;
    }

    /// <summary>Fills a reused LocArgs with every arg the title and sub use.</summary>
    public LocArgs FillArgs(LocArgs into)
    {
      into.Clear();
      switch (Kind)
      {
        case JobKind.Raid: into.Set("stash", Place).Set("time", TimeMinute); break;
        case JobKind.Order:
          into.Set("name", Name).Set("product", Product).Set("count", Count).Set("mix", Mix)
              .Set("place", Place).Set("time", TimeMinute);
          break;
        case JobKind.Buy: into.Set("amount", Amount); break;
        case JobKind.Pack: into.Set("stash", Place); break;
        case JobKind.VisitDex: into.Set("count", Count).Set("amount", Amount); break;
        case JobKind.HireDex: into.Set("amount", Amount); break;
        case JobKind.Debt: into.Set("amount", Amount).Set("day", Day).Set("time", TimeMinute).Set("cash", Cash); break;
        case JobKind.SellPayDex: into.Set("amount", Amount).Set("day", Day).Set("time", TimeMinute); break;
      }
      return into;
    }
  }

  /// <summary>What the job list needs that lives outside Sim/Story today (raids, dealer and the player's
  /// position live in W2-06 / the Runtime). Filled by the caller each build.</summary>
  public struct JobInputs
  {
    /// <summary>Stash id a raid is coming for; null = no raid.</summary>
    public string RaidStashId;
    /// <summary>Minute of day the raid hits.</summary>
    public int RaidAtMinute;
    public bool DealerHired, DealerJailed;
    public int DealerStock;
    public long DealerBox;
    /// <summary>Laundering machine nearest the player (Runtime: distance); null = the first machine.</summary>
    public string NearestVendId;
  }

  /// <summary>Builds the job list into a pooled list. One per player view.</summary>
  public sealed class JobBoard
  {
    readonly List<Job> _jobs = new List<Job>(16);
    readonly List<Job> _pool = new List<Job>(16);

    public IReadOnlyList<Job> Jobs => _jobs;
    public int Count => _jobs.Count;
    public Job this[int i] => _jobs[i];

    Job Next(JobKind kind, string titleId, string subId)
    {
      int i = _jobs.Count;
      if (i == _pool.Count) _pool.Add(new Job());
      Job j = _pool[i];
      j.Clear();
      j.Kind = kind; j.TitleId = titleId; j.SubId = subId;
      _jobs.Add(j);
      return j;
    }

    /// <summary>Today's Jobs(): raid, open orders, buy, pack, Dex, launder, debt, in that order.</summary>
    public IReadOnlyList<Job> Build(GameState game, int player, OrderBoard orders, LegacyRules rules, EconomyRules econ, in JobInputs x)
    {
      _jobs.Clear();
      if (game == null || rules == null || econ == null) return _jobs;
      PlayerState p = game.Player(player);
      if (p == null) return _jobs;
      int day = game.Clock != null ? game.Clock.Day : 1;

      // Bench: the garage if owned and cooler than the motel, else the motel.
      StashState motel = game.World.FindStash(StashState.MotelId), garage = game.World.FindStash(StashState.GarageId);
      StashState bench = garage != null && garage.Owned && motel != null && garage.Heat < motel.Heat ? garage : motel;

      if (x.RaidStashId != null)
      {
        var j = Next(JobKind.Raid, LegacyText.JobRaid, LegacyText.JobRaidSub);
        j.Place = x.RaidStashId; j.TimeMinute = x.RaidAtMinute; j.TargetId = x.RaidStashId; j.HasTarget = true; j.Hot = true;
      }

      if (orders != null)
      {
        List<Order> open = orders.State.Orders;
        for (int i = 0; i < open.Count; i++)
        {
          Order o = open[i];
          var j = Next(JobKind.Order, LegacyText.JobOrder, LegacyText.JobOrderSub);
          j.OrderId = o.Id; j.Name = o.CustomerId; j.Product = econ.ProductId; j.Count = o.Packs; j.Mix = o.MinMix;
          j.Place = o.DropId; j.TimeMinute = (int)(o.DueAt % GameClock.SecondsPerDay / GameClock.SecondsPerMinute);
          j.TargetId = o.DropId; j.HasTarget = true;
        }
      }

      InventoryState bag = p.Inventory;
      bool bagEmpty = bag.Packs.Count == 0 && bag.LooseCans.Count == 0;
      bool benchEmpty = bench == null || (bench.Packs.Count == 0 && bench.LooseCans.Count == 0);
      if (bagEmpty && benchEmpty)
      {
        var j = Next(JobKind.Buy, LegacyText.JobBuy, LegacyText.JobBuySub);
        j.Amount = rules.BrickPrice; j.TargetId = rules.SupplierSpot; j.HasTarget = true;
      }
      if (Stacks.Count(bag.LooseCans) > 0 || (bench != null && Stacks.Count(bench.LooseCans) > 0))
      {
        var j = Next(JobKind.Pack, LegacyText.JobPack, LegacyText.JobPackSub);
        j.Place = bench != null ? bench.Id : StashState.MotelId; j.TargetId = j.Place; j.HasTarget = true;
      }

      if (x.DealerHired && !x.DealerJailed)
      {
        var j = Next(JobKind.VisitDex, LegacyText.JobDex, LegacyText.JobDexSub);
        j.Count = x.DealerStock; j.Amount = x.DealerBox; j.TargetId = rules.DealerSpot; j.HasTarget = true;
      }
      else if (!x.DealerHired && (orders != null ? orders.Rep : 0) >= rules.DealerRep)
      {
        var j = Next(JobKind.HireDex, LegacyText.JobHireDex, LegacyText.JobHireDexSub);
        j.Amount = rules.DealerPrice; j.TargetId = rules.DealerSpot; j.HasTarget = true;
      }

      if (p.Wallet.Dirty > rules.LaunderJobOver)
      {
        var j = Next(JobKind.Launder, LegacyText.JobLaunder, LegacyText.JobLaunderSub);
        j.TargetId = x.NearestVendId ?? (econ.LaunderMachines.Count > 0 ? econ.LaunderMachines[0] : null);
        j.HasTarget = j.TargetId != null;
      }

      if (rules.NextDebt(day, out int nd, out long amt))
      {
        var j = Next(JobKind.Debt, nd == day ? LegacyText.JobDebtToday : LegacyText.JobDebtLater, LegacyText.JobDebtSub);
        j.Amount = amt; j.Day = nd; j.TimeMinute = rules.EndMinute;
        long dirty = p.Wallet.Dirty, clean = p.Wallet.Clean;
        j.Cash = dirty > long.MaxValue - clean ? long.MaxValue : dirty + clean;
      }
      return _jobs;
    }

    /// <summary>Dex's spot id in the motel lot (the Runtime turns it into a position).</summary>
    public const string DexSpot = "dex";

    /// <summary>
    /// M1 job list (M1-04): the opening job first ("Meet Dex" after the opening texts, then "Sell the six-packs.
    /// Pay Dex back." while the opening tab is owed), then open regular orders. Pooled like <see cref="Build"/>.
    /// </summary>
    public IReadOnlyList<Job> BuildM1(Opening opening, DexState dex, OrderBoard orders)
    {
      _jobs.Clear();
      if (opening != null && opening.Fired(Beat.OpeningTexts) && !opening.Fired(Beat.DexFront))
      {
        var j = Next(JobKind.MeetDex, "job.meetDex.title", "job.meetDex.sub");
        j.TargetId = DexSpot; j.HasTarget = true;
      }
      else if (dex != null && dex.FrontGiven && dex.Owed > 0)
      {
        var j = Next(JobKind.SellPayDex, "job.sellPayDex.title", "job.sellPayDex.sub");
        j.Amount = dex.Owed;
        j.Day = (int)(dex.DueAt / GameClock.SecondsPerDay) + 1;
        j.TimeMinute = (int)(dex.DueAt % GameClock.SecondsPerDay / GameClock.SecondsPerMinute);
        j.TargetId = DexSpot; j.HasTarget = true; j.Hot = dex.Late;
      }
      if (orders != null)
      {
        List<Order> open = orders.State.Orders;
        for (int i = 0; i < open.Count; i++)
        {
          Order o = open[i];
          var j = Next(JobKind.Order, "job.order.title", "job.order.sub");
          j.OrderId = o.Id; j.Name = o.CustomerId; j.Product = o.ProductId; j.Count = o.Packs; j.Mix = o.MinMix;
          j.Place = o.DropId; j.TimeMinute = (int)(o.DueAt % GameClock.SecondsPerDay / GameClock.SecondsPerMinute);
          j.TargetId = o.DropId; j.HasTarget = true;
        }
      }
      return _jobs;
    }

    /// <summary>Index of a job in the last build, or -1.</summary>
    public int IndexOf(JobKind kind, int orderId)
    {
      for (int i = 0; i < _jobs.Count; i++) if (_jobs[i].Is(kind, orderId)) return i;
      return -1;
    }

    /// <summary>Today's ActiveTarget over the last build: the picked job if it has a target, else the
    /// first job with a target (which becomes the pick). Null when no job has a target.</summary>
    public Job ActiveTarget(StoryState story)
    {
      if (story == null) return null;
      int i = IndexOf(story.ActiveJob, story.ActiveOrderId);
      // Today hire and visit share the id "dex": a picked Dex row stays picked when it changes kind.
      if (i < 0 && story.ActiveJob == JobKind.HireDex) i = IndexOf(JobKind.VisitDex, 0);
      else if (i < 0 && story.ActiveJob == JobKind.VisitDex) i = IndexOf(JobKind.HireDex, 0);
      if (i >= 0 && _jobs[i].HasTarget) { story.ActiveJob = _jobs[i].Kind; return _jobs[i]; }
      for (i = 0; i < _jobs.Count; i++)
      {
        if (!_jobs[i].HasTarget) continue;
        story.ActiveJob = _jobs[i].Kind;
        story.ActiveOrderId = _jobs[i].OrderId;
        return _jobs[i];
      }
      return null;
    }

    /// <summary>Phone: pick row <paramref name="index"/> of the last build. False if out of range or it has no target.</summary>
    public bool Select(StoryState story, int index)
    {
      if (story == null || index < 0 || index >= _jobs.Count || !_jobs[index].HasTarget) return false;
      story.ActiveJob = _jobs[index].Kind;
      story.ActiveOrderId = _jobs[index].OrderId;
      return true;
    }
  }
}
