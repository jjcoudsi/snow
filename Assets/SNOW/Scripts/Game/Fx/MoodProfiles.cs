// PROTOTYPE - NOT FOR PRODUCTION
// M1-21: the four mood VolumeProfiles, built in code at runtime (no .asset files: the editor is open and
// profiles are tuning, not content). Values follow art bible §8 (fight) and GAME_PLAN 11.4 (warm dim, never
// grey, never a red full-screen tint). Budget for a GTX 1660 at 1080p: colour adjustments, split toning and
// vignette only (all folded into URP's uber pass / grading LUT) plus low, quarter-res bloom. No SSR, DOF,
// motion blur, SSAO, film grain or chromatic aberration.
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Snow.Game
{
  public static class MoodProfiles
  {
    // Shadows tint (art bible §8: #2a2550 at 30%): split toning is neutral at mid grey.
    static Color SplitShadows(string hex, float amount) => Color.Lerp(new Color(0.5f, 0.5f, 0.5f), Shapes.Hex(hex), amount);

    static VolumeProfile New(string name)
    {
      var p = ScriptableObject.CreateInstance<VolumeProfile>();
      p.name = name;
      p.hideFlags = HideFlags.DontSave;
      return p;
    }

    static void Grade(VolumeProfile p, float exposure, float contrast, float saturation, Color filter)
    {
      var ca = p.Add<ColorAdjustments>(false);
      ca.postExposure.Override(exposure);
      ca.contrast.Override(contrast);
      ca.saturation.Override(saturation);
      ca.colorFilter.Override(filter);
    }

    static void Vignette(VolumeProfile p, float intensity, string hex, float smoothness)
    {
      var v = p.Add<Vignette>(false);
      v.intensity.Override(intensity);
      v.color.Override(Shapes.Hex(hex));
      v.smoothness.Override(smoothness);
      v.rounded.Override(false);
    }

    static void Split(VolumeProfile p, Color shadows)
    {
      var s = p.Add<SplitToning>(false);
      s.shadows.Override(shadows);
      s.highlights.Override(new Color(0.5f, 0.5f, 0.5f));
      s.balance.Override(0f);
    }

    static void Glow(VolumeProfile p, float intensity)
    {
      var b = p.Add<Bloom>(false);
      b.intensity.Override(intensity);
      b.threshold.Override(1.0f);
      b.scatter.Override(0.55f);
      b.highQualityFiltering.Override(false);
      b.downscale.Override(BloomDownscaleMode.Quarter);
      b.maxIterations.Override(4);
    }

    /// <summary>Roam baseline (weight 1, lowest priority): sunny, saturated. Sets every parameter the others touch.</summary>
    public static VolumeProfile Calm()
    {
      var p = New("Mood.Calm");
      Grade(p, 0f, 5f, 10f, Color.white);
      Vignette(p, 0f, "#1a0f14", 0.4f);
      Split(p, new Color(0.5f, 0.5f, 0.5f));
      Glow(p, 0.15f);
      return p;
    }

    /// <summary>Warm dim night: a touch darker and warmer, slight vignette, lamps and emissives bloom a little more.
    /// Exposure stays shallow so cops (the only dark-on-dark figures) still read against walls.</summary>
    public static VolumeProfile Night()
    {
      var p = New("Mood.Night");
      Grade(p, -0.25f, 8f, 0f, Shapes.Hex("#ffe6cc"));
      Vignette(p, 0.18f, "#1a0f14", 0.45f);
      Split(p, SplitShadows("#2a2550", 0.15f));
      Glow(p, 0.35f);
      return p;
    }

    /// <summary>Fight / stars at full weight: art bible §8 targets (-0.4 EV, sat -20, contrast +20, vignette 0.32).</summary>
    public static VolumeProfile Threat()
    {
      var p = New("Mood.Threat");
      Grade(p, -0.4f, 20f, -20f, Shapes.Hex("#fff0e6"));
      Vignette(p, 0.32f, "#1a0f14", 0.4f);
      Split(p, SplitShadows("#2a2550", 0.30f));
      return p;
    }

    /// <summary>Hiding (grey stars): cooler and quieter, tighter vignette. Still pastel: saturation never below -25.</summary>
    public static VolumeProfile Hiding()
    {
      var p = New("Mood.Hiding");
      Grade(p, -0.15f, 10f, -25f, Shapes.Hex("#dfe8ff"));
      Vignette(p, 0.38f, "#10141f", 0.5f);
      Split(p, SplitShadows("#2a2550", 0.35f));
      return p;
    }
  }
}
