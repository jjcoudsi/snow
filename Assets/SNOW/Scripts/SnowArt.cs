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
    static string DefaultSlot(string role)
    {
      if (role == "shirt") return "#ff7f6e";
      if (role == "pants") return "#3a4256";
      if (role == "skin") return "#f2c49b";
      if (role == "hat") return "#e04848";
      if (role == "hair") return "#2a1d14";
      if (role == "sleeve") return "#e0802b";
      if (role == "cuff") return "#b85f18";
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

    /// <summary>As Spawn, swapping each SNX_&lt;role&gt; material for colors[role] (a cached material per colour).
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
      foreach (var c in inst.GetComponentsInChildren<Animator>(true)) Object.Destroy(c);
      foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
      {
        var sm = r.sharedMaterials;
        for (int i = 0; i < sm.Length; i++) sm[i] = Remap(sm[i], colors);
        r.sharedMaterials = sm;
        r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
      }
      foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
      BuildLods(holder);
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

    static Material Remap(Material m, Dictionary<string, string> colors)
    {
      if (m == null) return Shapes.Mat("#cccccc");
      string n = m.name.Replace(" (Instance)", "");
      int x = n.IndexOf("SNX_");
      if (x >= 0)
      {
        string role = n.Substring(x + 4).Split(' ', '.')[0];
        string slotHex;
        if (colors == null || !colors.TryGetValue(role, out slotHex) || string.IsNullOrEmpty(slotHex)) slotHex = DefaultSlot(role);
        string key = "SNX#" + slotHex;
        Material c;
        if (!mats.TryGetValue(key, out c)) { c = Shapes.Mat(Valid(slotHex), role == "skin" ? 0.3f : 0.2f); mats[key] = c; }
        return c;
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
  }
}
