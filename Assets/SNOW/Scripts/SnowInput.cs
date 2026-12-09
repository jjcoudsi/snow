// PROTOTYPE - NOT FOR PRODUCTION
// One place that reads the keyboard and mouse (W2-10): every binding lives in
// Assets/SNOW/Resources/Input/Snow.inputactions (map "Player"), one action per K key plus Fire, Aim, Look and
// Scroll. Call sites keep asking SnowInput by K; the K name is the action name, not the key it is bound to.
// M1-18: the player's settings act here, so no call site changes. Rebinding is a runtime binding override
// (Game/Settings/SettingsController, saved in settings.json). Mouse sensitivity, the aim multiplier and
// invert Y scale MouseDelta(). Hold/toggle: with toggle on, Held(K.C)/Held(K.Ctrl) (crouch), Held(K.Shift)
// (sprint) and AimHeld() report a latch that each press flips; letting go of W ends a toggled sprint.
using UnityEngine;
using UnityEngine.InputSystem;

namespace Snow
{
  public enum K { W, A, S, D, Shift, Space, C, Ctrl, E, F, R, Q, Z, X, P, M, Tab, Enter, Escape, Up, Down, Left, Right, D1, D2, D3, D4, D5, D6 }

  public static class SnowInput
  {
    /// <summary>Resources path of the bindings asset (Assets/SNOW/Resources/Input/Snow.inputactions).</summary>
    public const string ResourcePath = "Input/Snow";
    const string MapName = "Player";

    static InputActionAsset _asset;
    static InputActionMap _map;
    static InputAction[] _keys;
    static InputAction _fire, _aim, _look, _scroll;

    // ---- M1-18 settings (written by SettingsController.Apply)
    /// <summary>Mouse look multiplier (1 = the SnowConfig feel).</summary>
    public static float Sensitivity = 1f;
    /// <summary>Extra look multiplier while aiming down sights.</summary>
    public static float AdsMultiplier = 1f;
    public static bool InvertY;
    static bool _holdSprint = true, _holdCrouch = true, _holdAim = true;
    static bool _sprintLatch, _crouchLatch, _aimLatch;

    /// <summary>False = toggle sprint. Switching clears the latch.</summary>
    public static bool HoldSprint { get => _holdSprint; set { _holdSprint = value; _sprintLatch = false; } }
    /// <summary>False = toggle crouch (C and Ctrl share one latch). Switching clears the latch.</summary>
    public static bool HoldCrouch { get => _holdCrouch; set { _holdCrouch = value; _crouchLatch = false; } }
    /// <summary>False = toggle aim. Switching clears the latch.</summary>
    public static bool HoldAim { get => _holdAim; set { _holdAim = value; _aimLatch = false; } }

    /// <summary>True once an actions asset is bound and enabled.</summary>
    public static bool Ready => _keys != null;

    /// <summary>Binds and enables the "Player" map. A null asset loads <see cref="ResourcePath"/> (editor and player builds).</summary>
    public static void Init(InputActionAsset asset)
    {
      if (asset == null) asset = Resources.Load<InputActionAsset>(ResourcePath);
      if (asset == null) { Debug.LogError("SNOW: no input actions asset at Resources/" + ResourcePath + "; nothing will respond to keys."); return; }
      if (_asset == asset && Ready) return;
      Shutdown();
      var map = asset.FindActionMap(MapName, true);
      var names = System.Enum.GetNames(typeof(K));
      var keys = new InputAction[names.Length];
      for (int i = 0; i < names.Length; i++) keys[i] = map.FindAction(names[i], true);
      _fire = map.FindAction("Fire", true); _aim = map.FindAction("Aim", true);
      _look = map.FindAction("Look", true); _scroll = map.FindAction("Scroll", true);
      keys[(int)K.C].performed += OnCrouch;
      keys[(int)K.Ctrl].performed += OnCrouch;
      keys[(int)K.Shift].performed += OnSprint;
      keys[(int)K.W].canceled += OnForwardUp;
      _aim.performed += OnAim;
      map.Enable();
      _asset = asset; _map = map; _keys = keys;
    }

