// Snow.Sim: engine-free rules for rigged (Mixamo, Humanoid) characters, art direction C (docs/studio/wave4/ART_DIRECTIONS.md).
// Three pure pieces the Unity side uses, so they are unit tested here:
//   RigClips      - which animator slot an animation file feeds, by naming convention (Editor: SNOW/Build Character Animator).
//   RigPose       - one character's animator inputs, with a fixed priority (dead > hit > hands up > aim > talk > move)
//                   and change flags, so the Runtime driver only calls Animator.Set* when a value really changed.
//   CharacterCatalog - Resources/Data/characters.json: which model ids a cast member, a cop or a civilian may use
//                   (tried in order; the Runtime falls back to the procedural Person when none is present), plus tints.
// Cosmetic only: nothing here is saved or touches gameplay state.
using System;
using System.Collections.Generic;

namespace Snow.Sim
{
  /// <summary>Animator slots of the character controller. Order = the state list the Editor builder writes.</summary>
  public enum RigClip { Idle, Walk, Run, Talk, HandsUp, Hit, Die, Aim }

  public enum RigRole { Civilian, Cop, Cast }

  public static class RigClips
  {
    public const int Count = 8;

    /// <summary>Slot for an animation file or clip name. Convention: the name starts with the slot word, then
    /// '_', '-', ' ', '.' or the end: idle, walk, run, talk, hands_up (or handsup), hit, die (or death), aim.
    /// Case-insensitive. Examples: "walk.fbx", "Walk_Casual", "hands up 02", "Death_Backward". False otherwise.</summary>
    public static bool TryClassify(string name, out RigClip clip)
    {
      clip = RigClip.Idle;
      if (string.IsNullOrEmpty(name)) return false;
      string n = name.Trim().ToLowerInvariant();
      int slash = Math.Max(n.LastIndexOf('/'), n.LastIndexOf('\\'));
      if (slash >= 0) n = n.Substring(slash + 1);
      n = n.Replace(' ', '_').Replace('-', '_');
      if (Word(n, "hands_up") || Word(n, "handsup")) { clip = RigClip.HandsUp; return true; }
      if (Word(n, "idle")) { clip = RigClip.Idle; return true; }
      if (Word(n, "walk")) { clip = RigClip.Walk; return true; }
      if (Word(n, "run")) { clip = RigClip.Run; return true; }
      if (Word(n, "talk")) { clip = RigClip.Talk; return true; }
      if (Word(n, "hit")) { clip = RigClip.Hit; return true; }
      if (Word(n, "die") || Word(n, "death")) { clip = RigClip.Die; return true; }
      if (Word(n, "aim") || Word(n, "pistol_aim")) { clip = RigClip.Aim; return true; }  // Mixamo list: Pistol_Aim.fbx
      return false;
    }

    internal static bool Word(string n, string w)
    {
      if (!n.StartsWith(w, StringComparison.Ordinal)) return false;
      if (n.Length == w.Length) return true;
      char c = n[w.Length];
      return c == '_' || c == '.' || (c >= '0' && c <= '9');
    }

    /// <summary>Looping slots (locomotion and held poses). Hit and Die play once.</summary>
    public static bool Loops(RigClip c) => c != RigClip.Hit && c != RigClip.Die;

    /// <summary>Animator state name for a slot (also the Editor builder's state names).</summary>
    public static string StateName(RigClip c)
    {
      switch (c)
      {
        case RigClip.HandsUp: return "HandsUp";
        case RigClip.Die: return "Dead";
        default: return c.ToString();
      }
    }
  }

  /// <summary>First-person arms slots (player body on the camera, Game/Characters/FirstPersonArms.cs).</summary>
  public enum FpClip { Idle, Aim, Shoot, Reload }

  public static class FpClips
  {
    public const int Count = 4;
    public const string Aim = "Aim", Reload = "Reload", Shoot = "Shoot";

