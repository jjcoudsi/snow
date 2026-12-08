// M1-12 review (qa-tester, not the author): adversarial tests for Sim/Combat against GAME_PLAN 10.1/10.2 and
// weapons.json. NaN/inf/zero-length rays, exact range edges, reload cancel, ammo bounds under fuzz, dirty-only
// buying (clean never spent, legacy wallet too), KO and cart-off timing, hotbar locks, the ★2 crime flag.
// Tests marked [Ignore("M1-12 An ...")] describe advisories in docs/studio/wave3/M1-12.md; remove the
// Ignore once fixed.
using System;
using System.Collections.Generic;
using NUnit.Framework;
using Snow.Sim.Combat;

namespace Snow.Sim.Tests.Combat
{
  static class Cr
  {
    public static CombatRules R() => Cb.R();
    public static V3 V(float x, float y, float z) => new V3(x, y, z);
    public static PlayerCombat Armed(int mag = 12, int reserve = 48) =>
      new PlayerCombat(R(), new PistolState { Owned = true, Mag = mag, Reserve = reserve });
    public static readonly float[] Bad = { float.NaN, float.PositiveInfinity, float.NegativeInfinity };
    public static readonly float[] Edge = { float.NaN, float.PositiveInfinity, float.NegativeInfinity, float.MaxValue, -float.MaxValue, 0f, -0f, 1e-30f, -1e-30f, 1e30f };
    public static bool Sane(double t) => !double.IsNaN(t) && !double.IsNegativeInfinity(t) && t >= 0;
  }

  public class CombatRayReviewTests
  {
    [Test]
    public void ZeroLengthAndBadDirectionsAlwaysMiss()
    {
      V3 o = Cr.V(0, 0, 0), c = Cr.V(0, 0, 5), size = Cr.V(1, 1, 1);
      foreach (var d in new[] { Cr.V(0, 0, 0), Cr.V(-0f, 0, -0f), Cr.V(1e-30f, 0, 0), Cr.V(float.NaN, 0, 1), Cr.V(0, float.PositiveInfinity, 1), Cr.V(0, 0, float.NegativeInfinity) })
      {
        Assert.That(HitMath.RaySphere(o, d, c, 1), Is.EqualTo(HitMath.Miss), d.ToString());
        Assert.That(HitMath.RayBox(o, d, c, size), Is.EqualTo(HitMath.Miss), d.ToString());
      }
    }

    [Test]
    public void EveryEdgeComboGivesFiniteNonNegativeOrMiss()
    {
      // 10^4 combinations per function over origin/dir/centre components: never NaN, never negative.
      int n = 0;
      foreach (var a in Cr.Edge)
      foreach (var b in Cr.Edge)
      foreach (var r in new double[] { double.NaN, double.PositiveInfinity, -1, 0, 1e-300, 1, 1e300 })
      {
        V3 o = Cr.V(a, 0, b), d = Cr.V(b, a, 1), c = Cr.V(0, b, a);
        double s = HitMath.RaySphere(o, d, c, r), x = HitMath.RayBox(o, d, c, Cr.V(a, b, (float)Math.Min(r, 1e30)));
        Assert.That(Cr.Sane(s), Is.True, "sphere " + o + " " + d + " " + c + " r=" + r + " -> " + s);
        Assert.That(Cr.Sane(x), Is.True, "box " + o + " " + d + " " + c + " -> " + x);
        double pip = HitMath.PipAngleDeg(o, d, c);
        Assert.That(!double.IsNaN(pip) && pip >= -180 && pip <= 180, Is.True, "pip " + pip);
        Assert.DoesNotThrow(() => HitMath.InPunchCone(Cr.R(), o, d, c, true));
        n++;
      }
      Assert.That(n, Is.GreaterThan(500));
    }

