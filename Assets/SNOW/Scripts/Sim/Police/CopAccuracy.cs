// Snow.Sim police (M1-10): cop pistol accuracy and the shooting fairness rules (GAME_PLAN 9.2, 9.5).
// acc = clamp(base[W] - 0.012 d - move - 0.10 crouch - 0.15 cover, 0.05, 0.85); move 0.22 above 5 m/s,
// 0.10 above 2 m/s. Fire interval 1.32 s x (0.7 + 0.6u); damage 11. Rule 4: a 0.7 s aim telegraph
// ("Drop it!") before any shot, at most 2 shooters, and the first shot after re-acquiring always misses.
// The tracer comes from the hit roll: a hit is aimed at the player, a miss away from him.
using System;
using System.Collections.Generic;

namespace Snow.Sim.Police
{
  /// <summary>Accuracy and shooting numbers (police.json accuracy, weapons.json cop_pistol / cop_baton).</summary>
  [Serializable]
  public sealed class AccuracyTuning
  {
    /// <summary>Base accuracy by stars (index = stars; 0 where cops don't shoot).</summary>
    public float[] BaseByStars = { 0f, 0f, 0f, 0.40f, 0.55f, 0.65f };
    public float PerMeter = 0.012f;
    public float MoveFastAboveMps = 5f, MoveFast = 0.22f, MoveSlowAboveMps = 2f, MoveSlow = 0.10f;
    public float Crouch = 0.10f, Cover = 0.15f;
    public float Min = 0.05f, Max = 0.85f;
    public float AimTelegraphSec = 0.7f;
    public int MaxShooters = 2;
    public bool FirstShotAfterReacquireMisses = true;
    public int PistolMinStars = 3;
    public int PistolDamage = 11;
    public float PistolIntervalSec = 1.32f, PistolJitterMin = 0.7f, PistolJitterSpan = 0.6f;
    public int BatonMinStars = 2;
    public int BatonDamage = 8;
    public float BatonIntervalSec = 1.2f;
    /// <summary>Not in data (gap): how far off the player a missed tracer is aimed, degrees.</summary>
    public float MissMinDeg = 4f, MissMaxDeg = 12f;

    public static AccuracyTuning FromDefs(GameDefs defs)
    {
      var t = new AccuracyTuning();
      if (defs == null) return t;
      Tuning d = defs.Data;
      if (defs.Data.HasFile("police"))
      {
        for (int s = 1; s < t.BaseByStars.Length; s++)
          t.BaseByStars[s] = d.Float("police.accuracy.baseByStars." + s.ToString(System.Globalization.CultureInfo.InvariantCulture), t.BaseByStars[s]);
        t.PerMeter = d.Float("police.accuracy.perMeter", t.PerMeter);
        t.MoveFastAboveMps = d.Float("police.accuracy.moveFastAboveMps", t.MoveFastAboveMps);
        t.MoveFast = d.Float("police.accuracy.moveFast", t.MoveFast);
        t.MoveSlowAboveMps = d.Float("police.accuracy.moveSlowAboveMps", t.MoveSlowAboveMps);
        t.MoveSlow = d.Float("police.accuracy.moveSlow", t.MoveSlow);
        t.Crouch = d.Float("police.accuracy.crouch", t.Crouch);
        t.Cover = d.Float("police.accuracy.cover", t.Cover);
        t.Min = d.Float("police.accuracy.min", t.Min);
        t.Max = d.Float("police.accuracy.max", t.Max);
        t.AimTelegraphSec = d.Float("police.accuracy.aimTelegraphSec", t.AimTelegraphSec);
        t.MaxShooters = d.Int("police.accuracy.maxShooters", t.MaxShooters);
        t.FirstShotAfterReacquireMisses = d.Bool("police.accuracy.firstShotAfterReacquireMisses", t.FirstShotAfterReacquireMisses);
        t.MissMinDeg = d.Float("police.accuracy.missMinDeg", t.MissMinDeg);
        t.MissMaxDeg = d.Float("police.accuracy.missMaxDeg", t.MissMaxDeg);
      }
      JsonNode weapons = d.Get("weapons.weapons");
      for (int i = 0; i < weapons.Count; i++)
      {
        JsonNode w = weapons[i];
        switch (w["id"].AsString())
        {
          case "cop_pistol":
            t.PistolMinStars = w["minStars"].AsInt(t.PistolMinStars);
            t.PistolDamage = w["damage"].AsInt(t.PistolDamage);
            t.PistolIntervalSec = w["intervalSec"].AsFloat(t.PistolIntervalSec);
            t.PistolJitterMin = w["intervalJitterMin"].AsFloat(t.PistolJitterMin);
            t.PistolJitterSpan = w["intervalJitterSpan"].AsFloat(t.PistolJitterSpan);
            break;
          case "cop_baton":
            t.BatonMinStars = w["minStars"].AsInt(t.BatonMinStars);
            t.BatonDamage = w["damage"].AsInt(t.BatonDamage);
            t.BatonIntervalSec = w["intervalSec"].AsFloat(t.BatonIntervalSec);
            break;
        }
      }
      return t;
    }
  }

