// Snow.Sim story (W2-08, M1-04): the phone's job list and the compass target. Fills a pooled list in place,
// with string ids and typed args, so building it allocates nothing once the pool is warm (ARCHITECTURE §2
// rule 10). The legacy 7-day list (buy, hire Dex, launder, debt) is gone with the legacy run.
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

    /// <summary>Dex's spot id in the motel lot (the Runtime turns it into a position).</summary>
    public const string DexSpot = "dex";

    /// <summary>
    /// M1 job list (M1-04): the opening job first ("Meet Dex" after the opening texts, then "Sell the six-packs.
    /// Pay Dex back." while the opening tab is owed), then open regular orders. Pooled (allocation-free once warm).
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
