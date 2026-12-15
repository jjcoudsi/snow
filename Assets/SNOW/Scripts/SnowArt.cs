// PROTOTYPE - NOT FOR PRODUCTION
// Loads the Blender-made models from Resources/Art (built by Tools/Blender/*.py) and makes them
// look right in URP whatever the import settings: fixes axis/scale from the _fwd/_up markers and
// rebuilds materials from their names (SN_<hex>[_m<metal>][_s<smooth>][_e]).
// Also: SNX_ slot recolouring (looks, outfits, product bands) and the two M1 interiors (Room 7, Lefty's door).
using System.Collections.Generic;
using UnityEngine;

namespace Snow
{
  public static class SnowArt
  {
    static string DefaultSlot(string role)
    {
      if (role == "shirt") return "#ff7f6e";
      if (role == "pants") return "#3a4256";
      if (role == "skin") return "#f2c49b";
      if (role == "hat") return "#e04848";
      if (role == "hair") return "#2a1d14";
      if (role == "sleeve") return "#e0802b";
      if (role == "cuff") return "#b85f18";
      if (role == "product") return ProductBand(null);
      return "#cccccc";
    }

    static string Valid(string hex)
    {
      Color c;
      if (ColorUtility.TryParseHtmlString(hex, out c)) return hex;
      Debug.LogWarning("SnowArt: bad colour '" + hex + "'"); return "#ff00ff";
    }

    static readonly Dictionary<string, GameObject> cache = new Dictionary<string, GameObject>();
    static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
    static readonly Dictionary<Material, string> slotRole = new Dictionary<Material, string>();

    /// <summary>True when Resources/Art/name exists.</summary>
    public static bool Has(string name) { return Load(name) != null; }

    static GameObject Load(string name)
    {
      GameObject g;
      if (!cache.TryGetValue(name, out g)) { g = Resources.Load<GameObject>("Art/" + name); cache[name] = g; }
      return g;
    }

    /// <summary>Instantiates Art/name under parent, facing parent's +Z, base at local origin. Null if missing.</summary>
    public static Transform Spawn(string name, Transform parent, Vector3 pos, float yawDeg = 0, float scale = 1, bool shadows = true)
    {
      return Spawn(name, parent, pos, yawDeg, scale, shadows, null);
    }

    /// <summary>As Spawn, swapping each SNX_&lt;role&gt; material for colors[role] (a cached material per role and colour).
    /// Builds a LODGroup when the model has &lt;Part&gt;_LOD1 meshes.</summary>
    public static Transform Spawn(string name, Transform parent, Vector3 pos, float yawDeg, float scale, bool shadows, Dictionary<string, string> colors)
    {
      var src = Load(name);
      if (src == null) return null;
      var holder = new GameObject(name).transform;
      holder.SetParent(parent, false); holder.localPosition = pos; holder.localRotation = Quaternion.Euler(0, yawDeg, 0); holder.localScale = Vector3.one * scale;
      var inst = Object.Instantiate(src, holder, false).transform;
      inst.name = "model"; inst.localPosition = Vector3.zero;
      Quaternion importRot = inst.localRotation; inst.localRotation = Quaternion.identity;
      if (!Orient(inst)) inst.localRotation = importRot;
      foreach (var c in inst.GetComponentsInChildren<Camera>(true)) Object.Destroy(c);
      foreach (var c in inst.GetComponentsInChildren<Light>(true)) Object.Destroy(c);
      // Static art has no use for Animators. The one exemption: Rig_* models (rigged, Humanoid) keep a Humanoid Animator.
      // Rigged people normally come from Resources/Characters via RiggedCharacters and never pass through here.
      foreach (var c in inst.GetComponentsInChildren<Animator>(true)) if (!KeepsAnimator(name, c)) Object.Destroy(c);
      foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
      {
        var sm = r.sharedMaterials;
        // town re-art (ART_BIBLE_C 9.3): world-space PBR when its textures are baked, else today's flat colour
        for (int i = 0; i < sm.Length; i++) sm[i] = TownMaterials.For(name, r.name, sm[i]) ?? Remap(sm[i], colors);
        r.sharedMaterials = sm;
        r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
      }
      foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
      BuildLods(holder);
      if (shadows && IsSmallProp(name, holder)) Shapes.NoShadows(holder);
      return holder;
    }

    /// <summary>True only for a Humanoid Animator on a Rig_* model (art direction C); every other Animator is stripped.</summary>
    static bool KeepsAnimator(string name, Animator a)
    {
      return name != null && name.StartsWith("Rig_", System.StringComparison.Ordinal) && a.avatar != null && a.avatar.isHuman;
    }

