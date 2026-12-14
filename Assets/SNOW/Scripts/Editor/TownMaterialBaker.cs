// PROTOTYPE - NOT FOR PRODUCTION
// Bakes the town re-art materials (ART_BIBLE_C 9.2-9.3) from Resources/Data/town_materials.json: for each textured
// surface, takes the first of its folders that exists under Assets/SNOW/Art/Textures/ and writes
// Assets/SNOW/Resources/Materials/Town/<surface>.mat on SNOW/Triplanar Lit (albedo, NormalGL, packed mask).
// The mask (R metallic, G AO, B detail = 1, A smoothness = 1 - roughness; bible 3.2) is packed from the source maps
// into <folder>/<folder>_SNOWMask.png, re-packed only when a source is newer.
// A surface with no albedo in any of its folders gets no material (and a stale one is deleted), so TownMaterials
// keeps the v1 flat colour for it. Runs on menu SNOW/Art/Bake Town Materials, after any texture import under the
// folder, or headless: -executeMethod Snow.EditorTools.TownMaterialBaker.BakeAll
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using Kind = Snow.EditorTools.TownTextureImport.Kind;

namespace Snow.EditorTools
{
  public static class TownMaterialBaker
  {
    public const string MASK_SUFFIX = "_SNOWMask";
    const string SHADER = "SNOW/Triplanar Lit";
    const string OUT_ROOT = "Assets/SNOW/Resources/";

    static bool _scheduled;

    /// <summary>Bakes once on the next editor tick (import callbacks must not create assets themselves).</summary>
    public static void Schedule()
    {
      if (_scheduled) return;
      _scheduled = true;
      EditorApplication.delayCall += () => { _scheduled = false; BakeAll(); };
    }

    [MenuItem("SNOW/Art/Bake Town Materials")]
    public static void BakeAll()
    {
      var ta = AssetDatabase.LoadAssetAtPath<TextAsset>(TownTextureImport.JSON);
      if (ta == null) { Debug.LogWarning("TownMaterialBaker: no " + TownTextureImport.JSON); return; }
      var doc = Snow.TownMaterials.Parse(ta.text);
      var shader = Shader.Find(SHADER);
      if (shader == null) { Debug.LogError("TownMaterialBaker: shader " + SHADER + " not found"); return; }
      string outDir = OUT_ROOT + doc.materialRoot;
      var log = new StringBuilder("TownMaterialBaker:");
      int baked = 0, missing = 0;
      foreach (var s in doc.surfaces)
      {
        if (s == null || string.IsNullOrEmpty(s.id) || s.flat) continue;
        string matPath = outDir + "/" + s.id + ".mat";
        var maps = FindMaps(s);
        if (maps == null)
        {
          missing++;
          if (AssetDatabase.LoadAssetAtPath<Material>(matPath) != null) { AssetDatabase.DeleteAsset(matPath); log.Append("\n  " + s.id + ": textures gone, material removed (flat colour)"); }
          continue;
        }
        EnsureFolder(outDir);
        var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        bool fresh = m == null;
        if (fresh) m = new Material(shader) { name = s.id };
        else m.shader = shader;
        Apply(m, s, maps);
        if (fresh) AssetDatabase.CreateAsset(m, matPath); else EditorUtility.SetDirty(m);
        baked++;
        log.Append("\n  " + s.id + " <- " + maps.folder + (maps.normal != null ? " +normal" : "") + (maps.mask != null ? " +mask" : ""));
      }
      AssetDatabase.SaveAssets();
      Snow.TownMaterials.Reset();
      log.Append("\n  baked " + baked + ", waiting for textures " + missing + " (keep flat colour)");
      Debug.Log(log.ToString());
    }

    class Maps { public string folder; public Texture2D albedo, normal, mask; }

