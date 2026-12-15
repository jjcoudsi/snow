// PROTOTYPE - NOT FOR PRODUCTION
// Bayview, SNOW's beach town, built from code on a metre grid: roads, sidewalks, a park,
// eleven rounded buildings with signs and awnings, palms, a pier, cars, lamps and Snowcap props.
// The beach is to +z ("south" on the compass); every building has box colliders.
// Wave 6 (docs/studio/wave6/BIGGER_TOWN.md): the grid grew around the M1 core (TownDistricts.cs builds the new
// districts: Palm Strip west, Old Side north, Gull Point east). RX / RZ stay the M1 core roads; GX / GZ are the
// full grid. Nothing in the core moved.
using System.Collections.Generic;
using Snow.Sim.Text;
using UnityEngine;

namespace Snow
{
  public class BuildingDef
  {
    public string id; public int i, j; public string[] label;  // label: en.json sign.* ids, one per sign line
    public string wall, trim; public float h; public string signBg, signFg;
    /// <summary>Wave 6 district reuse: the Resources/Art model (null = "Bld_" + id), which way the front faces (+1 south /
    /// +z, -1 north / -z, 0 = the M1 rule: the middle core row faces north) and whether i, j are full-grid indices.</summary>
    public string model; public int face; public bool full;
    public BuildingDef(string id, int i, int j, string[] label, string wall, string trim, float h, string signBg, string signFg)
    { this.id = id; this.i = i; this.j = j; this.label = label; this.wall = wall; this.trim = trim; this.h = h; this.signBg = signBg; this.signFg = signFg; }
  }

  public class Building
  {
    public BuildingDef def; public Rect footprint; public Vector3 door; public int outward; public Transform root;
  }

  public partial class Town
  {
    // the grid lives in Sim/Nav/TownLayout so the Sim SidewalkGraph walks the same streets (M1-11)
    public static readonly float[] RX = Snow.Sim.Nav.TownLayout.CoreRoadXs();   // M1 core north-south road centres (0..184)
    public static readonly float[] RZ = Snow.Sim.Nav.TownLayout.CoreRoadZs();   // M1 core east-west road centres (0..120)
    public static readonly float[] GX = Snow.Sim.Nav.TownLayout.RoadXs();       // full grid (wave 6): -46..276
    public static readonly float[] GZ = Snow.Sim.Nav.TownLayout.RoadZs();       // full grid (wave 6): -120..120
    public const float ROAD = Snow.Sim.Nav.TownLayout.Road, SIDE = Snow.Sim.Nav.TownLayout.Side;
    public static float Shore { get { return RZ[3] + 16f; } }

    public readonly Dictionary<string, Building> buildings = new Dictionary<string, Building>();
    public readonly List<Transform> palms = new List<Transform>();
    public readonly List<Vector3> nodes = new List<Vector3>();
    public Transform root, water;
    public Rect park;

    static readonly BuildingDef[] DEFS = {
      new BuildingDef("motel", 0, 0, new[] { "sign.motel.name", "sign.motel.tag" }, "#ffb3a7", "#e2574c", 7, "#ffdf6b", "#c0392b"),
      new BuildingDef("diner", 1, 0, new[] { "sign.diner.name", "sign.diner.tag" }, "#fff0a8", "#e9a23b", 6, "#ff6b6b", "#ffffff"),
      new BuildingDef("apts", 2, 0, new[] { "sign.apts.name" }, "#b9eedb", "#3fae8c", 12, "#3fae8c", "#ffffff"),
      new BuildingDef("garage", 3, 0, new[] { "sign.garage.name", "sign.garage.tag" }, "#d4cfc8", "#8a8279", 6, "#555555", "#ffd34d"),
      new BuildingDef("laundro", 0, 1, new[] { "sign.laundro.name", "sign.laundro.tag" }, "#cfe0ff", "#5b7fe0", 6, "#5b7fe0", "#ffffff"),
      new BuildingDef("police", 2, 1, new[] { "sign.police.name" }, "#e3e8f2", "#2d3e6b", 9, "#2d3e6b", "#ffffff"),
      new BuildingDef("apts2", 3, 1, new[] { "sign.apts2.name" }, "#ffd0e6", "#d0609a", 11, "#d0609a", "#ffffff"),
      new BuildingDef("arcade", 0, 2, new[] { "sign.arcade.name" }, "#ddc6ff", "#7a4fd6", 7, "#1b1036", "#ff6fe0"),
      new BuildingDef("shops", 1, 2, new[] { "sign.shops.name", "sign.shops.tag" }, "#fff3d1", "#d1a640", 6, "#d1a640", "#ffffff"),
      new BuildingDef("church", 2, 2, new[] { "sign.church.name" }, "#f7f1e6", "#a8764e", 9, "#a8764e", "#ffffff"),
      new BuildingDef("depot", 3, 2, new[] { "sign.depot.name", "sign.depot.tag" }, "#eaf7ff", "#2f7fe0", 8, "#2f7fe0", "#eaf7ff"),
    };

