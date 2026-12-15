// PROTOTYPE - NOT FOR PRODUCTION
// Wave 6 "bigger Bayview" (docs/studio/wave6/BIGGER_TOWN.md): the districts around the M1 core, built by Town.Build
// from the LOTS table below (one row per full-grid block). Palm Strip (west column, road x -46) is a commercial strip
// reusing the core's building models under new signs; the Old Side (three rows north, roads z -40..-120) is a
// residential grid of small houses with backyard cut-throughs and Gull Park; Gull Point (two columns east, roads
// x 230 and 276) is the docks: warehouses, container yards (a maze of LOS blockers) and a quay on two waterfronts.
// Every solid stays inside its block's BuildingInset rectangle (TownLayout.HasBuilding), so the sidewalk ring, the
// Sim walk lines and the NavMesh stay clear. Everything here is static and goes into Town's one static batch.
// Wave 6 art pass: houses, warehouses, containers, the gas station and the Palm Strip strip malls are Blender models
// (Tools/Blender/buildings.py VARIANTS: Bld_house_a/b/c, Bld_warehouse, Bld_container, Bld_gas, Bld_strip_a/b). Each
// builder keeps its primitive version as the fallback when the model is missing (SnowArt.Has), and the colliders are
// the same boxes either way (plus porches, docks, the pylon and bollards that only the models have).
using System.Collections.Generic;
using Snow.Sim.Nav;
using UnityEngine;

namespace Snow
{
  public partial class Town
  {
    enum Lot { Model, Houses, Warehouse, Yard, Park, Gas }

    /// <summary>One district block: what stands on full-grid block (i, j), which way it faces (+1 south / +z, -1 north),
    /// and for Model/Warehouse/Gas lots its id, the Resources/Art model and its sign (en.json sign.* ids). alt: the core
    /// model to reuse when model (a wave 6 variant) is not in Resources/Art.</summary>
    sealed class LotDef
    {
      public int i, j, face; public Lot kind; public string id, model, signBg, signFg, alt; public string[] sign;
      public LotDef(int i, int j, Lot kind, int face, string id = null, string model = null, string[] sign = null, string signBg = "#2f7fe0", string signFg = "#ffffff", string alt = null)
      { this.i = i; this.j = j; this.kind = kind; this.face = face; this.id = id; this.model = model; this.sign = sign; this.signBg = signBg; this.signFg = signFg; this.alt = alt; }
    }

    const int S = 1, N = -1;

    // Full-grid indices: columns i 0..6 (x -46..276), rows j 0..5 (z -120..120). The core is i 1..4, j 3..5 (DEFS).
    static readonly LotDef[] LOTS = {
      // ---- Palm Strip (west column): the strip (two strip malls) and reused core models under new signs ----
      new LotDef(0, 0, Lot.Model, S, "driftwood", "Bld_motel_b", new[] { "sign.driftwood.name", "sign.driftwood.tag" }, "#ffdf6b", "#2a6f8f", alt: "Bld_motel"),
      new LotDef(0, 1, Lot.Gas, S, "gas", null, new[] { "sign.gas.name", "sign.gas.tag" }, "#e2574c", "#ffffff"),
      new LotDef(0, 2, Lot.Model, N, "palmplaza", "Bld_strip_a", new[] { "sign.palmplaza.name", "sign.palmplaza.tag" }, "#3fae8c", "#ffffff", alt: "Bld_shops_v1"),
      new LotDef(0, 3, Lot.Model, S, "tacos", "Bld_diner_v1", new[] { "sign.tacos.name", "sign.tacos.tag" }, "#2d9c5a", "#ffe9a8"),
      new LotDef(0, 4, Lot.Model, N, "pawn", "Bld_strip_b", new[] { "sign.pawn.name", "sign.pawn.tag" }, "#1b1036", "#ffd34d", alt: "Bld_laundro"),
      new LotDef(0, 5, Lot.Model, S, "bowl", "Bld_arcade", new[] { "sign.bowl.name" }, "#e2574c", "#ffffff"),
      // ---- Old Side (three rows north): houses, Gull Park, a corner store, two apartment blocks, public works ----
      new LotDef(1, 0, Lot.Houses, S), new LotDef(2, 0, Lot.Houses, S),
      new LotDef(3, 0, Lot.Model, S, "works", "Bld_garage_v1", new[] { "sign.works.name", "sign.works.tag" }, "#555555", "#ffd34d"),
      new LotDef(4, 0, Lot.Houses, S),
      new LotDef(1, 1, Lot.Houses, S), new LotDef(TownLayout.GullParkI, TownLayout.GullParkJ, Lot.Park, S),
      new LotDef(3, 1, Lot.Model, S, "palmcourt", "Bld_apts_v1", new[] { "sign.palmcourt.name" }, "#a8764e", "#ffffff"),
      new LotDef(4, 1, Lot.Houses, S),
      new LotDef(1, 2, Lot.Houses, N),
      new LotDef(2, 2, Lot.Model, N, "kwik", "Bld_strip_b", new[] { "sign.kwik.name", "sign.kwik.tag" }, "#e2574c", "#ffffff", alt: "Bld_shops_v2"),
      new LotDef(3, 2, Lot.Houses, N),
      new LotDef(4, 2, Lot.Model, N, "harborview", "Bld_apts_v2", new[] { "sign.harborview.name" }, "#2f7fe0", "#ffffff", alt: "Bld_apts2"),
      // ---- Gull Point (two columns east): the docks ----
      new LotDef(5, 0, Lot.Warehouse, S, "wh1", null, new[] { "sign.wh.name", "sign.wh.bay1" }, "#2d3e6b", "#ffffff"),
      new LotDef(6, 0, Lot.Yard, S),
      new LotDef(5, 1, Lot.Yard, N),
      new LotDef(6, 1, Lot.Warehouse, S, "wh2", null, new[] { "sign.wh.name", "sign.wh.bay2" }, "#2d3e6b", "#ffffff"),
      new LotDef(5, 2, Lot.Model, N, "harborauto", "Bld_garage_v2", new[] { "sign.harborauto.name", "sign.harborauto.tag" }, "#2f7fe0", "#ffffff"),
      new LotDef(6, 2, Lot.Warehouse, N, "wh3", null, new[] { "sign.wh.name", "sign.wh.bay3" }, "#2d3e6b", "#ffffff"),
      new LotDef(5, 3, Lot.Warehouse, S, "wh4", null, new[] { "sign.wh.name", "sign.wh.bay4" }, "#9c4a3a", "#ffffff"),
      new LotDef(6, 3, Lot.Model, S, "coldstore", "Bld_depot", new[] { "sign.coldstore.name", "sign.coldstore.tag" }, "#2d3e6b", "#eaf7ff"),
      new LotDef(5, 4, Lot.Yard, N),
      new LotDef(6, 4, Lot.Warehouse, N, "wh5", null, new[] { "sign.wh.name", "sign.wh.bay5" }, "#9c4a3a", "#ffffff"),
      new LotDef(5, 5, Lot.Model, S, "crab", "Bld_diner_v2", new[] { "sign.crab.name", "sign.crab.tag" }, "#e2574c", "#ffffff"),
      new LotDef(6, 5, Lot.Yard, S),
    };

