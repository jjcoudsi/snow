// PROTOTYPE - NOT FOR PRODUCTION
// Code-made music stems for SNOW (M1-19). Pure math, no Unity API: runs on a worker thread.
// Played and mixed by MusicDirector. Self-made .ogg stems can replace these later with no system change.
using System;
using static Snow.AudioDsp;

namespace Snow
{
  /// <summary>
  /// Code-made surf-pop stems: 120 BPM, E, 8 bars (16 s) at 32 kHz mono. Roam stems use I-bVII-IV-I (E D A E),
  /// chase/known stems the minor Em C D B; the tension stem is an E pedal so it sits over both.
  /// Notes ring past the loop end wrap to the start, so every stem loops seamlessly.
  /// </summary>
  internal static class MusicSynth
  {
    public const int MR = 32000, L = 512000, STEMS = 11, LICK = 11, COUNT = 12, LICK_LEN = 80000;
    public const double BEAT = 0.5, BAR = 2.0;
    const float BT = 0.5f, BR = 2f;

    static readonly float[] SINT = MakeSin();
    static readonly int[][] MAJ = { new[] { 64, 68, 71 }, new[] { 62, 66, 69 }, new[] { 61, 64, 69 }, new[] { 64, 68, 71 } };
    static readonly int[][] MIN = { new[] { 64, 67, 71 }, new[] { 60, 64, 67 }, new[] { 62, 66, 69 }, new[] { 63, 66, 71 } };
    static readonly int[] MAJ_ROOT = { 52, 50, 45, 52 }, MIN_ROOT = { 52, 48, 50, 47 };
    // Lead (S4), bars 1-4: the Snowcap jingle B-E-G#-B and answers. { start beat, length beats, midi }
    static readonly float[][] LEAD =
    {
      new[] { 0f, 0.5f, 71 }, new[] { 0.5f, 0.5f, 76 }, new[] { 1f, 0.5f, 80 }, new[] { 1.5f, 1.5f, 83 }, new[] { 3f, 0.5f, 80 }, new[] { 3.5f, 0.5f, 78 },
      new[] { 4f, 1f, 78 }, new[] { 5f, 0.5f, 76 }, new[] { 5.5f, 0.5f, 78 }, new[] { 6f, 1.5f, 81 }, new[] { 7.5f, 0.5f, 78 },
      new[] { 8f, 1f, 76 }, new[] { 9f, 0.5f, 73 }, new[] { 9.5f, 0.5f, 76 }, new[] { 10f, 1f, 81 }, new[] { 11f, 0.5f, 80 }, new[] { 11.5f, 0.5f, 78 },
      new[] { 12f, 0.5f, 76 }, new[] { 12.5f, 0.5f, 71 }, new[] { 13f, 0.5f, 76 }, new[] { 13.5f, 0.5f, 80 }, new[] { 14f, 2f, 83 },
    };
    // Chase lead (S7): the jingle in minor, one note per beat, tremolo-picked.
    static readonly int[][] CHASE = { new[] { 71, 76, 79, 83 }, new[] { 72, 76, 79, 76 }, new[] { 74, 78, 81, 78 }, new[] { 71, 75, 78, 83 } };

    static float[] MakeSin()
    {
      var t = new float[4098];
      for (int i = 0; i < t.Length; i++) t[i] = (float)Math.Sin(i * 2.0 * Math.PI / 4096.0);
      return t;
    }

    static float Sn(float ph)
    {
      float x = ph * 4096f;
      int i = (int)x;
      if (i < 0) i = 0; else if (i > 4095) i = 4095;
      float f = x - i;
      return SINT[i] + (SINT[i + 1] - SINT[i]) * f;
    }

    static float Mf(float m) { return 440f * (float)Math.Pow(2.0, (m - 69.0) / 12.0); }

    /// <summary>Adds v at sample j; loop-length buffers wrap, others drop past the end.</summary>
    static void W(float[] d, int j, float v)
    {
      int n = d.Length;
      if (j >= n) { if (n != L) return; j -= n; if (j >= n) return; }
      d[j] += v;
    }

