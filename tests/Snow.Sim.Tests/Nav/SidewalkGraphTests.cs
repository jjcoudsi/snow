// M1-11: the Sim sidewalk graph. Reachability, pier, shortest-path sanity, clearance from the
// town's buildings, and zero allocation per query after warm-up.
using System;
using System.Collections.Generic;
using NUnit.Framework;
using Snow.Sim.Nav;

namespace Snow.Sim.Tests.Nav
{
  public class SidewalkGraphTests
  {
    SidewalkGraph G;

    [SetUp]
    public void SetUp() { G = SidewalkGraph.BuildTown(); }

    // ---- shape -----------------------------------------------------------------------------------

    [Test]
    public void HasCornerLatticeAndMidBlockNodes()
    {
      int corners = 0, mids = 0;
      for (int i = 0; i < G.NodeCount; i++)
      {
        if (G.Kind(i) == NavNodeKind.Corner) corners++;
        if (G.Kind(i) == NavNodeKind.MidBlock) mids++;
      }
      // M1's 4 x 3 grid had 10 x 8 = 80 corners; the wave 6 grid (8 x 7 roads) has 16 x 14 = 224
      Assert.That(corners, Is.EqualTo(224));
      Assert.That(TownGraph.CornerCount, Is.EqualTo(224));
      Assert.That(mids, Is.GreaterThan(224), "mid-block nodes every ~12 m");
    }

    [Test]
    public void CornerIdsMatchLattice()
    {
      for (int iz = 0; iz < TownGraph.LinesZ; iz++)
        for (int ix = 0; ix < TownGraph.LinesX; ix++)
        {
          var p = G.Pos(TownGraph.Corner(ix, iz));
          Assert.That(p.X, Is.EqualTo(TownGraph.LineX(ix)));
          Assert.That(p.Z, Is.EqualTo(TownGraph.LineZ(iz)));
        }
    }

    [Test]
    public void EdgesAreAxisAlignedOrPierAndAtMost15m()
    {
      for (int n = 0; n < G.NodeCount; n++)
        for (int k = 0; k < G.Degree(n); k++)
        {
          var a = G.Pos(n); var b = G.Pos(G.Neighbor(n, k));
          bool axis = Math.Abs(a.X - b.X) < 1e-4f || Math.Abs(a.Z - b.Z) < 1e-4f;
          Assert.That(axis, Is.True, $"edge {n}->{G.Neighbor(n, k)} not axis-aligned");
          Assert.That(G.EdgeLength(n, k), Is.InRange(5f, 15f), $"edge {n}->{G.Neighbor(n, k)} length");
          Assert.That(G.Adjacent(G.Neighbor(n, k), n), Is.True, "edges are undirected");
        }
    }

    [Test]
    public void CrosswalksOnlyAtCornersAndOnlyOverRoads()
    {
      int crossings = 0;
      for (int n = 0; n < G.NodeCount; n++)
        for (int k = 0; k < G.Degree(n); k++)
          if (G.IsCrossing(n, k))
          {
            crossings++;
            int m = G.Neighbor(n, k);
            Assert.That(G.Kind(n), Is.EqualTo(NavNodeKind.Corner));
            Assert.That(G.Kind(m), Is.EqualTo(NavNodeKind.Corner));
            var mid = (G.Pos(n) + G.Pos(m)) * 0.5f;
            Assert.That(OnRoad(mid), Is.True, $"crossing midpoint {mid} is not on a road");
          }
      Assert.That(crossings, Is.GreaterThan(0));
    }

    // ---- reachability ----------------------------------------------------------------------------

    [Test]
    public void EveryNodeReachableFromEveryCorner()
    {
      for (int i = 0; i < TownGraph.CornerCount; i++)
        Assert.That(G.ReachableCount(i), Is.EqualTo(G.NodeCount), $"from corner {i}");
      for (int i = 0; i < G.NodeCount; i++)
        Assert.That(G.Degree(i), Is.GreaterThan(0), $"node {i} isolated");
    }

    [Test]
    public void PierIsReachableAndOnTheDeck()
    {
      int end = G.FirstOfKind(NavNodeKind.PierEnd), foot = G.FirstOfKind(NavNodeKind.PierFoot);
      Assert.That(end, Is.GreaterThanOrEqualTo(0));
      Assert.That(foot, Is.GreaterThanOrEqualTo(0));
      var e = G.Pos(end);
      Assert.That(e.X - TownLayout.AgentRadius, Is.GreaterThan(TownLayout.PierX - TownLayout.PierWidth / 2f));
      Assert.That(e.X + TownLayout.AgentRadius, Is.LessThan(TownLayout.PierX + TownLayout.PierWidth / 2f));
      Assert.That(e.Z, Is.InRange(TownLayout.PierStartZ, TownLayout.PierEndZ - TownLayout.AgentRadius));
      for (int i = 0; i < G.NodeCount; i++)
        if (G.Kind(i) == NavNodeKind.Pier) Assert.That(G.Pos(i).Z, Is.InRange(TownLayout.PierStartZ, TownLayout.PierEndZ));

      // from the motel corner (north-west) to the pier end
      var path = new List<int>();
      Assert.That(G.FindPath(TownGraph.Corner(0, 0), end, path), Is.True);
      Assert.That(path[path.Count - 1], Is.EqualTo(end));
      Assert.That(path, Does.Contain(foot), "the only way onto the pier is from its foot");
    }