    /// <summary>Gull Park (the Old Side's green).</summary>
    public Rect gullPark;

    static readonly string[] HOUSE_WALLS = { "#e8d6b0", "#c9dde0", "#e6c3b4", "#d4e0c0", "#efe6d2", "#d8cbe3", "#f0d9a8" };
    static readonly string[] HOUSE_ROOFS = { "#9c5a42", "#7d6b5d", "#a8764e", "#6b7684" };
    static readonly string[] CONTAINERS = { "#9c4a3a", "#3f6c8f", "#4f7d5a", "#c07a35", "#8a8f96", "#7a4f6e" };
    static readonly string[] CAR_COLS = { "#ff7b54", "#5ec2ff", "#ffd23f", "#9b7bff", "#5ee6a0", "#ff8fc7", "#e9e4d8" };

    void BuildDistricts()
    {
      foreach (var l in LOTS)
      {
        var b = GBlockRect(l.i, l.j);
        switch (l.kind)
        {
          case Lot.Model:
            var bld = MakeBuilding(Reuse(l)); buildings[l.id] = bld;
            if (bld.def.model == "Bld_motel_b") MotelBColliders(bld);
            break;
          case Lot.Houses:
            if (TownLayout.HouseLotFace(l.i, l.j) != l.face) Debug.LogWarning("[Town] house lot " + l.i + "," + l.j + " is not in TownLayout's hiding table"); // loc-ok: log text
            Houses(l, b); break;
          case Lot.Warehouse: Warehouse(l, b); break;
          case Lot.Yard:
            if (!TownLayout.IsYardLot(l.i, l.j)) Debug.LogWarning("[Town] yard lot " + l.i + "," + l.j + " is not in TownLayout's hiding table"); // loc-ok: log text
            Yard(l, b); break;
          case Lot.Park: GullPark(b); break;
          case Lot.Gas: GasStation(l, b); break;
        }
        // a parked car on the front kerb of every third lot (same kerb-edge rule as the core's cars)
        int seed = l.i * 7 + l.j * 3;
        if (seed % 3 == 0)
        {
          if (l.face > 0) Car(new Vector3(b.center.x + 8, 0, b.yMax - 0.7f), 0, CAR_COLS[seed % CAR_COLS.Length]);
          else Car(new Vector3(b.center.x - 8, 0, b.yMin + 0.7f), 180, CAR_COLS[seed % CAR_COLS.Length]);
        }
      }
      Waterfront();
      Bluffs();
      DistrictFurniture();
    }

    // wave 6 strip malls (buildings.py STRIP_H / build_strip): wall, trim, height (the collider and the primitive fallback)
    static readonly string[] STRIP_LOOK = { "Bld_strip_a", "#e6dcc6", "#2f8f83", "6", "Bld_strip_b", "#ecd6c0", "#8a5a44", "7" };

    /// <summary>A model on a district block: a core model's def height and colours (collider, primitive fallback), or a
    /// strip mall's, a new id and sign, the lot's facing. A variant missing from Resources/Art falls back to l.alt, then
    /// (facade variants Bld_diner_v1 ...) to its core model; core models keep the M1 lots' look untouched.</summary>
    static BuildingDef Reuse(LotDef l)
    {
      string model = l.model;
      if (!SnowArt.Has(model) && l.alt != null) model = l.alt;
      if (!SnowArt.Has(model) && FacadeBase(model) != null) model = FacadeBase(model);
      string wall = "#e9e4d8", trim = "#8a8279"; float h = 7;
      string coreId = CoreId(model);
      foreach (var d in DEFS) if (d.id == coreId) { wall = d.wall; trim = d.trim; h = d.h; }
      for (int k = 0; k + 3 < STRIP_LOOK.Length; k += 4)
        if (STRIP_LOOK[k] == model) { wall = STRIP_LOOK[k + 1]; trim = STRIP_LOOK[k + 2]; h = float.Parse(STRIP_LOOK[k + 3], System.Globalization.CultureInfo.InvariantCulture); }
      var def = new BuildingDef(l.id, l.i, l.j, l.sign, wall, trim, h, l.signBg, l.signFg);
      def.model = model; def.face = l.face; def.full = true;
      return def;
    }

