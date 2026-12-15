// PROTOTYPE - NOT FOR PRODUCTION
// The pistol and fists over the Sim's combat rules (M1-12): Sim/Combat PlayerCombat owns the mag, reserve,
// cooldowns, reload (mag granted part way, cancel before that), fist combo and the player's health;
// HitMath does the ray and cone tests and the damage; every hit lands through HitRegistry. This class
// keeps the input, the fire buffer, the sprint gate, recoil and the hit feedback, and reports crimes to
// the police rules through CopDirector.
using UnityEngine;

namespace Snow.Game
{
  using Snow.Sim;
  using Snow.Sim.Combat;
  using Snow.Sim.Police;

  public sealed class CombatController
  {
    GameContext _x;

    /// <summary>Hotbar slot: 0 pistol, 1 fists, 2 brick, 3 six-pack, 4 cash.</summary>
    public int Slot;
    public float PunchT, FireBuf;
    public float DamageFlash;

    public void Init(GameContext ctx) { _x = ctx; }

    PlayerCombat Fighter => _x.Sim.Fighter;
    CombatRules Rules => _x.Sim.CombatRules;

    /// <summary>Rounds in the mag.</summary>
    public int Ammo => _x.Sim.Player.Pistol.Mag;
    /// <summary>Rounds in reserve (bought; starts empty).</summary>
    public int Reserve => _x.Sim.Player.Pistol.Reserve;
    /// <summary>Seconds of reload left (0 = not reloading).</summary>
    public float ReloadT => (float)Fighter.ReloadLeft;
    public float Health => (float)Fighter.Health;
    public float MaxHealth => Rules.PlayerHp;

    /// <summary>New run (after the Sim's NewGame).</summary>
    public void Reset()
    {
      Slot = CanSelect(0) ? 0 : 1; PunchT = 0; DamageFlash = 0;
      ResetHealth();
    }

    public void ResetFeel() { FireBuf = 0; }
    public void ResetHealth() { Fighter.HealFull(); }

    /// <summary>Dev refill: pistol owned, full mag and reserve.</summary>
    public void Refill()
    {
      var p = _x.Sim.Player.Pistol;
      p.Owned = true; p.Mag = Rules.MagSize; p.Reserve = Rules.ReserveMax;
    }

    // ---- hotbar ---------------------------------------------------------------------------------

    static HotbarSlot SimSlot(int k) => k == 0 ? HotbarSlot.Pistol : k == 1 ? HotbarSlot.Fists : k == 4 ? HotbarSlot.Cash : HotbarSlot.Bag;

    /// <summary>The Sim's hotbar lock: pistol needs owning, brick needs cans, six-pack needs packs, cash needs cash.</summary>
    public bool CanSelect(int k)
    {
      var bag = _x.Sim.Bag;
      bool items = k == 2 ? bag.LooseCans > 0 : k == 3 ? bag.PackCount > 0 : !bag.IsEmpty;
      return Fighter.CanSelect(SimSlot(k), items, _x.Sim.Wallet.Total > 0);
    }

    /// <summary>Selects slot k if it is unlocked. False (and a deny sound) when locked.</summary>
    public bool Select(int k)
    {
      if (!CanSelect(k)) { _x.Sfx.Play("uiDeny"); return false; }
      Slot = k;
      return true;
    }

    /// <summary>Mouse wheel: the next unlocked slot in that direction.</summary>
    public void Cycle(int dir)
    {
      for (int i = 1; i <= 5; i++)
      {
        int k = ((Slot + dir * i) % 5 + 5) % 5;
        if (CanSelect(k)) { Slot = k; return; }
      }
    }

