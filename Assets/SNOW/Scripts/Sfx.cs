// PROTOTYPE - NOT FOR PRODUCTION
// SNOW's placeholder sounds, synthesised at start-up (tones and filtered noise), so the
// prototype needs no audio files. Replace with real sounds later.
using System.Collections.Generic;
using UnityEngine;

namespace Snow
{
  public class Sfx
  {
    const int RATE = 44100;
    readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
    readonly AudioSource src;
    public bool muted;

    public Sfx(GameObject host, float volume)
    {
      src = host.AddComponent<AudioSource>();
      src.playOnAwake = false; src.spatialBlend = 0; src.volume = volume;
      Make("cash", new[] { T(880, 0.08f, 0, 0.12f, 0), T(1320, 0.12f, 0.07f, 0.12f, 0) });
      Make("pop", new[] { T(520, 0.05f, 0, 0.22f, 2) });
      Make("hitmark", new[] { T(1800, 0.04f, 0, 0.15f, 0) });
      Make("headshot", new[] { T(1500, 0.06f, 0, 0.2f, 2), T(2200, 0.12f, 0.05f, 0.2f, 2) });
      Make("pack", new[] { T(300, 0.08f, 0, 0.1f, 1), T(600, 0.1f, 0.06f, 0.18f, 2) });
      Make("buzz", new[] { T(180, 0.12f, 0, 0.12f, 0), T(180, 0.12f, 0.18f, 0.12f, 0) });
      Make("bad", new[] { T(160, 0.3f, 0, 0.22f, 1), T(110, 0.4f, 0.15f, 0.22f, 1) });
      Make("hurt", new[] { T(220, 0.15f, 0, 0.2f, 1) });
      Make("click", new[] { T(1200, 0.03f, 0, 0.1f, 0) });
      Make("reload", new[] { T(400, 0.05f, 0, 0.12f, 0), T(700, 0.05f, 0.25f, 0.12f, 0) });
      Make("sirenA", new[] { T(660, 0.25f, 0, 0.1f, 2) });
      Make("sirenB", new[] { T(880, 0.25f, 0, 0.1f, 2) });
      Make("pulse", new[] { T(55, 0.25f, 0, 0.3f, 3) });
      Make("win", new[] { T(523, 0.2f, 0, 0.22f, 2), T(659, 0.2f, 0.12f, 0.22f, 2), T(784, 0.2f, 0.24f, 0.22f, 2), T(1046, 0.2f, 0.36f, 0.22f, 2) });
      Noise("shot", 0.18f, 0.6f, 0.25f, 90);
      Noise("copShot", 0.15f, 0.35f, 0.18f, 0);
      Noise("punch", 0.08f, 0.4f, 0.06f, 0);
      Noise("step", 0.04f, 0.08f, 0.04f, 0);
    }

    struct Tone { public float f, dur, delay, vol; public int wave; }
    static Tone T(float f, float dur, float delay, float vol, int wave) { return new Tone { f = f, dur = dur, delay = delay, vol = vol, wave = wave }; }

    void Make(string name, Tone[] tones)
    {
      float len = 0; foreach (var t in tones) len = Mathf.Max(len, t.delay + t.dur);
      int n = Mathf.CeilToInt(len * RATE) + 1;
      var data = new float[n];
      foreach (var t in tones)
      {
        int s0 = (int)(t.delay * RATE), cnt = (int)(t.dur * RATE);
        for (int i = 0; i < cnt && s0 + i < n; i++)
        {
          float ph = (i / (float)RATE) * t.f;
          float w;
          switch (t.wave)
          {
            case 0: w = (ph % 1f) < 0.5f ? 1 : -1; break;                 // square
            case 1: w = 2 * (ph % 1f) - 1; break;                          // saw
            case 2: w = 1 - 4 * Mathf.Abs((ph % 1f) - 0.5f); break;        // triangle
            default: w = Mathf.Sin(ph * Mathf.PI * 2); break;              // sine
          }
          float env = Mathf.Pow(0.001f, i / (float)cnt);
          data[s0 + i] += w * t.vol * env;
        }
      }
      var clip = AudioClip.Create(name, n, 1, RATE, false);
      clip.SetData(data, 0);
      clips[name] = clip;
    }

    void Noise(string name, float dur, float vol, float tail, float thump)
    {
      int n = (int)(dur * RATE);
      var data = new float[n];
      uint s = 7;
      float lp = 0;
      for (int i = 0; i < n; i++)
      {
        s = s * 1664525u + 1013904223u;
        float r = (s >> 8) / 16777216f * 2 - 1;
        lp += (r - lp) * 0.35f;
        float env = Mathf.Pow(1 - i / (float)n, 3);
        data[i] = lp * vol * env;
        if (thump > 0) data[i] += Mathf.Sin(i / (float)RATE * thump * Mathf.PI * 2) * 0.4f * Mathf.Pow(0.001f, i / (tail * RATE));
      }
      var clip = AudioClip.Create(name, n, 1, RATE, false);
      clip.SetData(data, 0);
      clips[name] = clip;
    }

    /// <summary>Plays a named sound once.</summary>
    public void Play(string name)
    {
      AudioClip c;
      if (muted || !clips.TryGetValue(name, out c)) return;
      src.PlayOneShot(c);
    }
  }
}
