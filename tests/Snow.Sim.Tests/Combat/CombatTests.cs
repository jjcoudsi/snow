// M1-12: Sim/Combat (GAME_PLAN 10.1, 10.2; weapons.json). Done bar: NaN-free hit maths. Plus fists combo,
// pistol fire/reload/ammo, hit registry KO and cart-off, hotbar locks, cop timing, pips.
using System;
using System.Collections.Generic;
using NUnit.Framework;
using Snow.Sim.Combat;

namespace Snow.Sim.Tests.Combat
{
  static class Cb
  {
    static GameDefs _defs;
    public static GameDefs Defs() => _defs ??= DefsLoader.Load(Snow.Sim.Tests.Core.TuningTests.ReadData);
    public static CombatRules R() => CombatRules.FromDefs(Defs());
    public static Wallet Wallet(long dirty, long clean = 0) =>
      new Wallet(new WalletState { Dirty = dirty, Clean = clean, LimitsDay = 1 }, EconomyRules.FromDefs(Defs()));
    public static readonly float[] Nasty = { float.NaN, float.PositiveInfinity, float.NegativeInfinity, float.MaxValue, -float.MaxValue, 0f, 1e-30f };
    public static V3 V(float x, float y, float z) => new V3(x, y, z);
  }

  public class CombatRulesTests
  {
    [Test]
    public void RulesComeFromWeaponsAndTuning()
    {
      var r = Cb.R();
      Assert.That((r.PlayerHp, r.RegenPerSec, r.RegenDelaySec, r.CopHp, r.CivilianHp), Is.EqualTo((100, 12.0, 5.0, 100, 60)));
      Assert.That((r.FistDamage, r.FistIntervalSec, r.FistReachM, r.FistConeDeg, r.FistNeedsLineOfSight), Is.EqualTo((18, 0.45, 2.0, 53.0, true)));
      Assert.That((r.ComboHit, r.ComboDamageMul, r.ComboStaggerSec, r.ComboWindowSec), Is.EqualTo((3, 1.6, 0.4, 1.0)));
      Assert.That((r.PistolPrice, r.PistolDamage, r.PistolHeadMul, r.PistolIntervalSec, r.MagSize, r.StartLoaded), Is.EqualTo((400L, 34, 2.0, 0.15, 12, 12)));
      Assert.That((r.ReloadSec, r.ReloadGrantAt, r.FalloffStartM, r.FalloffSpanM, r.FalloffMinMul), Is.EqualTo((1.4, 0.7, 20.0, 40.0, 0.6)));
      Assert.That((r.AmmoPrice, r.AmmoRounds, r.ReserveMax, r.StartReserve), Is.EqualTo((15L, 12, 48, 0)));
      Assert.That((r.BatonDamage, r.BatonIntervalSec, r.CopPistolDamage, r.CopPistolIntervalSec), Is.EqualTo((8, 1.2, 11, 1.32)));
    }
  }

  public class HitMathTests
  {
    [TestCase(0, 34)] [TestCase(20, 34)] [TestCase(40, 20)] [TestCase(30, 26)] [TestCase(60, 20)] [TestCase(1000, 20)]
    public void PistolFalloffClamp(double d, int expect)
    {
      Assert.That(HitMath.PistolDamage(Cb.R(), d, false), Is.EqualTo(expect));
    }

    [Test]
    public void HeadshotDoubles()
    {
      var r = Cb.R();
      Assert.That(HitMath.PistolDamage(r, 5, true), Is.EqualTo(68));
      Assert.That(HitMath.PistolDamage(r, 100, true), Is.EqualTo(41)); // 68 × 0.6 = 40.8
    }

