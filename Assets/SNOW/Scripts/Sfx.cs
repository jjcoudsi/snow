// PROTOTYPE - NOT FOR PRODUCTION
// SNOW's placeholder sounds and music, synthesised in code (tones, filtered noise, modal
// partials, additive plucks), so the game needs no audio files. Replace with real sounds later.
// Layout: registration (mix dB, bus, priority, spatial settings, cooldowns) -> public API
// (one-shots, footsteps, loops, siren, music state, ducking, volume/mute) -> voice pools
// (6 player 2D, 4 UI 2D, 2 alert 2D, 16 world 3D, 1 voice per loop id) -> per-frame Tick
// (driven by the hidden SfxDriver component) -> synthesis helpers -> clip builders -> music.
// Music: 120 BPM, E, 8-bar (16 s) stems rendered on a worker thread at start-up, played
// sample-locked from one DSP start time; SetMusicState only changes stem gains, on the beat.
// Cosmetic randomness (variant order, pitch jitter, noise) uses its own seeded generators and
// never touches gameplay randomness.
using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

namespace Snow
{
  public class Sfx
  {
    const int RATE = 44100;
    const float TWO_PI = Mathf.PI * 2f;
    const int BUS_PLAYER = 0, BUS_UI = 1, BUS_WORLD = 2, BUS_ALERT = 3;
    const float SHELL_DELAY = 0.32f;      // casing reaches the ground after the shot
    const float WORLD_AS_2D_DB = -6f;     // world sound played without a position
    const float DUCK_SHOT_DB = -6f, DUCK_COPSHOT_DB = -2.5f, COPSHOT_DUCK_RANGE = 40f;
    const float DUCK_HOLD = 0.08f, DUCK_RELEASE = 0.35f;
    const float LOOP_FADE = 0.15f;        // loop start/stop fade, seconds
    const float HIDE_WORLD_HF = 4000f;    // world bus HF cap while the hide loop runs
    const float MUSIC_DB = -10f;          // music bus level relative to master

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
    public static readonly string[] MusicStates = { "silent", "roam", "known", "suspicion", "search", "hiding", "star1", "star2", "star3", "lost" };

    class Snd
    {
      public AudioClip[] v;
      public float pMin = 1f, pMax = 1f, gainDb, jitterDb;
      public int bus, prio = 128;
      public bool linear, loop;
      public float minD = 1f, maxD = 30f, hfAtMax = 3000f;
      public float cooldown, lastT = -100f;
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
      public float[] baseCut;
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
    readonly Pool player, ui, alert, world;
    readonly GameObject host;
    float master;
    readonly System.Random rng = new System.Random(1234);
    float duckDb, duckEnd = -100f;
    bool isMuted;
    LoopVoice hideLv;

    /// <summary>Mute everything. Setting it stops every playing and scheduled voice; loops and music resume on unmute.</summary>
    public bool muted
    {
      get { return isMuted; }
      set { if (isMuted == value) return; isMuted = value; if (value) StopAllVoices(); }
    }

    /// <summary>Master volume 0..1 for SFX and music (was fixed at construction). Applies to new one-shots, loops and music.</summary>
    public float Volume { get { return master; } set { master = Mathf.Clamp01(value); } }

    /// <summary>Music volume 0..1 on top of Volume (a settings slider).</summary>
    public float MusicVolume { get { return musicVol; } set { musicVol = Mathf.Clamp01(value); } }

    /// <summary>True once the music stems are rendered and playing.</summary>
    public bool MusicReady { get { return musicPlaying; } }

    /// <summary>Linear gain (0..1) of the current duck. Ducks on each shot or Duck() call, then recovers. Music applies it already.</summary>
    public float DuckGain { get { return Db(CurrentDuckDb()); } }

