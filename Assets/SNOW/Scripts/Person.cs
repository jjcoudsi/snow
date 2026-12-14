// PROTOTYPE - NOT FOR PRODUCTION
// SNOW's cartoon people: big round heads, googly eyes, capsule limbs and a hat that tells you
// their role (police cap, supplier's wide hat, dealer's backpack). Walk cycle is procedural.
// Named looks (art bible v1.1, art-director wave 1 1b/1d) live in Looks below; Person.Make applies the
// named look for a known name, so callers that still pass old colours get the bible look.
using System.Collections.Generic;
using UnityEngine;

namespace Snow
{
  public class PersonLook
  {
    public string shirt = "#ff7f6e", pants = "#3a4256", skin = "#f2c49b", hat = "none", hatColor = null, name = "";
    /// <summary>Hair colour (SNX_hair). Null = the default for the hat (bun brown, else dark).</summary>
    public string hair = null;
    public bool big, backpack, badge, gun;
    /// <summary>Holster block on the right hip (cops, art bible 7).</summary>
    public bool holster;
    /// <summary>Brown apron over the shirt (Lefty).</summary>
    public bool apron;
    /// <summary>Torso width factor on top of the build: 1.08 for cops (art bible 7), else 1.</summary>
    public float shoulders = 1f;

    public PersonLook Copy()
    {
      return new PersonLook
      {
        shirt = shirt, pants = pants, skin = skin, hat = hat, hatColor = hatColor, name = name, hair = hair,
        big = big, backpack = backpack, badge = badge, gun = gun, holster = holster, apron = apron, shoulders = shoulders
      };
    }
  }

  /// <summary>The named cast, cops and outfits as data (art bible v1.1). Every colour is from the bible sets.</summary>
  public static class Looks
  {
    // ---- cast (M1) ----
    public static PersonLook Dex => new PersonLook { name = "dex", shirt = "#9b7bff", pants = "#2b2b30", hat = "cap", hatColor = "#ffffff", skin = "#8a5a3a", backpack = true };
    public static PersonLook Brenda => new PersonLook { name = "brenda", shirt = "#ff7f6e", pants = "#3a4256", hat = "bun", hair = "#5a3a22", skin = "#f2c49b" };
    public static PersonLook SkaterJo => new PersonLook { name = "skater_jo", shirt = "#ffd34d", pants = "#4f6d8f", hat = "beanie", hatColor = "#3a7bd5", skin = "#d9a074" };
    public static PersonLook OldWalt => new PersonLook { name = "old_walt", shirt = "#b7a58a", pants = "#6b5a45", hat = "beanie", hatColor = "#8a4b2a", hair = "#d9d9d9", skin = "#ffe0c2" };
    public static PersonLook Lefty => new PersonLook { name = "Lefty", shirt = "#ffffff", pants = "#6b5a45", hat = "beanie", hatColor = "#e04848", skin = "#5e3b26", big = true, apron = true }; // loc-ok: model name
    /// <summary>Officer Pike: the only big cop. Badge, holstered gun, never a drawn gun.</summary>
    public static PersonLook Pike => new PersonLook { name = "pike", shirt = "#2d3e6b", pants = "#1f2d50", hat = "police", hatColor = "#1f2d50", skin = "#ffe0c2", big = true, badge = true, holster = true };
    /// <summary>Patrol cop: navy on navy, gold badge, holster, shoulders x1.08 (art bible 4 police, 7).</summary>
    public static PersonLook Cop => new PersonLook { name = "cop", shirt = "#2d3e6b", pants = "#1f2d50", hat = "police", hatColor = "#1f2d50", skin = "#f2c49b", badge = true, holster = true, shoulders = 1.08f };

    // ---- M2 cast already in the world: palette snaps only (art-director AD-05) ----
    public static PersonLook Marco => new PersonLook { name = "marco", shirt = "#f4a259", pants = "#6b5a45", hat = "wide", hatColor = "#d9b56a", skin = "#b07850", big = true };
    public static PersonLook LilTony => new PersonLook { name = "lil_tony", shirt = "#5ec2ff", hat = "cap" };
    public static PersonLook Chad => new PersonLook { name = "chad", shirt = "#ff8fc7", hat = "cap", hatColor = "#ffffff" };

