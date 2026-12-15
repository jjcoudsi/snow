// Snow.Sim nav (M1-11): builds Bayview's SidewalkGraph from TownLayout.
//   Corners: a lattice of one walk line WalkOffset either side of every road (the south line is the beach
//   line), so the corner nodes sit just inside each kerb beside a crossing. M1's 4 x 3 grid gave 10 x 8 = 80;
//   the wave 6 grid (TownLayout: 8 x 7 roads) gives 16 x 14 = 224.
//   Edges run along the walk lines: corner to corner across a road (a crosswalk), and along a block
//   through mid-block nodes about every 12 m.
//   Pier: a foot node on the beach line at the pier lane, then three nodes up the west half of the deck.
using System;

namespace Snow.Sim.Nav
{
  /// <summary>The town graph's construction; use <see cref="SidewalkGraph.BuildTown"/>.</summary>
  public static class TownGraph
  {
    /// <summary>Corner lattice size.</summary>
    public const int LinesX = TownLayout.RoadXCount * 2, LinesZ = TownLayout.RoadZCount * 2;

    /// <summary>Corner node count (GAME_PLAN 9.6 "the 80 corner nodes" in M1; 224 since the wave 6 grid).</summary>
    public const int CornerCount = LinesX * LinesZ;

    /// <summary>x of walk line ix (0..LinesX-1), west to east.</summary>
    public static float LineX(int ix) => TownLayout.RoadX(ix / 2) + (ix % 2 == 0 ? -TownLayout.WalkOffset : TownLayout.WalkOffset);

    /// <summary>z of walk line iz (0..LinesZ-1), north to south; the last is the beach line.</summary>
    public static float LineZ(int iz) =>
      iz == LinesZ - 1 ? TownLayout.BeachLineZ : TownLayout.RoadZ(iz / 2) + (iz % 2 == 0 ? -TownLayout.WalkOffset : TownLayout.WalkOffset);

    /// <summary>Corner node id of lattice point (ix, iz) in the built graph (corners are added first).</summary>
    public static int Corner(int ix, int iz) => iz * LinesX + ix;

    public static SidewalkGraph Build()
    {
      var b = new SidewalkGraph.Builder();
      for (int iz = 0; iz < LinesZ; iz++)
        for (int ix = 0; ix < LinesX; ix++)
          b.AddNode(new V2(LineX(ix), LineZ(iz)), NavNodeKind.Corner);

      float roadZMin = TownLayout.RoadZ(0) - TownLayout.Road / 2f, roadZMax = TownLayout.RoadZ(TownLayout.RoadZCount - 1) + TownLayout.Road / 2f;
      float roadXMin = TownLayout.RoadX(0) - TownLayout.Road / 2f, roadXMax = TownLayout.RoadX(TownLayout.RoadXCount - 1) + TownLayout.Road / 2f;

      // east-west walk lines
      int pierFoot = -1;
      for (int iz = 0; iz < LinesZ; iz++)
      {
        float z = LineZ(iz);
        for (int ix = 0; ix + 1 < LinesX; ix++)
        {
          int a = Corner(ix, iz), c = Corner(ix + 1, iz);
          if (ix % 2 == 0) { b.AddEdge(a, c, z >= roadZMin && z <= roadZMax); continue; }
          float x0 = LineX(ix), x1 = LineX(ix + 1);
          if (iz == LinesZ - 1 && TownLayout.PierLaneX > x0 && TownLayout.PierLaneX < x1)
          {
            pierFoot = b.AddNode(new V2(TownLayout.PierLaneX, z), NavNodeKind.PierFoot);
            Chain(b, a, pierFoot);
            Chain(b, pierFoot, c);
          }
          else Chain(b, a, c);
        }
      }

      // north-south walk lines
      for (int ix = 0; ix < LinesX; ix++)
      {
        float x = LineX(ix);
        for (int iz = 0; iz + 1 < LinesZ; iz++)
        {
          int a = Corner(ix, iz), c = Corner(ix, iz + 1);
          if (iz % 2 == 0) b.AddEdge(a, c, x >= roadXMin && x <= roadXMax);
          else Chain(b, a, c);
        }
      }

      // the pier
      if (pierFoot >= 0)
      {
        int p1 = b.AddNode(new V2(TownLayout.PierLaneX, TownLayout.PierStartZ + 0.5f), NavNodeKind.Pier);
        int p2 = b.AddNode(new V2(TownLayout.PierLaneX, TownLayout.PierCentreZ), NavNodeKind.Pier);
        int p3 = b.AddNode(new V2(TownLayout.PierLaneX, TownLayout.PierEndZ - 1.5f), NavNodeKind.PierEnd);
        b.AddEdge(pierFoot, p1); b.AddEdge(p1, p2); b.AddEdge(p2, p3);
      }
      return b.Build();
    }

    /// <summary>Connects a to c in a straight run with mid-block nodes about every MidBlockSpacing metres.</summary>
    static void Chain(SidewalkGraph.Builder b, int a, int c)
    {
      V2 pa = b.PosOf(a), pc = b.PosOf(c);
      float len = (pc - pa).Length;
      int segs = Math.Max(1, (int)Math.Round(len / TownLayout.MidBlockSpacing, MidpointRounding.AwayFromZero));
      int prev = a;
      for (int s = 1; s < segs; s++)
      {
        float t = (float)s / segs;
        int mid = b.AddNode(new V2(pa.X + (pc.X - pa.X) * t, pa.Z + (pc.Z - pa.Z) * t), NavNodeKind.MidBlock);
        b.AddEdge(prev, mid);
        prev = mid;
      }
      b.AddEdge(prev, c);
    }
  }
}