    [Test]
    public void RayExactDistancesAndInsideStarts()
    {
      V3 o = Cr.V(0, 0, 0), fwd = Cr.V(0, 0, 1);
      Assert.That(HitMath.RaySphere(o, fwd, Cr.V(0, 0, 10), 1), Is.EqualTo(9).Within(1e-9));
      Assert.That(HitMath.RaySphere(o, Cr.V(0, 0, 7), Cr.V(0, 0, 10), 1), Is.EqualTo(9).Within(1e-9), "direction length does not scale t");
      Assert.That(HitMath.RaySphere(o, fwd, Cr.V(0, 0, 0.5f), 1), Is.EqualTo(0), "inside the sphere = 0");
      Assert.That(HitMath.RaySphere(o, fwd, Cr.V(0, 0, -10), 1), Is.EqualTo(HitMath.Miss), "behind = miss");
      Assert.That(HitMath.RaySphere(o, fwd, Cr.V(1, 0, 10), 1), Is.EqualTo(10).Within(1e-6), "tangent graze hits at the touch point");
      Assert.That(HitMath.RaySphere(o, fwd, Cr.V(1.0001f, 0, 10), 1), Is.EqualTo(HitMath.Miss));
      Assert.That(HitMath.RaySphere(o, fwd, Cr.V(0, 0, 10), 0), Is.EqualTo(10).Within(1e-9), "zero radius is a point");
      Assert.That(HitMath.RaySphere(o, fwd, Cr.V(0, 0, 10), -1), Is.EqualTo(HitMath.Miss));

      V3 box = Cr.V(2, 2, 2);
      Assert.That(HitMath.RayBox(o, fwd, Cr.V(0, 0, 10), box), Is.EqualTo(9).Within(1e-9));
      Assert.That(HitMath.RayBox(o, fwd, Cr.V(0, 0, 0), box), Is.EqualTo(0), "inside = 0");
      Assert.That(HitMath.RayBox(o, fwd, Cr.V(1, 0, 10), box), Is.EqualTo(9).Within(1e-9), "ray along a face counts");
      Assert.That(HitMath.RayBox(o, fwd, Cr.V(1.001f, 0, 10), box), Is.EqualTo(HitMath.Miss));
      Assert.That(HitMath.RayBox(o, fwd, Cr.V(0, 0, 10), Cr.V(-2, -2, -2)), Is.EqualTo(9).Within(1e-9), "negative size = abs");
      Assert.That(HitMath.RayBox(o, fwd, Cr.V(0, 0, -10), box), Is.EqualTo(HitMath.Miss), "behind = miss");
    }

    [Test]
    public void PistolDamageAtExactRangeEdges()
    {
      var r = Cr.R();
      // ×clamp(1 − (d−20)/40, 0.6, 1): full to 20 m, reaches the 0.6 floor at 36 m, then flat.
      Assert.That(HitMath.Falloff(r, 20), Is.EqualTo(1));
      Assert.That(HitMath.Falloff(r, 20.000001), Is.LessThan(1));
      Assert.That(HitMath.Falloff(r, 36), Is.EqualTo(0.6).Within(1e-12));
      Assert.That(HitMath.Falloff(r, 60), Is.EqualTo(0.6));
      Assert.That(HitMath.Falloff(r, double.NegativeInfinity), Is.EqualTo(1));
      Assert.That(HitMath.Falloff(r, -5), Is.EqualTo(1));
      Assert.That(HitMath.PistolDamage(r, 20, false), Is.EqualTo(34));
      Assert.That(HitMath.PistolDamage(r, 20, true), Is.EqualTo(68));
      Assert.That(HitMath.PistolDamage(r, 36, false), Is.EqualTo(20), "34 × 0.6 = 20.4");
      Assert.That(HitMath.PistolDamage(r, 60, true), Is.EqualTo(41), "68 × 0.6 = 40.8");
      Assert.That(HitMath.PistolDamage(r, double.NaN, true), Is.EqualTo(41), "NaN distance = far");
      // one point-blank headshot KOs a 60 HP civilian; a cop takes two
      Assert.That(HitMath.PistolDamage(r, 0, true), Is.GreaterThanOrEqualTo(r.CivilianHp));
      Assert.That(HitMath.PistolDamage(r, 0, true), Is.LessThan(r.CopHp));
    }

