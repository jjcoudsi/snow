// PROTOTYPE - NOT FOR PRODUCTION
// Master brickwall peak limiter for the code mixer (runs on the audio thread via SnowLimiter).
// Instant attack, smooth release: output never exceeds the ceiling. Allocation-free; NaN/Inf become silence.
using System;

namespace Snow
{
  internal sealed class PeakLimiter
  {
    float ceil = 0.871f;   // -1.2 dBFS
    float rel = 0.0003f;
    float gain = 1f;

    /// <summary>Lowest gain since the last read, for metering (1 = no reduction).</summary>
    public float MinGain = 1f;

    public void Setup(int sampleRate, float ceilingDb = -1.2f, float releaseS = 0.08f)
    {
      if (sampleRate <= 0) sampleRate = 48000;
      ceil = AudioDsp.Db(ceilingDb);
      rel = 1f - (float)Math.Exp(-1.0 / (releaseS * sampleRate));
      gain = 1f;
    }

    /// <summary>Limits interleaved samples in place.</summary>
    public void Process(float[] data, int channels)
    {
      if (channels < 1) channels = 1;
      float g = gain, mg = MinGain;
      for (int i = 0; i + channels <= data.Length; i += channels)
      {
        float pk = 0f;
        for (int c = 0; c < channels; c++)
        {
          float x = data[i + c];
          if (float.IsNaN(x) || float.IsInfinity(x)) { data[i + c] = 0f; continue; }
          float a = x < 0f ? -x : x;
          if (a > pk) pk = a;
        }
        float target = pk > ceil ? ceil / pk : 1f;
        if (target < g) g = target; else g += (target - g) * rel;
        if (g < mg) mg = g;
        for (int c = 0; c < channels; c++) data[i + c] *= g;
      }
      gain = g;
      MinGain = mg;
    }
  }
}
