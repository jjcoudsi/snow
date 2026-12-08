// PROTOTYPE - NOT FOR PRODUCTION
// Loads the Blender-made models from Resources/Art (built by Tools/Blender/*.py) and makes them
// look right in URP whatever the import settings: fixes axis/scale from the _fwd/_up markers and
// rebuilds materials from their names (SN_<hex>[_m<metal>][_s<smooth>][_e]).
using System.Collections.Generic;
using UnityEngine;

namespace Snow
{
  public static class SnowArt
  {
    static readonly Dictionary<string, GameObject> cache = new Dictionary<string, GameObject>();
    static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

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
      var src = Load(name);
      if (src == null) return null;
      var holder = new GameObject(name).transform;
      holder.SetParent(parent, false); holder.localPosition = pos; holder.localRotation = Quaternion.Euler(0, yawDeg, 0); holder.localScale = Vector3.one * scale;
      var inst = Object.Instantiate(src, holder, false).transform;
      inst.name = "model"; inst.localPosition = Vector3.zero; inst.localRotation = Quaternion.identity;
      Orient(inst);
      foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
      {
        var sm = r.sharedMaterials;
        for (int i = 0; i < sm.Length; i++) sm[i] = Remap(sm[i]);
        r.sharedMaterials = sm;
        r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
      }
      foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
      return holder;
    }

    /// <summary>Finds a child by name anywhere under t.</summary>
    public static Transform Find(Transform t, string name)
    {
      if (t == null) return null;
      if (t.name == name) return t;
      foreach (Transform c in t) { var f = Find(c, name); if (f != null) return f; }
      return null;
    }

    /// <summary>Rotates/scales inst so its _fwd marker points +Z and _up points +Y at 0.1 m.</summary>
    static void Orient(Transform inst)
    {
      var f = Find(inst, "_fwd"); var u = Find(inst, "_up");
      if (f == null || u == null) return;
      var root = f.parent;
      Vector3 fw = inst.InverseTransformPoint(f.position) - inst.InverseTransformPoint(root.position);
      Vector3 up = inst.InverseTransformPoint(u.position) - inst.InverseTransformPoint(root.position);
      if (fw.sqrMagnitude < 1e-8f || up.sqrMagnitude < 1e-8f) return;
      float s = 0.1f / fw.magnitude;
      inst.localRotation = Quaternion.Inverse(Quaternion.LookRotation(fw, up));
      if (Mathf.Abs(s - 1) > 0.05f) inst.localScale = Vector3.one * s;
      f.gameObject.SetActive(false); u.gameObject.SetActive(false);
    }

    static Material Remap(Material m)
    {
      if (m == null) return Shapes.Mat("#cccccc");
      string n = m.name.Replace(" (Instance)", "");
      int i = n.IndexOf("SN_");
      if (i < 0) return m;
      Material r;
      if (mats.TryGetValue(n, out r)) return r;
      var parts = n.Substring(i + 3).Split('_');
      string hex = "#" + parts[0].Substring(0, Mathf.Min(6, parts[0].Length));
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
  }
}