    static readonly Dictionary<string, System.Func<PersonLook>> byName = new Dictionary<string, System.Func<PersonLook>>
    {
      { "dex", () => Dex }, { "brenda", () => Brenda }, { "skater_jo", () => SkaterJo }, { "old_walt", () => OldWalt },
      { "lefty", () => Lefty }, { "pike", () => Pike }, { "cop", () => Cop },
      { "marco", () => Marco }, { "lil_tony", () => LilTony }, { "chad", () => Chad },
    };

    /// <summary>The bible look for a cast name (case-insensitive), else null.</summary>
    public static PersonLook Named(string name)
    {
      System.Func<PersonLook> f;
      return name != null && byName.TryGetValue(name.ToLowerInvariant(), out f) ? f() : null;
    }

    /// <summary>The bible look when o.name is a cast name (keeping the caller's name and drawn-gun flag), else o.</summary>
    public static PersonLook Canon(PersonLook o)
    {
      if (o == null) return new PersonLook();
      var n = Named(o.name);
      if (n == null) return o;
      n.name = o.name; n.gun = o.gun && n.name.ToLowerInvariant() != "pike"; // Pike never draws (art-director 1b)
      return n;
    }

    // ---- outfits (art-director 1d; ids from Resources/Data/tuning.json) ----
    public const string StarterJacket = "starter_jacket", BeachTee = "beach_tee", NightHoodie = "night_hoodie";
    public static readonly string[] OutfitIds = { StarterJacket, BeachTee, NightHoodie };

    /// <summary>First-person sleeve and cuff colours for an outfit (SNX_sleeve / SNX_cuff). Unknown id = starter jacket.</summary>
    public static void OutfitSleeves(string outfitId, out string sleeve, out string cuff)
    {
      switch (outfitId)
      {
        case BeachTee: sleeve = "#3fae8c"; cuff = "#2b8a6d"; return;
        case NightHoodie: sleeve = "#7a4fd6"; cuff = "#5a36a8"; return;
        default: sleeve = "#e0802b"; cuff = "#b85f18"; return;
      }
    }

    /// <summary>Slot colours to pass to SnowArt.Spawn / SnowArt.Recolor for FP_Fists and FP_Pistol.</summary>
    public static Dictionary<string, string> OutfitColors(string outfitId)
    {
      string s, c; OutfitSleeves(outfitId, out s, out c);
      return new Dictionary<string, string> { { "sleeve", s }, { "cuff", c } };
    }

    /// <summary>The player's third-person look in an outfit (cop memory, shadow, previews).</summary>
    public static PersonLook Outfit(string outfitId)
    {
      switch (outfitId)
      {
        case BeachTee: return new PersonLook { name = "player", shirt = "#5ee6a0", pants = "#c9b38a", hat = "cap", hatColor = "#ffffff", skin = "#d9a074" };
        case NightHoodie: return new PersonLook { name = "player", shirt = "#c79bff", pants = "#2b2b30", hat = "beanie", hatColor = "#e04848", skin = "#d9a074" };
        default: return new PersonLook { name = "player", shirt = "#f4a259", pants = "#4f6d8f", hat = "none", skin = "#d9a074" };
      }
    }
  }

  public class Person : MonoBehaviour
  {
    public Transform body, head, legL, legR, armL, armR;
    public bool aiming;
    float phase;
    CharacterAnimDriver rig;

    /// <summary>True when this person is a rigged (Humanoid) character driven by an Animator. body/head/limbs are null then.</summary>
    public bool Rigged => rig != null;
    /// <summary>The rigged character's driver, or null for procedural people.</summary>
    public CharacterAnimDriver Rig => rig;
    internal void UseRig(CharacterAnimDriver driver) { rig = driver; }

