// PROTOTYPE - NOT FOR PRODUCTION
// M1-21: sirens. Two shared emissive materials (red, blue) that any light bar can use, plus ONE pooled point
// light that sits near the player on the side of the nearest siren source, alternating at 2 Hz. With
// "reduce flashing" on, both materials and the light hold steady (no alternation at all). Materials are
// created in code from Shapes' lit material (no .mat files). Zero allocation per frame: cached property id,
// compare-before-set, the light is disabled when the siren weight is zero.
using UnityEngine;

namespace Snow.Game
{
  public sealed class SirenRig
  {
    const float Hz = 2f;
    const float Emission = 4f;         // HDR emission at full on (bloom threshold is 1.0)
    const float SteadyEmission = 2.2f; // reduce flashing: both on, steady
    const float LightIntensity = 3f;
    const float LightRange = 14f;
    const float LightOffset = 6f;      // max metres from the player toward the source
    const float FadePerSec = 2f;       // siren weight in/out over 0.5 s

    static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
    static readonly Color Red = new Color(1f, 0.23f, 0.29f);
    static readonly Color Blue = new Color(0.23f, 0.48f, 1f);

    public Material RedMat { get; private set; }
    public Material BlueMat { get; private set; }

    Light _light;
    float _w;
    float _lastRed = -1f, _lastBlue = -1f;

    public void Init(Transform parent)
    {
      RedMat = Make(Shapes.Mat("#ff3b4a", 0.5f, 0f, "#ff3b4a", 1f), "Siren.Red");
      BlueMat = Make(Shapes.Mat("#3b7bff", 0.5f, 0f, "#3b7bff", 1f), "Siren.Blue");
      var go = new GameObject("Siren Light (pooled)");
      go.transform.SetParent(parent, false);
      _light = go.AddComponent<Light>();
      _light.type = LightType.Point;
      _light.range = LightRange;
      _light.intensity = 0f;
      _light.shadows = LightShadows.None;
      _light.enabled = false;
      SetEmission(0f, 0f);
    }

    static Material Make(Material src, string name)
    {
      // a private copy: these two are animated, so they must not be Shapes' cached shared material
      var m = new Material(src) { name = name, hideFlags = HideFlags.DontSave };
      m.EnableKeyword("_EMISSION");
      m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
      return m;
    }

    /// <summary>active: a siren is running; source: where it is; player: the listener's feet; t: unscaled seconds.</summary>
    public void Tick(bool active, Vector3 source, Vector3 player, float t, float dt, bool reduceFlashing)
    {
      _w = Mathf.MoveTowards(_w, active ? 1f : 0f, FadePerSec * dt);
      float red, blue;
      if (reduceFlashing) { red = blue = 0.5f; }
      else
      {
        // smooth alternation (cos^2), red then blue, 2 cycles a second: no hard on/off edges
        float c = Mathf.Cos(t * Hz * Mathf.PI);
        red = c * c; blue = 1f - red;
      }

      float e = reduceFlashing ? SteadyEmission * 2f : Emission;
      SetEmission(red * e * _w, blue * e * _w);

      bool on = _w > 0.001f;
      if (_light.enabled != on) _light.enabled = on;
      if (!on) return;
      Vector3 d = source - player; d.y = 0f;
      float m = d.magnitude;
      Vector3 p = player + (m > 0.01f ? d * (Mathf.Min(m, LightOffset) / m) : Vector3.zero);
      p.y = player.y + 2.5f;
      _light.transform.position = p;
      _light.color = reduceFlashing ? Color.Lerp(Red, Blue, 0.5f) : Color.Lerp(Red, Blue, blue);
      _light.intensity = LightIntensity * _w * (reduceFlashing ? 0.6f : 1f);
    }

    void SetEmission(float red, float blue)
    {
      if (!Mathf.Approximately(red, _lastRed)) { _lastRed = red; RedMat.SetColor(EmissionId, Red * red); }
      if (!Mathf.Approximately(blue, _lastBlue)) { _lastBlue = blue; BlueMat.SetColor(EmissionId, Blue * blue); }
    }

    public void Dispose()
    {
      if (RedMat != null) Object.Destroy(RedMat);
      if (BlueMat != null) Object.Destroy(BlueMat);
      RedMat = BlueMat = null;
    }
  }
}