    [Test]
    public void PunchExactReachAndConeEdge()
    {
      var r = Cr.R();
      V3 me = Cr.V(0, 0, 0), fwd = Cr.V(0, 0, 1);
      Assert.That(HitMath.InPunchCone(r, me, fwd, Cr.V(0, 0, 2f), true), Is.True, "exactly 2 m reaches");
      Assert.That(HitMath.InPunchCone(r, me, fwd, Cr.V(0, 0, 2.001f), true), Is.False);
      double a = 52.9 * Math.PI / 180, b = 53.2 * Math.PI / 180;
      Assert.That(HitMath.InPunchCone(r, me, fwd, Cr.V((float)Math.Sin(a), 0, (float)Math.Cos(a)), true), Is.True, "52.9° inside");
      Assert.That(HitMath.InPunchCone(r, me, fwd, Cr.V((float)Math.Sin(b), 0, (float)Math.Cos(b)), true), Is.False, "53.2° outside");
      Assert.That(HitMath.InPunchCone(r, me, fwd, Cr.V(0, 0, -1), true), Is.False, "behind");
      Assert.That(HitMath.InPunchCone(r, me, fwd, Cr.V(0, 0, 1), false), Is.False, "needs line of sight");
      Assert.That(HitMath.InPunchCone(r, me, Cr.V(0, 1, 0), Cr.V(0, 0, 1), true), Is.False, "straight-up forward has no ground direction");
      Assert.That(HitMath.InPunchCone(r, me, Cr.V(0, 0, 5), Cr.V(0, 0, 1), true), Is.True, "forward length does not matter");
    }

    [Test, Ignore("M1-12 A2 (advisory): punch reach ignores height; a target 10 m straight above-ahead is 'in reach'")]
    public void PunchReachIsThreeDimensional()
    {
      // GAME_PLAN 10.2: reach 2 m. Ground-plane distance only lets a punch land on someone on a roof or a
      // balcony if the Runtime's line-of-sight ray happens to clear.
      Assert.That(HitMath.InPunchCone(Cr.R(), Cr.V(0, 0, 0), Cr.V(0, 0, 1), Cr.V(0, 10, 1), true), Is.False);
    }
  }

  public class CombatPistolReviewTests
  {
    [Test]
    public void CancelBeforeGrantKeepsAmmoAndAfterGrantIsRefused()
    {
      var pc = Cr.Armed(mag: 2, reserve: 20);
      Assert.That(pc.StartReload(), Is.True);
      pc.Tick(0.97); // 69%
      Assert.That((pc.ReloadGranted, pc.Pistol.Mag, pc.Pistol.Reserve), Is.EqualTo((false, 2, 20)));
      Assert.That(pc.CancelReload(), Is.True);
      Assert.That((pc.Reloading, pc.Pistol.Mag, pc.Pistol.Reserve), Is.EqualTo((false, 2, 20)), "cancel before the mag seats costs nothing");
      pc.Tick(5);
      Assert.That((pc.Pistol.Mag, pc.Pistol.Reserve), Is.EqualTo((2, 20)), "a cancelled reload never grants later");

      Assert.That(pc.StartReload(), Is.True);
      pc.Tick(0.97);
      Assert.That(pc.ReloadGranted, Is.False, "a restarted reload starts from zero");
      pc.Tick(0.02); // 70.7%
      Assert.That((pc.ReloadGranted, pc.Pistol.Mag, pc.Pistol.Reserve), Is.EqualTo((true, 12, 10)));
      Assert.That(pc.CancelReload(), Is.False, "no cancel after the mag drops");
      Assert.That(pc.TryFire(), Is.EqualTo(FireResult.Reloading));
      Assert.That(pc.StartReload(), Is.False, "no second reload on top");
      pc.Tick(0.41);
      Assert.That(pc.Reloading, Is.False);
      Assert.That(pc.TryFire(), Is.EqualTo(FireResult.Fired));
      Assert.That((pc.Pistol.Mag, pc.Pistol.Reserve), Is.EqualTo((11, 10)));
    }