    public Sfx(GameObject host, float volume)
    {
      this.host = host;
      master = Mathf.Clamp01(volume);
      player = MakePool(host, 6, false);
      ui = MakePool(host, 4, false);
      alert = MakePool(host, 2, false);
      world = MakePool(host, 16, true);
      RegisterAll();
#if UNITY_EDITOR
      foreach (string id in AllIds) if (!sounds.ContainsKey(id)) Debug.LogWarning("Sfx: AllIds lists '" + id + "' but it is not registered.");
      foreach (string id in sounds.Keys) if (Array.IndexOf(AllIds, id) < 0) Debug.LogWarning("Sfx: '" + id + "' is registered but missing from AllIds.");
#endif
      SetupMusic();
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
      s = Reg("talkBlip", Vars(3, BuildTalk), BUS_UI, -20f, 130);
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
    public void PlayOnBeat(string name)
    {
      float delay = 0f;
      if (musicPlaying) { double now = AudioSettings.dspTime; delay = (float)(NextGrid(now, MusicGen.BEAT) - now); }
      Play2D(name, 1f, 0f, delay);
    }

    /// <summary>Plays a named sound once at a world position on a pooled 3D voice.</summary>
    public void PlayAt(string name, Vector3 pos) { PlayAt(name, pos, 1f); }

    /// <summary>Plays a named sound once at a world position with a pitch multiplier.</summary>
    public void PlayAt(string name, Vector3 pos, float pitch)
    {
      Snd s;
      if (isMuted || !sounds.TryGetValue(name, out s) || !Ready(s)) return;
      Fire(s, world, true, pos, 0f, pitch, 0f);
      After(name, true, pos);
    }

    /// <summary>One dialogue tick. speaker 0 = Dex (330 Hz); other values pick a stable customer voice (260-520 Hz).</summary>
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
      if (isMuted || !sounds.TryGetValue(name, out s) || !Ready(s)) return;
      Fire(s, PoolFor(s), false, Vector3.zero, delay, pitch, extraDb);
      After(name, false, Vector3.zero);
    }

    bool Ready(Snd s)
    {
      if (s.cooldown <= 0f) return true;
      float now = Time.unscaledTime;
      if (now - s.lastT < s.cooldown) return false;
      s.lastT = now;
      return true;
    }

    Pool PoolFor(Snd s) { return s.bus == BUS_UI ? ui : s.bus == BUS_ALERT ? alert : player; }