    /// <summary>Resolves sign line ids (en.json "sign.*") to display text through Loc.</summary>
    static string[] SignText(string[] ids)
    {
      var lines = new string[ids.Length];
      for (int k = 0; k < ids.Length; k++) lines[k] = Loc.Get(ids[k]);
      return lines;
    }

    /// <summary>Kerb rectangle of M1 core block (i 0..3, j 0..2).</summary>
    public static Rect BlockRect(int i, int j)
    {
      float x0 = RX[i] + ROAD / 2, z0 = RZ[j] + ROAD / 2, x1 = RX[i + 1] - ROAD / 2, z1 = RZ[j + 1] - ROAD / 2;
      return Rect.MinMaxRect(x0, z0, x1, z1);
    }

    /// <summary>Kerb rectangle of full-grid block (i 0..6, j 0..5); core block (ci, cj) is (ci + CoreI0, cj + CoreJ0).</summary>
    public static Rect GBlockRect(int i, int j)
    {
      float x0 = GX[i] + ROAD / 2, z0 = GZ[j] + ROAD / 2, x1 = GX[i + 1] - ROAD / 2, z1 = GZ[j + 1] - ROAD / 2;
      return Rect.MinMaxRect(x0, z0, x1, z1);
    }

    /// <summary>An axis-aligned box collider around a spawned model's renderers (null-safe).</summary>
    static void Solid(Transform art)
    {
      if (art == null) return;
      var rs = art.GetComponentsInChildren<Renderer>();
      if (rs.Length == 0) return;
      Bounds b = rs[0].bounds;
      for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
      var go = new GameObject("collider");
      go.transform.SetParent(art, true);
      go.transform.position = b.center; go.transform.rotation = Quaternion.identity;
      var bc = go.AddComponent<BoxCollider>();
      Vector3 s = go.transform.lossyScale;
      bc.size = new Vector3(b.size.x / s.x, b.size.y / s.y, b.size.z / s.z);
    }

    static void Collider(Transform parent, Vector3 center, Vector3 size)
    {
      var go = new GameObject("collider");
      go.transform.SetParent(parent, false);
      var bc = go.AddComponent<BoxCollider>();
      bc.center = center; bc.size = size;
    }