    static Maps FindMaps(Snow.TownMaterials.Surface s)
    {
      if (s.folders == null) return null;
      foreach (var f in s.folders)
      {
        if (string.IsNullOrEmpty(f)) continue;
        string dir = TownTextureImport.ROOT + f;
        if (!AssetDatabase.IsValidFolder(dir)) continue;
        string albedo = null, normal = null, mask = null, rough = null, ao = null, metal = null, arm = null;
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { dir }))
        {
          string p = AssetDatabase.GUIDToAssetPath(guid);
          switch (TownTextureImport.Classify(p))
          {
            case Kind.Albedo: albedo = albedo ?? p; break;
            case Kind.NormalGL: normal = normal ?? p; break;
            case Kind.Mask: mask = mask ?? p; break;
            case Kind.Roughness: rough = rough ?? p; break;
            case Kind.AO: ao = ao ?? p; break;
            case Kind.Metal: metal = metal ?? p; break;
            case Kind.Arm: arm = arm ?? p; break;
          }
        }
        if (albedo == null) continue;
        bool authoredMask = mask != null && !Path.GetFileNameWithoutExtension(mask).EndsWith(MASK_SUFFIX);
        if (!authoredMask && (rough != null || ao != null || metal != null || arm != null))
          mask = PackMask(dir, f, s, rough, ao, metal, arm) ?? mask;
        return new Maps
        {
          folder = f,
          albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(albedo),
          normal = normal != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(normal) : null,
          mask = mask != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(mask) : null,
        };
      }
      return null;
    }

    static void Apply(Material m, Snow.TownMaterials.Surface s, Maps maps)
    {
      Color tint;
      if (string.IsNullOrEmpty(s.tint) || !ColorUtility.TryParseHtmlString(s.tint, out tint)) tint = Color.white;
      m.SetTexture("_BaseMap", maps.albedo);
      m.SetColor("_BaseColor", tint);
      m.SetFloat("_TileSize", s.tileM > 0.01f ? s.tileM : 2.5f);
      m.SetFloat("_BumpScale", s.normalScale);
      m.SetFloat("_OcclusionStrength", s.occlusion);
      m.SetFloat("_Metallic", s.metallic);
      m.SetFloat("_Smoothness", maps.mask != null ? s.smoothnessScale : s.smoothness);
      m.SetTexture("_BumpMap", maps.normal);
      if (maps.normal != null) m.EnableKeyword("_NORMALMAP"); else m.DisableKeyword("_NORMALMAP");
      m.SetTexture("_MaskMap", maps.mask);
      if (maps.mask != null) m.EnableKeyword("_MASKMAP"); else m.DisableKeyword("_MASKMAP");
      m.SetFloat("_ObjectSpace", 0f);   // world-space base; object-space variants are made at spawn by TownMaterials.Get
      m.DisableKeyword("_OBJECTSPACE");
      m.enableInstancing = false;   // SRP Batcher does the batching
    }

    // ---- mask packing (reads the source files from disk, so their import settings do not matter) ----

    static string PackMask(string dir, string folder, Snow.TownMaterials.Surface s, string rough, string ao, string metal, string arm)
    {
      string outPath = dir + "/" + folder + MASK_SUFFIX + ".png";
      var sources = new List<string>();
      foreach (var p in new[] { rough, ao, metal, arm }) if (p != null) sources.Add(p);
      if (File.Exists(outPath))
      {
        var outTime = File.GetLastWriteTimeUtc(outPath);
        bool stale = false;
        foreach (var p in sources) if (File.GetLastWriteTimeUtc(p) > outTime) stale = true;
        if (!stale) return outPath;
      }
      int size = 0;
      var R = Read(rough, ref size); var A = Read(ao, ref size); var M = Read(metal, ref size); var ARM = Read(arm, ref size);
      if (size == 0) { Debug.LogWarning("TownMaterialBaker: " + folder + ": could not read any mask source (JPG/PNG only)"); return null; }
      size = Mathf.Min(size, s.maxSize > 0 ? s.maxSize : 1024);
      var px = new Color32[size * size];
      byte defSmooth = (byte)Mathf.RoundToInt(Mathf.Clamp01(s.smoothness) * 255f);
      for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
          float u = (x + 0.5f) / size, v = (y + 0.5f) / size;
          byte occ = 255, met = 0, sm = defSmooth;
          if (ARM != null) { var c = Sample(ARM, u, v); occ = c.r; sm = (byte)(255 - c.g); met = c.b; }
          if (A != null) occ = Sample(A, u, v).r;
          if (R != null) sm = (byte)(255 - Sample(R, u, v).r);
          if (M != null) met = Sample(M, u, v).r;
          px[y * size + x] = new Color32(met, occ, 255, sm);
        }
      var tex = new Texture2D(size, size, TextureFormat.RGBA32, false, true);
      tex.SetPixels32(px); tex.Apply(false);
      File.WriteAllBytes(outPath, tex.EncodeToPNG());
      Object.DestroyImmediate(tex);
      AssetDatabase.ImportAsset(outPath, ImportAssetOptions.ForceUpdate);
      return outPath;
    }

    class Img { public Color32[] px; public int w, h; }

    static Img Read(string path, ref int size)
    {
      if (path == null) return null;
      var t = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
      try
      {
        if (!ImageConversion.LoadImage(t, File.ReadAllBytes(path), false)) { Debug.LogWarning("TownMaterialBaker: cannot read " + path); return null; }
        size = Mathf.Max(size, Mathf.Max(t.width, t.height));
        return new Img { px = t.GetPixels32(), w = t.width, h = t.height };
      }
      finally { Object.DestroyImmediate(t); }
    }

    // nearest texel is enough for a mask
    static Color32 Sample(Img t, float u, float v)
    {
      int x = Mathf.Min(t.w - 1, (int)(u * t.w)), y = Mathf.Min(t.h - 1, (int)(v * t.h));
      return t.px[y * t.w + x];
    }

    static void EnsureFolder(string path)
    {
      if (AssetDatabase.IsValidFolder(path)) return;
      string parent = Path.GetDirectoryName(path).Replace('\\', '/');
      EnsureFolder(parent);
      AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
  }
}