    void After(string name, bool spatial, Vector3 pos)
    {
      if (name == "shot")
      {
        Duck(DUCK_SHOT_DB);
        Snd sh;
        if (sounds.TryGetValue("shells", out sh)) Fire(sh, spatial ? world : player, spatial, pos, SHELL_DELAY, 1f, 0f);
      }
      else if (name == "copShot") { if (!spatial || ListenerDistance(pos) <= COPSHOT_DUCK_RANGE) Duck(DUCK_COPSHOT_DB); }
      else if (name == "starGain3") Duck(-4f, 0.75f);
      else if (name == "textDex" || name == "textOther" || name == "buzz" || name == "orderIn") Duck(-3f, 0.6f);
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

    // ------------------------------------------------------------------ public API: ducking, mute

    /// <summary>Ducks music by amount dB (sign ignored, e.g. 6 = -6 dB) for seconds, then releases over 0.35 s.</summary>
    public void Duck(float amount, float seconds)
    {
      float now = Time.unscaledTime;
      duckDb = Mathf.Min(CurrentDuckDb(), -Mathf.Abs(amount));
      duckEnd = Mathf.Max(duckEnd, now + Mathf.Max(0f, seconds));
    }

    void Duck(float depthDb) { Duck(depthDb, DUCK_HOLD); }

    float CurrentDuckDb()
    {
      float now = Time.unscaledTime;
      if (now < duckEnd) return duckDb;
      return duckDb * Mathf.Exp(-(now - duckEnd) / DUCK_RELEASE);
    }

    /// <summary>Stops every one-shot voice now (including delayed ones). Loops and music keep their state.</summary>
    public void StopAll() { StopAllVoices(); }

    void StopAllVoices()
    {
      StopPool(player); StopPool(ui); StopPool(alert); StopPool(world);
      for (int i = 0; i < loopList.Count; i++) { loopList[i].a.Stop(); loopList[i].gain = 0f; }
      if (stemSrc != null) for (int i = 0; i < stemSrc.Length; i++) stemSrc[i].volume = 0f;
      if (lickSrc != null) lickSrc.volume = 0f;
    }

    static void StopPool(Pool p) { for (int i = 0; i < p.v.Length; i++) p.v[i].Stop(); }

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
      a.volume = Mathf.Clamp01(master * Db(db));
      a.priority = s.prio;
      if (spatial)
      {
        a.transform.position = pos;
        a.rolloffMode = s.linear ? AudioRolloffMode.Linear : AudioRolloffMode.Logarithmic;
        a.minDistance = s.minD;
        a.maxDistance = s.maxD;
        float cut = DistanceCut(pos, s);
        p.baseCut[idx] = cut;
        p.lp[idx].cutoffFrequency = HideActive ? Mathf.Min(cut, HIDE_WORLD_HF) : cut;
      }
      if (delay > 0f) a.PlayDelayed(delay); else a.Play();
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

    // ------------------------------------------------------------------ per-frame tick (SfxDriver.Update)

    internal void Tick()
    {
      float dt = Time.unscaledDeltaTime;
      UpdateLoops(dt);
      UpdateWorldHf();
      TickMusic(dt);
    }

    void UpdateLoops(float dt)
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
        if (lv.spatial)
        {
          a.spatialBlend = 1f;
          a.transform.position = lv.pos;
          a.rolloffMode = s.linear ? AudioRolloffMode.Linear : AudioRolloffMode.Logarithmic;
          a.minDistance = s.minD;
          a.maxDistance = s.maxD;
          float cut = DistanceCut(lv.pos, s);          // per frame: loops move (AU-09)
          if (HideActive) cut = Mathf.Min(cut, HIDE_WORLD_HF);
          lv.lp.cutoffFrequency = cut;
        }
        else
        {
          a.spatialBlend = 0f;
          lv.lp.cutoffFrequency = 22000f;
          if (s.bus == BUS_WORLD) db += WORLD_AS_2D_DB;
        }
        a.volume = Mathf.Clamp01(master * Db(db) * lv.gain);
      }
    }

    void UpdateWorldHf()
    {
      bool hide = HideActive;
      for (int i = 0; i < world.v.Length; i++)
      {
        if (!world.v[i].isPlaying) continue;
        float c = world.baseCut[i];
        world.lp[i].cutoffFrequency = hide ? Mathf.Min(c, HIDE_WORLD_HF) : c;
      }
    }

    // ------------------------------------------------------------------ music: state machine

    const int ST_SILENT = 0, ST_ROAM = 1, ST_KNOWN = 2, ST_SUSP = 3, ST_SEARCH = 4, ST_HIDING = 5, ST_STAR1 = 6, ST_STAR2 = 7, ST_STAR3 = 8, ST_LOST = 9;
    static readonly int[] RANK = { 0, 1, 2, 3, 4, 4, 5, 6, 7, 1 };
    const float X = -200f;   // stem off
    // Stems: 0 S1 bed major, 1 S1 bed minor, 2 S2 walking bass major, 3 S2 walking bass minor, 4 S2 driving bass,
    //        5 S3 kit-lite, 6 S4 lead, 7 S5 tension, 8 S6 kit-full, 9 S7 chase lead, 10 S8 heavy.
    static readonly float[][] STATE_DB =
    {
      new[] { X, X, X, X, X, X, X, X, X, X, X },                   // silent
      new[] { 0f, X, 0f, X, X, -3f, -6f, X, X, X, X },             // roam
      new[] { X, 0f, X, 0f, X, -6f, X, -15f, X, X, X },            // known (minor bed)
      new[] { 0f, X, 0f, X, X, -6f, -12f, 0f, X, X, X },           // suspicion (S5 scaled by SetSuspicion)
      new[] { -6f, X, 0f, X, X, X, X, 0f, X, X, X },               // search
      new[] { X, X, X, -6f, X, X, X, -9f, X, X, X },               // hiding (music LP 800 Hz)
      new[] { X, -6f, X, X, 0f, X, X, -3f, -3f, X, X },            // star1
      new[] { X, -9f, X, X, 0f, X, X, -6f, 0f, -3f, X },           // star2
      new[] { X, -12f, X, X, 0f, X, X, -6f, 0f, 0f, -9f },         // star3
      new[] { 0f, X, 0f, X, X, -6f, X, X, X, X, X },               // lost (resolve lick, then roam)
    };
    static readonly float[] STEM_TRIM_DB = { -4f, -4f, -3f, -3f, -3f, -8f, -5f, -6f, -5f, -6f, -7f };
    const float HOLD_BEFORE_DROP = 6f, FADE_UP = 0.25f, FADE_DOWN = 4f;

