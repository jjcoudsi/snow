// JobBoard over the M1 job list (BuildM1): the opening job, then open regular orders; compass selection;
// text from ids and args; no per-frame allocation. (The legacy 7-day list and its tests are gone.)
using System;
using NUnit.Framework;
using Snow.Sim.Story;
using Snow.Sim.Tests.Text;
using Snow.Sim.Text;

namespace Snow.Sim.Tests.Story
{
  public class JobBoardTests
  {
    static OpeningScript Fronted()
    {
      var s = new OpeningScript();
      s.Opening.Start(s.Clock, s.Events);
      s.Play(12);
      s.Opening.TalkToDex(s.Events);
      Assert.That(s.Opening.FinishIntro(1, s.Dex, s.Bag, s.Clock, s.Events), Is.EqualTo(DexResult.Ok));
      return s;
    }

    static Order AddOrder(OpeningScript s, int id, string drop)
    {
      var o = new Order { Id = id, CustomerId = OpeningScript.Jo, DropId = drop, Packs = 1, MinMix = 2, ProductId = OpeningScript.SC,
        PlacedAt = s.Clock.TotalSeconds, DueAt = s.Clock.TotalSeconds + 3600, ExpiresAt = s.Clock.TotalSeconds + 7200 };
      s.Board.State.Orders.Add(o);
      return o;
    }

    [Test]
    public void MeetDexAfterTheOpeningTexts_ThenSellPayDex_ThenOrders()
    {
      var s = new OpeningScript();
      var board = new JobBoard();
      Assert.That(board.BuildM1(s.Opening, s.Dex.State, s.Board), Is.Empty, "nothing before the opening texts");
      s.Opening.Start(s.Clock, s.Events);
      s.Play(12);
      var jobs = board.BuildM1(s.Opening, s.Dex.State, s.Board);
      Assert.That(jobs.Count, Is.EqualTo(1));
      Assert.That(jobs[0].Kind, Is.EqualTo(JobKind.MeetDex));
      Assert.That(jobs[0].TargetId, Is.EqualTo(JobBoard.DexSpot));

      s.Opening.TalkToDex(s.Events);
      s.Opening.FinishIntro(1, s.Dex, s.Bag, s.Clock, s.Events);
      AddOrder(s, 7, "arcade");
      jobs = board.BuildM1(s.Opening, s.Dex.State, s.Board);
      Assert.That(jobs.Count, Is.EqualTo(2));
      Assert.That(jobs[0].Kind, Is.EqualTo(JobKind.SellPayDex));
      Assert.That(jobs[0].Amount, Is.EqualTo(s.Dex.State.Owed));
      Assert.That(jobs[1].Is(JobKind.Order, 7), Is.True);
      Assert.That(jobs[1].TargetId, Is.EqualTo("arcade"));
    }

    [Test]
    public void ActiveTargetFallsBackToTheFirstTargetedJob_AndSelectMovesIt()
    {
      var s = Fronted();
      AddOrder(s, 3, "diner");
      var board = new JobBoard();
      board.BuildM1(s.Opening, s.Dex.State, s.Board);
      Assert.That(board.ActiveTarget(s.Story).Kind, Is.EqualTo(JobKind.SellPayDex));
      Assert.That(board.Select(s.Story, 5), Is.False, "out of range");
      Assert.That(board.Select(s.Story, 1), Is.True);
      Assert.That(board.ActiveTarget(s.Story).Is(JobKind.Order, 3), Is.True);
    }

    [Test]
    public void JobTextFormatsFromIdsAndArgs()
    {
      var s = Fronted();
      Order o = AddOrder(s, 1, "arcade");
      var table = LocTable.Parse(LocTestPaths.ReadEnJson());
      var args = new LocArgs();
      foreach (var job in new JobBoard().BuildM1(s.Opening, s.Dex.State, s.Board))
      {
        job.FillArgs(args.Clear());
        Assert.That(table.Format(job.TitleId, args), Does.Not.Contain("{"), job.TitleId);
        Assert.That(table.Format(job.SubId, args), Does.Not.Contain("{"), job.SubId);
      }
    }

    [Test]
    public void BuildingJobsEveryFrameAllocatesNothing()
    {
      var s = Fronted();
      for (int i = 1; i <= 3; i++) AddOrder(s, i, "arcade");
      var board = new JobBoard();
      var args = new LocArgs(8);
      for (int i = 0; i < 10; i++) { foreach (var j in board.BuildM1(s.Opening, s.Dex.State, s.Board)) j.FillArgs(args); board.ActiveTarget(s.Story); }
      long allocated = 0; int n = 0;
      for (int pass = 0; pass < 2; pass++) // the first pass can include one-off JIT bytes
      {
        n = 0;
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int frame = 0; frame < 1000; frame++)
        {
          var jobs = board.BuildM1(s.Opening, s.Dex.State, s.Board);
          for (int i = 0; i < jobs.Count; i++) { jobs[i].FillArgs(args); n++; }
          board.ActiveTarget(s.Story);
        }
        allocated = GC.GetAllocatedBytesForCurrentThread() - before;
      }
      Assert.That(n, Is.EqualTo(1000 * 4));
      Assert.That(allocated, Is.EqualTo(0), "BuildM1 must not allocate per frame");
    }
  }
}