    [Test]
    public void ReloadWithPartialReserveAndRefusals()
    {
      var pc = Cr.Armed(mag: 0, reserve: 5);
      Assert.That(pc.TryFire(), Is.EqualTo(FireResult.Empty));
      Assert.That(pc.StartReload(), Is.True);
      Assert.That(pc.TryFire(), Is.EqualTo(FireResult.Reloading), "empty mag can't abandon a reload");
      pc.Tick(1.4);
      Assert.That((pc.Pistol.Mag, pc.Pistol.Reserve), Is.EqualTo((5, 0)));
      Assert.That(pc.StartReload(), Is.False, "no reserve");
      Assert.That(Cr.Armed(12, 48).StartReload(), Is.False, "full mag");
      var unowned = new PlayerCombat(Cr.R(), new PistolState { Owned = false, Mag = 0, Reserve = 48 });
      Assert.That(unowned.StartReload(), Is.False);
      Assert.That(unowned.TryFire(), Is.EqualTo(FireResult.NotOwned));
    }

    [Test]
    public void OneHugeTickGrantsOnceAndNaNTicksDoNothing()
    {
      var pc = Cr.Armed(mag: 0, reserve: 48);
      pc.StartReload();
      pc.Tick(double.NaN); pc.Tick(double.PositiveInfinity); pc.Tick(-3);
      Assert.That((pc.Reloading, pc.Pistol.Mag), Is.EqualTo((true, 0)));
      pc.Tick(1e9);
      Assert.That((pc.Reloading, pc.Pistol.Mag, pc.Pistol.Reserve), Is.EqualTo((false, 12, 36)));
    }

    [Test]
    public void SemiAutoCooldownIsExactlyPointFifteen()
    {
      var pc = Cr.Armed();
      Assert.That(pc.TryFire(), Is.EqualTo(FireResult.Fired));
      pc.Tick(0.149);
      Assert.That(pc.TryFire(), Is.EqualTo(FireResult.Cooldown));
      pc.Tick(0.001 + 1e-9);
      Assert.That(pc.TryFire(), Is.EqualTo(FireResult.Fired));
    }

    [Test]
    public void AmmoNeverNegativeOrOverCapUnderFuzz()
    {
      var rng = new Pcg32(12345, 7);
      var r = Cr.R();
      var w = Cb.Wallet(1_000_000);
      var pc = new PlayerCombat(r, new PistolState());
      Assert.That(pc.BuyPistol(w, unlocked: true), Is.EqualTo(CombatBuy.Ok));
      int fired = 0;
      for (int i = 0; i < 20000; i++)
      {
        switch (rng.Range(0, 7))
        {
          case 0: case 1: if (pc.TryFire() == FireResult.Fired) fired++; break;
          case 2: pc.StartReload(); break;
          case 3: pc.CancelReload(); break;
          case 4: pc.BuyAmmo(w); break;
          default: pc.Tick(rng.Next01() * 0.5); break;
        }
        var s = pc.Pistol;
        Assert.That(s.Mag >= 0 && s.Mag <= r.MagSize && s.Reserve >= 0 && s.Reserve <= r.ReserveMax, Is.True, "step " + i + " " + s);
        Assert.That(PlayerCombat.IsValid(s, r), Is.True);
      }
      Assert.That(fired, Is.GreaterThan(100), "the fuzz actually fired");
      Assert.That(w.Clean, Is.EqualTo(0));
    }