    AudioSource[] stemSrc;
    AudioLowPassFilter[] stemLp;
    AudioSource lickSrc;
    readonly float[] gFrom = new float[MusicGen.STEMS], gTo = new float[MusicGen.STEMS], gDur = new float[MusicGen.STEMS];
    readonly double[] gT0 = new double[MusicGen.STEMS];
    readonly float[] stemTrim = new float[MusicGen.STEMS];
    float musicVol = 1f, suspicion, lpCur = 22000f;
    int reqState = ST_ROAM, lastReq = ST_ROAM, curState = -1, pendState = -1;
    double pendAt, stateSince, dspStart;
    float pendFade;
    bool musicPlaying;

    // render hand-off (worker thread -> main thread)
    float[][] musicData;
    volatile bool musicRendered;
    volatile string musicError;
    int clipsMade, renderIdx;
    AudioClip[] musicClips;
    bool renderOnMain = false;

    /// <summary>
    /// Sets the music state: "roam", "suspicion", "search", "star1", "star2", "star3", "hiding", "known", "lost"
    /// (1-bar resolve lick on the next downbeat, then roam) or "silent". Safe to call every frame.
    /// Escalation lands on the next beat (0.25 s fade); de-escalation waits until the state has held 6 s,
    /// then lands on the next bar with a 4 s fade.
    /// </summary>
    public void SetMusicState(string state)
    {
      int st = -1;
      for (int i = 0; i < MusicStates.Length; i++) if (string.Equals(state, MusicStates[i], StringComparison.OrdinalIgnoreCase)) { st = i; break; }
      if (st < 0 || st == lastReq) return;
      lastReq = st;
      reqState = st;
    }

    /// <summary>Suspicion meter 0..1: in the "suspicion" state it raises the tension stem and closes the music low-pass (8 kHz to 2 kHz).</summary>
    public void SetSuspicion(float meter01) { suspicion = Mathf.Clamp01(meter01); }

    void SetupMusic()
    {
      var root = new GameObject("SfxMusic");
      root.transform.SetParent(host.transform, false);
      stemSrc = new AudioSource[MusicGen.STEMS];
      stemLp = new AudioLowPassFilter[MusicGen.STEMS];
      for (int i = 0; i < MusicGen.STEMS; i++)
      {
        var go = new GameObject("Stem" + i);
        go.transform.SetParent(root.transform, false);
        AudioSource a = go.AddComponent<AudioSource>();
        a.playOnAwake = false; a.loop = true; a.spatialBlend = 0f; a.priority = 8; a.volume = 0f;
        stemSrc[i] = a;
        stemLp[i] = go.AddComponent<AudioLowPassFilter>();
        stemLp[i].cutoffFrequency = 22000f;
        stemTrim[i] = Db(STEM_TRIM_DB[i]);
      }
      var lg = new GameObject("Lick");
      lg.transform.SetParent(root.transform, false);
      lickSrc = lg.AddComponent<AudioSource>();
      lickSrc.playOnAwake = false; lickSrc.loop = false; lickSrc.spatialBlend = 0f; lickSrc.priority = 8;
      musicClips = new AudioClip[MusicGen.COUNT];
#if UNITY_WEBGL && !UNITY_EDITOR
      renderOnMain = true;
      musicData = new float[MusicGen.COUNT][];
#else
      ThreadPool.QueueUserWorkItem(RenderWorker);
#endif
    }

