// PROTOTYPE - NOT FOR PRODUCTION
// Code-made ambience beds (GAME_PLAN 11.3: beach, north strip, centre, night crickets). 20 s mono loops at
// 22.05 kHz. Continuous layers are crossfaded to loop; events (cars, birds, crickets) wrap around the loop
// end. LFOs use whole cycles per loop. Pure math, no Unity API: runs on a worker thread.
using System;
using static Snow.AudioDsp;

namespace Snow
{
  internal static class AmbienceSynth
  {
    public const int AR = 22050, LEN = AR * 20, BEDS = 4;
    public const int BEACH = 0, NORTH = 1, CENTRE = 2, NIGHT = 3;
    const int XF = AR / 2;   // loop crossfade

    public static float[] Render(int bed)
    {
      float[] d;
      switch (bed)
      {
        case BEACH: d = Beach(); break;
        case NORTH: d = North(); break;
        case CENTRE: d = Centre(); break;
        default: d = Night(); break;
      }
      Normalize(d, 0.9f);
      return d;
    }

    static float OnePole(float fc) { return 1f - (float)Math.Exp(-2.0 * Math.PI * fc / AR); }

    static void W(float[] d, int j, float v) { j %= LEN; if (j < 0) j += LEN; d[j] += v; }

    /// <summary>Surf wash: noise low-passed 300-1800 Hz following a 10 s swell (plus a 6.7 s cross-swell), crest hiss, light wind.</summary>
    static float[] Beach()
    {
      uint s = Seed(9100u);
      var d = new float[LEN + XF];
      float lp = 0f, wind = 0f, hissLp = 0f;
      float cw = OnePole(250f);
      for (int i = 0; i < d.Length; i++)
      {
        float t = i / (float)AR;
        float sw = 0.55f + 0.45f * (float)Math.Sin(TWO_PI * t / 10f - Math.PI / 2) + 0.2f * (float)Math.Sin(TWO_PI * t * 3f / 20f);
        if (sw < 0f) sw = 0f;
        float n = N(ref s);
        lp += (n - lp) * OnePole(300f + 1500f * Math.Min(1f, sw));
        hissLp += (n - hissLp) * 0.5f;
        float hiss = (n - hissLp) * Math.Max(0f, sw - 0.75f) * 2f;
        wind += (N(ref s) - wind) * cw;
        d[i] = lp * sw * sw * 1.4f + hiss * 0.25f + wind * (0.6f + 0.2f * (float)Math.Sin(TWO_PI * t / 20f));
      }
      return MakeLoop(d, LEN);
    }

    /// <summary>Road hum and distant traffic: low rumble plus five deterministic car pass-bys.</summary>
    static float[] North()
    {
      uint s = Seed(9200u);
      var d = new float[LEN + XF];
      float lp = 0f, c = OnePole(120f);
      for (int i = 0; i < d.Length; i++)
      {
        float t = i / (float)AR;
        lp += (N(ref s) - lp) * c;
        d[i] = lp * 2.5f + (float)Math.Sin(TWO_PI * 55f * t) * 0.02f;
      }
      d = MakeLoop(d, LEN);
      float[] at = { 1.5f, 5.2f, 9.0f, 13.4f, 17.1f };
      for (int k = 0; k < at.Length; k++)
      {
        var bp = new BQ(); bp.SetR(2, 450f + k * 40f, 1f, AR);
        float ph = 0f, dur = 4f, amp = 0.5f + 0.1f * (k % 3);
        int s0 = (int)(at[k] * AR), n = (int)(dur * AR);
        for (int i = 0; i < n; i++)
        {
          float u = i / (float)n;
          float env = (float)Math.Sin(Math.PI * u); env *= env;
          float f = 85f * (1.06f - 0.12f * u);                          // slight doppler drop
          ph += f / AR; if (ph >= 1f) ph -= 1f;
          float engine = (2f * ph - 1f) * 0.15f;
          W(d, s0 + i, (bp.Run(N(ref s)) * 1.2f + engine) * env * amp);
        }
      }
      return d;
    }

    /// <summary>Park air, fountain spray and bird chirp groups.</summary>
    static float[] Centre()
    {
      uint s = Seed(9300u);
      var d = new float[LEN + XF];
      float lp = 0f, c = OnePole(800f);
      var spray = new BQ(); spray.SetR(2, 3000f, 0.7f, AR);
      for (int i = 0; i < d.Length; i++)
      {
        float t = i / (float)AR;
        lp += (N(ref s) - lp) * c;
        float rustle = 0.7f + 0.3f * (float)Math.Sin(TWO_PI * t / 5f);
        d[i] = lp * 0.5f * rustle + spray.Run(N(ref s)) * 0.12f;
      }
      d = MakeLoop(d, LEN);
      for (int g = 0; g < 14; g++)
      {
        float t0 = g * (20f / 14f) + (N(ref s) * 0.5f + 0.5f) * 0.8f;
        int chirps = 2 + (int)((N(ref s) * 0.5f + 0.5f) * 4f);
        float f0 = 2500f + (N(ref s) * 0.5f + 0.5f) * 1500f, amp = 0.3f + (N(ref s) * 0.5f + 0.5f) * 0.25f;
        bool upward = N(ref s) > 0f;
        for (int k = 0; k < chirps; k++)
        {
          float dur = 0.07f + (N(ref s) * 0.5f + 0.5f) * 0.05f;
          int s0 = (int)(t0 * AR), n = (int)(dur * AR);
          float ph = 0f, f1 = f0 * (upward ? 1.4f : 0.75f);
          for (int i = 0; i < n; i++)
          {
            float u = i / (float)n;
            float f = f0 + (f1 - f0) * u;
            ph += f / AR; if (ph >= 1f) ph -= 1f;
            W(d, s0 + i, (float)Math.Sin(TWO_PI * ph) * (float)Math.Sin(Math.PI * u) * amp);
          }
          t0 += dur + 0.05f + (N(ref s) * 0.5f + 0.5f) * 0.05f;
        }
      }
      return d;
    }

    /// <summary>Night: soft air plus three crickets (4.3/4.7/5.1 kHz), 3-pulse chirps at their own rates.</summary>
    static float[] Night()
    {
      uint s = Seed(9400u);
      var d = new float[LEN + XF];
      float lp = 0f, c = OnePole(400f);
      for (int i = 0; i < d.Length; i++) { lp += (N(ref s) - lp) * c; d[i] = lp * 0.5f; }
      d = MakeLoop(d, LEN);
      float[] freq = { 4300f, 4700f, 5100f }, period = { 0.55f, 0.62f, 0.71f }, amp = { 0.3f, 0.22f, 0.15f }, start = { 0f, 0.2f, 0.37f };
      int pulse = (int)(0.025f * AR), gap = (int)(0.015f * AR);
      for (int k = 0; k < 3; k++)
        for (float t = start[k]; t < 20f; t += period[k])
        {
          int s0 = (int)(t * AR);
          for (int p = 0; p < 3; p++)
            for (int i = 0; i < pulse; i++)
            {
              float u = i / (float)pulse;
              float env = (float)Math.Sin(Math.PI * u);
              W(d, s0 + p * (pulse + gap) + i, (float)Math.Sin(TWO_PI * freq[k] * i / AR) * env * amp[k]);
            }
        }
      return d;
    }
  }
}
