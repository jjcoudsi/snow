// PROTOTYPE - NOT FOR PRODUCTION
// Plays the four ambience beds as looping 2D voices on the Ambience bus, blended by weights that gameplay
// sets from the listener position and the hour (Sfx.SetAmbienceAt). Weights cross-fade over about 3 s.
// Silent until weights are set. Beds at zero weight drop to priority 255 so Unity can virtualise them.
using System;
using System.Threading;
using UnityEngine;

namespace Snow
{
  internal sealed class AmbienceDirector
  {
    const int BEDS = AmbienceSynth.BEDS;
    const float CROSSFADE = 3f;
    const int PRIO_ON = 160, PRIO_OFF = 255;
    static readonly float[] TRIM_DB = { -2f, -5.7f, -3.4f, -2.9f };   // per-bed RMS matched

    readonly AudioSource[] src = new AudioSource[BEDS];
    readonly AudioLowPassFilter[] lp = new AudioLowPassFilter[BEDS];
    readonly float[] target = new float[BEDS], cur = new float[BEDS], trim = new float[BEDS];
    float[][] data;
    volatile bool rendered;
    volatile string error;
    int made, renderIdx;
    bool playing;
    readonly bool renderOnMain;

    public AmbienceDirector(GameObject host)
    {
      var root = new GameObject("SfxAmbience");
      root.transform.SetParent(host.transform, false);
      for (int i = 0; i < BEDS; i++)
      {
        var go = new GameObject("Bed" + i);
        go.transform.SetParent(root.transform, false);
        AudioSource a = go.AddComponent<AudioSource>();
        a.playOnAwake = false; a.loop = true; a.spatialBlend = 0f; a.priority = PRIO_OFF; a.volume = 0f;
        src[i] = a;
        lp[i] = go.AddComponent<AudioLowPassFilter>();
        lp[i].cutoffFrequency = 22000f;
        trim[i] = AudioDsp.Db(TRIM_DB[i]);
      }
#if UNITY_WEBGL && !UNITY_EDITOR
      renderOnMain = true;
      data = new float[BEDS][];
#else
      renderOnMain = false;
      ThreadPool.QueueUserWorkItem(RenderWorker);
#endif
    }

    void RenderWorker(object unused)
    {
      try
      {
        var r = new float[BEDS][];
        for (int i = 0; i < BEDS; i++) r[i] = AmbienceSynth.Render(i);
        data = r;
      }
      catch (Exception e) { error = e.ToString(); }
      rendered = true;
    }

    public void SetWeights(float beach, float north, float centre, float night)
    {
      target[AmbienceSynth.BEACH] = Mathf.Clamp01(beach);
      target[AmbienceSynth.NORTH] = Mathf.Clamp01(north);
      target[AmbienceSynth.CENTRE] = Mathf.Clamp01(centre);
      target[AmbienceSynth.NIGHT] = Mathf.Clamp01(night);
    }

    public void Silence() { for (int i = 0; i < BEDS; i++) src[i].volume = 0f; }

    public void Tick(float dt, float busGain, float lpHz, bool muted)
    {
      if (!playing) { SetupStep(); if (!playing) return; }
      float k = Mathf.Min(1f, dt / CROSSFADE);
      for (int i = 0; i < BEDS; i++)
      {
        cur[i] += (target[i] - cur[i]) * k;
        float v = muted ? 0f : Mathf.Clamp01(busGain * trim[i] * cur[i]);
        AudioSource a = src[i];
        a.volume = v;
        int pr = v > 0.0001f ? PRIO_ON : PRIO_OFF;
        if (a.priority != pr) a.priority = pr;
        lp[i].cutoffFrequency = lpHz;
      }
    }

    void SetupStep()
    {
      if (error != null) { Debug.LogWarning("Sfx: ambience render failed, ambience disabled.\n" + error); error = null; renderIdx = int.MaxValue; return; }
      if (renderOnMain && !rendered)
      {
        if (renderIdx < BEDS) data[renderIdx] = AmbienceSynth.Render(renderIdx);
        renderIdx++;
        if (renderIdx >= BEDS) rendered = true;
        return;
      }
      if (!rendered || data == null) return;
      if (made < BEDS)
      {
        float[] d = data[made];
        AudioClip c = AudioClip.Create("amb_" + made, d.Length, 1, AmbienceSynth.AR, false);
        c.SetData(d, 0);
        src[made].clip = c;
        data[made] = null;
        made++;
        return;
      }
      data = null;
      for (int i = 0; i < BEDS; i++) src[i].Play();
      playing = true;
    }
  }
}