    /// <summary>"Bld_diner_v1" -> "Bld_diner" (buildings.py FACADE variants), else null.</summary>
    static string FacadeBase(string model)
    {
      int k = model.LastIndexOf("_v", System.StringComparison.Ordinal);
      if (k <= 4 || k + 2 >= model.Length) return null;
      for (int i = k + 2; i < model.Length; i++) if (!char.IsDigit(model[i])) return null;
      return model.Substring(0, k);
    }

    /// <summary>The Town DEFS id a model's height and colours come from: "Bld_motel" / "Bld_motel_b" / "Bld_diner_v2" ->
    /// "motel" / "motel" / "diner" (a suffix after the core id is a variant of it).</summary>
    static string CoreId(string model)
    {
      string id = (FacadeBase(model) ?? model).Substring(4);
      foreach (var d in DEFS) if (d.id == id) return id;
      int u = id.IndexOf('_');
      return u > 0 ? id.Substring(0, u) : id;
    }

    // Bld_motel_b (buildings.py build_motel_b, Blender x / y -> local -x / -z): the L of the back wing (local z -9.3..-1.3)
    // and the side wing (local x 5.8..13.8, z -1.3..9.3) leaves the forecourt and its galleries open; the two exterior
    // stairs (MB_STAIR1 / MB_STAIR2) and the vacancy pylon (MB_PYLON) are solid. Heights: walls and roof to 7.
    static readonly float[] MOTEL_B_BOXES = {
      // centre x, centre z, size x, size z, height
      0f, -5.3f, 27.6f, 8.0f, 7f,
      9.8f, 4.0f, 8.0f, 10.6f, 7f,
      -10.7f, 1.1f, 5.4f, 1.1f, 3.3f,
      3.4f, 3.2f, 1.1f, 5.4f, 3.3f,
      -12.6f, 8.6f, 0.6f, 0.6f, 7f,
    };

    /// <summary>Replaces MakeBuilding's full-footprint box with Bld_motel_b's L, stairs and pylon, so the forecourt
    /// (parking and the ground-floor galleries) is walkable.</summary>
    void MotelBColliders(Building b)
    {
      BoxCollider full = null;
      foreach (Transform c in b.root) if (c.name == "collider") { full = c.GetComponent<BoxCollider>(); if (full != null) break; }
      if (full == null) return;   // primitive fallback: keep its box
      var F = MOTEL_B_BOXES;
      full.center = new Vector3(F[0], F[4] / 2, F[1]); full.size = new Vector3(F[2], F[4], F[3]);
      for (int k = 5; k + 4 < F.Length; k += 5)
        Collider(b.root, new Vector3(F[k], F[k + 4] / 2, F[k + 1]), new Vector3(F[k + 2], F[k + 4], F[k + 3]));
    }

    /// <summary>Swaps the SNX_&lt;role&gt; slot of a spawned variant (SnowArt.Spawn painted it flat in hex) for the town
    /// surface in that tint, once the surface is baked (TownMaterials.Get is null until then: the flat colour stays).</summary>
    static void Retint(Transform art, string role, string surface, string hex)
    {
      if (art == null) return;
      var m = TownMaterials.Get(surface, hex, hex);
      if (m == null) return;
      string key = "SNX_" + role + "#";
      foreach (var r in art.GetComponentsInChildren<Renderer>(true))
      {
        var sm = r.sharedMaterials; bool hit = false;
        for (int i = 0; i < sm.Length; i++)
          if (sm[i] != null && sm[i].name.StartsWith(key, System.StringComparison.Ordinal)) { sm[i] = m; hit = true; }
        if (hit) r.sharedMaterials = sm;
      }
    }

    /// <summary>A variant model with its SNX_ slots coloured and retinted: slots = (role, town surface, hex) triples.</summary>
    static Transform SpawnVariant(string name, Transform parent, Vector3 pos, float yaw, params string[] slots)
    {
      var colors = new Dictionary<string, string>();
      for (int k = 0; k + 2 < slots.Length; k += 3) colors[slots[k]] = slots[k + 2];
      var art = SnowArt.Spawn(name, parent, pos, yaw, 1, true, colors);
      for (int k = 0; k + 2 < slots.Length; k += 3) Retint(art, slots[k], slots[k + 1], slots[k + 2]);
      return art;
    }

    /// <summary>The text sign in front of a model's SignBoard (as MakeBuilding), else at fallback (g local).</summary>
    static void SignOn(Transform g, Transform art, string[] lines, string bg, string fg, float w, float h, Vector3 fallback)
    {
      var board = SnowArt.Find(art, "SignBoard");
      var br = board != null ? board.GetComponent<Renderer>() : null;
      Vector3 pos = fallback;
      if (br != null)
      {
        Vector3 c = g.InverseTransformPoint(br.bounds.center);
        pos = new Vector3(c.x, c.y, c.z + br.bounds.extents.z + 0.12f);
      }
      Shapes.Sign(g, lines, bg, fg, w, h, pos);
    }