    public void Build(Transform parent)
    {
      root = new GameObject("Town").transform;
      root.SetParent(parent, false);
      park = BlockRect(1, 1);

      // ground, sand and sea
      var sand = Ground(Shapes.Box(root, new Vector3(600, 1, 600), "#f0d9a4", new Vector3(92, -0.5f, 60)), "M_Sand_Beach", "#f0d9a4");
      sand.AddComponent<BoxCollider>();
      water = Shapes.Box(root, new Vector3(600, 0.2f, 300), "#3cc4d0", new Vector3(92, 0.05f, Shore + 150)).transform;
      water.GetComponent<MeshRenderer>().sharedMaterial = Shapes.Mat("#3cc4d0", 0.85f, 0.1f);
      // invisible walls: the sea (with a gap for the pier) and the town edges (wave 6: the edges follow the full grid)
      float L = Snow.Sim.Nav.TownLayout.MinX, R = Snow.Sim.Nav.TownLayout.MaxX, N = Snow.Sim.Nav.TownLayout.MinZ;
      Collider(root, new Vector3(-42, 3, Shore + 102), new Vector3(316, 6, 200));
      Collider(root, new Vector3(262, 3, Shore + 102), new Vector3(276, 6, 200));
      Collider(root, new Vector3(120, 3, Shore + 114), new Vector3(9, 6, 200));
      Collider(root, new Vector3(92, 3, N - 28), new Vector3(600, 6, 56));
      Collider(root, new Vector3(L - 28, 3, 60), new Vector3(56, 6, 600));
      Collider(root, new Vector3(R + 28, 3, 60), new Vector3(56, 6, 600));

      // sidewalks, roads, lane dashes (the full grid: every block gets its kerb slab)
      for (int i = 0; i < GX.Length - 1; i++)
        for (int j = 0; j < GZ.Length - 1; j++)
        {
          var b = GBlockRect(i, j);
          Ground(Shapes.RBox(root, b.width, 0.25f, b.height, 0.12f, "#e9e4d8", new Vector3(b.center.x, 0, b.center.y), 0.1f), "M_Sidewalk_Concrete", "#e9e4d8");
          // M1-11: a collider so the NavMesh (and the player) stand on the kerb, not the sand under it
          Collider(root, new Vector3(b.center.x, 0.125f, b.center.y), new Vector3(b.width, 0.25f, b.height));
        }
      float gx0 = GX[0], gx1 = GX[GX.Length - 1], gz0 = GZ[0], gz1 = GZ[GZ.Length - 1];
      foreach (float z in GZ) Ground(Shapes.Box(root, new Vector3(gx1 - gx0 + ROAD, 0.06f, ROAD), "#4a4f5e", new Vector3((gx0 + gx1) / 2, 0.03f, z)), "M_Asphalt_Street", "#4a4f5e");
      foreach (float x in GX) Ground(Shapes.Box(root, new Vector3(ROAD, 0.065f, gz1 - gz0 + ROAD), "#4a4f5e", new Vector3(x, 0.032f, (gz0 + gz1) / 2)), "M_Asphalt_Street", "#4a4f5e");
      foreach (float z in GZ)
        for (float x = gx0; x < gx1; x += 4)
          if (!NearAny(x + 1, GX)) Shapes.Box(root, new Vector3(2, 0.02f, 0.25f), "#ffe9a8", new Vector3(x + 1, 0.075f, z));
      foreach (float x in GX)
        for (float z = gz0; z < gz1; z += 4)
          if (!NearAny(z + 1, GZ)) Shapes.Box(root, new Vector3(0.25f, 0.02f, 2), "#ffe9a8", new Vector3(x, 0.077f, z + 1));

      // park with a fountain topped by a giant Snowcap can
      Ground(Shapes.RBox(root, park.width - 2, 0.35f, park.height - 2, 0.2f, "#88d66e", new Vector3(park.center.x, 0, park.center.y), 0.1f), "M_Grass_Dry", "#88d66e");
      Ground(Shapes.Box(root, new Vector3(park.width - 2, 0.05f, 3), "#ecd9a8", new Vector3(park.center.x, 0.37f, park.center.y)), "M_Sidewalk_Pavers", "#ecd9a8");
      Ground(Shapes.Box(root, new Vector3(3, 0.05f, park.height - 2), "#ecd9a8", new Vector3(park.center.x, 0.37f, park.center.y)), "M_Sidewalk_Pavers", "#ecd9a8");
      Fountain(new Vector3(park.center.x, 0.35f, park.center.y));
      float[,] pp = { { 6, 6 }, { 30, 5 }, { 8, 24 }, { 32, 25 }, { 14, 14 }, { 26, 16 } };
      for (int k = 0; k < pp.GetLength(0); k++) Palm(new Vector3(park.xMin + pp[k, 0], 0.35f, park.yMin + pp[k, 1]), (int)(pp[k, 0] * 7 + pp[k, 1]) % 5);

      // beach: palms, huts, pier
      for (float x = 4; x < 190; x += 17) Palm(new Vector3(x, 0, RZ[3] + 9 + (x % 3)), (int)x % 5);
      for (float x = L + 8; x < -4; x += 17) Palm(new Vector3(x, 0, RZ[3] + 9 + (Mathf.Abs(x) % 3)), (int)Mathf.Abs(x) % 5);  // Palm Strip beach (wave 6)
      foreach (float x in new float[] { 28, 60, 160 }) BeachHut(new Vector3(x, 0, RZ[3] + 11));
      Ground(Shapes.RBox(root, 8, 0.4f, 16, 0.1f, "#b07d4f", new Vector3(120, 0.2f, Shore + 6)), "M_Wood_Boardwalk", "#b07d4f");
      Collider(root, new Vector3(120, 0.3f, Shore + 6), new Vector3(8, 0.2f, 16));
      foreach (var off in new[] { new Vector2(-3.5f, 0), new Vector2(3.5f, 0), new Vector2(-3.5f, 7), new Vector2(3.5f, 7), new Vector2(-3.5f, 13), new Vector2(3.5f, 13) })
        Shapes.Cyl(root, 0.25f, 2, "#8a5d36", new Vector3(120 + off.x, -0.4f, Shore + off.y));

      foreach (var d in DEFS) buildings[d.id] = MakeBuilding(d);
      BuildDistricts();  // wave 6: Palm Strip, Old Side, Gull Point (TownDistricts.cs)

      Billboard(new Vector3(RX[2] + 12, 0, RZ[3] + 6.5f));
      Billboard(new Vector3(RX[0] + 22, 0, RZ[1] + 5.5f));
      string[] carCols = { "#ff7b54", "#5ec2ff", "#ffd23f", "#9b7bff", "#5ee6a0", "#ff8fc7" };
      Car(new Vector3(RX[1] + 12, 0, RZ[0] + 5.2f), 0, carCols[0]);
      Car(new Vector3(RX[2] - 14, 0, RZ[2] + 5.2f), 0, carCols[1]);
      Car(new Vector3(RX[3] + 9, 0, RZ[1] - 5.2f), 180, carCols[2]);
      Car(new Vector3(RX[4] - 5.2f, 0, RZ[2] - 14), 90, carCols[3]);
      Car(new Vector3(RX[1] - 5.2f, 0, RZ[1] + 12), -90, carCols[4]);
      Car(new Vector3(RX[3] + 25, 0, RZ[3] - 5.2f), 180, carCols[5]);
      foreach (float x in GX) foreach (float z in GZ) Lamp(new Vector3(x + ROAD / 2 + 0.8f, 0, z + ROAD / 2 + 0.8f));
      StreetFurniture();

      // sidewalk corners the police walk between (the full grid, so patrols cover the new districts)
      foreach (float x in GX) foreach (float z in GZ)
          for (int ox = -1; ox <= 1; ox += 2) for (int oz = -1; oz <= 1; oz += 2)
              nodes.Add(new Vector3(x + ox * (ROAD / 2 + 1.6f), 0, z + oz * (ROAD / 2 + 1.6f)));

      // perf H1: one static batch for everything that never moves (doors, cars, crowns, people and the water skip)
      SnowArt.BatchStatic(root, water);
    }