    void RenderWorker(object unused)
    {
      try
      {
        var r = new float[MusicGen.COUNT][];
        for (int i = 0; i < MusicGen.COUNT; i++) r[i] = MusicGen.Render(i);
        musicData = r;
      }
      catch (Exception e) { musicError = e.ToString(); }
      musicRendered = true;
    }

    void TickMusic(float dt)
    {
      if (!musicPlaying) MusicSetupStep();
      double now = AudioSettings.dspTime;
      UpdateMusicState(now);
      if (!musicPlaying) return;

      // Low-pass by state, smoothed.
      float lpTarget = 22000f;
      if (curState == ST_HIDING) lpTarget = 800f;
      else if (curState == ST_SUSP) lpTarget = 8000f * Mathf.Pow(0.25f, suspicion);
      lpCur = Mathf.Exp(Mathf.Lerp(Mathf.Log(lpCur), Mathf.Log(lpTarget), Mathf.Min(1f, dt * 3f)));

      float bus = isMuted ? 0f : master * musicVol * Db(MUSIC_DB) * DuckGain;
      for (int i = 0; i < MusicGen.STEMS; i++)
      {
        float g = StemGain(i, now) * stemTrim[i];
        if (i == 7 && curState == ST_SUSP) g *= Db(-12f + 12f * suspicion);
        stemSrc[i].volume = Mathf.Clamp01(bus * g);
        stemLp[i].cutoffFrequency = lpCur;
      }
      lickSrc.volume = isMuted ? 0f : Mathf.Clamp01(master * musicVol * Db(MUSIC_DB - 2f));
    }

    void MusicSetupStep()
    {
      if (musicError != null) { Debug.LogWarning("Sfx: music render failed, music disabled.\n" + musicError); musicError = null; renderIdx = int.MaxValue; return; }
      if (renderOnMain && !musicRendered)
      {
        // WebGL has no threads: render one stem per frame.
        if (renderIdx < MusicGen.COUNT) musicData[renderIdx] = MusicGen.Render(renderIdx);
        renderIdx++;
        if (renderIdx >= MusicGen.COUNT) musicRendered = true;
        return;
      }
      if (!musicRendered || musicData == null) return;
      if (clipsMade < MusicGen.COUNT)
      {
        // One clip per frame keeps the main-thread upload hitch small.
        float[] d = musicData[clipsMade];
        AudioClip c = AudioClip.Create("music_" + clipsMade, d.Length, 1, MusicGen.MR, false);
        c.SetData(d, 0);
        musicClips[clipsMade] = c;
        musicData[clipsMade] = null;
        clipsMade++;
        return;
      }
      musicData = null;
      for (int i = 0; i < MusicGen.STEMS; i++) stemSrc[i].clip = musicClips[i];
      lickSrc.clip = musicClips[MusicGen.LICK];
      dspStart = AudioSettings.dspTime + 0.2;
      for (int i = 0; i < MusicGen.STEMS; i++) stemSrc[i].PlayScheduled(dspStart);
      musicPlaying = true;
      curState = -1;                       // apply the requested state from silence
      for (int i = 0; i < MusicGen.STEMS; i++) { gFrom[i] = 0f; gTo[i] = 0f; gT0[i] = 0; gDur[i] = 1f; }
    }

    double NextGrid(double dsp, double grid)
    {
      if (!musicPlaying) return dsp;
      double k = Math.Ceiling((dsp - dspStart) / grid - 1e-6);
      if (k < 0) k = 0;
      return dspStart + k * grid;
    }

    float StemGain(int i, double now)
    {
      float u = gDur[i] <= 0f ? 1f : Mathf.Clamp01((float)((now - gT0[i]) / gDur[i]));
      return gFrom[i] + (gTo[i] - gFrom[i]) * u;
    }

