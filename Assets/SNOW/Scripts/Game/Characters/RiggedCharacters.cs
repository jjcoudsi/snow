// PROTOTYPE - NOT FOR PRODUCTION
// Rigged (Mixamo, Humanoid) characters, art direction C (docs/studio/wave4/ART_DIRECTIONS.md, "Something true for all 3").
// Person.Make calls RiggedCharacters.TryBuild first. It builds a rigged person only when ALL of these exist:
//   Resources/Data/characters.json         lists model ids for civilians / cops / cast (Sim CharacterCatalog)
//   Resources/<root>/<id>                  a model or prefab with a Humanoid avatar (FBX import: Rig > Humanoid)
//   Resources/<root>/<controller>          the AnimatorController from menu SNOW/Build Character Animator
// Resources/<root> can be Assets/SNOW/Resources/Characters/ or, for the git-ignored Mixamo download
// (docs/studio/wave4/MIXAMO_DOWNLOADS.md section 6), Assets/SNOW/ThirdParty/Mixamo/Resources/Characters/, which the menu
// SNOW/Build Character Animator fills with one prefab per characters.json "sources" entry plus both controllers.
// Otherwise it returns false and Person builds today's procedural person, so the game runs unchanged without the files.
// Rigged characters never go through SnowArt.Spawn (which strips Animators from Resources/Art models).
using System.Collections.Generic;
using Snow.Sim;
using UnityEngine;

namespace Snow
{
  public static class RiggedCharacters
  {
    static CharacterCatalog _catalog;
    static RuntimeAnimatorController _controller;
    static bool _loaded, _enabled;
    static int _variant;
    static readonly Dictionary<string, GameObject> Models = new Dictionary<string, GameObject>();
    static readonly List<string> Candidates = new List<string>(8);
    // (source material, hex) -> tinted copy, shared by every character that wears it (keeps the SRP Batcher happy).
    static readonly Dictionary<Material, Dictionary<string, Material>> Tinted = new Dictionary<Material, Dictionary<string, Material>>();
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor"), ColorId = Shader.PropertyToID("_Color");

    /// <summary>The catalog (empty when characters.json is missing). Loaded once.</summary>
    public static CharacterCatalog Catalog { get { Load(); return _catalog; } }

    /// <summary>True when the catalog lists models and the animator controller exists.</summary>
    public static bool Enabled { get { Load(); return _enabled; } }

    static void Load()
    {
      if (_loaded) return;
      _loaded = true;
      var ta = Resources.Load<TextAsset>("Data/characters");
      _catalog = CharacterCatalog.Parse(ta != null ? ta.text : null);
      if (_catalog.Empty) return;
      _controller = Resources.Load<RuntimeAnimatorController>(_catalog.Root + "/" + _catalog.Controller);
      if (_controller == null)
      {
        // quiet until models are actually dropped in; then say why they are not used
        if (AnyModelPresent()) Debug.LogWarning("RiggedCharacters: models found but no controller at Resources/" + _catalog.Root + "/" + _catalog.Controller + " (menu SNOW/Build Character Animator); people stay procedural.");
        return;
      }
      _enabled = true;
    }

    static bool AnyModelPresent()
    {
      foreach (var id in _catalog.Civilians) if (Model(id) != null) return true;
      foreach (var id in _catalog.Cops) if (Model(id) != null) return true;
      foreach (var kv in _catalog.Cast) if (Model(kv.Value) != null) return true;
      return false;
    }

    /// <summary>A model or prefab at Resources/&lt;root&gt;/&lt;id&gt; (cached; null when missing). Used for the player's arms too.</summary>
    public static GameObject LoadModel(string id)
    {
      Load();
      return string.IsNullOrEmpty(id) ? null : Model(id);
    }

    /// <summary>An AnimatorController at Resources/&lt;root&gt;/&lt;name&gt; (null when missing).</summary>
    public static RuntimeAnimatorController LoadController(string name)
    {
      Load();
      return string.IsNullOrEmpty(name) ? null : Resources.Load<RuntimeAnimatorController>(_catalog.Root + "/" + name);
    }

    static GameObject Model(string id)
    {
      GameObject g;
      if (!Models.TryGetValue(id, out g)) { g = Resources.Load<GameObject>(_catalog.Root + "/" + id); Models[id] = g; }
      return g;
    }