    // ---- lot builders -------------------------------------------------------------------------------

    /// <summary>The lot's holder: at the centre of the block's BuildingInset rectangle, turned so local +z faces the
    /// lot's street (as MakeBuilding). Local half extents of that rectangle: hw across, hd deep.</summary>
    Transform LotRoot(string name, Rect b, int face, out float hw, out float hd)
    {
      float inset = SIDE + 1.2f;
      hw = (b.width - 2 * inset) / 2; hd = (b.height - 2 * inset) / 2;
      var g = new GameObject(name).transform; g.SetParent(root, false);
      g.localPosition = new Vector3(b.center.x, 0, b.center.y);
      g.localRotation = Quaternion.Euler(0, face > 0 ? 0 : 180, 0);
      return g;
    }

    /// <summary>A painted solid: a low-poly rounded box standing on pos (local), with the town material for surface in
    /// tint (flat colour until baked) and a box collider.</summary>
    static GameObject Block(Transform g, float w, float h, float d, Vector3 pos, string surface, string tint, bool solid = true)
    {
      var go = Shapes.RBox(g, w, h, d, Mathf.Min(0.25f, Mathf.Min(w, d) * 0.2f), tint, pos, 0.3f, 0f, 3);
      Paint(go, surface, tint);
      if (solid) Collider(g, pos + new Vector3(0, h / 2, 0), new Vector3(w, h, d));
      return go;
    }

    /// <summary>The town material for surface tinted hex on a piece (Ground keeps the surface tint; walls need theirs).</summary>
    static GameObject Paint(GameObject go, string surface, string hex)
    {
      var m = TownMaterials.Get(surface, hex, hex);
      if (m != null) go.GetComponent<MeshRenderer>().sharedMaterial = m;
      return go;
    }

    // Bld_house_c / _a / _b by v % 3 (0 = the two-storey house, as the primitive version), and their wall tops
    // (buildings.py HOUSE_EAVE): the house collider's height.
    static readonly string[] HOUSE_MODELS = { "Bld_house_c", "Bld_house_a", "Bld_house_b" };
    static readonly float[] HOUSE_H = { 6.3f, 3.5f, 3.5f };

    /// <summary>Old Side houses: three 8 x 9 m houses on the street side with 1.8 m gaps between them (cut-throughs to
    /// the backyards), and a 1.7 m hedge along the back with a 3 m gap in the middle. The hedge and houses block a
    /// cop's sight line (1.5 m), so the backyards are hiding spots with three ways out.</summary>
    void Houses(LotDef l, Rect b)
    {
      float hw, hd;
      var g = LotRoot("Houses " + l.i + "," + l.j, b, l.face, out hw, out hd);
      int seed = l.i * 31 + l.j * 17;
      const float W = 8f, D = 9f, Gap = 1.8f;
      for (int k = 0; k < 3; k++)
      {
        int v = seed + k * 5, kind = v % 3;
        float x = -hw + W / 2 + k * (W + Gap), z = hd - 3f - D / 2;
        string wall = HOUSE_WALLS[v % HOUSE_WALLS.Length], roof = HOUSE_ROOFS[v % HOUSE_ROOFS.Length];
        var house = new GameObject("house").transform; house.SetParent(g, false); house.localPosition = new Vector3(x, 0, z);
        bool porch = false;
        if (SnowArt.Has(HOUSE_MODELS[kind]))
        {
          SpawnVariant(HOUSE_MODELS[kind], house, Vector3.zero, 0, "wall", "M_WoodSiding_Paint", wall, "roof", "M_Roof_ClayTile", roof);
          float h = HOUSE_H[kind];
          Collider(house, new Vector3(0, h / 2, 0), new Vector3(W, h, D));
          // front (+z) porches: a's stoop, b's full-width railed porch (chest-high cover), c's entry slab and columns
          if (kind == 1) Collider(house, new Vector3(0, 0.25f, D / 2 + 0.7f), new Vector3(2.2f, 0.5f, 1.4f));
          else if (kind == 2) { Collider(house, new Vector3(0, 0.7f, D / 2 + 1f), new Vector3(8.2f, 1.4f, 2f)); porch = true; }
          else
          {
            Collider(house, new Vector3(-1.8f, 0.25f, D / 2 + 0.9f), new Vector3(2.8f, 0.5f, 1.8f));
            foreach (float cx in new[] { -3f, -0.6f }) Collider(house, new Vector3(cx, 1.5f, D / 2 + 1.6f), new Vector3(0.3f, 3f, 0.3f));
          }
        }
        else HouseBoxes(house, v % 3 == 0 ? 6.2f : 4.2f, wall, roof);
        // a bin in the front yard's corner (not where b's porch is)
        if (v % 2 == 0 && !porch) Solid(SnowArt.Spawn("Prop_Trash", g, new Vector3(x + W / 2 - 0.6f, 0.25f, hd - 1.2f), 0, 1, false));
      }
      // back hedge with a gate gap (inside the inset rectangle)
      float seg = (2 * hw - 3f) / 2;
      foreach (int sx in new[] { -1, 1 })
        Block(g, seg, 1.7f, 0.8f, new Vector3(sx * (1.5f + seg / 2), 0.25f, -hd + 0.4f), "M_Grass_Dry", "#4f7a3f");
    }

