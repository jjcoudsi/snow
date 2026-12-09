// PROTOTYPE - NOT FOR PRODUCTION
// W2-09: gun feel and the first-person view models (from SnowGame.Feel.cs and the view-model parts of
// SnowGame.Play.cs): spread with bloom, spring-driven kick on the weapon and the camera (visual only),
// trauma shake, sprint pose, FOV punch, sway, aim down sights, the reload animation with a dropped
// magazine, muzzle flashes, shell casings, bullet holes, hit markers, and cops that flinch and tumble.
using System.Collections.Generic;
using UnityEngine;

namespace Snow.Game
{
  /// <summary>A critically-damped-ish spring on a Vector3, for recoil and sway.</summary>
  public struct Spring3
  {
    public Vector3 value, velocity;
    /// <summary>Moves value towards target. Higher stiffness snaps back faster; damping stops wobble.</summary>
    public void Step(Vector3 target, float stiffness, float damping, float dt)
    {
      Vector3 force = (target - value) * stiffness - velocity * damping;
      velocity += force * dt;
      value += velocity * dt;
    }
    /// <summary>Step split into substeps of at most 1/240 s, so stiff springs behave the same at any frame rate.</summary>
    public void StepSub(Vector3 target, float stiffness, float damping, float dt)
    {
      int n = Mathf.Max(1, Mathf.CeilToInt(dt * 240f));
      float h = dt / n;
      for (int i = 0; i < n; i++) Step(target, stiffness, damping, h);
    }
  }

  public sealed class WeaponFeel
  {
    GameContext _x;

    Spring3 _gunPos, _gunRot, _camKick, _fovKick;
    float _trauma, _swayX, _swayY, _strafeTilt;
    bool _magDropped;
    readonly Queue<GameObject> _decals = new Queue<GameObject>();

    /// <summary>Aim-down-sights blend 0..1.</summary>
    public float Aim;
    /// <summary>Spread bloom (radians) and seconds since the last shot.</summary>
    public float Bloom, SinceShot = 99f;
    /// <summary>Hit marker: seconds since the last hit, and 0 body / 1 head / 2 kill.</summary>
    public float HitT = 99f; public int HitKind;
    public float FovKick => _fovKick.value.x;

    // view models
    Vector3 _fistRest = new Vector3(0.16f, 0, 0);  // right fist at rest, fists-group local
    Transform _viewRoot, _pistol, _fists, _fistR, _handPack, _phoneModel, _brickModel, _cashModel, _muzzle, _flash;
    Light _muzzleLight;
    Transform[] _slotModels;
    int _shownModel = -2;
    float _flashT;

    // Blender pistol parts (null when the art isn't imported and the primitive pistol is used)
    Transform _artSlide, _artMag, _artEject; Vector3 _slideRest; float _slideBack;
    Vector3 _sightsPos = new Vector3(0f, -0.105f, 0.32f);
    const float ART_PISTOL_SCALE = 1.25f;

    // spring tuning (stiffness, damping): view model position and rotation, camera kick, FOV punch
    const float GUN_POS_K = 420f, GUN_POS_C = 34f, GUN_ROT_K = 380f, GUN_ROT_C = 30f, CAM_K = 260f, CAM_C = 28f, FOV_K = 300f, FOV_C = 30f;
    // a velocity impulse of v on a k300/c30 spring peaks at about v * 0.0233, so this many units of velocity per degree of punch
    const float FOV_IMPULSE_PER_DEG = 42.9f;

    public void Init(GameContext ctx) { _x = ctx; BuildViewModels(); }

    /// <summary>Clears bloom, hit marker, aim, shake and springs (new run, new day, black out).</summary>
    public void Reset()
    {
      Bloom = 0; SinceShot = 99f; HitT = 99f; _trauma = 0; Aim = 0;
      _gunPos = new Spring3(); _gunRot = new Spring3(); _camKick = new Spring3(); _fovKick = new Spring3();
    }

    public static float Smooth(float x) { return x * x * (3 - 2 * x); }

    // ---- building -------------------------------------------------------------------------------