    /// <summary>Slot for a first-person clip file: "pistol_" or "fp_" then idle / aim / shoot (or fire) / reload, as in
    /// MIXAMO_DOWNLOADS.md 4d (Pistol_Idle.fbx, Pistol_Aim.fbx, Pistol_Shoot.fbx, Pistol_Reload.fbx). Case-insensitive.</summary>
    public static bool TryClassify(string name, out FpClip clip)
    {
      clip = FpClip.Idle;
      if (string.IsNullOrEmpty(name)) return false;
      string n = name.Trim().ToLowerInvariant();
      int slash = Math.Max(n.LastIndexOf('/'), n.LastIndexOf('\\'));
      if (slash >= 0) n = n.Substring(slash + 1);
      n = n.Replace(' ', '_').Replace('-', '_');
      if (n.StartsWith("pistol_", StringComparison.Ordinal)) n = n.Substring(7);
      else if (n.StartsWith("fp_", StringComparison.Ordinal)) n = n.Substring(3);
      else return false;
      if (RigClips.Word(n, "idle")) { clip = FpClip.Idle; return true; }
      if (RigClips.Word(n, "aim")) { clip = FpClip.Aim; return true; }
      if (RigClips.Word(n, "shoot") || RigClips.Word(n, "fire")) { clip = FpClip.Shoot; return true; }
      if (RigClips.Word(n, "reload")) { clip = FpClip.Reload; return true; }
      return false;
    }

    /// <summary>Idle and Aim loop; Shoot and Reload play once.</summary>
    public static bool Loops(FpClip c) => c == FpClip.Idle || c == FpClip.Aim;
  }

  /// <summary>Animator parameter names shared by the Runtime driver and the Editor builder.</summary>
  public static class RigParams
  {
    public const string Locomotion = "Locomotion", Talk = "Talk", HandsUp = "HandsUp", Aim = "Aim", Dead = "Dead", Hit = "Hit";

    /// <summary>1D blend-tree thresholds on Locomotion: idle 0, walk 1, run 2.</summary>
    public const float IdleAt = 0f, WalkAt = 1f, RunAt = 2f;

    /// <summary>Ground speed (m/s) to the Locomotion blend value: 0..walkSpeed maps to 0..1, walkSpeed..runSpeed to 1..2,
    /// clamped to [0, 2]. Bad speeds (NaN, negative) read as 0; bad reference speeds fall back to 1.4 / 4.5 m/s.</summary>
    public static float LocomotionFor(float speed, float walkSpeed, float runSpeed)
    {
      if (!(walkSpeed > 0.01f)) walkSpeed = 1.4f;
      if (!(runSpeed > walkSpeed + 0.01f)) runSpeed = Math.Max(4.5f, walkSpeed + 0.5f);
      if (!(speed > 0f)) return 0f;
      if (speed <= walkSpeed) return speed / walkSpeed;
      float v = 1f + (speed - walkSpeed) / (runSpeed - walkSpeed);
      return v > 2f ? 2f : v;
    }
  }

  /// <summary>One character's animator inputs. Callers set the raw wishes (Speed, Talking, HandsUp, Aiming, Dead,
  /// Hit()); Resolve() applies the priority and reports which outputs changed since the last Resolve. A struct with
  /// no references: no allocation per frame.</summary>
  public struct RigPose
  {
    // wishes
    public float Speed; public bool Talking, HandsUpWish, Aiming, DeadWish;
    int _hitPending; bool _force;
    // resolved outputs (what the Animator should show)
    public float Locomotion { get; private set; }
    public bool Talk { get; private set; }
    public bool HandsUp { get; private set; }
    public bool Aim { get; private set; }
    public bool Dead { get; private set; }
    // change flags from the last Resolve
    public bool LocomotionChanged { get; private set; }
    public bool FlagsChanged { get; private set; }
    public bool FireHit { get; private set; }

    /// <summary>Queues one hit reaction (ignored while dead).</summary>
    public void Hit() { _hitPending++; }

    /// <summary>Back to standing idle, as for a pooled model being reused. Forces every output to be re-sent.</summary>
    public void Reset()
    {
      Speed = 0; Talking = HandsUpWish = Aiming = DeadWish = false; _hitPending = 0;
      Locomotion = -1f; Talk = HandsUp = Aim = Dead = false;
      LocomotionChanged = FlagsChanged = true; FireHit = false; _force = true;
    }

