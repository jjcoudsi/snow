// PROTOTYPE - NOT FOR PRODUCTION
// SNOW's audio facade. Every sound, the music and the ambience are synthesised in code, so the game needs no
// audio files. Sfx keeps the public API; the parts live in Game/Audio/:
//   AudioBus.cs (CodeMixer: the code mixer that REPLACES the AudioMixer asset), SnowLimiter/PeakLimiter
//   (master limiter on the AudioListener), MusicDirector + MusicSynth (stems and state machine),
//   AmbienceDirector + AmbienceSynth (beds), AudioDsp (shared DSP), SfxDriver (per-frame tick).
// This file: registration (mix dB, bus, priority, spatial settings, cooldowns) -> public API -> voice pools
// (6 player, 4 UI, 2 alert, 2 voice, 16 world 3D, 1 per loop id) -> per-frame Tick -> clip synthesis.
// Cosmetic randomness (variant order, pitch jitter, noise) uses its own seeded generators and never
// touches gameplay randomness.
using System;
using System.Collections.Generic;
using Snow.Sim.Nav;
using UnityEngine;
using static Snow.AudioDsp;

namespace Snow
{
  public class Sfx
  {
    const int RATE = 44100;
    const int BUS_PLAYER = 0, BUS_UI = 1, BUS_WORLD = 2, BUS_ALERT = 3, BUS_VOICE = 4;
    static readonly SfxBus[] BUS_MIX = { SfxBus.Player, SfxBus.UI, SfxBus.World, SfxBus.Alerts, SfxBus.Voice };
    const float SHELL_DELAY = 0.32f;      // casing reaches the ground after the shot
    const float WORLD_AS_2D_DB = -6f;     // world sound played without a position
    const float DUCK_SHOT_DB = -6f, DUCK_COPSHOT_DB = -2.5f, COPSHOT_DUCK_RANGE = 40f;
    const float DUCK_HOLD = 0.08f;
    const float LOOP_FADE = 0.15f;        // loop start/stop fade, seconds
    const float HIDE_WORLD_HF = 4000f;    // world bus HF cap while the hide loop runs
    const float PHONE_MUSIC_DB = -6f, PHONE_LP_HZ = 2500f;

    /// <summary>Every registered sound id (one-shots and loops), for tools, tests and the dev panel.</summary>
    public static readonly string[] AllIds =
    {
      // existing ids (kept working)
      "cash", "pop", "pack", "buzz", "bad", "click", "sirenA", "sirenB", "pulse", "win",
      "hitmark", "headshot", "kill", "shot", "shells", "reload", "empty", "punch", "step", "hurt",
      "copShot", "impactConcrete", "impactMetal", "nearMiss",
      // danger vs error, UI and phone
      "alert", "uiDeny", "uiNav", "uiSelect", "uiBack", "textDex", "textOther", "phoneOpen", "phoneClose",
      "talkBlip", "bagReceived", "debtCleared",
      // fists
      "fistWhoosh", "punchHit", "punchKO", "punchWall", "playerPunched",
      // street sale
      "saleOffer", "haggleUp", "haggleDown", "saleAccept", "saleRefuse", "custCallsCops", "trustUp", "trustDown", "orderIn",
      // robbery
      "robStart", "robGrab", "robFlee", "robRecovered",
      // police, stars, hiding
      "suspicionPulse", "copHey", "copRecognize", "searchStart", "searchPat", "searchClean", "searchFound",
      "starGain1", "starGain2", "starGain3", "starLost3", "starLost2", "starLost1", "starsCleared",
      "sirenLoop", "sirenYelp", "copRadio", "hideEnter", "hideTick", "hideBroken", "hideLoop", "knownOn", "knownFade",
      // shops, save, movement
      "register", "shopDoorBell", "shopDoorShut", "pistolBuy", "equipPistol", "equipFists",
      "saveChime", "loadChime", "saveFail",
      "stepRoad", "stepSidewalk", "stepSand", "stepGrass", "stepWood", "land",
    };

    /// <summary>Music states accepted by SetMusicState.</summary>
    public static readonly string[] MusicStates = MusicDirector.States;

    class Snd
    {
      public AudioClip[] v;
      public float pMin = 1f, pMax = 1f, gainDb, jitterDb;
      public int bus, prio = 128;
      public bool linear, loop;
      public float minD = 1f, maxD = 30f, hfAtMax = 3000f;
      public float cooldown, lastT = -100f;
      public int lastFrame = -1;   // Time.frameCount of the last accepted play (bridge de-dup)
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
      public float[] baseCut, baseVol;
      public SfxBus[] mix;
      public int rr;
    }

    class LoopVoice
    {
      public Snd s;
      public AudioSource a;
      public AudioLowPassFilter lp;
      public bool want, spatial;
      public Vector3 pos;
      public float gain;
    }

    readonly Dictionary<string, Snd> sounds = new Dictionary<string, Snd>();
    readonly Dictionary<string, LoopVoice> loops = new Dictionary<string, LoopVoice>();
    readonly List<LoopVoice> loopList = new List<LoopVoice>();
    readonly Pool player, ui, alert, voice, world;
    readonly Pool[] pools;
    readonly GameObject host;
    readonly System.Random rng = new System.Random(1234);
    readonly CodeMixer mixer = new CodeMixer();
    readonly float[] busGain = new float[8];
    readonly MusicDirector music;
    readonly AmbienceDirector amb;
    SnowLimiter limiter;
    AudioListener limiterListener;
    float nextListenerScan;
    bool isMuted, phoneOpen;
    LoopVoice hideLv;

    /// <summary>Mute everything. Setting it stops every playing and scheduled voice; loops, music and ambience resume on unmute.</summary>
    public bool muted
    {
      get { return isMuted; }
      set { if (isMuted == value) return; isMuted = value; if (value) StopAllVoices(); }
    }

    // ---- volume settings (0..1; persisted by the M1-15 settings, not here)

    /// <summary>Master volume 0..1 (everything).</summary>
    public float Volume { get { return GetBusVolume(SfxBus.Master); } set { SetBusVolume(SfxBus.Master, value); } }
    /// <summary>Music volume 0..1.</summary>
    public float MusicVolume { get { return GetBusVolume(SfxBus.Music); } set { SetBusVolume(SfxBus.Music, value); } }
    /// <summary>SFX volume 0..1: sets the World, Player and Alerts buses together.</summary>
    public float SfxVolume
    {
      get { return GetBusVolume(SfxBus.World); }
      set { SetBusVolume(SfxBus.World, value); SetBusVolume(SfxBus.Player, value); SetBusVolume(SfxBus.Alerts, value); }
    }
    /// <summary>UI volume 0..1 (phone, menus, feedback tones).</summary>
    public float UiVolume { get { return GetBusVolume(SfxBus.UI); } set { SetBusVolume(SfxBus.UI, value); } }
    /// <summary>Voice volume 0..1 (dialogue blips and barks).</summary>
    public float VoiceVolume { get { return GetBusVolume(SfxBus.Voice); } set { SetBusVolume(SfxBus.Voice, value); } }
    /// <summary>Ambience volume 0..1 (beds).</summary>
    public float AmbienceVolume { get { return GetBusVolume(SfxBus.Ambience); } set { SetBusVolume(SfxBus.Ambience, value); } }

    public float GetBusVolume(SfxBus bus) { return mixer[bus].userVol; }
    /// <summary>Sets a bus's user volume (0..1). Applies to playing voices on the next frame.</summary>
    public void SetBusVolume(SfxBus bus, float v01) { mixer[bus].userVol = Mathf.Clamp01(v01); }

    /// <summary>True once the music stems are rendered and playing.</summary>
    public bool MusicReady { get { return music.Ready; } }

    /// <summary>Linear gain (0..1) of the current music-bus duck (shots, texts, stingers, Duck()). Music applies it already.</summary>
    public float DuckGain { get { return Db(mixer[SfxBus.Music].DuckDb(Time.unscaledTime)); } }

    public Sfx(GameObject host, float volume)
    {
      this.host = host;
      mixer[SfxBus.Master].userVol = Mathf.Clamp01(volume);
      player = MakePool(host, 6, false);
      ui = MakePool(host, 4, false);
      alert = MakePool(host, 2, false);
      voice = MakePool(host, 2, false);
      world = MakePool(host, 16, true);
      pools = new[] { player, ui, alert, voice, world };
      RegisterAll();
#if UNITY_EDITOR
      foreach (string id in AllIds) if (!sounds.ContainsKey(id)) Debug.LogWarning("Sfx: AllIds lists '" + id + "' but it is not registered.");
      foreach (string id in sounds.Keys) if (Array.IndexOf(AllIds, id) < 0) Debug.LogWarning("Sfx: '" + id + "' is registered but missing from AllIds.");
#endif
      music = new MusicDirector(host);
      amb = new AmbienceDirector(host);
      // fallback only: SnowGame.Update calls Tick(context) every frame (W2-09 review F3); the driver ticks in
      // LateUpdate when nobody did, so audio keeps running before that line lands or if Update bails early.
      var drv = host.AddComponent<SfxDriver>();
      drv.owner = this;
      drv.hideFlags = HideFlags.HideInInspector;
    }