    public static float[] Render(int stem)
    {
      var d = new float[stem == LICK ? LICK_LEN : L];
      uint s = Seed(5000u + (uint)stem * 7919u);
      switch (stem)
      {
        case 0: Bed(d, MAJ, MAJ_ROOT); break;
        case 1: Bed(d, MIN, MIN_ROOT); break;
        case 2: Walk(d, MAJ_ROOT); break;
        case 3: Walk(d, MIN_ROOT); break;
        case 4: Drive(d); break;
        case 5: KitLite(d, ref s); break;
        case 6: Lead(d); break;
        case 7: Tension(d); break;
        case 8: KitFull(d, ref s); break;
        case 9: Chase(d); break;
        case 10: Heavy(d, ref s); break;
        default: Lick(d); break;
      }
      Normalize(d, 0.9f);
      return d;
    }

    // --- instruments

    /// <summary>Additive pluck: harm partials, upper ones decay faster. trem = tremolo depth at 7 Hz (surf amp).</summary>
    static void Pluck(float[] d, float t0, float midi, float dur, float amp, float tau, int harm, float bright, float trem)
    {
      float f = Mf(midi);
      int s0 = (int)(t0 * MR), n = (int)(dur * MR);
      int H = harm;
      while (H > 1 && f * H > MR * 0.45f) H--;
      var e = new float[H];
      var k = new float[H];
      float g = 1f;
      for (int h = 0; h < H; h++)
      {
        e[h] = amp * g;
        g *= bright;
        k[h] = (float)Math.Exp(-1.0 / (tau / (1f + h * 0.7f) * MR));
      }
      int atk = MR / 500, rel = Math.Min(n / 2, MR / 100);
      float ph = 0f, inc = f / MR;
      for (int i = 0; i < n; i++)
      {
        float x = 0f;
        for (int h = 0; h < H; h++) { float p = ph * (h + 1); p -= (int)p; x += Sn(p) * e[h]; e[h] *= k[h]; }
        if (i < atk) x *= i / (float)atk;
        int r = n - i;
        if (r < rel) x *= r / (float)rel;
        if (trem > 0f) { float tp = i * (7f / MR); tp -= (int)tp; x *= 1f - trem * (0.5f + 0.5f * Sn(tp)); }
        W(d, s0 + i, x);
        ph += inc; if (ph >= 1f) ph -= 1f;
      }
    }

    /// <summary>Drawbar organ (1, 2, 3, 4 harmonics) with a 5.5 Hz rotary tremolo; releases past dur.</summary>
    static void Organ(float[] d, float t0, float midi, float dur, float amp, float atkS, float relS)
    {
      float f = Mf(midi);
      int s0 = (int)(t0 * MR), hold = (int)(dur * MR), rel = Math.Max(1, (int)(relS * MR)), n = hold + rel, atk = Math.Max(1, (int)(atkS * MR));
      float ph = 0f, inc = f / MR;
      for (int i = 0; i < n; i++)
      {
        float p2 = ph * 2f; p2 -= (int)p2;
        float p3 = ph * 3f; p3 -= (int)p3;
        float p4 = ph * 4f; p4 -= (int)p4;
        float x = Sn(ph) + Sn(p2) * 0.5f + Sn(p3) * 0.25f + Sn(p4) * 0.12f;
        float env = i < atk ? i / (float)atk : 1f;
        if (i >= hold) env *= 1f - (i - hold) / (float)rel;
        float tp = i * (5.5f / MR); tp -= (int)tp;
        env *= 0.88f + 0.12f * Sn(tp);
        W(d, s0 + i, x * amp * env);
        ph += inc; if (ph >= 1f) ph -= 1f;
      }
    }

    static void Kick(float[] d, float t0, float amp, float f0, float f1, float tau)
    {
      int s0 = (int)(t0 * MR), n = (int)(tau * 6f * MR);
      float ph = 0f, sw = 1f, sk = (float)Math.Exp(-1.0 / (0.03 * MR)), e = amp, k = (float)Math.Exp(-1.0 / (tau * MR));
      for (int i = 0; i < n; i++)
      {
        float f = f1 + (f0 - f1) * sw; sw *= sk;
        ph += f / MR; if (ph >= 1f) ph -= 1f;
        float a = i < 64 ? i / 64f : 1f;
        W(d, s0 + i, Sn(ph) * e * a);
        e *= k;
      }
    }

