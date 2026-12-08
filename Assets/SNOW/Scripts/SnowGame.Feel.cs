// PROTOTYPE - NOT FOR PRODUCTION
// Gun feel for SNOW: aim punch that recovers on its own, spread with bloom, spring-driven kick on the
// weapon and the camera (visual only), a little trauma shake, a sprint pose, FOV punch,
// mouse and movement sway, aim down sights, a reload animation with a dropped magazine,
// muzzle flashes, shell casings, bullet holes, hit markers and cops that flinch and tumble.
using System.Collections.Generic;
using UnityEngine;

namespace Snow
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

  public partial class SnowGame
  {
    Spring3 gunPos, gunRot, camKick, fovKick;
    float trauma, aim, swayX, swayY, strafeTilt;
    Vector2 lastMouse;
    bool magDropped;
    readonly Queue<GameObject> decals = new Queue<GameObject>();
    Transform flash;
    // aim punch (radians), kept apart from the player's own pitch/yaw so it recovers without moving the view for good
    float recoilP, recoilY;
    // spread bloom (radians) and seconds since the last shot
    float bloom, sinceShot = 99f;
    float sprintBlend, fireBuf;
    bool reloadGranted, lockClick;
    // hit marker: seconds since the last hit, and 0 body / 1 head / 2 kill
    float hitT = 99f; int hitKind;
    int shownModel = -2;

    // spring tuning (stiffness, damping): view model position and rotation, camera kick, FOV punch
    const float GUN_POS_K = 420f, GUN_POS_C = 34f, GUN_ROT_K = 380f, GUN_ROT_C = 30f, CAM_K = 260f, CAM_C = 28f, FOV_K = 300f, FOV_C = 30f;
    // a velocity impulse of v on a k300/c30 spring peaks at about v * 0.0233, so this many units of velocity per degree of punch
    const float FOV_IMPULSE_PER_DEG = 42.9f;

    /// <summary>Clears recoil, bloom and pose state (new run, new day, black out).</summary>
    void ResetFeel()
    {
      recoilP = recoilY = 0; bloom = 0; sinceShot = 99f; sprintBlend = 0; fireBuf = 0; reloadGranted = false;
      hitT = 99f; trauma = 0; aim = 0; lastMouse = Vector2.zero;
      gunPos = new Spring3(); gunRot = new Spring3(); camKick = new Spring3(); fovKick = new Spring3();
    }

    /// <summary>The pistol's spread cone radius in radians if it fired right now. The crosshair draws this exact value.</summary>
    float CurrentSpread()
    {
      float speed = new Vector2(vel.x, vel.z).magnitude;
      bool perfect = sinceShot >= C.firstShotIdle && onGround && (speed < 0.5f || aim > 0.9f);
      float s = perfect ? 0f : C.pistolSpread + bloom;
      s += speed * C.moveSpread + (onGround ? 0f : C.airSpread);
      return s * Mathf.Lerp(1f, C.adsSpreadMul, aim);
    }

    /// <summary>Called when a shot fires: kicks every spring and adds a little shake. All visual: the aim punch is recoilP/recoilY.</summary>
    void FeelOnFire()
    {
      float ads = Mathf.Lerp(1f, 0.55f, aim);
      gunPos.velocity += new Vector3((Rng() - 0.5f) * 0.06f, 0.12f, -1.0f) * ads;
      gunRot.velocity += new Vector3(-220f, (Rng() - 0.5f) * 40f, (Rng() - 0.5f) * 60f) * ads;
      camKick.velocity += new Vector3(-18f * ads, (Rng() - 0.5f) * 10f * ads, (Rng() - 0.5f) * 14f * ads);
      fovKick.velocity.x -= Mathf.Lerp(C.fovPunchHip, C.fovPunchAds, aim) * FOV_IMPULSE_PER_DEG;
      trauma = Mathf.Min(1, trauma + C.fireTrauma);
      ShowFlash();
      EjectShell();
    }

    void FeelOnHitWorld(RaycastHit hit)
    {
      Puff(hit.point + hit.normal * 0.02f, "#d9d2c0", 6, 0.05f);
      sfx.PlayAt(hit.rigidbody != null || hit.collider.name.Contains("car") ? "impactMetal" : "impactConcrete", hit.point);
      Puff(hit.point + hit.normal * 0.02f, "#ffe08a", 2, 0.03f);
      var hole = Shapes.Cyl(null, 0.045f, 0.01f, "#1d1a18", hit.point + hit.normal * 0.006f);
      hole.transform.up = hit.normal;
      hole.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
      // only follow things that move; parenting to a scaled static box would stretch the decal
      hole.transform.SetParent(hit.rigidbody != null ? hit.rigidbody.transform : dynamicRoot, true);
      decals.Enqueue(hole);
      while (decals.Count > 60) { var old = decals.Dequeue(); if (old != null) Destroy(old); }
    }

    /// <summary>Hit marker, sounds and the cop's flinch. No camera shake: hitting someone shouldn't throw your aim.</summary>
    void FeelOnHitCop(Cop c, bool head, bool killed, Vector3 dir, Vector3 at)
    {
      sfx.Play(head ? "headshot" : "hitmark");
      if (killed) sfx.Play("kill");
      hitT = 0; hitKind = killed ? 2 : head ? 1 : 0;
      c.flinch = Mathf.Min(1.5f, c.flinch + (head ? 1.2f : 0.7f));
      // twist the way the shot pushes: the sign of the torque about the vertical axis
      float torque = Vector3.Cross(at - (c.pos + Vector3.up * 1.15f), dir).y;
      c.flinchYaw = (torque >= 0 ? 1f : -1f) * C.copFlinchYaw;
      c.fireT = Mathf.Max(c.fireT, C.copHitStagger);
      if (killed && !c.tumbling) Tumble(c, dir, head);
    }

    /// <summary>Knocks a downed cop over with real physics: a cartoon tumble rather than a fall animation.</summary>
    void Tumble(Cop c, Vector3 dir, bool head)
    {
      var go = c.model.gameObject;
      go.layer = IGNORE_RAYCAST;
      foreach (Transform t2 in go.GetComponentsInChildren<Transform>()) t2.gameObject.layer = IGNORE_RAYCAST;
      var col = go.AddComponent<CapsuleCollider>();
      col.center = new Vector3(0, 1.05f, 0); col.height = 2.2f; col.radius = 0.4f;
      Physics.IgnoreCollision(col, cc);
      var rb = go.AddComponent<Rigidbody>();
      rb.mass = 70; rb.interpolation = RigidbodyInterpolation.Interpolate;
      Vector3 push = new Vector3(dir.x, 0, dir.z).normalized * (head ? C.tumbleHead : C.tumbleBody) + Vector3.up * 2.5f;
      rb.AddForce(push, ForceMode.VelocityChange);
      rb.AddTorque(Vector3.Cross(Vector3.up, push).normalized * 6f + Random3() * 2f, ForceMode.VelocityChange);
      c.tumbling = true;
    }

    Vector3 Random3() { return new Vector3(Rng() - 0.5f, Rng() - 0.5f, Rng() - 0.5f); }

    // Blender pistol parts (null when the art isn't imported and the primitive pistol is used)
    Transform artSlide, artMag, artEject; Vector3 slideRest; float slideBack;
    Vector3 sightsPos = new Vector3(0f, -0.105f, 0.32f);
    const float ART_PISTOL_SCALE = 1.25f;

    /// <summary>Builds the view model from Resources/Art/FP_Pistol. False if it isn't there.</summary>
    bool BuildArtPistol()
    {
      var art = SnowArt.Spawn("FP_Pistol", pistol, new Vector3(0, -0.02f, 0.06f), 0, ART_PISTOL_SCALE, false);
      if (art == null) return false;
      artSlide = SnowArt.Find(art, "Slide"); artMag = SnowArt.Find(art, "Mag"); artEject = SnowArt.Find(art, "Eject");
      if (artSlide != null) slideRest = artSlide.localPosition;
      var mz = SnowArt.Find(art, "Muzzle");
      muzzle = new GameObject("muzzle").transform; muzzle.SetParent(pistol, false);
      muzzle.position = mz != null ? mz.position : pistol.TransformPoint(new Vector3(0, 0.035f, 0.33f));
      var sight = SnowArt.Find(art, "Sight");
      if (sight != null)
      {
        Vector3 s = pistol.InverseTransformPoint(sight.position) * pistol.localScale.x;
        sightsPos = new Vector3(-s.x, -s.y, 0.3f);
      }
      return true;
    }

    void BuildFlash()
    {
      flash = new GameObject("muzzle flash").transform;
      flash.SetParent(pistol, false);
      flash.localPosition = muzzle != null ? muzzle.localPosition + new Vector3(0, 0, 0.02f) : new Vector3(0, 0.035f, 0.36f);
      for (int k = 0; k < 4; k++)
      {
        var petal = Shapes.Cone(flash, 0.05f, 0.22f, "#ffd36e", Vector3.zero, 8);
        petal.GetComponent<MeshRenderer>().sharedMaterial = Shapes.Unlit(k % 2 == 0 ? "#fff1b8" : "#ffb340");
        petal.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        petal.transform.localRotation = Quaternion.Euler(90, 0, 0) * Quaternion.Euler(k * 22f - 33f, 0, 0);
      }
      var core = Shapes.Sphere(flash, 0.05f, "#ffffff", Vector3.zero);
      core.GetComponent<MeshRenderer>().sharedMaterial = Shapes.Unlit("#fffbe6");
      flash.gameObject.SetActive(false);
    }

    void ShowFlash()
    {
      if (flash == null) return;
      flash.localRotation = Quaternion.Euler(0, 0, Rng() * 360f);
      flash.localScale = Vector3.one * (0.8f + Rng() * 0.6f) * (artSlide != null ? 0.6f : 1f);
      slideBack = 1f;
    }

    void EjectShell()
    {
      var shell = Shapes.Cyl(null, 0.012f, 0.035f, "#e2b04a", artEject != null ? artEject.position : pistol.TransformPoint(new Vector3(0.04f, 0.06f, 0.08f)));
      shell.GetComponent<MeshRenderer>().sharedMaterial = Shapes.Mat("#e2b04a", 0.8f, 0.9f);
      shell.layer = IGNORE_RAYCAST;
      var col = shell.AddComponent<CapsuleCollider>(); col.radius = 0.5f; col.height = 1f;
      Physics.IgnoreCollision(col, cc);
      var rb = shell.AddComponent<Rigidbody>(); rb.mass = 0.01f; rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
      Vector3 v = cam.transform.right * (1.6f + Rng()) + cam.transform.up * (1.4f + Rng()) - cam.transform.forward * 0.3f + new Vector3(vel.x, 0, vel.z);
      rb.AddForce(v, ForceMode.VelocityChange);
      rb.AddTorque(Random3() * 40f, ForceMode.VelocityChange);
      effects.Add(new Effect { go = shell, t = 3f });
    }

    void DropMag()
    {
      if (artMag != null)
      {
        var copy = Object.Instantiate(artMag.gameObject); copy.transform.position = artMag.position; copy.transform.rotation = artMag.rotation;
        copy.transform.localScale = artMag.lossyScale;
        foreach (var r in copy.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        foreach (Transform t2 in copy.GetComponentsInChildren<Transform>()) t2.gameObject.layer = IGNORE_RAYCAST;
        artMag.gameObject.SetActive(false);
        var box = copy.AddComponent<BoxCollider>();
        FitBox(box, copy.transform);
        Physics.IgnoreCollision(box, cc);
        var rb2 = copy.AddComponent<Rigidbody>(); rb2.mass = 0.2f;
        rb2.AddForce(-cam.transform.up * 1.2f + new Vector3(vel.x, 0, vel.z), ForceMode.VelocityChange);
        rb2.AddTorque(Random3() * 8f, ForceMode.VelocityChange);
        effects.Add(new Effect { go = copy, t = 6f });
        return;
      }
      var mag = Shapes.RBox(null, 0.04f, 0.1f, 0.05f, 0.01f, "#2f3440", pistol.TransformPoint(new Vector3(0, -0.2f, 0.01f)));
      foreach (Transform t2 in mag.GetComponentsInChildren<Transform>()) t2.gameObject.layer = IGNORE_RAYCAST;
      var col = mag.AddComponent<BoxCollider>(); col.center = new Vector3(0, 0.05f, 0); col.size = new Vector3(0.04f, 0.1f, 0.05f);
      Physics.IgnoreCollision(col, cc);
      var rb = mag.AddComponent<Rigidbody>(); rb.mass = 0.2f;
      rb.AddForce(-cam.transform.up * 1.2f + new Vector3(vel.x, 0, vel.z), ForceMode.VelocityChange);
      rb.AddTorque(Random3() * 8f, ForceMode.VelocityChange);
      effects.Add(new Effect { go = mag, t = 6f });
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

    /// <summary>Per-frame: springs, sway, aim and shake. Returns the camera offset rotation in degrees.</summary>
    Vector3 UpdateFeel(float dt, bool canAim)
    {
      bool aiming = canAim && SnowInput.AimHeld() && slot == 0 && reloadT <= 0 && phoneRaise < 0.05f;
      aim = Mathf.MoveTowards(aim, aiming ? 1 : 0, dt * (aiming ? C.adsInSpeed : C.adsOutSpeed));
      gunPos.StepSub(Vector3.zero, GUN_POS_K, GUN_POS_C, dt);
      gunRot.StepSub(Vector3.zero, GUN_ROT_K, GUN_ROT_C, dt);
      camKick.StepSub(Vector3.zero, CAM_K, CAM_C, dt);
      fovKick.StepSub(Vector3.zero, FOV_K, FOV_C, dt);
      // the gun trails the mouse a little, less when aiming; driven by mouse speed so it reads the same at any frame rate
      float swayAmt = Mathf.Lerp(1f, 0.25f, aim), inv = 1f / Mathf.Max(dt, 0.0001f);
      float swayK = 1f - Mathf.Exp(-10f * dt);
      swayX = Mathf.Lerp(swayX, Mathf.Clamp(-lastMouse.x * inv * 0.004f, -6, 6) * swayAmt, swayK);
      swayY = Mathf.Lerp(swayY, Mathf.Clamp(-lastMouse.y * inv * 0.004f, -6, 6) * swayAmt, swayK);
      float strafe = Vector3.Dot(new Vector3(vel.x, 0, vel.z), new Vector3(Mathf.Cos(yaw), 0, -Mathf.Sin(yaw)));
      strafeTilt = Mathf.Lerp(strafeTilt, -strafe * 0.6f, 1f - Mathf.Exp(-8f * dt));
      trauma = Mathf.Max(0, trauma - dt * 1.6f);
      float shake = trauma * trauma, tt = Time.time * 28f;
      Vector3 shakeRot = new Vector3(Mathf.PerlinNoise(tt, 0.1f) - 0.5f, Mathf.PerlinNoise(0.2f, tt) - 0.5f, Mathf.PerlinNoise(tt, tt * 0.7f) - 0.5f) * 6f * shake;
      return camKick.value + shakeRot + new Vector3(0, 0, strafeTilt * 0.35f);
    }

    /// <summary>Places the held weapon: hip or sights, sway, recoil springs and the reload motion.</summary>
    void PoseWeapon(Transform active, float speed, float dt)
    {
      float sb = Smooth(sprintBlend);
      float moveBob = Mathf.Min(1, speed / 4) * Mathf.Lerp(1f, 0.2f, aim) * Mathf.Lerp(1f, C.sprintBobMul, sb);
      Vector3 hip = new Vector3(0.2f, -0.2f, 0.42f), sights = sightsPos;
      Vector3 basePos = Vector3.Lerp(hip, sights, Smooth(aim)) + C.sprintPosOffset * sb;
      basePos += new Vector3(Mathf.Sin(bob) * 0.012f, Mathf.Abs(Mathf.Cos(bob)) * 0.01f, 0) * moveBob;
      basePos += new Vector3(swayX, swayY, 0) * 0.002f;
      // reload: dip, roll and come back up, dropping the empty magazine halfway
      float rel = 0, roll = 0;
      if (reloadT > 0)
      {
        float k = 1 - reloadT / C.reloadSecs;
        rel = Mathf.Sin(k * Mathf.PI);
        roll = Mathf.Sin(Mathf.Clamp01(k * 1.3f) * Mathf.PI) * 35f;
        if (k > 0.3f && !magDropped) { magDropped = true; DropMag(); }
        if (artMag != null && k > 0.6f && !artMag.gameObject.activeSelf) artMag.gameObject.SetActive(true);
      }
      else { magDropped = false; if (artMag != null && !artMag.gameObject.activeSelf) artMag.gameObject.SetActive(true); }
      // slide blowback: snaps back on the shot, springs home; locks back on an empty mag
      if (artSlide != null)
      {
        slideBack = Mathf.MoveTowards(slideBack, 0, dt * 28f);
        float back = ammo <= 0 && reloadT <= 0 ? 1f : Mathf.Max(slideBack, reloadT > 0 && 1 - reloadT / C.reloadSecs > 0.75f && 1 - reloadT / C.reloadSecs < 0.85f ? 1f : 0f);
        artSlide.localPosition = slideRest + artSlide.parent.InverseTransformDirection(-active.forward) * (0.03f * back) / artSlide.parent.lossyScale.x * active.lossyScale.x;
      }
      active.localPosition = basePos + gunPos.value + new Vector3(0, -rel * 0.12f, -rel * 0.04f);
      Vector3 sr = C.sprintRotOffset * sb;
      active.localRotation = Quaternion.Euler(gunRot.value.x + rel * 30f + swayY + sr.x, gunRot.value.y + swayX + sr.y, gunRot.value.z + roll + strafeTilt * 2f + sr.z);
    }

    static float Smooth(float x) { return x * x * (3 - 2 * x); }
  }
}