    // ---- paths -----------------------------------------------------------------------------------

    [Test]
    public void PathsAreConnectedAndMatchDijkstraForAllPairs()
    {
      var path = new List<int>();
      int n = G.NodeCount;
      for (int s = 0; s < n; s++)
      {
        var dist = Dijkstra(s);
        for (int t = 0; t < n; t++)
        {
          Assert.That(G.FindPath(s, t, path), Is.True, $"{s}->{t}");
          Assert.That(path[0], Is.EqualTo(s));
          Assert.That(path[path.Count - 1], Is.EqualTo(t));
          for (int i = 1; i < path.Count; i++) Assert.That(G.Adjacent(path[i - 1], path[i]), Is.True);
          float len = G.PathLength(path);
          Assert.That(len, Is.EqualTo(dist[t]).Within(1e-2f), $"{s}->{t} not shortest");
          Assert.That(len + 1e-3f, Is.GreaterThanOrEqualTo((G.Pos(s) - G.Pos(t)).Length), "shorter than straight line");
        }
      }
    }

    [Test]
    public void GridPathsAreManhattan()
    {
      // on the lattice every edge is axis-aligned, so corner-to-corner shortest = |dx| + |dz|
      var path = new List<int>();
      int a = TownGraph.Corner(0, 0), b = TownGraph.Corner(TownGraph.LinesX - 1, TownGraph.LinesZ - 1);
      Assert.That(G.FindPath(a, b, path), Is.True);
      var d = G.Pos(b) - G.Pos(a);
      Assert.That(G.PathLength(path), Is.EqualTo(Math.Abs(d.X) + Math.Abs(d.Z)).Within(1e-2f));
    }

    [Test]
    public void SelfAndOutOfRangeQueries()
    {
      var path = new List<int> { 99 };
      Assert.That(G.FindPath(5, 5, path), Is.True);
      Assert.That(path, Is.EqualTo(new[] { 5 }));
      Assert.That(G.FindPath(-1, 5, path), Is.False);
      Assert.That(path, Is.Empty);
      Assert.That(G.FindPath(0, G.NodeCount, path), Is.False);
      Assert.That(G.ReachableCount(-3), Is.EqualTo(0));
    }

    [Test]
    public void DisconnectedGraphReportsNoPath()
    {
      var b = new SidewalkGraph.Builder();
      int a0 = b.AddNode(new V2(0, 0), NavNodeKind.Corner), a1 = b.AddNode(new V2(10, 0), NavNodeKind.Corner);
      int c0 = b.AddNode(new V2(0, 50), NavNodeKind.Corner);
      b.AddEdge(a0, a1); b.AddEdge(a0, a1); b.AddEdge(a1, a1);
      var g = b.Build();
      Assert.That(g.EdgeCount, Is.EqualTo(1), "duplicate and self edges ignored");
      var path = new List<int>();
      Assert.That(g.FindPath(a0, c0, path), Is.False);
      Assert.That(path, Is.Empty);
      Assert.That(g.ReachableCount(a0), Is.EqualTo(2));
      Assert.That(g.PatrolStep(c0, -1, new SimRandom(1).Police), Is.EqualTo(-1));
    }

    // ---- point queries ---------------------------------------------------------------------------

    [Test]
    public void NearestAndNodesWithin()
    {
      for (int i = 0; i < G.NodeCount; i++)
        Assert.That(G.Nearest(G.Pos(i) + new V2(0.2f, -0.1f)), Is.EqualTo(i));
      var list = new List<int>();
      var lkp = G.Pos(TownGraph.Corner(4, 4));
      G.NodesWithin(lkp, 25f, list);
      Assert.That(list, Does.Contain(TownGraph.Corner(4, 4)));
      foreach (int i in list) Assert.That((G.Pos(i) - lkp).Length, Is.LessThanOrEqualTo(25f));
      int expected = 0;
      for (int i = 0; i < G.NodeCount; i++) if ((G.Pos(i) - lkp).Length <= 25f) expected++;
      Assert.That(list.Count, Is.EqualTo(expected));
    }

    [Test]
    public void PatrolStepAvoidsUTurnsAndIsSeeded()
    {
      var r1 = new SimRandom(42).Police; var r2 = new SimRandom(42).Police;
      int prev = -1, cur = TownGraph.Corner(3, 3), prev2 = -1, cur2 = cur;
      for (int i = 0; i < 500; i++)
      {
        int next = G.PatrolStep(cur, prev, r1);
        Assert.That(G.Adjacent(cur, next), Is.True);
        if (G.Degree(cur) > 1) Assert.That(next, Is.Not.EqualTo(prev), "U-turn on a non-dead-end");
        prev = cur; cur = next;
        int n2 = G.PatrolStep(cur2, prev2, r2); prev2 = cur2; cur2 = n2;
        Assert.That(cur2, Is.EqualTo(cur), "same seed, same walk");
      }
    }