    /// <summary>Priority: dead > hands up > aim > talk; locomotion is 0 while dead or hands up. A hit fires at most
    /// once per Resolve, never while dead. epsilon = how far Locomotion must move before it counts as changed.</summary>
    public void Resolve(float walkSpeed, float runSpeed, float epsilon = 0.02f)
    {
      bool dead = DeadWish;
      bool hands = !dead && HandsUpWish;
      bool aim = !dead && !hands && Aiming;
      bool talk = !dead && !hands && !aim && Talking;
      float loco = dead || hands ? 0f : RigParams.LocomotionFor(Speed, walkSpeed, runSpeed);

      FlagsChanged = _force || dead != Dead || hands != HandsUp || aim != Aim || talk != Talk;
      Dead = dead; HandsUp = hands; Aim = aim; Talk = talk;

      float d = loco - Locomotion; if (d < 0) d = -d;
      LocomotionChanged = _force || d > epsilon || (loco == 0f && Locomotion != 0f);
      _force = false;
      if (LocomotionChanged) Locomotion = loco;

      FireHit = !dead && _hitPending > 0;
      _hitPending = 0;
    }
  }

  /// <summary>Resources/Data/characters.json, read once. Every list may be empty; an empty or missing catalog means
  /// "no rigged characters", and every person stays procedural.</summary>
  public sealed class CharacterCatalog
  {
    public string Root = "Characters";
    public string Controller = "CharacterAnimator";
    public float WalkSpeed = 1.4f, RunSpeed = 4.5f;
    /// <summary>LOD cull: below this fraction of screen height the character is not drawn (and, with
    /// AnimatorCullingMode.CullUpdateTransforms, not animated).</summary>
    public float CullScreenHeight = 0.015f;
    public readonly List<string> Civilians = new List<string>();
    public readonly List<string> Cops = new List<string>();
    /// <summary>Cast name (lower case) to model id.</summary>
    public readonly Dictionary<string, string> Cast = new Dictionary<string, string>();
    /// <summary>Tint key ("cop", "civilian", or a cast name) to (material name part, lower case, to hex colour).</summary>
    public readonly Dictionary<string, Dictionary<string, string>> Tints = new Dictionary<string, Dictionary<string, string>>();
    /// <summary>Model id (as used above, plus "player") to the Mixamo body folder name under
    /// Assets/SNOW/ThirdParty/Mixamo/Characters/ (MIXAMO_DOWNLOADS.md). The Editor menu SNOW/Build Characters turns each
    /// into Resources/Characters/&lt;id&gt;.prefab inside that (git-ignored) folder. Keys lower case.</summary>
    public readonly Dictionary<string, string> Sources = new Dictionary<string, string>();
    /// <summary>Renderer name (lower case, e.g. "ch33_suit") to the garment's mean albedo (sRGB hex), measured by
    /// Tools/Art/garment_means.py. A tinted renderer listed here gets <see cref="MatchedTint"/> instead of a plain multiply.</summary>
    public readonly Dictionary<string, string> GarmentMeans = new Dictionary<string, string>();
    /// <summary>Per-channel cap on the matched-tint gain (a near-black garment would otherwise blow up compression noise).</summary>
    public const float MaxTintGain = 8f;