    /// <summary>Primitive house (fallback when the Bld_house_* models are missing): siding box, plinth, hip roof cone,
    /// door, step and windows, with the house collider.</summary>
    static void HouseBoxes(Transform house, float h, string wall, string roof)
    {
      const float W = 8f, D = 9f;
      Block(house, W, h, D, Vector3.zero, "M_WoodSiding_Paint", wall);
      Block(house, W + 0.3f, 0.6f, D + 0.3f, Vector3.zero, "M_Brick_Beige", Shade(wall, -45), false);
      // hip roof: a four-sided cone turned 45 degrees, stretched to the house's depth
      var rh = new GameObject("roof").transform; rh.SetParent(house, false); rh.localPosition = new Vector3(0, h, 0); rh.localScale = new Vector3(1, 1, D / W);
      var cone = Shapes.Cone(rh, (W / 2 + 0.6f) * 1.4142f, 2.4f, roof, Vector3.zero, 4);
      cone.transform.localRotation = Quaternion.Euler(0, 45, 0);
      Paint(cone, "M_Roof_ClayTile", roof);
      // front: door, step, two windows (upstairs too on the tall ones)
      Paint(Shapes.RBox(house, 1.2f, 2.2f, 0.2f, 0.06f, "#6b4a33", new Vector3(0, 0, D / 2 + 0.05f), 0.3f, 0f, 2), "M_Wood_Door", "#6b4a33");
      Shapes.RBox(house, 2.2f, 0.25f, 1.2f, 0.06f, "#cfc8b8", new Vector3(0, 0, D / 2 + 0.6f), 0.3f, 0f, 2);
      for (int f = 0; f < (h > 5 ? 2 : 1); f++)
        foreach (float wx in new[] { -2.4f, 2.4f })
          Paint(Shapes.Box(house, new Vector3(1.4f, 1.2f, 0.08f), "#8fdcff", new Vector3(wx, 1.9f + f * 2.4f, D / 2 + 0.04f)), "M_Glass_Window", "#2b3640");
    }

    /// <summary>Gull Point warehouse: a 27.6 x 18.6 x 9 m corrugated shed on the building footprint (as MakeBuilding), two
    /// roll doors (over loading docks on the Bld_warehouse model), an office door, a sign and pallet stacks.</summary>
    void Warehouse(LotDef l, Rect b)
    {
      float hw, hd;
      var g = LotRoot("Warehouse " + l.id, b, l.face, out hw, out hd);
      const float W = 27.6f, D = 18.6f, H = 9f;
      float zc = hd - 3f - D / 2;  // front 3 m in from the inset edge, like the core buildings
      string[] tints = { "#a9b4bd", "#b98a6a", "#8fa79a", "#b0a48c" };
      string tint = tints[(l.i + l.j) % tints.Length];
      float front = zc + D / 2;
      var art = SnowArt.Has("Bld_warehouse") ? SpawnVariant("Bld_warehouse", g, new Vector3(0, 0, zc), 0, "wall", "M_Metal_Corrugated", tint) : null;
      if (art != null)
      {
        // the shed (walls to the 8.4 m eave, roof to 9.6 m: the 9 m collider as before), two loading docks (1.2 m
        // cover) in front of the roll doors (buildings.py WH_DOCK / WH_DOOR_X), pallet stacks beside the docks
        Collider(g, new Vector3(0, H / 2, zc), new Vector3(W, H, D));
        foreach (float dx in new[] { -6.9f, 6.9f })
        {
          Collider(g, new Vector3(dx, 0.6f, front + 1.2f), new Vector3(5.6f, 1.2f, 2.4f));
          Block(g, 1.2f, 1.4f, 1.2f, new Vector3(dx + Mathf.Sign(dx) * 4.1f, 0.25f, front + 1.4f), "M_Wood_Boardwalk", "#b08a5a");
        }
        SignOn(g, art, SignText(l.sign), l.signBg, l.signFg, 9, 2.2f, new Vector3(0, H - 2f, front + 0.25f));
      }
      else
      {
        Block(g, W, H, D, new Vector3(0, 0, zc), "M_Metal_Corrugated", tint);
        Block(g, W + 0.3f, 0.9f, D + 0.3f, new Vector3(0, 0, zc), "M_Stucco_Weathered", "#9a958c", false);
        Block(g, W + 0.6f, 0.5f, D + 0.6f, new Vector3(0, H - 0.2f, zc), "M_Roof_Flat", "#b8b4ac", false);
        foreach (float dx in new[] { -7f, 7f })
        {
          Paint(Shapes.Box(g, new Vector3(5f, 4.6f, 0.2f), "#5a6470", new Vector3(dx, 2.3f, front + 0.06f)), "M_Metal_Painted", "#5a6470");
          Block(g, 1.2f, 1.4f, 1.2f, new Vector3(dx + 3.4f, 0.25f, front + 1.4f), "M_Wood_Boardwalk", "#b08a5a");
        }
        Paint(Shapes.RBox(g, 1.3f, 2.4f, 0.2f, 0.06f, "#6b4a33", new Vector3(0, 0, front + 0.05f), 0.3f, 0f, 2), "M_Wood_Door", "#6b4a33");
        Shapes.Sign(g, SignText(l.sign), l.signBg, l.signFg, 9, 2.2f, new Vector3(0, H - 2f, front + 0.25f));
      }
      var w = new Vector3(b.center.x, 0, b.center.y + (l.face > 0 ? 1 : -1) * zc);
      buildings[l.id] = new Building
      {
        def = new BuildingDef(l.id, l.i, l.j, l.sign, tint, "#5a6470", H, l.signBg, l.signFg) { face = l.face, full = true },
        footprint = new Rect(w.x - W / 2, w.z - D / 2, W, D),
        door = new Vector3(w.x, 0, w.z + l.face * (D / 2 + 2.6f)), outward = l.face, root = g,
      };
    }