  /// <summary>Cop shooting maths. Holds tuning only.</summary>
  public sealed class CopAccuracy
  {
    readonly AccuracyTuning _t;

    public CopAccuracy(AccuracyTuning tuning) { _t = tuning ?? new AccuracyTuning(); }

    public AccuracyTuning Tuning => _t;

    /// <summary>Cops carry pistols from this many stars.</summary>
    public bool ArmedAt(int stars) => stars >= _t.PistolMinStars;
    public bool BatonAt(int stars) => stars >= _t.BatonMinStars && stars < _t.PistolMinStars;

    /// <summary>Hit chance for one shot.</summary>
    public float Accuracy(int stars, float distM, float playerSpeedMps, bool crouched, bool inCover)
    {
      float b = _t.BaseByStars != null && stars >= 0 && stars < _t.BaseByStars.Length ? _t.BaseByStars[stars] : 0f;
      if (b <= 0f) return 0f;
      float move = playerSpeedMps > _t.MoveFastAboveMps ? _t.MoveFast : playerSpeedMps > _t.MoveSlowAboveMps ? _t.MoveSlow : 0f;
      float a = b - _t.PerMeter * Math.Max(0f, distM) - move - (crouched ? _t.Crouch : 0f) - (inCover ? _t.Cover : 0f);
      return a < _t.Min ? _t.Min : a > _t.Max ? _t.Max : a;
    }

    /// <summary>Seconds to the next shot: 1.32 x (0.7 + 0.6u).</summary>
    public float NextInterval(IRandom rng) => _t.PistolIntervalSec * (_t.PistolJitterMin + _t.PistolJitterSpan * Draw(rng));

    /// <summary>Rolls one shot. <paramref name="forceMiss"/> is the first shot after re-acquiring.</summary>
    public bool RollHit(float accuracy, bool forceMiss, IRandom rng)
    {
      float u = Draw(rng); // always draw, so streams stay aligned whether or not the miss is forced
      return !forceMiss && u < accuracy;
    }

    /// <summary>Tracer direction from the hit roll: at the player on a hit, rotated 4-12 deg away on a miss.</summary>
    public V2 TracerDir(V2 copToPlayer, bool hit, IRandom rng)
    {
      V2 d = copToPlayer.Normalized;
      if (hit || d == V2.Zero) return d;
      float deg = _t.MissMinDeg + (_t.MissMaxDeg - _t.MissMinDeg) * Draw(rng);
      if (Draw(rng) < 0.5f) deg = -deg;
      double a = deg * Math.PI / 180.0, c = Math.Cos(a), s = Math.Sin(a);
      return new V2((float)(d.X * c - d.Z * s), (float)(d.X * s + d.Z * c));
    }

    /// <summary>Rule 4: picks at most MaxShooters shooters among <paramref name="candidates"/> (cops that see the player),
    /// keeping current shooters first, then the nearest. Writes CopRecord.Shooter.</summary>
    public void AssignShooters(List<CopRecord> cops, V3 playerPos, int stars)
    {
      int max = ArmedAt(stars) ? _t.MaxShooters : 0;
      int kept = 0;
      foreach (var c in cops)
      {
        bool can = c.Mode == CopMode.Hostile && c.Sees;
        if (c.Shooter && can && kept < max) kept++;
        else c.Shooter = false;
      }
      while (kept < max)
      {
        CopRecord best = null; float bd = float.MaxValue;
        foreach (var c in cops)
        {
          if (c.Shooter || c.Mode != CopMode.Hostile || !c.Sees) continue;
          float d = Awareness.Dist(c.Pos, playerPos);
          if (d < bd) { bd = d; best = c; }
        }
        if (best == null) break;
        best.Shooter = true; best.AimT = 0f; kept++;
      }
    }

    static float Draw(IRandom r)
    {
      if (r == null) throw new ArgumentNullException(nameof(r), "cop shooting needs the police RNG stream");
      return r.Next01();
    }
  }
}
