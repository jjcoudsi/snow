// PROTOTYPE - NOT FOR PRODUCTION
// Look and cost of the Mixamo bodies in Assets/SNOW/ThirdParty/Mixamo/Characters/<Name>/ (art direction C,
// docs/studio/wave4/ART_BIBLE_C.md sections 3.1-3.3, docs/studio/wave7/CHARACTER_LOOK_PERF.md).
//  * Textures (<Name>/Textures/, extracted by CharacterAnimatorBuilder.ExtractBodyTextures):
//      *_Normal*                      -> Normal map (BC5)
//      *_Gloss* / *_Specular* / *_Opacity* / *_Emissive* -> linear, 512 (not used by the URP Lit materials below)
//      *_Diffuse*                     -> sRGB albedo (BC7), alpha kept (hair cut-out; lash cut-out on body atlases).
//                                        Remy-style separate *_Opacity maps: packed into the diffuse alpha beforehand by
//                                        Tools/Art/pack_mixamo_opacity.py (outside Unity; originals backed up)
//    Max size (bible 3.2): 2048 for bodies worn by a cop, named cast or the player (characters.json "sources"),
//    1024 for crowd-only bodies and for every hair atlas. Re-import <Name>/Textures after changing the cast list.
//  * Materials (embedded in the FBX, rewritten on import): URP Lit, metallic workflow, metallic 0, constant smoothness
//    (the Mixamo gloss maps read as wet plastic under our sun), albedo + normal from <Name>/Textures, white base colour
//    (RiggedCharacters.Tint multiplies _BaseColor later). Hair / eyelash materials: alpha clip, two-sided, never blended.
//    Texture lookup per material: the material's own albedo if it already points into <Name>/Textures, else by name:
//    "<..>_body" -> 1st *_Diffuse, "<..>_body1" -> 2nd, "<..>_hair" -> last; Remy-style "Topmat" -> "*_Top_Diffuse",
//    "Eyelashmat" -> "*_Body_Diffuse" (as in the original FBX).
using System.Collections.Generic;
using System.IO;
using Snow.Sim;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Snow.EditorTools
{
  public class MixamoLookImport : AssetPostprocessor
  {
    // Bible 3.1: skin 0.35-0.45, fabric 0.05-0.25. The body atlas holds skin and clothes in one material, so one value between.
    public const float BodySmoothness = 0.3f, HairSmoothness = 0.32f, HairCutoff = 0.4f;
    public const int CastSize = 2048, CrowdSize = 1024, HairSize = 1024, UnusedMapSize = 512;
    const string CharactersJson = "Assets/SNOW/Resources/Data/characters.json";

    public override int GetPostprocessOrder() { return 100; }   // after URP / CharacterImport defaults

    static string Norm(string p) { return (p ?? "").Replace('\\', '/'); }

    /// <summary>"Assets/.../Characters/Kate/Textures/x.png" or ".../Characters/Kate/Kate.fbx" -> "Kate" (null when outside).</summary>
    public static string BodyName(string path)
    {
      path = Norm(path);
      if (!path.StartsWith(CharacterImport.MixamoBodies, System.StringComparison.Ordinal)) return null;
      string rest = path.Substring(CharacterImport.MixamoBodies.Length);
      int slash = rest.IndexOf('/');
      return slash > 0 ? rest.Substring(0, slash) : null;
    }

    static bool IsHairName(string n)
    {
      n = (n ?? "").ToLowerInvariant();
      return n.Contains("hair") || n.Contains("lash") || n.Contains("beard") || n.Contains("brow");
    }

    // ---------------------------------------------------------------- textures

    void OnPreprocessTexture()
    {
      string body = BodyName(assetPath);
      if (body == null || !Norm(assetPath).Contains("/Textures/")) return;
      var ti = (TextureImporter)assetImporter;
      string file = Path.GetFileNameWithoutExtension(assetPath);
      string f = file.ToLowerInvariant();
      ti.mipmapEnabled = true;
      ti.anisoLevel = 2;
      ti.isReadable = false;
      ti.textureCompression = TextureImporterCompression.CompressedHQ;   // desktop: BC7 colour, BC5 normal
      ti.crunchedCompression = false;
      bool hair = IsHairSet(body, file);
      int size = hair ? HairSize : (CastBody(body) ? CastSize : CrowdSize);
      if (f.Contains("_normal"))
      {
        ti.textureType = TextureImporterType.NormalMap;
        ti.sRGBTexture = false;
        ti.maxTextureSize = size;
      }
      else if (f.Contains("_diffuse") || f.Contains("_basecolor") || f.Contains("_albedo"))
      {
        ti.textureType = TextureImporterType.Default;
        ti.sRGBTexture = true;
        // Alpha kept on every albedo: body atlases carry the eyelash cut-out in it (Brian's Ch01_hair lash material samples
        // Ch01_1001; Remy's Eyelashmat samples Remy_Body, alpha packed from Remy_Body_Opacity by
        // Tools/Art/pack_mixamo_opacity.py). Opaque body materials ignore it; BC7 costs the same with or without alpha.
        ti.alphaSource = TextureImporterAlphaSource.FromInput;
        ti.alphaIsTransparency = hair;   // dilates colour under the clipped texels: no dark fringe on hair cards
        ti.maxTextureSize = size;
      }
      else
      {
        // gloss / specular / opacity / emissive: data maps, not referenced by the URP Lit materials (constant smoothness)
        ti.textureType = TextureImporterType.Default;
        ti.sRGBTexture = false;
        ti.alphaIsTransparency = false;
        ti.maxTextureSize = UnusedMapSize;
        ti.textureCompression = TextureImporterCompression.Compressed;
      }
    }

    /// <summary>True when the file is the hair atlas of its body: a "Hair" part (Remy style), or the last numbered
    /// set (ChNN_1002 / Leonard's 1003) when that set has no Glossiness map (Mixamo ships gloss for body sets only).</summary>
    static bool IsHairSet(string body, string file)
    {
      if (IsHairName(file)) return true;
      string key = SetKey(file);
      if (key == null) return false;
      var keys = SetKeys(body);
      if (keys.Count < 2 || keys[keys.Count - 1] != key) return false;
      string dir = CharacterImport.MixamoBodies + body + "/Textures/";
      foreach (var p in Directory.GetFiles(dir, key + "_Gloss*")) return false;
      return true;
    }

    /// <summary>"Ch22_1002_Diffuse" -> "Ch22_1002"; "Remy_Hair_Diffuse" -> "Remy_Hair"; null without a map suffix.</summary>
    static string SetKey(string file)
    {
      int us = file.LastIndexOf('_');
      return us > 0 ? file.Substring(0, us) : null;
    }

    /// <summary>The body's texture sets, sorted ("Ch22_1001", "Ch22_1002"), from the *_Diffuse files on disk.</summary>
    static List<string> SetKeys(string body)
    {
      var keys = new List<string>();
      string dir = CharacterImport.MixamoBodies + body + "/Textures";
      if (!Directory.Exists(dir)) return keys;
      foreach (var p in Directory.GetFiles(dir, "*_Diffuse.*"))
      {
        if (p.EndsWith(".meta", System.StringComparison.OrdinalIgnoreCase)) continue;
        string k = SetKey(Path.GetFileNameWithoutExtension(p));
        if (k != null && !keys.Contains(k)) keys.Add(k);
      }
      keys.Sort(System.StringComparer.Ordinal);
      return keys;
    }

    static HashSet<string> _castBodies;
    /// <summary>Bodies worn by a cop, named cast member or the player (characters.json), which get 2048 maps.</summary>
    static bool CastBody(string body)
    {
      if (_castBodies == null)
      {
        _castBodies = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        var cat = CharacterCatalog.Parse(File.Exists(CharactersJson) ? File.ReadAllText(CharactersJson) : null);
        var ids = new List<string>(cat.Cops);
        ids.AddRange(cat.Cast.Values);
        if (!string.IsNullOrEmpty(cat.Player)) ids.Add(cat.Player);
        foreach (var id in ids)
        {
          string name;
          if (id != null && cat.Sources.TryGetValue(id, out name) && !string.IsNullOrEmpty(name)) _castBodies.Add(name);
        }
      }
      return _castBodies.Contains(body);
    }

    // ---------------------------------------------------------------- materials

    static readonly int BaseMap = Shader.PropertyToID("_BaseMap"), MainTex = Shader.PropertyToID("_MainTex");

    void OnPostprocessMaterial(Material m)
    {
      string body = BodyName(assetPath);
      if (body == null || m == null || !assetPath.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase)) return;
      var lit = Shader.Find("Universal Render Pipeline/Lit");
      if (lit == null) return;   // not a URP project: leave the importer's material alone

      Texture prior = null;
      if (m.HasProperty(BaseMap)) prior = m.GetTexture(BaseMap);
      if (prior == null && m.HasProperty(MainTex)) prior = m.GetTexture(MainTex);
      string albedoPath = ResolveAlbedo(body, m.name, prior);
      Texture2D albedo = Load(albedoPath), normal = null;
      if (albedo != null)
      {
        string set = SetKey(Path.GetFileNameWithoutExtension(albedoPath));
        normal = Load(FindMap(body, set, "_Normal"));
      }
      if (albedo == null && prior == null) return;   // e.g. Y Bot: plain colours, nothing to fix
      bool hair = IsHairName(m.name);

      m.shader = lit;
      m.SetFloat("_WorkflowMode", 1f);   // metallic
      m.SetTexture("_BaseMap", albedo != null ? albedo : prior);
      m.SetTexture("_MainTex", albedo != null ? albedo : prior);
      m.SetColor("_BaseColor", Color.white);
      m.SetColor("_Color", Color.white);
      m.SetTexture("_BumpMap", normal);
      m.SetFloat("_BumpScale", 1f);
      SetKeyword(m, "_NORMALMAP", normal != null);
      m.SetFloat("_Metallic", 0f);
      m.SetTexture("_MetallicGlossMap", null);
      m.SetTexture("_SpecGlossMap", null);
      m.SetFloat("_Smoothness", hair ? HairSmoothness : BodySmoothness);
      m.SetFloat("_GlossMapScale", 1f);
      m.SetFloat("_SmoothnessTextureChannel", 0f);
      SetKeyword(m, "_METALLICSPECGLOSSMAP", false);
      SetKeyword(m, "_SPECGLOSSMAP", false);
      SetKeyword(m, "_SPECULAR_SETUP", false);
      SetKeyword(m, "_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A", false);
      m.SetTexture("_OcclusionMap", null);
      SetKeyword(m, "_OCCLUSIONMAP", false);
      m.SetTexture("_EmissionMap", null);
      m.SetColor("_EmissionColor", Color.black);
      SetKeyword(m, "_EMISSION", false);
      m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
      m.SetFloat("_SpecularHighlights", 1f);
      m.SetFloat("_EnvironmentReflections", 1f);
      m.SetFloat("_ReceiveShadows", 1f);
      SetKeyword(m, "_RECEIVE_SHADOWS_OFF", false);

      // Surface: always opaque (bible 3.1: hair alpha-clips, never blends).
      m.SetFloat("_Surface", 0f);
      m.SetFloat("_Blend", 0f);
      m.SetFloat("_SrcBlend", (float)BlendMode.One);
      m.SetFloat("_DstBlend", (float)BlendMode.Zero);
      m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
      m.SetFloat("_DstBlendAlpha", (float)BlendMode.Zero);
      m.SetFloat("_ZWrite", 1f);
      m.SetFloat("_AlphaToMask", 0f);
      SetKeyword(m, "_SURFACE_TYPE_TRANSPARENT", false);
      SetKeyword(m, "_ALPHAPREMULTIPLY_ON", false);
      SetKeyword(m, "_ALPHAMODULATE_ON", false);
      m.SetShaderPassEnabled("DepthOnly", true);
      m.SetShaderPassEnabled("ShadowCaster", true);
      if (hair)
      {
        m.SetFloat("_AlphaClip", 1f);
        m.SetFloat("_Cutoff", HairCutoff);
        m.SetFloat("_Cull", (float)CullMode.Off);   // hair / lash cards are single planes
        SetKeyword(m, "_ALPHATEST_ON", true);
        m.SetOverrideTag("RenderType", "TransparentCutout");
        m.renderQueue = (int)RenderQueue.AlphaTest;
      }
      else
      {
        m.SetFloat("_AlphaClip", 0f);
        m.SetFloat("_Cull", (float)CullMode.Back);
        SetKeyword(m, "_ALPHATEST_ON", false);
        m.SetOverrideTag("RenderType", "Opaque");
        m.renderQueue = (int)RenderQueue.Geometry;
      }
      m.SetFloat("_QueueOffset", 0f);
      m.enableInstancing = false;   // skinned meshes can't instance; keeps one SRP Batcher variant
    }

    static void SetKeyword(Material m, string k, bool on) { if (on) m.EnableKeyword(k); else m.DisableKeyword(k); }

    Texture2D Load(string path)
    {
      if (string.IsNullOrEmpty(path)) return null;
      context.DependsOnArtifact(path);
      return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    /// <summary>Albedo for material matName of body: its own texture if that already lies in &lt;body&gt;/Textures, else by name.</summary>
    static string ResolveAlbedo(string body, string matName, Texture prior)
    {
      string dir = CharacterImport.MixamoBodies + body + "/Textures/";
      if (prior != null)
      {
        string p = Norm(AssetDatabase.GetAssetPath(prior));
        if (p.StartsWith(dir, System.StringComparison.Ordinal)) return p;
      }
      var keys = SetKeys(body);
      if (keys.Count == 0) return null;
      string n = (matName ?? "").ToLowerInvariant();
      if (n.EndsWith("mat", System.StringComparison.Ordinal)) n = n.Substring(0, n.Length - 3);   // Remy: "Topmat" -> "top"
      int us = n.LastIndexOf('_');
      string part = us >= 0 ? n.Substring(us + 1) : n;                                            // "ch22_body1" -> "body1"
      foreach (var k in keys)                                                                     // named sets: "Remy_Top"
        if (k.ToLowerInvariant().EndsWith("_" + part, System.StringComparison.Ordinal)) return FindMap(body, k, "_Diffuse");
      string key;
      if (part.Contains("lash"))                                                                  // Remy: Eyelashmat uses Remy_Body
        foreach (var k in keys) if (k.ToLowerInvariant().EndsWith("_body", System.StringComparison.Ordinal)) return FindMap(body, k, "_Diffuse");
      if (IsHairName(part))
      {
        key = keys[keys.Count - 1];                                                               // ChNN_1002 / 1003
        foreach (var k in keys) if (k.ToLowerInvariant().EndsWith("_hair", System.StringComparison.Ordinal)) key = k;   // Remy lashes
      }
      else
      {
        int idx = 0;
        string digits = part.TrimStart('b', 'o', 'd', 'y');
        if (part.StartsWith("body", System.StringComparison.Ordinal) && digits.Length > 0) int.TryParse(digits, out idx);
        key = keys[Mathf.Clamp(idx, 0, keys.Count - 1)];
      }
      return FindMap(body, key, "_Diffuse");
    }

    /// <summary>"&lt;body&gt;/Textures/&lt;set&gt;&lt;suffix&gt;.*" (asset path) or null.</summary>
    static string FindMap(string body, string set, string suffix)
    {
      if (string.IsNullOrEmpty(set)) return null;
      string dir = CharacterImport.MixamoBodies + body + "/Textures";
      if (!Directory.Exists(dir)) return null;
      foreach (var p in Directory.GetFiles(dir, set + suffix + ".*"))
        if (!p.EndsWith(".meta", System.StringComparison.OrdinalIgnoreCase)) return Norm(p);
      return null;
    }
  }
}
