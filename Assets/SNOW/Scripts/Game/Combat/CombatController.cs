// PROTOTYPE - NOT FOR PRODUCTION
// W2-09: the pistol and fists (from SnowGame.Play.cs): fire buffer, semi-auto rate, reload with the
// mag granted part way, hitscan against cops and the world, punches, and the player's health
// (cop hits, regen, black out). Crimes go to the Sim police rules through CopDirector.
using UnityEngine;

namespace Snow.Game
{
  using Snow.Sim.Police;

  public sealed class CombatController
  {
    GameContext _x;

    /// <summary>Hotbar slot: 0 pistol, 1 fists, 2 brick, 3 six-pack, 4 cash.</summary>
    public int Slot;
    public int Ammo;
    public float ReloadT, FireT, PunchT, FireBuf;
    bool _reloadGranted;

    public float Health, DamageFlash;
    float _hurtT = 99;

    public void Init(GameContext ctx) { _x = ctx; }

    /// <summary>New run.</summary>
    public void Reset()
    {
      Slot = 0; Ammo = _x.C.pistolMag; ReloadT = 0; FireT = 0; PunchT = 0; DamageFlash = 0;
      ResetHealth();
    }

    public void ResetFeel() { FireBuf = 0; _reloadGranted = false; }
    public void ResetHealth() { Health = _x.C.health; _hurtT = 99; }

    /// <summary>Fire input: semi-auto with a short buffer; the click that captured the cursor never counts.
    /// Runs before movement (a buffered shot cancels the sprint).</summary>
    public void TickFireInput(float dt, bool phoneOpen)
    {
      FireBuf -= dt;
      if (!phoneOpen && _x.Locked && _x.FireClick()) FireBuf = _x.C.fireBuffer;
    }

    /// <summary>Weapons for one frame (after movement and interaction).</summary>
    public void Tick(float dt, bool phoneOpen)
    {
      var C = _x.C;
      bool sprinting = _x.Motor.Sprinting;
      FireT -= dt; PunchT = Mathf.Max(0, PunchT - dt);
      if (ReloadT > 0)
      {
        // until the mag seats, sprinting, swapping or firing (with rounds left) abandons the reload
        bool cancel = !_reloadGranted && (sprinting || Slot != 0 || (FireBuf > 0 && Ammo > 0));
        if (cancel) ReloadT = 0;
        else
        {
          ReloadT -= dt;
          if (!_reloadGranted && 1 - ReloadT / C.reloadSecs >= C.reloadGrantAt) { Ammo = C.pistolMag; _reloadGranted = true; }
          if (ReloadT < 0) ReloadT = 0;
        }
      }
      if (SnowInput.Pressed(K.R)) StartReload(sprinting);
      bool ready = !phoneOpen && _x.Locked && FireT <= 0 && _x.Motor.SprintBlend < C.sprintFireBlock;
      if (Slot == 0)
      {
        if (ready && FireBuf > 0 && ReloadT <= 0)
        {
          FireBuf = 0;
          if (Ammo <= 0) { _x.Sfx.Play("empty"); StartReload(false); }
          else Fire();
          FireT = Mathf.Max(FireT, -dt) + C.pistolRate;
        }
      }
      else if (Slot == 1 && ready && (SnowInput.FireHeld() || FireBuf > 0)) { FireBuf = 0; Punch(); FireT = Mathf.Max(FireT, -dt) + C.punchRate; }
    }

    /// <summary>Starts a reload if the pistol is out, not full, not already reloading and not sprinting.</summary>
    void StartReload(bool sprinting)
    {
      var C = _x.C;
      if (Slot != 0 || Ammo >= C.pistolMag || ReloadT > 0 || sprinting) return;
      ReloadT = C.reloadSecs; _reloadGranted = false;
      if (Mathf.Approximately(C.reloadSecs, 1.4f)) _x.Sfx.Play("reload");
      else _x.Sfx.Play("reload", Mathf.Clamp(1.4f / C.reloadSecs, 0.8f, 1.25f));
    }

