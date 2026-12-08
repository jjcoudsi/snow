// Snow.Sim combat (M1-12): one hit registry for everyone (GAME_PLAN 10.2): cops, pedestrians, robbers,
// regulars, Dex, Pike. 0 HP = KO'd (never killed, no kill markers); cops are carted off after 10 s.
// Hitting a non-cop in view of a cop is a ★2 crime (the result says so; Police raises the floor).
// Runtime state only: targets are respawned on load (positions are not saved), so this is not in GameState.
using System;
using System.Collections.Generic;

namespace Snow.Sim.Combat
{
  public enum TargetKind { Cop, Pedestrian, Robber, Regular, Dex, Pike }

  public sealed class HitTarget
  {
    public int Id;
    public TargetKind Kind;
    public int Hp, MaxHp;
    public bool KnockedOut;
    /// <summary>Seconds left before a KO'd cop is carted off (removed).</summary>
    public double CartOffSec;
    /// <summary>Seconds of stagger left (combo hit).</summary>
    public double StaggerSec;
  }

  public enum HitSource { Fist, Pistol, Baton, CopPistol }

  public readonly struct HitResult
  {
    public readonly bool Hit;
    public readonly int Damage, HpAfter;
    public readonly bool KnockedOut;
    /// <summary>A non-cop was hit while a cop saw it: Police applies the ★2 floor.</summary>
    public readonly bool StarTwoCrime;
    public readonly TargetKind Kind;
    public HitResult(bool hit, int damage, int hpAfter, bool ko, bool star2, TargetKind kind)
    { Hit = hit; Damage = damage; HpAfter = hpAfter; KnockedOut = ko; StarTwoCrime = star2; Kind = kind; }
  }

  public sealed class HitRegistry
  {
    readonly CombatRules _r;
    readonly List<HitTarget> _targets = new List<HitTarget>();

    public HitRegistry(CombatRules rules) { _r = rules ?? throw new ArgumentNullException(nameof(rules)); }

    public IReadOnlyList<HitTarget> Targets => _targets;

    /// <summary>Registers a target at full HP (cops 100, everyone else 60). False on a duplicate id.</summary>
    public bool Add(int id, TargetKind kind)
    {
      if (Find(id) != null) return false;
      int hp = kind == TargetKind.Cop ? _r.CopHp : _r.CivilianHp;
      _targets.Add(new HitTarget { Id = id, Kind = kind, Hp = hp, MaxHp = hp });
      return true;
    }

    public bool Remove(int id)
    {
      for (int i = 0; i < _targets.Count; i++) if (_targets[i].Id == id) { _targets.RemoveAt(i); return true; }
      return false;
    }

    public HitTarget Find(int id)
    {
      foreach (var t in _targets) if (t.Id == id) return t;
      return null;
    }

    /// <summary>Applies damage. KO'd targets take no more hits. <paramref name="copSaw"/>: a cop saw it (only
    /// matters for non-cops). staggerSec &gt; 0 staggers the target.</summary>
    public HitResult Hit(int id, int damage, bool copSaw = false, double staggerSec = 0)
    {
      HitTarget t = Find(id);
      if (t == null || t.KnockedOut || damage <= 0) return new HitResult(false, 0, t?.Hp ?? 0, t?.KnockedOut ?? false, false, t?.Kind ?? TargetKind.Pedestrian);
      int dealt = Math.Min(damage, t.Hp);
      t.Hp -= dealt;
      if (staggerSec > 0 && !double.IsNaN(staggerSec) && !double.IsInfinity(staggerSec)) t.StaggerSec = Math.Max(t.StaggerSec, staggerSec);
      bool ko = false;
      if (t.Hp <= 0)
      {
        t.Hp = 0; t.KnockedOut = ko = true;
        t.CartOffSec = t.Kind == TargetKind.Cop ? _r.CopCartOffSec : 0;
      }
      return new HitResult(true, dealt, t.Hp, ko, copSaw && t.Kind != TargetKind.Cop, t.Kind);
    }

    /// <summary>Counts staggers down and removes KO'd cops whose cart-off time ran out; their ids go to
    /// <paramref name="removed"/>. Non-cop KOs stay (the Runtime decides when they get up).</summary>
    public void Tick(double dt, List<int> removed = null)
    {
      if (!(dt > 0) || double.IsInfinity(dt)) return;
      for (int i = _targets.Count - 1; i >= 0; i--)
      {
        HitTarget t = _targets[i];
        if (t.StaggerSec > 0) t.StaggerSec = Math.Max(0, t.StaggerSec - dt);
        if (!t.KnockedOut || t.Kind != TargetKind.Cop) continue;
        t.CartOffSec -= dt;
        if (t.CartOffSec <= 0) { removed?.Add(t.Id); _targets.RemoveAt(i); }
      }
    }
  }
}