    void BuildViewModels()
    {
      _viewRoot = new GameObject("View Model").transform;
      _viewRoot.SetParent(_x.Cam.transform, false);
      _pistol = Group("pistol");
      if (!BuildArtPistol())
      {
        Shapes.RBox(_pistol, 0.07f, 0.07f, 0.3f, 0.02f, "#2f3440", new Vector3(0, 0.0f, 0.1f), 0.6f, 0.4f);
        Shapes.RBox(_pistol, 0.06f, 0.16f, 0.08f, 0.02f, "#ff8a3d", new Vector3(0, -0.15f, 0.01f)).transform.localRotation = Quaternion.Euler(-14, 0, 0);
        Shapes.Cyl(_pistol, 0.018f, 0.06f, "#111111", new Vector3(0, 0.035f, 0.27f)).transform.localRotation = Quaternion.Euler(90, 0, 0);
        Shapes.RBox(_pistol, 0.02f, 0.025f, 0.03f, 0.005f, "#ffe36e", new Vector3(0, 0.07f, 0.2f));
        for (int k = 0; k < 5; k++) Shapes.RBox(_pistol, 0.072f, 0.012f, 0.01f, 0.004f, "#20242c", new Vector3(0, 0.06f, -0.0f - k * 0.016f));
        Shapes.Sphere(_pistol, 0.06f, "#f2c49b", new Vector3(0, -0.18f, -0.03f));
        var sleeve = Shapes.Capsule(_pistol, 0.06f, 0.25f, "#3d6fd6", new Vector3(0, -0.25f, -0.2f)); sleeve.transform.localRotation = Quaternion.Euler(-70, 0, 0);
        _muzzle = Shapes.Sphere(_pistol, 0.06f, "#ffe08a", new Vector3(0, 0.035f, 0.33f)).transform;
        _muzzle.GetComponent<MeshRenderer>().sharedMaterial = Shapes.Unlit("#ffe08a");
      }
      var ml = new GameObject("muzzle light"); ml.transform.SetParent(_pistol, false); ml.transform.localPosition = new Vector3(0, 0.05f, 0.4f);
      _muzzleLight = ml.AddComponent<Light>(); _muzzleLight.type = LightType.Point; _muzzleLight.range = 6; _muzzleLight.color = Shapes.Hex("#ffcc66"); _muzzleLight.intensity = 8; _muzzleLight.enabled = false;
      _fists = Group("fists");
      if (!BuildArtFists())
      {
        Shapes.Sphere(_fists, 0.075f, "#f2c49b", new Vector3(-0.18f, -0.02f, 0));
        _fistR = Shapes.Sphere(_fists, 0.075f, "#f2c49b", new Vector3(0.16f, 0, 0)).transform;
      }
      _handPack = Group("six-pack"); _handProduct = HeldProduct(); Town.SixPack(_handPack, 3, _handProduct);
      _phoneModel = Group("phone"); Shapes.RBox(_phoneModel, 0.16f, 0.3f, 0.02f, 0.02f, "#111111", new Vector3(0, -0.15f, 0));
      _brickModel = Group("brick"); Shapes.RBox(_brickModel, 0.22f, 0.1f, 0.14f, 0.03f, "#f4f4f4", Vector3.zero);
      _cashModel = Group("cash"); Shapes.RBox(_cashModel, 0.18f, 0.06f, 0.09f, 0.02f, "#6fcf6f", Vector3.zero);
      _slotModels = new[] { _pistol, _fists, _brickModel, _handPack, _cashModel };
      BuildFlash();
      _muzzle.gameObject.SetActive(false);  // only a marker; the flash is the visible part
      foreach (Transform t2 in _viewRoot)
        foreach (var r in t2.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    string _outfit = Looks.StarterJacket, _handProduct;

    /// <summary>Re-colours the FP_Fists / FP_Pistol sleeves and cuffs for an outfit id (Looks.OutfitIds). Cheap to call
    /// every frame: it only recolours when the id changes. The primitive fallback models are left as they are.</summary>
    public void SetOutfit(string outfitId)
    {
      if (string.IsNullOrEmpty(outfitId) || outfitId == _outfit || _viewRoot == null) return;
      _outfit = outfitId;
      var cols = Looks.OutfitColors(outfitId);
      SnowArt.Recolor(_fists, cols);
      SnowArt.Recolor(_pistol, cols);
    }

    /// <summary>Product of the first pack in the bag (null when empty or before a run): the held six-pack's band.</summary>
    string HeldProduct()
    {
      var bag = _x.Sim?.Bag;
      return bag != null && bag.State.Packs.Count > 0 ? bag.State.Packs[0].ProductId : null;
    }

    /// <summary>Rebuilds the held six-pack when the bag's first product changes (M1-20 product bands).</summary>
    void SyncHandPack()
    {
      string id = HeldProduct();
      if (id == _handProduct) return;
      _handProduct = id;
      foreach (Transform ch in _handPack) Object.Destroy(ch.gameObject);
      Town.SixPack(_handPack, 3, id);
      foreach (var r in _handPack.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    Transform Group(string name)
    {
      var g = new GameObject(name).transform; g.SetParent(_viewRoot, false); g.localScale = Vector3.one * 0.72f; g.gameObject.SetActive(false); return g;
    }

    /// <summary>Builds the fists from Resources/Art/FP_Fists (glove SN_ colour, SNX_sleeve / SNX_cuff from
    /// SnowArt.DefaultSlot: the starter jacket). Spawned at the group origin, as authored (Tools/Blender/fp_fists.py).
    /// False if the model or its HandR is missing.</summary>
    bool BuildArtFists()
    {
      var art = SnowArt.Spawn("FP_Fists", _fists, Vector3.zero, 0, 1, false);
      if (art == null) return false;
      var hand = SnowArt.Find(art, "HandR");
      if (hand == null) { Object.Destroy(art.gameObject); return false; }
      _fistR = hand;
      _fistRest = _fists.InverseTransformPoint(hand.position);
      return true;
    }

    /// <summary>Builds the view model from Resources/Art/FP_Pistol. False if it isn't there.</summary>
    bool BuildArtPistol()
    {
      var art = SnowArt.Spawn("FP_Pistol", _pistol, new Vector3(0, -0.02f, 0.06f), 0, ART_PISTOL_SCALE, false);
      if (art == null) return false;
      _artSlide = SnowArt.Find(art, "Slide"); _artMag = SnowArt.Find(art, "Mag"); _artEject = SnowArt.Find(art, "Eject");
      if (_artSlide != null) _slideRest = _artSlide.localPosition;
      var mz = SnowArt.Find(art, "Muzzle");
      _muzzle = new GameObject("muzzle").transform; _muzzle.SetParent(_pistol, false);
      _muzzle.position = mz != null ? mz.position : _pistol.TransformPoint(new Vector3(0, 0.035f, 0.33f));
      var sight = SnowArt.Find(art, "Sight");
      if (sight != null)
      {
        Vector3 s = _pistol.InverseTransformPoint(sight.position) * _pistol.localScale.x;
        _sightsPos = new Vector3(-s.x, -s.y, 0.3f);
      }
      return true;
    }

    void BuildFlash()
    {
      _flash = new GameObject("muzzle flash").transform;
      _flash.SetParent(_pistol, false);
      _flash.localPosition = _muzzle != null ? _muzzle.localPosition + new Vector3(0, 0, 0.02f) : new Vector3(0, 0.035f, 0.36f);
      for (int k = 0; k < 4; k++)
      {
        var petal = Shapes.Cone(_flash, 0.05f, 0.22f, "#ffd36e", Vector3.zero, 8);
        petal.GetComponent<MeshRenderer>().sharedMaterial = Shapes.Unlit(k % 2 == 0 ? "#fff1b8" : "#ffb340");
        petal.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        petal.transform.localRotation = Quaternion.Euler(90, 0, 0) * Quaternion.Euler(k * 22f - 33f, 0, 0);
      }
      var core = Shapes.Sphere(_flash, 0.05f, "#ffffff", Vector3.zero);
      core.GetComponent<MeshRenderer>().sharedMaterial = Shapes.Unlit("#fffbe6");
      _flash.gameObject.SetActive(false);
    }

    /// <summary>Where tracers leave from.</summary>
    public Vector3 MuzzlePos => _flash != null ? _flash.position : _x.Cam.transform.position;

    // ---- shot feel ------------------------------------------------------------------------------

    /// <summary>The pistol's spread cone radius in radians if it fired right now. The crosshair draws this exact value.</summary>
    public float CurrentSpread()
    {
      var C = _x.C; var m = _x.Motor;
      float speed = m.Speed;
      bool perfect = SinceShot >= C.firstShotIdle && m.OnGround && (speed < 0.5f || Aim > 0.9f);
      float s = perfect ? 0f : C.pistolSpread + Bloom;
      s += speed * C.moveSpread + (m.OnGround ? 0f : C.airSpread);
      return s * Mathf.Lerp(1f, C.adsSpreadMul, Aim);
    }

    /// <summary>Per frame: bloom recovery and the flash/hit timers.</summary>
    public void TickTimers(float dt)
    {
      HitT += dt; _flashT -= dt;
      SinceShot += dt;
      if (SinceShot > _x.C.bloomDelay) Bloom = Mathf.Max(0, Bloom - _x.C.bloomRecover * dt);
    }

    /// <summary>A shot fired: bloom, then every spring kicks and a little shake. All visual.</summary>
    public void OnFire()
    {
      var C = _x.C;
      Bloom = Mathf.Min(C.bloomMax, Bloom + C.bloomPerShot); SinceShot = 0; _flashT = 0.04f;
      float ads = Mathf.Lerp(1f, 0.55f, Aim);
      _gunPos.velocity += new Vector3((_x.Rng() - 0.5f) * 0.06f, 0.12f, -1.0f) * ads;
      _gunRot.velocity += new Vector3(-220f, (_x.Rng() - 0.5f) * 40f, (_x.Rng() - 0.5f) * 60f) * ads;
      float k = Shake01;  // M1-18 review N4: camera kick follows the shake setting (0% = none); fireTrauma is pre-scaled
      _camKick.velocity += new Vector3(-18f * ads, (_x.Rng() - 0.5f) * 10f * ads, (_x.Rng() - 0.5f) * 14f * ads) * k;
      _fovKick.velocity.x -= Mathf.Lerp(C.fovPunchHip, C.fovPunchAds, Aim) * FOV_IMPULSE_PER_DEG;
      _trauma = Mathf.Min(1, _trauma + C.fireTrauma);
      ShowFlash();
      EjectShell();
    }

    /// <summary>The player's camera shake setting, 0..1 (settings screen; 1 without settings).</summary>
    static float Shake01 => SettingsController.Current != null && SettingsController.Current.Data != null ? Mathf.Clamp01(SettingsController.Current.Data.CameraShake) : 1f;

    /// <summary>A punch swing: camera kick and a touch of shake.</summary>
    public void OnPunch()
    {
      float k = Shake01;
      _camKick.velocity += new Vector3(-6f, 4f, 8f) * k; _trauma = Mathf.Min(1, _trauma + 0.1f * k);
    }

    public void OnHitWorld(RaycastHit hit)
    {
      _x.Fx.Puff(hit.point + hit.normal * 0.02f, "#d9d2c0", 6, 0.05f);
      _x.Sfx.PlayAt(hit.rigidbody != null || hit.collider.name.Contains("car") ? "impactMetal" : "impactConcrete", hit.point);
      _x.Fx.Puff(hit.point + hit.normal * 0.02f, "#ffe08a", 2, 0.03f);
      var hole = Shapes.Cyl(null, 0.045f, 0.01f, "#1d1a18", hit.point + hit.normal * 0.006f);
      hole.transform.up = hit.normal;
      hole.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
      // only follow things that move; parenting to a scaled static box would stretch the decal
      hole.transform.SetParent(hit.rigidbody != null ? hit.rigidbody.transform : _x.Dynamic, true);
      _decals.Enqueue(hole);
      while (_decals.Count > 60) { var old = _decals.Dequeue(); if (old != null) Object.Destroy(old); }
    }

    /// <summary>Hit marker, sounds and the cop's flinch. No camera shake: hitting someone shouldn't throw your aim.</summary>
    public void OnHitCop(CopAgent c, bool head, bool killed, Vector3 dir, Vector3 at, bool punch)
    {
      var C = _x.C;
      if (punch) _x.Sfx.PlayAt(killed ? "punchKO" : "punchHit", at);
      else
      {
        _x.Sfx.Play(head ? "headshot" : "hitmark");
        if (killed) _x.Sfx.Play("kill");
      }
      HitT = 0; HitKind = killed ? 2 : head ? 1 : 0;
      c.Flinch = Mathf.Min(1.5f, c.Flinch + (head ? 1.2f : 0.7f));
      // twist the way the shot pushes: the sign of the torque about the vertical axis
      float torque = Vector3.Cross(at - (c.Pos + Vector3.up * 1.15f), dir).y;
      c.FlinchYaw = (torque >= 0 ? 1f : -1f) * C.copFlinchYaw;
      c.FireT = Mathf.Max(c.FireT, C.copHitStagger);
      if (killed && !c.Tumbling) Tumble(c, dir, head);
    }

    /// <summary>Knocks a downed cop over with real physics: a cartoon tumble rather than a fall animation.</summary>
    void Tumble(CopAgent c, Vector3 dir, bool head)
    {
      var C = _x.C;
      var go = c.Model.gameObject;
      go.layer = GameContext.IgnoreRaycast;
      foreach (Transform t2 in go.GetComponentsInChildren<Transform>()) t2.gameObject.layer = GameContext.IgnoreRaycast;
      var col = go.AddComponent<CapsuleCollider>();
      col.center = new Vector3(0, 1.05f, 0); col.height = 2.2f; col.radius = 0.4f;
      Physics.IgnoreCollision(col, _x.Motor.Controller);
      var rb = go.AddComponent<Rigidbody>();
      rb.mass = 70; rb.interpolation = RigidbodyInterpolation.Interpolate;
      Vector3 push = new Vector3(dir.x, 0, dir.z).normalized * (head ? C.tumbleHead : C.tumbleBody) + Vector3.up * 2.5f;
      rb.AddForce(push, ForceMode.VelocityChange);
      rb.AddTorque(Vector3.Cross(Vector3.up, push).normalized * 6f + Random3() * 2f, ForceMode.VelocityChange);
      c.Tumbling = true;
    }

    Vector3 Random3() { return new Vector3(_x.Rng() - 0.5f, _x.Rng() - 0.5f, _x.Rng() - 0.5f); }

    void ShowFlash()
    {
      if (_flash == null) return;
      _flash.localRotation = Quaternion.Euler(0, 0, _x.Rng() * 360f);
      _flash.localScale = Vector3.one * (0.8f + _x.Rng() * 0.6f) * (_artSlide != null ? 0.6f : 1f);
      _slideBack = 1f;
    }

    void EjectShell()
    {
      var cam = _x.Cam; var vel = _x.Motor.Vel;
      var shell = Shapes.Cyl(null, 0.012f, 0.035f, "#e2b04a", _artEject != null ? _artEject.position : _pistol.TransformPoint(new Vector3(0.04f, 0.06f, 0.08f)));
      shell.GetComponent<MeshRenderer>().sharedMaterial = Shapes.Mat("#e2b04a", 0.8f, 0.9f);
      shell.layer = GameContext.IgnoreRaycast;
      var col = shell.AddComponent<CapsuleCollider>(); col.radius = 0.5f; col.height = 1f;
      Physics.IgnoreCollision(col, _x.Motor.Controller);
      var rb = shell.AddComponent<Rigidbody>(); rb.mass = 0.01f; rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
      Vector3 v = cam.transform.right * (1.6f + _x.Rng()) + cam.transform.up * (1.4f + _x.Rng()) - cam.transform.forward * 0.3f + new Vector3(vel.x, 0, vel.z);
      rb.AddForce(v, ForceMode.VelocityChange);
      rb.AddTorque(Random3() * 40f, ForceMode.VelocityChange);
      _x.Fx.Timed(shell, 3f);
    }

    void DropMag()
    {
      var cam = _x.Cam; var vel = _x.Motor.Vel;
      if (_artMag != null)
      {
        var copy = Object.Instantiate(_artMag.gameObject); copy.transform.position = _artMag.position; copy.transform.rotation = _artMag.rotation;
        copy.transform.localScale = _artMag.lossyScale;
        foreach (var r in copy.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        foreach (Transform t2 in copy.GetComponentsInChildren<Transform>()) t2.gameObject.layer = GameContext.IgnoreRaycast;
        _artMag.gameObject.SetActive(false);
        var box = copy.AddComponent<BoxCollider>();
        FitBox(box, copy.transform);
        Physics.IgnoreCollision(box, _x.Motor.Controller);
        var rb2 = copy.AddComponent<Rigidbody>(); rb2.mass = 0.2f;
        rb2.AddForce(-cam.transform.up * 1.2f + new Vector3(vel.x, 0, vel.z), ForceMode.VelocityChange);
        rb2.AddTorque(Random3() * 8f, ForceMode.VelocityChange);
        _x.Fx.Timed(copy, 6f);
        return;
      }
      var mag = Shapes.RBox(null, 0.04f, 0.1f, 0.05f, 0.01f, "#2f3440", _pistol.TransformPoint(new Vector3(0, -0.2f, 0.01f)));
      foreach (Transform t2 in mag.GetComponentsInChildren<Transform>()) t2.gameObject.layer = GameContext.IgnoreRaycast;
      var col = mag.AddComponent<BoxCollider>(); col.center = new Vector3(0, 0.05f, 0); col.size = new Vector3(0.04f, 0.1f, 0.05f);
      Physics.IgnoreCollision(col, _x.Motor.Controller);
      var rb = mag.AddComponent<Rigidbody>(); rb.mass = 0.2f;
      rb.AddForce(-cam.transform.up * 1.2f + new Vector3(vel.x, 0, vel.z), ForceMode.VelocityChange);
      rb.AddTorque(Random3() * 8f, ForceMode.VelocityChange);
      _x.Fx.Timed(mag, 6f);
    }

    /// <summary>Sizes a box collider to the meshes under root, in root's local space.</summary>
    static void FitBox(BoxCollider box, Transform root)
    {
      bool any = false; Bounds b = new Bounds();
      foreach (var mf in root.GetComponentsInChildren<MeshFilter>())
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

    // ---- per frame ------------------------------------------------------------------------------

    /// <summary>Springs, sway, aim and shake. Returns the camera offset rotation in degrees.</summary>
    public Vector3 UpdateFeel(float dt)
    {
      var C = _x.C; var cb = _x.Combat; var look = _x.Look; var vel = _x.Motor.Vel;
      bool aiming = SnowInput.AimHeld() && cb.Slot == 0 && cb.ReloadT <= 0 && _x.Hud.PhoneRaise < 0.05f;
      Aim = Mathf.MoveTowards(Aim, aiming ? 1 : 0, dt * (aiming ? C.adsInSpeed : C.adsOutSpeed));
      _gunPos.StepSub(Vector3.zero, GUN_POS_K, GUN_POS_C, dt);
      _gunRot.StepSub(Vector3.zero, GUN_ROT_K, GUN_ROT_C, dt);
      _camKick.StepSub(Vector3.zero, CAM_K, CAM_C, dt);
      _fovKick.StepSub(Vector3.zero, FOV_K, FOV_C, dt);
      // the gun trails the mouse a little, less when aiming; driven by mouse speed so it reads the same at any frame rate
      float swayAmt = Mathf.Lerp(1f, 0.25f, Aim), inv = 1f / Mathf.Max(dt, 0.0001f);
      float swayK = 1f - Mathf.Exp(-10f * dt);
      _swayX = Mathf.Lerp(_swayX, Mathf.Clamp(-look.LastMouse.x * inv * 0.004f, -6, 6) * swayAmt, swayK);
      _swayY = Mathf.Lerp(_swayY, Mathf.Clamp(-look.LastMouse.y * inv * 0.004f, -6, 6) * swayAmt, swayK);
      float strafe = Vector3.Dot(new Vector3(vel.x, 0, vel.z), new Vector3(Mathf.Cos(look.Yaw), 0, -Mathf.Sin(look.Yaw)));
      _strafeTilt = Mathf.Lerp(_strafeTilt, -strafe * 0.6f, 1f - Mathf.Exp(-8f * dt));
      _trauma = Mathf.Max(0, _trauma - dt * 1.6f);
      float shake = _trauma * _trauma, tt = Time.time * 28f;
      Vector3 shakeRot = new Vector3(Mathf.PerlinNoise(tt, 0.1f) - 0.5f, Mathf.PerlinNoise(0.2f, tt) - 0.5f, Mathf.PerlinNoise(tt, tt * 0.7f) - 0.5f) * 6f * shake;
      return _camKick.value + shakeRot + new Vector3(0, 0, _strafeTilt * 0.35f);
    }

    public void HideViewModel() { _viewRoot.gameObject.SetActive(false); }

    /// <summary>Shows the held item (hidden while the phone is up) and poses it.</summary>
    public void PoseViewModel(float dt)
    {
      var cb = _x.Combat;
      if (!_viewRoot.gameObject.activeSelf) { _viewRoot.gameObject.SetActive(true); _shownModel = -2; }
      int show = _x.Hud.PhoneRaise <= 0.05f ? cb.Slot : -1;
      if (show != _shownModel)
      {
        foreach (var m in _slotModels) m.gameObject.SetActive(false);
        if (show >= 0) _slotModels[show].gameObject.SetActive(true);
        _shownModel = show;
      }
      if (show >= 0)
      {
        var active = _slotModels[cb.Slot];
        if (active == _handPack) SyncHandPack();
        PoseWeapon(active, _x.Motor.Speed, dt);
        if (active == _fists) { active.localPosition = new Vector3(0, -0.2f, 0.4f) + _gunPos.value; _fistR.position = _fists.TransformPoint(_fistRest + new Vector3(0, 0, cb.PunchT * 1.6f)); }
        if (active == _handPack || active == _brickModel || active == _cashModel) active.localRotation = Quaternion.Euler(-23 + _swayY, 23 + _swayX, 0);
      }
      bool flashing = _flashT > 0 && show == 0;
      if (_flash != null && _flash.gameObject.activeSelf != flashing) _flash.gameObject.SetActive(flashing);
      if (_muzzleLight.enabled != flashing) _muzzleLight.enabled = flashing;
    }

    /// <summary>Places the held weapon: hip or sights, sway, recoil springs and the reload motion.</summary>
    void PoseWeapon(Transform active, float speed, float dt)
    {
      var C = _x.C; var cb = _x.Combat; float bob = _x.Motor.Bob;
      float sb = Smooth(_x.Motor.SprintBlend);
      float moveBob = Mathf.Min(1, speed / 4) * Mathf.Lerp(1f, 0.2f, Aim) * Mathf.Lerp(1f, C.sprintBobMul, sb);
      Vector3 hip = new Vector3(0.2f, -0.2f, 0.42f), sights = _sightsPos;
      Vector3 basePos = Vector3.Lerp(hip, sights, Smooth(Aim)) + C.sprintPosOffset * sb;
      basePos += new Vector3(Mathf.Sin(bob) * 0.012f, Mathf.Abs(Mathf.Cos(bob)) * 0.01f, 0) * moveBob;
      basePos += new Vector3(_swayX, _swayY, 0) * 0.002f;
      // reload: dip, roll and come back up, dropping the empty magazine halfway
      float rel = 0, roll = 0, reloadT = cb.ReloadT;
      if (reloadT > 0)
      {
        float k = 1 - reloadT / C.reloadSecs;
        rel = Mathf.Sin(k * Mathf.PI);
        roll = Mathf.Sin(Mathf.Clamp01(k * 1.3f) * Mathf.PI) * 35f;
        if (k > 0.3f && !_magDropped) { _magDropped = true; DropMag(); }
        if (_artMag != null && k > 0.6f && !_artMag.gameObject.activeSelf) _artMag.gameObject.SetActive(true);
      }
      else { _magDropped = false; if (_artMag != null && !_artMag.gameObject.activeSelf) _artMag.gameObject.SetActive(true); }
      // slide blowback: snaps back on the shot, springs home; locks back on an empty mag
      if (_artSlide != null)
      {
        _slideBack = Mathf.MoveTowards(_slideBack, 0, dt * 28f);
        float back = cb.Ammo <= 0 && reloadT <= 0 ? 1f : Mathf.Max(_slideBack, reloadT > 0 && 1 - reloadT / (float)_x.Sim.CombatRules.ReloadSec > 0.75f && 1 - reloadT / (float)_x.Sim.CombatRules.ReloadSec < 0.85f ? 1f : 0f);
        _artSlide.localPosition = _slideRest + _artSlide.parent.InverseTransformDirection(-active.forward) * (0.03f * back) / _artSlide.parent.lossyScale.x * active.lossyScale.x;
      }
      active.localPosition = basePos + _gunPos.value + new Vector3(0, -rel * 0.12f, -rel * 0.04f);
      Vector3 sr = C.sprintRotOffset * sb;
      active.localRotation = Quaternion.Euler(_gunRot.value.x + rel * 30f + _swayY + sr.x, _gunRot.value.y + _swayX + sr.y, _gunRot.value.z + roll + _strafeTilt * 2f + sr.z);
    }
  }
}
