// PROTOTYPE - NOT FOR PRODUCTION
// W2-09: mouse and arrow-key look, the aim punch that recovers on its own, and the camera itself
// (first-person placement in play, the slow orbit on the title and summary screens).
using UnityEngine;

namespace Snow.Game
{
  public sealed class PlayerLook
  {
    GameContext _x;

    public float Yaw, Pitch;
    /// <summary>Aim punch (radians), kept apart from the view so it recovers without moving it for good.</summary>
    public float RecoilP, RecoilY;
    /// <summary>Mouse delta this frame (drives the weapon sway).</summary>
    public Vector2 LastMouse;

    public void Init(GameContext ctx) { _x = ctx; }

    public void Reset() { Yaw = 0; Pitch = 0; RecoilP = RecoilY = 0; LastMouse = Vector2.zero; }

    /// <summary>Start of a play frame: no mouse movement counted yet.</summary>
    public void BeginFrame() { LastMouse = Vector2.zero; }

    /// <summary>Look input. Pulling the mouse down eats aim punch before moving the view.</summary>
    public void Tick(float dt, bool phoneOpen)
    {
      var C = _x.C;
      float recover = Mathf.Exp(-C.recoilRecover * dt);
      RecoilP *= recover; RecoilY *= recover;
      if (_x.Locked)
      {
        Vector2 md = SnowInput.MouseDelta();
        // ADS keeps the same feel per degree on screen: scale by the ratio of the half-FOV tangents
        float hipFov = _x.Motor.Fov, curFov = hipFov - C.adsFovDelta * WeaponFeel.Smooth(_x.Feel.Aim);
        float sens = C.mouseSens * Mathf.Tan(curFov * 0.5f * Mathf.Deg2Rad) / Mathf.Tan(hipFov * 0.5f * Mathf.Deg2Rad);
        float dy = md.y * sens;
        if (dy < 0 && RecoilP > 0) { float eat = Mathf.Min(RecoilP, -dy); RecoilP -= eat; dy += eat; }
        Yaw += md.x * sens; Pitch += dy; LastMouse = md;
      }
      if (!phoneOpen)
      {
        if (SnowInput.Held(K.Left)) Yaw -= C.keyTurn * dt;
        if (SnowInput.Held(K.Right)) Yaw += C.keyTurn * dt;
        if (SnowInput.Held(K.Up)) Pitch += C.keyTurn * 0.6f * dt;
        if (SnowInput.Held(K.Down)) Pitch -= C.keyTurn * 0.6f * dt;
      }
      Pitch = Mathf.Clamp(Pitch, -1.45f, 1.45f);
      RecoilP = Mathf.Min(RecoilP, 1.55f - Pitch);
    }

    public Vector3 Forward => new Vector3(Mathf.Sin(Yaw), 0, Mathf.Cos(Yaw));

    /// <summary>First-person camera: the camera looks along the aim (view + aim punch) so the crosshair is
    /// where the bullet goes; feel is the small visual kick (degrees).</summary>
    public void ApplyCamera(Vector3 feel)
    {
      float bobAmp;
      float eye = _x.Motor.EyeOffset(out bobAmp);
      var cam = _x.Cam;
      cam.transform.position = _x.Motor.Pos + Vector3.up * eye;
      cam.transform.rotation = Quaternion.Euler(-(Pitch + RecoilP) * Mathf.Rad2Deg + feel.x, (Yaw + RecoilY) * Mathf.Rad2Deg + feel.y,
        Mathf.Sin(_x.Motor.Bob * 0.5f) * bobAmp * 0.4f * Mathf.Rad2Deg + feel.z);
      cam.fieldOfView = _x.Motor.Fov - _x.C.adsFovDelta * WeaponFeel.Smooth(_x.Feel.Aim) + _x.Feel.FovKick;
    }

    /// <summary>Title and summary: a slow orbit over the town.</summary>
    public void Orbit(float t)
    {
      var cam = _x.Cam;
      cam.transform.position = new Vector3(92 + Mathf.Cos(t * 0.05f) * 70, 38, 60 + Mathf.Sin(t * 0.05f) * 70);
      cam.transform.LookAt(new Vector3(92, 0, 60));
      cam.fieldOfView = 55;
      _x.Feel.HideViewModel();
    }
  }
}
