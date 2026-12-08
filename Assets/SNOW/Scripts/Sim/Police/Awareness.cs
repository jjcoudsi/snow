// Snow.Sim police (M1-08): per-cop sight, awareness meters, hearing and investigation (GAME_PLAN 9.1).
// Sim cannot raycast: the Runtime writes each cop's Pos, Facing, ClearLine (eye 1.6 m to the player's
// crouch-aware eye and chest; BUGS M9) and WallsToPlayer. This class turns that into Sees (one cone,
// 20 m +-55 deg, plus 3 m, LOS always required; fixes BUGS H7) and the meters.
using System;
using System.Collections.Generic;

namespace Snow.Sim.Police
{
  /// <summary>Per-cop perception rules. Holds only tuning; all state lives in <see cref="PoliceState"/>.</summary>
  public sealed class Awareness
  {
    readonly PerceptionTuning _t;
    readonly int _player;

    public Awareness(PerceptionTuning tuning, int playerIndex = 0)
    {
      _t = tuning ?? new PerceptionTuning();
      _player = playerIndex;
    }

    public PerceptionTuning Tuning => _t;

    static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;

    /// <summary>Ground-plane distance.</summary>
    public static float Dist(V3 a, V3 b) => V2.Distance(a.XZ, b.XZ);

    /// <summary>Sight range R: base x 0.7 crouched x (1 + 0.6K).</summary>
    public float SightRange(bool crouched, float known) =>
      _t.SightRangeM * (crouched ? _t.CrouchRangeMul : 1f) * (1f + _t.KnownRangeMul * Clamp01(known));

    /// <summary>distF = d &lt;= near ? 1 : clamp01(1 - (d - near) / (R - near)).</summary>
    public float DistF(float d, float range)
    {
      if (d <= _t.NearRadiusM) return 1f;
      float span = range - _t.NearRadiusM;
      return span <= 1e-4f ? 0f : Clamp01(1f - (d - _t.NearRadiusM) / span);
    }

    /// <summary>True if <paramref name="dir"/> is within <paramref name="halfAngleDeg"/> of <paramref name="facing"/>.</summary>
    public static bool InCone(V2 facing, V2 dir, float halfAngleDeg)
    {
      V2 f = facing.Normalized, v = dir.Normalized;
      if (f == V2.Zero || v == V2.Zero) return false;
      return V2.Dot(f, v) >= (float)Math.Cos(halfAngleDeg * Math.PI / 180.0) - 1e-6f;
    }

    /// <summary>The M1 sight test for one cop. LOS (ClearLine) is required at every distance.</summary>
    public bool CanSee(CopRecord c, V3 playerPos, bool crouched, float known)
    {
      if (c == null || c.Mode == CopMode.Down || !c.ClearLine) return false;
      float d = Dist(c.Pos, playerPos);
      if (d <= _t.NearRadiusM) return true;
      if (d > SightRange(crouched, known)) return false;
      return InCone(c.Facing, playerPos.XZ - c.Pos.XZ, _t.HalfAngleDeg);
    }

    /// <summary>Writes every cop's <see cref="CopRecord.Sees"/> from the M1 sight test. Returns whether any cop sees.</summary>
    public bool UpdateSight(PoliceState s, in PolicePlayerInput p)
    {
      bool any = false;
      foreach (var c in s.Cops)
      {
        c.Sees = CanSee(c, p.Pos, p.Crouched, s.Known);
        any |= c.Sees;
      }
      return any;
    }

    /// <summary>Act fill per second for a cop that sees the player, before recognition:
    /// sum(acts) x distF x (1 + K) x (1.5 in Lights Out).</summary>
    public float FillRate(CopRecord c, in PolicePlayerInput p, float known)
    {
      float k = Clamp01(known);
      float d = Dist(c.Pos, p.Pos);
      float acts = 0f;
      if (p.HasProduct && p.ProductInHand) acts += _t.RateProductInHand;
      else if (p.HasProduct && d <= _t.ConcealedWithinM * (1f + _t.ConcealedKnownRangeMul * k)) acts += _t.RateProductConcealed;
      if (p.GunInHand) acts += _t.RatePistolInHand;
      if (p.Sprinting && d <= _t.SprintingWithinM) acts += _t.RateSprinting;
      if (p.Trespassing) acts += _t.RateTrespassing;
      if (acts <= 0f) return 0f;
      return acts * DistF(d, SightRange(p.Crouched, k)) * (1f + _t.KnownFillMul * k) * (p.LightsOut ? _t.LightsOutMul : 1f);
    }

