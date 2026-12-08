// PROTOTYPE - NOT FOR PRODUCTION
// One place that reads the keyboard and mouse, so the game works whether the project uses the
// old Input Manager, the Input System package, or both (Project Settings > Player > Active Input Handling).
using UnityEngine;
#if !ENABLE_LEGACY_INPUT_MANAGER && ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Snow
{
  public enum K { W, A, S, D, Shift, Space, C, Ctrl, E, F, R, Q, Z, X, P, M, Tab, Enter, Escape, Up, Down, Left, Right, D1, D2, D3, D4, D5, D6 }

  public static class SnowInput
  {
#if !ENABLE_LEGACY_INPUT_MANAGER && ENABLE_INPUT_SYSTEM
    static Key Map(K k)
    {
      switch (k)
      {
        case K.W: return Key.W; case K.A: return Key.A; case K.S: return Key.S; case K.D: return Key.D;
        case K.Shift: return Key.LeftShift; case K.Space: return Key.Space; case K.C: return Key.C; case K.Ctrl: return Key.LeftCtrl;
        case K.E: return Key.E; case K.F: return Key.F; case K.R: return Key.R; case K.Q: return Key.Q;
        case K.Z: return Key.Z; case K.X: return Key.X; case K.P: return Key.P; case K.M: return Key.M;
        case K.Tab: return Key.Tab; case K.Enter: return Key.Enter; case K.Escape: return Key.Escape;
        case K.Up: return Key.UpArrow; case K.Down: return Key.DownArrow; case K.Left: return Key.LeftArrow; case K.Right: return Key.RightArrow;
        case K.D1: return Key.Digit1; case K.D2: return Key.Digit2; case K.D3: return Key.Digit3;
        case K.D4: return Key.Digit4; case K.D5: return Key.Digit5; default: return Key.Digit6;
      }
    }
    /// <summary>True while the key is down.</summary>
    public static bool Held(K k) { var kb = Keyboard.current; return kb != null && kb[Map(k)].isPressed; }
    /// <summary>True on the frame the key went down.</summary>
    public static bool Pressed(K k) { var kb = Keyboard.current; return kb != null && kb[Map(k)].wasPressedThisFrame; }
    public static bool FireHeld() { var m = Mouse.current; return m != null && m.leftButton.isPressed; }
    public static bool FirePressed() { var m = Mouse.current; return m != null && m.leftButton.wasPressedThisFrame; }
    public static bool AimHeld() { var m = Mouse.current; return m != null && m.rightButton.isPressed; }
    /// <summary>Mouse movement this frame, in pixels.</summary>
    public static Vector2 MouseDelta() { var m = Mouse.current; return m != null ? m.delta.ReadValue() : Vector2.zero; }
    public static float Scroll() { var m = Mouse.current; return m != null ? Mathf.Sign(m.scroll.ReadValue().y) * (Mathf.Abs(m.scroll.ReadValue().y) > 0.01f ? 1 : 0) : 0; }
#else
    static KeyCode Map(K k)
    {
      switch (k)
      {
        case K.W: return KeyCode.W; case K.A: return KeyCode.A; case K.S: return KeyCode.S; case K.D: return KeyCode.D;
        case K.Shift: return KeyCode.LeftShift; case K.Space: return KeyCode.Space; case K.C: return KeyCode.C; case K.Ctrl: return KeyCode.LeftControl;
        case K.E: return KeyCode.E; case K.F: return KeyCode.F; case K.R: return KeyCode.R; case K.Q: return KeyCode.Q;
        case K.Z: return KeyCode.Z; case K.X: return KeyCode.X; case K.P: return KeyCode.P; case K.M: return KeyCode.M;
        case K.Tab: return KeyCode.Tab; case K.Enter: return KeyCode.Return; case K.Escape: return KeyCode.Escape;
        case K.Up: return KeyCode.UpArrow; case K.Down: return KeyCode.DownArrow; case K.Left: return KeyCode.LeftArrow; case K.Right: return KeyCode.RightArrow;
        case K.D1: return KeyCode.Alpha1; case K.D2: return KeyCode.Alpha2; case K.D3: return KeyCode.Alpha3;
        case K.D4: return KeyCode.Alpha4; case K.D5: return KeyCode.Alpha5; default: return KeyCode.Alpha6;
      }
    }
    /// <summary>True while the key is down.</summary>
    public static bool Held(K k) { return Input.GetKey(Map(k)); }
    /// <summary>True on the frame the key went down.</summary>
    public static bool Pressed(K k) { return Input.GetKeyDown(Map(k)); }
    public static bool FireHeld() { return Input.GetMouseButton(0); }
    public static bool FirePressed() { return Input.GetMouseButtonDown(0); }
    public static bool AimHeld() { return Input.GetMouseButton(1); }
    /// <summary>Mouse movement this frame, in pixels (approximate under the old Input Manager).</summary>
    public static Vector2 MouseDelta() { return new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 10f; }
    public static float Scroll() { float y = Input.mouseScrollDelta.y; return Mathf.Abs(y) > 0.01f ? Mathf.Sign(y) : 0; }
#endif
  }
}
