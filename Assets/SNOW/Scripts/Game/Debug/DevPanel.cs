// PROTOTYPE - NOT FOR PRODUCTION
// M1-23: the F1 dev panel (IMGUI, dev builds only; compiled out of release builds by the guard below).
// A thin view over Sim/Dev/DevCommands: every button types a command ("cash 1000 dirty", "skipto 12"), so
// the panel, the SNOW > Dev menu and the tests all go through the same parser. The Runtime-only parts are
// here: teleport (motor), pistol refill (combat), and the spawn queue a street controller drains.
// Binding: SnowGame calls DevPanel.Attach(gameObject, context) in Awake (hook requested); until then the
// panel finds SnowGame's context itself. Opening the panel pauses play so typed keys do not drive the game.
#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
#if !ENABLE_LEGACY_INPUT_MANAGER && ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using Snow.Sim;
using Snow.Sim.Dev;

namespace Snow.Game.DevTools
{
  [DefaultExecutionOrder(-100)]
  public sealed class DevPanel : MonoBehaviour
  {
    public static DevPanel Instance { get; private set; }
    /// <summary>The panel is open and owns the keyboard and mouse (SnowGame skips play input while true).</summary>
    public static bool Captures => Instance != null && Instance._open;
    /// <summary>The live command parser (street controllers drain spawns with Commands.TakeSpawn).</summary>
    public static DevCommands Commands => Instance != null ? Instance.Bound() : null;

    const int LogLines = 14;
    static readonly string[] Stars = { "stars 0", "stars 1", "stars 2", "stars 3" };
    static readonly string[] CashCmds = { "cash 100 dirty", "cash 1000 dirty", "cash 1000 clean", "cash -1000 dirty" };
    static readonly string[] SpawnCmds = { "spawn buyer", "spawn haggler", "spawn robber", "spawn caller" };
    static readonly string[] TimeCmds = { "time 07:00", "time 13:00", "time 20:00", "time 23:30", "time 03:55" };
    static readonly string[] GiveCmds = { "give street_cut 4 mix 3", "give beach_powder 4 mix 3", "give pistol" }; // loc-ok: dev commands

    GameContext _x;
    SnowGame _game;
    DevCommands _cmd;
    GameState _boundState;
    bool _open, _pausedPlay, _focus;
    string _input = "";
    readonly List<string> _log = new List<string>();
    Vector2 _scroll;
    Rect _win = new Rect(12, 12, 560, 640);

    /// <summary>The hook SnowGame calls once its context is built.</summary>
    public static DevPanel Attach(GameObject host, GameContext context)
    {
      DevPanel p = Instance != null ? Instance : host.AddComponent<DevPanel>();
      p._x = context;
      p._game = host.GetComponent<SnowGame>();
      return p;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
      if (Instance == null) new GameObject("SNOW Dev Panel").AddComponent<DevPanel>();
    }