    // ---- first-person arms (WeaponFeel, Game/Characters/FirstPersonArms.cs) ----
    /// <summary>Model id of the player's body for the first-person arms ("" = no rigged arms).</summary>
    public string Player = "";
    /// <summary>AnimatorController for the arms, at Resources/&lt;Root&gt;/&lt;FpController&gt; (SNOW/Build Characters).</summary>
    public string FpController = "FirstPersonAnimator";
    /// <summary>Camera position relative to the Head bone, in body space (x right, y up, z forward), metres.</summary>
    public float[] FpEye = { 0f, 0.08f, 0.12f };
    /// <summary>The pistol's grip relative to the RightHand bone: position (metres) and Euler angles (degrees).</summary>
    public float[] FpGripPos = { 0f, 0.04f, 0.03f }, FpGripEuler = { 0f, 90f, 90f };
    /// <summary>Where the sight sits on screen at the hip, camera space (x right, y up), metres at the sight's depth.</summary>
    public float[] FpHipSight = { 0.12f, -0.11f };
    /// <summary>Share of WeaponFeel's gun rotation (recoil, sway) applied to the whole arms rig (it pivots at the eye).</summary>
    public float FpRecoilRot = 0.35f;
    /// <summary>Hold the aim pose at the hip too (third-person pistol idles hold the gun out of view).</summary>
    public bool FpHipUsesAim = true;
    /// <summary>Gun-only view model (Resources/Art/&lt;FpGun&gt;, same Slide / Mag / Muzzle / Sight / Eject parts as FP_Pistol,
    /// but without the baked v1 hands and sleeves) and its scale. Missing: a plain primitive gun.</summary>
    public string FpGun = "FP_Gun"; public float FpGunScale = 1f;

    // ---- eye height (PlayerMotor; art bible C section 1) ----
    /// <summary>Standing / crouched eye height while rigged characters are on (0 = keep SnowConfig's).</summary>
    public float EyeHeight = 1.65f, CrouchEyeHeight = 1.05f;

    // ---- gameplay poses ----
    /// <summary>A walking pedestrian the player aims the pistol at (within range and cone) puts their hands up and stops,
    /// for linger seconds after the aim leaves them. Cops hold the aim pose this long after each shot.</summary>
    public float HoldUpRangeM = 12f, HoldUpConeDeg = 9f, HoldUpLingerSec = 1.5f, CopAimHoldSec = 0.8f;

    public bool Empty => Civilians.Count == 0 && Cops.Count == 0 && Cast.Count == 0;

    public static CharacterCatalog Parse(string json)
    {
      var c = new CharacterCatalog();
      var root = json == null ? null : JsonReader.ParseOrNull(json);
      if (root == null || !root.IsObject) return c;
      c.Root = root["root"].AsString(c.Root);
      c.Controller = root["controller"].AsString(c.Controller);
      c.WalkSpeed = root["walkSpeed"].AsFloat(c.WalkSpeed);
      c.RunSpeed = root["runSpeed"].AsFloat(c.RunSpeed);
      c.CullScreenHeight = root["cullScreenHeight"].AsFloat(c.CullScreenHeight);
      Strings(root["civilians"], c.Civilians);
      Strings(root["cops"], c.Cops);
      var cast = root["cast"];
      for (int i = 0; i < cast.Count; i++)
      {
        string id = cast.ValueAt(i).AsString();
        if (!string.IsNullOrEmpty(id) && cast.KeyAt(i) != null) c.Cast[cast.KeyAt(i).ToLowerInvariant()] = id;
      }
      var tints = root["tints"];
      for (int i = 0; i < tints.Count; i++)
      {
        var set = tints.ValueAt(i); var map = new Dictionary<string, string>();
        for (int k = 0; k < set.Count; k++)
        {
          string hex = set.ValueAt(k).AsString();
          if (set.KeyAt(k) != null && IsHex(hex)) map[set.KeyAt(k).ToLowerInvariant()] = hex;
        }
        if (tints.KeyAt(i) != null && map.Count > 0) c.Tints[tints.KeyAt(i).ToLowerInvariant()] = map;
      }
      var src = root["sources"];
      for (int i = 0; i < src.Count; i++)
      {
        string v = src.ValueAt(i).AsString();
        if (!string.IsNullOrEmpty(v) && src.KeyAt(i) != null) c.Sources[src.KeyAt(i).ToLowerInvariant()] = v;
      }
      var gm = root["garmentMeans"];
      for (int i = 0; i < gm.Count; i++)
      {
        string v = gm.ValueAt(i).AsString();
        if (gm.KeyAt(i) != null && IsHex(v)) c.GarmentMeans[gm.KeyAt(i).ToLowerInvariant()] = v;
      }
      c.Player = root["player"].AsString(c.Player) ?? "";
      c.FpController = root["fpController"].AsString(c.FpController);
      var fp = root["firstPerson"];
      Floats(fp["eye"], c.FpEye); Floats(fp["gripPos"], c.FpGripPos); Floats(fp["gripEuler"], c.FpGripEuler);
      Floats(fp["hipSight"], c.FpHipSight);
      c.FpRecoilRot = Clamp(fp["recoilRot"].AsFloat(c.FpRecoilRot), 0f, 1f);
      c.FpHipUsesAim = fp["hipUsesAim"].AsBool(c.FpHipUsesAim);
      c.FpGun = fp["gun"].AsString(c.FpGun) ?? "";
      c.FpGunScale = Clamp(fp["gunScale"].AsFloat(c.FpGunScale), 0.1f, 5f);
      c.EyeHeight = root["eyeHeight"].AsFloat(c.EyeHeight);
      c.CrouchEyeHeight = root["crouchEyeHeight"].AsFloat(c.CrouchEyeHeight);
      var poses = root["poses"];
      c.HoldUpRangeM = Clamp(poses["holdUpRangeM"].AsFloat(c.HoldUpRangeM), 0f, 60f);
      c.HoldUpConeDeg = Clamp(poses["holdUpConeDeg"].AsFloat(c.HoldUpConeDeg), 0f, 45f);
      c.HoldUpLingerSec = Clamp(poses["holdUpLingerSec"].AsFloat(c.HoldUpLingerSec), 0f, 10f);
      c.CopAimHoldSec = Clamp(poses["copAimHoldSec"].AsFloat(c.CopAimHoldSec), 0f, 5f);
      return c;
    }

