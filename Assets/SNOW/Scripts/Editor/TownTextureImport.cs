// PROTOTYPE - NOT FOR PRODUCTION
// Import settings for the town's CC0 PBR textures (ART_BIBLE_C 3.2 / 9.1), by file-name suffix, for every texture under
// Assets/SNOW/Art/Textures/<folder>/ (ambientCG: <id>_1K-JPG_Color.jpg, _NormalGL, _Roughness, _AmbientOcclusion,
// _Metalness; Poly Haven: <id>_diff_2k.jpg, _nor_gl, _rough, _ao, _arm). Max size and aniso come from the surface in
// Resources/Data/town_materials.json that lists the folder (walls 1024 / aniso 2, ground 2048 / aniso 4).
//   Color / diff            sRGB, BC7 (Standalone), mipmaps
//   NormalGL / nor_gl       Normal map, BC5
//   SNOWMask (baked)        linear, BC7 (R metal, G AO, B detail, A smooth)
//   Roughness / AO / metal  linear, BC4: only read from disk by the baker to pack the mask, never shipped
//   NormalDX / nor_dx       warned about (DirectX green channel; Unity wants the OpenGL one)
// Any import or delete under the folder (or a json edit) re-bakes the materials (TownMaterialBaker).
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Snow.EditorTools
{
  public class TownTextureImport : AssetPostprocessor
  {
    public const string ROOT = "Assets/SNOW/Art/Textures/";
    public const string JSON = "Assets/SNOW/Resources/Data/town_materials.json";

    public enum Kind { Ignore, Albedo, NormalGL, NormalDX, Roughness, AO, Metal, Arm, Mask }

    /// <summary>What a texture file is, from its map-type suffix: the last name token after dropping trailing resolution /
    /// format tokens (split on _ - . and space, case-insensitive). "painted_metal_shutter_diff_2k" -> Albedo,
    /// "Plaster001_1K-JPG_Color" -> Albedo, "asphalt_02_nor_gl_2k" -> NormalGL.</summary>
    public static Kind Classify(string path)
    {
      string n = System.IO.Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
      var t = new List<string>(n.Split('_', '-', '.', ' '));
      t.RemoveAll(string.IsNullOrEmpty);
      while (t.Count > 1 && ResOrFormat(t[t.Count - 1])) t.RemoveAt(t.Count - 1);
      if (t.Count < 2) return Kind.Ignore;   // "Plaster001.png" preview
      string last = t[t.Count - 1], prev = t[t.Count - 2];
      if ((last == "gl" || last == "dx") && (prev == "nor" || prev == "normal")) return last == "gl" ? Kind.NormalGL : Kind.NormalDX;
      switch (last)
      {
        case "snowmask": case "maskmap": case "mask": return Kind.Mask;
        case "normalgl": return Kind.NormalGL;
        case "normaldx": return Kind.NormalDX;
        case "arm": return Kind.Arm;
        case "roughness": case "rough": return Kind.Roughness;
        case "ambientocclusion": case "ao": case "occlusion": return Kind.AO;
        case "metalness": case "metallic": case "metal": return Kind.Metal;
        case "color": case "diff": case "diffuse": case "albedo": case "basecolor": case "col": return Kind.Albedo;
        default: return Kind.Ignore;   // displacement, height, opacity
      }
    }

    static bool ResOrFormat(string s)
    {
      if (s == "jpg" || s == "jpeg" || s == "png" || s == "exr" || s == "tif" || s == "tiff") return true;
      return s.Length >= 2 && s[s.Length - 1] == 'k' && int.TryParse(s.Substring(0, s.Length - 1), out _);
    }

    /// <summary>The folder name directly under ROOT for an asset path, or null.</summary>
    public static string FolderOf(string assetPath)
    {
      string p = assetPath.Replace('\\', '/');
      if (!p.StartsWith(ROOT, System.StringComparison.Ordinal)) return null;
      int s = p.IndexOf('/', ROOT.Length);
      return s < 0 ? null : p.Substring(ROOT.Length, s - ROOT.Length);
    }

    /// <summary>The town_materials.json surface that lists folder (primary or backup), or null.</summary>
    public static Snow.TownMaterials.Surface SurfaceFor(string folder)
    {
      if (folder == null) return null;
      var ta = AssetDatabase.LoadAssetAtPath<TextAsset>(JSON);
      var doc = Snow.TownMaterials.Parse(ta != null ? ta.text : null);
      foreach (var s in doc.surfaces)
        if (s != null && s.folders != null)
          foreach (var f in s.folders) if (string.Equals(f, folder, System.StringComparison.OrdinalIgnoreCase)) return s;
      return null;
    }

    void OnPreprocessTexture()
    {
      string folder = FolderOf(assetPath);
      if (folder == null) return;
      var ti = (TextureImporter)assetImporter;
      var surf = SurfaceFor(folder);
      int max = surf != null && surf.maxSize > 0 ? surf.maxSize : 1024;
      int aniso = surf != null && surf.aniso > 0 ? surf.aniso : 2;
      var kind = Classify(assetPath);

      ti.mipmapEnabled = true;
      ti.wrapMode = TextureWrapMode.Repeat;
      ti.filterMode = FilterMode.Trilinear;
      ti.anisoLevel = aniso;
      ti.isReadable = false;
      ti.alphaIsTransparency = false;
      ti.textureCompression = TextureImporterCompression.CompressedHQ;
      TextureImporterFormat fmt = TextureImporterFormat.BC7;
      switch (kind)
      {
        case Kind.Albedo:
          ti.textureType = TextureImporterType.Default; ti.sRGBTexture = true;
          ti.alphaSource = TextureImporterAlphaSource.None;
          break;
        case Kind.NormalGL:
        case Kind.NormalDX:
          if (kind == Kind.NormalDX) Debug.LogWarning("TownTextureImport: " + assetPath + " is a DirectX normal map; use the NormalGL / nor_gl file (ART_BIBLE_C 9.1).");
          ti.textureType = TextureImporterType.NormalMap; ti.sRGBTexture = false; ti.convertToNormalmap = false;
          fmt = TextureImporterFormat.BC5;
          break;
        case Kind.Mask:
          ti.textureType = TextureImporterType.Default; ti.sRGBTexture = false;
          ti.alphaSource = TextureImporterAlphaSource.FromInput;
          break;
        default:
          // pack sources (roughness, AO, metal, arm) and unused maps: linear, small, never referenced by a material
          ti.textureType = TextureImporterType.Default; ti.sRGBTexture = false;
          ti.alphaSource = TextureImporterAlphaSource.None;
          if (kind != Kind.Arm) fmt = TextureImporterFormat.BC4;
          if (kind == Kind.Ignore) max = Mathf.Min(max, 512);
          break;
      }
      ti.maxTextureSize = max;
      foreach (var platform in new[] { "Standalone" })
      {
        var ps = ti.GetPlatformTextureSettings(platform);
        ps.overridden = true;
        ps.maxTextureSize = max;
        ps.format = fmt;
        ps.textureCompression = TextureImporterCompression.CompressedHQ;
        ti.SetPlatformTextureSettings(ps);
      }
    }

    static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
    {
      if (Touches(imported) || Touches(deleted) || Touches(moved) || Touches(movedFrom)) TownMaterialBaker.Schedule();
    }

    static bool Touches(string[] paths)
    {
      foreach (var p in paths)
      {
        string q = p.Replace('\\', '/');
        if (q == JSON) return true;
        if (FolderOf(q) != null && !q.EndsWith(TownMaterialBaker.MASK_SUFFIX + ".png", System.StringComparison.OrdinalIgnoreCase) && !q.EndsWith(".meta")) return true;
      }
      return false;
    }
  }
}
