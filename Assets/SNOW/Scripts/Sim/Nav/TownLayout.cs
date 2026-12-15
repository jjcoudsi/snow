// Snow.Sim nav (M1-11): the town's street grid as plain numbers, shared by Town.cs (which builds the
// world from them) and SidewalkGraph (which walks it). Metres, Sim x/z = world x/z (GameContext.ToSim
// is the identity). The beach is +z. Constants only: no game state lives here.
namespace Snow.Sim.Nav
{
  /// <summary>Street grid, sidewalk walk lines and the pier, as Town.cs builds them.</summary>
  public static class TownLayout
  {
    /// <summary>Road width (kerb to kerb) and sidewalk width, as Town.ROAD / Town.SIDE.</summary>
    public const float Road = 9f, Side = 3.5f;

    // ---- the grid (wave 6 "bigger Bayview": docs/studio/wave6/BIGGER_TOWN.md) -----------------------
    // GAME_PLAN 3: "grow the grid later; never rebuild it". The M1 core (roads x 0..184, z 0..120) is unchanged;
    // the grid grew one column west (Palm Strip, road x -46), two columns east (Gull Point, roads x 230, 276) and
    // three rows north (Old Side, roads z -40, -80, -120). Indices below are FULL-grid indices: the core's road
    // i (0..4) is full road i + CoreI0, its road j (0..3) is full road j + CoreJ0. The beach stays at +z.

    /// <summary>Number of north-south roads (x centres) and east-west roads (z centres) in the full grid.</summary>
    public const int RoadXCount = 8, RoadZCount = 7;

    /// <summary>Full-grid index of the M1 core's first road: core road i is full road i + CoreI0 (x), j + CoreJ0 (z).</summary>
    public const int CoreI0 = 1, CoreJ0 = 3;

    /// <summary>The M1 core grid: 5 north-south and 4 east-west roads (Town.RX / Town.RZ, GAME_PLAN 3's 4 x 3 blocks).</summary>
    public const int CoreRoadXCount = 5, CoreRoadZCount = 4;

    /// <summary>Block pitch: road centre to road centre.</summary>
    public const float PitchX = 46f, PitchZ = 40f;

    /// <summary>Centre x of north-south road i (0..7): -46, 0, 46, 92, 138, 184, 230, 276.</summary>
    public static float RoadX(int i) => PitchX * (i - CoreI0);

    /// <summary>Centre z of east-west road j (0..6): -120, -80, -40, 0, 40, 80, 120.</summary>
    public static float RoadZ(int j) => PitchZ * (j - CoreJ0);

    /// <summary>Fresh copies of the full grid (Town.GX / Town.GZ).</summary>
    public static float[] RoadXs() { var a = new float[RoadXCount]; for (int i = 0; i < a.Length; i++) a[i] = RoadX(i); return a; }
    public static float[] RoadZs() { var a = new float[RoadZCount]; for (int j = 0; j < a.Length; j++) a[j] = RoadZ(j); return a; }

    /// <summary>Fresh copies of the M1 core grid for Town.RX / Town.RZ: 0, 46, 92, 138, 184 and 0, 40, 80, 120
    /// (every M1 placement indexes these; callers may not share a mutable array).</summary>
    public static float[] CoreRoadXs() { var a = new float[CoreRoadXCount]; for (int i = 0; i < a.Length; i++) a[i] = RoadX(i + CoreI0); return a; }
    public static float[] CoreRoadZs() { var a = new float[CoreRoadZCount]; for (int j = 0; j < a.Length; j++) a[j] = RoadZ(j + CoreJ0); return a; }

    /// <summary>Blocks in the full grid: columns (x) and rows (z).</summary>
    public const int BlockCols = RoadXCount - 1, BlockRows = RoadZCount - 1;

    /// <summary>The invisible edge walls stand this far outside the outer road centres (as M1: road 0 at 0, wall at -12).</summary>
    public const float EdgeMargin = 12f;