    /// <summary>Builds a rigged body for o under p (facing +z, feet at the origin) and hands p its driver.
    /// False, with nothing created, when rigged characters are off or no listed model for o is present and Humanoid.</summary>
    public static bool TryBuild(Person p, PersonLook o)
    {
      if (!Enabled || p == null || o == null) return false;
      bool police = o.hat == "police";
      _catalog.Candidates(o.name, police, _variant++, Candidates);
      for (int i = 0; i < Candidates.Count; i++)
      {
        var src = Model(Candidates[i]);
        if (src == null) continue;
        var inst = Object.Instantiate(src, p.transform, false);
        inst.name = "rig " + Candidates[i];
        inst.transform.localPosition = Vector3.zero; inst.transform.localRotation = Quaternion.identity;
        var anim = inst.GetComponentInChildren<Animator>(true);
        if (anim == null) anim = inst.AddComponent<Animator>();
        if (anim.avatar == null || !anim.avatar.isHuman || !anim.avatar.isValid)
        {
          Debug.LogWarning("RiggedCharacters: " + Candidates[i] + " has no valid Humanoid avatar (import Rig > Animation Type: Humanoid); skipped.");
          Object.Destroy(inst);
          Models[Candidates[i]] = null;  // don't try it again
          continue;
        }
        Setup(inst, anim, _catalog.TintFor(o.name, police));
        p.UseRig(new CharacterAnimDriver(anim, _catalog.WalkSpeed, _catalog.RunSpeed));
        return true;
      }
      return false;
    }

    /// <summary>QA (Editor menu SNOW/Dev/Capture Character Shots): builds model id under parent exactly as TryBuild would
    /// (same prefab, controller, renderer setup and tint set for tintName / police), without a Person. The Animator is
    /// set to AlwaysAnimate so a caller can pose it with Animator.Update before rendering. Null when rigged characters
    /// are off or the model is missing or not Humanoid. The caller destroys the result.</summary>
    public static GameObject BuildPreview(string id, string tintName, bool police, Transform parent)
    {
      if (!Enabled || string.IsNullOrEmpty(id)) return null;
      var src = Model(id);
      if (src == null) return null;
      var inst = Object.Instantiate(src, parent, false);
      inst.name = "preview " + id;
      inst.transform.localPosition = Vector3.zero; inst.transform.localRotation = Quaternion.identity;
      var anim = inst.GetComponentInChildren<Animator>(true);
      if (anim == null || anim.avatar == null || !anim.avatar.isHuman || !anim.avatar.isValid) { Object.Destroy(inst); return null; }
      Setup(inst, anim, _catalog.TintFor(tintName, police));
      anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
      return inst;
    }

    static void Setup(GameObject inst, Animator anim, Dictionary<string, string> tint)
    {
      anim.runtimeAnimatorController = _controller;
      anim.applyRootMotion = false;                                   // movement comes from NavMesh / our steering
      anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;    // off screen: state advances, bones don't
      anim.updateMode = AnimatorUpdateMode.Normal;
      foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);   // hits use HitRegistry ids, not colliders
      foreach (var c in inst.GetComponentsInChildren<Camera>(true)) Object.Destroy(c);
      foreach (var c in inst.GetComponentsInChildren<Light>(true)) Object.Destroy(c);
      var renderers = inst.GetComponentsInChildren<Renderer>(true);
      foreach (var r in renderers)
      {
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        var smr = r as SkinnedMeshRenderer;
        if (smr != null)
        {
          smr.updateWhenOffscreen = false;
          // No TAA or motion blur in the URP setup (MoodDirector: AA None; MoodProfiles: no MotionBlur), so nothing
          // reads skinned motion vectors. Off = no previous-frame skinned vertex buffer per character.
          // Turn back on if TAA, STP or motion blur is ever added (docs/studio/wave5/npc-budget.md section 4).
          smr.skinnedMotionVectors = false;
        }
        if (tint != null) Tint(r, tint);
      }
      AddLods(inst, renderers);
      ApplyLodCosts(inst);
    }

    static readonly HashSet<Renderer> SeenLod = new HashSet<Renderer>();

