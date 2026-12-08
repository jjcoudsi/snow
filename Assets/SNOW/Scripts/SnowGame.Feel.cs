// PROTOTYPE - NOT FOR PRODUCTION
// Gun feel for SNOW: spring-driven recoil on the weapon and the camera, trauma camera shake,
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
  }

  public partial class SnowGame
  {
    Spring3 gunPos, gunRot, camKick;
    float trauma, aim, swayX, swayY, strafeTilt;
    Vector2 lastMouse;
    bool magDropped;
    readonly Queue<GameObject> decals = new Queue<GameObject>();
    Transform flash;

    /// <summary>Called when a shot fires: kicks every spring and adds shake.</summary>
    void FeelOnFire()
    {
      float ads = Mathf.Lerp(1f, 0.55f, aim);
      gunPos.velocity += new Vector3((Rng() - 0.5f) * 0.06f, 0.12f, -1.0f) * ads;
      gunRot.velocity += new Vector3(-140f, (Rng() - 0.5f) * 40f, (Rng() - 0.5f) * 60f) * ads;
      camKick.velocity += new Vector3(-28f * ads, (Rng() - 0.5f) * 10f * ads, (Rng() - 0.5f) * 14f);
      trauma = Mathf.Min(1, trauma + 0.22f * ads);
      ShowFlash();
      EjectShell();
    }

    void FeelOnHitWorld(RaycastHit hit)
    {
      Puff(hit.point + hit.normal * 0.02f, "#d9d2c0", 6, 0.05f);
      Puff(hit.point + hit.normal * 0.02f, "#ffe08a", 2, 0.03f);
      var hole = Shapes.Cyl(null, 0.045f, 0.01f, "#1d1a18", hit.point + hit.normal * 0.006f);
      hole.transform.up = hit.normal;
      hole.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
      if (hit.collider != null) hole.transform.SetParent(hit.collider.transform, true);
      decals.Enqueue(hole);
      while (decals.Count > 60) { var old = decals.Dequeue(); if (old != null) Destroy(old); }
    }

    void FeelOnHitCop(Cop c, bool head, bool killed, Vector3 dir)
    {
      sfx.Play(head ? "headshot" : "hitmark");
      c.flinch = Mathf.Min(1.5f, c.flinch + (head ? 1.2f : 0.7f));
      trauma = Mathf.Min(1, trauma + 0.05f);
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
      var rb = go.AddComponent<Rigidbody>();
      rb.mass = 70; rb.interpolation = RigidbodyInterpolation.Interpolate;
      Vector3 push = new Vector3(dir.x, 0, dir.z).normalized * (head ? 5.5f : 3.5f) + Vector3.up * 2.5f;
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
      var rb = shell.AddComponent<Rigidbody>(); rb.mass = 0.01f;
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
        copy.layer = IGNORE_RAYCAST; artMag.gameObject.SetActive(false);
        copy.AddComponent<BoxCollider>();
        var rb2 = copy.AddComponent<Rigidbody>(); rb2.mass = 0.2f;
        rb2.AddForce(-cam.transform.up * 1.2f + new Vector3(vel.x, 0, vel.z), ForceMode.VelocityChange);
        rb2.AddTorque(Random3() * 8f, ForceMode.VelocityChange);
        effects.Add(new Effect { go = copy, t = 6f });
        return;
      }
      var mag = Shapes.RBox(null, 0.04f, 0.1f, 0.05f, 0.01f, "#2f3440", pistol.TransformPoint(new Vector3(0, -0.2f, 0.01f)));
      mag.layer = IGNORE_RAYCAST;
      var col = mag.AddComponent<BoxCollider>(); col.center = new Vector3(0, 0.05f, 0); col.size = new Vector3(0.04f, 0.1f, 0.05f);
      var rb = mag.AddComponent<Rigidbody>(); rb.mass = 0.2f;
      rb.AddForce(-cam.transform.up * 1.2f + new Vector3(vel.x, 0, vel.z), ForceMode.VelocityChange);
      rb.AddTorque(Random3() * 8f, ForceMode.VelocityChange);
      effects.Add(new Effect { go = mag, t = 6f });
    }

    /// <summary>Per-frame: springs, sway, aim and shake. Returns the camera offset rotation in degrees.</summary>
    Vector3 UpdateFeel(float dt, bool canAim)
    {
      bool aiming = canAim && SnowInput.AimHeld() && slot == 0 && reloadT <= 0 && phoneRaise < 0.05f;
      aim = Mathf.MoveTowards(aim, aiming ? 1 : 0, dt * 7f);
      gunPos.Step(Vector3.zero, 160f, 18f, dt);
      gunRot.Step(Vector3.zero, 190f, 17f, dt);
      camKick.Step(Vector3.zero, 120f, 16f, dt);
      // the gun trails the mouse a little, less when aiming
      float swayAmt = Mathf.Lerp(1f, 0.25f, aim);
      swayX = Mathf.Lerp(swayX, Mathf.Clamp(-lastMouse.x * 0.08f, -6, 6) * swayAmt, dt * 10f);
      swayY = Mathf.Lerp(swayY, Mathf.Clamp(-lastMouse.y * 0.08f, -6, 6) * swayAmt, dt * 10f);
      float strafe = Vector3.Dot(new Vector3(vel.x, 0, vel.z), new Vector3(Mathf.Cos(yaw), 0, -Mathf.Sin(yaw)));
      strafeTilt = Mathf.Lerp(strafeTilt, -strafe * 0.6f, dt * 8f);
      trauma = Mathf.Max(0, trauma - dt * 1.6f);
      float shake = trauma * trauma, tt = Time.time * 28f;
      Vector3 shakeRot = new Vector3(Mathf.PerlinNoise(tt, 0.1f) - 0.5f, Mathf.PerlinNoise(0.2f, tt) - 0.5f, Mathf.PerlinNoise(tt, tt * 0.7f) - 0.5f) * 6f * shake;
      return camKick.value + shakeRot + new Vector3(0, 0, strafeTilt * 0.35f);
    }

    /// <summary>Places the held weapon: hip or sights, sway, recoil springs and the reload motion.</summary>
    void PoseWeapon(Transform active, float speed)
    {
      float moveBob = Mathf.Min(1, speed / 4) * Mathf.Lerp(1f, 0.2f, aim);
      Vector3 hip = new Vector3(0.2f, -0.2f, 0.42f), sights = sightsPos;
      Vector3 basePos = Vector3.Lerp(hip, sights, Smooth(aim));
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
        if (artMag != null && k > 0.6f) artMag.gameObject.SetActive(true);
      }
      else { magDropped = false; if (artMag != null) artMag.gameObject.SetActive(true); }
      // slide blowback: snaps back on the shot, springs home; locks back on an empty mag
      if (artSlide != null)
      {
        slideBack = Mathf.MoveTowards(slideBack, 0, Time.deltaTime * 14f);
        float back = ammo <= 0 && reloadT <= 0 ? 1f : Mathf.Max(slideBack, reloadT > 0 && 1 - reloadT / C.reloadSecs > 0.75f && 1 - reloadT / C.reloadSecs < 0.85f ? 1f : 0f);
        artSlide.localPosition = slideRest + artSlide.parent.InverseTransformDirection(-active.forward) * (0.03f * back) / artSlide.parent.lossyScale.x * active.lossyScale.x;
      }
      active.localPosition = basePos + gunPos.value + new Vector3(0, -rel * 0.12f, -rel * 0.04f);
      active.localRotation = Quaternion.Euler(gunRot.value.x + rel * 30f + swayY, gunRot.value.y + swayX, gunRot.value.z + roll + strafeTilt * 2f);
    }

    static float Smooth(float x) { return x * x * (3 - 2 * x); }
  }
}