    /// <summary>Walkable rectangle inside the edge walls (the beach side ends at the sea walls, z = Shore + 2).</summary>
    public static float MinX => RoadX(0) - EdgeMargin;
    public static float MaxX => RoadX(RoadXCount - 1) + EdgeMargin;
    public static float MinZ => RoadZ(0) - EdgeMargin;

    /// <summary>The waterline: 16 m south of the last road (Town.Shore).</summary>
    public static float Shore => RoadZ(RoadZCount - 1) + 16f;

    /// <summary>
    /// Walk lines sit this far inside the kerb: clear of the cars parked on the kerb edge (they reach
    /// 1.8 m in), the corner vending machines and the building walls (4.7 m in), for a 0.35 m agent.
    /// </summary>
    public const float WalkInset = 2.5f;

    /// <summary>Distance from a road centre to the walk lines either side of it.</summary>
    public const float WalkOffset = Road / 2f + WalkInset;

    /// <summary>The beach walk line: south of the lamps and the beach billboard, north of the palms and huts.</summary>
    public static float BeachLineZ => RoadZ(RoadZCount - 1) + 8f;

    /// <summary>Buildings stand this far inside their block's kerb (Town.MakeBuilding: SIDE + 1.2).</summary>
    public const float BuildingInset = Side + 1.2f;

    /// <summary>Agent radius the walk lines are cleared for (cops and walkers).</summary>
    public const float AgentRadius = 0.35f;

    // ---- the pier (Town.Build: an 8 x 16 m deck at x 120, centred 6 m past the shore, 0.4 m high;
    //      the sea walls leave exactly that 8 m gap from z = Shore + 2 to Shore + 14) ----------------

    public const float PierX = 120f, PierWidth = 8f, PierLength = 16f, PierDeckTop = 0.4f;
    public static float PierCentreZ => Shore + 6f;
    public static float PierStartZ => PierCentreZ - PierLength / 2f;
    public static float PierEndZ => PierCentreZ + PierLength / 2f;

    /// <summary>Cops and walkers use the west half of the deck: Marco stands on the centre line, his crates east of it.</summary>
    public const float PierLaneX = PierX - 1.5f;

    /// <summary>Spacing target for mid-block nodes (GAME_PLAN: "every ~12 m").</summary>
    public const float MidBlockSpacing = 12f;

    /// <summary>Block (i, j) kerb rectangle in FULL-grid indices, i 0..6, j 0..5 (the core's block (ci, cj) is
    /// (ci + CoreI0, cj + CoreJ0)): the sidewalk slab Town.GBlockRect returns.</summary>
    public static void BlockRect(int i, int j, out float x0, out float z0, out float x1, out float z1)
    {
      x0 = RoadX(i) + Road / 2f; z0 = RoadZ(j) + Road / 2f;
      x1 = RoadX(i + 1) - Road / 2f; z1 = RoadZ(j + 1) - Road / 2f;
    }

    /// <summary>True when block (i, j) (full grid) may hold solids inside its BuildingInset rectangle: every block but
    /// the two parks (Fountain Square, core (1, 1), and Gull Park in the Old Side). District lots keep every solid
    /// inside that rectangle, so the walk lines and the sidewalk ring stay clear (Town.Districts).</summary>
    public static bool HasBuilding(int i, int j) => !IsPark(i, j);

    /// <summary>The park blocks (full grid): Fountain Square and Gull Park.</summary>
    public static bool IsPark(int i, int j) => (i == CoreI0 + 1 && j == CoreJ0 + 1) || (i == GullParkI && j == GullParkJ);

    /// <summary>Gull Park, the Old Side's green (full-grid block).</summary>
    public const int GullParkI = 2, GullParkJ = 1;

    // ---- districts ---------------------------------------------------------------------------------

    /// <summary>District ids (GAME_PLAN 3). The four M1 saturation zones plus the wave 6 districts; see ZoneOf.</summary>
    public const string SunriseRow = "sunrise_row", FountainSquare = "fountain_square", Boardwalk = "boardwalk", DepotFlats = "depot_flats",
      OldSide = "old_side", GullPoint = "gull_point", PalmStrip = "palm_strip";

