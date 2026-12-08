using System;
using System.Linq;
using NUnit.Framework;
using Snow.Sim.Story;
using Snow.Sim.Tests.Text;
using Snow.Sim.Text;

namespace Snow.Sim.Tests.Story
{
  public class JobBoardTests
  {
    static JobKind[] Kinds(LegacyRun run, JobInputs x = default) => run.Jobs(x).Select(j => j.Kind).ToArray();

    [Test]
    public void FreshGameIsBuyLaunderDebtLikeToday()
    {
      var run = LegacyRunTests.NewRun(out _);
      Assert.That(Kinds(run), Is.EqualTo(new[] { JobKind.Buy, JobKind.Launder, JobKind.Debt }));
      var jobs = run.Jobs(default);
      Assert.That(jobs[0].TargetId, Is.EqualTo("marco"));
      Assert.That(jobs[1].TargetId, Is.EqualTo("v1"));
      Assert.That(jobs[2].HasTarget, Is.False);
      Assert.That(jobs[2].TitleId, Is.EqualTo(LegacyText.JobDebtLater));
      Assert.That(jobs[2].Amount, Is.EqualTo(500));
      Assert.That(jobs[2].Day, Is.EqualTo(2));
      Assert.That(jobs[2].Cash, Is.EqualTo(400));
    }

    [Test]
    public void RaidOrdersPackDexInTodaysOrder()
    {
      var run = LegacyRunTests.NewRun(out _);
      run.Orders.State.Rep = 3;
      run.Orders.TrySpawn(run.Clock, null);
      new Inventory(run.Player.Inventory).TryAddCans("street_cut", 12);
      var x = new JobInputs { RaidStashId = "motel", RaidAtMinute = 15 * 60, NearestVendId = "v3" };
      Assert.That(Kinds(run, x), Is.EqualTo(new[] { JobKind.Raid, JobKind.Order, JobKind.Pack, JobKind.HireDex, JobKind.Launder, JobKind.Debt }));
      var raid = run.Jobs(x)[0];
      Assert.That(raid.Hot && raid.HasTarget && raid.TargetId == "motel" && raid.TimeMinute == 900);
      Assert.That(run.Jobs(x)[4].TargetId, Is.EqualTo("v3"));
      x.DealerHired = true;
      Assert.That(Kinds(run, x), Does.Contain(JobKind.VisitDex).And.Not.Contain(JobKind.HireDex));
      x.DealerJailed = true;
      Assert.That(Kinds(run, x), Does.Not.Contain(JobKind.VisitDex).And.Not.Contain(JobKind.HireDex));
    }

    [Test]
    public void PackPointsAtTheCoolerOwnedGarage()
    {
      var run = LegacyRunTests.NewRun(out _);
      var garage = run.Game.World.FindStash(StashState.GarageId);
      garage.Owned = true;
      run.Game.World.FindStash(StashState.MotelId).Heat = 40;
      garage.LooseCans.Add(new CanStack { ProductId = "street_cut", Count = 12 });
      var pack = run.Jobs(default).First(j => j.Kind == JobKind.Pack);
      Assert.That(pack.TargetId, Is.EqualTo("garage"));
    }

    [Test]
    public void ActiveTargetFallsBackToTheFirstTargetedJobAndSelectNeedsATarget()
    {
      var run = LegacyRunTests.NewRun(out _);
      run.Jobs(default);
      Assert.That(run.ActiveTarget().Kind, Is.EqualTo(JobKind.Buy));
      Assert.That(run.State.ActiveJob, Is.EqualTo(JobKind.Buy));
      Assert.That(run.Board.Select(run.State, 2), Is.False, "debt has no target");
      Assert.That(run.Board.Select(run.State, 1), Is.True);
      Assert.That(run.ActiveTarget().Kind, Is.EqualTo(JobKind.Launder));
    }

    [Test]
    public void JobTextFormatsFromIdsAndArgs()
    {
      var run = LegacyRunTests.NewRun(out _);
      Order o = run.Orders.TrySpawn(run.Clock, null);
      var job = run.Jobs(default)[0];
      var table = LocTable.Parse(LocTestPaths.ReadEnJson());
      var args = job.FillArgs(new LocArgs());
      Assert.That(table.Format(job.TitleId, args), Does.Contain(o.CustomerId));
      Assert.That(table.Format(job.SubId, args), Does.Contain(o.DropId).And.Not.Contain("{"));
    }

    [Test]
    public void BuildingJobsEveryFrameAllocatesNothing()
    {
      var run = LegacyRunTests.NewRun(out _);
      run.Orders.State.Rep = 3;
      for (int i = 0; i < 3; i++) run.Orders.TrySpawn(run.Clock, null);
      new Inventory(run.Player.Inventory).TryAddCans("street_cut", 12);
      var x = new JobInputs { RaidStashId = "motel", RaidAtMinute = 900, DealerHired = true, DealerStock = 2, DealerBox = 70, NearestVendId = "v2" };
      var args = new LocArgs(8);
      for (int i = 0; i < 10; i++) { foreach (var j in run.Jobs(x)) j.FillArgs(args); run.ActiveTarget(); } // warm the pool

      // Measure twice: the first pass can include one-off runtime (JIT tiering) bytes.
      long allocated = 0;
      int n = 0;
      for (int pass = 0; pass < 2; pass++)
      {
        n = 0;
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int frame = 0; frame < 1000; frame++)
        {
          var jobs = run.Jobs(x);
          for (int i = 0; i < jobs.Count; i++) { jobs[i].FillArgs(args); n++; }
          run.ActiveTarget();
        }
        allocated = GC.GetAllocatedBytesForCurrentThread() - before;
      }
      Assert.That(n, Is.EqualTo(1000 * 8));
      Assert.That(allocated, Is.EqualTo(0), "Jobs() must not allocate per frame");
    }
  }
}