    // Animator inputs for rigged people. Procedural people ignore them (they only have walk swing and aim arm).
    public void SetTalking(bool on) { if (rig != null) rig.SetTalking(on); }
    public void SetHandsUp(bool on) { if (rig != null) rig.SetHandsUp(on); }
    public void SetDead(bool on) { if (rig != null) rig.SetDead(on); }
    public void Hit() { if (rig != null) rig.Hit(); }
    /// <summary>Back to standing idle, for pooled models being reused.</summary>
    public void ResetPose() { aiming = false; if (rig != null) rig.ResetPose(); }

    /// <summary>Builds a person under parent, standing at the origin and facing +z. A cast name gets its bible look.</summary>
    public static Person Make(Transform parent, PersonLook o)
    {
      o = Looks.Canon(o);
      var go = new GameObject("person " + o.name);
      go.transform.SetParent(parent, false);
      var p = go.AddComponent<Person>();
      if (RiggedCharacters.TryBuild(p, o)) return p;   // art direction C: Resources/Characters, else the builds below
      if (MakeArt(p, o)) return p;
      var body = new GameObject("body").transform; body.SetParent(go.transform, false); p.body = body;
      p.legL = Limb(body, new Vector3(-0.16f, 0.8f, 0)); Shapes.Capsule(p.legL, 0.13f, 0.5f, o.pants, new Vector3(0, -0.4f, 0));
      p.legR = Limb(body, new Vector3(0.16f, 0.8f, 0)); Shapes.Capsule(p.legR, 0.13f, 0.5f, o.pants, new Vector3(0, -0.4f, 0));
      Shapes.Sphere(p.legL, 0.15f, "#2a2a2a", new Vector3(0, -0.7f, 0.06f));
      Shapes.Sphere(p.legR, 0.15f, "#2a2a2a", new Vector3(0, -0.7f, 0.06f));
      float tr = (o.big ? 0.42f : 0.34f) * o.shoulders;
      Shapes.Capsule(body, tr, 0.45f, o.shirt, new Vector3(0, 1.05f, 0)).transform.localScale = new Vector3(tr * 2, (0.45f + tr * 2) / 2, tr * 1.6f);
      float ax = (0.42f + (o.big ? 0.06f : 0)) * o.shoulders;
      p.armL = Limb(body, new Vector3(-ax, 1.3f, 0)); p.armR = Limb(body, new Vector3(ax, 1.3f, 0));
      foreach (var arm in new[] { p.armL, p.armR })
      {
        Shapes.Capsule(arm, 0.1f, 0.45f, o.shirt, new Vector3(0, -0.3f, 0));
        Shapes.Sphere(arm, 0.12f, o.skin, new Vector3(0, -0.6f, 0));
      }
      var head = new GameObject("head").transform; head.SetParent(body, false); head.localPosition = new Vector3(0, 1.85f, 0); p.head = head;
      Shapes.Sphere(head, 0.36f, o.skin, Vector3.zero);
      foreach (float sx in new[] { -0.13f, 0.13f })
      {
        Shapes.Sphere(head, 0.1f, "#ffffff", new Vector3(sx, 0.06f, 0.31f), 0.8f);
        Shapes.Sphere(head, 0.05f, "#111111", new Vector3(sx, 0.06f, 0.4f), 0.9f);
      }
      Shapes.Sphere(head, 0.07f, Town.Shade(o.skin, -25), new Vector3(0, -0.04f, 0.36f));
      Shapes.Sphere(head, 0.09f, "#7a2d2d", new Vector3(0, -0.15f, 0.31f)).transform.localScale = new Vector3(0.2f, 0.06f, 0.08f);
      string hc = o.hatColor, hair = HairColor(o);
      switch (o.hat)
      {
        case "cap":
          Shapes.Sphere(head, 0.37f, hc ?? "#e04848", new Vector3(0, 0.08f, 0)).transform.localScale = new Vector3(0.74f, 0.44f, 0.74f);
          Shapes.Cyl(head, 0.22f, 0.04f, hc ?? "#e04848", new Vector3(0, 0.15f, 0.3f));
          break;
        case "beanie":
          Shapes.Sphere(head, 0.38f, hc ?? "#3a7bd5", new Vector3(0, 0.12f, 0)).transform.localScale = new Vector3(0.76f, 0.57f, 0.76f);
          Shapes.Sphere(head, 0.1f, "#ffffff", new Vector3(0, 0.42f, 0));
          break;
        case "police":
          Shapes.Cyl(head, 0.35f, 0.22f, "#1f2d50", new Vector3(0, 0.3f, 0));
          Shapes.Cyl(head, 0.4f, 0.04f, "#1f2d50", new Vector3(0, 0.2f, 0.06f));
          Shapes.Sphere(head, 0.06f, "#ffd34d", new Vector3(0, 0.32f, 0.34f));
          break;
        case "wide":
          Shapes.Cyl(head, 0.75f, 0.05f, hc ?? "#d9b56a", new Vector3(0, 0.22f, 0));
          Shapes.Cyl(head, 0.33f, 0.3f, Town.Shade(hc ?? "#d9b56a", -20), new Vector3(0, 0.38f, 0));
          break;
        case "bun":
          Shapes.Sphere(head, 0.37f, hair, new Vector3(0, 0.06f, -0.04f)).transform.localScale = new Vector3(0.74f, 0.63f, 0.74f);
          Shapes.Sphere(head, 0.16f, hair, new Vector3(0, 0.34f, -0.2f));
          break;
        case "shades":
          Shapes.RBox(head, 0.5f, 0.1f, 0.06f, 0.03f, "#111111", new Vector3(0, -0.03f, 0.36f), 0.9f);
          Shapes.Sphere(head, 0.37f, hair, new Vector3(0, 0.1f, -0.03f)).transform.localScale = new Vector3(0.74f, 0.44f, 0.74f);
          break;
        default:
          Shapes.Sphere(head, 0.37f, hair, new Vector3(0, 0.12f, -0.05f)).transform.localScale = new Vector3(0.74f, 0.4f, 0.74f);
          break;
      }
      if (o.backpack) Shapes.RBox(body, 0.5f, 0.6f, 0.3f, 0.1f, "#3d5a80", new Vector3(0, 0.85f, -0.38f));
      if (o.badge) Shapes.Sphere(body, 0.06f, "#ffd34d", new Vector3(-0.18f, 1.25f, 0.3f), 0.9f);
      if (o.gun) Shapes.RBox(p.armR, 0.1f, 0.12f, 0.35f, 0.03f, "#2b2b2b", new Vector3(0, -0.68f, 0.15f));
      AddExtras(p, o, tr, tr * 0.8f, 1.05f, 0.7f);
      return p;
    }