    /// <summary>The district at world (x, z). The core keeps M1's rules exactly (StreetController.ZoneAt before wave 6);
    /// west of road x 0 is Palm Strip, east of road x 184 is Gull Point, north of road z 0 is the Old Side.</summary>
    public static string DistrictAt(float x, float z)
    {
      float cx0 = RoadX(CoreI0), cx1 = RoadX(CoreI0 + CoreRoadXCount - 1), cz0 = RoadZ(CoreJ0);
      if (x < cx0) return PalmStrip;
      if (x > cx1) return GullPoint;
      if (z < cz0) return OldSide;
      if (x > RoadX(CoreI0 + 3)) return DepotFlats;
      if (z > RoadZ(CoreJ0 + 2)) return Boardwalk;
      if (z < RoadZ(CoreJ0 + 1) && x < RoadX(CoreI0 + 2)) return SunriseRow;
      return FountainSquare;
    }

    /// <summary>The M1 saturation zone (tuning.json saturation.zones) a district sells into. The wave 6 districts share
    /// a neighbour's demand until systems-designer gives them their own: Old Side -> Sunrise Row (quiet, residential),
    /// Gull Point -> Depot Flats (industrial, low police by day), Palm Strip -> Boardwalk (busy, commercial).</summary>
    public static string ZoneOf(string district)
    {
      switch (district)
      {
        case OldSide: return SunriseRow;
        case GullPoint: return DepotFlats;
        case PalmStrip: return Boardwalk;
        default: return district;
      }
    }

    // ---- hiding areas (BIGGER_TOWN 3.5): the Old Side backyards and Gull Point's container yards -----------
    // TownDistricts.LOTS builds these lots; it warns at build time if its Houses/Yard lots and these tables disagree.

    /// <summary>Old Side house geometry (TownDistricts.Houses): three W x D houses set back from the inset rectangle's
    /// street edge, with a hedge of HedgeDepth along the back.</summary>
    public const float HouseWidth = 8f, HouseDepth = 9f, HouseSetback = 3f, HouseGap = 1.8f, HedgeDepth = 0.8f;

    /// <summary>House lots as (i, j, face) triples, full grid; face +1 = the houses face south (+z), -1 north.</summary>
    static readonly int[] HouseLots = { 1, 0, 1, 2, 0, 1, 4, 0, 1, 1, 1, 1, 4, 1, 1, 1, 2, -1, 3, 2, -1 };

    /// <summary>Container yard lots as (i, j) pairs, full grid.</summary>
    static readonly int[] YardLots = { 6, 0, 5, 1, 5, 4, 6, 5 };

    public static int HouseLotCount => HouseLots.Length / 3;
    public static int YardLotCount => YardLots.Length / 2;

    /// <summary>Facing of the house lot on block (i, j): +1 / -1, or 0 when it is not a house lot.</summary>
    public static int HouseLotFace(int i, int j)
    {
      for (int k = 0; k < HouseLots.Length; k += 3) if (HouseLots[k] == i && HouseLots[k + 1] == j) return HouseLots[k + 2];
      return 0;
    }

    /// <summary>True when block (i, j) is a container yard.</summary>
    public static bool IsYardLot(int i, int j)
    {
      for (int k = 0; k < YardLots.Length; k += 2) if (YardLots[k] == i && YardLots[k + 1] == j) return true;
      return false;
    }

    public static void HouseLot(int k, out int i, out int j, out int face) { i = HouseLots[3 * k]; j = HouseLots[3 * k + 1]; face = HouseLots[3 * k + 2]; }
    public static void YardLot(int k, out int i, out int j) { i = YardLots[2 * k]; j = YardLots[2 * k + 1]; }

    /// <summary>A house lot's backyard: the block's BuildingInset rectangle from the back edge (hedge included) up to
    /// the house fronts, so the 1.8 m cut-throughs between the houses count too (the houses themselves are solid).</summary>
    public static void BackyardRect(int i, int j, int face, out float x0, out float z0, out float x1, out float z1)
    {
      BlockRect(i, j, out x0, out z0, out x1, out z1);
      x0 += BuildingInset; x1 -= BuildingInset; z0 += BuildingInset; z1 -= BuildingInset;
      if (face > 0) z1 -= HouseSetback; else z0 += HouseSetback;
    }

