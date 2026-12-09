// PROTOTYPE - NOT FOR PRODUCTION
// Builds SNOW's chunky cartoon look from code: smooth rounded boxes, spheres, capsules and
// cylinders with one cached material per colour. No art assets are needed to run the prototype.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Snow
{
  public static class Shapes
  {
    static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
    // Mat() is called a lot at build time and by effects: key on a value tuple, not a concatenated string (perf H2)
    static readonly Dictionary<(string, float, float, string, float), Material> litMats = new Dictionary<(string, float, float, string, float), Material>();
    static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
    static readonly Dictionary<PrimitiveType, Mesh> prims = new Dictionary<PrimitiveType, Mesh>();
    static Shader litShader, unlitShader;
    static bool urp;

    /// <summary>Picks URP's Lit shader when a render pipeline is active, else the built-in Standard shader.</summary>
    public static void Init()
    {
      urp = GraphicsSettings.currentRenderPipeline != null;
      litShader = urp ? Shader.Find("Universal Render Pipeline/Lit") : null;
      if (litShader == null) litShader = Shader.Find("Standard");
      if (litShader == null) { var basic = Resources.Load<Material>("SnowBaseLit"); if (basic != null) litShader = basic.shader; }
      unlitShader = urp ? Shader.Find("Universal Render Pipeline/Unlit") : null;
      if (unlitShader == null) unlitShader = Shader.Find("Unlit/Color");
      if (unlitShader == null) unlitShader = litShader;
    }

    public static Color Hex(string hex) { Color c; ColorUtility.TryParseHtmlString(hex, out c); return c; }

    /// <summary>A lit material for a colour. Smoothness 0..1, metallic 0..1, emission optional.</summary>
    public static Material Mat(string hex, float smooth = 0.3f, float metal = 0f, string emissive = null, float emissiveStrength = 0f)
    {
      var key = (hex, smooth, metal, emissive, emissiveStrength);
      Material m;
      if (litMats.TryGetValue(key, out m)) return m;
      m = new Material(litShader);
      Color c = Hex(hex);
      m.color = c;
      if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
      if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
      if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth);
      if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
      if (emissive != null)
      {
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", Hex(emissive) * emissiveStrength);
      }
      litMats[key] = m;
      return m;
    }

    /// <summary>An unlit material, for muzzle flashes, markers and tracers.</summary>
    public static Material Unlit(string hex)
    {
      string key = "unlit|" + hex;
      Material m;
      if (mats.TryGetValue(key, out m)) return m;
      m = new Material(unlitShader);
      Color c = Hex(hex);
      m.color = c;
      if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
      mats[key] = m;
      return m;
    }

    static GameObject MeshObject(string name, Mesh mesh, Material mat, Transform parent)
    {
      var go = new GameObject(name);
      go.AddComponent<MeshFilter>().sharedMesh = mesh;
      var r = go.AddComponent<MeshRenderer>();
      r.sharedMaterial = mat;
      r.shadowCastingMode = ShadowCastingMode.On;
      r.receiveShadows = true;
      if (parent != null) go.transform.SetParent(parent, false);
      return go;
    }

    /// <summary>Below this largest size (m), or flatter than FLAT, a code-built part casts no shadow (perf H1): small props,
    /// trims, eyes, ground strips. Buildings, characters' bodies and trees stay above it.</summary>
    public const float SMALL = 0.6f, FLAT = 0.1f;

    static GameObject AutoShadow(GameObject go, Vector3 size)
    {
      float mx = Mathf.Max(size.x, Mathf.Max(size.y, size.z)), mn = Mathf.Min(size.x, Mathf.Min(size.y, size.z));
      if (mx < SMALL || (size.y < FLAT && mn == size.y)) go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
      return go;
    }

    /// <summary>Turns shadow casting off on every renderer under t (interior details, gear).</summary>
    public static void NoShadows(Transform t)
    {
      if (t == null) return;
      foreach (var r in t.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
    }

    static Mesh Prim(PrimitiveType t)
    {
      Mesh m;
      if (prims.TryGetValue(t, out m)) return m;
      var tmp = GameObject.CreatePrimitive(t);
      m = tmp.GetComponent<MeshFilter>().sharedMesh;
      Object.Destroy(tmp);
      prims[t] = m;
      return m;
    }

    /// <summary>Rounded box standing on its base (y from 0 to h), centred in x and z.</summary>
    /// <summary>seg = grid cells per face (8 default; 4 for small gear, 192 tris).</summary>
    public static GameObject RBox(Transform parent, float w, float h, float d, float r, string hex, Vector3 pos, float smooth = 0.3f, float metal = 0f, int seg = 8)
    {
      var go = MeshObject("rbox", RoundedBoxMesh(w, h, d, r, seg), Mat(hex, smooth, metal), parent);
      go.transform.localPosition = pos;
      return AutoShadow(go, new Vector3(w, h, d));
    }

    public static GameObject RBoxMat(Transform parent, float w, float h, float d, float r, Material mat, Vector3 pos)
    {
      var go = MeshObject("rbox", RoundedBoxMesh(w, h, d, r), mat, parent);
      go.transform.localPosition = pos;
      return AutoShadow(go, new Vector3(w, h, d));
    }

    /// <summary>Plain box centred on pos (for roads and flat strips). Casts no shadow: it lies on the ground (perf H1).</summary>
    public static GameObject Box(Transform parent, Vector3 size, string hex, Vector3 pos)
    {
      var go = MeshObject("box", Prim(PrimitiveType.Cube), Mat(hex, 0.1f), parent);
      go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
      go.transform.localPosition = pos;
      go.transform.localScale = size;
      return go;
    }

    public static GameObject Sphere(Transform parent, float radius, string hex, Vector3 pos, float smooth = 0.35f)
    {
      var go = MeshObject("sphere", SphereMesh(), Mat(hex, smooth), parent);
      go.transform.localPosition = pos;
      go.transform.localScale = Vector3.one * radius * 2f;
      return AutoShadow(go, Vector3.one * radius * 2f);
    }

    /// <summary>Capsule of a given radius whose straight middle part is len long, centred on pos.</summary>
    public static GameObject Capsule(Transform parent, float radius, float len, string hex, Vector3 pos)
    {
      var go = MeshObject("capsule", Prim(PrimitiveType.Capsule), Mat(hex, 0.35f), parent);
      go.transform.localPosition = pos;
      go.transform.localScale = new Vector3(radius * 2f, (len + radius * 2f) / 2f, radius * 2f);
      return AutoShadow(go, new Vector3(radius * 2f, len + radius * 2f, radius * 2f));
    }

    /// <summary>Cylinder of radius and height, centred on pos.</summary>
    public static GameObject Cyl(Transform parent, float radius, float h, string hex, Vector3 pos)
    {
      var go = MeshObject("cyl", CylinderMesh(), Mat(hex, 0.3f), parent);
      go.transform.localPosition = pos;
      go.transform.localScale = new Vector3(radius * 2f, h, radius * 2f);
      return AutoShadow(go, new Vector3(radius * 2f, h, radius * 2f));
    }

    /// <summary>Cone of radius and height, base centred on pos.</summary>
    public static GameObject Cone(Transform parent, float radius, float h, string hex, Vector3 pos, int seg = 24)
    {
      string key = "cone" + seg;
      Mesh m;
      if (!meshes.TryGetValue(key, out m))
      {
        m = new Mesh();
        var v = new List<Vector3>(); var t = new List<int>();
        for (int i = 0; i < seg; i++)
        {
          float a0 = i * Mathf.PI * 2 / seg, a1 = (i + 1) * Mathf.PI * 2 / seg;
          int b = v.Count;
          v.Add(new Vector3(Mathf.Cos(a0) * 0.5f, 0, Mathf.Sin(a0) * 0.5f));
          v.Add(new Vector3(0, 1, 0));
          v.Add(new Vector3(Mathf.Cos(a1) * 0.5f, 0, Mathf.Sin(a1) * 0.5f));
          t.Add(b); t.Add(b + 1); t.Add(b + 2);
        }
        m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
        meshes[key] = m;
      }
      var go = MeshObject("cone", m, Mat(hex, 0.3f), parent);
      go.transform.localPosition = pos;
      go.transform.localScale = new Vector3(radius * 2f, h, radius * 2f);
      return AutoShadow(go, new Vector3(radius * 2f, h, radius * 2f));
    }

    /// <summary>A text sign: a rounded backing board with 3D text on its front (+z).</summary>
    public static GameObject Sign(Transform parent, string[] lines, string bg, string fg, float w, float h, Vector3 pos)
    {
      var root = new GameObject("sign");
      root.transform.SetParent(parent, false);
      root.transform.localPosition = pos;
      RBox(root.transform, w, h, 0.2f, 0.08f, bg, new Vector3(0, -h / 2f, 0));
      Font font = BuiltinFont();
      float lh = h / (lines.Length + 0.4f);
      for (int i = 0; i < lines.Length; i++)
      {
        var tgo = new GameObject("text");
        tgo.transform.SetParent(root.transform, false);
        float y = h / 2f - lh * (i + 0.7f);
        tgo.transform.localPosition = new Vector3(0, y, 0.12f);
        tgo.transform.localRotation = Quaternion.Euler(0, 180, 0);
        var tm = tgo.AddComponent<TextMesh>();
        tm.text = lines[i];
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.fontStyle = FontStyle.Bold;
        tm.fontSize = 64;
        tm.characterSize = (i == 0 ? lh * 0.75f : lh * 0.5f) / 6.4f;
        tm.color = Hex(fg);
        if (font != null) { tm.font = font; tgo.GetComponent<MeshRenderer>().sharedMaterial = SignTextMaterial(font); }
        // keep long titles inside the board
        var mr = tgo.GetComponent<MeshRenderer>();
        float width = mr.bounds.size.x;
        if (width > w * 0.9f && width > 0.001f) tm.characterSize *= w * 0.9f / width;
      }
      return root;
    }

    /// <summary>One line of 3D text at pos, readable from +z, cap height h, shrunk to fit maxWidth (signs drawn on models).</summary>
    public static GameObject Text(Transform parent, string text, string fg, float h, float maxWidth, Vector3 pos)
    {
      var tgo = new GameObject("text");
      tgo.transform.SetParent(parent, false);
      tgo.transform.localPosition = pos;
      tgo.transform.localRotation = Quaternion.Euler(0, 180, 0);
      var tm = tgo.AddComponent<TextMesh>();
      tm.text = text; tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center; tm.fontStyle = FontStyle.Bold;
      tm.fontSize = 64; tm.characterSize = h / 6.4f; tm.color = Hex(fg);
      Font font = BuiltinFont();
      if (font != null) { tm.font = font; tgo.GetComponent<MeshRenderer>().sharedMaterial = SignTextMaterial(font); }
      var mr = tgo.GetComponent<MeshRenderer>();
      float width = mr.bounds.size.x;
      if (width > maxWidth && width > 0.001f) tm.characterSize *= maxWidth / width;
      return tgo;
    }

    // Sign text that depth-tests and hides its back (see Resources/Shaders/SnowSignText.shader);
    // falls back to the font's own material if the shader is missing.
    static Material signText;
    static Material SignTextMaterial(Font font)
    {
      if (signText != null) return signText;
      var sh = Resources.Load<Shader>("Shaders/SnowSignText");
      if (sh == null || !sh.isSupported) return font.material;
      signText = new Material(sh) { name = "SNOW sign text", mainTexture = font.material.mainTexture };
      // a dynamic font can swap its atlas when it grows: follow it
      Font.textureRebuilt += f => { if (signText != null && f == font) signText.mainTexture = f.material.mainTexture; };
      return signText;
    }

    static Font builtin;
    public static Font BuiltinFont()
    {
      if (builtin != null) return builtin;
      try { builtin = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch { builtin = null; }
      if (builtin == null) { try { builtin = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch { builtin = null; } }
      return builtin;
    }

    // ---- Meshes -----------------------------------------------------------------------------

    static Mesh SphereMesh()
    {
      Mesh m;
      if (meshes.TryGetValue("sphere", out m)) return m;
      m = new Mesh();
      int lat = 18, lon = 28;
      var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
      for (int i = 0; i <= lat; i++)
      {
        float th = i * Mathf.PI / lat;
        for (int j = 0; j <= lon; j++)
        {
          float ph = j * Mathf.PI * 2 / lon;
          var p = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
          v.Add(p * 0.5f); n.Add(p);
        }
      }
      for (int i = 0; i < lat; i++)
        for (int j = 0; j < lon; j++)
        {
          int a = i * (lon + 1) + j, b = a + lon + 1;
          t.Add(a); t.Add(a + 1); t.Add(b);
          t.Add(b); t.Add(a + 1); t.Add(b + 1);
        }
      m.SetVertices(v); m.SetNormals(n); m.SetTriangles(t, 0); m.RecalculateBounds();
      meshes["sphere"] = m;
      return m;
    }

    static Mesh CylinderMesh()
    {
      Mesh m;
      if (meshes.TryGetValue("cyl", out m)) return m;
      m = new Mesh();
      int seg = 28;
      var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
      for (int i = 0; i <= seg; i++)
      {
        float a = i * Mathf.PI * 2 / seg;
        var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
        v.Add(d * 0.5f + Vector3.down * 0.5f); n.Add(d);
        v.Add(d * 0.5f + Vector3.up * 0.5f); n.Add(d);
      }
      for (int i = 0; i < seg; i++) { int a = i * 2; t.Add(a); t.Add(a + 1); t.Add(a + 2); t.Add(a + 2); t.Add(a + 1); t.Add(a + 3); }
      foreach (int side in new[] { 1, -1 })
      {
        int c = v.Count;
        v.Add(new Vector3(0, side * 0.5f, 0)); n.Add(Vector3.up * side);
        for (int i = 0; i <= seg; i++)
        {
          float a = i * Mathf.PI * 2 / seg;
          v.Add(new Vector3(Mathf.Cos(a) * 0.5f, side * 0.5f, Mathf.Sin(a) * 0.5f)); n.Add(Vector3.up * side);
        }
        for (int i = 0; i < seg; i++)
        {
          if (side > 0) { t.Add(c); t.Add(c + i + 2); t.Add(c + i + 1); }
          else { t.Add(c); t.Add(c + i + 1); t.Add(c + i + 2); }
        }
      }
      m.SetVertices(v); m.SetNormals(n); m.SetTriangles(t, 0); m.RecalculateBounds();
      meshes["cyl"] = m;
      return m;
    }

    /// <summary>
    /// A box with rounded edges and corners: a cube grid pushed onto a rounded-box surface,
    /// with smooth normals. Base at y = 0.
    /// </summary>
    public static Mesh RoundedBoxMesh(float w, float h, float d, float r) { return RoundedBoxMesh(w, h, d, r, 8); }

    /// <summary>As above with N grid cells per face (N >= 4 keeps one rounding row at each edge; N = 2 is a soft-shaded
    /// 48-tri strap for thin cloth parts).</summary>
    public static Mesh RoundedBoxMesh(float w, float h, float d, float r, int N)
    {
      N = Mathf.Max(2, N);
      r = Mathf.Max(0.001f, Mathf.Min(r, Mathf.Min(w, Mathf.Min(h, d)) * 0.5f - 0.001f));
      string key = "rb" + w.ToString("F3") + "," + h.ToString("F3") + "," + d.ToString("F3") + "," + r.ToString("F3") + (N == 8 ? "" : "/" + N);
      Mesh m;
      if (meshes.TryGetValue(key, out m)) return m;
      m = new Mesh();
      var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
      Vector3 half = new Vector3(w / 2f, h / 2f, d / 2f), inner = half - Vector3.one * r;
      Vector3[] normals = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
      foreach (var fn in normals)
      {
        Vector3 u = fn.y != 0 ? Vector3.right : Vector3.up;
        Vector3 vv = Vector3.Cross(fn, u);
        int b = v.Count;
        for (int i = 0; i <= N; i++)
          for (int j = 0; j <= N; j++)
          {
            // points on a unit cube face, then spread so the rounded band gets more rows
            float s = Spread(i / (float)N) * 2 - 1, q = Spread(j / (float)N) * 2 - 1;
            Vector3 p = fn + u * s + vv * q; // -1..1 cube
            Vector3 cube = Vector3.Scale(p, half);
            Vector3 clamped = new Vector3(Mathf.Clamp(cube.x, -inner.x, inner.x), Mathf.Clamp(cube.y, -inner.y, inner.y), Mathf.Clamp(cube.z, -inner.z, inner.z));
            Vector3 dir = cube - clamped;
            Vector3 nn = dir.sqrMagnitude > 1e-8f ? dir.normalized : fn;
            v.Add(clamped + nn * r + Vector3.up * half.y);
            n.Add(nn);
          }
        for (int i = 0; i < N; i++)
          for (int j = 0; j < N; j++)
          {
            int a = b + i * (N + 1) + j, c = a + N + 1;
            t.Add(a); t.Add(c); t.Add(a + 1);
            t.Add(a + 1); t.Add(c); t.Add(c + 1);
          }
      }
      // make sure every face winds outwards
      for (int i = 0; i < t.Count; i += 3)
      {
        Vector3 p0 = v[t[i]], p1 = v[t[i + 1]], p2 = v[t[i + 2]];
        Vector3 fnrm = Vector3.Cross(p1 - p0, p2 - p0);
        Vector3 avg = n[t[i]] + n[t[i + 1]] + n[t[i + 2]];
        if (Vector3.Dot(fnrm, avg) < 0) { int tmp = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = tmp; }
      }
      m.indexFormat = IndexFormat.UInt32;
      m.SetVertices(v); m.SetNormals(n); m.SetTriangles(t, 0); m.RecalculateBounds();
      meshes[key] = m;
      return m;
    }

    // puts more grid rows near the edges where the rounding happens
    static float Spread(float x)
    {
      if (x < 0.25f) return x * 0.4f;            // 0..0.1
      if (x > 0.75f) return 0.9f + (x - 0.75f) * 0.4f; // 0.9..1
      return 0.1f + (x - 0.25f) * 1.6f;          // 0.1..0.9
    }
  }
}
