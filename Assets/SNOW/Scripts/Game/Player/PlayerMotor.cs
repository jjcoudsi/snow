// PROTOTYPE - NOT FOR PRODUCTION
// W2-09: first-person movement with momentum (from SnowGame.Play.cs): walk, sprint, crouch, jump,
// head bob, sprint FOV and the sprint pose blend. Owns the CharacterController.
using UnityEngine;

namespace Snow.Game
{
  public sealed class PlayerMotor
  {
    GameContext _x;
    CharacterController _cc;

    public Vector3 Pos, Vel;
    public float Crouch, Bob, Fov, SprintBlend;
    public bool OnGround = true, Sprinting;
    public CharacterController Controller => _cc;
    public float Speed => new Vector2(Vel.x, Vel.z).magnitude;

    public void Init(GameContext ctx)
    {
      _x = ctx;
      var go = new GameObject("Player");
      go.layer = GameContext.IgnoreRaycast;
      _cc = go.AddComponent<CharacterController>();
      _cc.height = 1.8f; _cc.radius = 0.38f; _cc.center = new Vector3(0, 0.9f, 0); _cc.stepOffset = 0.4f; _cc.slopeLimit = 50;
    }

    /// <summary>New run, new day, black out: back at the motel door with the feel state cleared.</summary>
    public void PlaceAtMotel()
    {
      var md = _x.Town.buildings["motel"].door;
      var room = _x.View != null ? _x.View.Room7 : null;  // M1: wake in Room 7, facing into the room
      bool inRoom = room != null && room.spawn != null;
      Pos = inRoom ? room.spawn.position : md + new Vector3(0, 0, 3); Vel = Vector3.zero; Crouch = 0; Fov = _x.C.fov; SprintBlend = 0; Sprinting = false;
      _x.Look.Reset();
      if (inRoom) _x.Look.Yaw = room.spawn.eulerAngles.y;
      _x.Feel.Reset();
      _x.Combat.ResetFeel();
      _cc.enabled = false; _cc.transform.position = Pos; _cc.enabled = true;
    }

    /// <summary>Moves the player to p (caught at the station, scripted spots) with the feel state cleared.</summary>
    public void Teleport(Vector3 p)
    {
      Pos = new Vector3(p.x, 0, p.z); Vel = Vector3.zero; SprintBlend = 0; Sprinting = false;
      _x.Combat.ResetFeel();
      _cc.enabled = false; _cc.transform.position = Pos; _cc.enabled = true;
    }

