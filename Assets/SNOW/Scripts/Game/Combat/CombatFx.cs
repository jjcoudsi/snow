// PROTOTYPE - NOT FOR PRODUCTION
// W2-09: short-lived visual effects moved out of SnowGame.Play.cs: tracer streaks, puffs, and the
// physics bits (shells, magazines, decals). M1-26 H2: all of it comes from one EffectPool, built at load,
// so a shot allocates nothing. Visual only; no rules.
using UnityEngine;

namespace Snow.Game
{
  public sealed class CombatFx
  {
    GameContext _x;
    /// <summary>The pooled effects (WeaponFeel uses it directly for shells, mags and decals).</summary>
    public readonly EffectPool Pool = new EffectPool();

    public void Init(GameContext ctx) { _x = ctx; Pool.Init(null, ctx.Rng); }

    public void Clear() { Pool.Clear(); }

    /// <summary>A short streak that flies from a to b at tracerSpeed (a hitscan shot, drawn like a bullet).</summary>
    public void Tracer(Vector3 a, Vector3 b, string hex) { Pool.Tracer(a, b, hex, _x.C.tracerSpeed, _x.C.tracerLength); }

    public void Puff(Vector3 at, string hex, int n, float size) { Pool.Puff(at, hex, n, size); }

    public void Tick(float dt) { Pool.Tick(dt); }
  }
}
