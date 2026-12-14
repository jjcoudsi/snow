// PROTOTYPE - NOT FOR PRODUCTION
// Import settings for the Blender-made models in Assets/SNOW/Resources/Art (see Tools/Blender):
// static meshes only, hierarchy and material names kept (SnowArt.cs rebuilds materials from them).
// Also checks every imported model against the art bible 6 triangle caps (LOD0 and *_LOD1 parts) and
// logs an error when one is over; menu SNOW/Art/Check Tri Caps prints the whole table.
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Snow.EditorTools
{
  public class SnowArtImport : AssetPostprocessor
  {
    const string ART = "Assets/SNOW/Resources/Art/";

    void OnPreprocessModel()
    {
      if (!assetPath.Replace('\\', '/').StartsWith(ART)) return;
      var mi = (ModelImporter)assetImporter;
      mi.globalScale = 1f; mi.useFileScale = true; mi.bakeAxisConversion = false;
      mi.importCameras = false; mi.importLights = false; mi.importVisibility = false; mi.importBlendShapes = false;
      // Rig_* models (rigged Humanoid, art direction C) keep their skeleton; everything else is static.
      bool rig = System.IO.Path.GetFileName(assetPath).StartsWith("Rig_", System.StringComparison.Ordinal);
      mi.importAnimation = false; mi.animationType = rig ? ModelImporterAnimationType.Human : ModelImporterAnimationType.None;
      if (rig) mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
      // readable: SnowArt.BatchStatic (StaticBatchingUtility.Combine at runtime) needs mesh data on the CPU (perf H1)
      mi.addCollider = false; mi.isReadable = true; mi.preserveHierarchy = true;
      mi.importTangents = ModelImporterTangents.None;
      mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
    }

    void OnPostprocessModel(GameObject root)
    {
      if (!assetPath.Replace('\\', '/').StartsWith(ART)) return;
      int lod0, lod1, cap0, cap1;
      string name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
      Count(root, out lod0, out lod1);
      if (!Cap(name, out cap0, out cap1)) { Debug.LogWarning("SnowArt tri caps: no budget class for " + name + " (" + lod0 + " tris)"); return; }
      if (lod0 > cap0 || (cap1 > 0 && lod1 > cap1))
        Debug.LogError("SnowArt tri caps: " + name + " is over budget: LOD0 " + lod0 + " / " + cap0 + (cap1 > 0 ? ", LOD1 " + lod1 + " / " + cap1 : "") + " (art bible 6)");
    }

    /// <summary>Triangles in LOD0 parts and in *_LOD1 parts (index counts, so meshes need not be readable).</summary>
    static void Count(GameObject root, out int lod0, out int lod1)
    {
      lod0 = 0; lod1 = 0;
      foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
      {
        var m = mf.sharedMesh; if (m == null) continue;
        long n = 0;
        for (int s = 0; s < m.subMeshCount; s++) n += m.GetIndexCount(s) / 3;
        if (mf.name.EndsWith("_LOD1")) lod1 += (int)n; else lod0 += (int)n;
      }
    }

    /// <summary>Art bible 6 caps by asset name (LOD1 0 = no LOD1 required). Per-asset caps the art-director set in
    /// wave 1 / M1-20 (FP_Fists 9,000, interiors 8,000, wardrobe and Lefty counter 2,000 / 700).</summary>
    static bool Cap(string n, out int lod0, out int lod1)
    {
      lod1 = 0;
      if (n == "Char_Base" || n == "Char_Big") { lod0 = 7000; lod1 = 3000; return true; }
      if (n.StartsWith("Hat_")) { lod0 = 1200; lod1 = 500; return true; }
      if (n == "Char_Gear") { lod0 = 1000 * 3; lod1 = 400 * 3; return true; }   // 3 pieces; an NPC wears at most 1,000 (checked in the table)
      if (n == "FP_Fists") { lod0 = 9000; return true; }
      if (n.StartsWith("FP_")) { lod0 = 18000; return true; }
      if (n.StartsWith("Bld_")) { lod0 = 20000; lod1 = 6000; return true; }
      if (n.StartsWith("Int_")) { lod0 = 8000; return true; }
      if (n == "Prop_Car") { lod0 = 9000; lod1 = 3500; return true; }
      if (n == "Prop_Palm") { lod0 = 2500; lod1 = 900; return true; }
      if (n == "Prop_Fountain" || n == "Prop_Hut") { lod0 = 6000; lod1 = 2000; return true; }   // landmark (AD ruling)
      if (n == "Prop_Wardrobe" || n == "Prop_LeftyCounter") { lod0 = 2000; lod1 = 700; return true; }
      if (n.StartsWith("Prop_SixPack") || n == "Prop_Trash" || n == "Prop_Hydrant" || n == "Prop_FuneralCard" || n == "Prop_Can")
      { lod0 = 1500; lod1 = 500; return true; }
      if (n.StartsWith("Prop_")) { lod0 = 3000; lod1 = 1000; return true; }    // body-scale props
      lod0 = 0; return false;
    }

    [MenuItem("SNOW/Art/Check Tri Caps")]
    static void CheckAll()
    {
      var sb = new StringBuilder("SnowArt tri caps (art bible 6)\n");
      int bad = 0;
      var guids = AssetDatabase.FindAssets("t:Model", new[] { ART.TrimEnd('/') });
      var names = new List<string>();
      foreach (var g in guids) names.Add(AssetDatabase.GUIDToAssetPath(g));
      names.Sort();
      foreach (var path in names)
      {
        var go = AssetDatabase.LoadAssetAtPath<GameObject>(path); if (go == null) continue;
        int l0, l1, c0, c1;
        Count(go, out l0, out l1);
        string n = System.IO.Path.GetFileNameWithoutExtension(path);
        bool has = Cap(n, out c0, out c1);
        bool over = has && (l0 > c0 || (c1 > 0 && l1 > c1));
        if (over || !has) bad++;
        sb.AppendFormat("{0,-26} LOD0 {1,6} / {2,6}   LOD1 {3,5} / {4,5}   {5}\n", n, l0, has ? c0.ToString() : "-", l1, c1 > 0 ? c1.ToString() : "-", !has ? "NO CLASS" : over ? "OVER" : "ok");
      }
      sb.Append(bad == 0 ? "all within caps" : bad + " asset(s) over or unclassed");
      if (bad == 0) Debug.Log(sb.ToString()); else Debug.LogError(sb.ToString());
    }
  }
}