    [Test]
    public void FalloffIsNaNFreeAndBounded()
    {
      var r = Cb.R();
      foreach (double d in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity, double.MaxValue, -double.MaxValue, double.Epsilon, -1 })
      {
        double f = HitMath.Falloff(r, d);
        Assert.That(double.IsNaN(f) || double.IsInfinity(f), Is.False, d.ToString());
        Assert.That(f, Is.InRange(0.6, 1.0), d.ToString());
        Assert.That(HitMath.PistolDamage(r, d, true), Is.InRange(0, 68));
      }
      var bad = new CombatRules { FalloffSpanM = 0 };
      Assert.That(HitMath.Falloff(bad, 25), Is.EqualTo(0.6));
      var nanRules = new CombatRules { FalloffSpanM = double.NaN, FalloffMinMul = double.NaN, PistolHeadMul = double.NaN };
      Assert.That(double.IsNaN(HitMath.Falloff(nanRules, 30)), Is.False);
      Assert.That(HitMath.PistolDamage(nanRules, 30, true), Is.EqualTo(0));
    }

    [Test]
    public void ToHpNeverNaNOrNegative()
    {
      Assert.That(HitMath.ToHp(double.NaN), Is.EqualTo(0));
      Assert.That(HitMath.ToHp(-5), Is.EqualTo(0));
      Assert.That(HitMath.ToHp(double.PositiveInfinity), Is.EqualTo(int.MaxValue));
      Assert.That(HitMath.ToHp(28.5), Is.EqualTo(29));
    }

    [Test]
    public void FistComboThirdHitTimes16()
    {
      var r = Cb.R();
      Assert.That((HitMath.FistDamage(r, 1), HitMath.FistDamage(r, 2), HitMath.FistDamage(r, 3)), Is.EqualTo((18, 18, 29)));
    }

    [Test]
    public void PunchConeReachAndLineOfSight()
    {
      var r = Cb.R();
      V3 me = V3.Zero, fwd = Cb.V(0, 0, 1);
      Assert.That(HitMath.InPunchCone(r, me, fwd, Cb.V(0, 0, 1.9f), true), Is.True);
      Assert.That(HitMath.InPunchCone(r, me, fwd, Cb.V(0, 0, 2.1f), true), Is.False, "reach 2 m");
      Assert.That(HitMath.InPunchCone(r, me, fwd, Cb.V(0, 0, 1.9f), false), Is.False, "needs line of sight");
      Assert.That(HitMath.InPunchCone(r, me, fwd, Cb.V(1.2f, 0, 1f), true), Is.True, "50° off");
      Assert.That(HitMath.InPunchCone(r, me, fwd, Cb.V(1.5f, 0, 1f), true), Is.False, "56° off");
      Assert.That(HitMath.InPunchCone(r, me, fwd, Cb.V(0, 0, -1), true), Is.False);
      Assert.That(HitMath.InPunchCone(r, me, fwd, Cb.V(0, 1.5f, 0), true), Is.True, "on top of the target");
      Assert.That(HitMath.InPunchCone(r, me, Cb.V(0, 1, 0), Cb.V(0, 0, 1), true), Is.False, "no ground forward");
    }

    [Test]
    public void EveryFunctionIsNaNFreeOnNastyInput()
    {
      var r = Cb.R();
      var rng = new SimRandom(5).Combat;
      foreach (float a in Cb.Nasty)
        foreach (float b in Cb.Nasty)
        {
          var p = Cb.V(a, b, a); var q = Cb.V(b, a, 1); var dir = Cb.V(a, 0, b);
          double s = HitMath.RaySphere(p, dir, q, b);
          double x = HitMath.RayBox(p, dir, q, Cb.V(1, 2, 1));
          double pip = HitMath.PipAngleDeg(p, dir, q);
          Assert.That(double.IsNaN(s) || s < 0, Is.False, "sphere " + a + "," + b);
          Assert.That(double.IsNaN(x) || x < 0, Is.False, "box " + a + "," + b);
          Assert.That(double.IsNaN(pip) || double.IsInfinity(pip), Is.False, "pip " + a + "," + b);
          Assert.DoesNotThrow(() => HitMath.InPunchCone(r, p, dir, q, true));
        }
      for (int i = 0; i < 20000; i++)
      {
        V3 o = Cb.V(rng.Next01() * 200 - 100, rng.Next01() * 10, rng.Next01() * 200 - 100);
        V3 d = Cb.V(rng.Next01() * 2 - 1, rng.Next01() * 2 - 1, rng.Next01() * 2 - 1);
        V3 c = Cb.V(rng.Next01() * 200 - 100, rng.Next01() * 3, rng.Next01() * 200 - 100);
        double s = HitMath.RaySphere(o, d, c, 0.25), x = HitMath.RayBox(o, d, c, Cb.V(0.9f, 2.3f, 0.9f));
        Assert.That(double.IsNaN(s) || s < 0 || double.IsNaN(x) || x < 0, Is.False, "random " + i);
        if (!double.IsInfinity(s)) Assert.That(HitMath.PistolDamage(r, s, true), Is.InRange(41, 68));
      }
    }