    /// <summary>Perf H1: props under 0.8 m (six-packs, cans, bins, cards) cast no shadow. Characters, hats and gear
    /// decide for themselves (Person), so they are never counted as props here.</summary>
    static bool IsSmallProp(string name, Transform holder)
    {
      if (name.StartsWith("Char_") || name.StartsWith("Hat_") || name.StartsWith("FP_") || name.StartsWith("Bld_") || name.StartsWith("Int_")) return false;
      bool any = false; Bounds b = default(Bounds);
      foreach (var r in holder.GetComponentsInChildren<Renderer>(true))
      {
        if (r.name.EndsWith("_LOD1")) continue;
        if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
      }
      return any && Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)) < 0.8f;
    }

    // Names of parts that move or toggle pose at runtime: never static-batched.
    static readonly HashSet<string> MOVING = new HashSet<string> { "Door", "DoorL", "DoorR", "Crown", "Prop_Car", "Slide", "Mag", "HandL", "HandR" };

    /// <summary>Static-batches every still mesh under root (perf H1). Skips parts named in MOVING (doors, palm crowns, cars),
    /// anything under exclude, people (Person), rigidbodies and text. Call once, after root and its children are placed;
    /// nothing batched may move afterwards (toggling active is fine). Returns the number of renderers combined.</summary>
    public static int BatchStatic(Transform root, params Transform[] exclude)
    {
      if (root == null) return 0;
      var list = new List<GameObject>();
      foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
      {
        if (mf.sharedMesh == null || !mf.sharedMesh.isReadable || mf.GetComponent<MeshRenderer>() == null || mf.GetComponent<TextMesh>() != null) continue;
        if (Moving(mf.transform, root, exclude)) continue;
        list.Add(mf.gameObject);
      }
      if (list.Count > 1) StaticBatchingUtility.Combine(list.ToArray(), root.gameObject);
      return list.Count;
    }

    static bool Moving(Transform t, Transform root, Transform[] exclude)
    {
      for (var p = t; p != null; p = p.parent)
      {
        if (MOVING.Contains(p.name) || p.GetComponent<Person>() != null || p.GetComponent<Rigidbody>() != null) return true;
        if (exclude != null) foreach (var e in exclude) if (e != null && p == e) return true;
        if (p == root) break;
      }
      return false;
    }

    /// <summary>Re-colours the SNX_ slots of something Spawn made (an outfit change on FP_Fists/FP_Pistol, a product band
    /// on a six-pack). Roles missing from colors keep their colour. No allocation per renderer beyond Unity's array copy.</summary>
    public static void Recolor(Transform root, Dictionary<string, string> colors)
    {
      if (root == null || colors == null) return;
      foreach (var r in root.GetComponentsInChildren<Renderer>(true))
      {
        var sm = r.sharedMaterials; bool hit = false;
        for (int i = 0; i < sm.Length; i++)
        {
          string role, hex;
          if (sm[i] == null || !slotRole.TryGetValue(sm[i], out role) || !colors.TryGetValue(role, out hex) || string.IsNullOrEmpty(hex)) continue;
          var m = SlotMat(role, hex);
          if (m != sm[i]) { sm[i] = m; hit = true; }
        }
        if (hit) r.sharedMaterials = sm;
      }
    }

    // ---- products (art-director wave 1 1a: pink top = contraband; the band + pull tab = which product) ----

    /// <summary>Carrier band / pull tab colour for a product id (products.json). Null or unknown = carrier blue (no product cue).</summary>
    public static string ProductBand(string productId)
    {
      switch (productId)
      {
        case "street_cut": return "#c9b38a";
        case "beach_powder": return "#f4a259";
        case "rock": return "#e2574c";
        case "fishscale": return "#7fd1b9";
        case "glacier": return "#2f7fe0";
        case "blue_peak": return "#7a4fd6";
        default: return "#1d559c";
      }
    }

    /// <summary>Slot colours for Spawn/Recolor on Prop_SixPack (SNX_product).</summary>
    public static Dictionary<string, string> ProductColors(string productId)
    {
      return new Dictionary<string, string> { { "product", ProductBand(productId) } };
    }

    /// <summary>Finds a child by name anywhere under t.</summary>
    public static Transform Find(Transform t, string name)
    {
      if (t == null) return null;
      if (t.name == name) return t;
      foreach (Transform c in t) { var f = Find(c, name); if (f != null) return f; }
      return null;
    }

    /// <summary>Rotates/scales inst so its _fwd marker points +Z and _up points +Y at 0.1 m. False if no markers.</summary>
    static bool Orient(Transform inst)
    {
      var f = Find(inst, "_fwd"); var u = Find(inst, "_up"); var rt = Find(inst, "_rt");
      if (f == null || u == null) return false;
      var root = f.parent;
      Vector3 o = inst.InverseTransformPoint(root.position);
      Vector3 fw = inst.InverseTransformPoint(f.position) - o;
      Vector3 up = inst.InverseTransformPoint(u.position) - o;
      if (fw.sqrMagnitude < 1e-10f || up.sqrMagnitude < 1e-10f) return false;
      if (rt != null && Vector3.Dot(Vector3.Cross(up, fw), inst.InverseTransformPoint(rt.position) - o) < 0)
        Debug.LogError("SnowArt: " + inst.parent.name + " imported mirrored (left/right swapped)");
      inst.localRotation = Quaternion.Inverse(Quaternion.LookRotation(fw, up));
      inst.localScale = Vector3.one * (0.1f / fw.magnitude);
      f.gameObject.SetActive(false); u.gameObject.SetActive(false); if (rt != null) rt.gameObject.SetActive(false);
      return true;
    }

    /// <summary>One LODGroup on holder: LOD0 = parts, LOD1 = *_LOD1 parts. Survives reparenting the parts.</summary>
    static void BuildLods(Transform holder)
    {
      var all = holder.GetComponentsInChildren<Renderer>(true);
      var lo0 = new List<Renderer>(); var lo1 = new List<Renderer>();
      foreach (var r in all) (r.name.EndsWith("_LOD1") ? lo1 : lo0).Add(r);
      if (lo1.Count == 0) return;
      var g = holder.gameObject.AddComponent<LODGroup>();
      g.SetLODs(new[] { new LOD(0.25f, lo0.ToArray()), new LOD(0.01f, lo1.ToArray()) });
      g.RecalculateBounds();
    }

    static Material SlotMat(string role, string hex)
    {
      string key = "SNX_" + role + "#" + hex;
      Material c;
      if (!mats.TryGetValue(key, out c))
      {
        c = Shapes.Mat(Valid(hex), role == "skin" ? 0.3f : 0.2f);
        // Shapes.Mat caches by colour; a slot needs its own material so Recolor knows its role
        c = new Material(c) { name = key };
        mats[key] = c; slotRole[c] = role;
      }
      return c;
    }

    // FP_Pistol bakes the starter-jacket sleeve/cuff (made before the SNX_sleeve slot); treat them as slots so outfits recolour it
    static string BakedSlot(string n)
    {
      if (n.Contains("SN_e0802b")) return "sleeve";
      if (n.Contains("SN_b85f18")) return "cuff";
      return null;
    }

    static Material Remap(Material m, Dictionary<string, string> colors)
    {
      if (m == null) return Shapes.Mat("#cccccc");
      string n = m.name.Replace(" (Instance)", "");
      int x = n.IndexOf("SNX_");
      string role = x >= 0 ? n.Substring(x + 4).Split(' ', '.')[0] : BakedSlot(n);
      if (role != null)
      {
        string slotHex;
        if (colors == null || !colors.TryGetValue(role, out slotHex) || string.IsNullOrEmpty(slotHex)) slotHex = DefaultSlot(role);
        return SlotMat(role, slotHex);
      }
      int i = n.IndexOf("SN_");
      if (i < 0) return m;
      Material r;
      if (mats.TryGetValue(n, out r)) return r;
      var parts = n.Substring(i + 3).Split('_');
      string hex = Valid("#" + parts[0].Substring(0, Mathf.Min(6, parts[0].Length)));
      float metal = 0, smooth = 0.35f; bool emit = false;
      for (int k = 1; k < parts.Length; k++)
      {
        var p = parts[k]; if (p.Length == 0) continue;
        int v;
        if (p[0] == 'm' && int.TryParse(p.Substring(1), out v)) metal = v / 10f;
        else if (p[0] == 's' && int.TryParse(p.Substring(1), out v)) smooth = v / 10f;
        else if (p[0] == 'e') emit = true;
      }
      r = emit ? Shapes.Mat(hex, smooth, metal, hex, 2.5f) : Shapes.Mat(hex, smooth, metal);
      mats[n] = r;
      return r;
    }

    // ================================================================================== interiors (M1-20)
    // Both interiors use the Blender convention after Orient: holder +Z = outside (street/alley), the room runs -Z,
    // origin = centre of the door threshold on the floor. See Tools/Blender/interiors.py for the empties.

    /// <summary>Room 7 at the Sunrise Motel (GAME_PLAN 6.3): bed (sleep/save), packing bench + stash, wardrobe, card.</summary>
    public class MotelRoom
    {
      public Transform root, door, spawn, bed, nightstand, card, bench, stash, wardrobe, wardrobeDoorL, wardrobeDoorR;
      public Light light;
      public BoxCollider doorCollider;
      Quaternion _doorClosed;
      public bool DoorOpen { get; private set; }
      internal void Init() { if (door != null) _doorClosed = door.localRotation; }

      /// <summary>Swings the door 90 degrees into the room and frees the doorway (or closes it).</summary>
      public void SetDoorOpen(bool open)
      {
        DoorOpen = open;
        if (door != null) door.localRotation = open ? Quaternion.Inverse(door.parent.rotation) * Quaternion.AngleAxis(-90, root.up) * door.parent.rotation * _doorClosed : _doorClosed;
        if (doorCollider != null) doorCollider.enabled = !open;
      }
    }

    // Bld_motel's ground-floor room doors (Tools/Blender/buildings.py, motel block) sit at x = +-7.8 / +-11.5 on the
    // front face. Room 7 uses +7.8 (nearest the motel bench). The room's front wall stays 0.12 m inside the facade
    // (which tapers inward with height), so from outside only the facade's own door shows.
    const float MOTEL_ROOM7_X = 7.8f, MOTEL_FACE_INSET = 0.32f;

    /// <summary>Builds Room 7 behind the motel's room door at x = +7.8, and splits the motel's footprint collider around
    /// the room so the player can stand in it. Returns null when Int_MotelRoom is missing.</summary>
    public static MotelRoom BuildMotelRoom7(Building motel, Transform parent)
    {
      if (motel == null || motel.root == null) return null;
      var g = motel.root;
      float dep = motel.footprint.height;
      Vector3 local = new Vector3(MOTEL_ROOM7_X, 0, dep / 2f - MOTEL_FACE_INSET);
      Vector3 pos = g.TransformPoint(local); pos.y = motel.door.y + KERB;   // floor level with the block's kerb top
      var room = BuildMotelRoom(parent, pos, g.eulerAngles.y);
      if (room == null) return null;
      // the room box, then a doorway slot through the rest of the motel box and out past the facade (room z 0.32 = facade)
      CarveColliders(g, room.root, new Vector3(-4.05f, -0.1f, -4.25f), new Vector3(1.45f, 3.2f, 0.25f));
      CarveColliders(g, room.root, new Vector3(-0.85f, -0.1f, -0.1f), new Vector3(0.85f, 2.35f, 1.2f));
      string why = ExitCheck(room);
      if (why == null) Debug.Log("SnowArt: Room 7 exit path clear (spawn to 2 m outside, player capsule r 0.36 h 1.8)");
      else Debug.LogError("SnowArt: Room 7 exit blocked: " + why);
      return room;
    }

    // Town.cs: every block is a 0.25 m kerb slab (RBox + collider) under the buildings; the player stands on its top.
    const float KERB = 0.25f;

    // Room 7 exit path, holder space (x across, y up from the room floor, z out of the room; facade at z +0.32).
    // Player: CharacterController r 0.38, h 1.8, step 0.4 (PlayerMotor). Path: x -0.4..0.4, y 0..2, z -1.2 (spawn) .. +2.32.
    //   collider                      x               y            z               vs path
    //   floor                         -4.0 .. 1.4     -0.1 .. 0    -4.2 .. 0.2     under it (floor top = kerb top, no step)
    //   front wall A / B              0.8..1.4 / -4.0..-0.8   0 .. 3   0 .. 0.2    beside it (door gap 1.6)
    //   lintel                        -0.8 .. 0.8     2.3 .. 3.0   0 .. 0.2        above it (2.3 > 1.8)
    //   door                          -0.8 .. 0.8     0 .. 2.3     0 .. 0.2        disabled when open (WorldView opens it)
    //   bed (Solid)                   -3.76 .. -1.34  0 .. 1.4     -4.05 .. -1.21  0.94 clear of the path edge
    //   wardrobe (Solid, moved back)  0.49 .. 1.23    0 .. 2.19    -3.07 .. -1.73  0.09 clear; behind spawn
    //   nightstand / pack bench       -1.48..-0.82 / -0.70..0.90   z <= -3.15     behind spawn
    //   motel footprint box           carved: room box + slot x -0.85..0.85, y -0.1..2.35, z -0.1..1.2
    //   kerb slab (Town)              top at y 0 = room floor; canopy posts and facade parts have no colliders
    // ExitCheck below sweeps the real capsule along this path at build time and logs the first collider in the way.

    /// <summary>Null when a player capsule fits every 0.1 m from the spawn to 2 m outside the facade (Room 7's own door
    /// collider ignored: it is disabled when open), else the first collider in the way.</summary>
    public static string ExitCheck(MotelRoom r)
    {
      if (r == null || r.spawn == null) return "no room";
      Physics.SyncTransforms();
      var hits = new Collider[8];
      Vector3 a = r.spawn.localPosition; a.y = 0;
      for (float z = a.z; z <= MOTEL_FACE_INSET + 2f; z += 0.1f)
      {
        Vector3 p = r.root.TransformPoint(new Vector3(0, 0, z)), up = r.root.up;
        int n = Physics.OverlapCapsuleNonAlloc(p + up * 0.42f, p + up * 1.44f, 0.36f, hits, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
          if (hits[i] != r.doorCollider)
            return hits[i].name + " under " + (hits[i].transform.parent != null ? hits[i].transform.parent.name : "-") + " at room z " + z.ToString("F1")
              + " (bounds " + hits[i].bounds.min.ToString("F2") + ".." + hits[i].bounds.max.ToString("F2") + ", local rot " + hits[i].transform.localEulerAngles.ToString("F0")  // loc-ok: log text
              + ", local scale " + hits[i].transform.localScale.ToString("F2") + ", spawn " + r.spawn.position.ToString("F2") + ")";  // loc-ok: log text
      }
      return null;
    }

    /// <summary>Room 7 with its door threshold at world pos, holder yaw so +Z points out of the room.</summary>
    public static MotelRoom BuildMotelRoom(Transform parent, Vector3 pos, float yawDeg)
    {
      if (!Has("Int_MotelRoom")) return null;
      var holder = new GameObject("Room 7").transform;
      holder.SetParent(parent, false); holder.position = pos; holder.rotation = Quaternion.Euler(0, yawDeg, 0);
      var shell = Spawn("Int_MotelRoom", holder, Vector3.zero, 0, 1, true);  // casts: keeps the sun out of the room
      var r = new MotelRoom { root = holder, door = Find(shell, "Door") };
      r.Init();
      // props on the empties; yaws converted from Blender (mirrored): wardrobe +90 -> -90, card -20 -> +20
      r.bed = SpawnAt("Prop_MotelBed", holder, Find(shell, "BedSpot"), 0);
      r.nightstand = SpawnAt("Prop_Nightstand", holder, Find(shell, "NightstandSpot"), 0);
      r.bench = SpawnAt("Prop_PackBench", holder, Find(shell, "BenchSpot"), 0);
      r.wardrobe = SpawnAt("Prop_Wardrobe", holder, Find(shell, "WardrobeSpot"), -90);
      // 0.8 m further in than the empty: the door (1.54 m, opens to the wardrobe side) swings clear of it
      if (r.wardrobe != null) r.wardrobe.localPosition += new Vector3(0, 0, -0.8f);
      r.card = SpawnAt("Prop_FuneralCard", holder, Find(r.bed, "CardSpot"), 20);
      r.stash = Find(r.bench, "Stash");
      r.wardrobeDoorL = Find(r.wardrobe, "DoorL"); r.wardrobeDoorR = Find(r.wardrobe, "DoorR");
      // player start just inside the door, facing into the room (-Z)
      var sp = Find(shell, "Spawn");
      r.spawn = new GameObject("PlayerSpawn").transform; r.spawn.SetParent(holder, false);
      r.spawn.localPosition = sp != null ? holder.InverseTransformPoint(sp.position) : new Vector3(0, 0, -1.2f);
      r.spawn.localRotation = Quaternion.Euler(0, 180, 0);
      // ceiling dome light: the room's key light (warm, no shadows: one per-object light, cheap)
      var dome = Find(shell, "Light");
      var lgo = new GameObject("Room light"); lgo.transform.SetParent(holder, false);
      lgo.transform.localPosition = new Vector3(-1.3f, 2.6f, -2.0f);
      r.light = lgo.AddComponent<Light>();
      r.light.type = LightType.Point; r.light.color = Shapes.Hex("#fff2d6"); r.light.range = 6.5f; r.light.intensity = 2.2f;
      r.light.shadows = LightShadows.None;
      if (dome != null) { var dr = dome.GetComponent<Renderer>(); if (dr != null) dr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
      // shell colliders (holder space; room x -3.8..1.2, z -4..0, walls 0.2, door 1.6 x 2.3 at x 0)
      Box(holder, new Vector3(-1.3f, -0.05f, -2f), new Vector3(5.4f, 0.1f, 4.4f));
      Box(holder, new Vector3(-1.3f, 3.05f, -2f), new Vector3(5.4f, 0.1f, 4.4f));
      Box(holder, new Vector3(-1.3f, 1.5f, -4.1f), new Vector3(5.4f, 3f, 0.2f));
      Box(holder, new Vector3(1.3f, 1.5f, -2f), new Vector3(0.2f, 3f, 4.4f));
      Box(holder, new Vector3(-3.9f, 1.5f, -2f), new Vector3(0.2f, 3f, 4.4f));
      Box(holder, new Vector3(1.1f, 1.5f, 0.1f), new Vector3(0.6f, 3f, 0.2f));
      Box(holder, new Vector3(-2.4f, 1.5f, 0.1f), new Vector3(3.2f, 3f, 0.2f));
      Box(holder, new Vector3(0, 2.65f, 0.1f), new Vector3(1.6f, 0.7f, 0.2f));
      r.doorCollider = Box(holder, new Vector3(0, 1.15f, 0.1f), new Vector3(1.6f, 2.3f, 0.2f));
      foreach (var p in new[] { r.bed, r.nightstand, r.bench, r.wardrobe }) Solid(holder, p);
      // interior details cast nothing (the shell still casts, which keeps the sun out); batch all but the doors
      foreach (var p in new[] { r.bed, r.nightstand, r.bench, r.wardrobe, r.card }) Shapes.NoShadows(p);
      BatchStatic(holder, r.door, r.wardrobeDoorL, r.wardrobeDoorR);
      return r;
    }

    /// <summary>Lefty's staff door and doorway counter on the Pixel Arcade's back wall (D28: a doorway counter, no walk-in).</summary>
    public class LeftyDoor
    {
      public Transform root, door, counter, leftySpot, signText, buzzer, lefty;
      public Light lamp;
      public bool Open { get; private set; }

      /// <summary>Open: door swung in out of view, Lefty behind the counter. Closed (locked): door shut, Lefty hidden.</summary>
      public void SetOpen(bool open)
      {
        Open = open;
        if (door != null) door.gameObject.SetActive(!open);
        if (lamp != null) lamp.enabled = open;
        if (lefty != null) lefty.gameObject.SetActive(open);
      }
    }

    // The arcade's back wall is solid (Bld_arcade has no opening), so the nook is built as a shallow annex standing
    // out from the wall: threshold LEFTY_OUT from the wall face, room depth squashed to LEFTY_DEPTH x 2.6 m. With these
    // numbers Lefty's spot (WorldView: 1.2 m out from the back wall) lands 0.3 m inside the doorway.
    // The annex sits LEFTY_SHIFT to Lefty's left of his spot, so the lit pistol (centre of the pegboard) shows beside his
    // head (art-director R2); Bld_arcade has no back windows across it (buildings.py, M1-20 R3).
    const float LEFTY_OUT = 1.5f, LEFTY_DEPTH = 0.3f, LEFTY_SHIFT = 0.65f;

    /// <summary>Builds the door at the centre of the arcade's back wall, facing away from the building. Pass Lefty's
    /// model to snap him behind the counter (and hide him with the door shut). Null when Int_LeftyDoor is missing.</summary>
    public static LeftyDoor BuildLeftyDoor(Building arcade, Transform parent, Transform lefty = null)
    {
      if (arcade == null || arcade.root == null || !Has("Int_LeftyDoor")) return null;
      var g = arcade.root;
      float dep = arcade.footprint.height;
      // holder +X = g's -X (turned 180), so moving the annex to Lefty's left is g-local -x
      Vector3 pos = g.TransformPoint(new Vector3(-LEFTY_SHIFT, 0, -dep / 2f - LEFTY_OUT)); pos.y = arcade.door.y;
      var holder = new GameObject("Lefty door").transform;
      holder.SetParent(parent, false); holder.position = pos; holder.rotation = Quaternion.Euler(0, g.eulerAngles.y + 180f, 0);
      var art = Spawn("Int_LeftyDoor", holder, Vector3.zero, 0, 1, false);   // nook details: no shadows (perf H1)
      var d = new LeftyDoor { root = holder, door = Find(art, "Door"), signText = Find(art, "SignText"), buzzer = Find(art, "Buzzer") };
      // squash the back room (walls, pegboard, guns, tarps, crate) toward the threshold; the round lamp is moved, not squashed
      var nook = new GameObject("nook").transform; nook.SetParent(holder, false);
      var room = Find(art, "Room"); if (room != null) room.SetParent(nook, true);
      nook.localScale = new Vector3(1, 1, LEFTY_DEPTH);
      var lampMesh = Find(art, "Lamp");
      if (lampMesh != null) lampMesh.position += holder.forward * 0.55f + holder.up * 0.25f;
      var lgo = new GameObject("Lamp light"); lgo.transform.SetParent(holder, false); lgo.transform.localPosition = new Vector3(0, 2.6f, -0.65f);
      d.lamp = lgo.AddComponent<Light>();
      d.lamp.type = LightType.Point; d.lamp.color = Shapes.Hex("#fff2d6"); d.lamp.range = 3.5f; d.lamp.intensity = 1.6f; d.lamp.shadows = LightShadows.None;
      // counter in front of Lefty, front to the alley (+Z), half on the step
      d.counter = Spawn("Prop_LeftyCounter", holder, new Vector3(-0.15f, 0, 0.42f), 0, 1, false);
      d.leftySpot = new GameObject("LeftySpot").transform; d.leftySpot.SetParent(holder, false);
      d.leftySpot.localPosition = new Vector3(-LEFTY_SHIFT, 0, -0.3f); d.leftySpot.localRotation = Quaternion.identity;
      // STAFF plate text, through a string id (drawn only once the id exists)
      if (d.signText != null && Snow.Sim.Text.Loc.Has("world.sign.staff"))
        Shapes.Text(holder, Snow.Sim.Text.Loc.Get("world.sign.staff"), "#2a2d35", 0.22f, 1.2f, holder.InverseTransformPoint(d.signText.position) + new Vector3(0, 0, 0.02f));
      // the nook and frame are solid; the counter too (the player stays on the alley side)
      Box(holder, new Vector3(0, 1.6f, -0.7f), new Vector3(4.0f, 3.2f, 1.9f));   // nook + cladding back to the wall (no slot to wedge into)
      Clad(holder, arcade.def != null ? arcade.def.wall : "#ddc6ff", arcade.def != null ? arcade.def.trim : "#7a4fd6");
      Solid(holder, d.counter);
      if (lefty != null) { d.lefty = lefty; lefty.position = d.leftySpot.position; lefty.rotation = d.leftySpot.rotation; }
      BatchStatic(holder, d.door);   // the door toggles; Lefty is not under holder
      d.SetOpen(true);
      return d;
    }

    /// <summary>Art-director R3: the annex is clad like the arcade (wall colour sides, front returns and roof, trim band,
    /// plinth), running back into the arcade wall; only the door and its steel frame stay grey. Holder space; ~1,900 tris.</summary>
    static void Clad(Transform holder, string wall, string trim)
    {
      string plinth = Town.Shade(wall, -40);
      const float back = -LEFTY_OUT - 0.1f, zc = back / 2f, dd = -back + 0.02f;   // from the front face into the wall
      for (int sx = -1; sx <= 1; sx += 2)
      {
        Shapes.RBox(holder, 0.14f, 3.12f, dd, 0.05f, wall, new Vector3(sx * 1.87f, 0, zc), 0.3f, 0f, 4);           // side wall
        Shapes.RBox(holder, 0.66f, 3.12f, 0.1f, 0.04f, wall, new Vector3(sx * 1.6f, 0, 0.04f), 0.3f, 0f, 4);      // front return
        Shapes.RBox(holder, 0.2f, 0.7f, dd + 0.04f, 0.08f, plinth, new Vector3(sx * 1.88f, 0, zc), 0.3f, 0f, 4);   // plinth
        Shapes.RBox(holder, 0.7f, 0.7f, 0.16f, 0.07f, plinth, new Vector3(sx * 1.6f, 0, 0.08f), 0.3f, 0f, 4);
      }
      Shapes.RBox(holder, 3.9f, 0.18f, dd, 0.06f, wall, new Vector3(0, 3.0f, zc), 0.3f, 0f, 4);                    // roof
      Shapes.RBox(holder, 4.06f, 0.24f, 1.84f, 0.1f, trim, new Vector3(0, 3.12f, -0.68f), 0.3f, 0f, 4);           // trim band (STAFF plate sits on it)
      Shapes.RBox(holder, 3.9f, 0.58f, 0.22f, 0.08f, wall, new Vector3(0, 3.32f, 0.04f), 0.3f, 0f, 4);             // fascia: carries the wall lamp
    }

    // ---- helpers ----

    static Transform SpawnAt(string name, Transform holder, Transform spot, float yaw)
    {
      if (spot == null) return null;
      return Spawn(name, holder, holder.InverseTransformPoint(spot.position), yaw, 1, true);
    }

    static BoxCollider Box(Transform parent, Vector3 center, Vector3 size)
    {
      var go = new GameObject("collider"); go.transform.SetParent(parent, false);
      var bc = go.AddComponent<BoxCollider>(); bc.center = center; bc.size = size; return bc;
    }

    /// <summary>A box collider (in holder space) around art's renderers, whatever its yaw.</summary>
    static void Solid(Transform holder, Transform art)
    {
      if (art == null) return;
      var rs = art.GetComponentsInChildren<Renderer>();
      if (rs.Length == 0) return;
      Vector3 mn = Vector3.one * 1e9f, mx = -mn;
      foreach (var r in rs)
      {
        if (r.name.EndsWith("_LOD1")) continue;
        var b = r.bounds;
        for (int k = 0; k < 8; k++)
        {
          var c = holder.InverseTransformPoint(b.center + Vector3.Scale(b.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1)));
          mn = Vector3.Min(mn, c); mx = Vector3.Max(mx, c);
        }
      }
      if (mn.x > mx.x) return;
      Box(holder, (mn + mx) / 2f, mx - mn);
    }

    /// <summary>Splits every box collider on building g's direct children so none overlaps the room box
    /// (room-local min/max). The pieces cover the rest of the old box exactly.</summary>
    static void CarveColliders(Transform g, Transform room, Vector3 rmin, Vector3 rmax)
    {
      // room box in g space
      Vector3 mn = Vector3.one * 1e9f, mx = -mn;
      for (int k = 0; k < 8; k++)
      {
        var p = new Vector3((k & 1) == 0 ? rmin.x : rmax.x, (k & 2) == 0 ? rmin.y : rmax.y, (k & 4) == 0 ? rmin.z : rmax.z);
        var q = g.InverseTransformPoint(room.TransformPoint(p));
        mn = Vector3.Min(mn, q); mx = Vector3.Max(mx, q);
      }
      // enabled only: a box an earlier carve split is disabled now and destroyed at frame end; carving it again
      // would put back solid pieces inside the room (the Room 7 exit-blocked bug)
      var list = new List<BoxCollider>();
      foreach (Transform c in g) { var bc = c.GetComponent<BoxCollider>(); if (bc != null && bc.enabled && c.localRotation == Quaternion.identity && c.localScale == Vector3.one) list.Add(bc); }
      foreach (var bc in list)
      {
        Vector3 off = bc.transform.localPosition;
        Vector3 bmn = off + bc.center - bc.size / 2f, bmx = off + bc.center + bc.size / 2f;
        if (bmx.x <= mn.x || bmn.x >= mx.x || bmx.y <= mn.y || bmn.y >= mx.y || bmx.z <= mn.z || bmn.z >= mx.z) continue;
        Vector3 imn = Vector3.Max(bmn, mn), imx = Vector3.Min(bmx, mx);
        var pieces = new List<KeyValuePair<Vector3, Vector3>>();
        // slabs: x below/above, then within x: z below/above, then within x and z: y below/above
        pieces.Add(new KeyValuePair<Vector3, Vector3>(bmn, new Vector3(imn.x, bmx.y, bmx.z)));
        pieces.Add(new KeyValuePair<Vector3, Vector3>(new Vector3(imx.x, bmn.y, bmn.z), bmx));
        pieces.Add(new KeyValuePair<Vector3, Vector3>(new Vector3(imn.x, bmn.y, bmn.z), new Vector3(imx.x, bmx.y, imn.z)));
        pieces.Add(new KeyValuePair<Vector3, Vector3>(new Vector3(imn.x, bmn.y, imx.z), new Vector3(imx.x, bmx.y, bmx.z)));
        pieces.Add(new KeyValuePair<Vector3, Vector3>(new Vector3(imn.x, bmn.y, imn.z), new Vector3(imx.x, imn.y, imx.z)));
        pieces.Add(new KeyValuePair<Vector3, Vector3>(new Vector3(imn.x, imx.y, imn.z), new Vector3(imx.x, bmx.y, imx.z)));
        foreach (var pc in pieces)
        {
          Vector3 s = pc.Value - pc.Key;
          if (s.x < 0.01f || s.y < 0.01f || s.z < 0.01f) continue;
          Box(g, (pc.Key + pc.Value) / 2f, s);
        }
        bc.enabled = false; Object.Destroy(bc);   // disabled now: Destroy only lands at the end of the frame
      }
    }
  }
}
