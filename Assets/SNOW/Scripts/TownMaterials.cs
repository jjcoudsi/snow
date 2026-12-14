// PROTOTYPE - NOT FOR PRODUCTION
// Town re-art (ART_BIBLE_C 9.2-9.4): swaps the v1 flat-colour building materials for world-space PBR materials
// (SNOW/Triplanar Lit) driven by Resources/Data/town_materials.json. SnowArt.Spawn asks For() for every material slot.
// Safe by default: the PBR materials only exist once the editor has baked them from downloaded CC0 textures
// (Editor/TownMaterialBaker.cs writes Resources/Materials/Town/<surface>.mat). Until a model's gate surface is baked,
// For() returns null and SnowArt keeps today's flat colour; a slot whose own surface is missing also stays flat.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Snow
{
  public static class TownMaterials
  {
    [Serializable] public class Surface
    {
      public string id;
      public string[] folders;
      public bool flat;
      public float tileM = 2.5f;
      public string tint;
      public float smoothness = 0.3f;
      public float smoothnessScale = 1f;
      public float metallic;
      public float normalScale = 1f;
      public float occlusion = 1f;
      public int maxSize = 1024;
      public int aniso = 2;
      public string note;
    }

    [Serializable] public class Slot
    {
      public string slot;
      public string part;     // renderer name prefix (e.g. SignBoard); matched before v1
      public string v1;       // v1 material colour, the hex in SN_<hex>[_...]
      public string surface;
      public string tint;
      public bool objectSpace; // project the texture in object space (moving parts: doors); default world space
    }

    [Serializable] public class Model
    {
      public string model;
      public string gate;
      public Slot[] slots;
    }

    [Serializable] public class Doc
    {
      public int version;
      public string textureRoot = "Assets/SNOW/Art/Textures";
      public string materialRoot = "Materials/Town";
      public Surface[] surfaces;
      public Slot[] commonSlots;
      public Model[] models;
    }

    public const string DATA = "Data/town_materials";

    static Doc _doc;
    static bool _loaded;
    static readonly Dictionary<string, Surface> _surfaces = new Dictionary<string, Surface>();
    static readonly Dictionary<string, Model> _models = new Dictionary<string, Model>();
    static readonly Dictionary<string, Material> _baked = new Dictionary<string, Material>();   // surface id -> baked (or null)
    static readonly Dictionary<string, Material> _tinted = new Dictionary<string, Material>();  // surface|tint[|os] -> instance

    /// <summary>Forgets the data and every cached material (the baker calls it; also runs at play start, for
    /// Enter Play Mode without domain reload), so newly baked materials are picked up.</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void Reset()
    {
      _loaded = false; _doc = null;
      _surfaces.Clear(); _models.Clear(); _baked.Clear(); _tinted.Clear();
    }

    /// <summary>Parses town_materials.json text (null or bad text gives an empty doc). Public for tests and the editor.</summary>
    public static Doc Parse(string json)
    {
      Doc d = null;
      if (!string.IsNullOrEmpty(json))
      {
        try { d = JsonUtility.FromJson<Doc>(json); }
        catch (Exception e) { Debug.LogWarning("TownMaterials: bad " + DATA + ".json: " + e.Message); }
      }
      if (d == null) d = new Doc();
      if (d.surfaces == null) d.surfaces = new Surface[0];
      if (d.commonSlots == null) d.commonSlots = new Slot[0];
      if (d.models == null) d.models = new Model[0];
      return d;
    }

    public static Doc Data { get { Load(); return _doc; } }

    static void Load()
    {
      if (_loaded) return;
      _loaded = true;
      var ta = Resources.Load<TextAsset>(DATA);
      _doc = Parse(ta != null ? ta.text : null);
      foreach (var s in _doc.surfaces) if (s != null && !string.IsNullOrEmpty(s.id)) _surfaces[s.id] = s;
      foreach (var m in _doc.models) if (m != null && !string.IsNullOrEmpty(m.model)) _models[m.model] = m;
    }

    /// <summary>The baked PBR material for a surface id (shared, untinted), or null when its textures are not in yet.</summary>
    public static Material Baked(string surfaceId)
    {
      Load();
      Material m;
      if (string.IsNullOrEmpty(surfaceId)) return null;
      if (!_baked.TryGetValue(surfaceId, out m))
      {
        m = Resources.Load<Material>(_doc.materialRoot + "/" + surfaceId);
        _baked[surfaceId] = m;
      }
      return m;
    }

    /// <summary>True once a surface can be drawn: flat surfaces always, textured ones once baked.</summary>
    public static bool Ready(string surfaceId)
    {
      Load();
      Surface s;
      if (string.IsNullOrEmpty(surfaceId) || !_surfaces.TryGetValue(surfaceId, out s)) return false;
      return s.flat || Baked(surfaceId) != null;
    }

    /// <summary>A material for surfaceId in tint (hex; empty = the surface tint, then fallbackHex). Null when the surface
    /// is unknown or not baked, so callers keep their own material. Cached per surface and tint (SRP Batcher friendly).</summary>
    public static Material Get(string surfaceId, string tint, string fallbackHex)
    {
      return Get(surfaceId, tint, fallbackHex, false);
    }

    /// <summary>As Get, optionally with object-space projection (_OBJECTSPACE) so the texture moves with the part.
    /// A separate cached material per surface + tint + objectSpace. Flat surfaces ignore objectSpace.</summary>
    public static Material Get(string surfaceId, string tint, string fallbackHex, bool objectSpace)
    {
      Load();
      Surface s;
      if (string.IsNullOrEmpty(surfaceId) || !_surfaces.TryGetValue(surfaceId, out s)) return null;
      string hex = !string.IsNullOrEmpty(tint) ? tint : !string.IsNullOrEmpty(s.tint) ? s.tint : fallbackHex;
      if (string.IsNullOrEmpty(hex)) hex = "#ffffff";
      Color c;
      if (!ColorUtility.TryParseHtmlString(hex, out c)) { Debug.LogWarning("TownMaterials: bad tint '" + hex + "' on " + surfaceId); return null; }
      if (s.flat) return Shapes.Mat(hex, s.smoothness, s.metallic);
      var baseMat = Baked(surfaceId);
      if (baseMat == null) return null;
      string key = surfaceId + "|" + hex.ToLowerInvariant() + (objectSpace ? "|os" : "");
      Material m;
      if (!_tinted.TryGetValue(key, out m))
      {
        m = new Material(baseMat) { name = surfaceId + " " + hex };
        m.SetColor("_BaseColor", c);
        if (objectSpace)
        {
          m.SetFloat("_ObjectSpace", 1f);
          m.EnableKeyword("_OBJECTSPACE");
        }
        _tinted[key] = m;
      }
      return m;
    }

    /// <summary>SnowArt hook: the re-art material for one slot of a spawned model, or null to keep the v1 material.
    /// model = the Resources/Art name (Bld_motel), part = the renderer's name, v1 = its current (SN_...) material.</summary>
    public static Material For(string model, string part, Material v1)
    {
      if (v1 == null || string.IsNullOrEmpty(model)) return null;
      Load();
      Model md;
      if (!_models.TryGetValue(model, out md) || md.slots == null) return null;
      string gate = !string.IsNullOrEmpty(md.gate) ? md.gate : (md.slots.Length > 0 ? md.slots[0].surface : null);
      if (!Ready(gate)) return null;
      string hex = V1Hex(v1.name);
      if (hex == null) return null;
      var slot = Match(md.slots, part, hex) ?? Match(_doc.commonSlots, part, hex);
      return slot != null ? Get(slot.surface, slot.tint, "#" + hex, slot.objectSpace) : null;
    }

    static Slot Match(Slot[] slots, string part, string hex)
    {
      if (slots == null) return null;
      if (!string.IsNullOrEmpty(part))
        foreach (var s in slots)
          if (s != null && !string.IsNullOrEmpty(s.part) && part.StartsWith(s.part, StringComparison.Ordinal)) return s;
      foreach (var s in slots)
        if (s != null && string.IsNullOrEmpty(s.part) && !string.IsNullOrEmpty(s.v1) && string.Equals(s.v1.TrimStart('#'), hex, StringComparison.OrdinalIgnoreCase)) return s;
      return null;
    }

    /// <summary>"SN_ffb3a7_s3 (Instance)" -> "ffb3a7"; null for anything else (SNX_ slots included).</summary>
    public static string V1Hex(string materialName)
    {
      if (string.IsNullOrEmpty(materialName)) return null;
      int i = materialName.IndexOf("SN_", StringComparison.Ordinal);
      if (i < 0 || i + 9 > materialName.Length) return null;
      string h = materialName.Substring(i + 3, 6);
      for (int k = 0; k < 6; k++) if (Uri.IsHexDigit(h[k]) == false) return null;
      return h.ToLowerInvariant();
    }
  }
}