    void Fire()
    {
      var C = _x.C; var look = _x.Look; var feel = _x.Feel;
      var rng = _x.Sim.State.Rng.Combat;
      Ammo--; _x.Sfx.Play("shot");
      // the shot leaves along view + current aim punch, sampled uniformly inside the spread cone; recoil is added after
      float spread = feel.CurrentSpread(), r = spread * Mathf.Sqrt(rng.Next01()), th = rng.Next01() * Mathf.PI * 2f;
      float ap = look.Pitch + look.RecoilP + r * Mathf.Sin(th);
      float ay = look.Yaw + look.RecoilY + r * Mathf.Cos(th) / Mathf.Max(0.2f, Mathf.Cos(ap));
      Vector3 dir = Quaternion.Euler(-ap * Mathf.Rad2Deg, ay * Mathf.Rad2Deg, 0) * Vector3.forward;
      float climb = Mathf.Lerp(1f, 0.5f, feel.Aim);
      look.RecoilP += C.recoil * 0.6f * climb; look.RecoilY += (_x.Rng() - 0.5f) * C.recoil * 0.4f * climb;
      feel.OnFire();
      Vector3 o = _x.Cam.transform.position;
      float best = 80; CopAgent hitCop = null; bool head = false;
      RaycastHit hit; bool hitWorld = false;
      if (Physics.Raycast(o, dir, out hit, 80, _x.WorldMask, QueryTriggerInteraction.Ignore)) { best = hit.distance; hitWorld = true; }
      foreach (var c in _x.Cops.Agents)
      {
        if (c.Down) continue;
        float th2 = RaySphere(o, dir, c.Pos + Vector3.up * C.headHeight, C.headRadius);
        float tb = RayBox(o, dir, new Bounds(c.Pos + Vector3.up * 1.15f, new Vector3(0.9f, 2.3f, 0.9f)));
        float tt = Mathf.Min(th2, tb);
        if (tt < best) { best = tt; hitCop = c; head = th2 < float.PositiveInfinity; }
      }
      Vector3 hp = o + dir * best;
      _x.Fx.Tracer(feel.MuzzlePos, hp, "#ffe08a");
      // the shot itself is a crime: the police rules decide whether anyone saw it (BUGS H6)
      _x.Cops.ReportCrime(CrimeKind.Gunshot, -1);
      if (hitCop != null)
      {
        bool killed = HurtCop(hitCop, C.pistolDamage * (head ? 2 : 1), hp, CrimeKind.HitCop);
        feel.OnHitCop(hitCop, head, killed, dir, hp, false);
      }
      else if (hitWorld) feel.OnHitWorld(hit);
    }

    /// <summary>Distance along a normalised ray to a sphere, or infinity.</summary>
    static float RaySphere(Vector3 o, Vector3 d, Vector3 centre, float radius)
    {
      Vector3 m = o - centre;
      float b = Vector3.Dot(m, d), c = Vector3.Dot(m, m) - radius * radius;
      if (c > 0 && b > 0) return float.PositiveInfinity;
      float disc = b * b - c;
      if (disc < 0) return float.PositiveInfinity;
      return Mathf.Max(0, -b - Mathf.Sqrt(disc));
    }

    static float RayBox(Vector3 o, Vector3 d, Bounds b)
    {
      float dist;
      return b.IntersectRay(new Ray(o, d), out dist) ? dist : float.PositiveInfinity;
    }

    void Punch()
    {
      PunchT = 0.25f; _x.Sfx.Play("fistWhoosh"); _x.Feel.OnPunch();
      Vector3 f = _x.Look.Forward, pos = _x.Motor.Pos;
      foreach (var c in _x.Cops.Agents)
      {
        if (c.Down) continue;
        Vector3 d = c.Pos - pos; d.y = 0; float dist = d.magnitude;
        if (dist < 2 && Vector3.Dot(d / dist, f) > 0.6f)
        {
          Vector3 at = c.Pos + Vector3.up * 1.6f;
          bool killed = HurtCop(c, _x.C.punchDamage, at, CrimeKind.PunchCop);
          _x.Feel.OnHitCop(c, false, killed, f, at, true);
          break;
        }
      }
    }

    /// <summary>Damages a cop, reports the crime (the victim witnesses it) and downs it at 0 hp. True if downed.</summary>
    bool HurtCop(CopAgent c, float dmg, Vector3 at, CrimeKind kind)
    {
      c.Hp -= dmg; _x.Fx.Puff(at, "#ff5d5d", 8, 0.07f);
      _x.Cops.ReportCrime(kind, c.Id);
      if (c.Hp > 0) return false;
      _x.Cops.Downed(c);
      return true;
    }

    /// <summary>A cop bullet hit the player.</summary>
    public void TakeHit(float dmg)
    {
      Health -= dmg; _hurtT = 0; DamageFlash = 1; _x.Sfx.Play("hurt");
    }

    /// <summary>Regen after a quiet spell and the damage flash. True when health ran out (black out).</summary>
    public bool TickHealth(float dt)
    {
      var C = _x.C;
      DamageFlash = Mathf.Max(0, DamageFlash - dt * 2);
      _hurtT += dt;
      if (_hurtT > C.regenDelay) Health = Mathf.Min(C.health, Health + C.regenRate * dt);
      _x.Sim.Player.Health = Mathf.CeilToInt(Mathf.Max(0, Health));
      return Health <= 0;
    }
  }
}
