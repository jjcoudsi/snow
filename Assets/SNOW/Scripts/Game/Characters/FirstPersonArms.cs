// PROTOTYPE - NOT FOR PRODUCTION
// Rigged first-person arms (art direction C, docs/studio/wave4/ART_BIBLE_C.md and MIXAMO_DOWNLOADS.md section 3 "P"):
// the player's Mixamo body hangs under the camera with its head and legs shrunk away, so only arms and hands show.
// The Animator plays the pistol clips (FirstPersonAnimator: Idle / Aim / Shoot / Reload, menu SNOW/Build Character
// Animator) and WeaponFeel keeps its recoil, sway, bob, sprint and ADS on top:
//   1. LateUpdate (after the Animator) turns and slides the whole body so the gun held in the right hand points down the
//      camera axis with its sight at the hip spot (characters.json firstPerson.hipSight) or, aiming, dead centre.
//      While reloading that pinning fades out (AlignWeight), so the reload clip shows.
//   2. Then WeaponFeel's offsets (OffsetPos / OffsetRot: springs, sway, sprint) are added, pivoting at the eye.
// Built only when characters.json "player" names a Humanoid model and the FirstPersonAnimator exists (both under
// Resources/<root>/); otherwise TryBuild returns null and WeaponFeel keeps today's FP_Pistol / primitive rig.
using System.Collections.Generic;
using Snow.Sim;
using UnityEngine;

namespace Snow
{
  [DefaultExecutionOrder(1000)]   // after SnowGame's Update; Animator has evaluated by LateUpdate
  public sealed class FirstPersonArms : MonoBehaviour
  {
    static readonly int AimId = Animator.StringToHash(FpClips.Aim), ReloadId = Animator.StringToHash(FpClips.Reload), ShootId = Animator.StringToHash(FpClips.Shoot);
    const float Shrunk = 0.0001f;

    Animator _anim;
    Transform _grip;
    CharacterCatalog _cat;
    bool _aim, _reload;
    Renderer[] _renderers;
    Material[][] _original;
    string _outfitHex;

    /// <summary>Gun group under the grip (barrel along its +z) and the ADS eye-line marker (Sight, else the muzzle).</summary>
    [System.NonSerialized] public Transform Gun, Sight;
    /// <summary>0 hip .. 1 sights (WeaponFeel.Aim, smoothed).</summary>
    [System.NonSerialized] public float AdsWeight;
    /// <summary>How strongly the gun is pinned to the camera axis: 1 normally, 0 while the reload clip plays.</summary>
    [System.NonSerialized] public float AlignWeight = 1f;
    /// <summary>WeaponFeel's per-frame extra (recoil springs, sway, bob, sprint), camera space, pivoting at the eye.</summary>
    [System.NonSerialized] public Vector3 OffsetPos;
    [System.NonSerialized] public Quaternion OffsetRot = Quaternion.identity;

    /// <summary>Holder for the gun model: on the right hand, at characters.json firstPerson.gripPos / gripEuler, scale 1.</summary>
    public Transform Grip => _grip;
    /// <summary>Gun-only view model name and scale for this rig (characters.json firstPerson.gun / gunScale).</summary>
    public string GunModel => _cat.FpGun;
    public float GunScale => _cat.FpGunScale;

    /// <summary>Builds the arms under parent (the camera's view-model root), or null (nothing created) when the player
    /// model or the first-person controller is missing, or the model is not Humanoid.</summary>
    public static FirstPersonArms TryBuild(Transform parent)
    {
      var cat = RiggedCharacters.Catalog;
      if (cat == null || string.IsNullOrEmpty(cat.Player) || parent == null) return null;
      var src = RiggedCharacters.LoadModel(cat.Player);
      if (src == null) return null;
      var ctrl = RiggedCharacters.LoadController(cat.FpController);
      if (ctrl == null)
      {
        Debug.LogWarning("FirstPersonArms: player model found but no controller at Resources/" + cat.Root + "/" + cat.FpController + " (menu SNOW/Build Character Animator, needs Pistol_*.fbx clips); keeping the old first-person rig.");
        return null;
      }
      var root = new GameObject("fp arms").transform;
      root.SetParent(parent, false);
      var inst = Object.Instantiate(src, root, false);
      inst.name = "body";
      inst.transform.localPosition = Vector3.zero; inst.transform.localRotation = Quaternion.identity;
      var anim = inst.GetComponentInChildren<Animator>(true);
      if (anim == null) anim = inst.AddComponent<Animator>();
      Transform hand = null, head = null;
      if (anim.avatar != null && anim.avatar.isHuman && anim.avatar.isValid)
      {
        hand = anim.GetBoneTransform(HumanBodyBones.RightHand);
        head = anim.GetBoneTransform(HumanBodyBones.Head);
      }
      if (hand == null || head == null)
      {
        Debug.LogWarning("FirstPersonArms: " + cat.Player + " has no valid Humanoid avatar with a head and right hand (import Rig > Humanoid); keeping the old first-person rig.");
        Object.Destroy(root.gameObject);
        return null;
      }
      anim.runtimeAnimatorController = ctrl;
      anim.applyRootMotion = false;
      anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;   // bounds sit around the camera; never let it cull
      anim.updateMode = AnimatorUpdateMode.Normal;
      foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
      foreach (var c in inst.GetComponentsInChildren<Camera>(true)) Object.Destroy(c);
      foreach (var c in inst.GetComponentsInChildren<Light>(true)) Object.Destroy(c);

      // Humanoid clips never write bone scale, so shrinking these once hides head and legs for good
      head.localScale = Vector3.one * Shrunk;
      var legL = anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg); if (legL != null) legL.localScale = Vector3.one * Shrunk;
      var legR = anim.GetBoneTransform(HumanBodyBones.RightUpperLeg); if (legR != null) legR.localScale = Vector3.one * Shrunk;