    // ---- per frame ------------------------------------------------------------------------------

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
      PunchT = Mathf.Max(0, PunchT - dt);
      // until the mag seats, sprinting or swapping away abandons the reload (firing with rounds left: TryFire)
      if (sprinting || Slot != 0) Fighter.CancelReload();
      // M1Run ticks the fighter on the 20 Hz step
      if (SnowInput.Pressed(K.R)) StartReload(sprinting);
      bool ready = !phoneOpen && _x.Locked && _x.Motor.SprintBlend < C.sprintFireBlock;
      if (Slot == 0)
      {
        if (ready && FireBuf > 0)
        {
          switch (Fighter.TryFire())
          {
            case FireResult.Fired: FireBuf = 0; Fire(); break;
            case FireResult.Empty: FireBuf = 0; _x.Sfx.Play("empty"); StartReload(false); break;
            // Cooldown / Reloading: keep the buffer, so an early click still fires when the gun is ready
          }
        }
      }
      else if (Slot == 1 && ready && (SnowInput.FireHeld() || FireBuf > 0) && Fighter.TrySwing() > 0) { FireBuf = 0; Punch(); }
    }

    /// <summary>Starts a reload if the pistol is out and not sprinting (the Sim checks mag, reserve and state).</summary>
    void StartReload(bool sprinting)
    {
      if (Slot != 0 || sprinting || !Fighter.StartReload()) return;
      float secs = (float)Rules.ReloadSec;
      if (Mathf.Approximately(secs, 1.4f)) _x.Sfx.Play("reload");
      else _x.Sfx.Play("reload", Mathf.Clamp(1.4f / Mathf.Max(0.01f, secs), 0.8f, 1.25f));
    }

    void Fire()
    {
      var C = _x.C; var look = _x.Look; var feel = _x.Feel;
      var rng = _x.Sim.State.Rng.Combat;
      _x.Sfx.Play("shot");
      // the shot leaves along view + current aim punch, sampled uniformly inside the spread cone; recoil is added after
      float spread = feel.CurrentSpread(), r = spread * Mathf.Sqrt(rng.Next01()), th = rng.Next01() * Mathf.PI * 2f;
      float ap = look.Pitch + look.RecoilP + r * Mathf.Sin(th);
      float ay = look.Yaw + look.RecoilY + r * Mathf.Cos(th) / Mathf.Max(0.2f, Mathf.Cos(ap));
      Vector3 dir = Quaternion.Euler(-ap * Mathf.Rad2Deg, ay * Mathf.Rad2Deg, 0) * Vector3.forward;
      float climb = Mathf.Lerp(1f, 0.5f, feel.Aim);
      look.RecoilP += C.recoil * 0.6f * climb; look.RecoilY += (_x.Rng() - 0.5f) * C.recoil * 0.4f * climb;
      feel.OnFire();
      Vector3 o = _x.Cam.transform.position;
      V3 so = GameContext.ToSim(o), sd = GameContext.ToSim(dir);
      double best = 80; CopAgent hitCop = null; bool head = false;
      RaycastHit hit; bool hitWorld = false;
      if (Physics.Raycast(o, dir, out hit, 80, _x.WorldMask, QueryTriggerInteraction.Ignore)) { best = hit.distance; hitWorld = true; }
      var cops = _x.Cops.Agents;
      for (int i = 0; i < cops.Count; i++)
      {
        var c = cops[i];
        if (c.Down) continue;
        double th2 = HitMath.RaySphere(so, sd, GameContext.ToSim(c.Pos + Vector3.up * C.headHeight), C.headRadius);
        double tb = HitMath.RayBox(so, sd, GameContext.ToSim(c.Pos + Vector3.up * 1.15f), new V3(0.9f, 2.3f, 0.9f));
        double tt = System.Math.Min(th2, tb);
        if (tt < best) { best = tt; hitCop = c; head = th2 < HitMath.Miss; }
      }
      int ped = _x.Street.RayTest(so, sd, ref best);  // H18: pedestrians and robbers
      if (ped >= 0) hitCop = null;
      Vector3 hp = o + dir * (float)best;
      _x.Fx.Tracer(feel.MuzzlePos, hp, "#ffe08a");
      // the shot itself is a crime: the police rules decide whether anyone saw it (BUGS H6)
      _x.Cops.ReportCrime(CrimeKind.Gunshot, -1);
      if (hitCop != null)
      {
        bool killed = HurtCop(hitCop, HitMath.PistolDamage(Rules, best, head), 0, hp, CrimeKind.HitCop);
        feel.OnHitCop(hitCop, head, killed, dir, hp, false);
      }
      else if (ped >= 0) { _x.Street.Hurt(ped, HitMath.PistolDamage(Rules, best, false), 0, hp, true); _x.Sfx.PlayAt("punchHit", hp); }
      else if (hitWorld) feel.OnHitWorld(hit);
    }

