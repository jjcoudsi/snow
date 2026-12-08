// PROTOTYPE - NOT FOR PRODUCTION
// SNOW's placeholder sounds, synthesised once at start-up (tones, filtered noise, modal
// partials), so the prototype needs no audio files. Replace with real sounds later.
// Layout: synthesis helpers -> clip builders -> registration (mix dB, bus, priority,
// spatial settings) -> voice pools (4 player 2D, 2 UI 2D, 16 world 3D) -> Play/PlayAt.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Snow
{
  public class Sfx
  {
    const int RATE = 44100;
    const float TWO_PI = Mathf.PI * 2f;
    const int BUS_PLAYER = 0, BUS_UI = 1, BUS_WORLD = 2;
    const float SHELL_DELAY = 0.32f;      // casing reaches the ground after the shot
    const float WORLD_AS_2D_DB = -6f;     // world sound played without a position
    const float DUCK_SHOT_DB = -6f, DUCK_COPSHOT_DB = -2.5f;
    const float DUCK_HOLD = 0.08f, DUCK_RELEASE = 0.35f;

    class Snd
    {
      public AudioClip[] v;
      public float pMin = 1f, pMax = 1f, gainDb, jitterDb;
      public int bus, prio = 128;
      public bool linear;
      public float minD = 1f, maxD = 30f, hfAtMax = 3000f;
      public int[] bag;
      public int pos, last = -1;

      /// <summary>Shuffled round-robin: every variant once per cycle, never the same twice in a row.</summary>
      public int Next(System.Random r)
      {
        int c = v.Length;
        if (c == 1) return 0;
        if (pos >= c)
        {
          for (int i = c - 1; i > 0; i--) { int j = r.Next(i + 1); int t = bag[i]; bag[i] = bag[j]; bag[j] = t; }
          if (bag[0] == last) { int t = bag[0]; bag[0] = bag[c - 1]; bag[c - 1] = t; }
          pos = 0;
        }
        last = bag[pos++];
        return last;
      }
    }

    class Pool
    {
      public AudioSource[] v;
      public AudioLowPassFilter[] lp;
      public int rr;
    }

    readonly Dictionary<string, Snd> sounds = new Dictionary<string, Snd>();
    readonly Pool player, ui, world;
    readonly float master;
    readonly System.Random rng = new System.Random(1234);
    float duckT = -100f, duckDb;
    public bool muted;

    /// <summary>Linear gain (0..1) the game should apply to music/ambience. Ducks on each shot, then recovers.</summary>
    public float DuckGain { get { return Db(CurrentDuckDb()); } }

    public Sfx(GameObject host, float volume)
    {
      master = volume;
      player = MakePool(host, 4, false);
      ui = MakePool(host, 2, false);
      world = MakePool(host, 16, true);

      // UI / feedback tones (bus UI). Every clip is normalised to -0.4 dBFS; loudness is set by the dB here.
      Reg("cash", Tones(new[] { T(880, 0.08f, 0, 0.12f, 0), T(1320, 0.12f, 0.07f, 0.12f, 0) }), BUS_UI, -16f, 120);
      Reg("pop", Tones(new[] { T(520, 0.05f, 0, 0.22f, 2) }), BUS_UI, -12f, 120);
      Reg("pack", Tones(new[] { T(300, 0.08f, 0, 0.1f, 1), T(600, 0.1f, 0.06f, 0.18f, 2) }), BUS_UI, -14f, 120);
      Reg("buzz", Tones(new[] { T(180, 0.12f, 0, 0.12f, 0), T(180, 0.12f, 0.18f, 0.12f, 0) }), BUS_UI, -18f, 110);
      Reg("bad", Tones(new[] { T(160, 0.3f, 0, 0.22f, 1), T(110, 0.4f, 0.15f, 0.22f, 1) }), BUS_UI, -14f, 100);
      Reg("click", Tones(new[] { T(1200, 0.03f, 0, 0.1f, 0) }), BUS_UI, -20f, 140);
      Reg("sirenA", Tones(new[] { T(660, 0.25f, 0, 0.1f, 2) }), BUS_UI, -16f, 150);
      Reg("sirenB", Tones(new[] { T(880, 0.25f, 0, 0.1f, 2) }), BUS_UI, -16f, 150);
      Reg("pulse", Tones(new[] { T(55, 0.25f, 0, 0.3f, 3) }), BUS_UI, -12f, 150);
      Reg("win", Tones(new[] { T(523, 0.2f, 0, 0.22f, 2), T(659, 0.2f, 0.12f, 0.22f, 2), T(784, 0.2f, 0.24f, 0.22f, 2), T(1046, 0.2f, 0.36f, 0.22f, 2) }), BUS_UI, -12f, 90);
      Reg("hitmark", One(BuildHitmark()), BUS_UI, -15f, 40);
      Reg("headshot", One(BuildHeadshot()), BUS_UI, -10f, 36);
      Reg("kill", One(BuildKill()), BUS_UI, -9f, 32);

      // Player weapon and body (bus Player).
      var shots = new float[4][];
      uint[] shotSeeds = { 11u, 23u, 37u, 51u };
      for (int i = 0; i < 4; i++) shots[i] = BuildShot(shotSeeds[i], false);
      Snd s = Reg("shot", shots, BUS_PLAYER, -2f, 16);
      s.pMin = 0.95f; s.pMax = 1.05f; s.jitterDb = 1.5f; s.minD = 2f; s.maxD = 80f; s.hfAtMax = 2500f;

      s = Reg("shells", One(BuildShells(61u)), BUS_PLAYER, -17f, 180);
      s.pMin = 0.9f; s.pMax = 1.1f; s.jitterDb = 1.5f; s.minD = 0.5f; s.maxD = 12f; s.hfAtMax = 4000f;
      Reg("reload", One(BuildReload(71u)), BUS_PLAYER, -9f, 64);
      Reg("empty", One(BuildEmpty(83u)), BUS_PLAYER, -12f, 60);
      s = Reg("punch", One(Noise(0.08f, 0.4f, 0.06f, 0, 7u)), BUS_PLAYER, -6f, 50);
      s.pMin = 0.95f; s.pMax = 1.05f; s.jitterDb = 1f;
      s = Reg("step", One(Noise(0.04f, 0.08f, 0.04f, 0, 7u)), BUS_PLAYER, -22f, 200);
      s.pMin = 0.9f; s.pMax = 1.1f; s.jitterDb = 2f;
      Reg("hurt", Tones(new[] { T(220, 0.15f, 0, 0.2f, 1) }), BUS_PLAYER, -10f, 30);

      // World, 3D (bus World).
      var cops = new float[3][];
      uint[] copSeeds = { 101u, 113u, 127u };
      for (int i = 0; i < 3; i++) cops[i] = BuildShot(copSeeds[i], true);
      s = Reg("copShot", cops, BUS_WORLD, -4f, 80);
      s.pMin = 0.92f; s.pMax = 1.04f; s.jitterDb = 1.5f; s.minD = 3f; s.maxD = 120f; s.hfAtMax = 1800f;

      var conc = new float[3][];
      var metal = new float[3][];
      uint[] concSeeds = { 201u, 211u, 223u }, metalSeeds = { 307u, 311u, 331u };
      for (int i = 0; i < 3; i++) { conc[i] = BuildConcrete(concSeeds[i]); metal[i] = BuildMetal(metalSeeds[i]); }
      s = Reg("impactConcrete", conc, BUS_WORLD, -8f, 128);
      s.pMin = 0.93f; s.pMax = 1.07f; s.jitterDb = 2f; s.minD = 1f; s.maxD = 35f; s.hfAtMax = 2500f;
      s = Reg("impactMetal", metal, BUS_WORLD, -9f, 128);
      s.pMin = 0.95f; s.pMax = 1.05f; s.jitterDb = 2f; s.minD = 1.5f; s.maxD = 45f; s.hfAtMax = 3000f;
      s = Reg("nearMiss", One(BuildNearMiss(401u)), BUS_WORLD, -6f, 40);
      s.pMin = 0.92f; s.pMax = 1.08f; s.jitterDb = 1.5f; s.linear = true; s.minD = 0.5f; s.maxD = 10f; s.hfAtMax = 6000f;
    }

    // ------------------------------------------------------------------ playback

    /// <summary>Plays a named sound once, non-spatial. "shot" also schedules "shells" and ducks music.</summary>
    public void Play(string name)
    {
      Snd s;
      if (muted || !sounds.TryGetValue(name, out s)) return;
      Fire(s, s.bus == BUS_UI ? ui : player, false, Vector3.zero, 0f);
      After(name, false, Vector3.zero);
    }

    /// <summary>Plays a named sound once at a world position on a pooled 3D voice.</summary>
    public void PlayAt(string name, Vector3 pos)
    {
      Snd s;
      if (muted || !sounds.TryGetValue(name, out s)) return;
      Fire(s, world, true, pos, 0f);
      After(name, true, pos);
    }

    void After(string name, bool spatial, Vector3 pos)
    {
      if (name == "shot")
      {
        Duck(DUCK_SHOT_DB);
        Snd sh;
        if (sounds.TryGetValue("shells", out sh)) Fire(sh, spatial ? world : player, spatial, pos, SHELL_DELAY);
      }
      else if (name == "copShot") Duck(DUCK_COPSHOT_DB);
    }

    void Fire(Snd s, Pool p, bool spatial, Vector3 pos, float delay)
    {
      int idx;
      AudioSource a = Grab(p, s.prio, out idx);
      if (a == null) return;
      a.clip = s.v[s.Next(rng)];
      a.pitch = s.pMin == s.pMax ? s.pMin : s.pMin + (s.pMax - s.pMin) * (float)rng.NextDouble();
      float db = s.gainDb;
      if (s.jitterDb > 0) db += ((float)rng.NextDouble() * 2f - 1f) * s.jitterDb;
      if (!spatial && s.bus == BUS_WORLD) db += WORLD_AS_2D_DB;
      a.volume = Mathf.Clamp01(master * Db(db));
      a.priority = s.prio;
      if (spatial)
      {
        a.transform.position = pos;
        a.rolloffMode = s.linear ? AudioRolloffMode.Linear : AudioRolloffMode.Logarithmic;
        a.minDistance = s.minD;
        a.maxDistance = s.maxD;
        float cut = 22000f;
        Camera cam = Camera.main;
        if (cam != null)
        {
          float t = Mathf.Clamp01(Vector3.Distance(cam.transform.position, pos) / s.maxD);
          cut = 22000f * Mathf.Pow(s.hfAtMax / 22000f, t);   // exponential HF rolloff to hfAtMax at maxD
        }
        p.lp[idx].cutoffFrequency = cut;
      }
      if (delay > 0f) a.PlayDelayed(delay); else a.Play();
    }

    /// <summary>Free voice from the round-robin cursor, else steal the least important; drop if all are more important.</summary>
    static AudioSource Grab(Pool p, int prio, out int idx)
    {
      int n = p.v.Length, best = -1, bestPrio = -1;
      bool free = false;
      for (int k = 0; k < n; k++)
      {
        int i = (p.rr + k) % n;
        AudioSource a = p.v[i];
        if (!a.isPlaying) { best = i; free = true; break; }
        if (a.priority > bestPrio) { bestPrio = a.priority; best = i; }
      }
      if (!free && bestPrio < prio) { idx = -1; return null; }
      p.rr = (best + 1) % n;
      idx = best;
      AudioSource v = p.v[best];
      if (!free) v.Stop();
      return v;
    }

    static Pool MakePool(GameObject host, int count, bool spatial)
    {
      var p = new Pool();
      p.v = new AudioSource[count];
      if (spatial) p.lp = new AudioLowPassFilter[count];
      for (int i = 0; i < count; i++)
      {
        GameObject go = host;
        if (spatial) { go = new GameObject("SfxVoice3D_" + i); go.transform.SetParent(host.transform, false); }
        AudioSource a = go.AddComponent<AudioSource>();
        a.playOnAwake = false; a.loop = false; a.spatialBlend = spatial ? 1f : 0f;
        if (spatial)
        {
          a.dopplerLevel = 0f; a.spread = 0f;
          p.lp[i] = go.AddComponent<AudioLowPassFilter>();
          p.lp[i].cutoffFrequency = 22000f;
        }
        p.v[i] = a;
      }
      return p;
    }

    void Duck(float depthDb)
    {
      duckDb = Mathf.Min(CurrentDuckDb(), depthDb);
      duckT = Time.unscaledTime;
    }

    float CurrentDuckDb()
    {
      float e = Time.unscaledTime - duckT;
      if (e < DUCK_HOLD) return duckDb;
      return duckDb * Mathf.Exp(-(e - DUCK_HOLD) / DUCK_RELEASE);
    }

    static float Db(float db) { return Mathf.Pow(10f, db / 20f); }

    Snd Reg(string name, float[][] vars, int bus, float gainDb, int prio)
    {
      var s = new Snd();
      s.v = new AudioClip[vars.Length];
      s.bag = new int[vars.Length];
      s.pos = vars.Length;
      for (int i = 0; i < vars.Length; i++)
      {
        float[] d = vars[i];
        Normalize(d, 0.95f);
        AudioClip c = AudioClip.Create(name + "_" + i, d.Length, 1, RATE, false);
        c.SetData(d, 0);
        s.v[i] = c;
        s.bag[i] = i;
      }
      s.bus = bus; s.gainDb = gainDb; s.prio = prio;
      sounds[name] = s;
      return s;
    }

    static float[][] One(float[] d) { return new[] { d }; }

    // ------------------------------------------------------------------ synthesis helpers

    struct BQ
    {
      float b0, b1, b2, a1, a2, x1, x2, y1, y2;

      /// <summary>RBJ biquad. type 0 low-pass, 1 high-pass, 2 band-pass (constant peak). Keeps state.</summary>
      public void Set(int type, float f, float q)
      {
        f = Mathf.Clamp(f, 20f, RATE * 0.45f);
        float w = TWO_PI * f / RATE, cs = Mathf.Cos(w), al = Mathf.Sin(w) / (2f * q), a0 = 1f + al;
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

    static uint Seed(uint x) { x ^= 0x9E3779B9u; x *= 2654435761u; x ^= x >> 15; return x | 1u; }
    static float N(ref uint s) { s = s * 1664525u + 1013904223u; return (s >> 8) / 16777216f * 2f - 1f; }
    static float K(float tau) { return Mathf.Exp(-1f / (tau * RATE)); }

    static void Mode(float[] d, float t0, float f, float amp, float tau)
    {
      int s0 = (int)(t0 * RATE);
      int n = Mathf.Min(d.Length - s0, (int)(tau * 7f * RATE));
      if (s0 < 0 || n <= 0) return;
      float k = K(tau), e = amp, ph = 0f, inc = f / RATE;
      for (int i = 0; i < n; i++) { d[s0 + i] += Mathf.Sin(ph * TWO_PI) * e; e *= k; ph += inc; if (ph >= 1f) ph -= 1f; }
    }

    static void Burst(float[] d, float t0, int type, float f, float q, float amp, float tau, ref uint s)
    {
      int s0 = (int)(t0 * RATE);
      int n = Mathf.Min(d.Length - s0, (int)(tau * 7f * RATE) + 1);
      if (s0 < 0 || n <= 0) return;
      var b = new BQ(); b.Set(type, f, q);
      float k = K(tau), e = amp;
      for (int i = 0; i < n; i++) { d[s0 + i] += b.Run(N(ref s)) * e; e *= k; }
    }

    static void Scrape(float[] d, float t0, float dur, float f, float q, float amp, ref uint s)
    {
      int s0 = (int)(t0 * RATE);
      int n = Mathf.Min(d.Length - s0, (int)(dur * RATE));
      if (s0 < 0 || n <= 0) return;
      var b = new BQ(); b.Set(2, f, q);
      for (int i = 0; i < n; i++) d[s0 + i] += b.Run(N(ref s)) * amp * Mathf.Sin(Mathf.PI * i / n);
    }

    /// <summary>Early reflections (multi-tap) plus a damped feedback comb for the room tail.</summary>
    static void Tail(float[] d, float[] tapS, float[] tapG, float combS, float fb, float combMix, float damp)
    {
      int n = d.Length;
      var dry = (float[])d.Clone();
      for (int j = 0; j < tapS.Length; j++)
      {
        int t = (int)(tapS[j] * RATE);
        float g = tapG[j];
        for (int i = t; i < n; i++) d[i] += dry[i - t] * g;
      }
      int D = Mathf.Max(1, (int)(combS * RATE));
      var buf = new float[n];
      float lp = 0f;
      for (int i = 0; i < n; i++)
      {
        float back = i >= D ? buf[i - D] : 0f;
        lp += (back - lp) * damp;
        float wet = lp * fb;
        buf[i] = dry[i] + wet;
        d[i] += wet * combMix;
      }
    }

    static void Normalize(float[] d, float peak)
    {
      float m = 0f;
      for (int i = 0; i < d.Length; i++) { float a = Mathf.Abs(d[i]); if (a > m) m = a; }
      if (m < 1e-6f) return;
      float g = peak / m;
      for (int i = 0; i < d.Length; i++) d[i] *= g;
    }

    /// <summary>tanh soft-clip master with a 10 ms end fade so no clip ends on a click.</summary>
    static void Master(float[] d, float drive)
    {
      float norm = 1f / (float)Math.Tanh(drive);
      int n = d.Length, fade = (int)(0.01f * RATE);
      for (int i = 0; i < n; i++)
      {
        float y = (float)Math.Tanh(d[i] * drive) * norm;
        int r = n - 1 - i;
        if (r < fade) y *= r / (float)fade;
        d[i] = y;
      }
    }

    // ------------------------------------------------------------------ clip builders

    struct Tone { public float f, dur, delay, vol; public int wave; }
    static Tone T(float f, float dur, float delay, float vol, int wave) { return new Tone { f = f, dur = dur, delay = delay, vol = vol, wave = wave }; }

    static float[][] Tones(Tone[] tones)
    {
      float len = 0; foreach (var t in tones) len = Mathf.Max(len, t.delay + t.dur);
      int n = Mathf.CeilToInt(len * RATE) + 1;
      var data = new float[n];
      foreach (var t in tones)
      {
        int s0 = (int)(t.delay * RATE), cnt = (int)(t.dur * RATE);
        float k = Mathf.Pow(0.001f, 1f / cnt), env = 1f, ph = 0f, inc = t.f / RATE;
        for (int i = 0; i < cnt && s0 + i < n; i++)
        {
          float w;
          switch (t.wave)
          {
            case 0: w = ph < 0.5f ? 1 : -1; break;                 // square
            case 1: w = 2 * ph - 1; break;                          // saw
            case 2: w = 1 - 4 * Mathf.Abs(ph - 0.5f); break;        // triangle
            default: w = Mathf.Sin(ph * TWO_PI); break;             // sine
          }
          data[s0 + i] += w * t.vol * env;
          env *= k; ph += inc; if (ph >= 1f) ph -= 1f;
        }
      }
      return One(data);
    }

    /// <summary>Low-passed noise burst with an optional sine thump. seed picks the noise sequence.</summary>
    static float[] Noise(float dur, float vol, float tail, float thump, uint seed)
    {
      int n = (int)(dur * RATE);
      var data = new float[n];
      uint s = seed;
      float lp = 0, tk = tail > 0 ? Mathf.Pow(0.001f, 1f / (tail * RATE)) : 0f, te = 1f;
      for (int i = 0; i < n; i++)
      {
        lp += (N(ref s) - lp) * 0.35f;
        float x = 1 - i / (float)n;
        data[i] = lp * vol * x * x * x;
        if (thump > 0) { data[i] += Mathf.Sin(i / (float)RATE * thump * TWO_PI) * 0.4f * te; te *= tk; }
      }
      return data;
    }

    /// <summary>Pistol (distant=false) or distant cop shot: transient, thump sweep, blast, slide clack, tail, tanh.</summary>
    static float[] BuildShot(uint seed, bool distant)
    {
      uint s = Seed(seed);
      float vary = 1f + N(ref s) * 0.05f;
      int n = (int)((distant ? 0.8f : 0.55f) * RATE);
      var d = new float[n];

      // 1. Transient: high-passed noise crack, 1.5 ms decay, plus a 3-sample click.
      var hp = new BQ(); hp.Set(1, 2500f, 0.7f);
      float e = distant ? 0.5f : 1.2f, k = K(0.0015f);
      int tn = (int)(0.012f * RATE);
      for (int i = 0; i < tn; i++) { d[i] += (hp.Run(N(ref s)) + (i < 3 ? 0.7f : 0f)) * e; e *= k; }

      // 2. Thump: sine sweeping 160 -> 45 Hz (25 ms sweep), 1 ms attack.
      float f0 = 160f * vary, f1 = 45f, sw = 1f, sk = K(0.025f), ph = 0f;
      e = distant ? 0.6f : 0.85f; k = K(distant ? 0.09f : 0.06f);
      int thn = Mathf.Min(n, (int)(0.4f * RATE));
      for (int i = 0; i < thn; i++)
      {
        float f = f1 + (f0 - f1) * sw; sw *= sk;
        ph += f / RATE; if (ph >= 1f) ph -= 1f;
        float atk = i < 44 ? i / 44f : 1f;
        d[i] += Mathf.Sin(ph * TWO_PI) * e * atk; e *= k;
      }

      // 3. Blast: band-passed noise body.
      var bp = new BQ(); bp.Set(2, (distant ? 700f : 1200f) * (1f + N(ref s) * 0.12f), 0.8f);
      e = distant ? 1.6f : 2.2f; k = K(distant ? 0.05f : 0.035f);
      int bn = Mathf.Min(n, (int)(0.3f * RATE));
      for (int i = 0; i < bn; i++) { float atk = i < 22 ? i / 22f : 1f; d[i] += bp.Run(N(ref s)) * e * atk; e *= k; }

      if (!distant)
      {
        // 4. Slide clack ~45 ms after the shot.
        float c0 = 0.045f + N(ref s) * 0.004f;
        Burst(d, c0, 2, 3200f * vary, 4f, 1.4f, 0.004f, ref s);
        Mode(d, c0, 2400f * vary, 0.25f, 0.005f);
      }
      else
      {
        // Air absorption on the whole distant shot.
        var lp = new BQ(); lp.Set(0, 1800f, 0.7f);
        for (int i = 0; i < n; i++) d[i] = lp.Run(d[i]);
      }
      Normalize(d, 1f);

      // 5. Multi-tap reflections + comb tail.
      float tv = 1f + N(ref s) * 0.08f;
      if (!distant)
        Tail(d, new[] { 0.019f * tv, 0.037f * tv, 0.061f * tv, 0.089f * tv, 0.13f * tv }, new[] { 0.32f, 0.24f, 0.17f, 0.12f, 0.07f }, 0.029f * tv, 0.6f, 0.35f, 0.3f);
      else
        Tail(d, new[] { 0.06f * tv, 0.11f * tv, 0.17f * tv, 0.25f * tv, 0.34f * tv }, new[] { 0.5f, 0.4f, 0.32f, 0.22f, 0.14f }, 0.047f * tv, 0.7f, 0.5f, 0.15f);

      // 6. tanh master.
      Master(d, distant ? 1.4f : 1.8f);
      return d;
    }

    static float[] BuildHitmark()
    {
      uint s = Seed(1u);
      var d = new float[(int)(0.05f * RATE)];
      Mode(d, 0f, 1800f, 0.8f, 0.008f);
      Burst(d, 0f, 1, 3000f, 0.7f, 0.3f, 0.001f, ref s);
      Master(d, 1.2f);
      return d;
    }

    static float[] BuildHeadshot()
    {
      uint s = Seed(2u);
      var d = new float[(int)(0.4f * RATE)];
      Mode(d, 0f, 1800f, 0.6f, 0.008f);
      Burst(d, 0f, 1, 3000f, 0.7f, 0.3f, 0.001f, ref s);
      Mode(d, 0.02f, 1500f, 1.0f, 0.12f);
      Mode(d, 0.02f, 2250f, 0.6f, 0.09f);
      Mode(d, 0.02f, 3120f, 0.3f, 0.05f);
      Master(d, 1.2f);
      return d;
    }

    static float[] BuildKill()
    {
      var d = new float[(int)(0.45f * RATE)];
      Mode(d, 0f, 90f, 0.7f, 0.05f);
      Mode(d, 0f, 880f, 0.6f, 0.08f);
      Mode(d, 0.07f, 1320f, 0.7f, 0.18f);
      Mode(d, 0.07f, 2640f, 0.15f, 0.08f);
      Master(d, 1.3f);
      return d;
    }

    static float[] BuildShells(uint seed)
    {
      uint s = Seed(seed);
      var d = new float[(int)(0.4f * RATE)];
      float[] at = { 0f, 0.12f, 0.2f, 0.25f, 0.28f };
      float[] amp = { 1f, 0.55f, 0.3f, 0.15f, 0.1f };
      for (int j = 0; j < at.Length; j++)
      {
        float v = 1f + N(ref s) * 0.03f, a = amp[j];
        Burst(d, at[j], 1, 5000f, 0.7f, 0.4f * a, 0.001f, ref s);
        Mode(d, at[j], 4200f * v, 0.5f * a, 0.03f);
        Mode(d, at[j], 6150f * v, 0.3f * a, 0.022f);
        Mode(d, at[j], 8900f * v, 0.2f * a, 0.015f);
      }
      Master(d, 1.1f);
      return d;
    }

    /// <summary>1.4 s: mag out 0.10, mag in 0.62, latch 0.68, slide pull 1.05, slide release 1.12.</summary>
    static float[] BuildReload(uint seed)
    {
      uint s = Seed(seed);
      var d = new float[(int)(1.4f * RATE)];
      // mag out: release button + slide-out scrape
      Burst(d, 0.10f, 2, 2800f, 3f, 0.9f, 0.003f, ref s);
      Mode(d, 0.10f, 1100f, 0.3f, 0.01f);
      Scrape(d, 0.13f, 0.09f, 1800f, 1f, 0.5f, ref s);
      // mag in: thud + plastic click
      Scrape(d, 0.55f, 0.06f, 1600f, 1f, 0.4f, ref s);
      Mode(d, 0.62f, 180f, 0.6f, 0.03f);
      Burst(d, 0.62f, 0, 1500f, 0.7f, 0.9f, 0.006f, ref s);
      // latch
      Burst(d, 0.68f, 2, 3200f, 4f, 1.4f, 0.002f, ref s);
      Mode(d, 0.68f, 2400f, 0.3f, 0.006f);
      // slide pull back
      Burst(d, 1.05f, 2, 2000f, 2f, 0.8f, 0.004f, ref s);
      Scrape(d, 1.06f, 0.05f, 2200f, 1.2f, 0.4f, ref s);
      // slide release clack
      Burst(d, 1.12f, 2, 2500f, 1.5f, 1.6f, 0.006f, ref s);
      Mode(d, 1.12f, 400f, 0.5f, 0.03f);
      Mode(d, 1.12f, 1200f, 0.3f, 0.02f);
      Normalize(d, 1f);
      Tail(d, new[] { 0.013f, 0.027f, 0.043f }, new[] { 0.2f, 0.12f, 0.06f }, 0.021f, 0.4f, 0.15f, 0.4f);
      Master(d, 1.3f);
      return d;
    }

    /// <summary>Last-round / dry-fire click at 2.2 kHz.</summary>
    static float[] BuildEmpty(uint seed)
    {
      uint s = Seed(seed);
      var d = new float[(int)(0.06f * RATE)];
      Mode(d, 0f, 2200f, 0.8f, 0.006f);
      Burst(d, 0f, 1, 3000f, 0.7f, 0.5f, 0.0015f, ref s);
      Master(d, 1.2f);
      return d;
    }

    static float[] BuildConcrete(uint seed)
    {
      uint s = Seed(seed);
      float v = 1f + N(ref s) * 0.1f;
      var d = new float[(int)(0.25f * RATE)];
      Burst(d, 0f, 0, 2500f * v, 0.7f, 1.2f, 0.012f, ref s);
      Mode(d, 0f, 120f * v, 0.6f, 0.03f);
      for (int j = 0; j < 6; j++)   // debris
      {
        float t = 0.01f + (N(ref s) * 0.5f + 0.5f) * 0.08f;
        float f = 3000f + (N(ref s) * 0.5f + 0.5f) * 2000f;
        float a = 0.25f + (N(ref s) * 0.5f + 0.5f) * 0.25f;
        Burst(d, t, 2, f, 2f, a * 2f, 0.002f, ref s);
      }
      Master(d, 1.3f);
      return d;
    }

    static float[] BuildMetal(uint seed)
    {
      uint s = Seed(seed);
      float b = 1250f * (1f + N(ref s) * 0.1f);
      var d = new float[(int)(0.55f * RATE)];
      Burst(d, 0f, 1, 3000f, 0.7f, 0.8f, 0.003f, ref s);
      Mode(d, 0f, b, 0.5f, 0.18f);
      Mode(d, 0f, b * 2.17f, 0.35f, 0.12f);
      Mode(d, 0f, b * 3.18f, 0.25f, 0.08f);
      Mode(d, 0f, b * 4.48f, 0.15f, 0.05f);
      Mode(d, 0f, 220f, 0.3f, 0.02f);
      Master(d, 1.3f);
      return d;
    }

    /// <summary>Supersonic crack (N-wave + HP noise) then a band-passed whizz sweeping 2.6 kHz -> 850 Hz.</summary>
    static float[] BuildNearMiss(uint seed)
    {
      uint s = Seed(seed);
      int n = (int)(0.36f * RATE);
      var d = new float[n];
      const int h = 22;
      for (int i = 0; i < 2 * h; i++) d[i] += (1f - i / (float)h) * 0.9f;
      Burst(d, 0f, 1, 4000f, 0.7f, 1.0f, 0.0008f, ref s);

      int w0 = (int)(0.008f * RATE);
      int wn = Mathf.Min(n - w0, (int)(0.32f * RATE));
      var b = new BQ();
      float fs = 2600f * (1f + N(ref s) * 0.08f), fe = 850f;
      for (int i = 0; i < wn; i++)
      {
        float t = i / (float)wn;
        if ((i & 31) == 0) b.Set(2, fs * Mathf.Pow(fe / fs, t), 3f);
        float env = Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.6f));
        d[w0 + i] += b.Run(N(ref s)) * env * env * 1.8f;
      }
      Master(d, 1.3f);
      return d;
    }
  }
}