    /// <summary>Per-LOD cost rules for a model that ships its own LODGroup (docs/studio/wave5/npc-budget.md, ART_BIBLE_C 5.2):
    /// skinned renderers first used at LOD1 or later skin with 2 bones per vertex, and renderers first used at LOD2 or later
    /// cast no shadows. A renderer shared with a closer LOD keeps the closer LOD's settings. No-op for the cull-only
    /// LODGroup that AddLods adds (one level). Spawn time only.</summary>
    static void ApplyLodCosts(GameObject inst)
    {
      var g = inst.GetComponentInChildren<LODGroup>(true);
      if (g == null) return;
      var lods = g.GetLODs();
      if (lods.Length < 2) return;
      SeenLod.Clear();
      for (int i = 0; i < lods.Length; i++)
      {
        var rs = lods[i].renderers;
        if (rs == null) continue;
        for (int j = 0; j < rs.Length; j++)
        {
          var r = rs[j];
          if (r == null || !SeenLod.Add(r) || i == 0) continue;
          var smr = r as SkinnedMeshRenderer;
          if (smr != null) smr.quality = SkinQuality.Bone2;
          if (i >= 2) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
      }
      SeenLod.Clear();
    }

    /// <summary>Colour-swap hook (cops vs civilians vs cast): every material whose name contains a tint key
    /// (case-insensitive) is swapped for a cached copy with _BaseColor (URP) / _Color set to the tint.
    /// Spawn time only; shared copies, no MaterialPropertyBlock (that would break SRP Batcher batching).
    /// Mixamo bodies share one atlas material ("Ch22_body") between skin and clothes but split each garment into its own
    /// renderer ("Ch22_Shirt", "Ch22_Pants"), so a renderer whose name holds a key gets all its slots tinted too, except
    /// hair / lash slots. Only that renderer gets the copy, so skin on the same atlas stays untinted.
    /// When characters.json "garmentMeans" lists the renderer (Tools/Art/garment_means.py), its colour is
    /// CharacterCatalog.MatchedTint (tint / garment mean per channel) instead of the plain tint, so dark garments
    /// (Joe's navy suit, Alex's black sweater) reach the tint instead of multiplying to near-black.</summary>
    public static void Tint(Renderer r, Dictionary<string, string> tint)
    {
      var sm = r.sharedMaterials; bool hit = false;
      string rendererHex = null, rendererMean = null;
      string rn = r.name.ToLowerInvariant();
      foreach (var kv in tint)
        if (rn.IndexOf(kv.Key, System.StringComparison.Ordinal) >= 0) { rendererHex = kv.Value; break; }
      if (rendererHex != null) Catalog.GarmentMeans.TryGetValue(rn, out rendererMean);
      for (int i = 0; i < sm.Length; i++)
      {
        if (sm[i] == null) continue;
        string n = sm[i].name.ToLowerInvariant();
        string hex = null, mean = null;
        foreach (var kv in tint)
          if (n.IndexOf(kv.Key, System.StringComparison.Ordinal) >= 0) { hex = kv.Value; break; }
        if (hex == null && rendererHex != null && n.IndexOf("hair", System.StringComparison.Ordinal) < 0 && n.IndexOf("lash", System.StringComparison.Ordinal) < 0) { hex = rendererHex; mean = rendererMean; }
        if (hex == null) continue;
        sm[i] = TintedCopy(sm[i], hex, mean); hit = true;
      }
      if (hit) r.sharedMaterials = sm;
    }

    /// <summary>Shared tinted copy of src per (hex, mean). mean null: _BaseColor = hex (plain multiply). Otherwise the
    /// matched colour that lands the garment mean on hex (may exceed 1; URP Lit doesn't clamp _BaseColor).</summary>
    static Material TintedCopy(Material src, string hex, string mean)
    {
      Dictionary<string, Material> byHex;
      if (!Tinted.TryGetValue(src, out byHex)) { byHex = new Dictionary<string, Material>(); Tinted[src] = byHex; }
      string key = mean == null ? hex : hex + "@" + mean;
      Material m;
      if (byHex.TryGetValue(key, out m)) return m;
      Color c;
      if (!ColorUtility.TryParseHtmlString(hex, out c)) return src;
      float mr, mg, mb;
      if (mean != null && CharacterCatalog.MatchedTint(hex, mean, QualitySettings.activeColorSpace == ColorSpace.Linear, CharacterCatalog.MaxTintGain, out mr, out mg, out mb))
        c = new Color(mr, mg, mb, 1f);
      m = new Material(src) { name = src.name + " " + key };
      if (m.HasProperty(BaseColorId)) m.SetColor(BaseColorId, c);
      if (m.HasProperty(ColorId)) m.SetColor(ColorId, c);
      byHex[key] = m;
      return m;
    }

    /// <summary>LOD hook. A model that ships its own LODGroup (FBX with _LOD0/_LOD1 meshes, or Unity 6 Mesh LOD
    /// import) keeps it. Otherwise one LOD level is added so tiny, far characters are culled, which with
    /// CullUpdateTransforms also stops their bone updates.</summary>
    static void AddLods(GameObject inst, Renderer[] renderers)
    {
      if (inst.GetComponentInChildren<LODGroup>(true) != null || renderers.Length == 0) return;
      var g = inst.AddComponent<LODGroup>();
      g.SetLODs(new[] { new LOD(Mathf.Clamp(_catalog.CullScreenHeight, 0.001f, 0.5f), renderers) });
      g.RecalculateBounds();
    }
  }
}
