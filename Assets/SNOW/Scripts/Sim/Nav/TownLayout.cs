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

    /// <summary>Number of north-south roads (x centres) and east-west roads (z centres).</summary>
    public const int RoadXCount = 5, RoadZCount = 4;

    /// <summary>Centre x of north-south road i (0..4): 0, 46, 92, 138, 184.</summary>
    public static float RoadX(int i) => 46f * i;

    /// <summary>Centre z of east-west road j (0..3): 0, 40, 80, 120.</summary>
    public static float RoadZ(int j) => 40f * j;

    /// <summary>Fresh copies for Town.RX / Town.RZ (callers may not share a mutable array).</summary>
    public static float[] RoadXs() { var a = new float[RoadXCount]; for (int i = 0; i < a.Length; i++) a[i] = RoadX(i); return a; }
    public static float[] RoadZs() { var a = new float[RoadZCount]; for (int j = 0; j < a.Length; j++) a[j] = RoadZ(j); return a; }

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

    /// <summary>Block (i, j) kerb rectangle, i 0..3, j 0..2: the sidewalk slab Town.BlockRect returns.</summary>
    public static void BlockRect(int i, int j, out float x0, out float z0, out float x1, out float z1)
    {
      x0 = RoadX(i) + Road / 2f; z0 = RoadZ(j) + Road / 2f;
      x1 = RoadX(i + 1) - Road / 2f; z1 = RoadZ(j + 1) - Road / 2f;
    }

    /// <summary>True when block (i, j) has a building (every block but the park, (1, 1)).</summary>
    public static bool HasBuilding(int i, int j) => !(i == 1 && j == 1);
  }
}