    static string HairColor(PersonLook o) { return o.hair ?? (o.hat == "bun" ? "#5a3a22" : "#2a1d14"); }

    /// <summary>Builds the person from the Blender models (Char_Base/Char_Big, Hat_*, Char_Gear). False if missing.</summary>
    static bool MakeArt(Person p, PersonLook o)
    {
      string bodyName = o.big ? "Char_Big" : "Char_Base";
      if (!SnowArt.Has(bodyName)) return false;
      var colors = new Dictionary<string, string>();
      colors["shirt"] = o.shirt; colors["pants"] = o.pants; colors["skin"] = o.skin;
      colors["hat"] = o.hatColor ?? (o.hat == "police" ? "#1f2d50" : o.hat == "wide" ? "#d9b56a" : o.hat == "beanie" ? "#3a7bd5" : "#e04848");
      colors["hair"] = HairColor(o);
      var t = p.transform;
      var body = new GameObject("body").transform; body.SetParent(t, false); p.body = body;
      float ax = 0.42f + (o.big ? 0.06f : 0);
      p.legL = Limb(body, new Vector3(-0.16f * (o.big ? 1.18f : 1f), 0.8f, 0)); p.legR = Limb(body, new Vector3(0.16f * (o.big ? 1.18f : 1f), 0.8f, 0));
      p.armL = Limb(body, new Vector3(-ax, 1.3f, 0)); p.armR = Limb(body, new Vector3(ax, 1.3f, 0));
      var head = new GameObject("head").transform; head.SetParent(body, false); head.localPosition = new Vector3(0, 1.85f, 0); p.head = head;
      var art = SnowArt.Spawn(bodyName, t, Vector3.zero, 0, 1, true, colors);
      var torso = Attach(art, "Torso", body); Attach(art, "Head", head);
      Attach(art, "LegL", p.legL); Attach(art, "LegR", p.legR); Attach(art, "ArmL", p.armL); Attach(art, "ArmR", p.armR);
      if (o.shoulders != 1f && torso != null)
      {
        // wider chest (cops): scale the torso in x about the body axis and move the arms out with it
        foreach (var tp in new[] { torso, SnowArt.Find(body, "Torso_LOD1") })
          if (tp != null) { var s = tp.localScale; s.x *= o.shoulders; tp.localScale = s; tp.localPosition = new Vector3(tp.localPosition.x * o.shoulders, tp.localPosition.y, tp.localPosition.z); }
        float dx = ax * (o.shoulders - 1f);
        p.armL.localPosition += new Vector3(-dx, 0, 0); p.armR.localPosition += new Vector3(dx, 0, 0);
      }
      string hat = o.hat == "cap" || o.hat == "police" || o.hat == "beanie" || o.hat == "wide" || o.hat == "bun" || o.hat == "shades" ? o.hat : "none";
      var h = SnowArt.Spawn("Hat_" + hat, t, Vector3.zero, 0, 1, true, colors);
      if (h != null) { Attach(h, "Hat", head); }
      if (o.backpack || o.badge || o.gun)
      {
        var g = SnowArt.Spawn("Char_Gear", t, Vector3.zero, 0, 1, true, colors);
        if (g != null)
        {
          if (o.backpack) Attach(g, "Backpack", body);
          if (o.badge) { var b = Attach(g, "Badge", body); if (b != null) b.localPosition = new Vector3(-0.17f * o.shoulders, 1.22f, 0.27f + (o.big ? 0.04f : 0f)); }
          if (o.gun)
          {
            var gun = Attach(g, "CopGun", p.armR);
            if (gun != null) { gun.localPosition = new Vector3(0, -0.66f, 0.06f); gun.localRotation = Quaternion.Euler(90, 0, 0); }
          }
          // unused gear stays hidden
          foreach (var n in new[] { "Backpack", "Badge", "CopGun" })
          {
            var left = SnowArt.Find(g, n); if (left != null && left.parent != body && left.parent != p.armR) left.gameObject.SetActive(false);
            var l1 = SnowArt.Find(g, n + "_LOD1"); if (l1 != null && l1.parent != body && l1.parent != p.armR) l1.gameObject.SetActive(false);
          }
        }
      }
      // torso size from the model, so the holster and apron sit on its surface for Base, Big and wide builds
      float hw = (o.big ? 0.4f : 0.34f) * o.shoulders, hd = o.big ? 0.32f : 0.27f, cy = 1.05f;
      var tr = torso != null ? torso.GetComponent<Renderer>() : null;
      if (tr != null)
      {
        Vector3 c = body.InverseTransformPoint(tr.bounds.center), e = tr.bounds.extents;
        hw = e.x; hd = e.z + c.z; cy = c.y;
      }
      AddExtras(p, o, hw, hd, cy, 0.7f);
      return true;
    }