    static float Clamp(float v, float lo, float hi) => float.IsNaN(v) ? lo : v < lo ? lo : v > hi ? hi : v;

    /// <summary>Copies up to into.Length numbers from a JSON array; anything missing or not a number keeps its default.</summary>
    static void Floats(JsonNode arr, float[] into)
    {
      for (int i = 0; i < into.Length && i < arr.Count; i++) into[i] = arr[i].AsFloat(into[i]);
    }

    /// <summary>Standing (crouch false) or crouched eye height. Rigged people on and a sane catalog value: the catalog's,
    /// kept at least 0.1 m under the player's capsule top and above 0.5 m; otherwise the config value (old look).</summary>
    public float EyeFor(bool rigged, bool crouch, float configEye, float capsuleHeight)
    {
      float v = crouch ? CrouchEyeHeight : EyeHeight;
      if (!rigged || !(v > 0f)) return configEye;
      float top = capsuleHeight - 0.1f;
      return v > top ? top : v < 0.5f ? 0.5f : v;
    }

    /// <summary>True when target is within range of the eye and inside the cone (half-angle, degrees) around the unit
    /// aim direction (fx, fy, fz). Plain floats so the Runtime needs no conversions.</summary>
    public static bool InAimCone(float ex, float ey, float ez, float fx, float fy, float fz, float tx, float ty, float tz, float range, float coneDeg)
    {
      float dx = tx - ex, dy = ty - ey, dz = tz - ez;
      float d2 = dx * dx + dy * dy + dz * dz;
      if (!(range > 0f) || d2 > range * range || d2 < 1e-6f) return false;
      float along = dx * fx + dy * fy + dz * fz;
      if (along <= 0f) return false;
      double cos = Math.Cos(coneDeg * Math.PI / 180.0);
      return along * along >= cos * cos * d2;
    }

    static void Strings(JsonNode arr, List<string> into)
    {
      for (int i = 0; i < arr.Count; i++) { string s = arr[i].AsString(); if (!string.IsNullOrEmpty(s)) into.Add(s); }
    }

    static bool IsHex(string s)
    {
      if (s == null || (s.Length != 7 && s.Length != 9) || s[0] != '#') return false;
      for (int i = 1; i < s.Length; i++) { char ch = char.ToLowerInvariant(s[i]); if (!((ch >= '0' && ch <= '9') || (ch >= 'a' && ch <= 'f'))) return false; }
      return true;
    }

