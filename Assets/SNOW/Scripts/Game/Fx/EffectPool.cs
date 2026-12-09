// PROTOTYPE - NOT FOR PRODUCTION
// M1-26 H2: a small pre-warmed pool for shot effects (tracers, hit puffs, shell casings, bullet holes, dropped
// magazines). Everything is built once at warm-up; Get() only moves, re-enables and re-times a parked object,
// so a shot allocates nothing on the managed heap and never calls Instantiate/Destroy/AddComponent.
//
// Ownership: plain C# object (no MonoBehaviour). The owner (CombatFx) calls Tick(dt) once per frame and
// Clear() on a run reset. Scene reload: the pool's root GameObject lives in the scene, so a reload destroys it;
// the next Get()/Tick() sees the Unity-null root and rebuilds the whole pool (lazy re-warm). Any single item
// whose GameObject was destroyed from outside (a decal parented to a car that got destroyed) is rebuilt on its
// next Get(). Materials are shared (Shapes' caches plus a local unlit cache) and are never created per shot.
//
// Usage:
//   var pool = new EffectPool();
//   pool.Init(playerController, ctx.Rng);                  // pre-warms every kind; optional, Get() warms lazily
//   pool.SetMagTemplate(artMag.gameObject);                // once per view-model build (null = plain box mag)
//   pool.Tracer(muzzle, hitPoint, "#ffe08a", C.tracerSpeed, C.tracerLength);
//   pool.Puff(hit.point + hit.normal * 0.02f, "#d9d2c0", 6, 0.05f);
//   pool.Shell(ejectPos, Quaternion.identity, velocity, spin);
//   pool.Decal(hit.point + hit.normal * 0.006f, hit.normal, hit.rigidbody != null ? hit.rigidbody.transform : dynamicRoot);
//   pool.Mag(magPos, magRot, velocity, spin);
//   var it = pool.Get(EffectKind.Shell, pos, rot, 3f);    // raw access: returns the pooled Item to configure
//   pool.Tick(Time.deltaTime);                             // auto-returns items whose lifetime ran out
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Snow.Game
{
  /// <summary>The kinds of pooled shot effect. The value is the index into the pool's tables.</summary>
  public enum EffectKind { Tracer = 0, Puff = 1, Shell = 2, Decal = 3, Mag = 4 }

  public sealed class EffectPool
  {
    /// <summary>Slots per kind. When a kind is full, the oldest live item is recycled (round robin).</summary>
    public const int TRACERS = 32, PUFFS = 64, SHELLS = 16, DECALS = 60, MAGS = 2;

    /// <summary>Default lifetimes in seconds, matching the old CombatFx/WeaponFeel timings. Decals live until recycled.</summary>
    public const float PUFF_LIFE = 0.35f, SHELL_LIFE = 3f, MAG_LIFE = 6f;

    /// <summary>Unity's built-in "Ignore Raycast" layer (always 2), so shells and mags never block shots.</summary>
    const int IGNORE_RAYCAST = 2;

    const string SHELL_HEX = "#e2b04a", DECAL_HEX = "#1d1a18", MAG_HEX = "#2f3440";

    /// <summary>One pooled effect. Fields are valid while Active; do not keep a reference past its lifetime.</summary>
    public sealed class Item
    {
      public EffectKind Kind { get; internal set; }
      public GameObject Go { get; internal set; }
      public Transform T { get; internal set; }
      /// <summary>Shells and mags only.</summary>
      public Rigidbody Body { get; internal set; }
      /// <summary>Shells and mags only.</summary>
      public Collider Col { get; internal set; }
      /// <summary>Tracers only.</summary>
      public LineRenderer Line { get; internal set; }
      /// <summary>Puffs, shells and decals (the single mesh renderer).</summary>
      public MeshRenderer Renderer { get; internal set; }
      public bool Active => active;
      /// <summary>Seconds left before auto-return. PositiveInfinity = until recycled.</summary>
      public float Life { get => life; set => life = value; }

      internal bool active;
      internal float life;
      internal Vector3 baseScale;
      // puff motion
      internal bool ballistic;
      internal Vector3 vel;
      // tracer motion
      internal Vector3 from, dir;
      internal float len, travelled, speed, tail;
    }

    Transform _root;
    readonly Item[][] _items = new Item[5][];
    readonly int[] _cursor = new int[5];
    readonly Dictionary<string, Material> _unlit = new Dictionary<string, Material>();
    Material _shellMat;
    Collider _ignore;
    Func<float> _rng;
    GameObject _magTemplate;
    bool _magFromTemplate;

    /// <summary>True while the pool's scene objects exist (false before warm-up and after a scene reload).</summary>
    public bool Ready => _root != null;

    /// <summary>Optional setup. ignore = a collider (the player's) that shells and mags must not hit;
    /// rng = a 0..1 random source for puff scatter (defaults to UnityEngine.Random). Pre-warms every kind.</summary>
    public void Init(Collider ignore = null, Func<float> rng = null)
    {
      _ignore = ignore; _rng = rng;
      Ensure();
    }

    /// <summary>Sets the collider shells and mags ignore (call again if the player is rebuilt).</summary>
    public void SetIgnoreCollider(Collider c) { _ignore = c; }

    /// <summary>Uses a copy of the view model's magazine art for dropped mags (MAGS copies, built now, not per reload).
    /// Pass null for the plain box magazine. Call once per view-model build, never per reload.</summary>
    public void SetMagTemplate(GameObject template)
    {
      _magTemplate = template;
      if (_root == null) { Ensure(); return; }
      var arr = _items[(int)EffectKind.Mag];
      for (int i = 0; i < arr.Length; i++) { if (arr[i] != null && arr[i].Go != null) UnityEngine.Object.Destroy(arr[i].Go); arr[i] = Create(EffectKind.Mag); }
      _cursor[(int)EffectKind.Mag] = 0;
    }

    // ---- core API ---------------------------------------------------------------------------------

    /// <summary>Takes an item of this kind, placed at pos/rot, active, with the kind's default lifetime.</summary>
    public Item Get(EffectKind kind, Vector3 pos, Quaternion rot) { return Get(kind, pos, rot, DefaultLife(kind)); }

    /// <summary>Takes an item of this kind, placed at pos/rot, active, returned automatically after life seconds
    /// (PositiveInfinity = only when recycled). Rigidbodies come back with zero velocity; scale is reset.
    /// Example: <c>var it = pool.Get(EffectKind.Shell, p, Quaternion.identity, 3f); it.Body.linearVelocity = v;</c></summary>
    public Item Get(EffectKind kind, Vector3 pos, Quaternion rot, float life)
    {
      Ensure();
      int k = (int)kind;
      var arr = _items[k];
      int n = arr.Length, c = _cursor[k], pick = c;
      for (int i = 0; i < n; i++)
      {
        int j = (c + i) % n;
        var cand = arr[j];
        if (cand == null || cand.Go == null || !cand.active) { pick = j; break; }
      }
      _cursor[k] = (pick + 1) % n;

      var it = arr[pick];
      if (it == null || it.Go == null) arr[pick] = it = Create(kind);
      else if (it.active) Park(it);

      it.T.SetPositionAndRotation(pos, rot);
      it.T.localScale = it.baseScale;
      it.life = life; it.ballistic = false; it.active = true;
      it.Go.SetActive(true);
      if (it.Body != null) { it.Body.linearVelocity = Vector3.zero; it.Body.angularVelocity = Vector3.zero; }
      // the ignore pair is dropped when a collider is deactivated, so re-apply it on every use
      if (_ignore != null && it.Col != null) Physics.IgnoreCollision(it.Col, _ignore, true);
      return it;
    }

    /// <summary>Returns an item early (it is also returned automatically when its life runs out).</summary>
    public void Return(Item it) { if (it != null && it.active) Park(it); }

    /// <summary>Per frame: moves puffs and tracers, and auto-returns items whose lifetime ran out.</summary>
    public void Tick(float dt)
    {
      if (_root == null) return;
      float shrink = Mathf.Pow(0.94f, dt * 60f);
      for (int k = 0; k < _items.Length; k++)
      {
        var arr = _items[k];
        for (int i = 0; i < arr.Length; i++)
        {
          var e = arr[i];
          if (e == null || !e.active) continue;
          if (e.Go == null) { e.active = false; continue; }
          if (e.ballistic)
          {
            e.T.position += e.vel * dt; e.vel.y -= 9f * dt;
            e.T.localScale *= shrink;
          }
          if (e.Line != null && e.speed > 0f)
          {
            e.travelled += e.speed * dt;
            float headD = Mathf.Min(e.travelled, e.len), tailD = Mathf.Min(Mathf.Max(0f, e.travelled - e.tail), e.len);
            if (tailD >= e.len) e.life = 0f;
            else { e.Line.SetPosition(0, e.from + e.dir * tailD); e.Line.SetPosition(1, e.from + e.dir * headD); }
          }
          e.life -= dt;
          if (e.life <= 0f) Park(e);
        }
      }
    }

    /// <summary>Returns every live item (run reset). The pooled objects stay built.</summary>
    public void Clear()
    {
      if (_root == null) return;
      for (int k = 0; k < _items.Length; k++)
      {
        var arr = _items[k];
        for (int i = 0; i < arr.Length; i++) if (arr[i] != null && arr[i].active) Park(arr[i]);
      }
    }

    /// <summary>Destroys the pool's scene objects. The next Get() rebuilds them.</summary>
    public void Dispose()
    {
      if (_root != null) UnityEngine.Object.Destroy(_root.gameObject);
      _root = null;
    }

    // ---- shot helpers (the old CombatFx / WeaponFeel effects, pooled) -------------------------------

    /// <summary>A streak flying from a to b at speed (m/s), length m long. Same look and timing as the old CombatFx.Tracer.</summary>
    public Item Tracer(Vector3 a, Vector3 b, string hex, float speed, float length)
    {
      float dist = Vector3.Distance(a, b);
      var it = Get(EffectKind.Tracer, a, Quaternion.identity, (dist + length) / Mathf.Max(speed, 0.0001f) + 0.05f);
      it.Line.sharedMaterial = Unlit(hex);
      it.Line.SetPosition(0, a); it.Line.SetPosition(1, a);
      it.from = a; it.len = dist; it.dir = (b - a) / Mathf.Max(dist, 0.0001f);
      it.travelled = 0f; it.speed = speed; it.tail = length;
      return it;
    }

    /// <summary>n small unlit spheres of radius size that scatter, fall and shrink for 0.35 s. Same look as the old CombatFx.Puff.</summary>
    public void Puff(Vector3 at, string hex, int n, float size)
    {
      var mat = Unlit(hex);
      for (int i = 0; i < n; i++)
      {
        var it = Get(EffectKind.Puff, at, Quaternion.identity, PUFF_LIFE);
        it.T.localScale = Vector3.one * (size * 2f);
        it.Renderer.sharedMaterial = mat;
        it.vel = new Vector3((R() - 0.5f) * 4f, R() * 3f, (R() - 0.5f) * 4f);
        it.ballistic = true;
      }
    }

    /// <summary>A brass casing with physics, given its launch velocity and spin (both as velocity changes). Lives 3 s.</summary>
    public Item Shell(Vector3 pos, Quaternion rot, Vector3 velocity, Vector3 spin)
    {
      var it = Get(EffectKind.Shell, pos, rot, SHELL_LIFE);
      it.Body.linearVelocity = velocity; it.Body.angularVelocity = spin;
      return it;
    }

    /// <summary>A bullet hole facing along normal. parent: a moving body to follow, or a static root (never a scaled
    /// static box, which would stretch it). Lives until 60 newer holes recycle it.</summary>
    public Item Decal(Vector3 point, Vector3 normal, Transform parent)
    {
      var it = Get(EffectKind.Decal, point, Quaternion.FromToRotation(Vector3.up, normal), float.PositiveInfinity);
      if (parent != null) it.T.SetParent(parent, true);
      return it;
    }

    /// <summary>A dropped magazine with physics (the SetMagTemplate art, or a plain box). Lives 6 s.</summary>
    public Item Mag(Vector3 pos, Quaternion rot, Vector3 velocity, Vector3 spin)
    {
      var it = Get(EffectKind.Mag, pos, rot, MAG_LIFE);
      it.Body.linearVelocity = velocity; it.Body.angularVelocity = spin;
      return it;
    }

    /// <summary>True when dropped mags use the view-model art (the caller then hides its own art mag).</summary>
    public bool MagUsesArt => _magFromTemplate;

    // ---- internals --------------------------------------------------------------------------------

    static float DefaultLife(EffectKind kind)
    {
      switch (kind)
      {
        case EffectKind.Puff: return PUFF_LIFE;
        case EffectKind.Shell: return SHELL_LIFE;
        case EffectKind.Mag: return MAG_LIFE;
        case EffectKind.Decal: return float.PositiveInfinity;
        default: return 0.5f;
      }
    }

    float R() { return _rng != null ? _rng() : UnityEngine.Random.value; }

    /// <summary>Shapes.Unlit builds a key string per call; this cache is looked up by the caller's string (no allocation).</summary>
    Material Unlit(string hex)
    {
      Material m;
      if (_unlit.TryGetValue(hex, out m) && m != null) return m;
      m = Shapes.Unlit(hex);
      _unlit[hex] = m;
      return m;
    }

    void Ensure()
    {
      if (_root != null) return;
      _root = new GameObject("EffectPool").transform;
      if (_shellMat == null) _shellMat = Shapes.Mat(SHELL_HEX, 0.8f, 0.9f);
      Unlit("#ffe08a"); Unlit("#d9d2c0"); Unlit("#ff5d5d");
      Warm(EffectKind.Tracer, TRACERS);
      Warm(EffectKind.Puff, PUFFS);
      Warm(EffectKind.Shell, SHELLS);
      Warm(EffectKind.Decal, DECALS);
      Warm(EffectKind.Mag, MAGS);
    }

    void Warm(EffectKind kind, int n)
    {
      int k = (int)kind;
      _items[k] = new Item[n];
      _cursor[k] = 0;
      for (int i = 0; i < n; i++) _items[k][i] = Create(kind);
    }

    void Park(Item it)
    {
      it.active = false; it.ballistic = false; it.speed = 0f;
      if (it.Go == null) return;
      it.Go.SetActive(false);
      if (it.T.parent != _root) it.T.SetParent(_root, false);
    }

    Item Create(EffectKind kind)
    {
      var it = new Item { Kind = kind };
      GameObject go;
      switch (kind)
      {
        case EffectKind.Tracer:
        {
          go = new GameObject("tracer");
          var lr = go.AddComponent<LineRenderer>();
          lr.positionCount = 2; lr.useWorldSpace = true;
          lr.startWidth = 0.008f; lr.endWidth = 0.022f; lr.sharedMaterial = Unlit("#ffe08a");
          lr.shadowCastingMode = ShadowCastingMode.Off; lr.receiveShadows = false;
          it.Line = lr;
          break;
        }
        case EffectKind.Puff:
        {
          go = Shapes.Sphere(null, 0.05f, "#d9d2c0", Vector3.zero);
          go.name = "puff";
          var mr = go.GetComponent<MeshRenderer>();
          mr.sharedMaterial = Unlit("#d9d2c0"); mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
          it.Renderer = mr;
          break;
        }
        case EffectKind.Shell:
        {
          go = Shapes.Cyl(null, 0.012f, 0.035f, SHELL_HEX, Vector3.zero);
          go.name = "shell";
          var mr = go.GetComponent<MeshRenderer>();
          mr.sharedMaterial = _shellMat; mr.shadowCastingMode = ShadowCastingMode.Off;
          go.layer = IGNORE_RAYCAST;
          var col = go.AddComponent<CapsuleCollider>(); col.radius = 0.5f; col.height = 1f;
          var rb = go.AddComponent<Rigidbody>(); rb.mass = 0.01f; rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
          it.Renderer = mr; it.Col = col; it.Body = rb;
          break;
        }
        case EffectKind.Decal:
        {
          go = Shapes.Cyl(null, 0.045f, 0.01f, DECAL_HEX, Vector3.zero);
          go.name = "bullet hole";
          var mr = go.GetComponent<MeshRenderer>();
          mr.shadowCastingMode = ShadowCastingMode.Off;
          it.Renderer = mr;
          break;
        }
        default: // Mag
        {
          BoxCollider box;
          if (_magTemplate != null)
          {
            go = UnityEngine.Object.Instantiate(_magTemplate);
            go.name = "mag";
            go.transform.localScale = _magTemplate.transform.lossyScale;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.On;
            box = go.AddComponent<BoxCollider>();
            FitBox(box, go.transform);
            _magFromTemplate = true;
          }
          else
          {
            go = Shapes.RBox(null, 0.04f, 0.1f, 0.05f, 0.01f, MAG_HEX, Vector3.zero);
            go.name = "mag";
            box = go.AddComponent<BoxCollider>(); box.center = new Vector3(0, 0.05f, 0); box.size = new Vector3(0.04f, 0.1f, 0.05f);
            _magFromTemplate = false;
          }
          foreach (Transform t2 in go.GetComponentsInChildren<Transform>(true)) t2.gameObject.layer = IGNORE_RAYCAST;
          var rb = go.AddComponent<Rigidbody>(); rb.mass = 0.2f;
          it.Col = box; it.Body = rb;
          break;
        }
      }
      it.Go = go; it.T = go.transform;
      it.baseScale = it.T.localScale;
      it.T.SetParent(_root, false);
      go.SetActive(false);
      return it;
    }

    /// <summary>Sizes a box collider to the meshes under root, in root's local space (warm-up only).</summary>
    static void FitBox(BoxCollider box, Transform root)
    {
      bool any = false; Bounds b = new Bounds();
      foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
      {
        if (mf.sharedMesh == null) continue;
        Bounds mb = mf.sharedMesh.bounds;
        for (int i = 0; i < 8; i++)
        {
          Vector3 corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
          Vector3 p = root.InverseTransformPoint(mf.transform.TransformPoint(corner));
          if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
        }
      }
      if (!any) return;
      box.center = b.center; box.size = Vector3.Max(b.size, Vector3.one * 0.01f);
    }
  }
}
