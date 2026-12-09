// PROTOTYPE - NOT FOR PRODUCTION
// SNOW, first person, in Unity: walk a chunky cartoon beach town, buy bricks, pack Snowcap six-packs,
// take orders on a pull-out phone, sell, launder, hire a dealer, and dodge or fight the police before
// Vince's debt is due.
// W2-09: SnowGame is the composition root and the only MonoBehaviour Update in the game. It builds the
// plain controllers (Assets/SNOW/Scripts/Game/**), runs the scene flow, ticks the controllers once per
// frame and the Sim (Assets/SNOW/Scripts/Sim/**, legacy rules) at 20 Hz through a FixedTicker, and
// drains the Sim's events once per frame. Rules live in the Sim; looks and input live in the controllers.
using System.Collections.Generic;
using UnityEngine;
using Snow.Game;
using Snow.Sim;
using Snow.Sim.Story;
using Snow.Sim.Text;

namespace Snow
{
  public class SnowGame : MonoBehaviour
  {
    [Tooltip("Tuning values. Leave empty to use the defaults in SnowConfig.cs.")]
    public SnowConfig config;

    [Tooltip("Key and mouse bindings. Empty = Resources/Input/Snow.inputactions (editor and builds).")]
    public UnityEngine.InputSystem.InputActionAsset input;

    public enum Scene { Title, Play, Pause, Summary, Over, Results }
    public Scene scene = Scene.Title;

    GameContext _x;
    readonly List<SimEvent> _drain = new List<SimEvent>(64);

    /// <summary>Makes sure a SnowGame exists when any scene starts, so pressing Play just works.</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoStart()
    {
      if (Object.FindObjectsByType<SnowGame>().Length == 0) new GameObject("SNOW").AddComponent<SnowGame>();
    }

    void Awake()
    {
      var C = config != null ? config : ScriptableObject.CreateInstance<SnowConfig>();
      Shapes.Init();
      // the scene's own camera and lights would fight ours
      foreach (var c in Object.FindObjectsByType<Camera>()) c.gameObject.SetActive(false);
      foreach (var l in Object.FindObjectsByType<Light>()) l.gameObject.SetActive(false);
      LoadStrings();
      SnowInput.Init(input);

      _x = new GameContext
      {
        C = C, FxRng = new Pcg32((ulong)Mathf.Max(0, C.seed), 0x5EED), Sim = new SimHost(),
        Motor = new PlayerMotor(), Look = new PlayerLook(), Combat = new CombatController(), Feel = new WeaponFeel(),
        Fx = new CombatFx(), Cops = new CopDirector(), View = new WorldView(), Interact = new InteractionSystem(), Hud = new HudPresenter(),
      };
      _x.View.Init(_x);  // lighting, town, dynamic root, job marker
      var camGo = new GameObject("Player Camera");
      _x.Cam = camGo.AddComponent<Camera>();
      _x.Cam.nearClipPlane = 0.03f; _x.Cam.farClipPlane = 500; _x.Cam.fieldOfView = C.fov;
      _x.Cam.clearFlags = CameraClearFlags.SolidColor;
      camGo.AddComponent<AudioListener>();
      camGo.tag = "MainCamera";
      _x.Mood = gameObject.AddComponent<MoodDirector>(); _x.Mood.Init(_x);  // M1-21: sun, ambient, fog, sky, volumes
      _x.Save = new Autosaver(); _x.Save.Init(_x);
      _x.M1 = new M1Driver(); _x.M1.Init(_x);
      _x.Street = new StreetController(); _x.Street.Init(_x);
      _x.Ui = new UiDriver(); _x.Ui.Init(_x);
      _x.Feel.Init(_x);  // view models hang off the camera
      _x.Sfx = new Sfx(gameObject, C.volume);
      _x.Settings = SettingsController.Boot(_x);  // M1-18: after Sfx and Mood, before PlayerMotor.Init
      _x.Fx.Init(_x); _x.Look.Init(_x); _x.Combat.Init(_x); _x.Cops.Init(_x); _x.Interact.Init(_x); _x.Hud.Init(_x);
      HudOwner.Attach(gameObject, _x);  // M1-17 UI Toolkit views (IMGUI stays as the fallback)
      _x.Motor.Init(_x);
#if DEVELOPMENT_BUILD || UNITY_EDITOR
      Snow.Game.DevTools.DevPanel.Attach(gameObject, _x);
#endif
      ResetRun();
      scene = Scene.Title; _x.Hud.TitleCanContinue = _x.Save.LatestSlot() != null;
      Time.timeScale = 0f;  // physics (shells, mags, bodies) only runs in Play
    }

    static void LoadStrings()
    {
      Loc.Log = Debug.LogWarning;
      var ta = Resources.Load<TextAsset>("Data/strings/en");
      if (ta == null) { Debug.LogWarning("SNOW: Resources/Data/strings/en.json not found; texts show their ids."); return; }
      try { Loc.Load(ta.text); }
      catch (System.Exception e) { Debug.LogWarning("SNOW: could not load en.json: " + e.Message); }
    }