    /// <summary>Recognition while Known: +30K/s, only in the cone (not the near radius alone) within 6 + 14K m.</summary>
    public float RecognitionRate(CopRecord c, in PolicePlayerInput p, float known)
    {
      float k = Clamp01(known);
      if (k <= 0f) return 0f;
      if (Dist(c.Pos, p.Pos) > _t.RecognitionRangeBaseM + _t.RecognitionRangePerKM * k) return 0f;
      if (!InCone(c.Facing, p.Pos.XZ - c.Pos.XZ, _t.HalfAngleDeg)) return 0f;
      return _t.RecognitionPerSecPerK * k;
    }

    /// <summary>One frame of meters, sprint hearing, heard-sound reactions and investigations.
    /// Call after <see cref="UpdateSight"/>. <paramref name="policeRng"/> must be the police stream.</summary>
    public void Tick(PoliceState s, float dt, in PolicePlayerInput p, IRandom policeRng, EventQueue events)
    {
      if (!(dt > 0f)) return;
      float k = Clamp01(s.Known);
      foreach (var c in s.Cops)
      {
        if (c.Mode == CopMode.Down) { c.HeardT = -1f; continue; }

        // meter
        if (c.Sees)
        {
          c.UnseenT = 0f;
          float m = c.Awareness + FillRate(c, p, k) * dt;
          float cap = _t.RecognitionCapPerK * k;
          float rec = RecognitionRate(c, p, k);
          if (rec > 0f && m < cap) m = Math.Min(cap, m + rec * dt);
          c.Awareness = Math.Min(_t.MeterMax, m);
        }
        else
        {
          c.UnseenT += dt;
          // An investigating cop is actively looking: his meter holds (keeps a caller's +40 alive).
          if (c.UnseenT >= _t.DecayDelaySec && c.Mode != CopMode.Investigate)
            c.Awareness = Math.Max(0f, c.Awareness - _t.DecayPerSec * dt);

          // sprint hearing (only cops that don't already see the player)
          if (p.Sprinting && CanInvestigate(c))
          {
            int walls = c.WallsToPlayer >= 0 ? c.WallsToPlayer : c.ClearLine ? 0 : 1;
            if (Dist(c.Pos, p.Pos) <= HearRadius(SoundKind.Sprint, walls)) QueueHeard(c, p.Pos, policeRng);
          }
        }

        // heard -> investigate after the reaction delay
        if (c.HeardT >= 0f)
        {
          c.HeardT -= dt;
          if (c.HeardT <= 0f)
          {
            c.HeardT = -1f;
            if (CanInvestigate(c)) StartInvestigate(c, c.HeardPos, events);
          }
        }

        // investigating: walk there (Runtime), look around, back to patrol; unreachable spots time out (F3)
        if (c.Mode == CopMode.Investigate)
        {
          c.InvestigateAge += dt;
          if (Dist(c.Pos, c.InvestigatePos) <= _t.InvestigateArriveM) c.InvestigateT -= dt;
          if (c.InvestigateT <= 0f || c.InvestigateAge >= _t.InvestigateMaxSec)
          {
            c.Mode = CopMode.Patrol; c.InvestigateT = 0f; c.InvestigateAge = 0f;
          }
        }
      }
    }

    /// <summary>Hearing radius after walls: base x 0.5^walls.</summary>
    public float HearRadius(SoundKind kind, int walls)
    {
      float r = kind == SoundKind.Gunshot ? _t.GunshotM : kind == SoundKind.Fight ? _t.FightM : _t.SprintM;
      for (int i = 0; i < walls; i++) r *= _t.PerWallMul;
      return r;
    }