    [Test]
    public void ConservationRoundsBoughtEqualFiredPlusHeld()
    {
      var r = Cr.R();
      var w = Cb.Wallet(10_000);
      var pc = new PlayerCombat(r, new PistolState());
      pc.BuyPistol(w, true);
      long bought = r.StartLoaded + r.StartReserve, fired = 0;
      var rng = new Pcg32(99, 1);
      for (int i = 0; i < 5000; i++)
      {
        int k = rng.Range(0, 5);
        if (k == 0 && pc.BuyAmmo(w) == CombatBuy.Ok) bought += r.AmmoRounds;
        else if (k == 1 && pc.TryFire() == FireResult.Fired) fired++;
        else if (k == 2) pc.StartReload();
        else if (k == 3) pc.CancelReload();
        else pc.Tick(0.2);
      }
      Assert.That(pc.Pistol.Mag + pc.Pistol.Reserve + fired, Is.EqualTo(bought), "rounds are never created or lost");
    }

    [Test]
    public void CorruptNegativeStateNeverGoesMoreNegative()
    {
      // A save that slipped past the validator: firing and reloading must not dig the hole deeper.
      var pc = new PlayerCombat(Cr.R(), new PistolState { Owned = true, Mag = -5, Reserve = -3 });
      Assert.That(pc.TryFire(), Is.EqualTo(FireResult.Empty));
      Assert.That(pc.StartReload(), Is.False);
      pc.Tick(2);
      Assert.That((pc.Pistol.Mag, pc.Pistol.Reserve), Is.EqualTo((-5, -3)));
      Assert.That(PlayerCombat.IsValid(pc.Pistol, Cr.R()), Is.False);
      Assert.That(PlayerCombat.IsValid(new PistolState { Owned = false, Mag = 3 }, Cr.R()), Is.False, "unowned with rounds");
      Assert.That(PlayerCombat.IsValid(new PistolState { Owned = true, Mag = 13 }, Cr.R()), Is.False, "over the mag");
      Assert.That(PlayerCombat.IsValid(new PistolState { Owned = true, Reserve = 49 }, Cr.R()), Is.False, "over the reserve cap");
      Assert.That(PlayerCombat.IsValid(null, Cr.R()), Is.False);
    }
  }

  public class CombatBuyReviewTests
  {
    [TestCase(399, 100000)] [TestCase(0, 400)] [TestCase(1, 1000000)]
    public void PistolWithInsufficientDirtyNeverTouchesClean(long dirty, long clean)
    {
      foreach (var econ in new[] { EconomyRules.FromDefs(Cb.Defs()), EconomyRules.Legacy() })
      {
        var w = new Wallet(new WalletState { Dirty = dirty, Clean = clean, LimitsDay = 1 }, econ);
        var pc = new PlayerCombat(Cr.R(), new PistolState());
        Assert.That(pc.BuyPistol(w, unlocked: true), Is.EqualTo(CombatBuy.NoCash), "legacy=" + econ.LegacyRules);
        Assert.That((w.Dirty, w.Clean, pc.Pistol.Owned, pc.Pistol.Mag), Is.EqualTo((dirty, clean, false, 0)));
      }
    }

    [Test]
    public void PistolAtExactlyFourHundredDirty()
    {
      var w = Cb.Wallet(400, 999);
      var pc = new PlayerCombat(Cr.R(), new PistolState());
      Assert.That(pc.BuyPistol(w, true), Is.EqualTo(CombatBuy.Ok));
      Assert.That((w.Dirty, w.Clean, pc.Pistol.Owned, pc.Pistol.Mag, pc.Pistol.Reserve), Is.EqualTo((0L, 999L, true, 12, 0)));
      Assert.That(pc.BuyPistol(Cb.Wallet(5000), true), Is.EqualTo(CombatBuy.AlreadyOwned));
    }

    [Test]
    public void LockedOrOwnedOrNullWalletMovesNoMoney()
    {
      var w = Cb.Wallet(5000, 5000);
      var pc = new PlayerCombat(Cr.R(), new PistolState());
      Assert.That(pc.BuyPistol(w, unlocked: false), Is.EqualTo(CombatBuy.Locked));
      Assert.That(pc.BuyAmmo(w), Is.EqualTo(CombatBuy.NotOwned));
      Assert.That(pc.BuyPistol(null, true), Is.EqualTo(CombatBuy.NoCash));
      Assert.That((w.Dirty, w.Clean, pc.Pistol.Owned), Is.EqualTo((5000L, 5000L, false)));
    }