      var arms = root.gameObject.AddComponent<FirstPersonArms>();
      arms._anim = anim; arms._cat = cat;
      arms._renderers = inst.GetComponentsInChildren<Renderer>(true);
      arms._original = new Material[arms._renderers.Length][];
      for (int i = 0; i < arms._renderers.Length; i++)
      {
        var r = arms._renderers[i];
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;   // a body pitched with the camera casts nonsense
        r.receiveShadows = true;
        var smr = r as SkinnedMeshRenderer; if (smr != null) smr.updateWhenOffscreen = true;
        arms._original[i] = r.sharedMaterials;
      }

      // eye at the root's origin: the camera sits at the Head bone plus firstPerson.eye (body space, the body faces +z)
      anim.Update(0f);
      Vector3 eye = new Vector3(cat.FpEye[0], cat.FpEye[1], cat.FpEye[2]);
      inst.transform.localPosition = -(root.InverseTransformPoint(head.position) + eye);

      // grip: normalised to world scale 1 so gripPos is metres whatever the FBX's unit scale
      var grip = new GameObject("fp grip").transform;
      grip.SetParent(hand, false);
      float hs = Mathf.Max(1e-5f, hand.lossyScale.x);
      grip.localScale = Vector3.one / hs;
      grip.localPosition = new Vector3(cat.FpGripPos[0], cat.FpGripPos[1], cat.FpGripPos[2]) / hs;
      grip.localRotation = Quaternion.Euler(cat.FpGripEuler[0], cat.FpGripEuler[1], cat.FpGripEuler[2]);
      arms._grip = grip;
      return arms;
    }

    /// <summary>Animator inputs; only changed values are sent.</summary>
    public void Drive(bool aim, bool reload)
    {
      if (_anim == null || !_anim.isActiveAndEnabled) return;
      if (aim != _aim) { _aim = aim; _anim.SetBool(AimId, aim); }
      if (reload != _reload) { _reload = reload; _anim.SetBool(ReloadId, reload); }
    }

    /// <summary>One shot: the Shoot clip (WeaponFeel's springs add the kick).</summary>
    public void Shoot()
    {
      if (_anim != null && _anim.isActiveAndEnabled) _anim.SetTrigger(ShootId);
    }

    void OnEnable()
    {
      // the view-model root is switched off and on with the slot: the Animator restarts, so resend the inputs
      if (_anim != null && _anim.runtimeAnimatorController != null) { _anim.SetBool(AimId, _aim); _anim.SetBool(ReloadId, _reload); }
    }

    /// <summary>Shirt colour for the outfit: materials whose name contains "shirt", "top" or "sleeve" (or the keys of a
    /// characters.json "player" tint set) get it. Spawn-time style shared copies; only re-done when the colour changes.</summary>
    public void SetOutfit(Dictionary<string, string> outfit)
    {
      string hex; if (outfit == null || !outfit.TryGetValue("sleeve", out hex) || hex == _outfitHex) return;
      _outfitHex = hex;
      Dictionary<string, string> set;
      var map = new Dictionary<string, string>();
      if (_cat.Tints.TryGetValue("player", out set)) foreach (var kv in set) map[kv.Key] = hex;
      else { map["shirt"] = hex; map["top"] = hex; map["sleeve"] = hex; }
      for (int i = 0; i < _renderers.Length; i++)
      {
        if (_renderers[i] == null) continue;
        _renderers[i].sharedMaterials = _original[i];
        RiggedCharacters.Tint(_renderers[i], map);
      }
    }

    void LateUpdate()
    {
      var t = transform; var parent = t.parent;
      if (Gun == null || parent == null) return;
      t.localPosition = Vector3.zero; t.localRotation = Quaternion.identity;
      float w = Mathf.Clamp01(AlignWeight);
      if (w > 0f)
      {
        // point the barrel down the camera axis...
        Vector3 fwd = parent.InverseTransformDirection(Gun.forward);
        if (fwd.sqrMagnitude > 1e-6f) t.localRotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(fwd, Vector3.forward), w);
        // ...then slide the sight onto the hip spot or the screen centre
        Vector3 s = parent.InverseTransformPoint((Sight != null ? Sight : Gun).position);
        float a = Mathf.Clamp01(AdsWeight);
        float hx = Mathf.Lerp(_cat.FpHipSight[0], 0f, a), hy = Mathf.Lerp(_cat.FpHipSight[1], 0f, a);
        t.localPosition = new Vector3((hx - s.x) * w, (hy - s.y) * w, 0f);
      }
      t.localPosition += OffsetPos;
      t.localRotation = OffsetRot * t.localRotation;
    }
  }
}