    static void NoiseHit(float[] d, float t0, int type, float f, float q, float amp, float atkS, float tau, ref uint s)
    {
      int s0 = (int)(t0 * MR), n = (int)(tau * 6f * MR), atk = Math.Max(1, (int)(atkS * MR));
      var b = new BQ(); b.SetR(type, f, q, MR);
      float e = amp, k = (float)Math.Exp(-1.0 / (tau * MR));
      for (int i = 0; i < n; i++)
      {
        float a = i < atk ? i / (float)atk : 1f;
        W(d, s0 + i, b.Run(N(ref s)) * e * a);
        e *= k;
      }
    }

    static void Hat(float[] d, float t0, float amp, ref uint s) { NoiseHit(d, t0, 1, 7000f, 0.7f, amp, 0.0005f, 0.025f, ref s); }
    static void Shaker(float[] d, float t0, float amp, ref uint s) { NoiseHit(d, t0, 1, 5000f, 0.7f, amp, 0.008f, 0.03f, ref s); }

    static void Snare(float[] d, float t0, float amp, ref uint s)
    {
      NoiseHit(d, t0, 1, 1500f, 0.7f, amp, 0.0005f, 0.09f, ref s);
      Kick(d, t0, amp * 0.6f, 230f, 190f, 0.05f);
    }

    static void Rim(float[] d, float t0, float amp, ref uint s)
    {
      Kick(d, t0, amp * 0.6f, 1750f, 1700f, 0.012f);
      NoiseHit(d, t0, 2, 2200f, 2f, amp * 1.5f, 0.0005f, 0.008f, ref s);
    }

    static void Shout(float[] d, float t0, float amp, ref uint s)
    {
      uint s2 = s;
      NoiseHit(d, t0, 2, 700f, 4f, amp * 3f, 0.015f, 0.1f, ref s);
      NoiseHit(d, t0, 2, 1150f, 5f, amp * 2.5f, 0.015f, 0.1f, ref s2);
    }

    /// <summary>Fuzz power chord: root + fifth + octave saws through tanh, low-passed at 2.5 kHz.</summary>
    static void Fuzz(float[] d, float t0, float midi, float dur, float amp)
    {
      int s0 = (int)(t0 * MR), n = (int)(dur * MR), atk = MR / 300, rel = MR / 60;
      float i1 = Mf(midi) / MR, i2 = Mf(midi + 7) / MR, i3 = Mf(midi + 12) / MR;
      float p1 = 0f, p2 = 0f, p3 = 0f, lp = 0f, c = 1f - (float)Math.Exp(-2.0 * Math.PI * 2500.0 / MR);
      float e = 1f, k = (float)Math.Exp(-1.0 / (0.6 * MR));
      for (int i = 0; i < n; i++)
      {
        float x = (2f * p1 - 1f) + (2f * p2 - 1f) * 0.8f + (2f * p3 - 1f) * 0.5f;
        float y = (float)Math.Tanh(x * 2.5f);
        lp += (y - lp) * c;
        float a = e;
        if (i < atk) a *= i / (float)atk;
        int r = n - i;
        if (r < rel) a *= r / (float)rel;
        W(d, s0 + i, lp * amp * a);
        e *= k;
        p1 += i1; if (p1 >= 1f) p1 -= 1f;
        p2 += i2; if (p2 >= 1f) p2 -= 1f;
        p3 += i3; if (p3 >= 1f) p3 -= 1f;
      }
    }

    /// <summary>Circular feedback echo (spring/slapback) on a loop buffer; two passes settle the wrap.</summary>
    static void Echo(float[] d, float delayS, float fb, float mix)
    {
      int D = Math.Max(1, (int)(delayS * MR));
      var y = new float[L];
      for (int pass = 0; pass < 2; pass++)
        for (int i = 0; i < L; i++) { int j = i - D; if (j < 0) j += L; y[i] = d[i] + fb * y[j]; }
      for (int i = 0; i < L; i++) d[i] += (y[i] - d[i]) * mix;
    }

