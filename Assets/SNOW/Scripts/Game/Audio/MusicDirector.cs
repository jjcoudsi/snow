// PROTOTYPE - NOT FOR PRODUCTION
// Music playback and state machine (M1-19). Stems from MusicSynth are rendered on a worker thread, uploaded
// one clip per frame, then started sample-locked from one DSP time. A state only sets stem gains:
// escalation lands on the next beat (0.25 s fade), de-escalation waits until the state has held 6 s and
// lands on the next bar (4 s fade). Silent stems drop to priority 255 so Unity can virtualise them.
using System;
using System.Threading;
using UnityEngine;

namespace Snow
{
  internal sealed class MusicDirector
  {
    public static readonly string[] States = { "silent", "roam", "known", "suspicion", "search", "hiding", "star1", "star2", "star3", "lost", "raid" };
    const int ST_SILENT = 0, ST_ROAM = 1, ST_KNOWN = 2, ST_SUSP = 3, ST_SEARCH = 4, ST_HIDING = 5, ST_STAR1 = 6, ST_STAR2 = 7, ST_STAR3 = 8, ST_LOST = 9, ST_RAID = 10;
    static readonly int[] RANK = { 0, 1, 2, 3, 4, 4, 5, 6, 7, 1, 3 };
    const float X = -200f;   // stem off
    // Stems: 0 S1 bed major, 1 S1 bed minor, 2 S2 walking bass major, 3 S2 walking bass minor, 4 S2 driving bass,
    //        5 S3 kit-lite, 6 S4 lead, 7 S5 tension, 8 S6 kit-full, 9 S7 chase lead, 10 S8 heavy.
    static readonly float[][] STATE_DB =
    {
      new[] { X, X, X, X, X, X, X, X, X, X, X },                   // silent
      new[] { 0f, X, 0f, X, X, -3f, -6f, X, X, X, X },             // roam (night: S3 off, S1 -3 via SetNight)
      new[] { X, 0f, X, 0f, X, -6f, X, -15f, X, X, X },            // known (minor bed)
      new[] { 0f, X, 0f, X, X, -6f, -12f, 0f, X, X, X },           // suspicion (S5 scaled by SetSuspicion)
      new[] { -6f, X, 0f, X, X, X, X, 0f, X, X, X },               // search
      new[] { X, X, X, -6f, X, X, X, -9f, X, X, X },               // hiding (music LP 800 Hz)
      new[] { X, -6f, X, X, 0f, X, X, -3f, -3f, X, X },            // star1
      new[] { X, -9f, X, X, 0f, X, X, -6f, 0f, -3f, X },           // star2
      new[] { X, -12f, X, X, 0f, X, X, -6f, 0f, 0f, -9f },         // star3
      new[] { 0f, X, 0f, X, X, -6f, X, X, X, X, X },               // lost (resolve lick, then roam)
      new[] { -6f, X, 0f, X, X, X, X, -3f, X, X, X },              // raid warning
    };
    static readonly float[] STEM_TRIM_DB = { -4f, -4f, -3f, -3f, -3f, -8f, -5f, -6f, -5f, -6f, -7f };
    const float HOLD_BEFORE_DROP = 6f, FADE_UP = 0.25f, FADE_DOWN = 4f, LICK_DB = -2f;
    const int PRIO_ON = 8, PRIO_OFF = 255;
    const int STEMS = MusicSynth.STEMS;

    readonly AudioSource[] stemSrc = new AudioSource[STEMS];
    readonly AudioLowPassFilter[] stemLp = new AudioLowPassFilter[STEMS];
    readonly AudioSource lickSrc;
    readonly float[] gFrom = new float[STEMS], gTo = new float[STEMS], gDur = new float[STEMS], stemTrim = new float[STEMS];
    readonly double[] gT0 = new double[STEMS];
    float suspicion, night, lpCur = 22000f;
    // Silent until gameplay sets a state (menus stay quiet).
    int reqState = ST_SILENT, lastReq = ST_SILENT, curState = -1, pendState = -1;
    double pendAt, stateSince, dspStart;
    float pendFade;
    bool playing;

    // render hand-off (worker thread -> main thread)
    float[][] data;
    volatile bool rendered;
    volatile string error;
    int clipsMade, renderIdx;
    readonly AudioClip[] clips = new AudioClip[MusicSynth.COUNT];
    readonly bool renderOnMain;