    /// <summary>Town re-art (ART_BIBLE_C 9.2-9.4, town_materials.json): puts the baked PBR material for surfaceId on a ground
    /// piece. Until that surface is baked TownMaterials.Get returns null and the piece keeps the flat colour the Shapes call
    /// gave it, so an unbaked town looks exactly as before. Build-time only; Get caches one material per surface and tint.</summary>
    static GameObject Ground(GameObject go, string surfaceId, string hex)
    {
      var m = TownMaterials.Get(surfaceId, null, hex);
      if (m != null) go.GetComponent<MeshRenderer>().sharedMaterial = m;
      return go;
    }

    static bool NearAny(float v, float[] list) { foreach (float r in list) if (Mathf.Abs(v - r) < ROAD / 2 + 1) return true; return false; }

    Building MakeBuilding(BuildingDef d)
    {
      // built facing +z, then turned to face its street (the middle row faces -z)
      bool south = d.face != 0 ? d.face > 0 : d.j != 1;
      var b = d.full ? GBlockRect(d.i, d.j) : BlockRect(d.i, d.j);
      float inset = SIDE + 1.2f;
      float x0 = b.xMin + inset, x1 = b.xMax - inset, z0 = b.yMin + inset + (south ? 0 : 3), z1 = b.yMax - inset - (south ? 3 : 0);
      float w = x1 - x0, dep = z1 - z0, hz = dep / 2;
      var g = new GameObject("Building " + d.id).transform;
      g.SetParent(root, false);
      g.localPosition = new Vector3((x0 + x1) / 2, 0, (z0 + z1) / 2);
      g.localRotation = Quaternion.Euler(0, south ? 0 : 180, 0);
      float doorZ = south ? z1 + 2.6f : z0 - 2.6f;
      var built = new Building { def = d, footprint = Rect.MinMaxRect(x0, z0, x1, z1), door = new Vector3((x0 + x1) / 2, 0, doorZ), outward = south ? 1 : -1, root = g };
      // Blender model (27.6 x 18.6 m, front +Z = g's front); the primitive version below is the fallback
      var art = SnowArt.Spawn(d.model ?? "Bld_" + d.id, g, Vector3.zero);
      if (art != null)
      {
        Vector3 signPos = new Vector3(0, d.h - 1.3f, hz + 0.25f);
        var board = SnowArt.Find(art, "SignBoard");
        var br = board != null ? board.GetComponent<Renderer>() : null;
        if (br != null)
        {
          // text sign just in front of the model's board (g is turned 0/180, so the AABB maps cleanly)
          Vector3 c = g.InverseTransformPoint(br.bounds.center);
          signPos = new Vector3(c.x, c.y, c.z + br.bounds.extents.z + 0.12f);
        }
        Shapes.Sign(g, SignText(d.label), d.signBg, d.signFg, 9, 2.2f, signPos);
        Collider(g, new Vector3(0, d.h / 2, 0), new Vector3(w, d.h, dep));
        return built;
      }
      Shapes.RBox(g, w, d.h, dep, 0.6f, d.wall, Vector3.zero);
      Shapes.RBox(g, w + 0.3f, 0.9f, dep + 0.3f, 0.3f, Shade(d.wall, -40), Vector3.zero);
      Shapes.RBox(g, w + 0.6f, 0.6f, dep + 0.6f, 0.28f, d.trim, new Vector3(0, d.h - 0.15f, 0));
      Shapes.RBox(g, w - 1, 0.3f, dep - 1, 0.15f, Shade(d.wall, -10), new Vector3(0, d.h + 0.25f, 0));
      Shapes.RBox(g, 2.6f, 1.4f, 2, 0.35f, "#c9ccd6", new Vector3(-w / 4, d.h + 0.4f, 0));
      Shapes.Cyl(g, 0.55f, 0.2f, "#9aa0ad", new Vector3(-w / 4, d.h + 1.9f, 0));
      if (d.h >= 9)
      {
        var t = new GameObject("water tower").transform; t.SetParent(g, false); t.localPosition = new Vector3(w / 4, d.h + 0.4f, -hz / 3);
        for (int a = -1; a <= 1; a += 2) for (int c = -1; c <= 1; c += 2) Shapes.Cyl(t, 0.08f, 2.2f, "#7b5a3c", new Vector3(a * 0.8f, 1.1f, c * 0.8f));
        Shapes.Cyl(t, 1.3f, 2, "#c58b52", new Vector3(0, 3.2f, 0));
        Shapes.Cone(t, 1.45f, 0.9f, d.trim, new Vector3(0, 4.2f, 0));
      }
      else Shapes.Sphere(g, 0.9f, "#e9eef5", new Vector3(w / 4, d.h + 0.6f, -hz / 3)).transform.localScale = new Vector3(1.8f, 1.1f, 1.8f);

      int rows = Mathf.Max(1, Mathf.FloorToInt((d.h - 1.5f) / 3));
      for (int r = 0; r < rows; r++)
      {
        float y = 2.4f + r * 3;
        for (float x = -w / 2 + 2.2f; x < w / 2 - 2; x += 3.4f)
        {
          if (!(r == 0 && Mathf.Abs(x) < 2.6f)) Window(g, new Vector3(x, y, hz + 0.05f), 0, d.trim);
          Window(g, new Vector3(x, y, -hz - 0.05f), 180, d.trim);
        }
        for (float z = -hz + 2.4f; z < hz - 2; z += 3.6f)
        {
          Window(g, new Vector3(w / 2 + 0.05f, y, z), 90, d.trim);
          Window(g, new Vector3(-w / 2 - 0.05f, y, z), -90, d.trim);
        }
      }
      // door, knob, step, striped awning, flower pots, sign
      Shapes.RBox(g, 2.1f, 2.7f, 0.35f, 0.14f, "#6b4a33", new Vector3(0, 0, hz + 0.05f));
      Shapes.Sphere(g, 0.09f, "#ffd34d", new Vector3(0.65f, 1.3f, hz + 0.25f));
      Shapes.RBox(g, 3.2f, 0.25f, 1.2f, 0.08f, "#cfc8b8", new Vector3(0, 0, hz + 0.6f));
      int stripes = 9; float aw = 6.5f;
      for (int k = 0; k < stripes; k++)
      {
        var s = Shapes.RBox(g, aw / stripes + 0.01f, 0.2f, 2, 0.06f, k % 2 == 1 ? "#ffffff" : d.trim, new Vector3(-aw / 2 + (k + 0.5f) * aw / stripes, 3.15f, hz + 1));
        s.transform.localRotation = Quaternion.Euler(-14, 0, 0);
      }
      foreach (float sx in new[] { -2.4f, 2.4f })
      {
        Shapes.Cyl(g, 0.35f, 0.6f, "#c8643c", new Vector3(sx, 0.3f, hz + 0.6f));
        Shapes.Sphere(g, 0.42f, "#4fbf4f", new Vector3(sx, 0.85f, hz + 0.6f));
        string[] fl = { "#ff6f9a", "#ffd34d", "#ffffff" };
        for (int f = 0; f < 3; f++) Shapes.Sphere(g, 0.09f, fl[f], new Vector3(sx + Mathf.Cos(f * 2.1f) * 0.3f, 1.1f, hz + 0.6f + Mathf.Sin(f * 2.1f) * 0.3f));
      }
      Shapes.Sign(g, SignText(d.label), d.signBg, d.signFg, 9, 2.2f, new Vector3(0, d.h - 1.3f, hz + 0.25f));
      Collider(g, new Vector3(0, d.h / 2, 0), new Vector3(w, d.h, dep));
      return built;
    }