    void UpdateMusicState(double now)
    {
      if (!musicPlaying) { curState = -1; pendState = -1; if (reqState == ST_LOST) reqState = ST_ROAM; return; }
      if (pendState >= 0 && now >= pendAt) { ApplyState(pendState, pendFade, now); pendState = -1; }
      if (curState == ST_LOST && reqState == ST_LOST && now >= stateSince + MusicGen.BAR) reqState = ST_ROAM;

      int want = reqState;
      if (want == curState) { if (pendState >= 0) CancelPending(); return; }
      if (pendState == want) return;
      if (pendState >= 0) CancelPending();

      bool up = curState < 0 || curState == ST_LOST || want == ST_HIDING || want == ST_SILENT || RANK[want] > RANK[curState];
      if (want == ST_LOST)
      {
        pendAt = NextGrid(now, MusicGen.BAR);
        pendFade = 1f;
        lickSrc.PlayScheduled(pendAt);
      }
      else if (up)
      {
        pendAt = curState < 0 ? now : NextGrid(now, MusicGen.BEAT);
        pendFade = curState < 0 ? 1f : FADE_UP;
      }
      else
      {
        pendAt = NextGrid(Math.Max(now, stateSince + HOLD_BEFORE_DROP), MusicGen.BAR);
        pendFade = FADE_DOWN;
      }
      pendState = want;
    }

    void CancelPending()
    {
      if (pendState == ST_LOST && lickSrc != null) lickSrc.Stop();
      pendState = -1;
    }

    void ApplyState(int st, float fade, double now)
    {
      float[] db = STATE_DB[st];
      for (int i = 0; i < MusicGen.STEMS; i++)
      {
        gFrom[i] = StemGain(i, now);
        gTo[i] = db[i] <= X ? 0f : Db(db[i]);
        gT0[i] = now;
        gDur[i] = fade;
      }
      curState = st;
      stateSince = now;
    }

    // ------------------------------------------------------------------ synthesis helpers

    struct BQ
    {
      float b0, b1, b2, a1, a2, x1, x2, y1, y2;

      /// <summary>RBJ biquad at 44.1 kHz. type 0 low-pass, 1 high-pass, 2 band-pass (constant peak). Keeps state.</summary>
      public void Set(int type, float f, float q) { SetR(type, f, q, RATE); }

      /// <summary>RBJ biquad at a given sample rate.</summary>
      public void SetR(int type, float f, float q, int rate)
      {
        f = Mathf.Clamp(f, 20f, rate * 0.45f);
        float w = TWO_PI * f / rate, cs = Mathf.Cos(w), al = Mathf.Sin(w) / (2f * q), a0 = 1f + al;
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

    /// <summary>Crossfades the extra tail (src.Length - n samples) into the head so the n-sample result loops seamlessly.</summary>
    static float[] MakeLoop(float[] src, int n)
    {
      int x = src.Length - n;
      var o = new float[n];
      for (int i = 0; i < n; i++) o[i] = src[i];
      for (int i = 0; i < x; i++) { float w = i / (float)x; o[i] = src[i] * w + src[n + i] * (1f - w); }
      return o;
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
      for (int i = 0; i < d.Length; i++) { float a = Math.Abs(d[i]); if (a > m) m = a; }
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

    // ------------------------------------------------------------------ music synthesis (worker thread; pure math, no Unity API)

    /// <summary>
    /// Code-made surf-pop stems: 120 BPM, E, 8 bars (16 s) at 32 kHz mono. Roam stems use I-bVII-IV-I (E D A E),
    /// chase/known stems the minor Em C D B; the tension stem is an E pedal so it sits over both.
    /// Notes ring past the loop end wrap to the start, so every stem loops seamlessly.
    /// </summary>
    static class MusicGen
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

  /// <summary>Hidden per-frame driver for Sfx (loops, siren distance filter, music state and stem gains). Added by Sfx itself.</summary>
  sealed class SfxDriver : MonoBehaviour
  {
    internal Sfx owner;
    void Update() { if (owner != null) owner.Tick(); }
  }
}