    /// <summary>Holster (right hip) and apron (chest front). hw/hd = torso half width / front z, cy = torso centre height.</summary>
    static void AddExtras(Person p, PersonLook o, float hw, float hd, float cy, float hipY)
    {
      if (o.holster)
      {
        // 0.1 x 0.2 x 0.12 dark block on the right hip, half sunk, a little behind the hanging arm (art bible 1, 7)
        var hb = Shapes.RBox(p.body, 0.1f, 0.2f, 0.12f, 0.03f, "#22252b", new Vector3(hw - 0.04f, hipY, -0.04f), 0.4f, 0.4f, 4);
        hb.name = "Holster";
        hb.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
      }
      if (o.apron)
      {
        // cloth apron (art-director M1-20 R1), 528 tris: narrow bib, a skirt that wraps round the hips (centre + two
        // side panels turned back 35 deg), neck straps running up behind the head, and waist ties. Sunk >= 20% into the shirt.
        float z = hd - 0.025f;
        Cloth(p.body, "Apron", hw * 1.0f, 0.42f, 0.06f, 4, new Vector3(0, 1.0f, z), Vector3.zero);
        Cloth(p.body, "ApronSkirt", hw * 1.04f, 0.46f, 0.06f, 2, new Vector3(0, 0.58f, z + 0.005f), Vector3.zero);
        for (int sx = -1; sx <= 1; sx += 2)
        {
          float px = sx * (hw * 0.52f + hw * 0.16f * 0.82f);
          Cloth(p.body, "ApronWrap", hw * 0.36f, 0.44f, 0.06f, 2, new Vector3(px, 0.6f, z - 0.05f), new Vector3(0, sx * 35f, 0));
          Cloth(p.body, "ApronStrap", 0.05f, 0.26f, 0.04f, 2, new Vector3(sx * hw * 0.38f, 1.38f, z - 0.03f), new Vector3(-22f, 0, sx * 14f));
          Cloth(p.body, "ApronTie", 0.045f, 0.2f, 0.04f, 2, new Vector3(sx * hw * 0.8f, 0.82f, z - 0.2f), new Vector3(0, 0, sx * 12f));
        }
      }
    }