    static void Window(Transform g, Vector3 pos, float ry, string trim)
    {
      var wg = new GameObject("window").transform; wg.SetParent(g, false); wg.localPosition = pos; wg.localRotation = Quaternion.Euler(0, ry, 0);
      Shapes.RBox(wg, 2, 1.6f, 0.3f, 0.14f, "#8fdcff", new Vector3(0, -0.8f, 0), 0.85f, 0.2f);
      Shapes.RBox(wg, 2.4f, 0.24f, 0.5f, 0.1f, trim, new Vector3(0, -0.95f, 0.12f));
      Shapes.RBox(wg, 0.12f, 1.5f, 0.12f, 0.05f, "#ffffff", new Vector3(0, -0.75f, 0.15f));
    }

    public static string Shade(string hex, int amt)
    {
      Color c = Shapes.Hex(hex);
      float a = amt / 255f;
      return "#" + ColorUtility.ToHtmlStringRGB(new Color(Mathf.Clamp01(c.r + a), Mathf.Clamp01(c.g + a), Mathf.Clamp01(c.b + a)));
    }

    void Palm(Vector3 pos, int v)
    {
      var g = new GameObject("palm").transform; g.SetParent(root, false); g.localPosition = pos;
      var art = SnowArt.Spawn("Prop_Palm", g, Vector3.zero, v * 72f, 0.9f + v * 0.05f);
      if (art != null)
      {
        Collider(g, new Vector3(0, 3, 0), new Vector3(0.8f, 6, 0.8f));
        var cr = SnowArt.Find(art, "Crown");
        if (cr != null)
        {
          // sway pivot at the trunk top, so SnowGame's localRotation sway keeps the Crown's import rotation
          var pivot = new GameObject("crown sway").transform;
          pivot.SetParent(cr.parent, false); pivot.position = cr.position; pivot.rotation = cr.parent.rotation;
          cr.SetParent(pivot, true);
          palms.Add(pivot);
        }
        return;
      }
      float px = 0, py = 0, lean = 0.08f + v * 0.03f;
      for (int k = 0; k < 8; k++)
      {
        var seg = Shapes.Cyl(g, 0.32f - k * 0.018f, 0.9f, k % 2 == 1 ? "#b8875a" : "#a3744b", new Vector3(px, py + 0.45f, 0));
        seg.transform.localRotation = Quaternion.Euler(0, 0, -lean * k * 0.4f * Mathf.Rad2Deg);
        px += Mathf.Sin(lean * k * 0.4f) * 0.9f; py += 0.86f;
      }
      var crown = new GameObject("crown").transform; crown.SetParent(g, false); crown.localPosition = new Vector3(px, py, 0);
      for (int k = 0; k < 7; k++)
      {
        float a = k / 7f * Mathf.PI * 2;
        var leaf = Shapes.Sphere(crown, 0.5f, k % 2 == 1 ? "#4fbf4f" : "#3aa547", new Vector3(Mathf.Cos(a) * 1.5f, -0.2f, Mathf.Sin(a) * 1.5f));
        leaf.transform.localScale = new Vector3(3.4f, 0.25f, 0.9f);
        leaf.transform.localRotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg, -20);
      }
      for (int k = 0; k < 3; k++) Shapes.Sphere(crown, 0.22f, "#7a4f2a", new Vector3(Mathf.Cos(k * 2.1f) * 0.3f, -0.35f, Mathf.Sin(k * 2.1f) * 0.3f));
      Collider(g, new Vector3(0, 3, 0), new Vector3(0.8f, 6, 0.8f));
      palms.Add(crown);
    }