    /// <summary>Gull Point container yard: an asphalt lot with three rows of shipping containers (one or two high, a slot
    /// sometimes empty) and 3.5 m aisles between them, plus a guard booth. Every container is taller than a cop's sight
    /// line, so the yard is a maze to break line of sight in.</summary>
    void Yard(LotDef l, Rect b)
    {
      float hw, hd;
      var g = LotRoot("Yard " + l.i + "," + l.j, b, l.face, out hw, out hd);
      Ground(Shapes.Box(g, new Vector3(2 * hw + 4f, 0.02f, 2 * hd + 4f), "#5b5d63", new Vector3(0, 0.26f, 0)), "M_Asphalt_Lot", "#5b5d63");
      var rng = new System.Random(l.i * 101 + l.j * 13);
      const float CL = 6.1f, CW = 2.44f, CH = 2.6f;
      foreach (float z in new[] { -7f, -1f, 5f })
        foreach (float x in new[] { -9.7f, 0f, 9.7f })
        {
          if (rng.NextDouble() < 0.18) continue;  // an empty slot: a way through the row
          int high = rng.NextDouble() < 0.4 ? 2 : 1;
          for (int k = 0; k < high; k++)
          {
            string c = CONTAINERS[rng.Next(CONTAINERS.Length)];
            Container(g, new Vector3(x + (k == 1 ? 0.3f : 0), 0.25f + k * CH, z), c, k == 0);
          }
          if (high == 2) Collider(g, new Vector3(x, 0.25f + CH * 1.5f, z), new Vector3(CL, CH, CW));
        }
      Block(g, 2.4f, 2.6f, 2.4f, new Vector3(11.5f, 0.25f, 8.6f), "M_Stucco_Weathered", "#d8d2c4");
      Shapes.RBox(g, 2.8f, 0.25f, 2.8f, 0.08f, "#8a8279", new Vector3(11.5f, 2.85f, 8.6f), 0.3f, 0f, 2);
    }

    /// <summary>One shipping container standing on pos (g local, long axis x): Bld_container painted c (doors to +x or -x
    /// by position, no extra random draw), else a corrugated box; with its collider when solid.</summary>
    static void Container(Transform g, Vector3 pos, string c, bool solid)
    {
      const float CL = 6.1f, CW = 2.44f, CH = 2.6f;
      if (SnowArt.Has("Bld_container"))
      {
        float yaw = (Mathf.RoundToInt(pos.x * 3 + pos.z * 7) & 1) == 0 ? 0 : 180;
        SpawnVariant("Bld_container", g, pos, yaw, "paint", "M_Metal_Corrugated", c);
        if (solid) Collider(g, pos + new Vector3(0, CH / 2, 0), new Vector3(CL, CH, CW));
      }
      else Block(g, CL, CH, CW, pos, "M_Metal_Corrugated", c, solid);
    }

    /// <summary>Gull Park: grass, crossing paths, palms, benches and bins (the Old Side's green, a busy selling spot).</summary>
    void GullPark(Rect b)
    {
      gullPark = b;
      Ground(Shapes.RBox(root, b.width - 2, 0.35f, b.height - 2, 0.2f, "#88d66e", new Vector3(b.center.x, 0, b.center.y), 0.1f), "M_Grass_Dry", "#88d66e");
      Ground(Shapes.Box(root, new Vector3(b.width - 2, 0.05f, 3), "#ecd9a8", new Vector3(b.center.x, 0.37f, b.center.y)), "M_Sidewalk_Pavers", "#ecd9a8");
      Ground(Shapes.Box(root, new Vector3(3, 0.05f, b.height - 2), "#ecd9a8", new Vector3(b.center.x, 0.37f, b.center.y)), "M_Sidewalk_Pavers", "#ecd9a8");
      float[,] pp = { { 7, 7 }, { 29, 6 }, { 6, 23 }, { 31, 24 }, { 12, 15 }, { 25, 11 }, { 23, 22 } };
      for (int k = 0; k < pp.GetLength(0); k++) Palm(new Vector3(b.xMin + pp[k, 0], 0.35f, b.yMin + pp[k, 1]), (int)(pp[k, 0] * 3 + pp[k, 1]) % 5);
      float cx = b.center.x, cz = b.center.y, y = 0.35f;
      if (SnowArt.Has("Prop_Bench"))
      {
        Solid(SnowArt.Spawn("Prop_Bench", root, new Vector3(cx + 6, y, cz + 2.4f), 180));
        Solid(SnowArt.Spawn("Prop_Bench", root, new Vector3(cx - 6, y, cz - 2.4f), 0));
        Solid(SnowArt.Spawn("Prop_Bench", root, new Vector3(cx + 2.4f, y, cz + 9), 90));
      }
      if (SnowArt.Has("Prop_Trash")) Solid(SnowArt.Spawn("Prop_Trash", root, new Vector3(cx + 8.5f, y, cz + 2.4f), 180, 1, false));
      // a low stone plinth with a gull-grey Snowcap can: the park's landmark, seen down Old Side's main street
      var g = new GameObject("can monument").transform; g.SetParent(root, false); g.localPosition = new Vector3(cx, y, cz);
      Block(g, 3.2f, 1f, 3.2f, Vector3.zero, "M_Stucco_Weathered", "#d8d2c4");
      Shapes.Cyl(g, 0.7f, 2.4f, "#2f7fe0", new Vector3(0, 2.2f, 0));
      Shapes.Cyl(g, 0.68f, 0.15f, "#cfd8e0", new Vector3(0, 3.45f, 0));
      Collider(g, new Vector3(0, 2.2f, 0), new Vector3(1.4f, 2.4f, 1.4f));
    }

