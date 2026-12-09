// Snow.Sim combat (M1-12): the player's side of combat (GAME_PLAN 10.1, 10.2): health and regen, damage
// pips, fists (0.45 s, 3-hit combo ×1.6 + 0.4 s stagger, 1 s window), the pistol (buy $400 dirty, 12-round
// mag, 0.15 s semi-auto, 1.4 s reload with ammo granted at 70% and no cancel after that, reserve bought
// 12 rounds for $15 up to 48), the hotbar (1 Fists · 2 Pistol locked until bought · 3 Bag · 4 Cash) and
// cop attacks. Times are seconds (double); every input is NaN-checked.
using System;
using System.Globalization;

namespace Snow.Sim.Combat
{
  /// <summary>Saveable pistol state. PlayerState needs one field for it (GameState's owner):
  /// <c>public Snow.Sim.Combat.PistolState Pistol = new Snow.Sim.Combat.PistolState();</c>
  /// Never touched by Caught (GAME_PLAN 7.5).</summary>
  [Serializable]
  public sealed class PistolState
  {
    public bool Owned;
    public int Mag;
    public int Reserve;

    public override string ToString() =>
      "Pistol(" + Owned + "," + Mag.ToString(CultureInfo.InvariantCulture) + "," + Reserve.ToString(CultureInfo.InvariantCulture) + ")";
  }

  public enum HotbarSlot { Fists = 1, Pistol = 2, Bag = 3, Cash = 4 }

  public enum FireResult { Fired, NotOwned, Cooldown, Reloading, Empty }

  public enum CombatBuy { Ok, AlreadyOwned, NotOwned, NoCash, Full, Locked }

  /// <summary>Player combat rules and the transient (not saved) timers: health, cooldowns, reload, combo.</summary>
  public sealed class PlayerCombat
  {
    public readonly CombatRules Rules;
    public readonly PistolState Pistol;

    /// <summary>Health as a double for smooth regen; <see cref="HealthInt"/> goes to PlayerState.Health.</summary>
    public double Health { get; private set; }
    public double SinceHurtSec { get; private set; } = 99;
    public double FistCooldown { get; private set; }
    public double PistolCooldown { get; private set; }
    /// <summary>Seconds left on a reload (0 = not reloading).</summary>
    public double ReloadLeft { get; private set; }
    public bool ReloadGranted { get; private set; }
    public int ComboCount { get; private set; }
    public double SinceFistHit { get; private set; } = 99;
    /// <summary>Angle (deg, + = right) of the last hit taken, for the damage-direction pip.</summary>
    public double LastPipDeg { get; private set; }

    public PlayerCombat(CombatRules rules, PistolState pistol)
    {
      Rules = rules ?? throw new ArgumentNullException(nameof(rules));
      Pistol = pistol ?? throw new ArgumentNullException(nameof(pistol));
      Health = rules.PlayerHp;
    }

    public int HealthInt => (int)Math.Ceiling(Math.Max(0, Health));
    public bool IsDown => Health <= 0;
    public bool Reloading => ReloadLeft > 0;

    static double Dt(double dt) => double.IsNaN(dt) || double.IsInfinity(dt) || dt < 0 ? 0 : dt;

    /// <summary>Timers, regen after RegenDelaySec without damage, reload progress (mag granted at 70%).</summary>
    public void Tick(double dt)
    {
      dt = Dt(dt);
      FistCooldown = Math.Max(0, FistCooldown - dt);
      PistolCooldown = Math.Max(0, PistolCooldown - dt);
      SinceHurtSec += dt;
      SinceFistHit += dt;
      if (SinceFistHit > Rules.ComboWindowSec) ComboCount = 0;
      if (!IsDown && SinceHurtSec > Rules.RegenDelaySec) Health = Math.Min(Rules.PlayerHp, Health + Rules.RegenPerSec * dt);
      if (ReloadLeft > 0)
      {
        ReloadLeft = Math.Max(0, ReloadLeft - dt);
        double progress = Rules.ReloadSec > 0 ? 1 - ReloadLeft / Rules.ReloadSec : 1;
        if (!ReloadGranted && progress >= Rules.ReloadGrantAt) GrantMag();
        if (ReloadLeft <= 0 && !ReloadGranted) GrantMag();
      }
    }

    void GrantMag()
    {
      int need = Math.Max(0, Rules.MagSize - Pistol.Mag);
      int take = Math.Min(need, Pistol.Reserve);
      Pistol.Mag += take;
      Pistol.Reserve -= take;
      ReloadGranted = true;
    }

    /// <summary>A hit on the player. Damage ≤ 0 or NaN does nothing. pipDeg from HitMath.PipAngleDeg.</summary>
    public void TakeHit(int damage, double pipDeg = 0)
    {
      if (damage <= 0) return;
      Health = Math.Max(0, Health - damage);
      SinceHurtSec = 0;
      LastPipDeg = double.IsNaN(pipDeg) || double.IsInfinity(pipDeg) ? 0 : pipDeg;
    }

    /// <summary>Back to full health (sleep, wake after caught / black out).</summary>
    public void HealFull() { Health = Rules.PlayerHp; SinceHurtSec = 99; }

    /// <summary>Load: health from the save (PlayerState.Health), clamped to 1..PlayerHp. 0 or less (an old save
    /// without the field) = full. Regen runs at once, as after a long calm.</summary>
    public void RestoreHealth(int hp) { Health = hp <= 0 ? Rules.PlayerHp : Math.Min(Rules.PlayerHp, hp); SinceHurtSec = 99; }

    // ---- hotbar -----------------------------------------------------------------------------------