    void Fountain(Vector3 pos)
    {
      var g = new GameObject("fountain").transform; g.SetParent(root, false); g.localPosition = pos;
      if (SnowArt.Spawn("Prop_Fountain", g, Vector3.zero) != null) { Collider(g, new Vector3(0, 1, 0), new Vector3(4.4f, 2, 4.4f)); return; }
      Shapes.Cyl(g, 2.3f, 0.8f, "#d8d2c4", new Vector3(0, 0.4f, 0));
      Shapes.Cyl(g, 1.9f, 0.1f, "#5fd0e0", new Vector3(0, 0.82f, 0));
      Shapes.Cyl(g, 0.35f, 1.6f, "#d8d2c4", new Vector3(0, 1.4f, 0));
      Shapes.Cyl(g, 0.45f, 1.2f, "#2f7fe0", new Vector3(0, 2.8f, 0));
      Shapes.Cyl(g, 0.43f, 0.12f, "#cfd8e0", new Vector3(0, 3.45f, 0));
      Collider(g, new Vector3(0, 1, 0), new Vector3(4.4f, 2, 4.4f));
    }

    void BeachHut(Vector3 pos)
    {
      var g = new GameObject("hut").transform; g.SetParent(root, false); g.localPosition = pos;
      // front faces the town (-z), where players arrive from
      if (SnowArt.Spawn("Prop_Hut", g, Vector3.zero, 180) != null) { Collider(g, new Vector3(0, 1.5f, 0), new Vector3(3.2f, 3, 2.6f)); return; }
      Shapes.RBox(g, 3.2f, 2.6f, 2.6f, 0.25f, "#ffe2a8", Vector3.zero);
      var roof = Shapes.Cone(g, 2.6f, 1.6f, "#ff8a5c", new Vector3(0, 2.5f, 0), 4);
      roof.transform.localRotation = Quaternion.Euler(0, 45, 0);
      Collider(g, new Vector3(0, 1.5f, 0), new Vector3(3.2f, 3, 2.6f));
    }

    void Billboard(Vector3 pos)
    {
      var g = new GameObject("billboard").transform; g.SetParent(root, false); g.localPosition = pos;
      Shapes.Cyl(g, 0.18f, 4, "#777777", new Vector3(-3, 2, 0));
      Shapes.Cyl(g, 0.18f, 4, "#777777", new Vector3(3, 2, 0));
      Shapes.RBox(g, 9.4f, 3.4f, 0.2f, 0.08f, "#1d4f99", new Vector3(0, 3.3f, -0.05f));
      Shapes.Sign(g, SignText(new[] { "sign.billboard.name", "sign.billboard.tag" }), "#2f7fe0", "#eaf7ff", 9, 3, new Vector3(0, 5, 0.12f));
      Collider(g, new Vector3(0, 3, 0), new Vector3(6.6f, 6, 0.6f));
    }

