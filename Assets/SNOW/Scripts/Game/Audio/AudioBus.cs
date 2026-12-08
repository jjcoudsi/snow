// PROTOTYPE - NOT FOR PRODUCTION
// Code mixer for SNOW. It REPLACES the planned AudioMixer asset (SnowMixer.mixer): a .mixer cannot be authored
// without the editor, so the buses live here as plain gains applied to each AudioSource every frame.
// Buses: Master > Music, Ambience, World, Player, UI, Alerts, Voice (the audio-director's 7 groups).
// Each bus has a user volume (settings slider, 0..1), a trim in dB, up to 4 overlapping timed ducks,
// a held state duck (phone open) and a low-pass (timed dip + held state), all smoothed. The master
// output limiter is SnowLimiter on the AudioListener.
using System;

namespace Snow
{
  /// <summary>Mixer buses of the code mixer (replaces the AudioMixer asset).</summary>
  public enum SfxBus { Master, Music, Ambience, World, Player, UI, Alerts, Voice }

  internal sealed class AudioBus
  {
    const int SLOTS = 4;
    const float RELEASE = 0.35f, STATE_SMOOTH = 0.15f, DIP_RELEASE = 0.3f;

    public float userVol = 1f, trimDb;
    public float stateDbTarget, stateLpTarget = 22000f;
    float stateDb, stateLp = 22000f;
    readonly float[] dDb = new float[SLOTS], dEnd = { -100f, -100f, -100f, -100f };
    float dipHz = 22000f, dipEnd = -100f;

    float SlotDb(int i, float now)
    {
      if (now < dEnd[i]) return dDb[i];
      return dDb[i] * (float)Math.Exp(-(now - dEnd[i]) / RELEASE);
    }

    /// <summary>Timed duck: depthDb (sign ignored) for seconds, then a 0.35 s release. Overlapping ducks each keep their own depth and end.</summary>
    public void Duck(float depthDb, float seconds, float now)
    {
      float depth = -Math.Abs(depthDb), end = now + Math.Max(0f, seconds);
      int pick = 0;
      float weakest = float.MinValue;
      for (int i = 0; i < SLOTS; i++)
      {
        float c = SlotDb(i, now);
        if (c > weakest) { weakest = c; pick = i; }   // the slot contributing least
      }
      dDb[pick] = depth;
      dEnd[pick] = end;
    }

    /// <summary>Timed low-pass dip to hz for seconds, then back over 0.3 s.</summary>
    public void Dip(float hz, float seconds, float now)
    {
      if (now >= dipEnd || hz < dipHz) dipHz = hz;
      dipEnd = Math.Max(dipEnd, now + seconds);
    }

    public void Smooth(float dt)
    {
      float k = Math.Min(1f, dt / STATE_SMOOTH);
      stateDb += (stateDbTarget - stateDb) * k;
      stateLp = (float)Math.Exp(Math.Log(stateLp) + (Math.Log(stateLpTarget) - Math.Log(stateLp)) * k);
    }

    /// <summary>Total duck in dB (timed ducks plus the held state duck); 0 or negative.</summary>
    public float DuckDb(float now)
    {
      float m = 0f;
      for (int i = 0; i < SLOTS; i++) { float c = SlotDb(i, now); if (c < m) m = c; }
      return m + stateDb;
    }

    /// <summary>Linear gain of this bus alone (user volume, trim, ducks).</summary>
    public float Gain(float now) { return userVol * AudioDsp.Db(trimDb + DuckDb(now)); }

    /// <summary>Current low-pass cutoff of this bus (22 kHz = open).</summary>
    public float LpHz(float now)
    {
      float hz = stateLp;
      if (now < dipEnd) hz = Math.Min(hz, dipHz);
      else if (now < dipEnd + DIP_RELEASE)
      {
        float u = (now - dipEnd) / DIP_RELEASE;
        float back = (float)Math.Exp(Math.Log(dipHz) + (Math.Log(22000.0) - Math.Log(dipHz)) * u);
        hz = Math.Min(hz, back);
      }
      return hz;
    }
  }

  /// <summary>The bus set. Gain(bus) includes the master bus. Replaces the AudioMixer asset.</summary>
  internal sealed class CodeMixer
  {
    public readonly AudioBus[] bus = new AudioBus[8];

    public CodeMixer()
    {
      for (int i = 0; i < bus.Length; i++) bus[i] = new AudioBus();
      bus[(int)SfxBus.Music].trimDb = -10f;      // about -20 LUFS-S under SFX peaks
      bus[(int)SfxBus.Ambience].trimDb = -6f;    // with the bed trims: each bed about -26 dBFS RMS (≈ -26 LUFS-S target)
    }

    public AudioBus this[SfxBus b] { get { return bus[(int)b]; } }

    public void Tick(float dt) { for (int i = 0; i < bus.Length; i++) bus[i].Smooth(dt); }

    public float Gain(SfxBus b, float now)
    {
      float g = bus[0].Gain(now);
      return b == SfxBus.Master ? g : g * bus[(int)b].Gain(now);
    }

    public float Lp(SfxBus b, float now) { return Math.Min(bus[0].LpHz(now), bus[(int)b].LpHz(now)); }
  }
}