    void Awake()
    {
      if (Instance != null && Instance != this) { Destroy(this); return; }
      Instance = this;
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    /// <summary>Runs one command (panel, menu or another dev tool) and applies its Runtime request.</summary>
    public DevResult Run(string line)
    {
      DevCommands cmd = Bound();
      if (cmd == null) { Log("error: no game running"); return new DevResult(false, "no game running"); } // loc-ok: dev log
      DevResult r = cmd.Execute(line);
      Log("> " + line);
      if (r.Ok) Apply(r);
      foreach (var l in r.ToString().Split('\n')) Log(l);
      return r;
    }

    public void Toggle() { if (_open) Close(); else Open(); }

    // ---- binding --------------------------------------------------------------------------------

    DevCommands Bound()
    {
      if (_x == null) FindContext();
      if (_x == null || _x.Sim == null || _x.Sim.State == null) return null;
      if (_cmd == null || _boundState != _x.Sim.State)
      {
        SimHost sim = _x.Sim;
        _boundState = sim.State;
        _cmd = new DevCommands(new DevContext { State = sim.State, Events = sim.Events, Econ = sim.Econ, Raids = sim.RaidRules });
      }
      return _cmd;
    }

    /// <summary>Fallback until SnowGame calls Attach: read its private context.</summary>
    void FindContext()
    {
      if (_game == null) { var all = Object.FindObjectsByType<SnowGame>(); if (all.Length > 0) _game = all[0]; }
      if (_game == null) return;
      FieldInfo f = typeof(SnowGame).GetField("_x", BindingFlags.Instance | BindingFlags.NonPublic);
      _x = f != null ? f.GetValue(_game) as GameContext : null;
    }

    // ---- runtime requests -----------------------------------------------------------------------

    void Apply(in DevResult r)
    {
      switch (r.Request)
      {
        case DevRequest.Teleport:
          if (TryResolveSpot(r.Spot, out Vector3 p)) Teleport(p);
          else Log("error: no spot '" + r.Spot + "' in this town"); // loc-ok: dev log
          break;
        case DevRequest.GivePistol:
          if (_x.Combat != null) _x.Combat.Ammo = _x.C.pistolMag;
          break;
        case DevRequest.SpawnStreet:
          Log("queued for the street controller: " + _cmd.PendingSpawns + " pending"); // loc-ok: dev log
          break;
      }
    }

    bool TryResolveSpot(string id, out Vector3 p)
    {
      p = Vector3.zero;
      if (string.IsNullOrEmpty(id) || _x.View == null) return false;
      var spot = _x.View.SpotById(id);
      if (spot != null) return Clear(spot.pos, out p);
      var drop = _x.View.DropById(id);
      if (drop != null) return Clear(drop.pos, out p);
      if (_x.Town != null && _x.Town.buildings.TryGetValue(id, out var b)) return Clear(b.door, out p);
      return false;
    }

    /// <summary>A free spot a few metres from <paramref name="at"/> (tries four sides).</summary>
    bool Clear(Vector3 at, out Vector3 p)
    {
      at.y = 0;
      Vector3[] offs = { new Vector3(0, 0, 3), new Vector3(0, 0, -3), new Vector3(3, 0, 0), new Vector3(-3, 0, 0) };
      foreach (var o in offs) { p = at + o; if (!_x.Blocked(p, 0.4f)) return true; }
      p = at + offs[0];
      return true;
    }

    void Teleport(Vector3 p)
    {
      PlayerMotor m = _x.Motor;
      if (m == null) return;
      m.Pos = p; m.Vel = Vector3.zero;
      CharacterController cc = m.Controller;
      if (cc != null) { cc.enabled = false; cc.transform.position = p; cc.enabled = true; }
    }

    // ---- open / close ---------------------------------------------------------------------------

    void Open()
    {
      _open = true; _focus = true;
      PauseGame();
    }

    void Close()
    {
      _open = false;
      if (_pausedPlay && _game != null && _game.scene == SnowGame.Scene.Pause)
      {
        _game.scene = SnowGame.Scene.Play;
        Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false;
        Time.timeScale = 1f;
        if (_x != null && _x.Sim != null) _x.Sim.Ticker.Paused = false;
        if (_x != null) _x.LockClick = true;
      }
      _pausedPlay = false;
    }

    /// <summary>Freezes play the way the pause screen does, so typed keys never move or fire.</summary>
    void PauseGame()
    {
      if (_game == null) FindContext();
      if (_game != null && _game.scene == SnowGame.Scene.Play)
      {
        _game.scene = SnowGame.Scene.Pause;
        Time.timeScale = 0f;
        if (_x != null && _x.Sim != null) _x.Sim.Ticker.Paused = true;
        _pausedPlay = true;
      }
      Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
    }

    void Update()
    {
      if (F1Pressed()) Toggle();
      if (!_open) return;
      if (_x != null) _x.LockClick = true;
      // a key the pause screen reads (P / Esc) may have resumed play under the panel: freeze it again
      if (_game != null && _game.scene == SnowGame.Scene.Play) PauseGame();
      if (Cursor.lockState != CursorLockMode.None) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
    }

    static bool F1Pressed()
    {
#if !ENABLE_LEGACY_INPUT_MANAGER && ENABLE_INPUT_SYSTEM
      var kb = Keyboard.current;
      return kb != null && kb.f1Key.wasPressedThisFrame;
#else
      return Input.GetKeyDown(KeyCode.F1);
#endif
    }

    // ---- IMGUI ----------------------------------------------------------------------------------

    void OnGUI()
    {
      if (!_open) return;
      GUI.matrix = Matrix4x4.identity;
      GUI.depth = -1000;
      _win = GUILayout.Window(0x5D3F, _win, DrawWindow, "SNOW dev (F1)"); // loc-ok: dev panel title
    }

    void DrawWindow(int id)
    {
      Event e = Event.current;
      if (e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) && GUI.GetNameOfFocusedControl() == "devcmd")
      {
        if (_input.Trim().Length > 0) Run(_input);
        _input = "";
        e.Use();
      }
      GUILayout.BeginHorizontal();
      GUI.SetNextControlName("devcmd");
      _input = GUILayout.TextField(_input ?? "", GUILayout.ExpandWidth(true));
      if (GUILayout.Button("run", GUILayout.Width(50)) && _input.Trim().Length > 0) { Run(_input); _input = ""; } // loc-ok: dev panel
      if (GUILayout.Button("help", GUILayout.Width(50))) Run("help"); // loc-ok: dev panel
      GUILayout.EndHorizontal();
      if (_focus && e.type == EventType.Repaint) { GUI.FocusControl("devcmd"); _focus = false; }

      DevCommands cmd = Bound();
      GUILayout.Label(cmd == null ? "no game running" : Status(cmd)); // loc-ok: dev panel

      Row(Stars);
      Row(CashCmds);
      GUILayout.Label("skipto beat"); // loc-ok: dev panel
      for (int r = 0; r < 3; r++)
      {
        GUILayout.BeginHorizontal();
        for (int i = r * 6; i < r * 6 + 6; i++)
          if (GUILayout.Button(i.ToString(), GUILayout.Width(40))) Run("skipto " + i); // loc-ok: dev panel
        GUILayout.EndHorizontal();
      }
      Row(SpawnCmds);
      GUILayout.BeginHorizontal();
      bool raids = cmd != null && cmd.Context.Raids != null && cmd.Context.Raids.RaidsEnabled;
      if (GUILayout.Button(raids ? "raids off" : "raids on")) Run(raids ? "raids off" : "raids on"); // loc-ok: dev panel
      foreach (var t in TimeCmds) if (GUILayout.Button(t)) Run(t);
      GUILayout.EndHorizontal();
      Row(GiveCmds);
      GUILayout.Label("teleport"); // loc-ok: dev panel
      var spots = DevCommands.KeySpots;
      for (int r = 0; r * 6 < spots.Count; r++)
      {
        GUILayout.BeginHorizontal();
        for (int i = r * 6; i < Mathf.Min(spots.Count, r * 6 + 6); i++)
          if (GUILayout.Button(spots[i])) Run("tp " + spots[i]);
        GUILayout.EndHorizontal();
      }

      _scroll = GUILayout.BeginScrollView(_scroll, GUILayout.Height(170));
      foreach (var l in _log) GUILayout.Label(l);
      GUILayout.EndScrollView();
      GUI.DragWindow();
    }

    void Row(string[] cmds)
    {
      GUILayout.BeginHorizontal();
      foreach (var c in cmds) if (GUILayout.Button(c)) Run(c);
      GUILayout.EndHorizontal();
    }

    string Status(DevCommands cmd)
    {
      GameState s = cmd.Context.State;
      PlayerState p = s.Players[0];
      return s.Clock + "  dirty " + p.Wallet.Dirty + "  clean " + p.Wallet.Clean + "  stars " + s.Police.StarLevel // loc-ok: dev panel
             + "  beat " + Snow.Sim.Story.StoryBeats.Latest(s.World) + "  known " + s.Police.Known.ToString("0.00"); // loc-ok: dev panel
    }

    void Log(string line)
    {
      _log.Add(line);
      while (_log.Count > LogLines * 4) _log.RemoveAt(0);
      _scroll.y = float.MaxValue;
    }
  }
}
#endif