    [Test]
    public void RaySphereAndBoxGeometry()
    {
      V3 o = V3.Zero, fwd = Cb.V(0, 0, 2); // not normalised on purpose
      Assert.That(HitMath.RaySphere(o, fwd, Cb.V(0, 0, 10), 1), Is.EqualTo(9).Within(1e-5));
      Assert.That(HitMath.RaySphere(o, fwd, Cb.V(0, 0, -10), 1), Is.EqualTo(HitMath.Miss));
      Assert.That(HitMath.RaySphere(o, fwd, Cb.V(0, 0, 0.5f), 1), Is.EqualTo(0), "inside");
      Assert.That(HitMath.RaySphere(o, fwd, Cb.V(3, 0, 10), 1), Is.EqualTo(HitMath.Miss));
      Assert.That(HitMath.RayBox(o, fwd, Cb.V(0, 0, 10), Cb.V(1, 1, 2)), Is.EqualTo(9).Within(1e-5));
      Assert.That(HitMath.RayBox(o, fwd, Cb.V(0, 0, -10), Cb.V(1, 1, 2)), Is.EqualTo(HitMath.Miss));
      Assert.That(HitMath.RayBox(o, Cb.V(0, 0, 1), Cb.V(0.2f, 0, 5), Cb.V(1, 1, 1)), Is.EqualTo(4.5).Within(1e-5), "axis-parallel ray, zero x/y direction");
      Assert.That(HitMath.RayBox(o, Cb.V(0, 0, 1), Cb.V(2, 0, 5), Cb.V(1, 1, 1)), Is.EqualTo(HitMath.Miss));
      Assert.That(HitMath.RayBox(o, V3.Zero, Cb.V(0, 0, 5), Cb.V(1, 1, 1)), Is.EqualTo(HitMath.Miss), "zero direction");
    }