    /// <summary>Disables the map (SnowGame.OnDestroy).</summary>
    public static void Shutdown()
    {
      if (_keys != null)
      {
        _keys[(int)K.C].performed -= OnCrouch;
        _keys[(int)K.Ctrl].performed -= OnCrouch;
        _keys[(int)K.Shift].performed -= OnSprint;
        _keys[(int)K.W].canceled -= OnForwardUp;
      }
      if (_aim != null) _aim.performed -= OnAim;
      if (_asset != null) _asset.Disable();
      _asset = null; _map = null; _keys = null; _fire = _aim = _look = _scroll = null;
      ClearToggles();
    }

    static void OnCrouch(InputAction.CallbackContext _) { if (!_holdCrouch) _crouchLatch = !_crouchLatch; }
    static void OnSprint(InputAction.CallbackContext _) { if (!_holdSprint) _sprintLatch = !_sprintLatch; }
    static void OnForwardUp(InputAction.CallbackContext _) { _sprintLatch = false; }
    static void OnAim(InputAction.CallbackContext _) { if (!_holdAim) _aimLatch = !_aimLatch; }

    /// <summary>Drops toggled crouch, sprint and aim (new run, death, pause, menus).</summary>
    public static void ClearToggles() { _sprintLatch = _crouchLatch = _aimLatch = false; }

    /// <summary>True while the key is down (or, for crouch and sprint in toggle mode, while toggled on).</summary>
    public static bool Held(K k)
    {
      if (!Ready) return false;
      if (!_holdCrouch && (k == K.C || k == K.Ctrl)) return _crouchLatch;
      if (!_holdSprint && k == K.Shift) return _sprintLatch;
      return _keys[(int)k].IsPressed();
    }
    /// <summary>True on the frame the key went down.</summary>
    public static bool Pressed(K k) => Ready && _keys[(int)k].WasPressedThisFrame();
    public static bool FireHeld() => Ready && _fire.IsPressed();
    public static bool FirePressed() => Ready && _fire.WasPressedThisFrame();
    /// <summary>True while aiming: the button held, or the toggle on.</summary>
    public static bool AimHeld() => Ready && (_holdAim ? _aim.IsPressed() : _aimLatch);
    /// <summary>Mouse movement this frame in pixels, scaled by the look settings (sensitivity, aim multiplier, invert Y).</summary>
    public static Vector2 MouseDelta()
    {
      if (!Ready) return Vector2.zero;
      Vector2 d = _look.ReadValue<Vector2>() * (Sensitivity * (AimHeld() ? AdsMultiplier : 1f));
      if (InvertY) d.y = -d.y;
      return d;
    }
    /// <summary>Mouse movement this frame in pixels, no settings applied.</summary>
    public static Vector2 RawMouseDelta() => Ready ? _look.ReadValue<Vector2>() : Vector2.zero;
    /// <summary>-1, 0 or 1 for this frame's wheel.</summary>
    public static float Scroll()
    {
      if (!Ready) return 0;
      float y = _scroll.ReadValue<Vector2>().y;
      return Mathf.Abs(y) > 0.01f ? Mathf.Sign(y) : 0;
    }

    // ---- rebinding support (Game/Settings/SettingsController)

    /// <summary>The named action in the "Player" map, or null.</summary>
    public static InputAction Action(string name) => _map?.FindAction(name, false);

    /// <summary>Turns the whole map off and on (actions must be disabled while an interactive rebind runs).</summary>
    public static void SetEnabled(bool on)
    {
      if (_map == null) return;
      if (on) _map.Enable(); else _map.Disable();
    }

    /// <summary>The asset's own path for the action's first binding (no override), or null.</summary>
    public static string DefaultPath(string action)
    {
      var a = Action(action);
      return a != null && a.bindings.Count > 0 ? a.bindings[0].path : null;
    }

    /// <summary>The path in use for the action's first binding (override or default), or null.</summary>
    public static string EffectivePath(string action)
    {
      var a = Action(action);
      return a != null && a.bindings.Count > 0 ? a.bindings[0].effectivePath : null;
    }

    /// <summary>Short display text for the action's first binding ("E", "LMB"), or null when there is none.</summary>
    public static string DisplayName(string action)
    {
      var a = Action(action);
      if (a == null || a.bindings.Count == 0) return null;
      string s = a.GetBindingDisplayString(0);
      return string.IsNullOrEmpty(s) ? null : s;
    }
  }
}