    void Punch()
    {
      PunchT = 0.25f; _x.Sfx.Play("fistWhoosh"); _x.Feel.OnPunch();
      Vector3 f = _x.Look.Forward, pos = _x.Motor.Pos;
      V3 sp = GameContext.ToSim(pos), sf = GameContext.ToSim(f);
      var cops = _x.Cops.Agents;
      for (int i = 0; i < cops.Count; i++)
      {
        var c = cops[i];
        if (c.Down) continue;
        bool los = !Rules.FistNeedsLineOfSight || !_x.LineBlocked(pos, c.Pos);
        if (!HitMath.InPunchCone(Rules, sp, sf, GameContext.ToSim(c.Pos), los)) continue;
        double stagger;
        int dmg = Fighter.FistLanded(out stagger);
        Vector3 at = c.Pos + Vector3.up * 1.6f;
        bool killed = HurtCop(c, dmg, stagger, at, CrimeKind.PunchCop);
        _x.Feel.OnHitCop(c, false, killed, f, at, true);
        return;
      }
      int ped = _x.Street.PunchTest(Rules, sp, sf, pos);  // H18
      if (ped < 0) { PunchWall(); return; }
      double st; int d = Fighter.FistLanded(out st);
      _x.Street.Hurt(ped, d, st, pos + f * 0.8f + Vector3.up * 1.5f, false);
      _x.Sfx.Play("punchHit");
    }

    const float PunchWallM = 1.2f;  // sound-designer spec: a swing that meets world geometry this close

    /// <summary>A swing with no one in the cone: knuckles on the wall if one is within reach (M1-19 cuts).</summary>
    void PunchWall()
    {
      var cam = _x.Cam; if (cam == null) return;
      RaycastHit hit;
      if (Physics.Raycast(cam.transform.position, cam.transform.forward, out hit, PunchWallM, _x.WorldMask, QueryTriggerInteraction.Ignore))
        _x.Sfx.PlayAt("punchWall", hit.point);
    }

    /// <summary>Lands a hit through the registry, reports the crime (the victim witnesses it) and downs the cop
    /// when knocked out. True if downed.</summary>
    bool HurtCop(CopAgent c, int dmg, double stagger, Vector3 at, CrimeKind kind)
    {
      var r = _x.Sim.Hits.Hit(c.Id, dmg, false, stagger);
      if (!r.Hit) return false;
      _x.Fx.Puff(at, "#ff5d5d", 8, 0.07f);
      _x.Cops.ReportCrime(kind, c.Id);
      if (!r.KnockedOut) return false;
      _x.Cops.Downed(c);
      return true;
    }

    /// <summary>A cop bullet hit the player. pipDeg: where it came from (HitMath.PipAngleDeg).</summary>
    public void TakeHit(int dmg, double pipDeg)
    {
      Fighter.TakeHit(dmg, pipDeg); DamageFlash = 1; _x.Sfx.Play("hurt");
    }

    /// <summary>M1: the brain already applied the damage in the Sim; this is only the flash, sound and pip.
    /// A fist hit plays playerPunched instead of hurt (M1-19 part 2).</summary>
    public void HitFeedback(double pipDeg, bool melee = false)
    {
      LastPipDeg = (float)pipDeg; DamageFlash = 1; _x.Sfx.Play(melee ? "playerPunched" : "hurt");
    }

    /// <summary>Direction of the last hit (degrees, 0 = ahead), for a damage pip.</summary>
    public float LastPipDeg;

    /// <summary>The damage flash fade. PlayerState.Health is M1Run.Mirror's (TD sign-off).</summary>
    public bool TickHealth(float dt)
    {
      DamageFlash = Mathf.Max(0, DamageFlash - dt * 2);
      return false;  // KO is a Caught outcome inside M1Run (M1Driver wakes you)
    }
  }
}
