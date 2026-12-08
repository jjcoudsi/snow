// Snow.Sim combat (M1-12): pure hit maths, moved from Game/Combat/CombatController (RaySphere, RayBox, the
// punch cone, pistol damage) and made NaN-free: every function returns a finite value or +infinity for
// "miss", whatever it is given (NaN, infinity, zero-length directions, huge distances).
using System;

namespace Snow.Sim.Combat
{
  public static class HitMath
  {
    public const double Miss = double.PositiveInfinity;

    static bool Bad(double v) => double.IsNaN(v) || double.IsInfinity(v);
    static bool Bad(V3 v) => Bad(v.X) || Bad(v.Y) || Bad(v.Z);

    /// <summary>Pistol falloff ×clamp(1 − (d − start)/span, min, 1). NaN or +inf distance counts as far (min);
    /// a negative distance as point blank (1). A span ≤ 0 means a hard step at start.</summary>
    public static double Falloff(CombatRules r, double distance)
    {
      double min = Bad(r.FalloffMinMul) ? 1 : Math.Max(0, Math.Min(1, r.FalloffMinMul));
      if (double.IsNaN(distance) || double.IsPositiveInfinity(distance)) return min;
      if (distance <= r.FalloffStartM) return 1;
      if (!(r.FalloffSpanM > 0)) return min;
      double m = 1 - (distance - r.FalloffStartM) / r.FalloffSpanM;
      return Bad(m) ? min : Math.Max(min, Math.Min(1, m));
    }

    /// <summary>Pistol damage at a distance: round(damage × (head ? headMul : 1) × falloff), whole HP, ≥ 0.</summary>
    public static int PistolDamage(CombatRules r, double distance, bool head)
    {
      double d = r.PistolDamage * (head ? r.PistolHeadMul : 1) * Falloff(r, distance);
      return ToHp(d);
    }

    /// <summary>Fist damage for the n-th hit of a combo (1-based): ×ComboDamageMul on the combo hit.</summary>
    public static int FistDamage(CombatRules r, int comboIndex) =>
      ToHp(r.FistDamage * (comboIndex == r.ComboHit ? r.ComboDamageMul : 1));

    /// <summary>Whole HP from a double: NaN/negative → 0, rounds half away from zero, capped at int.MaxValue.</summary>
    public static int ToHp(double d)
    {
      if (double.IsNaN(d) || d <= 0) return 0;
      if (d >= int.MaxValue) return int.MaxValue;
      return (int)Math.Round(d, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// Punch reach: target within reach on the ground plane and inside the cone (half-angle coneDeg) around
    /// the attacker's forward (flattened). Standing on top of the target counts as a hit. Bad input → false.
    /// </summary>
    public static bool InPunchCone(CombatRules r, V3 attacker, V3 forward, V3 target, bool lineOfSight)
    {
      if (Bad(attacker) || Bad(forward) || Bad(target)) return false;
      if (r.FistNeedsLineOfSight && !lineOfSight) return false;
      double dx = (double)target.X - attacker.X, dz = (double)target.Z - attacker.Z;
      double dist = Math.Sqrt(dx * dx + dz * dz);
      if (Bad(dist) || dist > r.FistReachM) return false;
      if (dist < 1e-6) return true;
      double fx = forward.X, fz = forward.Z, fl = Math.Sqrt(fx * fx + fz * fz);
      if (!(fl > 1e-9)) return false;
      double cos = (dx * fx + dz * fz) / (dist * fl);
      return cos >= Math.Cos(r.FistConeDeg * Math.PI / 180.0) - 1e-9;
    }

    /// <summary>Distance along a ray (direction normalised here) to a sphere, or <see cref="Miss"/>. Starting
    /// inside the sphere gives 0.</summary>
    public static double RaySphere(V3 origin, V3 dir, V3 centre, double radius)
    {
      if (Bad(origin) || Bad(centre) || Bad(radius) || radius < 0 || !Normalize(dir, out double dx, out double dy, out double dz)) return Miss;
      double mx = (double)origin.X - centre.X, my = (double)origin.Y - centre.Y, mz = (double)origin.Z - centre.Z;
      double b = mx * dx + my * dy + mz * dz;
      double c = mx * mx + my * my + mz * mz - radius * radius;
      if (c > 0 && b > 0) return Miss;
      double disc = b * b - c;
      if (disc < 0 || Bad(disc)) return Miss;
      double t = Math.Max(0, -b - Math.Sqrt(disc));
      return Bad(t) ? Miss : t;
    }

    /// <summary>Distance along a ray (direction normalised here) to an axis-aligned box (centre, size), or
    /// <see cref="Miss"/>. Starting inside gives 0. Slab method without divisions by zero.</summary>
    public static double RayBox(V3 origin, V3 dir, V3 centre, V3 size)
    {
      if (Bad(origin) || Bad(centre) || Bad(size) || !Normalize(dir, out double dx, out double dy, out double dz)) return Miss;
      double tMin = 0, tMax = double.MaxValue;
      if (!Slab(origin.X, dx, centre.X, Math.Abs((double)size.X) / 2, ref tMin, ref tMax)) return Miss;
      if (!Slab(origin.Y, dy, centre.Y, Math.Abs((double)size.Y) / 2, ref tMin, ref tMax)) return Miss;
      if (!Slab(origin.Z, dz, centre.Z, Math.Abs((double)size.Z) / 2, ref tMin, ref tMax)) return Miss;
      return tMin;
    }

    static bool Slab(double o, double d, double c, double half, ref double tMin, ref double tMax)
    {
      double lo = c - half, hi = c + half;
      if (Math.Abs(d) < 1e-12) return o >= lo && o <= hi;
      double t1 = (lo - o) / d, t2 = (hi - o) / d;
      if (t1 > t2) { double s = t1; t1 = t2; t2 = s; }
      if (t1 > tMin) tMin = t1;
      if (t2 < tMax) tMax = t2;
      return tMin <= tMax;
    }

    static bool Normalize(V3 v, out double x, out double y, out double z)
    {
      x = y = z = 0;
      if (Bad(v)) return false;
      double l = Math.Sqrt((double)v.X * v.X + (double)v.Y * v.Y + (double)v.Z * v.Z);
      if (!(l > 1e-12) || Bad(l)) return false;
      x = v.X / l; y = v.Y / l; z = v.Z / l;
      return true;
    }

    /// <summary>Damage-direction pip: angle in degrees (−180..180, 0 = ahead, positive = to the right) from
    /// the player's forward to the attacker, on the ground plane. 0 for bad or coincident input.</summary>
    public static double PipAngleDeg(V3 player, V3 forward, V3 attacker)
    {
      if (Bad(player) || Bad(forward) || Bad(attacker)) return 0;
      double dx = (double)attacker.X - player.X, dz = (double)attacker.Z - player.Z;
      double fx = forward.X, fz = forward.Z;
      if (dx * dx + dz * dz < 1e-12 || fx * fx + fz * fz < 1e-12) return 0;
      double a = Math.Atan2(fx * dz - fz * dx, fx * dx + fz * dz) * 180.0 / Math.PI;
      // Unity is left-handed (x right, z forward): cross > 0 above means "to the left", so flip.
      a = -a;
      return Bad(a) ? 0 : a;
    }
  }
}