    /// <summary>Palm Strip gas station: asphalt lot, a kiosk at the back, a canopy over two pumps at the front (one
    /// Bld_gas model with a price pylon, or primitives).</summary>
    void GasStation(LotDef l, Rect b)
    {
      float hw, hd;
      var g = LotRoot("Gas " + l.id, b, l.face, out hw, out hd);
      Ground(Shapes.Box(g, new Vector3(2 * hw + 4f, 0.02f, 2 * hd + 4f), "#5b5d63", new Vector3(0, 0.26f, 0)), "M_Asphalt_Lot", "#5b5d63");
      const float KW = 12f, KH = 4.2f, KD = 7f;
      float kz = -hd + KD / 2 + 0.2f;
      float cz = 4f;
      // Bld_gas is laid out in this lot space (buildings.py GAS_KIOSK / GAS_CANOPY / GAS_POSTS / GAS_PUMPS_X / GAS_PYLON)
      var art = SnowArt.Has("Bld_gas") ? SpawnVariant("Bld_gas", g, Vector3.zero, 0, "brand", "M_Metal_Painted", l.signBg) : null;
      if (art != null)
      {
        Collider(g, new Vector3(-4f, 0.25f + KH / 2, kz), new Vector3(KW, KH, KD));
        SignOn(g, art, SignText(l.sign), l.signBg, l.signFg, 7, 1.8f, new Vector3(-4f, KH + 1.1f, kz + KD / 2 + 0.2f));
        Collider(g, new Vector3(12f, 3f, 8.6f), new Vector3(1.4f, 6f, 0.7f));   // price pylon
      }
      else
      {
        Block(g, KW, KH, KD, new Vector3(-4f, 0.25f, kz), "M_Stucco_Paint", "#e8e2d0");
        Block(g, KW + 0.5f, 0.4f, KD + 0.5f, new Vector3(-4f, 0.25f + KH - 0.1f, kz), "M_Roof_Flat", "#b8b4ac", false);
        Paint(Shapes.Box(g, new Vector3(6f, 2.2f, 0.1f), "#8fdcff", new Vector3(-5f, 1.6f, kz + KD / 2 + 0.05f)), "M_Glass_Storefront", "#2b3640");
        Shapes.Sign(g, SignText(l.sign), l.signBg, l.signFg, 7, 1.8f, new Vector3(-4f, KH + 1.1f, kz + KD / 2 + 0.2f));
        // canopy (no collider: it is above every head) on four posts, two pumps under it
        var canopy = Shapes.RBox(g, 14f, 0.7f, 8f, 0.15f, "#f4f1ea", new Vector3(3f, 4.6f, cz), 0.3f, 0f, 2);
        Paint(canopy, "M_Metal_Painted", "#f4f1ea");
        Paint(Shapes.Box(g, new Vector3(14.1f, 0.35f, 8.1f), l.signBg, new Vector3(3f, 5.0f, cz)), "M_Metal_Painted", l.signBg);
        foreach (float px in new[] { -3f, 9f }) foreach (float pz in new[] { cz - 3.2f, cz + 3.2f }) Shapes.Cyl(g, 0.22f, 4.6f, "#d8d2c4", new Vector3(px, 2.3f, pz));
      }
      foreach (float px in new[] { -3f, 9f }) foreach (float pz in new[] { cz - 3.2f, cz + 3.2f })
          Collider(g, new Vector3(px, 2.3f, pz), new Vector3(0.45f, 4.6f, 0.45f));
      foreach (float px in new[] { 0.5f, 5.5f })
      {
        if (art != null)
        {
          Collider(g, new Vector3(px, 0.4f, cz), new Vector3(1f, 0.3f, 2.4f));        // island
          Collider(g, new Vector3(px, 1.4f, cz), new Vector3(0.8f, 1.7f, 0.6f));      // pump
          foreach (float bz in new[] { cz - 1.4f, cz + 1.4f }) Collider(g, new Vector3(px, 0.5f, bz), new Vector3(0.25f, 1f, 0.25f));   // bollards
        }
        else
        {
          Block(g, 1f, 0.3f, 2.4f, new Vector3(px, 0.25f, cz), "M_Curb", "#cfc8b8");
          Block(g, 0.8f, 1.7f, 0.6f, new Vector3(px, 0.55f, cz), "M_Metal_Painted", l.signBg);
        }
      }
      buildings[l.id] = new Building
      {
        def = new BuildingDef(l.id, l.i, l.j, l.sign, "#e8e2d0", l.signBg, KH, l.signBg, l.signFg) { face = l.face, full = true },
        footprint = new Rect(b.center.x - 4f - KW / 2, b.center.y + l.face * kz - KD / 2, KW, KD),
        door = new Vector3(b.center.x - 4f, 0, b.center.y + l.face * (kz + KD / 2 + 2.6f)), outward = l.face, root = g,
      };
    }