    /// <summary>After Awake built the town and spots: bake the NavMesh once and check the sidewalk graph (M1-11).</summary>
    void Start()
    {
      if (_x == null || _x.Sim.State == null) return;
      _x.Nav = new TownNavMesh();
      if (_x.Nav.Bake(_x.WorldMask)) _x.Nav.VerifyGraph(_x.Sim.Graph);
      else Debug.LogWarning("SNOW: NavMesh bake failed; cops keep their grid moves.");
    }

    void OnDisable() { Time.timeScale = 1f; }
    void OnDestroy() { SnowInput.Shutdown(); }

    // clicking back into the window (or the editor's Game view) must not also fire
    void OnApplicationFocus(bool focused) { if (focused && _x != null) _x.LockClick = true; }

    void OnGUI() { if (_x == null || _x.Sim.State == null) return; if (HudOwner.DrawImgui(scene)) _x.Hud.Draw(scene); if (scene == Scene.Play) ArrestRing.Draw(_x); }

    // ---- run flow -------------------------------------------------------------------------------

    /// <summary>A fresh run, or (with <paramref name="loaded"/>) the run a save rebuilt; the world resets either way.</summary>
    void ResetRun(Snow.Sim.Save.LoadResult loaded = null)
    {
      _x.Fx.Clear();
      _x.Cops.Clear();
      _x.View.ResetRun();
      if (loaded == null) _x.Sim.NewGame(_x.C); else _x.Sim.LoadM1(_x.C, loaded.Data.State);
      if (_x.Sim.IsM1) _x.M1.ResetRun();
      _x.Interact.ResetRun();
      _x.Street.ResetRun();
      _x.Hud.ResetRun();
      _x.Save.ResetRun();
      _x.Combat.Reset();
      _x.Motor.PlaceAtMotel();
      _x.Cops.SpawnPatrols();
      _x.T = 0;
      _x.Save.NoteLoaded(loaded);
    }

    /// <summary>Summary screen → the next morning.</summary>
    void NextDay()
    {
      _x.Sim.NextDay();
      _x.Save.OnDayStart();
      _x.Motor.PlaceAtMotel();
      _x.Combat.ResetHealth();
      _x.Cops.SpawnPatrols();
    }

    /// <summary>Health ran out: Tess drags you home (the Sim takes the cash, bag and time).</summary>
    void Blackout()
    {
      _x.Sim.Blackout();
      _x.Motor.PlaceAtMotel();
      _x.Combat.ResetHealth();
    }

    /// <summary>Dev: start a fresh run now (after a mode switch).</summary>
    public void RestartRun() { ResetRun(); GoTo(Scene.Play); }

    void GoTo(Scene s)
    {
      scene = s;
      bool locked = s == Scene.Play;
      Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
      Cursor.visible = !locked;
      Time.timeScale = locked ? 1f : 0f;
      _x.Sim.Ticker.Paused = !locked;
      if (s != Scene.Play && s != Scene.Pause) _x.Sfx.SetMusicState("silent");
      if (s != Scene.Play) SnowInput.ClearToggles();
      if (s == Scene.Title) _x.Hud.TitleCanContinue = _x.Save.LatestSlot() != null;  // no latched sprint/crouch/aim across menus
    }

    void OnUi(UiDriver.Act a)
    {
      switch (a)
      {
        case UiDriver.Act.Pause: GoTo(Scene.Pause); break;
        case UiDriver.Act.Resume: GoTo(Scene.Play); break;
        case UiDriver.Act.NewGame: RestartRun(); break;
        case UiDriver.Act.Title: GoTo(Scene.Title); break;
        case UiDriver.Act.Quit: Application.Quit(); break;
        case UiDriver.Act.Loaded: ResetRun(_x.Ui.Loaded); _x.Ui.Loaded = null; GoTo(Scene.Play); break;
      }
    }

    /// <summary>The Sim ended the day or the run: show the right screen.</summary>
    void CheckPhase()
    {
      switch (_x.Sim.Story.Phase)
      {
        case RunPhase.Summary: GoTo(Scene.Summary); break;
        case RunPhase.Over: GoTo(Scene.Over); break;
        case RunPhase.Won: GoTo(Scene.Results); break;
      }
    }

    // ---- frame ----------------------------------------------------------------------------------