    /// <summary>A sound at <paramref name="at"/>. <paramref name="wallsByCop"/> is parallel to s.Cops (walls between
    /// each cop and the sound; null = none). Patrolling/investigating cops in range investigate after 0.3-0.6 s.
    /// Hearing never adds stars. Returns how many cops heard it.</summary>
    public int Hear(PoliceState s, SoundKind kind, V3 at, IReadOnlyList<int> wallsByCop, IRandom policeRng)
    {
      int heard = 0;
      for (int i = 0; i < s.Cops.Count; i++)
      {
        var c = s.Cops[i];
        if (!CanInvestigate(c)) continue;
        int walls = wallsByCop != null && i < wallsByCop.Count ? Math.Max(0, wallsByCop[i]) : 0;
        if (Dist(c.Pos, at) > HearRadius(kind, walls)) continue;
        QueueHeard(c, at, policeRng);
        heard++;
      }
      return heard;
    }

    /// <summary>A caller's call completed: the nearest cop free to investigate goes to <paramref name="spot"/> and
    /// his meter gains callerInvestigateGain. Never a star. Returns the cop id or -1.</summary>
    public int CallerInvestigate(PoliceState s, V3 spot, EventQueue events)
    {
      CopRecord best = null; float bd = float.MaxValue;
      foreach (var c in s.Cops)
      {
        if (!CanInvestigate(c)) continue;
        float d = Dist(c.Pos, spot);
        if (d < bd) { bd = d; best = c; }
      }
      if (best == null) return -1;
      best.Awareness = Math.Min(_t.MeterMax, best.Awareness + _t.CallerInvestigateGain);
      best.HeardT = -1f;
      StartInvestigate(best, spot, events);
      if (events != null) events.Push(SimEvent.Note(_player, PoliceText.Called));
      return best.Id;
    }

    /// <summary>Deal seen: each seeing cop gains 70 x max(0.4, distF) x (1 + K). <paramref name="close"/> is set
    /// if any seeing cop had distF &gt;= 0.6 (the star 1 trigger). Returns whether any cop saw it.</summary>
    public bool DealSeen(PoliceState s, in PolicePlayerInput p, out bool close)
    {
      close = false;
      bool seen = false;
      float k = Clamp01(s.Known);
      float range = SightRange(p.Crouched, k);
      foreach (var c in s.Cops)
      {
        if (!c.Active || !c.Sees) continue;
        seen = true;
        float f = DistF(Dist(c.Pos, p.Pos), range);
        if (f >= _t.DealStarAtDistF) close = true;
        c.UnseenT = 0f;
        c.Awareness = Math.Min(_t.MeterMax, c.Awareness + _t.DealInstant * Math.Max(_t.DealMinDistFMul, f) * (1f + _t.KnownFillMul * k));
      }
      return seen;
    }

    /// <summary>Patrolling or already investigating (not searching, chasing, on a raid or down).</summary>
    public static bool CanInvestigate(CopRecord c) => c.Mode == CopMode.Patrol || c.Mode == CopMode.Investigate;

    void QueueHeard(CopRecord c, V3 at, IRandom rng)
    {
      c.HeardPos = at;
      if (c.HeardT >= 0f) return; // already reacting: aim at the newest sound, keep the timer
      if (rng == null) throw new System.ArgumentNullException(nameof(rng), "M1 hearing needs the police RNG stream (PoliceRules.Rng)");
      float u = rng.Next01();
      c.HeardT = _t.ReactionMinSec + (_t.ReactionMaxSec - _t.ReactionMinSec) * u;
    }

    void StartInvestigate(CopRecord c, V3 spot, EventQueue events)
    {
      bool was = c.Mode == CopMode.Investigate;
      c.Mode = CopMode.Investigate;
      c.InvestigatePos = spot;
      c.InvestigateT = _t.InvestigateLookSec;
      c.InvestigateAge = 0f;
      if (!was && events != null) events.Push(SimEvent.Note(_player, PoliceText.Investigate));
    }
  }
}