    // ---- edges ----------------------------------------------------------------------------------------

    /// <summary>Gull Point's waterfront: a concrete quay over the beach east of road x 184 and along the east edge, with
    /// bollards on the water side, a few container stacks clear of the beach walk line, and the sea to the east.</summary>
    void Waterfront()
    {
      float x0 = RX[RX.Length - 1] + ROAD / 2, x1 = TownLayout.MaxX + 2f, zs = Shore + 1f;
      float zq = RZ[RZ.Length - 1] + ROAD / 2;
      Ground(Shapes.Box(root, new Vector3(x1 - x0, 0.25f, zs - zq), "#cfcac0", new Vector3((x0 + x1) / 2, 0.125f, (zq + zs) / 2)), "M_Sidewalk_Concrete", "#cfcac0");
      Collider(root, new Vector3((x0 + x1) / 2, 0.125f, (zq + zs) / 2), new Vector3(x1 - x0, 0.25f, zs - zq));
      float ex0 = GX[GX.Length - 1] + ROAD / 2, nz = TownLayout.MinZ - 1f;
      Ground(Shapes.Box(root, new Vector3(x1 - ex0, 0.25f, zq - nz), "#cfcac0", new Vector3((ex0 + x1) / 2, 0.125f, (nz + zq) / 2)), "M_Sidewalk_Concrete", "#cfcac0");
      Collider(root, new Vector3((ex0 + x1) / 2, 0.125f, (nz + zq) / 2), new Vector3(x1 - ex0, 0.25f, zq - nz));
      // the east sea (the south sea is Town.water)
      // stops at the shore so it never overlaps (and z-fights) the south sea
      var east = Shapes.Box(root, new Vector3(140, 0.2f, Shore - (nz - 40)), "#3cc4d0", new Vector3(x1 + 70, 0.05f, (nz - 40 + Shore) / 2));
      east.GetComponent<MeshRenderer>().sharedMaterial = Shapes.Mat("#3cc4d0", 0.85f, 0.1f);
      for (float x = x0 + 4; x < x1 - 2; x += 10) Bollard(new Vector3(x, 0.25f, zs - 1.2f));
      for (float z = nz + 6; z < zq; z += 12) Bollard(new Vector3(TownLayout.MaxX - 1.2f, 0.25f, z));  // inside the east wall
      // container stacks on the quay, south of the beach walk line (BeachLineZ + clearance)
      var rng = new System.Random(77);
      foreach (float x in new[] { 205f, 228f, 262f })
      {
        int high = rng.Next(1, 3);
        for (int k = 0; k < high; k++)
        {
          string c = CONTAINERS[rng.Next(CONTAINERS.Length)];
          Container(root, new Vector3(x, 0.25f + k * 2.6f, TownLayout.BeachLineZ + 4.5f), c, false);
        }
        Collider(root, new Vector3(x, 0.25f + high * 1.3f, TownLayout.BeachLineZ + 4.5f), new Vector3(6.1f, high * 2.6f, 2.44f));
      }
    }

    void Bollard(Vector3 pos)
    {
      Shapes.Cyl(root, 0.3f, 0.8f, "#3a3f47", pos + new Vector3(0, 0.4f, 0));
      Collider(root, pos + new Vector3(0, 0.4f, 0), new Vector3(0.6f, 0.8f, 0.6f));
    }

    /// <summary>Dry grassy bluffs past the north and west edge walls, so the town ends in land, not a sand void.
    /// Outside the walls: no colliders, never walked.</summary>
    void Bluffs()
    {
      var rng = new System.Random(5);
      float n = TownLayout.MinZ - 8f, w = TownLayout.MinX - 8f;
      for (float x = w - 20; x < TownLayout.MaxX + 10; x += 34)
      {
        float h = 7f + (float)rng.NextDouble() * 9f, d = 30f + (float)rng.NextDouble() * 20f;
        Ground(Shapes.RBox(root, 40f, h, d, 4f, "#9aa36a", new Vector3(x, -0.5f, n - d / 2), 0.1f, 0f, 3), "M_Grass_Dry", "#9aa36a");
      }
      for (float z = n; z < RZ[RZ.Length - 1] + 2; z += 34)
      {
        float h = 6f + (float)rng.NextDouble() * 8f, d = 30f + (float)rng.NextDouble() * 16f;
        Ground(Shapes.RBox(root, d, h, 40f, 4f, "#9aa36a", new Vector3(w - d / 2, -0.5f, z), 0.1f, 0f, 3), "M_Grass_Dry", "#9aa36a");
      }
    }

    /// <summary>Hydrants at a few district crossings, (+x, -z) of the crossing like the core's (clear of the lamps).</summary>
    void DistrictFurniture()
    {
      if (!SnowArt.Has("Prop_Hydrant")) return;
      float c = ROAD / 2 + 0.8f;
      int[,] at = { { 0, 2 }, { 0, 5 }, { 2, 1 }, { 4, 0 }, { 3, 2 }, { 6, 2 }, { 6, 5 }, { 5, 4 } };
      for (int k = 0; k < at.GetLength(0); k++)
        Solid(SnowArt.Spawn("Prop_Hydrant", root, new Vector3(GX[at[k, 0]] + c, 0.25f, GZ[at[k, 1]] - c), 45, 1, false));
    }
  }
}