    void Car(Vector3 pos, float rot, string color)
    {
      var g = new GameObject("car").transform; g.SetParent(root, false); g.localPosition = pos; g.localRotation = Quaternion.Euler(0, rot, 0);
      // the model faces +Z, these cars face +X: 90 degrees of yaw; Body's SNX_shirt is the paint
      var paint = new Dictionary<string, string>(); paint["shirt"] = color;
      if (SnowArt.Spawn("Prop_Car", g, Vector3.zero, 90, 1, true, paint) != null) { Collider(g, new Vector3(0, 0.8f, 0), new Vector3(4.4f, 1.6f, 2.2f)); return; }
      Shapes.RBox(g, 4.2f, 1, 2, 0.45f, color, new Vector3(0, 0.45f, 0), 0.6f, 0.2f);
      Shapes.RBox(g, 2.4f, 0.9f, 1.8f, 0.4f, "#bfe7ff", new Vector3(-0.2f, 1.3f, 0), 0.9f);
      foreach (var w in new[] { new Vector2(-1.3f, 1), new Vector2(1.3f, 1), new Vector2(-1.3f, -1), new Vector2(1.3f, -1) })
        Shapes.Cyl(g, 0.42f, 0.35f, "#222222", new Vector3(w.x, 0.42f, w.y)).transform.localRotation = Quaternion.Euler(90, 0, 0);
      Shapes.Sphere(g, 0.16f, "#fff7c2", new Vector3(2.1f, 0.75f, 0.6f));
      Shapes.Sphere(g, 0.16f, "#fff7c2", new Vector3(2.1f, 0.75f, -0.6f));
      Collider(g, new Vector3(0, 0.8f, 0), new Vector3(4.4f, 1.6f, 2.2f));
    }

    void Lamp(Vector3 pos)
    {
      var g = new GameObject("lamp").transform; g.SetParent(root, false); g.localPosition = pos;
      if (SnowArt.Spawn("Prop_Lamp", g, Vector3.zero) != null) { Collider(g, new Vector3(0, 2.5f, 0), new Vector3(0.4f, 5, 0.4f)); return; }
      Shapes.Cyl(g, 0.12f, 5, "#55606e", new Vector3(0, 2.5f, 0));
      Shapes.Sphere(g, 0.35f, "#fff6d0", new Vector3(0, 5.1f, 0));
      Collider(g, new Vector3(0, 2.5f, 0), new Vector3(0.4f, 5, 0.4f));
    }

    /// <summary>A Snowcap vending machine (the laundering front).</summary>
    public static Transform VendingMachine(Transform parent)
    {
      var g = new GameObject("snowcap machine").transform; g.SetParent(parent, false);
      // the primitive machine already stands on its base (y 0..2.2), as does the model: no offset needed
      if (SnowArt.Spawn("Prop_VendingMachine", g, Vector3.zero) != null) { Collider(g, new Vector3(0, 1.1f, 0), new Vector3(1.3f, 2.2f, 0.9f)); return g; }
      Shapes.RBox(g, 1.3f, 2.2f, 0.9f, 0.18f, "#2f7fe0", Vector3.zero, 0.5f);
      Shapes.RBoxMat(g, 1, 1.2f, 0.1f, 0.05f, Shapes.Mat("#dff4ff", 0.8f, 0, "#4aa8ff", 0.6f), new Vector3(0, 0.85f, 0.45f));
      for (int k = 0; k < 3; k++) Shapes.Cyl(g, 0.12f, 0.3f, k == 1 ? "#ff6fa8" : "#cfe0ef", new Vector3(-0.3f + k * 0.3f, 1.55f, 0.52f));
      Shapes.RBox(g, 0.3f, 0.2f, 0.1f, 0.04f, "#ffd34d", new Vector3(0.35f, 0.55f, 0.48f));
      Collider(g, new Vector3(0, 1.1f, 0), new Vector3(1.3f, 2.2f, 0.9f));
      return g;
    }

    /// <summary>A Snowcap six-pack: blue cans in a carrier, pink caps mark the special ones.</summary>
    public static Transform SixPack(Transform parent, int specials) { return SixPack(parent, specials, null); }