    [Test]
    public void PipAnglePositiveToTheRight()
    {
      V3 me = V3.Zero, fwd = Cb.V(0, 0, 1);
      Assert.That(HitMath.PipAngleDeg(me, fwd, Cb.V(0, 0, 5)), Is.EqualTo(0).Within(1e-6));
      Assert.That(HitMath.PipAngleDeg(me, fwd, Cb.V(5, 0, 0)), Is.EqualTo(90).Within(1e-6));
      Assert.That(HitMath.PipAngleDeg(me, fwd, Cb.V(-5, 0, 0)), Is.EqualTo(-90).Within(1e-6));
      Assert.That(Math.Abs(HitMath.PipAngleDeg(me, fwd, Cb.V(0, 0, -5))), Is.EqualTo(180).Within(1e-6));
    }
  }

  public class PlayerCombatTests
  {
    static PlayerCombat Make(bool owned = false, int mag = 0, int reserve = 0) =>
      new PlayerCombat(Cb.R(), new PistolState { Owned = owned, Mag = mag, Reserve = reserve });

    [Test]
    public void FistComboEveryThirdLandedHitWithStaggerAndWindowReset()
    {
      var p = Make();
      var dmg = new List<int>();
      for (int i = 0; i < 6; i++)
      {
        Assert.That(p.TrySwing(), Is.GreaterThan(0));
        Assert.That(p.TrySwing(), Is.EqualTo(0), "0.45 s cooldown");
        dmg.Add(p.FistLanded(out double stagger));
        Assert.That(stagger, Is.EqualTo(i % 3 == 2 ? 0.4 : 0));
        p.Tick(0.45);
      }
      Assert.That(dmg, Is.EqualTo(new[] { 18, 18, 29, 18, 18, 29 }));
      p.FistLanded(out _);
      p.Tick(1.01);
      Assert.That(p.ComboCount, Is.EqualTo(0), "1 s window");
    }

    [Test]
    public void PistolFireReloadGrantAt70PercentFromReserve()
    {
      var p = Make(true, 12, 5);
      for (int i = 0; i < 12; i++) { Assert.That(p.TryFire(), Is.EqualTo(FireResult.Fired)); Assert.That(p.TryFire(), Is.EqualTo(FireResult.Cooldown)); p.Tick(0.15); }
      Assert.That(p.TryFire(), Is.EqualTo(FireResult.Empty));
      Assert.That(p.StartReload(), Is.True);
      p.Tick(1.4 * 0.69);
      Assert.That((p.Pistol.Mag, p.ReloadGranted), Is.EqualTo((0, false)));
      Assert.That(p.CancelReload(), Is.True);
      Assert.That(p.StartReload(), Is.True);
      p.Tick(1.4 * 0.71);
      Assert.That((p.Pistol.Mag, p.Pistol.Reserve, p.ReloadGranted), Is.EqualTo((5, 0, true)));
      Assert.That(p.CancelReload(), Is.False, "no cancel after the mag drops");
      Assert.That(p.TryFire(), Is.EqualTo(FireResult.Reloading));
      p.Tick(1);
      Assert.That(p.TryFire(), Is.EqualTo(FireResult.Fired));
      Assert.That(p.StartReload(), Is.False, "no reserve");
    }

    [Test]
    public void FiringWithRoundsLeftAbandonsAnUngrantedReload()
    {
      var p = Make(true, 6, 12);
      p.StartReload();
      p.Tick(0.5);
      Assert.That(p.TryFire(), Is.EqualTo(FireResult.Fired));
      Assert.That((p.Reloading, p.Pistol.Mag, p.Pistol.Reserve), Is.EqualTo((false, 5, 12)));
    }

    [Test]
    public void BuyPistolAndAmmoDirtyOnly()
    {
      var p = Make();
      var w = Cb.Wallet(399, 1000);
      Assert.That(p.TryFire(), Is.EqualTo(FireResult.NotOwned));
      Assert.That(p.BuyPistol(w, unlocked: false), Is.EqualTo(CombatBuy.Locked));
      Assert.That(p.BuyPistol(w, true), Is.EqualTo(CombatBuy.NoCash));
      w.State.Dirty = 500;
      Assert.That(p.BuyPistol(w, true), Is.EqualTo(CombatBuy.Ok));
      Assert.That((w.Dirty, w.Clean, p.Pistol.Mag, p.Pistol.Reserve), Is.EqualTo((100L, 1000L, 12, 0)));
      for (int i = 0; i < 4; i++) Assert.That(p.BuyAmmo(w), Is.EqualTo(CombatBuy.Ok));
      Assert.That(p.BuyAmmo(w), Is.EqualTo(CombatBuy.Full), "reserve max 48");
      Assert.That((w.Dirty, p.Pistol.Reserve), Is.EqualTo((40L, 48)));
      Assert.That(PlayerCombat.IsValid(p.Pistol, p.Rules), Is.True);
      Assert.That(p.BuyPistol(w, true), Is.EqualTo(CombatBuy.AlreadyOwned));
    }

    [Test]
    public void HealthRegenAfterFiveSecondsAndNaNSafe()
    {
      var p = Make();
      p.TakeHit(40, double.NaN);
      Assert.That((p.HealthInt, p.LastPipDeg), Is.EqualTo((60, 0.0)));
      p.Tick(5);
      Assert.That(p.HealthInt, Is.EqualTo(60));
      p.Tick(1);
      Assert.That(p.Health, Is.EqualTo(72).Within(1e-9));
      p.Tick(double.NaN); p.Tick(double.PositiveInfinity); p.Tick(-3);
      Assert.That(p.Health, Is.EqualTo(72).Within(1e-9));
      p.Tick(100);
      Assert.That(p.HealthInt, Is.EqualTo(100));
      p.TakeHit(250);
      Assert.That((p.IsDown, p.HealthInt), Is.EqualTo((true, 0)));
      p.Tick(60);
      Assert.That(p.IsDown, Is.True, "no regen while down");
      p.HealFull();
      Assert.That(p.HealthInt, Is.EqualTo(100));
    }

    [Test]
    public void HotbarLocksEmptyAndUnboughtSlots()
    {
      var p = Make();
      Assert.That(p.CanSelect(HotbarSlot.Fists, false, false), Is.True);
      Assert.That(p.CanSelect(HotbarSlot.Pistol, true, true), Is.False);
      Assert.That(p.CanSelect(HotbarSlot.Bag, false, true), Is.False);
      Assert.That(p.CanSelect(HotbarSlot.Cash, true, false), Is.False);
      p.Pistol.Owned = true;
      Assert.That(p.CanSelect(HotbarSlot.Pistol, false, false), Is.True);
      Assert.That(p.CanSelect((HotbarSlot)7, true, true), Is.False);
    }

    [Test]
    public void CopTimingAndDamage()
    {
      var r = Cb.R();
      var rng = new SimRandom(3).Combat;
      for (int i = 0; i < 1000; i++) Assert.That(CopAttack.PistolInterval(r, rng), Is.InRange(1.32 * 0.7, 1.32 * 1.3));
      Assert.That(CopAttack.PistolInterval(r, null), Is.EqualTo(1.32).Within(1e-9));
      Assert.That((CopAttack.Damage(r, HitSource.Baton), CopAttack.Damage(r, HitSource.CopPistol), CopAttack.Damage(r, HitSource.Fist)), Is.EqualTo((8, 11, 0)));
    }
  }

  public class HitRegistryTests
  {
    [Test]
    public void EveryoneIsHittableKoNotKillAndCopsCartedOffAfter10s()
    {
      var reg = new HitRegistry(Cb.R());
      Assert.That(reg.Add(1, TargetKind.Cop), Is.True);
      Assert.That(reg.Add(1, TargetKind.Dex), Is.False);
      foreach (var k in new[] { TargetKind.Pedestrian, TargetKind.Robber, TargetKind.Regular, TargetKind.Dex, TargetKind.Pike }) reg.Add(10 + (int)k, k);
      Assert.That(reg.Find(1).MaxHp, Is.EqualTo(100));
      Assert.That(reg.Find(10 + (int)TargetKind.Dex).MaxHp, Is.EqualTo(60));

      var h = reg.Hit(1, 68);
      Assert.That((h.Hit, h.Damage, h.HpAfter, h.KnockedOut, h.StarTwoCrime), Is.EqualTo((true, 68, 32, false, false)));
      h = reg.Hit(1, 68, copSaw: true);
      Assert.That((h.Damage, h.HpAfter, h.KnockedOut, h.StarTwoCrime), Is.EqualTo((32, 0, true, false)));
      Assert.That(reg.Hit(1, 10).Hit, Is.False, "KO'd take no more hits");

      var removed = new List<int>();
      reg.Tick(9.9, removed);
      Assert.That(removed, Is.Empty);
      reg.Tick(0.2, removed);
      Assert.That(removed, Is.EqualTo(new[] { 1 }));
      Assert.That(reg.Find(1), Is.Null);

      int ped = 10 + (int)TargetKind.Pedestrian;
      var p = reg.Hit(ped, 29, copSaw: true, staggerSec: 0.4);
      Assert.That((p.StarTwoCrime, reg.Find(ped).StaggerSec), Is.EqualTo((true, 0.4)));
      reg.Hit(ped, 100);
      reg.Tick(60, removed);
      Assert.That(reg.Find(ped).KnockedOut, Is.True, "non-cop KOs stay");
      Assert.That(reg.Hit(99, 10).Hit, Is.False);
      Assert.That(reg.Hit(10 + (int)TargetKind.Pike, 0).Hit, Is.False);
      reg.Tick(double.NaN, removed);
    }
  }
}