    static void Cloth(Transform parent, string name, float w, float h, float d, int seg, Vector3 pos, Vector3 euler)
    {
      var g = Shapes.RBox(parent, w, h, d, Mathf.Min(0.02f, d * 0.45f), "#6b4a33", pos, 0.2f, 0f, seg);
      g.name = name; g.transform.localRotation = Quaternion.Euler(euler);
      g.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    /// <summary>Moves art part (and its _LOD1 twin) under limb, keeping its pose. Returns the LOD0 part.</summary>
    static Transform Attach(Transform art, string part, Transform limb)
    {
      if (art == null) return null;
      var a = SnowArt.Find(art, part);
      var b = SnowArt.Find(art, part + "_LOD1");
      if (a != null) a.SetParent(limb, true);
      if (b != null) b.SetParent(limb, true);
      if (a != null && b != null) { b.localPosition = a.localPosition; b.localRotation = a.localRotation; b.localScale = a.localScale; }
      return a;
    }

    static Transform Limb(Transform parent, Vector3 pivot)
    {
      var t = new GameObject("limb").transform; t.SetParent(parent, false); t.localPosition = pivot; return t;
    }

    /// <summary>Swings arms and legs for a walking speed in m/s.</summary>
    public void Animate(float speed, float dt)
    {
      if (rig != null) { rig.Tick(speed, aiming, dt); return; }
      phase += dt * speed * 2.4f;
      float s = Mathf.Sin(phase) * Mathf.Min(1, speed / 2) * 0.6f * Mathf.Rad2Deg;
      legL.localRotation = Quaternion.Euler(s, 0, 0);
      legR.localRotation = Quaternion.Euler(-s, 0, 0);
      armL.localRotation = Quaternion.Euler(-s * 0.8f, 0, 0);
      armR.localRotation = aiming ? Quaternion.Euler(-90, 0, 0) : Quaternion.Euler(s * 0.8f, 0, 0);
      body.localPosition = new Vector3(0, Mathf.Abs(Mathf.Cos(phase)) * 0.05f * Mathf.Min(1, speed), 0);
    }

    /// <summary>Little idle hop, for customers waiting for their order.</summary>
    public void Bounce(float t) { if (rig != null) { rig.Tick(0f, false, Time.deltaTime); return; } body.localPosition = new Vector3(0, Mathf.Abs(Mathf.Sin(t * 3)) * 0.08f, 0); }
  }
}