    public bool Ready { get { return playing; } }

    public MusicDirector(GameObject host)
    {
      var root = new GameObject("SfxMusic");
      root.transform.SetParent(host.transform, false);
      for (int i = 0; i < STEMS; i++)
      {
        var go = new GameObject("Stem" + i);
        go.transform.SetParent(root.transform, false);
        AudioSource a = go.AddComponent<AudioSource>();
        a.playOnAwake = false; a.loop = true; a.spatialBlend = 0f; a.priority = PRIO_OFF; a.volume = 0f;
        stemSrc[i] = a;
        stemLp[i] = go.AddComponent<AudioLowPassFilter>();
        stemLp[i].cutoffFrequency = 22000f;
        stemTrim[i] = AudioDsp.Db(STEM_TRIM_DB[i]);
      }
      var lg = new GameObject("Lick");
      lg.transform.SetParent(root.transform, false);
      lickSrc = lg.AddComponent<AudioSource>();
      lickSrc.playOnAwake = false; lickSrc.loop = false; lickSrc.spatialBlend = 0f; lickSrc.priority = PRIO_ON;
#if UNITY_WEBGL && !UNITY_EDITOR
      renderOnMain = true;
      data = new float[MusicSynth.COUNT][];
#else
      renderOnMain = false;
      ThreadPool.QueueUserWorkItem(RenderWorker);
#endif
    }

    /// <summary>Sets the requested state by name (case-insensitive). Unknown names are ignored. Safe every frame.</summary>
    public void SetState(string state)
    {
      int st = -1;
      for (int i = 0; i < States.Length; i++) if (string.Equals(state, States[i], StringComparison.OrdinalIgnoreCase)) { st = i; break; }
      if (st < 0 || st == lastReq) return;
      lastReq = st;
      reqState = st;
    }

    public void SetSuspicion(float v) { suspicion = Mathf.Clamp01(v); }

    /// <summary>0 = day, 1 = night. Roam at night: kit-lite off, bed -3 dB.</summary>
    public void SetNight(float v) { night = Mathf.Clamp01(v); }

    /// <summary>Seconds until the next beat (0 when music is not running).</summary>
    public float SecondsToNextBeat()
    {
      if (!playing) return 0f;
      double now = AudioSettings.dspTime;
      return (float)(NextGrid(now, MusicSynth.BEAT) - now);
    }

    /// <summary>Zeroes every stem now (mute). Stems keep playing so sync survives.</summary>
    public void Silence()
    {
      for (int i = 0; i < STEMS; i++) stemSrc[i].volume = 0f;
      lickSrc.volume = 0f;
    }

    void RenderWorker(object unused)
    {
      try
      {
        var r = new float[MusicSynth.COUNT][];
        for (int i = 0; i < MusicSynth.COUNT; i++) r[i] = MusicSynth.Render(i);
        data = r;
      }
      catch (Exception e) { error = e.ToString(); }
      rendered = true;
    }

    /// <summary>Per frame. busGain = the mixer's Music gain (master, user volume, trim, ducks).</summary>
    public void Tick(float dt, float busGain, bool muted)
    {
      if (!playing) SetupStep();
      double now = AudioSettings.dspTime;
      UpdateState(now);
      if (!playing) return;

      float lpTarget = 22000f;
      if (curState == ST_HIDING) lpTarget = 800f;
      else if (curState == ST_SUSP) lpTarget = 8000f * Mathf.Pow(0.25f, suspicion);
      lpCur = Mathf.Exp(Mathf.Lerp(Mathf.Log(lpCur), Mathf.Log(lpTarget), Mathf.Min(1f, dt * 3f)));

      float bus = muted ? 0f : busGain;
      bool roam = curState == ST_ROAM;
      for (int i = 0; i < STEMS; i++)
      {
        float g = StemGain(i, now) * stemTrim[i];
        if (i == 7 && curState == ST_SUSP) g *= AudioDsp.Db(-12f + 12f * suspicion);
        if (roam && i == 5) g *= 1f - night;
        if (roam && i == 0) g *= AudioDsp.Db(-3f * night);
        float v = Mathf.Clamp01(bus * g);
        AudioSource a = stemSrc[i];
        a.volume = v;
        int pr = v > 0.0001f ? PRIO_ON : PRIO_OFF;
        if (a.priority != pr) a.priority = pr;
        stemLp[i].cutoffFrequency = lpCur;
      }
      lickSrc.volume = Mathf.Clamp01(bus * AudioDsp.Db(LICK_DB));
    }