    // ------------------------------------------------------------------ registration

    void RegisterAll()
    {
      Snd s;
      // UI / feedback tones (bus UI). Every clip is normalised to -0.4 dBFS; loudness is set by the dB here.
      Reg("cash", Tones(new[] { T(880, 0.08f, 0, 0.12f, 0), T(1320, 0.12f, 0.07f, 0.12f, 0) }), BUS_UI, -16f, 120);
      Reg("pop", Tones(new[] { T(520, 0.05f, 0, 0.22f, 2) }), BUS_UI, -12f, 120);
      Reg("pack", Tones(new[] { T(300, 0.08f, 0, 0.1f, 1), T(600, 0.1f, 0.06f, 0.18f, 2) }), BUS_UI, -14f, 120);
      s = Reg("buzz", Tones(new[] { T(180, 0.12f, 0, 0.12f, 0), T(180, 0.12f, 0.18f, 0.12f, 0) }), BUS_UI, -17f, 110);
      s.cooldown = 1f;
      Reg("bad", Tones(new[] { T(160, 0.3f, 0, 0.22f, 1), T(110, 0.4f, 0.15f, 0.22f, 1) }), BUS_UI, -14f, 100);
      s = Reg("click", Tones(new[] { T(1200, 0.03f, 0, 0.1f, 0) }), BUS_UI, -20f, 140);
      s.cooldown = 0.04f; s.pMin = 0.97f; s.pMax = 1.03f;
      Reg("sirenA", Tones(new[] { T(660, 0.25f, 0, 0.1f, 2) }), BUS_UI, -16f, 150);
      Reg("sirenB", Tones(new[] { T(880, 0.25f, 0, 0.1f, 2) }), BUS_UI, -16f, 150);
      Reg("pulse", Tones(new[] { T(55, 0.25f, 0, 0.3f, 3), T(110, 0.2f, 0, 0.12f, 3) }), BUS_UI, -12f, 150);
      Reg("win", Tones(new[] { T(523, 0.2f, 0, 0.22f, 2), T(659, 0.2f, 0.12f, 0.22f, 2), T(784, 0.2f, 0.24f, 0.22f, 2), T(1046, 0.2f, 0.36f, 0.22f, 2) }), BUS_UI, -12f, 90);
      Reg("hitmark", One(BuildHitmark()), BUS_UI, -15f, 40);
      Reg("headshot", One(BuildHeadshot()), BUS_UI, -10f, 36);
      Reg("kill", One(BuildKill()), BUS_UI, -9f, 32);

      // Aliases: the new spec names for existing sounds share the same clips, cooldowns and round-robin.
      Alias("uiNav", "click");
      Alias("uiSelect", "pop");
      Alias("textOther", "buzz");
      Alias("suspicionPulse", "pulse");

      // Danger (alert bus, never stolen by UI) vs error (soft UI "nope").
      Reg("alert", One(BuildAlert()), BUS_ALERT, -10f, 20);
      Reg("uiDeny", Tones(new[] { T(220, 0.08f, 0, 0.2f, 0), T(196, 0.1f, 0.09f, 0.2f, 0) }), BUS_UI, -18f, 100);
      Reg("uiBack", Tones(new[] { T(420, 0.05f, 0, 0.3f, 2) }), BUS_UI, -18f, 140);
      Reg("saveFail", Tones(new[] { T(220, 0.08f, 0, 0.2f, 0), T(196, 0.1f, 0.09f, 0.2f, 0) }), BUS_UI, -14f, 30);

      // Phone and talk.
      Reg("textDex", Tones(new[] { T(784, 0.12f, 0, 0.25f, 2), T(988, 0.12f, 0.1f, 0.25f, 2), T(1175, 0.15f, 0.2f, 0.25f, 2) }), BUS_UI, -14f, 105);
      Reg("phoneOpen", One(BuildPhone(true)), BUS_UI, -18f, 130);
      Reg("phoneClose", One(BuildPhone(false)), BUS_UI, -18f, 130);
      s = Reg("talkBlip", Vars(3, BuildTalk), BUS_VOICE, -20f, 130);
      s.pMin = 0.97f; s.pMax = 1.03f; s.cooldown = 0.03f;
      Reg("bagReceived", One(BuildBag()), BUS_PLAYER, -10f, 60);
      Reg("debtCleared", One(BuildDebtCleared()), BUS_UI, -10f, 60);
      Reg("orderIn", Tones(new[] { T(180, 0.12f, 0, 0.12f, 0), T(180, 0.12f, 0.18f, 0.12f, 0), T(1320, 0.1f, 0.2f, 0.15f, 3) }), BUS_UI, -15f, 105);

      // Fists.
      s = Reg("fistWhoosh", Vars(3, BuildWhoosh), BUS_PLAYER, -12f, 60);
      s.pMin = 0.9f; s.pMax = 1.1f; s.jitterDb = 1f;
      Alias("punch", "fistWhoosh");
      s = Reg("punchHit", Vars(4, i => BuildPunch(900u + (uint)i, 1f)), BUS_WORLD, -5f, 45);
      s.pMin = 0.92f; s.pMax = 1.08f; s.jitterDb = 2f; s.minD = 1f; s.maxD = 20f; s.hfAtMax = 2500f;
      s = Reg("punchKO", Vars(2, BuildKO), BUS_WORLD, -4f, 35);
      s.pMin = 0.95f; s.pMax = 1.05f; s.minD = 1f; s.maxD = 25f; s.hfAtMax = 2500f;
      s = Reg("punchWall", Vars(3, BuildPunchWall), BUS_WORLD, -10f, 70);
      s.pMin = 0.93f; s.pMax = 1.07f; s.jitterDb = 1.5f; s.minD = 1f; s.maxD = 15f; s.hfAtMax = 3000f;
      s = Reg("playerPunched", Vars(3, i => BuildPunch(950u + (uint)i, 0.8f)), BUS_PLAYER, -4f, 30);
      s.pMin = 0.95f; s.pMax = 1.05f; s.jitterDb = 1.5f;

      // Street sale.
      s = Reg("saleOffer", Vars(3, BuildSaleOffer), BUS_PLAYER, -13f, 80);
      s.pMin = 0.95f; s.pMax = 1.05f;
      Reg("haggleUp", Tones(new[] { T(900, 0.06f, 0, 0.3f, 2) }), BUS_UI, -19f, 130);
      Reg("haggleDown", Tones(new[] { T(700, 0.06f, 0, 0.3f, 2) }), BUS_UI, -19f, 130);
      Reg("saleAccept", Vars(2, BuildSaleAccept), BUS_UI, -12f, 90);
      s = Reg("saleRefuse", Vars(2, BuildSaleRefuse), BUS_WORLD, -13f, 100);
      s.minD = 1f; s.maxD = 15f; s.hfAtMax = 2500f;
      s = Reg("custCallsCops", One(BuildDial()), BUS_WORLD, -11f, 60);
      s.minD = 1.5f; s.maxD = 18f; s.hfAtMax = 3000f;
      Reg("trustUp", Tones(new[] { T(659, 0.15f, 0, 0.25f, 2), T(784, 0.15f, 0.1f, 0.25f, 2), T(988, 0.2f, 0.2f, 0.25f, 2) }), BUS_UI, -13f, 90);
      Reg("trustDown", Tones(new[] { T(494, 0.15f, 0, 0.25f, 2), T(415, 0.22f, 0.12f, 0.25f, 2) }), BUS_UI, -13f, 90);

      // Robbery.
      Reg("robStart", One(BuildRobStart()), BUS_ALERT, -8f, 25);
      s = Reg("robGrab", Vars(2, BuildRobGrab), BUS_WORLD, -10f, 50);
      s.minD = 1f; s.maxD = 20f; s.hfAtMax = 2500f;
      s = Reg("robRecovered", Tones(new[] { T(880, 0.08f, 0, 0.12f, 0), T(1320, 0.12f, 0.07f, 0.12f, 0) }), BUS_UI, -12f, 80);
      s.pMin = 0.9f; s.pMax = 0.9f;

      // Police, stars and hiding.
      s = Reg("copHey", Vars(3, i => BuildWhistle(1000u + (uint)i, false)), BUS_WORLD, -9f, 20);
      s.minD = 2f; s.maxD = 40f; s.hfAtMax = 3000f; s.cooldown = 2.5f;
      s = Reg("copRecognize", One(BuildWhistle(1010u, true)), BUS_WORLD, -9f, 25);
      s.minD = 2f; s.maxD = 40f; s.hfAtMax = 3000f; s.cooldown = 2.5f;
      Reg("searchStart", One(BuildSearchStart()), BUS_PLAYER, -11f, 30);
      s = Reg("searchPat", Vars(3, BuildPat), BUS_PLAYER, -15f, 90);
      s.pMin = 0.93f; s.pMax = 1.07f;
      Reg("searchClean", Tones(new[] { T(523, 0.25f, 0, 0.2f, 2), T(659, 0.35f, 0.15f, 0.2f, 2) }), BUS_UI, -12f, 70);
      Reg("searchFound", One(BuildSearchFound()), BUS_ALERT, -8f, 20);
      Reg("starGain1", One(BuildStar(1)), BUS_ALERT, -9f, 15);
      Reg("starGain2", One(BuildStar(2)), BUS_ALERT, -8f, 15);
      Reg("starGain3", One(BuildStar(3)), BUS_ALERT, -7f, 15);
      Reg("starLost3", Tones(new[] { T(554, 0.15f, 0, 0.25f, 2), T(466, 0.22f, 0.15f, 0.25f, 2) }), BUS_UI, -13f, 40);
      Reg("starLost2", Tones(new[] { T(466, 0.15f, 0, 0.25f, 2), T(392, 0.22f, 0.15f, 0.25f, 2) }), BUS_UI, -13f, 40);
      Reg("starLost1", Tones(new[] { T(392, 0.15f, 0, 0.25f, 2), T(330, 0.22f, 0.15f, 0.25f, 2) }), BUS_UI, -13f, 40);
      Reg("starsCleared", One(BuildStarsCleared()), BUS_UI, -11f, 40);
      s = Reg("sirenLoop", One(BuildSiren(1.0f)), BUS_WORLD, -12f, 50);
      s.loop = true; s.minD = 4f; s.maxD = 70f; s.hfAtMax = 2000f;
      s = Reg("sirenYelp", One(BuildSiren(0.6f)), BUS_WORLD, -12f, 50);
      s.loop = true; s.minD = 4f; s.maxD = 70f; s.hfAtMax = 2000f;
      s = Reg("copRadio", Vars(3, BuildRadio), BUS_WORLD, -14f, 80);
      s.minD = 1.5f; s.maxD = 30f; s.hfAtMax = 2500f;
      Reg("hideEnter", One(BuildHideEnter()), BUS_UI, -15f, 60);
      Reg("hideTick", Tones(new[] { T(660, 0.1f, 0, 0.3f, 3) }), BUS_UI, -18f, 110);
      Reg("hideBroken", Tones(new[] { T(330, 0.1f, 0, 0.25f, 0), T(220, 0.15f, 0.1f, 0.25f, 0) }), BUS_ALERT, -11f, 30);
      s = Reg("hideLoop", One(BuildHideLoop()), BUS_UI, -20f, 60);
      s.loop = true;
      Reg("knownOn", One(BuildKnownOn()), BUS_UI, -13f, 50);
      Reg("knownFade", One(BuildKnownFade()), BUS_UI, -13f, 60);

      // Shops and save.
      Reg("register", Vars(2, BuildRegister), BUS_UI, -11f, 70);
      s = Reg("shopDoorBell", One(BuildDoorBell()), BUS_WORLD, -12f, 90);
      s.minD = 1f; s.maxD = 15f; s.hfAtMax = 3000f;
      s = Reg("shopDoorShut", Vars(2, BuildDoorShut), BUS_WORLD, -14f, 120);
      s.minD = 1f; s.maxD = 15f; s.hfAtMax = 2500f;
      Reg("pistolBuy", One(BuildPistolBuy()), BUS_PLAYER, -8f, 40);
      Reg("equipPistol", One(BuildEquipPistol()), BUS_PLAYER, -15f, 90);
      Reg("equipFists", One(BuildEquipFists()), BUS_PLAYER, -15f, 90);
      Reg("saveChime", One(BuildSaveChime()), BUS_UI, -13f, 60);
      Reg("loadChime", Tones(new[] { T(1046, 0.15f, 0, 0.25f, 2), T(784, 0.15f, 0.12f, 0.25f, 2), T(1046, 0.3f, 0.24f, 0.25f, 2) }), BUS_UI, -13f, 60);

      // Player weapon and body (bus Player).
      var shots = new float[4][];
      uint[] shotSeeds = { 11u, 23u, 37u, 51u };
      for (int i = 0; i < 4; i++) shots[i] = BuildShot(shotSeeds[i], false);
      s = Reg("shot", shots, BUS_PLAYER, -2f, 16);
      s.pMin = 0.95f; s.pMax = 1.05f; s.jitterDb = 1.5f; s.minD = 2f; s.maxD = 80f; s.hfAtMax = 2500f;

      s = Reg("shells", One(BuildShells(61u)), BUS_PLAYER, -17f, 180);
      s.pMin = 0.9f; s.pMax = 1.1f; s.jitterDb = 1.5f; s.minD = 0.5f; s.maxD = 12f; s.hfAtMax = 4000f;
      Reg("reload", One(BuildReload(71u)), BUS_PLAYER, -9f, 64);
      Reg("empty", One(BuildEmpty(83u)), BUS_PLAYER, -12f, 60);
      s = Reg("hurt", new[] { Tones(new[] { T(220, 0.15f, 0, 0.2f, 1) })[0], Tones(new[] { T(200, 0.15f, 0, 0.2f, 1) })[0], Tones(new[] { T(240, 0.15f, 0, 0.2f, 1) })[0] }, BUS_PLAYER, -10f, 30);

      // Footsteps: 4 variants per surface, 0.18 s cooldown shared per surface set.
      s = Reg("stepRoad", Vars(4, BuildStepRoad), BUS_PLAYER, -24f, 200);
      s.pMin = 0.9f; s.pMax = 1.1f; s.jitterDb = 2f; s.cooldown = 0.18f;
      Alias("step", "stepRoad");
      s = Share("stepSidewalk", "stepRoad", BUS_PLAYER, -24f, 200);
      s.pMin = 0.945f; s.pMax = 1.155f; s.jitterDb = 2f; s.cooldown = 0.18f;
      s = Reg("stepSand", Vars(4, BuildStepSand), BUS_PLAYER, -25f, 200);
      s.pMin = 0.9f; s.pMax = 1.1f; s.jitterDb = 2f; s.cooldown = 0.18f;
      s = Reg("stepGrass", Vars(4, BuildStepGrass), BUS_PLAYER, -25f, 200);
      s.pMin = 0.9f; s.pMax = 1.1f; s.jitterDb = 2f; s.cooldown = 0.18f;
      s = Reg("stepWood", Vars(4, BuildStepWood), BUS_PLAYER, -25f, 200);
      s.pMin = 0.9f; s.pMax = 1.1f; s.jitterDb = 2f; s.cooldown = 0.18f;
      s = Reg("land", One(BuildLand()), BUS_PLAYER, -18f, 150);
      s.pMin = 0.95f; s.pMax = 1.05f;
      s = Share("robFlee", "stepRoad", BUS_WORLD, -18f, 150);
      s.pMin = 1.05f; s.pMax = 1.15f; s.jitterDb = 2f; s.minD = 1f; s.maxD = 25f; s.hfAtMax = 2500f;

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

    // ------------------------------------------------------------------ public API: one-shots

    /// <summary>Plays a named sound once, non-spatial. "shot" also schedules "shells" and ducks music.</summary>
    public void Play(string name) { Play2D(name, 1f, 0f, 0f); }

    /// <summary>Plays a named sound once, non-spatial, with a pitch multiplier (haggle steps, hide ticks).</summary>
    public void Play(string name, float pitch) { Play2D(name, pitch, 0f, 0f); }

    /// <summary>Plays a named sound once, non-spatial, after a delay in seconds (e.g. knownOn 0.9 s after starsCleared).</summary>
    public void PlayAfter(string name, float delay) { Play2D(name, 1f, 0f, Mathf.Max(0f, delay)); }

    /// <summary>Plays a named sound on the next music beat (immediately if music is not running). For stingers.</summary>
    public void PlayOnBeat(string name) { Play2D(name, 1f, 0f, music.SecondsToNextBeat()); }

    /// <summary>Plays a named sound once at a world position on a pooled 3D voice.</summary>
    public void PlayAt(string name, Vector3 pos) { PlayAt(name, pos, 1f); }

    /// <summary>Plays a named sound once at a world position with a pitch multiplier.</summary>
    public void PlayAt(string name, Vector3 pos, float pitch)
    {
      Snd s;
      if (isMuted || IsClaimed(name) || !sounds.TryGetValue(name, out s) || !Ready(s)) return;
      Fire(s, world, true, pos, 0f, pitch, 0f);
      After(name, true, pos);
    }

    /// <summary>One dialogue tick (Voice bus). speaker 0 = Dex (330 Hz); other values pick a stable customer voice (260-520 Hz).</summary>
    public void PlayTalk(int speaker)
    {
      float hz = 330f;
      if (speaker != 0) { uint h = Seed((uint)speaker); hz = 260f + (h % 261u); }
      Play2D("talkBlip", hz / 330f, 0f, 0f);
    }

    /// <summary>
    /// One footstep. surface: "road", "sidewalk", "sand", "grass" (or "park"), "pier" (or "wood"); anything else is road.
    /// extraDb: sprint +3, crouch -6. landing: also plays the landing thump (after more than 0.4 s airborne).
    /// </summary>
    public void PlayFootstep(string surface, float extraDb = 0f, bool landing = false)
    {
      string id = "stepRoad";
      if (surface == "sand") id = "stepSand";
      else if (surface == "grass" || surface == "park") id = "stepGrass";
      else if (surface == "pier" || surface == "wood") id = "stepWood";
      else if (surface == "sidewalk") id = "stepSidewalk";
      if (landing) { Snd st; if (sounds.TryGetValue(id, out st)) st.lastT = -100f; Play2D("land", 1f, extraDb, 0f); }
      Play2D(id, 1f, extraDb, 0f);
    }

    void Play2D(string name, float pitch, float extraDb, float delay)
    {
      Snd s;
      if (isMuted || IsClaimed(name) || !sounds.TryGetValue(name, out s) || !Ready(s)) return;
      Fire(s, PoolFor(s), false, Vector3.zero, delay, pitch, extraDb);
      After(name, false, Vector3.zero);
    }

    bool Ready(Snd s)
    {
      if (s.cooldown > 0f)
      {
        float now = Time.unscaledTime;
        if (now - s.lastT < s.cooldown) return false;
        s.lastT = now;
      }
      s.lastFrame = Time.frameCount;
      return true;
    }

    // ---- bridge ownership (M1-19 part 2) ----------------------------------------------------------
    // SfxBridge plays the sounds for Sim events and then claims those ids for the rest of the frame, so a
    // controller that still plays the same id for the same event (HudPresenter.OnEvent runs after the
    // bridge) is swallowed instead of doubling. Harmless once the controllers drop their copies.
    readonly List<string> claimed = new List<string>(8);
    int claimFrame = -1;

    /// <summary>True if <paramref name="name"/> was played (accepted) this frame.</summary>
    public bool FiredThisFrame(string name) { Snd s; return sounds.TryGetValue(name, out s) && s.lastFrame == Time.frameCount; }

    /// <summary>Swallows further plays of <paramref name="name"/> until the end of this frame.</summary>
    public void Claim(string name)
    {
      if (claimFrame != Time.frameCount) { claimFrame = Time.frameCount; claimed.Clear(); }
      if (!claimed.Contains(name)) claimed.Add(name);
    }

    bool IsClaimed(string name) { return claimFrame == Time.frameCount && claimed.Contains(name); }

    /// <summary>True if the id is registered (one-shot or loop).</summary>
    public bool Has(string name) { return name != null && sounds.ContainsKey(name); }

    /// <summary>Closed captions for barks, sirens and important sounds (the HUD renders them).</summary>
    public readonly Captions Captions = new Captions();

    Pool PoolFor(Snd s)
    {
      switch (s.bus)
      {
        case BUS_UI: return ui;
        case BUS_ALERT: return alert;
        case BUS_VOICE: return voice;
        default: return player;
      }
    }

    /// <summary>The duck/LP matrix (audio-director §3), applied when a sound fires.</summary>
    void After(string name, bool spatial, Vector3 pos)
    {
      float now = Time.unscaledTime;
      switch (name)
      {
        case "shot":
          mixer[SfxBus.Music].Duck(DUCK_SHOT_DB, DUCK_HOLD, now);
          mixer[SfxBus.Ambience].Duck(DUCK_SHOT_DB, DUCK_HOLD, now);
          Snd sh;
          if (sounds.TryGetValue("shells", out sh)) Fire(sh, spatial ? world : player, spatial, pos, SHELL_DELAY, 1f, 0f);
          break;
        case "copShot":
          if (!spatial || ListenerDistance(pos) <= COPSHOT_DUCK_RANGE) mixer[SfxBus.Music].Duck(DUCK_COPSHOT_DB, DUCK_HOLD, now);
          break;
        case "starGain1": mixer[SfxBus.Music].Duck(-4f, 0.5f, now); break;
        case "starGain2": mixer[SfxBus.Music].Duck(-4f, 0.6f, now); break;
        case "starGain3": mixer[SfxBus.Music].Duck(-4f, 0.75f, now); break;
        case "textDex": case "textOther": case "buzz": case "orderIn":
          mixer[SfxBus.Music].Duck(-3f, 0.6f, now); break;
        case "talkBlip":
          mixer[SfxBus.Music].Duck(-8f, 0.4f, now);
          mixer[SfxBus.Ambience].Duck(-4f, 0.4f, now);
          mixer[SfxBus.World].Duck(-3f, 0.4f, now);
          break;
        case "hurt": case "playerPunched":
          mixer[SfxBus.World].Dip(1500f, 0.3f, now); break;
        case "phoneOpen": SetPhoneOpen(true); break;
        case "phoneClose": SetPhoneOpen(false); break;
      }
    }

    // ------------------------------------------------------------------ public API: loops and siren

    /// <summary>Starts a looping 2D voice for a sound id (e.g. "hideLoop"); fades in. Repeated calls are cheap.</summary>
    public void StartLoop(string id) { LoopVoice lv = GetLoop(id); if (lv == null) return; lv.want = true; lv.spatial = false; }

    /// <summary>Starts (or moves) a looping 3D voice for a sound id at a world position.</summary>
    public void StartLoop(string id, Vector3 pos) { LoopVoice lv = GetLoop(id); if (lv == null) return; lv.want = true; lv.spatial = true; lv.pos = pos; }

    /// <summary>Fades out and stops a looping voice.</summary>
    public void StopLoop(string id) { LoopVoice lv; if (loops.TryGetValue(id, out lv)) lv.want = false; }

    /// <summary>True while a loop is requested.</summary>
    public bool IsLooping(string id) { LoopVoice lv; return loops.TryGetValue(id, out lv) && lv.want; }

    /// <summary>
    /// 3D siren at a world position (the nearest hostile cop), call every frame while it applies; null stops it.
    /// yelp = the faster 0.6 s period (3 stars). 2 stars: wail; 1 star: pass null (whistles only).
    /// </summary>
    public void SetSirenAt(Vector3? pos, bool yelp = false)
    {
      if (!pos.HasValue) { StopLoop("sirenLoop"); StopLoop("sirenYelp"); return; }
      StopLoop(yelp ? "sirenLoop" : "sirenYelp");
      StartLoop(yelp ? "sirenYelp" : "sirenLoop", pos.Value);
    }

    LoopVoice GetLoop(string id)
    {
      LoopVoice lv;
      if (loops.TryGetValue(id, out lv)) return lv;
      Snd s;
      if (!sounds.TryGetValue(id, out s) || s.v.Length == 0) return null;
      var go = new GameObject("SfxLoop_" + id);
      go.transform.SetParent(host.transform, false);
      lv = new LoopVoice();
      lv.s = s;
      lv.a = go.AddComponent<AudioSource>();
      lv.a.playOnAwake = false; lv.a.loop = true; lv.a.clip = s.v[0]; lv.a.priority = s.prio;
      lv.a.dopplerLevel = 0f; lv.a.spread = 0f; lv.a.volume = 0f;
      lv.lp = go.AddComponent<AudioLowPassFilter>();
      lv.lp.cutoffFrequency = 22000f;
      loops[id] = lv;
      loopList.Add(lv);
      if (id == "hideLoop") hideLv = lv;
      return lv;
    }

    bool HideActive { get { return hideLv != null && hideLv.want && !isMuted; } }

    // ------------------------------------------------------------------ public API: music and ambience

    /// <summary>
    /// Sets the music state: "roam", "suspicion", "search", "star1", "star2", "star3", "hiding", "known", "raid",
    /// "lost" (1-bar resolve lick on the next downbeat, then roam; can be triggered again later) or "silent"
    /// (the default: menus stay quiet until gameplay sets a state). Safe to call every frame.
    /// Escalation lands on the next beat (0.25 s fade); de-escalation waits until the state has held 6 s,
    /// then lands on the next bar with a 4 s fade.
    /// </summary>
    public void SetMusicState(string state) { music.SetState(state); }

    /// <summary>Suspicion meter 0..1: in the "suspicion" state it raises the tension stem and closes the music low-pass (8 kHz to 2 kHz).</summary>
    public void SetSuspicion(float meter01) { music.SetSuspicion(meter01); }

    /// <summary>Ambience bed weights 0..1 (beach surf, north-strip traffic, centre park/birds, night crickets). All 0 = silent (default).</summary>
    public void SetAmbience(float beach, float north, float centre, float night)
    {
      amb.SetWeights(beach, north, centre, night);
      music.SetNight(night);
    }

    /// <summary>Peak surf weight on Gull Point's east quay: a harbour lap, quieter than the open beach.</summary>
    const float HarbourMix = 0.7f;

    /// <summary>
    /// Ambience from the listener position and the hour (0-24), using the Town grid: beach blend
    /// smoothstep(RZ[3]-10, Shore, z), or the same surf bed as a harbour wash along Gull Point's east quay;
    /// centre near the nearer park (Fountain Square or the Old Side's Gull Park); north strip for the first block
    /// row and as the general town bed; night 20:30-05:00 (1 h fades) swaps birds for crickets. Call every frame or so in play.
    /// </summary>
    public void SetAmbienceAt(Vector3 pos, float hour)
    {
      float beach = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Town.RZ[3] - 10f, Town.Shore, pos.z));
      // wave 6: Gull Point's east quay is on the water too: fade the surf in from the docks spine to the quay edge
      float eastRoad = TownLayout.RoadX(TownLayout.RoadXCount - 1);
      beach = Mathf.Max(beach, HarbourMix * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(eastRoad - 16f, TownLayout.MaxX, pos.x)));
      var here = new Vector2(pos.x, pos.z);
      var park = new Vector2((Town.RX[1] + Town.RX[2]) * 0.5f, (Town.RZ[1] + Town.RZ[2]) * 0.5f);
      var gull = new Vector2((TownLayout.RoadX(TownLayout.GullParkI) + TownLayout.RoadX(TownLayout.GullParkI + 1)) * 0.5f,
                             (TownLayout.RoadZ(TownLayout.GullParkJ) + TownLayout.RoadZ(TownLayout.GullParkJ + 1)) * 0.5f);
      float dPark = Mathf.Min(Vector2.Distance(here, park), Vector2.Distance(here, gull));
      float centre = (1f - beach) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(25f, 60f, dPark)));
      float north = (1f - beach) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Town.RZ[1], Town.RZ[2], pos.z)));
      north = Mathf.Max(north, (1f - beach) * (1f - centre) * 0.5f);
      float h = Mathf.Repeat(hour, 24f);
      float night = h >= 12f ? Mathf.InverseLerp(19.5f, 20.5f, h) : 1f - Mathf.InverseLerp(5f, 6f, h);
      SetAmbience(beach, north, centre * (1f - night), night * (1f - 0.5f * beach));
    }

    // ------------------------------------------------------------------ public API: mixer (ducking, phone, mute)

    /// <summary>Ducks music by amount dB (sign ignored, e.g. 6 = -6 dB) for seconds, then releases over 0.35 s.</summary>
    public void Duck(float amount, float seconds) { mixer[SfxBus.Music].Duck(amount, seconds, Time.unscaledTime); }

    /// <summary>Ducks any bus by amount dB for seconds. Overlapping ducks keep their own depth and end.</summary>
    public void DuckBus(SfxBus bus, float amount, float seconds) { mixer[bus].Duck(amount, seconds, Time.unscaledTime); }

    /// <summary>Temporary low-pass on a bus (e.g. World 1500 Hz for 0.3 s on a hit).</summary>
    public void LowPassBus(SfxBus bus, float hz, float seconds) { mixer[bus].Dip(hz, seconds, Time.unscaledTime); }

    /// <summary>Phone open: music -6 dB and World + Ambience low-passed to 2.5 kHz until closed (150 ms in/out).</summary>
    public void SetPhoneOpen(bool open)
    {
      phoneOpen = open;
      mixer[SfxBus.Music].stateDbTarget = open ? PHONE_MUSIC_DB : 0f;
      mixer[SfxBus.World].stateLpTarget = open ? PHONE_LP_HZ : 22000f;
      mixer[SfxBus.Ambience].stateLpTarget = open ? PHONE_LP_HZ : 22000f;
    }

    public bool PhoneOpen { get { return phoneOpen; } }

    /// <summary>Stops every one-shot voice now (including delayed ones). Loops, music and ambience keep their state.</summary>
    public void StopAll() { StopOneShots(); }

    void StopOneShots() { for (int p = 0; p < pools.Length; p++) for (int i = 0; i < pools[p].v.Length; i++) pools[p].v[i].Stop(); }

    void StopAllVoices()
    {
      StopOneShots();
      for (int i = 0; i < loopList.Count; i++) { loopList[i].a.Stop(); loopList[i].gain = 0f; }
      music.Silence();
      amb.Silence();
    }

    // ------------------------------------------------------------------ voices

    void Fire(Snd s, Pool p, bool spatial, Vector3 pos, float delay, float pitchMul, float extraDb)
    {
      if (s.v.Length == 0) return;
      int idx;
      AudioSource a = Grab(p, s.prio, out idx);
      if (a == null) return;
      a.clip = s.v[s.Next(rng)];
      a.pitch = (s.pMin == s.pMax ? s.pMin : s.pMin + (s.pMax - s.pMin) * (float)rng.NextDouble()) * pitchMul;
      float db = s.gainDb + extraDb;
      if (s.jitterDb > 0) db += ((float)rng.NextDouble() * 2f - 1f) * s.jitterDb;
      if (!spatial && s.bus == BUS_WORLD) db += WORLD_AS_2D_DB;
      SfxBus mix = BUS_MIX[s.bus];
      float now = Time.unscaledTime;
      p.baseVol[idx] = Db(db);
      p.mix[idx] = mix;
      a.volume = Mathf.Clamp01(p.baseVol[idx] * mixer.Gain(mix, now));
      a.priority = s.prio;
      if (spatial)
      {
        a.transform.position = pos;
        a.rolloffMode = s.linear ? AudioRolloffMode.Linear : AudioRolloffMode.Logarithmic;
        a.minDistance = s.minD;
        a.maxDistance = s.maxD;
        float cut = DistanceCut(pos, s);
        p.baseCut[idx] = cut;
        p.lp[idx].cutoffFrequency = WorldCut(cut, now);
      }
      if (delay > 0f) a.PlayDelayed(delay); else a.Play();
    }

    float WorldCut(float baseCut, float now)
    {
      float c = Mathf.Min(baseCut, mixer.Lp(SfxBus.World, now));
      return HideActive ? Mathf.Min(c, HIDE_WORLD_HF) : c;
    }

    /// <summary>Exponential HF rolloff from 22 kHz at the listener to hfAtMax at maxD.</summary>
    static float DistanceCut(Vector3 pos, Snd s)
    {
      Camera cam = Camera.main;
      if (cam == null) return 22000f;
      float t = Mathf.Clamp01(Vector3.Distance(cam.transform.position, pos) / s.maxD);
      return 22000f * Mathf.Pow(s.hfAtMax / 22000f, t);
    }

    static float ListenerDistance(Vector3 pos)
    {
      Camera cam = Camera.main;
      return cam == null ? 0f : Vector3.Distance(cam.transform.position, pos);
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
      p.baseVol = new float[count];
      p.mix = new SfxBus[count];
      if (spatial) { p.lp = new AudioLowPassFilter[count]; p.baseCut = new float[count]; }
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
          p.baseCut[i] = 22000f;
        }
        p.v[i] = a;
      }
      return p;
    }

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

    /// <summary>New id that reuses another id's clips with its own bus, level and round-robin.</summary>
    Snd Share(string name, string from, int bus, float gainDb, int prio)
    {
      Snd src = sounds[from];
      var s = new Snd();
      s.v = src.v;
      s.bag = new int[src.v.Length];
      for (int i = 0; i < s.bag.Length; i++) s.bag[i] = i;
      s.pos = s.bag.Length;
      s.bus = bus; s.gainDb = gainDb; s.prio = prio;
      sounds[name] = s;
      return s;
    }

    void Alias(string name, string target) { sounds[name] = sounds[target]; }

    static float[][] One(float[] d) { return new[] { d }; }

    static float[][] Vars(int count, Func<int, float[]> build)
    {
      var r = new float[count][];
      for (int i = 0; i < count; i++) r[i] = build(i);
      return r;
    }

    // ------------------------------------------------------------------ per-frame tick

    Snow.Game.SfxBridge bridge;
    int tickFrame = -1;

    /// <summary>
    /// The per-frame audio tick, called once from SnowGame.Update <b>before DrainEvents()</b>: the Sim-event
    /// bridge (reads the frame's events without consuming them, sets music/siren/ambience), then mixer, loops,
    /// music, ambience and limiter. A second call in the same frame does nothing.
    /// </summary>
    public void Tick(Snow.Game.GameContext x)
    {
      if (tickFrame == Time.frameCount) return;
      if (x != null && x.Sim != null && x.Sim.State != null)
      {
        if (bridge == null) bridge = new Snow.Game.SfxBridge(x);
        bridge.Tick();
      }
      Tick();
    }

    /// <summary>Mixer, loops, music, ambience and limiter only (SfxDriver's fallback). Once per frame.</summary>
    internal void Tick()
    {
      if (tickFrame == Time.frameCount) return;
      tickFrame = Time.frameCount;
      float dt = Time.unscaledDeltaTime, now = Time.unscaledTime;
      mixer.Tick(dt);
      for (int b = 0; b < busGain.Length; b++) busGain[b] = mixer.Gain((SfxBus)b, now);
      UpdatePools(now);
      UpdateLoops(dt, now);
      music.Tick(dt, busGain[(int)SfxBus.Music], isMuted);
      amb.Tick(dt, busGain[(int)SfxBus.Ambience], mixer.Lp(SfxBus.Ambience, now), isMuted);
      HookLimiter(now);
    }

    /// <summary>Live bus gains and World low-pass on playing one-shots (volume sliders and ducks act immediately).</summary>
    void UpdatePools(float now)
    {
      for (int p = 0; p < pools.Length; p++)
      {
        Pool pl = pools[p];
        for (int i = 0; i < pl.v.Length; i++)
        {
          AudioSource a = pl.v[i];
          if (!a.isPlaying) continue;
          a.volume = Mathf.Clamp01(pl.baseVol[i] * busGain[(int)pl.mix[i]]);
          if (pl.lp != null) pl.lp[i].cutoffFrequency = WorldCut(pl.baseCut[i], now);
        }
      }
    }

    void UpdateLoops(float dt, float now)
    {
      for (int i = 0; i < loopList.Count; i++)
      {
        LoopVoice lv = loopList[i];
        AudioSource a = lv.a;
        if (isMuted)
        {
          if (a.isPlaying) a.Stop();
          lv.gain = 0f;
          continue;
        }
        lv.gain = Mathf.MoveTowards(lv.gain, lv.want ? 1f : 0f, dt / LOOP_FADE);
        if (lv.want && !a.isPlaying) a.Play();
        if (!lv.want && lv.gain <= 0f) { if (a.isPlaying) a.Stop(); continue; }

        Snd s = lv.s;
        float db = s.gainDb;
        SfxBus mix = BUS_MIX[s.bus];
        if (lv.spatial)
        {
          a.spatialBlend = 1f;
          a.transform.position = lv.pos;
          a.rolloffMode = s.linear ? AudioRolloffMode.Linear : AudioRolloffMode.Logarithmic;
          a.minDistance = s.minD;
          a.maxDistance = s.maxD;
          lv.lp.cutoffFrequency = WorldCut(DistanceCut(lv.pos, s), now);   // per frame: loops move (AU-09)
        }
        else
        {
          a.spatialBlend = 0f;
          lv.lp.cutoffFrequency = mixer.Lp(mix, now);
          if (s.bus == BUS_WORLD) db += WORLD_AS_2D_DB;
        }
        a.volume = Mathf.Clamp01(Db(db) * busGain[(int)mix] * lv.gain);
      }
    }

    /// <summary>
    /// Keeps the master limiter on the active AudioListener. Once a second: if the listener we hooked is gone or
    /// disabled (or there was none), find the active one and attach or re-enable a SnowLimiter on it.
    /// </summary>
    void HookLimiter(float now)
    {
      if (now < nextListenerScan) return;
      nextListenerScan = now + 1f;
      if (limiter != null && limiterListener != null && limiterListener.isActiveAndEnabled)
      {
        if (!limiter.enabled) limiter.enabled = true;
        return;
      }
      AudioListener[] all = UnityEngine.Object.FindObjectsByType<AudioListener>();
      AudioListener l = null;
      for (int i = 0; i < all.Length; i++) if (all[i].isActiveAndEnabled) { l = all[i]; break; }
      if (l == null) return;
      limiterListener = l;
      limiter = l.GetComponent<SnowLimiter>();
      if (limiter == null) limiter = l.gameObject.AddComponent<SnowLimiter>();
      limiter.enabled = true;
    }

    // ------------------------------------------------------------------ synthesis helpers

    static float K(float tau) { return Mathf.Exp(-1f / (tau * RATE)); }
    static float[] Buf(float sec) { return new float[Mathf.Max(1, (int)(sec * RATE))]; }

    static float Wave(int wave, float ph)
    {
      switch (wave)
      {
        case 0: return ph < 0.5f ? 1f : -1f;                 // square
        case 1: return 2f * ph - 1f;                          // saw
        case 2: return 1f - 4f * Mathf.Abs(ph - 0.5f);        // triangle
        default: return Mathf.Sin(ph * TWO_PI);               // sine
      }
    }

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

    /// <summary>Pitch sweep (exponential f0 -> f1 over dur). tau > 0 decays, else flat with short fades. 3 ms attack.</summary>
    static void Glide(float[] d, float t0, float dur, float f0, float f1, int wave, float amp, float tau)
    {
      int s0 = (int)(t0 * RATE);
      int n = Mathf.Min(d.Length - s0, (int)(dur * RATE));
      if (s0 < 0 || n <= 0) return;
      float ph = 0f, e = amp, k = tau > 0f ? K(tau) : 1f, f = f0, step = Mathf.Pow(f1 / f0, 1f / n);
      int atk = Mathf.Min(132, n / 2), rel = Mathf.Min(220, n / 2);
      for (int i = 0; i < n; i++)
      {
        float a = e;
        if (i < atk) a *= i / (float)atk;
        int r = n - i;
        if (r < rel) a *= r / (float)rel;
        d[s0 + i] += Wave(wave, ph) * a;
        e *= k; f *= step; ph += f / RATE; if (ph >= 1f) ph -= 1f;
      }
    }

    /// <summary>Band-passed noise whose centre sweeps f0 -> f1 (whooshes), sin-shaped envelope.</summary>
    static void Swish(float[] d, float t0, float dur, float f0, float f1, float q, float amp, ref uint s)
    {
      int s0 = (int)(t0 * RATE);
      int n = Mathf.Min(d.Length - s0, (int)(dur * RATE));
      if (s0 < 0 || n <= 0) return;
      var b = new BQ();
      for (int i = 0; i < n; i++)
      {
        float u = i / (float)n;
        if ((i & 31) == 0) b.Set(2, f0 * Mathf.Pow(f1 / f0, u), q);
        float env = Mathf.Sin(Mathf.PI * Mathf.Sqrt(u));
        d[s0 + i] += b.Run(N(ref s)) * env * env * amp;
      }
    }

    /// <summary>Low-passed noise with a cubic decay (the old Noise recipe) added into a buffer.</summary>
    static void AddNoise(float[] d, float t0, float dur, float vol, ref uint s)
    {
      int s0 = (int)(t0 * RATE);
      int n = Mathf.Min(d.Length - s0, (int)(dur * RATE));
      if (s0 < 0 || n <= 0) return;
      float lp = 0f;
      for (int i = 0; i < n; i++)
      {
        lp += (N(ref s) - lp) * 0.35f;
        float x = 1 - i / (float)n;
        d[s0 + i] += lp * vol * x * x * x;
      }
    }

    static void LowPass(float[] d, float f)
    {
      var b = new BQ(); b.Set(0, f, 0.7f);
      for (int i = 0; i < d.Length; i++) d[i] = b.Run(d[i]);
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

    /// <summary>One tone into a buffer: 3 ms attack ramp (no onset click), exponential decay to -60 dB over dur.</summary>
    static void AddTone(float[] d, float f, float dur, float delay, float vol, int wave)
    {
      int s0 = (int)(delay * RATE), cnt = (int)(dur * RATE);
      if (cnt <= 0 || s0 < 0) return;
      const int ATK = 132;
      float k = Mathf.Pow(0.001f, 1f / cnt), env = 1f, ph = 0f, inc = f / RATE;
      for (int i = 0; i < cnt && s0 + i < d.Length; i++)
      {
        float a = i < ATK ? i / (float)ATK : 1f;
        d[s0 + i] += Wave(wave, ph) * vol * env * a;
        env *= k; ph += inc; if (ph >= 1f) ph -= 1f;
      }
    }

    static float[] ToneBuf(Tone[] tones, float minLen)
    {
      float len = minLen; foreach (var t in tones) len = Mathf.Max(len, t.delay + t.dur);
      var data = new float[Mathf.CeilToInt(len * RATE) + 1];
      foreach (var t in tones) AddTone(data, t.f, t.dur, t.delay, t.vol, t.wave);
      return data;
    }

    static float[][] Tones(Tone[] tones) { return One(ToneBuf(tones, 0f)); }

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

    // --- new M1 builders (recipes from docs/studio/wave1/sound-designer.md)

    /// <summary>Danger sting: two minor-second square stabs plus a hard hit. Distinct from the soft uiDeny.</summary>
    static float[] BuildAlert()
    {
      uint s = Seed(1100u);
      var d = Buf(0.34f);
      AddTone(d, 622f, 0.1f, 0f, 0.25f, 0); AddTone(d, 659f, 0.1f, 0f, 0.25f, 0);
      AddTone(d, 622f, 0.14f, 0.14f, 0.25f, 0); AddTone(d, 659f, 0.14f, 0.14f, 0.25f, 0);
      Burst(d, 0f, 1, 3000f, 0.7f, 0.6f, 0.004f, ref s);
      Master(d, 1.5f);
      return d;
    }

    static float[] BuildPhone(bool open)
    {
      uint s = Seed(open ? 1200u : 1201u);
      var d = Buf(0.09f);
      Glide(d, 0f, 0.075f, open ? 600f : 1200f, open ? 1200f : 600f, 3, 0.6f, 0f);
      Burst(d, 0f, 1, 4000f, 0.7f, 0.5f, 0.002f, ref s);
      Master(d, 1.1f);
      return d;
    }

    static float[] BuildTalk(int i)
    {
      float[] mul = { 1f, 1.06f, 0.94f };
      var d = Buf(0.045f);
      AddTone(d, 330f * mul[i], 0.04f, 0f, 0.5f, 2);
      return d;
    }

    static float[] BuildBag()
    {
      uint s = Seed(1300u);
      var d = Buf(0.68f);
      Scrape(d, 0f, 0.25f, 2500f, 0.8f, 0.6f, ref s);
      Mode(d, 0.28f, 140f, 0.7f, 0.04f);
      AddTone(d, 784f, 0.12f, 0.33f, 0.12f, 2); AddTone(d, 988f, 0.12f, 0.43f, 0.12f, 2); AddTone(d, 1175f, 0.15f, 0.53f, 0.12f, 2);
      Master(d, 1.2f);
      return d;
    }

    static float[] BuildDebtCleared()
    {
      var d = ToneBuf(new[] { T(523, 0.2f, 0, 0.22f, 2), T(659, 0.2f, 0.12f, 0.22f, 2), T(784, 0.2f, 0.24f, 0.22f, 2), T(1046, 0.4f, 0.36f, 0.22f, 2) }, 0.9f);
      Mode(d, 0.36f, 2093f, 0.12f, 0.3f);
      Master(d, 1.1f);
      return d;
    }

    static float[] BuildWhoosh(int i)
    {
      uint s = Seed(1400u + (uint)i);
      float v = 1f + N(ref s) * 0.08f;
      var d = Buf(0.16f);
      Swish(d, 0f, 0.15f, 600f * v, 1800f * v, 1.2f, 1.5f, ref s);
      AddNoise(d, 0f, 0.16f, 0.3f, ref s);
      Master(d, 1.1f);
      return d;
    }

    /// <summary>Meaty cartoon punch: low thump, slap, skin snap. pm scales every frequency (0.8 = the player getting hit).</summary>
    static float[] BuildPunch(uint seed, float pm)
    {
      uint s = Seed(seed);
      float v = (1f + N(ref s) * 0.08f) * pm;
      var d = Buf(0.18f);
      Mode(d, 0f, 95f * v, 0.9f, 0.04f);
      Burst(d, 0f, 0, 1400f * v, 0.7f, 1.2f, 0.012f, ref s);
      Burst(d, 0f, 2, 3000f * v, 2f, 0.4f, 0.003f, ref s);
      Master(d, 1.6f);
      return d;
    }

    static float[] BuildKO(int i)
    {
      uint s = Seed(1500u + (uint)i);
      float v = 1f + N(ref s) * 0.06f;
      var d = Buf(0.5f);
      Mode(d, 0f, 95f * v, 0.9f, 0.04f);
      Burst(d, 0f, 0, 1400f * v, 0.7f, 1.2f, 0.012f, ref s);
      Burst(d, 0f, 2, 3000f * v, 2f, 0.4f, 0.003f, ref s);
      Mode(d, 0.06f, 70f, 0.8f, 0.12f);
      Scrape(d, 0.08f, 0.15f, 600f, 1f, 0.5f, ref s);
      Glide(d, 0.22f, 0.25f, 300f, 600f, 3, 0.15f, 0.15f);   // cartoon "boing"
      Master(d, 1.5f);
      return d;
    }

    static float[] BuildPunchWall(int i)
    {
      uint s = Seed(1600u + (uint)i);
      float v = 1f + N(ref s) * 0.1f;
      var d = Buf(0.14f);
      Burst(d, 0f, 0, 2500f * v, 0.7f, 1.2f, 0.012f, ref s);
      Mode(d, 0f, 120f * v, 0.6f, 0.03f);
      AddTone(d, 220f, 0.1f, 0.02f, 0.1f, 1);                // "ow" (hurt at about -18 dB)
      Master(d, 1.3f);
      return d;
    }

    static float[] BuildSaleOffer(int i)
    {
      uint s = Seed(1700u + (uint)i);
      float v = 1f + N(ref s) * 0.05f;
      var d = Buf(0.3f);
      Scrape(d, 0f, 0.2f, 1800f * v, 1f, 0.6f, ref s);
      Mode(d, 0.05f, 3200f * v, 0.4f, 0.02f);
      Mode(d, 0.12f, 3350f * v, 0.35f, 0.02f);
      Master(d, 1.1f);
      return d;
    }

    static float[] BuildSaleAccept(int i)
    {
      uint s = Seed(1800u + (uint)i);
      var d = Buf(0.45f);
      Scrape(d, 0f, 0.08f, 3000f * (1f + i * 0.05f), 1f, 0.5f, ref s);
      AddTone(d, 880f, 0.08f, 0.1f, 0.12f, 0);
      AddTone(d, 1320f, 0.12f, 0.17f, 0.12f, 0);
      Master(d, 1.1f);
      return d;
    }

    static float[] BuildSaleRefuse(int i)
    {
      var d = Buf(0.3f);
      float v = i == 0 ? 1f : 0.94f;
      AddTone(d, 233f * v, 0.12f, 0f, 0.3f, 1);
      AddTone(d, 196f * v, 0.15f, 0.12f, 0.3f, 1);
      LowPass(d, 1200f);
      Master(d, 1.1f);
      return d;
    }

    static float[] BuildDial()
    {
      var d = Buf(0.5f);
      AddTone(d, 1336f, 0.08f, 0f, 0.3f, 3);
      AddTone(d, 1209f, 0.08f, 0.12f, 0.3f, 3);
      AddTone(d, 1477f, 0.08f, 0.24f, 0.3f, 3);
      return d;
    }

    static float[] BuildRobStart()
    {
      uint s = Seed(1900u);
      var d = Buf(0.5f);
      AddTone(d, 185f, 0.4f, 0f, 0.3f, 1);
      AddTone(d, 196f, 0.4f, 0f, 0.3f, 1);
      Burst(d, 0f, 1, 3000f, 0.7f, 1f, 0.004f, ref s);
      Master(d, 1.8f);
      return d;
    }

    static float[] BuildRobGrab(int i)
    {
      uint s = Seed(2000u + (uint)i);
      var d = Buf(0.3f);
      Scrape(d, 0f, 0.15f, 1500f * (1f + i * 0.08f), 1f, 0.6f, ref s);
      Mode(d, 0.15f, 160f, 0.7f, 0.04f);
      Master(d, 1.2f);
      return d;
    }

    /// <summary>Police whistle: two trilled blasts (2.8 -> 3.1 kHz, +/-100 Hz every 20 ms) with breath. glint adds the "known" 1760 Hz ping.</summary>
    static float[] BuildWhistle(uint seed, bool glint)
    {
      uint s = Seed(seed);
      float v = 1f + N(ref s) * 0.03f;
      float off = glint ? 0.07f : 0f;
      var d = Buf(0.6f + off);
      if (glint) AddTone(d, 1760f, 0.05f, 0f, 0.5f, 3);
      var bp = new BQ(); bp.Set(2, 3000f * v, 2f);
      for (int b = 0; b < 2; b++)
      {
        int s0 = (int)((off + b * 0.28f) * RATE), n = (int)(0.2f * RATE);
        float ph = 0f;
        for (int i = 0; i < n && s0 + i < d.Length; i++)
        {
          float t = i / (float)RATE;
          float fc = (2800f + 300f * (i / (float)n)) * v;
          float tr = ((int)(t / 0.02f) & 1) == 0 ? -100f : 100f;
          ph += (fc + tr) / RATE; if (ph >= 1f) ph -= 1f;
          float env = Mathf.Min(1f, i / (0.005f * RATE)) * Mathf.Min(1f, (n - i) / (0.02f * RATE));
          d[s0 + i] += (Mathf.Sin(ph * TWO_PI) * 0.7f + bp.Run(N(ref s)) * 0.25f) * env;
        }
      }
      Master(d, 1.2f);
      return d;
    }

    static float[] BuildSearchStart()
    {
      uint s = Seed(2100u);
      var d = Buf(0.6f);
      Burst(d, 0f, 2, 1800f, 3f, 1f, 0.05f, ref s);
      AddNoise(d, 0.05f, 0.25f, 0.4f, ref s);
      Burst(d, 0.32f, 1, 3000f, 0.7f, 0.8f, 0.002f, ref s);
      Master(d, 1.2f);
      return d;
    }

    static float[] BuildPat(int i)
    {
      uint s = Seed(2200u + (uint)i);
      var d = Buf(0.15f);
      Scrape(d, 0f, 0.15f, 1200f * (1f + N(ref s) * 0.1f), 0.9f, 0.6f, ref s);
      Master(d, 1.1f);
      return d;
    }

    static float[] BuildSearchFound()
    {
      var d = Buf(0.8f);
      AddTone(d, 110f, 0.6f, 0f, 0.3f, 1);
      AddTone(d, 117f, 0.6f, 0f, 0.3f, 1);
      Mode(d, 0.35f, 2600f, 0.8f, 0.01f);
      Mode(d, 0.35f, 4100f, 0.6f, 0.008f);
      Master(d, 1.4f);
      return d;
    }

    static float[] BuildStar(int hits)
    {
      uint s = Seed(2300u + (uint)hits);
      float[] f = { 392f, 466f, 554f };
      var d = Buf(hits == 1 ? 0.5f : hits == 2 ? 0.6f : 0.75f);
      for (int h = 0; h < hits; h++)
      {
        float t = h * 0.12f;
        Mode(d, t, 98f, 0.9f, 0.1f);
        AddTone(d, f[h], 0.15f, t, 0.3f, 0);
      }
      if (hits == 3) Burst(d, 0.24f, 0, 200f, 0.7f, 1.5f, 0.1f, ref s);
      Master(d, 1.6f);
      return d;
    }

    static float[] BuildStarsCleared()
    {
      uint s = Seed(2400u);
      var d = Buf(0.8f);
      AddTone(d, 523f, 0.6f, 0f, 0.2f, 2);
      AddTone(d, 659f, 0.6f, 0f, 0.2f, 2);
      AddTone(d, 784f, 0.6f, 0f, 0.2f, 2);
      AddNoise(d, 0f, 0.5f, 0.2f, ref s);
      Master(d, 1.1f);
      return d;
    }

    /// <summary>Seamless siren loop: triangle wail 650 -> 900 -> 650 Hz over period (mean 775 Hz, so phase closes exactly).</summary>
    static float[] BuildSiren(float period)
    {
      int n = Mathf.RoundToInt(period * RATE);
      var d = new float[n];
      float ph = 0f;
      for (int i = 0; i < n; i++)
      {
        float u = i / (float)n;
        float f = 650f + 250f * (0.5f - 0.5f * Mathf.Cos(TWO_PI * u));
        float tri = 1f - 4f * Mathf.Abs(ph - 0.5f);
        d[i] = tri * 0.8f + Mathf.Sin(ph * 2f * TWO_PI) * 0.15f;
        ph += f / RATE; if (ph >= 1f) ph -= 1f;
      }
      return d;
    }

    static float[] BuildRadio(int i)
    {
      uint s = Seed(2500u + (uint)i);
      var d = Buf(0.5f);
      Burst(d, 0f, 2, 1800f, 3f, 1f, 0.05f, ref s);
      for (int j = 0; j < 3; j++)
      {
        float t = 0.12f + j * 0.09f + N(ref s) * 0.01f;
        float f = 1000f + (N(ref s) * 0.5f + 0.5f) * 1000f;
        Burst(d, t, 2, f, 3f, 0.7f, 0.02f, ref s);
      }
      Master(d, 1.3f);
      return d;
    }

    static float[] BuildHideEnter()
    {
      uint s = Seed(2600u);
      var d = Buf(0.3f);
      Glide(d, 0f, 0.25f, 400f, 200f, 3, 0.6f, 0f);
      AddNoise(d, 0f, 0.3f, 0.3f, ref s);
      Master(d, 1.1f);
      return d;
    }

    /// <summary>2 s hide hum loop: 110 + 165 Hz with a 0.5 Hz swell and soft air, crossfaded to loop.</summary>
    static float[] BuildHideLoop()
    {
      uint s = Seed(2700u);
      int n = 2 * RATE, x = (int)(0.1f * RATE);
      var d = new float[n + x];
      float lp = 0f;
      for (int i = 0; i < d.Length; i++)
      {
        float t = i / (float)RATE;
        float sw = 0.75f + 0.25f * Mathf.Sin(TWO_PI * 0.5f * t);
        lp += (N(ref s) - lp) * 0.05f;
        d[i] = (Mathf.Sin(TWO_PI * 110f * t) * 0.5f + Mathf.Sin(TWO_PI * 165f * t) * 0.25f) * sw + lp * 0.6f;
      }
      return MakeLoop(d, n);
    }

    static float[] BuildKnownOn()
    {
      var d = Buf(0.75f);
      AddTone(d, 622f, 0.25f, 0f, 0.3f, 2);
      AddTone(d, 523f, 0.35f, 0.25f, 0.3f, 2);
      Normalize(d, 1f);
      Tail(d, new[] { 0.05f, 0.09f }, new[] { 0.25f, 0.15f }, 0.031f, 0.4f, 0.2f, 0.3f);
      Master(d, 1.1f);
      return d;
    }

    static float[] BuildKnownFade()
    {
      var d = Buf(0.5f);
      AddTone(d, 523f, 0.2f, 0f, 0.25f, 2);
      AddTone(d, 784f, 0.3f, 0.15f, 0.25f, 2);
      Mode(d, 0.15f, 1568f, 0.12f, 0.2f);
      Master(d, 1.1f);
      return d;
    }

    static float[] BuildRegister(int i)
    {
      uint s = Seed(2800u + (uint)i);
      float v = 1f + N(ref s) * 0.03f;
      var d = Buf(0.8f);
      Burst(d, 0f, 2, 2500f * v, 2f, 1f, 0.004f, ref s);
      Mode(d, 0.08f, 180f * v, 0.6f, 0.05f);
      Mode(d, 0.1f, 2093f * v, 0.5f, 0.25f);
      Mode(d, 0.1f, 3136f * v, 0.3f, 0.18f);
      Mode(d, 0.1f, 4186f * v, 0.2f, 0.1f);
      Master(d, 1.2f);
      return d;
    }

    static float[] BuildDoorBell()
    {
      uint s = Seed(2900u);
      var d = Buf(1.0f);
      Scrape(d, 0f, 0.2f, 300f, 2f, 0.5f, ref s);
      Mode(d, 0.2f, 1568f, 0.5f, 0.4f);
      Mode(d, 0.2f, 2350f, 0.3f, 0.4f);
      Mode(d, 0.2f, 3136f, 0.2f, 0.4f);
      Master(d, 1.1f);
      return d;
    }

    static float[] BuildDoorShut(int i)
    {
      uint s = Seed(3000u + (uint)i);
      var d = Buf(0.25f);
      Mode(d, 0f, 110f * (1f + i * 0.06f), 0.8f, 0.05f);
      Burst(d, 0f, 0, 800f, 0.7f, 1f, 0.01f, ref s);
      Master(d, 1.3f);
      return d;
    }

    /// <summary>Register cha-ching, then the reload's slide pull + release at 0.5 s: a level-up moment.</summary>
    static float[] BuildPistolBuy()
    {
      var d = Buf(1.0f);
      float[] reg = BuildRegister(0);
      for (int i = 0; i < reg.Length && i < d.Length; i++) d[i] += reg[i] * 0.8f;
      float[] rl = BuildReload(71u);
      int a = (int)(1.0f * RATE), b = (int)(1.3f * RATE), o = (int)(0.45f * RATE);
      for (int i = a; i < b && i < rl.Length && o + i - a < d.Length; i++) d[o + i - a] += rl[i] * 0.9f;
      Master(d, 1.2f);
      return d;
    }

    static float[] BuildEquipPistol()
    {
      uint s = Seed(3100u);
      var d = Buf(0.2f);
      Burst(d, 0f, 2, 2000f, 2f, 1f, 0.004f, ref s);
      Mode(d, 0f, 1200f, 0.4f, 0.02f);
      Master(d, 1.2f);
      return d;
    }

    static float[] BuildEquipFists()
    {
      uint s = Seed(3200u);
      var d = Buf(0.2f);
      Burst(d, 0f, 2, 3500f, 3f, 1f, 0.002f, ref s);
      Burst(d, 0.04f, 2, 3300f, 3f, 0.9f, 0.002f, ref s);
      Master(d, 1.2f);
      return d;
    }

    static float[] BuildSaveChime()
    {
      var d = Buf(0.5f);
      AddTone(d, 784f, 0.2f, 0f, 0.25f, 2);
      AddTone(d, 1046f, 0.3f, 0.12f, 0.25f, 2);
      Mode(d, 0.12f, 2093f, 0.12f, 0.2f);
      Master(d, 1.1f);
      return d;
    }

    static float[] BuildStepRoad(int i)
    {
      uint s = Seed(3300u + (uint)i);
      float v = 1f + N(ref s) * 0.06f;
      var d = Buf(0.07f);
      Burst(d, 0f, 0, 2500f * v, 0.7f, 1f, 0.008f, ref s);
      Mode(d, 0f, 140f * v, 0.5f, 0.015f);
      Master(d, 1.1f);
      return d;
    }

    static float[] BuildStepSand(int i)
    {
      uint s = Seed(3400u + (uint)i);
      var d = Buf(0.12f);
      AddNoise(d, 0f, 0.12f, 0.5f, ref s);
      Burst(d, 0f, 2, 1100f * (1f + N(ref s) * 0.08f), 0.7f, 0.8f, 0.03f, ref s);
      Master(d, 1.1f);
      return d;
    }

    static float[] BuildStepGrass(int i)
    {
      uint s = Seed(3500u + (uint)i);
      var d = Buf(0.1f);
      Scrape(d, 0f, 0.08f, 2200f * (1f + N(ref s) * 0.1f), 1f, 0.7f, ref s);
      Master(d, 1.1f);
      return d;
    }

    static float[] BuildStepWood(int i)
    {
      uint s = Seed(3600u + (uint)i);
      float v = 1f + N(ref s) * 0.06f;
      var d = Buf(0.1f);
      Mode(d, 0f, 190f * v, 0.7f, 0.03f);
      Burst(d, 0f, 0, 1200f * v, 0.7f, 1f, 0.006f, ref s);
      Master(d, 1.1f);
      return d;
    }

    static float[] BuildLand()
    {
      uint s = Seed(3700u);
      var d = Buf(0.2f);
      Burst(d, 0f, 0, 2500f, 0.7f, 1.5f, 0.008f, ref s);
      Mode(d, 0f, 140f, 0.75f, 0.015f);
      Mode(d, 0f, 80f, 0.8f, 0.05f);
      Master(d, 1.2f);
      return d;
    }
  }
}