    [Test]
    public void AmmoDirtyOnlyAndCapExact()
    {
      foreach (var econ in new[] { EconomyRules.FromDefs(Cb.Defs()), EconomyRules.Legacy() })
      {
        var pc = Cr.Armed(12, 0);
        var poor = new Wallet(new WalletState { Dirty = 14, Clean = 1000, LimitsDay = 1 }, econ);
        Assert.That(pc.BuyAmmo(poor), Is.EqualTo(CombatBuy.NoCash));
        Assert.That((poor.Dirty, poor.Clean, pc.Pistol.Reserve), Is.EqualTo((14L, 1000L, 0)));

        var w = new Wallet(new WalletState { Dirty = 60, Clean = 1000, LimitsDay = 1 }, econ);
        for (int i = 0; i < 4; i++) Assert.That(pc.BuyAmmo(w), Is.EqualTo(CombatBuy.Ok), "box " + (i + 1));
        Assert.That((pc.Pistol.Reserve, w.Dirty, w.Clean), Is.EqualTo((48, 0L, 1000L)));
        Assert.That(pc.BuyAmmo(Cb.Wallet(1000)), Is.EqualTo(CombatBuy.Full));
      }
      var part = Cr.Armed(12, 37);
      var w2 = Cb.Wallet(100);
      Assert.That(part.BuyAmmo(w2), Is.EqualTo(CombatBuy.Full), "37 + 12 > 48: no partial box");
      Assert.That(w2.Dirty, Is.EqualTo(100));
    }
  }

  public class CombatRegistryReviewTests
  {
    [Test]
    public void CopCartOffAtExactlyTenSecondsAcrossManyTicks()
    {
      var reg = new HitRegistry(Cr.R());
      reg.Add(1, TargetKind.Cop);
      Assert.That(reg.Hit(1, 1000).KnockedOut, Is.True);
      var removed = new List<int>();
      for (int i = 0; i < 99; i++) reg.Tick(0.1, removed);
      Assert.That(removed, Is.Empty, "9.9 s");
      reg.Hit(1, 50, copSaw: true);
      Assert.That(reg.Find(1).CartOffSec, Is.LessThan(0.2), "hitting a KO'd cop doesn't restart the timer");
      reg.Tick(0.1 + 1e-9, removed);
      Assert.That(removed, Is.EqualTo(new[] { 1 }));
      Assert.That(reg.Targets, Is.Empty);
      reg.Tick(100, removed);
      Assert.That(removed, Is.EqualTo(new[] { 1 }), "removed once only");
      Assert.That(reg.Add(1, TargetKind.Cop), Is.True, "id reusable after removal");
      Assert.That(reg.Find(1).Hp, Is.EqualTo(100));
    }

    [Test]
    public void SingleTenSecondTickRemovesAndBadTicksDoNot()
    {
      var reg = new HitRegistry(Cr.R());
      reg.Add(1, TargetKind.Cop); reg.Add(2, TargetKind.Cop);
      reg.Hit(1, 100); reg.Hit(2, 99);
      var removed = new List<int>();
      reg.Tick(double.NaN, removed); reg.Tick(double.PositiveInfinity, removed); reg.Tick(-10, removed); reg.Tick(0, removed);
      Assert.That(removed, Is.Empty);
      reg.Tick(10, removed);
      Assert.That(removed, Is.EqualTo(new[] { 1 }));
      Assert.That((reg.Find(2).Hp, reg.Find(2).KnockedOut), Is.EqualTo((1, false)), "1 HP cop stays up");
      reg.Tick(10); // null list is fine
    }