    /// <summary>As above; productId (e.g. "street_cut") picks the Prop_SixPack_StreetCut variant when it exists (M1-20).</summary>
    public static Transform SixPack(Transform parent, int specials, string productId)
    {
      var g = new GameObject("six-pack").transform; g.SetParent(parent, false);
      // the primitive pack already sits on y = 0 (carrier base), like the model: no offset needed
      string variant = productId != null ? "Prop_SixPack_" + Pascal(productId) : null;
      var art = variant != null && SnowArt.Has(variant) ? SnowArt.Spawn(variant, g, Vector3.zero) : SnowArt.Spawn("Prop_SixPack", g, Vector3.zero);
      if (art != null)
      {
        if (specials > 0)
        {
          Color lid = Shapes.Hex("#d6dde6");
          var pink = Shapes.Mat("#ff6fa8");
          foreach (var r in art.GetComponentsInChildren<Renderer>(true))
          {
            int ci = CanIndex(r.transform, art);
            if (ci < 0 || ci >= specials) continue;
            var sm = r.sharedMaterials;
            bool hit = false;
            for (int k = 0; k < sm.Length; k++)
              if (sm[k] != null && (sm[k].name.Contains("d6dde6") || Near(sm[k].color, lid))) { sm[k] = pink; hit = true; }
            if (hit) r.sharedMaterials = sm;
          }
        }
        return g;
      }
      Shapes.RBox(g, 0.36f, 0.06f, 0.24f, 0.02f, "#1d559c", Vector3.zero);
      for (int i = 0; i < 6; i++)
      {
        var p = new Vector3(-0.11f + (i % 3) * 0.11f, 0.12f, -0.055f + (i / 3) * 0.11f);
        Shapes.Cyl(g, 0.05f, 0.16f, "#2f7fe0", p);
        Shapes.Cyl(g, 0.048f, 0.02f, i < specials ? "#ff6fa8" : "#d6dde6", p + new Vector3(0, 0.09f, 0));
      }
      Shapes.RBox(g, 0.36f, 0.05f, 0.03f, 0.01f, "#1d559c", new Vector3(0, 0.2f, 0));
      return g;
    }

    /// <summary>"street_cut" → "StreetCut".</summary>
    static string Pascal(string id)
    {
      var sb = new System.Text.StringBuilder(id.Length);
      bool up = true;
      foreach (char ch in id) { if (ch == '_') { up = true; continue; } sb.Append(up ? char.ToUpperInvariant(ch) : ch); up = false; }
      return sb.ToString();
    }

    /// <summary>Index n of the nearest "Can&lt;n&gt;" (or "Can&lt;n&gt;_LOD1") ancestor of t below stop, or -1.</summary>
    static int CanIndex(Transform t, Transform stop)
    {
      for (; t != null && t != stop; t = t.parent)
        if (t.name.Length >= 4 && t.name.StartsWith("Can") && char.IsDigit(t.name[3])) return t.name[3] - '0';
      return -1;
    }

    static bool Near(Color a, Color b) { return Mathf.Abs(a.r - b.r) < 0.02f && Mathf.Abs(a.g - b.g) < 0.02f && Mathf.Abs(a.b - b.b) < 0.02f; }

    /// <summary>Benches and bins in the park, hydrants at a few street corners, each with a box collider so the player can't walk (and the camera clip) into them.</summary>
    void StreetFurniture()
    {
      if (SnowArt.Has("Prop_Bench"))
      {
        float cx = park.center.x, cz = park.center.y, y = 0.35f;
        Solid(SnowArt.Spawn("Prop_Bench", root, new Vector3(cx + 8, y, cz + 2.4f), 180));
        Solid(SnowArt.Spawn("Prop_Bench", root, new Vector3(cx - 8, y, cz - 2.4f), 0));
        Solid(SnowArt.Spawn("Prop_Bench", root, new Vector3(cx + 2.4f, y, cz - 8), -90));
        Solid(SnowArt.Spawn("Prop_Bench", root, new Vector3(cx - 2.4f, y, cz + 8), 90));
        if (SnowArt.Has("Prop_Trash"))
        {
          Solid(SnowArt.Spawn("Prop_Trash", root, new Vector3(cx + 10.5f, y, cz + 2.4f), 180, 1, false));
          Solid(SnowArt.Spawn("Prop_Trash", root, new Vector3(cx - 10.5f, y, cz - 2.4f), 0, 1, false));
        }
      }
      if (SnowArt.Has("Prop_Hydrant"))
      {
        // (+x, -z) of a crossing: clear of the lamps (+,+), vending spots and the dealer
        float c = ROAD / 2 + 0.8f;
        Solid(SnowArt.Spawn("Prop_Hydrant", root, new Vector3(RX[1] + c, 0.25f, RZ[1] - c), 45, 1, false));
        Solid(SnowArt.Spawn("Prop_Hydrant", root, new Vector3(RX[2] + c, 0.25f, RZ[3] - c), 45, 1, false));
        Solid(SnowArt.Spawn("Prop_Hydrant", root, new Vector3(RX[3] + c, 0.25f, RZ[2] - c), 45, 1, false));
        Solid(SnowArt.Spawn("Prop_Hydrant", root, new Vector3(RX[0] + c, 0.25f, RZ[2] - c), 45, 1, false));
      }
    }
  }
}