    /// <summary>Locked or empty slots can't be selected: pistol needs owning, bag needs product, cash needs cash.</summary>
    public bool CanSelect(HotbarSlot slot, bool bagHasItems, bool hasCash)
    {
      switch (slot)
      {
        case HotbarSlot.Fists: return true;
        case HotbarSlot.Pistol: return Pistol.Owned;
        case HotbarSlot.Bag: return bagHasItems;
        case HotbarSlot.Cash: return hasCash;
        default: return false;
      }
    }

    // ---- fists ------------------------------------------------------------------------------------

    /// <summary>Starts a punch if the fist cooldown is over. Returns the combo index this swing would be (1..ComboHit),
    /// or 0 if it can't swing yet. Call <see cref="FistLanded"/> when it connects.</summary>
    public int TrySwing()
    {
      if (FistCooldown > 0 || IsDown) return 0;
      FistCooldown = Rules.FistIntervalSec;
      return ComboCount + 1;
    }

    /// <summary>The swing connected: returns damage and stagger for the registry; the combo resets after its hit.</summary>
    public int FistLanded(out double staggerSec)
    {
      int index = ComboCount + 1;
      int dmg = HitMath.FistDamage(Rules, index);
      staggerSec = index == Rules.ComboHit ? Rules.ComboStaggerSec : 0;
      ComboCount = index >= Rules.ComboHit ? 0 : index;
      SinceFistHit = 0;
      return dmg;
    }

    // ---- pistol -----------------------------------------------------------------------------------

    /// <summary>One trigger pull (semi-auto: the Runtime sends one per click). Uses one round.</summary>
    public FireResult TryFire()
    {
      if (!Pistol.Owned) return FireResult.NotOwned;
      if (PistolCooldown > 0) return FireResult.Cooldown;
      if (Reloading)
      {
        if (ReloadGranted || Pistol.Mag <= 0) return FireResult.Reloading;
        ReloadLeft = 0; // firing with rounds left abandons a reload before the mag seats (today's feel)
      }
      if (Pistol.Mag <= 0) return FireResult.Empty;
      Pistol.Mag--;
      PistolCooldown = Rules.PistolIntervalSec;
      return FireResult.Fired;
    }

    /// <summary>Starts a reload when the pistol is owned, not full, not reloading and there is reserve.</summary>
    public bool StartReload()
    {
      if (!Pistol.Owned || Reloading || Pistol.Mag >= Rules.MagSize || Pistol.Reserve <= 0) return false;
      ReloadLeft = Rules.ReloadSec > 0 ? Rules.ReloadSec : 0;
      ReloadGranted = false;
      if (ReloadLeft <= 0) GrantMag();
      return true;
    }

    /// <summary>Sprinting or swapping away cancels a reload, but only before the mag is granted.</summary>
    public bool CancelReload()
    {
      if (!Reloading || ReloadGranted) return false;
      ReloadLeft = 0;
      return true;
    }

    /// <summary>Buys the pistol from Lefty with dirty cash (GAME_PLAN 7.2); comes loaded with StartLoaded.</summary>
    public CombatBuy BuyPistol(Wallet wallet, bool unlocked)
    {
      if (wallet == null) return CombatBuy.NoCash;
      if (Pistol.Owned) return CombatBuy.AlreadyOwned;
      if (!unlocked) return CombatBuy.Locked;
      if (wallet.Dirty < Rules.PistolPrice || wallet.TrySpend(Rules.PistolPrice) != MoneyResult.Ok) return CombatBuy.NoCash;
      Pistol.Owned = true;
      Pistol.Mag = Rules.StartLoaded;
      Pistol.Reserve = Rules.StartReserve;
      return CombatBuy.Ok;
    }

    /// <summary>Buys one box of ammo (12 rounds, $15 dirty) if it fits under the reserve cap.</summary>
    public CombatBuy BuyAmmo(Wallet wallet)
    {
      if (wallet == null) return CombatBuy.NoCash;
      if (!Pistol.Owned) return CombatBuy.NotOwned;
      if (Pistol.Reserve + Rules.AmmoRounds > Rules.ReserveMax) return CombatBuy.Full;
      if (wallet.Dirty < Rules.AmmoPrice || wallet.TrySpend(Rules.AmmoPrice) != MoneyResult.Ok) return CombatBuy.NoCash;
      Pistol.Reserve += Rules.AmmoRounds;
      return CombatBuy.Ok;
    }

    /// <summary>True when the state could have come from these rules (save validator).</summary>
    public static bool IsValid(PistolState s, CombatRules r) =>
      s != null && r != null && s.Mag >= 0 && s.Mag <= r.MagSize && s.Reserve >= 0 && s.Reserve <= r.ReserveMax
      && (s.Owned || (s.Mag == 0 && s.Reserve == 0));
  }

  /// <summary>Cop weapon timing and damage (baton ★2, pistol ★3).</summary>
  public static class CopAttack
  {
    /// <summary>Seconds until the next cop pistol shot: interval × (jitterMin + jitterSpan × u).</summary>
    public static double PistolInterval(CombatRules r, IRandom rng)
    {
      double u = rng != null ? rng.Next01() : 0.5;
      if (double.IsNaN(u) || u < 0 || u >= 1) u = 0.5;
      return r.CopPistolIntervalSec * (r.CopPistolJitterMin + r.CopPistolJitterSpan * u);
    }

    public static int Damage(CombatRules r, HitSource source) =>
      source == HitSource.Baton ? r.BatonDamage : source == HitSource.CopPistol ? r.CopPistolDamage : 0;
  }
}
