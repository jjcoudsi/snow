// PROTOTYPE - NOT FOR PRODUCTION
// SNOW's cartoon people: big round heads, googly eyes, capsule limbs and a hat that tells you
// their role (police cap, supplier's wide hat, dealer's backpack). Walk cycle is procedural.
using UnityEngine;

namespace Snow
{
  public class PersonLook
  {
    public string shirt = "#ff7f6e", pants = "#3a4256", skin = "#f2c49b", hat = "none", hatColor = null, name = "";
    public bool big, backpack, badge, gun;
  }

  public class Person : MonoBehaviour
  {
    public Transform body, head, legL, legR, armL, armR;
    public bool aiming;
    float phase;

    /// <summary>Builds a person under parent, standing at the origin and facing +z.</summary>
    public static Person Make(Transform parent, PersonLook o)
    {
      var go = new GameObject("person " + o.name);
      go.transform.SetParent(parent, false);
      var p = go.AddComponent<Person>();
      if (MakeArt(p, o)) return p;
      var body = new GameObject("body").transform; body.SetParent(go.transform, false); p.body = body;
      p.legL = Limb(body, new Vector3(-0.16f, 0.8f, 0)); Shapes.Capsule(p.legL, 0.13f, 0.5f, o.pants, new Vector3(0, -0.4f, 0));
      p.legR = Limb(body, new Vector3(0.16f, 0.8f, 0)); Shapes.Capsule(p.legR, 0.13f, 0.5f, o.pants, new Vector3(0, -0.4f, 0));
      Shapes.Sphere(p.legL, 0.15f, "#2a2a2a", new Vector3(0, -0.7f, 0.06f));
      Shapes.Sphere(p.legR, 0.15f, "#2a2a2a", new Vector3(0, -0.7f, 0.06f));
      float tr = o.big ? 0.42f : 0.34f;
      Shapes.Capsule(body, tr, 0.45f, o.shirt, new Vector3(0, 1.05f, 0)).transform.localScale = new Vector3(tr * 2, (0.45f + tr * 2) / 2, tr * 1.6f);
      float ax = 0.42f + (o.big ? 0.06f : 0);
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
      string hc = o.hatColor;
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
          Shapes.Cyl(head, 0.75f, 0.05f, "#d9b56a", new Vector3(0, 0.22f, 0));
          Shapes.Cyl(head, 0.33f, 0.3f, "#c49a4c", new Vector3(0, 0.38f, 0));
          break;
        case "bun":
          Shapes.Sphere(head, 0.37f, "#5a3a22", new Vector3(0, 0.06f, -0.04f)).transform.localScale = new Vector3(0.74f, 0.63f, 0.74f);
          Shapes.Sphere(head, 0.16f, "#5a3a22", new Vector3(0, 0.34f, -0.2f));
          break;
        case "shades":
          Shapes.RBox(head, 0.5f, 0.1f, 0.06f, 0.03f, "#111111", new Vector3(0, -0.03f, 0.36f), 0.9f);
          Shapes.Sphere(head, 0.37f, "#2a1d14", new Vector3(0, 0.1f, -0.03f)).transform.localScale = new Vector3(0.74f, 0.44f, 0.74f);
          break;
        default:
          Shapes.Sphere(head, 0.37f, "#2a1d14", new Vector3(0, 0.12f, -0.05f)).transform.localScale = new Vector3(0.74f, 0.4f, 0.74f);
          break;
      }
      if (o.backpack) Shapes.RBox(body, 0.5f, 0.6f, 0.3f, 0.1f, "#3d5a80", new Vector3(0, 0.85f, -0.38f));
      if (o.badge) Shapes.Sphere(body, 0.06f, "#ffd34d", new Vector3(-0.18f, 1.25f, 0.3f), 0.9f);
      if (o.gun) Shapes.RBox(p.armR, 0.1f, 0.12f, 0.35f, 0.03f, "#2b2b2b", new Vector3(0, -0.68f, 0.15f));
      return p;
    }

    /// <summary>Builds the person from the Blender models (Char_Base/Char_Big, Hat_*, Char_Gear). False if missing.</summary>
    static bool MakeArt(Person p, PersonLook o)
    {
      string bodyName = o.big ? "Char_Big" : "Char_Base";
      if (!SnowArt.Has(bodyName)) return false;
      var colors = new System.Collections.Generic.Dictionary<string, string>();
      colors["shirt"] = o.shirt; colors["pants"] = o.pants; colors["skin"] = o.skin;
      colors["hat"] = o.hatColor ?? (o.hat == "police" ? "#1f2d50" : o.hat == "wide" ? "#d9b56a" : o.hat == "beanie" ? "#3a7bd5" : "#e04848");
      colors["hair"] = o.hat == "bun" ? "#5a3a22" : "#2a1d14";
      var t = p.transform;
      var body = new GameObject("body").transform; body.SetParent(t, false); p.body = body;
      float ax = 0.42f + (o.big ? 0.06f : 0);
      p.legL = Limb(body, new Vector3(-0.16f * (o.big ? 1.18f : 1f), 0.8f, 0)); p.legR = Limb(body, new Vector3(0.16f * (o.big ? 1.18f : 1f), 0.8f, 0));
      p.armL = Limb(body, new Vector3(-ax, 1.3f, 0)); p.armR = Limb(body, new Vector3(ax, 1.3f, 0));
      var head = new GameObject("head").transform; head.SetParent(body, false); head.localPosition = new Vector3(0, 1.85f, 0); p.head = head;
      var art = SnowArt.Spawn(bodyName, t, Vector3.zero, 0, 1, true, colors);
      Attach(art, "Torso", body); Attach(art, "Head", head);
      Attach(art, "LegL", p.legL); Attach(art, "LegR", p.legR); Attach(art, "ArmL", p.armL); Attach(art, "ArmR", p.armR);
      string hat = o.hat == "cap" || o.hat == "police" || o.hat == "beanie" || o.hat == "wide" || o.hat == "bun" || o.hat == "shades" ? o.hat : "none";
      var h = SnowArt.Spawn("Hat_" + hat, t, Vector3.zero, 0, 1, true, colors);
      if (h != null) { Attach(h, "Hat", head); }
      if (o.backpack || o.badge || o.gun)
      {
        var g = SnowArt.Spawn("Char_Gear", t, Vector3.zero, 0, 1, true, colors);
        if (g != null)
        {
          if (o.backpack) Attach(g, "Backpack", body);
          if (o.badge) { var b = Attach(g, "Badge", body); if (b != null) b.localPosition = new Vector3(-0.17f, 1.22f, 0.27f); }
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
      // small face parts don't need shadows
      return true;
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
      phase += dt * speed * 2.4f;
      float s = Mathf.Sin(phase) * Mathf.Min(1, speed / 2) * 0.6f * Mathf.Rad2Deg;
      legL.localRotation = Quaternion.Euler(s, 0, 0);
      legR.localRotation = Quaternion.Euler(-s, 0, 0);
      armL.localRotation = Quaternion.Euler(-s * 0.8f, 0, 0);
      armR.localRotation = aiming ? Quaternion.Euler(-90, 0, 0) : Quaternion.Euler(s * 0.8f, 0, 0);
      body.localPosition = new Vector3(0, Mathf.Abs(Mathf.Cos(phase)) * 0.05f * Mathf.Min(1, speed), 0);
    }

    /// <summary>Little idle hop, for customers waiting for their order.</summary>
    public void Bounce(float t) { body.localPosition = new Vector3(0, Mathf.Abs(Mathf.Sin(t * 3)) * 0.08f, 0); }
  }
}
