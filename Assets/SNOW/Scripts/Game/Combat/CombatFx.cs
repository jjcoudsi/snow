// PROTOTYPE - NOT FOR PRODUCTION
// W2-09: short-lived visual effects moved out of SnowGame.Play.cs: tracer streaks, puffs, and the
// physics bits (shells, magazines) that are timed out. Visual only; no rules.
using System.Collections.Generic;
using UnityEngine;

namespace Snow.Game
{
  public sealed class CombatFx
  {
    GameContext _x;
    readonly List<Effect> _effects = new List<Effect>();

    public void Init(GameContext ctx) { _x = ctx; }

    public void Clear()
    {
      foreach (var e in _effects) if (e.go != null) Object.Destroy(e.go);
      _effects.Clear();
    }

    /// <summary>Destroys go after t seconds (shells, dropped mags).</summary>
    public void Timed(GameObject go, float t) { _effects.Add(new Effect { go = go, t = t }); }

    /// <summary>A short streak that flies from a to b at tracerSpeed (a hitscan shot, drawn like a bullet).</summary>
    public void Tracer(Vector3 a, Vector3 b, string hex)
    {
      var go = new GameObject("tracer");
      var lr = go.AddComponent<LineRenderer>();
      lr.positionCount = 2; lr.SetPosition(0, a); lr.SetPosition(1, a);
      lr.startWidth = 0.008f; lr.endWidth = 0.022f; lr.sharedMaterial = Shapes.Unlit(hex);
      lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
      float dist = Vector3.Distance(a, b);
      _effects.Add(new Effect { go = go, t = (dist + _x.C.tracerLength) / _x.C.tracerSpeed + 0.05f, line = lr, from = a, to = b });
    }

    public void Puff(Vector3 at, string hex, int n, float size)
    {
      for (int k = 0; k < n; k++)
      {
        var s = Shapes.Sphere(null, size, hex, at);
        var mr = s.GetComponent<MeshRenderer>();
        mr.sharedMaterial = Shapes.Unlit(hex); mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
        _effects.Add(new Effect { go = s, t = 0.35f, physics = true, vel = new Vector3((_x.Rng() - 0.5f) * 4, _x.Rng() * 3, (_x.Rng() - 0.5f) * 4) });
      }
    }

    public void Tick(float dt)
    {
      for (int i = _effects.Count - 1; i >= 0; i--)
      {
        var e = _effects[i]; e.t -= dt;
        if (e.physics && e.go != null) { e.go.transform.position += e.vel * dt; e.vel.y -= 9 * dt; e.go.transform.localScale *= Mathf.Pow(0.94f, dt * 60f); }
        if (e.line != null)
        {
          e.travelled += _x.C.tracerSpeed * dt;
          float len = Vector3.Distance(e.from, e.to);
          float headD = Mathf.Min(e.travelled, len), tailD = Mathf.Min(Mathf.Max(0, e.travelled - _x.C.tracerLength), len);
          if (tailD >= len) e.t = 0;
          else { Vector3 d = (e.to - e.from) / Mathf.Max(len, 0.0001f); e.line.SetPosition(0, e.from + d * tailD); e.line.SetPosition(1, e.from + d * headD); }
        }
        if (e.t <= 0) { if (e.go != null) Object.Destroy(e.go); _effects.RemoveAt(i); }
      }
    }
  }
}