    [Test]
    public void KoIsExactAtZeroAndDamageNeverOverflows()
    {
      var reg = new HitRegistry(Cr.R());
      reg.Add(5, TargetKind.Regular);
      var h = reg.Hit(5, 59);
      Assert.That((h.HpAfter, h.KnockedOut), Is.EqualTo((1, false)));
      h = reg.Hit(5, int.MaxValue);
      Assert.That((h.Damage, h.HpAfter, h.KnockedOut), Is.EqualTo((1, 0, true)), "damage dealt is capped at HP left");
      Assert.That(reg.Hit(5, int.MinValue).Hit, Is.False);
      Assert.That(reg.Find(5).CartOffSec, Is.EqualTo(0));
      reg.Tick(1e6);
      Assert.That(reg.Find(5), Is.Not.Null, "non-cops are never removed by the registry");
    }

    [Test]
    public void StaggerIgnoresBadValuesAndCountsDown()
    {
      var reg = new HitRegistry(Cr.R());
      reg.Add(1, TargetKind.Pedestrian);
      reg.Hit(1, 1, staggerSec: double.NaN);
      reg.Hit(1, 1, staggerSec: double.PositiveInfinity);
      reg.Hit(1, 1, staggerSec: -1);
      Assert.That(reg.Find(1).StaggerSec, Is.EqualTo(0));
      reg.Hit(1, 1, staggerSec: 0.4);
      reg.Hit(1, 1, staggerSec: 0.1);
      Assert.That(reg.Find(1).StaggerSec, Is.EqualTo(0.4), "keeps the longer stagger");
      reg.Tick(0.3);
      Assert.That(reg.Find(1).StaggerSec, Is.EqualTo(0.1).Within(1e-12));
      reg.Tick(1);
      Assert.That(reg.Find(1).StaggerSec, Is.EqualTo(0));
    }

    [Test]
    public void StarTwoOnlyForALandedHitOnAnUpNonCopThatACopSaw()
    {
      var reg = new HitRegistry(Cr.R());
      var nonCops = new[] { TargetKind.Pedestrian, TargetKind.Robber, TargetKind.Regular, TargetKind.Dex, TargetKind.Pike };
      foreach (var k in nonCops) reg.Add((int)k + 10, k);
      reg.Add(1, TargetKind.Cop);
      foreach (var k in nonCops)
      {
        int id = (int)k + 10;
        Assert.That(reg.Hit(id, 5).StarTwoCrime, Is.False, k + " unseen");
        Assert.That(reg.Hit(id, 5, copSaw: true).StarTwoCrime, Is.True, k + " seen");
        Assert.That(reg.Hit(id, 0, copSaw: true).StarTwoCrime, Is.False, k + " zero damage is no hit");
        Assert.That(reg.Hit(id, -4, copSaw: true).StarTwoCrime, Is.False, k + " negative damage is no hit");
        reg.Hit(id, 1000);
        Assert.That(reg.Hit(id, 5, copSaw: true).StarTwoCrime, Is.False, k + " already KO'd");
      }
      Assert.That(reg.Hit(1, 5, copSaw: true).StarTwoCrime, Is.False, "hitting a cop is not the ★2 non-cop crime (M2: officer down)");
      Assert.That(reg.Hit(999, 5, copSaw: true).StarTwoCrime, Is.False, "unknown id");
    }
  }

  public class CombatHotbarReviewTests
  {
    [Test]
    public void LockRulesForEverySlotAndState()
    {
      var unowned = new PlayerCombat(Cr.R(), new PistolState());
      var owned = Cr.Armed(0, 0);
      foreach (bool bag in new[] { false, true })
      foreach (bool cash in new[] { false, true })
      {
        Assert.That(unowned.CanSelect(HotbarSlot.Fists, bag, cash), Is.True, "fists always");
        Assert.That(unowned.CanSelect(HotbarSlot.Pistol, bag, cash), Is.False, "pistol locked until bought");
        Assert.That(owned.CanSelect(HotbarSlot.Pistol, bag, cash), Is.True, "owned pistol selectable even when empty (reload)");
        Assert.That(unowned.CanSelect(HotbarSlot.Bag, bag, cash), Is.EqualTo(bag));
        Assert.That(unowned.CanSelect(HotbarSlot.Cash, bag, cash), Is.EqualTo(cash));
        Assert.That(unowned.CanSelect((HotbarSlot)0, bag, cash), Is.False);
        Assert.That(unowned.CanSelect((HotbarSlot)5, bag, cash), Is.False);
        Assert.That(unowned.CanSelect((HotbarSlot)(-1), bag, cash), Is.False);
      }
    }

