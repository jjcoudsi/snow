// PROTOTYPE - NOT FOR PRODUCTION
// M1-21: mood + night. Reads the Sim (stars, suspicion, hiding, the clock) and the player's last shot, and
// blends four global post volumes plus the sun/ambient/sky colours. Nothing here decides game rules.
//   Threat weight (GAME_PLAN 11.4): roam 0, suspicion up to 0.25, ★1 0.40, ★2 0.70, ★3 or a shot in the
//   last 8 s 1.00. In over 1.2 s; out over 4 s (a shot holds 1.0 for 8 s, then falls over 4 s).
//   Hiding (grey stars): cool, quieter. Night: warm dim, never grey, readable.
// Every weight moves at a capped rate (no snaps, even across sleep or a new run). Zero allocation per
// frame: struct maths, compare-before-set on volume weights. Runs in LateUpdate so it lands after
// WorldView.Tick, whose sun/ambient/sky writes it supersedes. Hook (SnowGame.Awake, after the camera):
//   (_x.Mood = gameObject.AddComponent<MoodDirector>()).Init(_x);
// Cop shots: CopDirector.CopFire calls _x.Mood.NotifyShot().
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Snow.Game
{
  using Snow.Sim;
  using Snow.Sim.Police;

  public sealed class MoodDirector : MonoBehaviour
  {
    const float InPerSec = 1f / 1.2f;
    const float OutPerSec = 1f / 4f;
    const float ShotHoldSec = 8f;
    const float NightPerSec = 1f / 3f;   // only bites when the clock jumps (sleep, new day); the ramp itself is hours long
    const float HideInPerSec = 1f / 1.2f;
    const float HideOutPerSec = 1f / 1.2f; // re-sighted: the hide look leaves as fast as the threat returns

    // lighting targets (art bible §8, GAME_PLAN 11.4); sun intensities are in WorldView's scale (day 1.25)
    static readonly Color SunDay = new Color(1f, 0.949f, 0.839f);     // #fff2d6
    static readonly Color SunGolden = new Color(1f, 0.82f, 0.62f);
    static readonly Color SunWarm = new Color(1f, 0.725f, 0.541f);    // #ffb98a
    static readonly Color SkyAmbDay = new Color(0.624f, 0.769f, 0.91f); // #9fc4e8 (art bible §8 roam)
    static readonly Color SkyAmbDim = new Color(0.478f, 0.561f, 0.69f); // #7a8fb0
    static readonly Color EqDay = new Color(0.91f, 0.863f, 0.769f);   // #e8dcc4
    static readonly Color EqNight = new Color(0.66f, 0.56f, 0.5f);    // warm floor: night shadows stay readable
    static readonly Color GroundDay = new Color(0.722f, 0.608f, 0.447f); // #b89b72
    static readonly Color GroundNight = new Color(0.42f, 0.36f, 0.32f);
    static readonly Color BgDay = new Color(0.56f, 0.83f, 1f);
    static readonly Color BgDusk = new Color(0.98f, 0.72f, 0.58f);
    static readonly Color BgNight = new Color(0.20f, 0.23f, 0.36f);
    const float SunIDay = 1.25f, SunINight = 0.55f, SunFightScale = 0.75f;

    GameContext _x;
    Volume _calm, _night, _threat, _hiding;
    VolumeProfile _pCalm, _pNight, _pThreat, _pHiding;
    readonly SirenRig _siren = new SirenRig();
    float _wThreat, _wNight, _wHide, _wGolden, _t;
    float _copSinceShot = 99f;
    bool _ready;

    /// <summary>Settings "reduce flashing": sirens hold steady (set by the settings owner).</summary>
    public bool ReduceFlashing;

    /// <summary>A cop fired (CopDirector.CopFire): counts toward the 8 s shot hold like the player's shots.</summary>
    public void NotifyShot() { _copSinceShot = 0f; }

    /// <summary>Shared siren materials for light bars (red, blue).</summary>
    public Material SirenRed => _siren.RedMat;
    public Material SirenBlue => _siren.BlueMat;

    /// <summary>Current blended weights 0..1 (debug/HUD).</summary>
    public float ThreatWeight => _wThreat;
    public float NightWeight => _wNight;
    public float HideWeight => _wHide;

    public void Init(GameContext ctx)
    {
      _x = ctx;
      if (_x.Cam != null)
      {
        var data = _x.Cam.GetUniversalAdditionalCameraData();
        if (data != null)
        {
          data.renderPostProcessing = true;
          data.antialiasing = AntialiasingMode.None;
          data.stopNaN = false;
          data.dithering = false;
          data.volumeLayerMask |= 1 << gameObject.layer;
          data.volumeTrigger = _x.Cam.transform;
        }
      }
      _pCalm = MoodProfiles.Calm(); _pNight = MoodProfiles.Night();
      _pThreat = MoodProfiles.Threat(); _pHiding = MoodProfiles.Hiding();
      _calm = AddVolume("Mood Calm", _pCalm, 0, 1f);
      _night = AddVolume("Mood Night", _pNight, 1, 0f);
      _threat = AddVolume("Mood Threat", _pThreat, 2, 0f);
      _hiding = AddVolume("Mood Hiding", _pHiding, 3, 0f);
      _siren.Init(transform);
      // start at the current hour so the first frame of a session is not a fade from noon
      if (_x.Sim != null && _x.Sim.State != null) { _wNight = NightTarget(_x.Sim.HourOfDay); _wGolden = GoldenTarget(_x.Sim.HourOfDay); }
      _ready = true;
    }

    Volume AddVolume(string name, VolumeProfile p, int priority, float weight)
    {
      var go = new GameObject(name);
      go.transform.SetParent(transform, false);
      go.layer = gameObject.layer;
      var v = go.AddComponent<Volume>();
      v.isGlobal = true;
      v.priority = priority;
      v.weight = weight;
      v.sharedProfile = p; // never .profile: that clones
      return v;
    }

    /// <summary>0 by day, 1 at night: up 18:00-21:00, down 04:30-06:30 (the day resets at 06:00).</summary>
    public static float NightTarget(float hour)
    {
      float up = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(18f, 21f, hour));
      float down = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(4.5f, 6.5f, hour));
      return hour >= 12f ? up : down;
    }

    /// <summary>Golden-hour warmth: up 16:00-19:00, 0 before noon.</summary>
    public static float GoldenTarget(float hour) =>
      hour >= 12f ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(16f, 19f, hour)) : 0f;

    /// <summary>Threat weight from stars, suspicion and the last shot (GAME_PLAN 11.4).</summary>
    public static float ThreatTarget(int stars, float suspicion01, float sinceShot)
    {
      if (stars >= 3 || sinceShot < ShotHoldSec) return 1f;
      if (stars == 2) return 0.70f;
      if (stars == 1) return 0.40f;
      return 0.25f * Mathf.Clamp01(suspicion01);
    }

    static float Approach(float cur, float target, float up, float down, float dt) =>
      Mathf.MoveTowards(cur, target, (target > cur ? up : down) * dt);

    static float Ease(float w) => w * w * (3f - 2f * w);

    static void SetWeight(Volume v, float w) { if (!Mathf.Approximately(v.weight, w)) v.weight = w; }

    void LateUpdate()
    {
      if (!_ready || _x == null) return;
      var sim = _x.Sim;
      if (sim == null || sim.State == null) return;
      float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
      _t += dt;

      PoliceState police = sim.Police;
      int stars = sim.Law != null ? police.Stars(sim.Law.Tuning) : (police.Wanted ? 1 : 0);
      _copSinceShot = Mathf.Min(_copSinceShot + dt, 99f);
      float sinceShot = Mathf.Min(_x.Feel != null ? _x.Feel.SinceShot : 99f, _copSinceShot);
      bool hiding = police.Searching || (police.Wanted && police.StarLevel == 0 && police.LostT > 0.5f);
      float hour = sim.HourOfDay;

      _wThreat = Approach(_wThreat, ThreatTarget(stars, sim.Suspicion01, sinceShot), InPerSec, OutPerSec, dt);
      _wHide = Approach(_wHide, hiding ? 1f : 0f, HideInPerSec, HideOutPerSec, dt);
      _wNight = Approach(_wNight, NightTarget(hour), NightPerSec, NightPerSec, dt);
      _wGolden = Approach(_wGolden, GoldenTarget(hour), NightPerSec, NightPerSec, dt);

      float threat = Ease(_wThreat), hide = Ease(_wHide), night = _wNight;
      SetWeight(_threat, threat);
      SetWeight(_hiding, hide);
      SetWeight(_night, night);

      ApplyLighting(_wGolden, threat, night, hide);
      TickSiren(stars, police, dt);
    }

    void ApplyLighting(float golden, float threat, float night, float hide)
    {
      float dim = Mathf.Max(threat, hide * 0.6f);

      var sun = RenderSettings.sun;
      if (sun != null)
      {
        Color c = Color.Lerp(SunDay, SunGolden, golden);
        c = Color.Lerp(c, SunWarm, Mathf.Max(night * 0.8f, dim));
        float i = Mathf.Lerp(Mathf.Lerp(SunIDay, SunIDay * 0.85f, golden), SunINight, night);
        i *= Mathf.Lerp(1f, SunFightScale, dim);
        sun.color = c;
        sun.intensity = i;
      }

      RenderSettings.ambientSkyColor = Color.Lerp(Color.Lerp(SkyAmbDay, SkyAmbDim, night * 0.8f), SkyAmbDim, dim);
      RenderSettings.ambientEquatorColor = Color.Lerp(Color.Lerp(EqDay, EqNight, night), EqNight, dim * 0.5f);
      RenderSettings.ambientGroundColor = Color.Lerp(GroundDay, GroundNight, Mathf.Max(night, dim * 0.5f));

      Color bg = Color.Lerp(BgDay, BgDusk, golden * 0.6f);
      bg = Color.Lerp(bg, BgNight, night);
      bg = Color.Lerp(bg, SkyAmbDim, dim * 0.4f);
      if (_x.Cam != null) _x.Cam.backgroundColor = bg;
      RenderSettings.fogColor = bg;
    }

    void TickSiren(int stars, PoliceState police, float dt)
    {
      // sirens from ★2 (M1-19 table): the nearest chasing or raiding cop is the source
      Vector3 player = _x.Motor != null ? _x.Motor.Pos : Vector3.zero;
      bool active = false; Vector3 src = player; float best = float.MaxValue;
      if (stars >= 2)
      {
        var cops = police.Cops;
        for (int i = 0; i < cops.Count; i++)
        {
          var c = cops[i];
          if (c.Mode != CopMode.Hostile && c.Mode != CopMode.Raid) continue;
          Vector3 p = GameContext.ToUnity(c.Pos);
          float d = (p - player).sqrMagnitude;
          if (d < best) { best = d; src = p; active = true; }
        }
      }
      _siren.Tick(active, src, player, _t, dt, ReduceFlashing);
    }

    void OnDestroy()
    {
      _siren.Dispose();
      DestroyProfile(_pCalm); DestroyProfile(_pNight); DestroyProfile(_pThreat); DestroyProfile(_pHiding);
      _pCalm = _pNight = _pThreat = _pHiding = null;
    }

    /// <summary>Profiles made in code own their VolumeComponents as loose ScriptableObjects: destroy both.</summary>
    static void DestroyProfile(VolumeProfile p)
    {
      if (p == null) return;
      var list = p.components;
      for (int i = 0; i < list.Count; i++) if (list[i] != null) Destroy(list[i]);
      list.Clear();
      Destroy(p);
    }
  }
}
