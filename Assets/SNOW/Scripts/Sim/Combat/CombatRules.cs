// Snow.Sim combat (M1-12): rules numbers from weapons.json and tuning.player / tuning.npcHealth
// (GAME_PLAN 10.1, 10.2). Feel values (spread, bloom, recoil, ADS, fire buffer, tracers) stay in the
// Runtime (SnowConfig, ARCHITECTURE 5). Defaults equal the data, so a missing key changes nothing.
using System;

namespace Snow.Sim.Combat
{
  public sealed class CombatRules
  {
    // player (tuning.player)
    public int PlayerHp = 100;
    public double RegenPerSec = 12, RegenDelaySec = 5;

    // targets (GAME_PLAN 10.2; tuning.npcHealth)
    public int CopHp = 100, CivilianHp = 60;
    public double CopCartOffSec = 10;

    // fists
    public int FistDamage = 18;
    public double FistIntervalSec = 0.45, FistReachM = 2.0;
    /// <summary>Half-angle of the punch cone in degrees. 53 = today's dot &gt; 0.6 test (acos 0.6 ≈ 53.1°).</summary>
    public double FistConeDeg = 53;
    public bool FistNeedsLineOfSight = true;
    public int ComboHit = 3;
    public double ComboDamageMul = 1.6, ComboStaggerSec = 0.4, ComboWindowSec = 1.0;

    // pistol
    public long PistolPrice = 400;
    public int PistolDamage = 34;
    public double PistolHeadMul = 2.0, PistolIntervalSec = 0.15;
    public int MagSize = 12, StartLoaded = 12;
    public double ReloadSec = 1.4, ReloadGrantAt = 0.7;
    public double FalloffStartM = 20, FalloffSpanM = 40, FalloffMinMul = 0.6;
    public long AmmoPrice = 15;
    public int AmmoRounds = 12, ReserveMax = 48, StartReserve = 0;

    // cops
    public int BatonDamage = 8;
    public double BatonIntervalSec = 1.2;
    public int CopPistolDamage = 11;
    public double CopPistolIntervalSec = 1.32, CopPistolJitterMin = 0.7, CopPistolJitterSpan = 0.6;

    public static CombatRules FromDefs(GameDefs defs)
    {
      var r = new CombatRules();
      if (defs == null) return r;
      Tuning t = defs.Data;
      r.PlayerHp = Math.Max(1, t.Int("tuning.player.hp", r.PlayerHp));
      r.RegenPerSec = Fin(t.Double("tuning.player.regenPerSec", r.RegenPerSec), r.RegenPerSec);
      r.RegenDelaySec = Fin(t.Double("tuning.player.regenDelaySec", r.RegenDelaySec), r.RegenDelaySec);
      r.CivilianHp = Math.Max(1, t.Int("tuning.npcHealth.civilianHp", r.CivilianHp));

      const string F = "weapons.weapons.fists.", P = "weapons.weapons.pistol.", B = "weapons.weapons.cop_baton.", C = "weapons.weapons.cop_pistol.";
      r.FistDamage = Math.Max(0, t.Int(F + "damage", r.FistDamage));
      r.FistIntervalSec = Fin(t.Double(F + "intervalSec", r.FistIntervalSec), r.FistIntervalSec);
      r.FistReachM = Fin(t.Double(F + "reachM", r.FistReachM), r.FistReachM);
      r.FistConeDeg = Fin(t.Double(F + "coneDeg", r.FistConeDeg), r.FistConeDeg);
      r.FistNeedsLineOfSight = t.Bool(F + "needsLineOfSight", r.FistNeedsLineOfSight);
      r.ComboHit = Math.Max(1, t.Int(F + "combo.hit", r.ComboHit));
      r.ComboDamageMul = Fin(t.Double(F + "combo.damageMul", r.ComboDamageMul), r.ComboDamageMul);
      r.ComboStaggerSec = Fin(t.Double(F + "combo.staggerSec", r.ComboStaggerSec), r.ComboStaggerSec);
      r.ComboWindowSec = Fin(t.Double(F + "combo.windowSec", r.ComboWindowSec), r.ComboWindowSec);

      r.PistolPrice = Math.Max(0, t.Long(P + "price", r.PistolPrice));
      r.PistolDamage = Math.Max(0, t.Int(P + "damage", r.PistolDamage));
      r.PistolHeadMul = Fin(t.Double(P + "headMul", r.PistolHeadMul), r.PistolHeadMul);
      r.PistolIntervalSec = Fin(t.Double(P + "intervalSec", r.PistolIntervalSec), r.PistolIntervalSec);
      r.MagSize = Math.Max(1, t.Int(P + "magSize", r.MagSize));
      r.StartLoaded = Math.Max(0, Math.Min(r.MagSize, t.Int(P + "startLoaded", r.StartLoaded)));
      r.ReloadSec = Fin(t.Double(P + "reloadSec", r.ReloadSec), r.ReloadSec);
      r.ReloadGrantAt = Math.Max(0, Math.Min(1, Fin(t.Double(P + "reloadGrantAt", r.ReloadGrantAt), r.ReloadGrantAt)));
      r.FalloffStartM = Fin(t.Double(P + "falloff.startM", r.FalloffStartM), r.FalloffStartM);
      r.FalloffSpanM = Fin(t.Double(P + "falloff.spanM", r.FalloffSpanM), r.FalloffSpanM);
      r.FalloffMinMul = Math.Max(0, Math.Min(1, Fin(t.Double(P + "falloff.minMul", r.FalloffMinMul), r.FalloffMinMul)));
      r.AmmoPrice = Math.Max(0, t.Long(P + "ammo.price", r.AmmoPrice));
      r.AmmoRounds = Math.Max(1, t.Int(P + "ammo.rounds", r.AmmoRounds));
      r.ReserveMax = Math.Max(0, t.Int(P + "ammo.reserveMax", r.ReserveMax));
      r.StartReserve = Math.Max(0, Math.Min(r.ReserveMax, t.Int(P + "ammo.startReserve", r.StartReserve)));

      r.BatonDamage = Math.Max(0, t.Int(B + "damage", r.BatonDamage));
      r.BatonIntervalSec = Fin(t.Double(B + "intervalSec", r.BatonIntervalSec), r.BatonIntervalSec);
      r.CopPistolDamage = Math.Max(0, t.Int(C + "damage", r.CopPistolDamage));
      r.CopPistolIntervalSec = Fin(t.Double(C + "intervalSec", r.CopPistolIntervalSec), r.CopPistolIntervalSec);
      r.CopPistolJitterMin = Fin(t.Double(C + "intervalJitterMin", r.CopPistolJitterMin), r.CopPistolJitterMin);
      r.CopPistolJitterSpan = Fin(t.Double(C + "intervalJitterSpan", r.CopPistolJitterSpan), r.CopPistolJitterSpan);
      return r;
    }

    /// <summary>Finite and ≥ 0, else the default.</summary>
    static double Fin(double v, double def) => double.IsNaN(v) || double.IsInfinity(v) || v < 0 ? def : v;
  }
}
