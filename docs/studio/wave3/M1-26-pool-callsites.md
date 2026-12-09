# M1-26 H2: EffectPool call-site swaps

New file (engine-programmer): `Assets/SNOW/Scripts/Game/Fx/EffectPool.cs`. Nothing calls it yet. These swaps are for the owner of `Game/Combat/**` (unity-specialist / gameplay-programmer). Line numbers are from the working tree on 2026-12-08; WeaponFeel.cs was being edited while I read it, so search for the quoted text if the lines have moved.

**Approach:** `CombatFx` keeps its public API (`Tracer`, `Puff`, `Clear`, `Tick`) and forwards to a pool it owns. That means `CombatController.cs:161/205`, `CopDirector.cs:306` and `StreetController.cs:305` **need no change**. Only `CombatFx.cs` and `WeaponFeel.cs` are edited.

**What the pool gives you:** 32 tracers, 64 puffs, 16 shells (Rigidbody), 60 decals (the oldest is reused), 2 mags. All are built once. After that, `Get` does no `new GameObject`, `AddComponent`, `Instantiate` or `Destroy`, and no string keys. Puff and tracer materials come from a local cache that skips `Shapes.Unlit`'s per-call key string. The shell material is looked up once (no `Shapes.Mat` per shot). On a scene reload the pool's root GameObject is destroyed, and the pool rebuilds itself the next time `Get` or `Tick` runs.

## 1. `Game/Combat/CombatFx.cs`

| Line | Before | After |
|---|---|---|
| 12 (add below) | `readonly List<Effect> _effects = new List<Effect>();` | add `public readonly EffectPool Pool = new EffectPool();` |
| 14 | `public void Init(GameContext ctx) { _x = ctx; }` | `public void Init(GameContext ctx) { _x = ctx; Pool.Init(null, ctx.Rng); }` |
| 18-19 (`Clear`) | `foreach (...) Object.Destroy(e.go); _effects.Clear();` | keep both lines, then add `Pool.Clear();` |
| 26-35 (`Tracer` body) | `new GameObject("tracer")` + `AddComponent<LineRenderer>()` + `_effects.Add(...)` | `Pool.Tracer(a, b, hex, _x.C.tracerSpeed, _x.C.tracerLength);` |
| 37-46 (`Puff` body) | loop of `Shapes.Sphere` + `GetComponent` + `Shapes.Unlit(hex)` + `_effects.Add` | `Pool.Puff(at, hex, n, size);` |
| 48 (`Tick`, first line) | `for (int i = _effects.Count - 1; ...` | add `Pool.Tick(dt);` before the loop. The old loop stays for `Timed()`, which nothing calls after step 2, so you can delete `Timed`, `Effect.physics/line/from/to/travelled` later. |

`Pool.Init` is optional. Without it, `Get` builds the pool on first use and puff scatter uses `UnityEngine.Random`. Keep the `Init` call so the build cost lands at load, not on the first shot.

## 2. `Game/Combat/WeaponFeel.cs`

**a) Mag template.** Build the 2 art-mag copies once, when the view model is built. Line 170, after `_artSlide = ...; _artMag = SnowArt.Find(art, "Mag"); ...`, add:
```csharp
_x.Fx.Pool.SetMagTemplate(_artMag != null ? _artMag.gameObject : null);
```
`_x.Fx` exists by then, because it is constructed at `SnowGame.cs:53` before `Feel.Init` at :67. `SetMagTemplate` works before `CombatFx.Init`.

**b) Decals.** Lines 256-262 (`OnHitWorld`). Before:
```csharp
var hole = Shapes.Cyl(null, 0.045f, 0.01f, "#1d1a18", hit.point + hit.normal * 0.006f);
hole.transform.up = hit.normal;
hole.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
// only follow things that move; parenting to a scaled static box would stretch the decal
hole.transform.SetParent(hit.rigidbody != null ? hit.rigidbody.transform : _x.Dynamic, true);
_decals.Enqueue(hole);
while (_decals.Count > 60) { var old = _decals.Dequeue(); if (old != null) Object.Destroy(old); }
```
After:
```csharp
// only follow things that move; parenting to a scaled static box would stretch the decal
_x.Fx.Pool.Decal(hit.point + hit.normal * 0.006f, hit.normal, hit.rigidbody != null ? hit.rigidbody.transform : _x.Dynamic);
```
Then delete the `_decals` field at line 38. The two `Puff` calls at 253 and 255 stay as they are, because they go through CombatFx.

**c) Shells.** Lines 312-325 (`EjectShell`). After:
```csharp
void EjectShell()
{
  var cam = _x.Cam; var vel = _x.Motor.Vel;
  Vector3 at = _artEject != null ? _artEject.position : _pistol.TransformPoint(new Vector3(0.04f, 0.06f, 0.08f));
  Vector3 v = cam.transform.right * (1.6f + _x.Rng()) + cam.transform.up * (1.4f + _x.Rng()) - cam.transform.forward * 0.3f + new Vector3(vel.x, 0, vel.z);
  _x.Fx.Pool.SetIgnoreCollider(_x.Motor.Controller);
  _x.Fx.Pool.Shell(at, Quaternion.identity, v, Random3() * 40f);
}
```
`SetIgnoreCollider` is a field assignment. It is called here because `Motor.Init` (`SnowGame.cs:72`) runs after `Fx.Init`. You could call it once after `Motor.Init` instead, but that line is in SnowGame.cs.

**d) Mags.** Lines 327-354 (`DropMag`). After:
```csharp
void DropMag()
{
  var cam = _x.Cam; var vel = _x.Motor.Vel;
  Vector3 v = -cam.transform.up * 1.2f + new Vector3(vel.x, 0, vel.z);
  _x.Fx.Pool.SetIgnoreCollider(_x.Motor.Controller);
  if (_artMag != null && _x.Fx.Pool.MagUsesArt)
  {
    _x.Fx.Pool.Mag(_artMag.position, _artMag.rotation, v, Random3() * 8f);
    _artMag.gameObject.SetActive(false);
    return;
  }
  _x.Fx.Pool.Mag(_pistol.TransformPoint(new Vector3(0, -0.2f, 0.01f)), Quaternion.identity, v, Random3() * 8f);
}
```
Once nothing else uses `FitBox` (line 357), it can be deleted. The pool has its own copy, used only at warm-up.

## 3. Not changed / notes

- **Muzzle flash** (`WeaponFeel.BuildFlash`, ~line 184) is already a single reused object that gets toggled, so it is not pooled.
- **Velocity:** `AddForce`/`AddTorque(..., VelocityChange)` on a new body is replaced by setting `linearVelocity`/`angularVelocity` directly. The result is the same, and `maxAngularVelocity` still clamps it.
- **Puffs** are kept as pooled unlit spheres, not the `ParticleSystem.Emit` the perf doc suggested. They look the same, they are zero-alloc, and this avoids needing a particle shader or vertex-colour material. If puff draw calls show up in the Frame Debugger, switch to `Emit`.
- **Recycling:** a decal parented to a body that gets destroyed is destroyed with it. The pool rebuilds that slot on its next use, which costs one allocation, rarely.
- **Unverified:** nothing has been run in Unity. Whether GC alloc is 0 B per shot after the swap needs the Profiler step in `M1-26-perf.md` §6 (scene B, GC Alloc column).