    /// <summary>One frame of movement. packing: holding F at an owned bench (no walking).</summary>
    public void Tick(float dt, bool packing)
    {
      var C = _x.C;
      float ix = 0, iz = 0;
      if (SnowInput.Held(K.W)) iz += 1; if (SnowInput.Held(K.S)) iz -= 1;
      if (SnowInput.Held(K.A)) ix -= 1; if (SnowInput.Held(K.D)) ix += 1;
      bool crouching = SnowInput.Held(K.C) || SnowInput.Held(K.Ctrl);
      Crouch += ((crouching ? 1 : 0) - Crouch) * (1f - Mathf.Exp(-10f * dt));
      bool sprinting = SnowInput.Held(K.Shift) && iz > 0 && !crouching && !packing;
      // aiming or trying to fire cancels the sprint
      if ((SnowInput.AimHeld() && _x.Combat.Slot == 0) || SnowInput.FireHeld() || _x.Combat.FireBuf > 0) sprinting = false;
      Sprinting = sprinting;
      SprintBlend = Mathf.MoveTowards(SprintBlend, sprinting ? 1 : 0, dt * C.sprintBlendSpeed);
      float aim = _x.Feel.Aim;
      float maxSp = (packing ? 0 : crouching ? C.crouchSpeed : sprinting ? C.sprintSpeed : C.walkSpeed) * Mathf.Lerp(1f, 0.6f, aim);
      float il = Mathf.Sqrt(ix * ix + iz * iz);
      Vector3 wish = Vector3.zero;
      float yaw = _x.Look.Yaw;
      if (il > 0)
      {
        ix /= il; iz /= il;
        Vector3 f = new Vector3(Mathf.Sin(yaw), 0, Mathf.Cos(yaw)), r = new Vector3(Mathf.Cos(yaw), 0, -Mathf.Sin(yaw));
        wish = (f * iz + r * ix) * maxSp;
      }
      Vector3 hv = new Vector3(Vel.x, 0, Vel.z);
      float acc = OnGround ? C.groundAccel : C.airAccel;
      if (il > 0)
      {
        Vector3 dv = wish - hv; float m = Mathf.Min(dv.magnitude, acc * dt);
        if (dv.sqrMagnitude > 0) hv += dv.normalized * m;
      }
      else if (OnGround)
      {
        float sp = hv.magnitude, drop = Mathf.Max(sp, 2) * C.friction * dt, ns = Mathf.Max(0, sp - drop);
        if (sp > 0) hv *= ns / sp;
      }
      if (SnowInput.Pressed(K.Space) && OnGround && !crouching) { Vel.y = C.jumpSpeed; OnGround = false; }
      Vel.y -= C.gravity * dt;
      Vel = new Vector3(hv.x, Vel.y, hv.z);
      _cc.height = Mathf.Lerp(1.8f, 1.2f, Crouch); _cc.center = new Vector3(0, _cc.height / 2, 0);
      var flags = _cc.Move(Vel * dt);
      OnGround = (flags & CollisionFlags.Below) != 0;
      if (OnGround) Vel.y = -1f;
      if ((flags & CollisionFlags.Sides) != 0) { var actual = _cc.velocity; Vel.x = actual.x; Vel.z = actual.z; }
      Pos = _cc.transform.position;
      float speed = Speed;
      if (OnGround && speed > 0.5f) { float before = Mathf.Sin(Bob); Bob += dt * speed * 1.9f; if (before < 0 && Mathf.Sin(Bob) >= 0) _x.Sfx.PlayFootstep(SurfaceAt(Pos)); }
      Fov += ((C.fov + (sprinting && speed > C.walkSpeed ? C.sprintFov : 0)) - Fov) * (1f - Mathf.Exp(-6f * dt));
    }

    /// <summary>Footstep surface under p, from Town's layout: "pier", "road", "grass" (park), "sidewalk"
    /// (town blocks) or "sand" (everything else: the beach and the edges).</summary>
    public string SurfaceAt(Vector3 p)
    {
      float half = Town.ROAD / 2;
      if (p.z > Town.Shore && Mathf.Abs(p.x - 120) < 4.5f) return "pier";
      float x0 = Town.RX[0] - half, x1 = Town.RX[Town.RX.Length - 1] + half, z0 = Town.RZ[0] - half, z1 = Town.RZ[Town.RZ.Length - 1] + half;
      if (p.x < x0 || p.x > x1 || p.z < z0 || p.z > z1) return "sand";
      foreach (float x in Town.RX) if (Mathf.Abs(p.x - x) < half) return "road";
      foreach (float z in Town.RZ) if (Mathf.Abs(p.z - z) < half) return "road";
      var park = _x.Town.park;
      if (p.x > park.xMin + 1 && p.x < park.xMax - 1 && p.z > park.yMin + 1 && p.z < park.yMax - 1) return "grass";
      return "sidewalk";
    }

    /// <summary>Eye height with crouch and head bob, for the camera.</summary>
    public float EyeOffset(out float bobAmp)
    {
      var C = _x.C;
      // art bible C: 1.65 m for the Mixamo people; only while they are on (characters.json eyeHeight / crouchEyeHeight,
      // kept under the capsule so the Room 7 exit and doors are unchanged), else SnowConfig as before
      bool rigged = RiggedCharacters.Enabled; var cat = RiggedCharacters.Catalog;
      float stand = cat.EyeFor(rigged, false, C.eyeHeight, 1.8f), crouch = cat.EyeFor(rigged, true, C.crouchHeight, 1.2f);
      float eye = Mathf.Lerp(stand, crouch, Crouch);
      bobAmp = C.headBob * Mathf.Min(1, Speed / C.sprintSpeed) * (OnGround ? 1 : 0) * Mathf.Lerp(1f, 0.3f, _x.Feel.Aim);
      return eye + Mathf.Abs(Mathf.Sin(Bob)) * bobAmp * 2 - bobAmp;
    }
  }
}
