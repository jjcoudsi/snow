# M1-26 H3 review: pooled cop models (ai-programmer)

Commit reviewed: `38239d5` (unity-specialist), `Game/Police/CopDirector.cs`. CopDirector, WeaponFeel, M1Run and EffectPool are unchanged from that commit to HEAD `8956297`, so the line numbers below are valid at HEAD.
Also read: `Game/Combat/WeaponFeel.cs` (Tumble, bullet decals), `Game/Fx/EffectPool.cs`, `Sim/Story/M1Run.cs` (patrol top-up), `Sim/Police/CopBrain.cs` (cap), `SnowGame.ResetRun`.
Shadow compile on a `git archive HEAD` copy, with `Library` linked read-only: `ASMDEF PARITY: PASS`, `SHADOW COMPILE: PASS (Parity, Player, Editor, EditorScripts)`. I made no edits.

## Verdict: FAIL (1 S2, 2 S3, 2 S4)

What holds:
- **Per-life state is fresh.** Each spawn gets a new `CopAgent` and a new `CopRecord`, through `M1.AddCop` and then `Spawn`. That resets:
  - BrainState, AimT/FireT/MeleeT/ArrestT, `Reacquire = true`, Shooter;
  - the stuck watchdog (StuckT/strikes);
  - the awareness meter;
  - the agent's Tumbling/Fall/DownT/Flinch, and its nav path (`Path`, `PathOk`, `PathIdx`).

  "Outfit seen" lives in `PoliceState`/Known, not per cop, so nothing carries over there.
- **Tumble physics is undone on release.** Release (`CopDirector.cs:80-96`) does three things:
  - sets the Rigidbody kinematic and zeroes its velocities;
  - disables the tumble CapsuleCollider. Live cops have no collider by design: `WeaponFeel.cs:287` adds and enables it only for a tumble;
  - restores the layers per transform without allocating, so the `IgnoreRaycast` set by Tumble at `WeaponFeel.cs:284-285` is undone.

  Release also clears `aiming` and the rotation, and the light bar is built once per model (`:65`).
- **No double release, so no cop is shown twice.** The three release paths are `Clear` (`:111`), the cart-off at DownT > 10 (`:261`) and the Despawn intent (`:351`). Each removes the agent in the same statement. A Down cop never gets a Despawn intent; `CopBrain.Calm` returns earlier for Down. `Find` returns null for an agent already removed.
- **HitRegistry re-registration.** `Spawn` adds the hit target for the new id (`:142`), and `M1Run` re-adds every Sim cop each tick (`M1Run.cs` step 4). Ids are fresh per life (`World.AllocateId`), so no HP or stagger carries over.
- **New game and load.** `ResetRun` calls `Cops.Clear()` (release) before the Sim reset, then `SpawnPatrols`, which calls `Prewarm`. The pool root is outside `Dynamic`, so `WorldView.ResetRun` doesn't destroy pooled models. MoodDirector exists before the first `Prewarm`, so every model gets its light bar.

## Findings

| id | Sev | Where | Problem | Fix |
|---|---|---|---|---|
| F1 | S2 | `Sim/Story/M1Run.cs:256`, `:324-329`; `CopDirector.cs:74`, `:391-401` | **The patrol top-up ignores the cap, so the pool grows mid-chase.** `Patrols()` skips Down cops, so knocking out a patrol triggers `TopUpPatrol` at once, while the body still lies there for 10 s. At ★3 with 3 patrols and 6 backup cops, that makes 9 records; one KO makes 10. `TakeModel` then falls through to `MakeModel()`: `Person.Make` + `GetComponentsInChildren` + an `int[]`, Instantiate mid-chase, which is exactly what H3 removes. It also breaks GAME_PLAN 9.2's "9 total" (CopBrain now counts KO'd bodies, A1). | In `M1Run`, top up only while non-Raid records < `Brain.Tuning.CopCap`. Better: also defer patrol top-ups while `StarLevel > 0`, because GAME_PLAN 9.2 says backup returns the count to baseline after stars clear. Then `TakeModel`'s grow branch is truly rare; log once if it is hit. |
| F2 | S3 | `WeaponFeel.cs:257` + `EffectPool.cs:236-240`; `CopDirector.cs:80-96` | **Bullet holes come back on the next cop.** A shot that hits a tumbling cop parents its decal to `hit.rigidbody.transform`, which is the pooled model. Decals have an infinite life and only move when the pool recycles them, so the next patrol or backup that takes this model wears the old bullet holes. | In `Release`, send any EffectPool decals under the model back to the effects root. For example, add an `EffectPool.Reclaim(Transform under)` and call it before `SetActive(false)`. Or don't parent decals to cop rigidbodies at all. |
| F3 | S3 | `CopDirector.cs:84`; `WeaponFeel.cs:291-293` | **A reused tumbled model keeps an interpolated, kinematic Rigidbody**, and CopDirector moves it by writing `transform.position`/`rotation` every frame (`:301`, `:450`). With `RigidbodyInterpolation.Interpolate` left on, Unity can overwrite those transform writes with the body's interpolated pose. That shows as a cop lagging or snapping, only on models that tumbled in an earlier life, so it's hard to repro. | In `Release`, also set `rb.interpolation = RigidbodyInterpolation.None` and `rb.detectCollisions = false`. Tumble already sets Interpolate and non-kinematic again. Or `Object.Destroy(rb)` on release, since Tumble re-adds it; that is one destroy per KO, not per spawn. |
| F4 | S4 | `CopDirector.cs:47` | **`PoolCap = 9` duplicates `police.json force.copCap`.** If systems-designer changes copCap, the pool silently grows through `MakeModel` mid-game. | `Prewarm` to `Sim.M1.Brain.Tuning.CopCap` (keep 9 as the fallback when Brain is null). |
| F5 | S4 | `CopDirector.cs:135-139`, `:29` | **A spawn still allocates.** Each spawn creates a `CopAgent` plus its `List<Vector3>(16)` path, and the Sim side creates a `CopRecord`. This is small (about 3 objects per spawn, a few per minute), but the task bar was "no allocations per spawn". | Pool `CopAgent` next to the model and reset its fields in `Spawn`: Path.Clear(), PathIdx 0, PathOk false, HasIntent false, Tumbling false, Fall/DownT/Flinch 0, Aiming false. Leave the Sim `CopRecord` alone; it is saved state and is cheap. |

## Advisories (not this commit)
- **A1: load mid-chase drops the cops.** `SpawnPatrols` (`:116-123`) clears `Sim.Police.Cops` after `Sim.Load`. A save made at ★2 reloads with stars but no responders or brain states, until backup arrives. Either rebuild agents from the loaded records (`Spawn(pos, mode, rec.Id)` for each), or have the save policy refuse to save while wanted. The autosave waits for calm, so this is only an issue for a manual or dev save.
- **A2: limb pose isn't reset.** `Release` doesn't reset `Person` limb rotations or `phase`. The first `Animate` on reuse corrects them within a frame, so this is cosmetic.