    /// <summary>Low-pass a loop buffer; the filter is warmed on the loop's tail so the wrap has no step.</summary>
    static void LowPassLoop(float[] d, float f)
    {
      var b = new BQ(); b.SetR(0, f, 0.7f, MR);
      for (int i = L - 4000; i < L; i++) b.Run(d[i]);
      for (int i = 0; i < L; i++) d[i] = b.Run(d[i]);
    }

    // --- stems

    /// <summary>S1: organ chords on every bar plus offbeat uke-style plucks.</summary>
    static void Bed(float[] d, int[][] ch, int[] roots)
    {
      for (int b = 0; b < 8; b++)
      {
        float t = b * BR;
        int[] c = ch[b & 3];
        for (int v = 0; v < c.Length; v++) Organ(d, t, c[v], BR, 0.22f, 0.04f, 0.12f);
        Organ(d, t, roots[b & 3], BR, 0.15f, 0.04f, 0.12f);
        for (int o = 0; o < 2; o++)
        {
          float ot = t + (o == 0 ? 1.5f : 3.5f) * BT;
          for (int v = 0; v < c.Length; v++) Pluck(d, ot + v * 0.012f, c[v] + 12, 0.3f, 0.2f, 0.12f, 4, 0.5f, 0f);
        }
      }
    }

    /// <summary>S2 walking bass: root, fifth, octave, chromatic approach to the next root.</summary>
    static void Walk(float[] d, int[] roots)
    {
      for (int b = 0; b < 8; b++)
      {
        int r = roots[b & 3] - 12, nx = roots[(b + 1) & 3] - 12;
        int ap = nx == r ? r + 10 : nx - 1;
        int[] notes = { r, r + 7, r + 12, ap };
        for (int q = 0; q < 4; q++) Pluck(d, b * BR + q * BT, notes[q], 0.48f, 0.9f, 0.35f, 3, 0.35f, 0f);
      }
    }

    /// <summary>S2 driving bass (from 1 star): minor roots in 8ths with an octave/fifth kick at the end of the bar.</summary>
    static void Drive(float[] d)
    {
      for (int b = 0; b < 8; b++)
      {
        int r = MIN_ROOT[b & 3] - 12;
        for (int e = 0; e < 8; e++)
        {
          int m = e == 6 ? r + 12 : e == 7 ? r + 7 : r;
          Pluck(d, b * BR + e * 0.25f, m, 0.24f, e % 2 == 0 ? 0.9f : 0.75f, 0.12f, 3, 0.4f, 0f);
        }
      }
    }

    /// <summary>S3 kit-lite: shaker 16ths, rim on 2 and 4, soft kick on 1 and 3.</summary>
    static void KitLite(float[] d, ref uint s)
    {
      for (int b = 0; b < 8; b++)
        for (int x = 0; x < 16; x++)
        {
          float t = b * BR + x * 0.125f;
          Shaker(d, t, x % 2 == 0 ? 0.3f : 0.18f, ref s);
          if (x == 4 || x == 12) Rim(d, t, 0.5f, ref s);
          if (x == 0 || x == 8) Kick(d, t, 0.6f, 100f, 45f, 0.12f);
        }
    }

    /// <summary>S4 surf lead: the jingle melody in bars 1-4 (bars 5-8 rest), tremolo, slapback and spring echo.</summary>
    static void Lead(float[] d)
    {
      for (int i = 0; i < LEAD.Length; i++)
      {
        float st = LEAD[i][0], len = LEAD[i][1], m = LEAD[i][2];
        Pluck(d, st * BT, m, len * BT + 0.15f, 0.7f, 0.5f + len * 0.2f, 6, 0.6f, 0.25f);
      }
      Echo(d, 0.375f, 0.3f, 0.35f);
      Echo(d, 0.033f, 0.45f, 0.15f);
    }