    /// <summary>Base colour that moves a garment's mean albedo onto the tint: per channel tint / mean, capped at maxGain,
    /// so folds and print keep their relative contrast and a dark garment (navy suit, black sweater) still reaches a light
    /// tint, which a plain multiply can't. linear: the project renders in linear colour space, so the ratio is taken on
    /// linear values and the result is returned in sRGB (what Material.SetColor expects); gamma: the ratio of the sRGB
    /// values. Components can exceed 1 (URP Lit does not clamp _BaseColor). False when either hex is invalid.</summary>
    public static bool MatchedTint(string tintHex, string meanHex, bool linear, float maxGain, out float r, out float g, out float b)
    {
      r = g = b = 1f;
      float tr, tg, tb, mr, mg, mb;
      if (!ParseRgb(tintHex, out tr, out tg, out tb) || !ParseRgb(meanHex, out mr, out mg, out mb)) return false;
      r = Gain(tr, mr, linear, maxGain); g = Gain(tg, mg, linear, maxGain); b = Gain(tb, mb, linear, maxGain);
      return true;
    }

    static float Gain(float t, float m, bool linear, float maxGain)
    {
      if (linear) { t = SrgbToLinear(t); m = SrgbToLinear(m); }
      float cap = maxGain > 0f ? maxGain : 1f;
      float k = m <= 1e-4f ? cap : t / m;
      if (k > cap) k = cap;
      return linear ? LinearToSrgb(k) : k;
    }

    static float SrgbToLinear(float c) => c <= 0.04045f ? c / 12.92f : (float)Math.Pow((c + 0.055f) / 1.055f, 2.4f);
    static float LinearToSrgb(float c) => c <= 0.0031308f ? c * 12.92f : 1.055f * (float)Math.Pow(c, 1f / 2.4f) - 0.055f;

    static bool ParseRgb(string hex, out float r, out float g, out float b)
    {
      r = g = b = 0f;
      if (!IsHex(hex)) return false;
      r = Convert.ToInt32(hex.Substring(1, 2), 16) / 255f;
      g = Convert.ToInt32(hex.Substring(3, 2), 16) / 255f;
      b = Convert.ToInt32(hex.Substring(5, 2), 16) / 255f;
      return true;
    }

    /// <summary>Cast if the name is in the cast map, cop for the cop look (name "cop" or a police hat), else civilian.</summary>
    public RigRole RoleOf(string name, bool policeHat)
    {
      string n = name == null ? "" : name.ToLowerInvariant();
      if (n.Length > 0 && Cast.ContainsKey(n)) return RigRole.Cast;
      return policeHat || n == "cop" ? RigRole.Cop : RigRole.Civilian;
    }

    /// <summary>Model ids to try, best first, into `into` (cleared). Cast: its own model, then (for a cop look) the cop pool.
    /// Cop / civilian: the pool entry for variant, then the rest of that pool in order, so a missing file falls through
    /// to the next one. variant is any int (a spawn counter); negative is fine.</summary>
    public void Candidates(string name, bool policeHat, int variant, List<string> into)
    {
      into.Clear();
      var role = RoleOf(name, policeHat);
      if (role == RigRole.Cast) into.Add(Cast[name.ToLowerInvariant()]);
      var pool = role == RigRole.Civilian ? Civilians : (role == RigRole.Cop || policeHat ? Cops : null);
      if (pool == null || pool.Count == 0) return;
      int start = ((variant % pool.Count) + pool.Count) % pool.Count;
      for (int i = 0; i < pool.Count; i++)
      {
        string id = pool[(start + i) % pool.Count];
        if (!into.Contains(id)) into.Add(id);
      }
    }

    /// <summary>Tint set for a person: the cast name's own set, else the role's ("cop" / "civilian"), else null.</summary>
    public Dictionary<string, string> TintFor(string name, bool policeHat)
    {
      string n = name == null ? "" : name.ToLowerInvariant();
      Dictionary<string, string> t;
      if (n.Length > 0 && Tints.TryGetValue(n, out t)) return t;
      var role = RoleOf(name, policeHat);
      if (role == RigRole.Cop || policeHat) return Tints.TryGetValue("cop", out t) ? t : null;
      if (role == RigRole.Civilian) return Tints.TryGetValue("civilian", out t) ? t : null;
      return null;
    }
  }
}
