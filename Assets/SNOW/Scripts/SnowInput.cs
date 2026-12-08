// PROTOTYPE - NOT FOR PRODUCTION
// One place that reads the keyboard and mouse (W2-10): every binding lives in
// Assets/SNOW/Input/Snow.inputactions (map "Player"), one action per K key plus Fire, Aim, Look and
// Scroll. Rebinding a key is an asset edit; call sites keep asking SnowInput by K.
using UnityEngine;
using UnityEngine.InputSystem;

namespace Snow
{
  public enum K { W, A, S, D, Shift, Space, C, Ctrl, E, F, R, Q, Z, X, P, M, Tab, Enter, Escape, Up, Down, Left, Right, D1, D2, D3, D4, D5, D6 }

  public static class SnowInput
  {
    public const string AssetPath = "Assets/SNOW/Input/Snow.inputactions";
    const string MapName = "Player";

    static InputActionAsset _asset;
    static InputAction[] _keys;
    static InputAction _fire, _aim, _look, _scroll;

    /// <summary>True once an actions asset is bound and enabled.</summary>
    public static bool Ready => _keys != null;

    /// <summary>Binds and enables the "Player" map. A null asset falls back to <see cref="AssetPath"/> in the editor.</summary>
    public static void Init(InputActionAsset asset)
    {
#if UNITY_EDITOR
      if (asset == null) asset = UnityEditor.AssetDatabase.LoadAssetAtPath<InputActionAsset>(AssetPath);
#endif
      if (asset == null) { Debug.LogError("SNOW: no input actions asset (" + AssetPath + "); assign SnowGame.input."); return; }
      if (_asset == asset && Ready) return;
      Shutdown();
      var map = asset.FindActionMap(MapName, true);
      var names = System.Enum.GetNames(typeof(K));
      var keys = new InputAction[names.Length];
      for (int i = 0; i < names.Length; i++) keys[i] = map.FindAction(names[i], true);
      _fire = map.FindAction("Fire", true); _aim = map.FindAction("Aim", true);
      _look = map.FindAction("Look", true); _scroll = map.FindAction("Scroll", true);
      map.Enable();
      _asset = asset; _keys = keys;
    }

    /// <summary>Disables the map (SnowGame.OnDestroy).</summary>
    public static void Shutdown()
    {
      if (_asset != null) _asset.Disable();
      _asset = null; _keys = null; _fire = _aim = _look = _scroll = null;
    }

    /// <summary>True while the key is down.</summary>
    public static bool Held(K k) => Ready && _keys[(int)k].IsPressed();
    /// <summary>True on the frame the key went down.</summary>
    public static bool Pressed(K k) => Ready && _keys[(int)k].WasPressedThisFrame();
    public static bool FireHeld() => Ready && _fire.IsPressed();
    public static bool FirePressed() => Ready && _fire.WasPressedThisFrame();
    public static bool AimHeld() => Ready && _aim.IsPressed();
    /// <summary>Mouse movement this frame, in pixels.</summary>
    public static Vector2 MouseDelta() => Ready ? _look.ReadValue<Vector2>() : Vector2.zero;
    /// <summary>-1, 0 or 1 for this frame's wheel.</summary>
    public static float Scroll()
    {
      if (!Ready) return 0;
      float y = _scroll.ReadValue<Vector2>().y;
      return Mathf.Abs(y) > 0.01f ? Mathf.Sign(y) : 0;
    }
  }
}