    /// <summary>S5 tension: muted E/B chug in 8ths (low-passed) plus a low lub-dub pulse every 2 beats. E pedal fits both keys.</summary>
    static void Tension(float[] d)
    {
      for (int b = 0; b < 8; b++)
        for (int e = 0; e < 8; e++)
        {
          float t = b * BR + e * 0.25f;
          Pluck(d, t, 40, 0.2f, 0.7f, 0.07f, 4, 0.5f, 0f);
          Pluck(d, t, 47, 0.2f, 0.45f, 0.07f, 4, 0.5f, 0f);
        }
      LowPassLoop(d, 900f);
      for (int q = 0; q < 16; q++)
      {
        float t = q * 2f * BT;
        Kick(d, t, 0.5f, 110f, 82f, 0.12f);
        Kick(d, t + 0.18f, 0.3f, 110f, 82f, 0.1f);
      }
    }

    /// <summary>S6 kit-full: kick 1, the and-of-2 and 3, snare 2 and 4, double-time hats, tom fill in bar 8.</summary>
    static void KitFull(float[] d, ref uint s)
    {
      float[] toms = { 196f, 175f, 147f, 131f, 117f, 110f, 98f, 87f };
      for (int b = 0; b < 8; b++)
        for (int x = 0; x < 16; x++)
        {
          float t = b * BR + x * 0.125f;
          bool fill = b == 7 && x >= 8;
          if (fill) Kick(d, t, 0.7f, toms[x - 8] * 1.4f, toms[x - 8], 0.2f);
          else Hat(d, t, x % 2 == 0 ? 0.35f : 0.2f, ref s);
          if (x == 0 || x == 6 || x == 8) Kick(d, t, 0.9f, 130f, 45f, 0.15f);
          if ((x == 4 || x == 12) && !(fill && x == 12)) Snare(d, t, 0.8f, ref s);
        }
    }

    /// <summary>S7 chase lead: tremolo-picked minor jingle (32nds) plus organ stabs.</summary>
    static void Chase(float[] d)
    {
      for (int b = 0; b < 8; b++)
      {
        float t = b * BR;
        int[] pat = CHASE[b & 3];
        for (int q = 0; q < 4; q++)
          for (int p = 0; p < 8; p++)
            Pluck(d, t + q * BT + p * 0.0625f, pat[q], 0.09f, p % 2 == 0 ? 0.6f : 0.45f, 0.08f, 5, 0.6f, 0f);
        int[] c = MIN[b & 3];
        for (int v = 0; v < c.Length; v++)
        {
          Organ(d, t, c[v], 0.15f, 0.18f, 0.005f, 0.06f);
          Organ(d, t + 2.5f * BT, c[v], 0.12f, 0.15f, 0.005f, 0.06f);
        }
      }
      Echo(d, 0.375f, 0.25f, 0.25f);
    }

    /// <summary>S8 heavy (3 stars): fuzz power chords in 8ths, a boom on every downbeat, gang "hey" shouts.</summary>
    static void Heavy(float[] d, ref uint s)
    {
      for (int b = 0; b < 8; b++)
      {
        float t = b * BR;
        int r = MIN_ROOT[b & 3];
        for (int e = 0; e < 8; e++) Fuzz(d, t + e * 0.25f, r, 0.22f, 0.5f);
        Kick(d, t, 1f, 90f, 45f, 0.45f);
        if ((b & 1) == 1) { Shout(d, t + 3f * BT, 0.9f, ref s); Shout(d, t + 3.5f * BT, 0.7f, ref s); }
      }
    }

    /// <summary>"Lost them" resolve lick: E-G#-B-E pluck run into a ringing E major chord (2.5 s, one-shot).</summary>
    static void Lick(float[] d)
    {
      int[] run = { 76, 80, 83, 88 };
      for (int i = 0; i < run.Length; i++) Pluck(d, i * 0.125f, run[i], 0.6f, 0.7f, 0.5f, 6, 0.6f, 0.15f);
      int[] c = MAJ[0];
      for (int v = 0; v < c.Length; v++)
      {
        Organ(d, 0.5f, c[v], 1.3f, 0.2f, 0.03f, 0.5f);
        Pluck(d, 0.5f + v * 0.015f, c[v] + 12, 1.5f, 0.35f, 0.6f, 5, 0.55f, 0.2f);
      }
      Organ(d, 0.5f, MAJ_ROOT[0], 1.3f, 0.15f, 0.03f, 0.5f);
    }
  }
}