    /// <summary>A container yard: the whole BuildingInset rectangle (rows of stacks with aisles and empty slots).</summary>
    public static void YardRect(int i, int j, out float x0, out float z0, out float x1, out float z1)
    {
      BlockRect(i, j, out x0, out z0, out x1, out z1);
      x0 += BuildingInset; x1 -= BuildingInset; z0 += BuildingInset; z1 -= BuildingInset;
    }

    /// <summary>True inside a hiding area (a backyard or a container yard): the escape rules' alley volume
    /// (PolicePlayerInput.InAlley, perception tuning in_alley). Allocation-free.</summary>
    public static bool InHidingArea(float x, float z)
    {
      int bi = (int)System.Math.Floor((x - RoadX(0)) / PitchX), bj = (int)System.Math.Floor((z - RoadZ(0)) / PitchZ);
      if (bi < 0 || bi >= BlockCols || bj < 0 || bj >= BlockRows) return false;
      float x0, z0, x1, z1;
      int face = HouseLotFace(bi, bj);
      if (face != 0) BackyardRect(bi, bj, face, out x0, out z0, out x1, out z1);
      else if (IsYardLot(bi, bj)) YardRect(bi, bj, out x0, out z0, out x1, out z1);
      else return false;
      return x >= x0 && x <= x1 && z >= z0 && z <= z1;
    }

    // ---- footstep surfaces ---------------------------------------------------------------------------

    /// <summary>Footstep surface ids (Sfx.PlayFootstep).</summary>
    public const string SurfPier = "pier", SurfRoad = "road", SurfGrass = "grass", SurfSidewalk = "sidewalk", SurfSand = "sand";

    /// <summary>The ground under world (x, z) as Town.cs and TownDistricts build it, over the FULL grid: the pier deck,
    /// a road (any of the 8 x 7), park grass (Fountain Square and Gull Park, 1 m inside the kerb), a kerb slab,
    /// Gull Point's concrete quay (sidewalk) or sand (the beach and the strips inside the edge walls). Allocation-free.</summary>
    public static string SurfaceAt(float x, float z)
    {
      const float half = Road / 2f;
      if (z > Shore && System.Math.Abs(x - PierX) < PierWidth / 2f + 0.5f) return SurfPier;
      float gx0 = RoadX(0) - half, gx1 = RoadX(RoadXCount - 1) + half, gz0 = RoadZ(0) - half, gz1 = RoadZ(RoadZCount - 1) + half;
      if (x >= gx0 && x <= gx1 && z >= gz0 && z <= gz1)
      {
        for (int i = 0; i < RoadXCount; i++) if (System.Math.Abs(x - RoadX(i)) < half) return SurfRoad;
        for (int j = 0; j < RoadZCount; j++) if (System.Math.Abs(z - RoadZ(j)) < half) return SurfRoad;
        int bi = (int)System.Math.Floor((x - RoadX(0)) / PitchX), bj = (int)System.Math.Floor((z - RoadZ(0)) / PitchZ);
        if (bi >= 0 && bi < BlockCols && bj >= 0 && bj < BlockRows && IsPark(bi, bj))
        {
          BlockRect(bi, bj, out float x0, out float z0, out float x1, out float z1);
          if (x > x0 + 1f && x < x1 - 1f && z > z0 + 1f && z < z1 - 1f) return SurfGrass;
        }
        return SurfSidewalk;
      }
      // Gull Point's quay (TownDistricts.Waterfront): south of the beach road east of core road x 184, and the east
      // strip outside the last road, both out to MaxX + 2
      float qx1 = MaxX + 2f, qz1 = Shore + 1f;
      float coreX1 = RoadX(CoreI0 + CoreRoadXCount - 1) + half;
      if (x > coreX1 && x <= qx1 && z > gz1 && z <= qz1) return SurfSidewalk;
      if (x > gx1 && x <= qx1 && z >= MinZ - 1f && z <= gz1) return SurfSidewalk;
      return SurfSand;
    }
  }
}
