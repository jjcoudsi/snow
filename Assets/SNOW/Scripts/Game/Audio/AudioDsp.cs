// PROTOTYPE - NOT FOR PRODUCTION
// Shared DSP helpers for Sfx, MusicSynth and AmbienceSynth. Pure math (System.Math only), safe on worker threads.
using System;

namespace Snow
{
  internal static class AudioDsp
  {
    public const int RATE = 44100;
    public const float TWO_PI = (float)(Math.PI * 2.0);

    /// <summary>RBJ biquad. type 0 low-pass, 1 high-pass, 2 band-pass (constant peak). Keeps state.</summary>
    public struct BQ
    {
      float b0, b1, b2, a1, a2, x1, x2, y1, y2;

      /// <summary>Coefficients at 44.1 kHz.</summary>
      public void Set(int type, float f, float q) { SetR(type, f, q, RATE); }

      /// <summary>Coefficients at a given sample rate.</summary>
      public void SetR(int type, float f, float q, int rate)
      {
        f = Math.Max(20f, Math.Min(f, rate * 0.45f));
        float w = TWO_PI * f / rate, cs = (float)Math.Cos(w), al = (float)Math.Sin(w) / (2f * q), a0 = 1f + al;
        if (type == 0) { b0 = (1f - cs) * 0.5f / a0; b1 = (1f - cs) / a0; b2 = b0; }
        else if (type == 1) { b0 = (1f + cs) * 0.5f / a0; b1 = -(1f + cs) / a0; b2 = b0; }
        else { b0 = al / a0; b1 = 0f; b2 = -al / a0; }
        a1 = -2f * cs / a0; a2 = (1f - al) / a0;
      }

      public float Run(float x)
      {
        float y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
        x2 = x1; x1 = x; y2 = y1; y1 = y;
        return y;
      }
    }

    /// <summary>Hash a seed into a well-mixed odd state for N().</summary>
    public static uint Seed(uint x) { x ^= 0x9E3779B9u; x *= 2654435761u; x ^= x >> 15; return x | 1u; }

    /// <summary>Deterministic white noise in [-1, 1) (LCG). Cosmetic only, never gameplay.</summary>
    public static float N(ref uint s) { s = s * 1664525u + 1013904223u; return (s >> 8) / 16777216f * 2f - 1f; }

    public static float Db(float db) { return (float)Math.Pow(10.0, db / 20.0); }

    public static void Normalize(float[] d, float peak)
    {
      float m = 0f;
      for (int i = 0; i < d.Length; i++) { float a = Math.Abs(d[i]); if (a > m) m = a; }
      if (m < 1e-6f) return;
      float g = peak / m;
      for (int i = 0; i < d.Length; i++) d[i] *= g;
    }

    /// <summary>Crossfades the extra tail (src.Length - n samples) into the head so the n-sample result loops seamlessly.</summary>
    public static float[] MakeLoop(float[] src, int n)
    {
      int x = src.Length - n;
      var o = new float[n];
      Array.Copy(src, o, n);
      for (int i = 0; i < x; i++) { float w = i / (float)x; o[i] = src[i] * w + src[n + i] * (1f - w); }
      return o;
    }
  }
}