    // ---- clearance -------------------------------------------------------------------------------

    [Test]
    public void NodesAndEdgesKeepClearOfBuildingsAndStayInTown()
    {
      for (int n = 0; n < G.NodeCount; n++)
      {
        AssertClear(G.Pos(n), $"node {n}");
        for (int k = 0; k < G.Degree(n); k++)
        {
          var a = G.Pos(n); var b = G.Pos(G.Neighbor(n, k));
          for (int s = 1; s < 8; s++) AssertClear(a + (b - a) * (s / 8f), $"edge {n}->{G.Neighbor(n, k)}");
        }
      }
    }

    // ---- allocation ------------------------------------------------------------------------------

    [Test]
    public void QueriesDoNotAllocateAfterWarmUp()
    {
      var path = new List<int>(256); var near = new List<int>(256); var rng = new SimRandom(7).Police;
      int n = G.NodeCount;
      void Work(int i)
      {
        int s = (i * 37) % n, t = (i * 91 + 13) % n;
        G.FindPath(s, t, path);
        G.PathLength(path);
        G.Nearest(G.Pos(t));
        G.NodesWithin(G.Pos(s), 35f, near);
        G.PatrolStep(s, t, rng);
        if (i % 50 == 0) G.ReachableCount(s);
      }
      for (int i = 0; i < 3000; i++) Work(i);
      long best = long.MaxValue;
      for (int run = 0; run < 5; run++)
      {
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 2000; i++) Work(i);
        long used = GC.GetAllocatedBytesForCurrentThread() - before;
        if (used < best) best = used;
      }
      Assert.That(best, Is.LessThan(1024), "graph queries allocate per call");
    }

    // ---- helpers ---------------------------------------------------------------------------------

    static bool OnRoad(V2 p)
    {
      float h = TownLayout.Road / 2f;
      float xMin = TownLayout.RoadX(0) - h, xMax = TownLayout.RoadX(TownLayout.RoadXCount - 1) + h;
      float zMin = TownLayout.RoadZ(0) - h, zMax = TownLayout.RoadZ(TownLayout.RoadZCount - 1) + h;
      if (p.X < xMin || p.X > xMax || p.Z < zMin || p.Z > zMax) return false;
      for (int i = 0; i < TownLayout.RoadXCount; i++) if (Math.Abs(p.X - TownLayout.RoadX(i)) <= h) return true;
      for (int j = 0; j < TownLayout.RoadZCount; j++) if (Math.Abs(p.Z - TownLayout.RoadZ(j)) <= h) return true;
      return false;
    }

    static void AssertClear(V2 p, string what)
    {
      float r = TownLayout.AgentRadius;
      // inside the invisible town walls (Town.Build: TownLayout.MinX..MaxX, MinZ..; M1 was x -12..196, z -12..);
      // the sea starts at Shore + 2
      Assert.That(p.X, Is.InRange(TownLayout.MinX + r, TownLayout.MaxX - r), what + " x");
      Assert.That(p.Z, Is.GreaterThan(TownLayout.MinZ + r), what + " z");
      bool onPier = Math.Abs(p.X - TownLayout.PierX) < TownLayout.PierWidth / 2f - r;
      if (!onPier) Assert.That(p.Z, Is.LessThan(TownLayout.Shore + 2f - r), what + " in the sea");
      else Assert.That(p.Z, Is.LessThan(TownLayout.PierEndZ - r), what + " off the pier end");
      for (int i = 0; i < TownLayout.RoadXCount - 1; i++)
        for (int j = 0; j < TownLayout.RoadZCount - 1; j++)
        {
          if (!TownLayout.HasBuilding(i, j)) continue;
          TownLayout.BlockRect(i, j, out float x0, out float z0, out float x1, out float z1);
          float m = TownLayout.BuildingInset - r;
          bool inside = p.X > x0 + m && p.X < x1 - m && p.Z > z0 + m && p.Z < z1 - m;
          Assert.That(inside, Is.False, $"{what} at {p} hits the building in block ({i},{j})");
        }
    }

    float[] Dijkstra(int s)
    {
      int n = G.NodeCount;
      var d = new float[n]; var done = new bool[n];
      for (int i = 0; i < n; i++) d[i] = float.PositiveInfinity;
      d[s] = 0;
      for (int it = 0; it < n; it++)
      {
        int u = -1;
        for (int i = 0; i < n; i++) if (!done[i] && (u < 0 || d[i] < d[u])) u = i;
        if (u < 0 || float.IsPositiveInfinity(d[u])) break;
        done[u] = true;
        for (int k = 0; k < G.Degree(u); k++)
        {
          int v = G.Neighbor(u, k); float nd = d[u] + G.EdgeLength(u, k);
          if (nd < d[v]) d[v] = nd;
        }
      }
      return d;
    }
  }
}