    void SetupStep()
    {
      if (error != null) { Debug.LogWarning("Sfx: music render failed, music disabled.\n" + error); error = null; renderIdx = int.MaxValue; return; }
      if (renderOnMain && !rendered)
      {
        // WebGL has no threads: render one stem per frame.
        if (renderIdx < MusicSynth.COUNT) data[renderIdx] = MusicSynth.Render(renderIdx);
        renderIdx++;
        if (renderIdx >= MusicSynth.COUNT) rendered = true;
        return;
      }
      if (!rendered || data == null) return;
      if (clipsMade < MusicSynth.COUNT)
      {
        // One clip per frame keeps the main-thread upload hitch small.
        float[] d = data[clipsMade];
        AudioClip c = AudioClip.Create("music_" + clipsMade, d.Length, 1, MusicSynth.MR, false);
        c.SetData(d, 0);
        clips[clipsMade] = c;
        data[clipsMade] = null;
        clipsMade++;
        return;
      }
      data = null;
      for (int i = 0; i < STEMS; i++) stemSrc[i].clip = clips[i];
      lickSrc.clip = clips[MusicSynth.LICK];
      dspStart = AudioSettings.dspTime + 0.2;
      for (int i = 0; i < STEMS; i++) stemSrc[i].PlayScheduled(dspStart);
      playing = true;
      curState = -1;
      for (int i = 0; i < STEMS; i++) { gFrom[i] = 0f; gTo[i] = 0f; gT0[i] = 0; gDur[i] = 1f; }
    }

    double NextGrid(double dsp, double grid)
    {
      if (!playing) return dsp;
      double k = Math.Ceiling((dsp - dspStart) / grid - 1e-6);
      if (k < 0) k = 0;
      return dspStart + k * grid;
    }

    float StemGain(int i, double now)
    {
      float u = gDur[i] <= 0f ? 1f : Mathf.Clamp01((float)((now - gT0[i]) / gDur[i]));
      return gFrom[i] + (gTo[i] - gFrom[i]) * u;
    }

    void BackToRoam() { reqState = ST_ROAM; lastReq = ST_ROAM; }   // so a later "lost" triggers again

    void UpdateState(double now)
    {
      if (!playing) { curState = -1; pendState = -1; if (reqState == ST_LOST) BackToRoam(); return; }
      if (pendState >= 0 && now >= pendAt) { Apply(pendState, pendFade, now); pendState = -1; }
      if (curState == ST_LOST && reqState == ST_LOST && now >= stateSince + MusicSynth.BAR) BackToRoam();

      int want = reqState;
      if (want == curState) { if (pendState >= 0) CancelPending(); return; }
      if (pendState == want) return;
      if (pendState >= 0) CancelPending();

      bool up = curState < 0 || curState == ST_LOST || want == ST_HIDING || want == ST_SILENT || RANK[want] > RANK[curState];
      if (want == ST_LOST)
      {
        pendAt = NextGrid(now, MusicSynth.BAR);
        pendFade = 1f;
        lickSrc.PlayScheduled(pendAt);
      }
      else if (up)
      {
        pendAt = curState < 0 ? now : NextGrid(now, MusicSynth.BEAT);
        pendFade = curState < 0 ? 1f : FADE_UP;
      }
      else
      {
        pendAt = NextGrid(Math.Max(now, stateSince + HOLD_BEFORE_DROP), MusicSynth.BAR);
        pendFade = FADE_DOWN;
      }
      pendState = want;
    }

    void CancelPending()
    {
      if (pendState == ST_LOST) lickSrc.Stop();
      pendState = -1;
    }

    void Apply(int st, float fade, double now)
    {
      float[] db = STATE_DB[st];
      for (int i = 0; i < STEMS; i++)
      {
        gFrom[i] = StemGain(i, now);
        gTo[i] = db[i] <= X ? 0f : AudioDsp.Db(db[i]);
        gT0[i] = now;
        gDur[i] = fade;
      }
      curState = st;
      stateSince = now;
    }
  }
}