    void Update()
    {
      if (_x == null || _x.Sim.State == null) return;  // Awake failed: keep its error on top (review F4)
      // unscaled so the title and summary cameras keep moving while timeScale is 0; clamped against hitches
      float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
      // the click that captured the cursor (or focused the window) stays swallowed until it is released
      if (_x.LockClick && !SnowInput.FireHeld()) _x.LockClick = false;
      if (SnowInput.Pressed(K.M)) _x.Sfx.muted = !_x.Sfx.muted;
      OnUi(_x.Ui.Frame(scene));  // views on: phone, pause and sale go through the UiRouter
      bool legacyUi = !_x.Ui.Driving;
      switch (scene)
      {
        case Scene.Title:
          _x.T += dt; _x.Look.Orbit(_x.T);
          if (SnowInput.Pressed(K.Enter) || SnowInput.Pressed(K.Space)) { ResetRun(); GoTo(Scene.Play); }
          else if (SnowInput.Pressed(K.C)) OnUi(_x.Ui.Continue());  // newest save (title line: ui.menu.continue)
          break;
        case Scene.Play:
          if (legacyUi && (SnowInput.Pressed(K.P) || SnowInput.Pressed(K.Escape))) { GoTo(Scene.Pause); break; }
          // the click that captures the cursor is swallowed so it doesn't fire
          if (!_x.Locked && SnowInput.FirePressed()) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; _x.LockClick = true; }
          PlayFrame(dt);
          _x.Look.ApplyCamera(_x.Feel.UpdateFeel(dt));
          _x.Feel.PoseViewModel(dt);
          break;
        case Scene.Pause:
          if (legacyUi && (SnowInput.Pressed(K.P) || SnowInput.Pressed(K.Escape))) GoTo(Scene.Play);
          break;
        case Scene.Summary:
          _x.T += dt; _x.Look.Orbit(_x.T);
          if (SnowInput.Pressed(K.Enter) || SnowInput.Pressed(K.Space)) { NextDay(); GoTo(Scene.Play); }
          break;
        case Scene.Over:
          if (SnowInput.Pressed(K.R) || SnowInput.Pressed(K.Enter)) { ResetRun(); GoTo(Scene.Play); }
          break;
        case Scene.Results:
          if (SnowInput.Pressed(K.Enter)) { ResetRun(); GoTo(Scene.Play); }
          break;
      }
      bool play = scene == Scene.Play;
      if (play) { _x.Hud.RefreshJobs(); _x.Hud.TickRouter(); }
      _x.View.Tick(play ? _x.Hud.Active : null, play);
      _x.Sfx.Tick(_x);  // SfxBridge reads this frame's events before the drain (SfxDriver's fallback then skips)
      DrainEvents();
    }

    /// <summary>One frame of play: input and movement per frame, rules on the 20 Hz Sim tick.</summary>
    void PlayFrame(float dt)
    {
      var sim = _x.Sim; var hud = _x.Hud;
      _x.T += dt;
      hud.TickNotes(dt);
      _x.Fx.Tick(dt);
      _x.Feel.TickTimers(dt);
      _x.Look.BeginFrame();
      // a stop-and-search freezes you (and the clock) until the cop is done
      if (!sim.Police.InStop)
      {
        bool sale = _x.Street.SaleOpen, driven = _x.Ui.Driving;  // M1 sale panel: E/Q/WASD go to the panel, the player stands still
        if (!sale || driven) hud.TickPhone(dt, driven);
        bool busy = hud.PhoneOpen || sale;
        _x.Look.Tick(dt, hud.PhoneOpen);
        _x.Combat.TickFireInput(dt, busy);
        _x.Interact.UpdateTarget();
        if (!sale) _x.Motor.Tick(dt, _x.Interact.Packing);
        if (!sale) _x.Interact.TickInput(hud.PhoneOpen); else if (!driven) _x.Street.TickSaleInput();
        _x.Combat.Tick(dt, busy);
      }
      else _x.Interact.Packing = false;

      int ticks = sim.Ticker.Advance(dt);
      for (int i = 0; i < ticks && sim.Playing; i++) FixedStep();

      _x.Cops.Tick(dt);
      _x.Street.Tick(dt);
      _x.View.AnimatePeople(dt);
      if (!sim.Police.InStop && sim.Playing && _x.Combat.TickHealth(dt)) Blackout();
      _x.View.TickMood(dt);
      _x.Save.Tick();
      CheckPhase();
    }

    /// <summary>One 20 Hz Sim tick, in today's order: clock and day end, orders, bench, dealer, stash heat
    /// and raids, police.</summary>
    void FixedStep()
    {
      var sim = _x.Sim; float dt = sim.TickDt;
      if (sim.IsM1) { _x.M1.FixedStep(dt); return; }  // M1Run owns the whole tick (stops included)
      // during a stop only the stop timer runs: no clock, no orders (W2-08 review)
      if (sim.Police.InStop) { _x.Cops.FixedTick(dt); return; }
      long before = sim.Clock.TotalSeconds;
      if (sim.Run.Tick(dt, sim.Events) || !sim.Run.Playing) return;
      _x.Interact.FixedTick(dt);
      var dex = _x.View.SpotById("dex");
      var dealer = sim.TickDealer(dt, dex != null && _x.Cops.CopNear(dex.pos, (float)sim.RaidRules.DealerCopRadiusM));
      if (dealer.Arrested) _x.Sfx.Play("alert");
      var raid = sim.TickRaids(dt, sim.Clock.TotalSeconds - before);
      if (sim.Raids.Despawned.Count > 0) _x.Cops.Despawn(sim.Raids.Despawned);
      if (raid.SpawnSquad) _x.Cops.SpawnSquad();
      _x.Cops.FixedTick(dt);
    }

    void DrainEvents()
    {
      _drain.Clear();
      _x.Sim.Events.Drain(_drain);
      for (int i = 0; i < _drain.Count; i++) _x.Hud.OnEvent(_drain[i]);
      _drain.Clear();
    }
  }
}