    [Test]
    public void BuyingUnlocksTheSlot()
    {
      var pc = new PlayerCombat(Cr.R(), new PistolState());
      Assert.That(pc.CanSelect(HotbarSlot.Pistol, false, false), Is.False);
      pc.BuyPistol(Cb.Wallet(400), true);
      Assert.That(pc.CanSelect(HotbarSlot.Pistol, false, false), Is.True);
    }

    [Test]
    public void DownedPlayerCannotSwingAndTakesNoNaN()
    {
      var pc = new PlayerCombat(Cr.R(), new PistolState());
      pc.TakeHit(int.MaxValue, double.NaN);
      Assert.That((pc.IsDown, pc.Health, pc.HealthInt, pc.LastPipDeg), Is.EqualTo((true, 0.0, 0, 0.0)));
      Assert.That(pc.TrySwing(), Is.EqualTo(0));
      pc.Tick(100);
      Assert.That(pc.Health, Is.EqualTo(0), "no regen while down");
      pc.HealFull();
      Assert.That(pc.HealthInt, Is.EqualTo(100));
    }

    [Test]
    public void ComboResetsAfterWindowAndMissesDoNotAdvanceIt()
    {
      var pc = new PlayerCombat(Cr.R(), new PistolState());
      Assert.That(pc.TrySwing(), Is.EqualTo(1));
      Assert.That(pc.FistLanded(out _), Is.EqualTo(18));
      pc.Tick(0.45);
      Assert.That(pc.TrySwing(), Is.EqualTo(2)); // miss: FistLanded not called
      pc.Tick(0.45);
      Assert.That(pc.TrySwing(), Is.EqualTo(2), "a miss doesn't advance the combo");
      Assert.That(pc.FistLanded(out double st), Is.EqualTo(18));
      Assert.That(st, Is.EqualTo(0));
      pc.Tick(1.01);
      Assert.That(pc.TrySwing(), Is.EqualTo(1), "window (1 s) expired");
    }
  }

  public class CombatDataReviewTests
  {
    [Test, Ignore("M1-12 A1 (advisory): CopHp / CopCartOffSec are code constants; FromDefs never reads tuning.npcHealth.copHp / copCartOffSec")]
    public void CopHpAndCartOffComeFromData()
    {
      // GAME_PLAN 10.2 numbers (cops 100 HP, carted off after 10 s) must be data like civilianHp (ARCHITECTURE 5).
      var defs = DefsLoader.Load(name =>
      {
        string text = Snow.Sim.Tests.Core.TuningTests.ReadData(name);
        return name.Contains("tuning") ? text.Replace("\"civilianHp\": 60", "\"civilianHp\": 60, \"copHp\": 90, \"copCartOffSec\": 7") : text;
      });
      var r = CombatRules.FromDefs(defs);
      Assert.That((r.CopHp, r.CopCartOffSec), Is.EqualTo((90, 7.0)));
    }

    [Test]
    public void NaNOrNegativeDataFallsBackToDefaults()
    {
      var r = new CombatRules { FalloffMinMul = double.NaN, FalloffSpanM = 0 };
      Assert.That(HitMath.Falloff(r, 30), Is.EqualTo(1), "NaN floor treated as 1, span 0 = hard step: still finite");
      Assert.That(HitMath.PistolDamage(new CombatRules { PistolHeadMul = double.NaN }, 0, true), Is.EqualTo(0));
      Assert.That(HitMath.FistDamage(new CombatRules { ComboDamageMul = double.PositiveInfinity }, 3), Is.EqualTo(int.MaxValue));
    }
  }
}
