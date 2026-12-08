# unity-dots-specialist — Wave 1

**Summary**
- **Do not use Entities (ECS) for SNOW.** 30 NPCs at M1 and 100 pedestrians + 40 cars later are 10x below where DOTS pays off. One plain C# manager loop is enough. Burst jobs only if profiling asks for them (M3+).
- The real risk is **draw calls, not CPU logic**. Each NPC costs about 23-26 draws per pass (about 50 with shadows) because the body uses 12 materials. 30 NPCs ≈ 1,500 draws. 100 peds + 40 cars + town could reach 4,000+.
- Fixes in order: shadow and lane-dash cleanup and pooling (M1). Then merge NPC materials into one outfit shader, distance-tiered animation and AI, and GPU Resident Drawer (M2-M3). All numbers below are **estimates and need Unity Profiler and Frame Debugger checks**.

## What a person costs today (read from code)

| Item | Value | Source |
|---|---|---|
| Transforms per NPC | ~25-30 (root, body, 4 limbs, head, 3 art holders + model roots, 6 parts + 6 `_LOD1` twins, hat + LOD1, gear) | Person.cs:89-131, SnowArt.cs:50-73 |
| Renderers per NPC | 14 body/hat (7 LOD0 + 7 LOD1), +2-4 for cop gear | Person.cs:103-128 |
| Materials on the body | 12: shirt, pants, skin, hair, shoe, sole, lace, white, ink, lip, belt, buckle | characters.py:29-32 |
| Submeshes (= draws) per NPC per pass | Torso 4 + Head 5 + Legs 4+4 + Arms 2+2 = **21**, hat 1-3, gear 0-2 → **~23-26** | characters.py:40-97 |
| Shadow casting | On for every part, including LOD1 and face details | SnowArt.cs:68, Shapes.cs:74 |
| Tris per NPC | 9,000 LOD0 / 3,900 LOD1, no LOD2 | art-bible §6, characters.py:11-13 |
| LOD1 switch | Screen height 0.25 → ~7.6 m × lodBias (Ultra = 2 → ~15 m; Medium = 0.7 → ~5 m). Cull at 0.01 → ~380 m on Ultra | SnowArt.cs:110, QualitySettings |
| `Animate()` | 5 `Quaternion.Euler` + 6 local transform writes each frame | Person.cs:151-160 |
| Cop step | 2-4 `CheckCapsule` + 0-2 `Linecast` per frame, string mode compares | SnowGame.Play.cs:582-626 |

Good news: `Person` has no `Update()`. `SnowGame.UpdateCops` already drives every body from one loop, and materials are shared per colour, so the SRP Batcher (on, `SnowURP.asset:72`) works. The limbs are rigid (no skinning), so the bodies can also be instanced by GPU Resident Drawer.

## Estimates (IL2CPP release, 1660-class PC with a ~6-core CPU; all need profiling)

**CPU per NPC per frame**

| Work | Cost | Notes |
|---|---|---|
| `Animate` + transform propagation to ~14 renderers | 4-7 µs | LOD1 twins move too, even while hidden |
| Movement with 2-4 physics capsule checks | 4-12 µs | Today's cop mover |
| Sight `Linecast` | 1-3 µs | Per check |
| AI decision (state machine) | 1-3 µs | If run every frame |
| **Total, full rate** | **10-25 µs** | |

| Scenario | Logic CPU | Draws (with shadows) | GPU tris |
|---|---|---|---|
| M1: 30 NPCs, all full rate | 0.3-0.75 ms | ~1,500 NPC + ~1,000-1,300 town | ~0.4 M |
| Later: 100 peds + 40 cars, no changes | 2-3.5 ms | 4,000-5,000 | ~0.9 M |
| Later, with the plan below | 0.6-1.2 ms | 1,200-1,800 | ~0.7 M |

At about 1-1.5 µs of render-thread time per SRP-Batcher draw, 4,000+ draws costs **5-8 ms** of a 16.6 ms frame. That is the bottleneck. GPU triangles stay well under the 1.5 M frame budget.

**Budget to hold (proposed):** crowd + traffic logic ≤ 1.5 ms on the main thread, ≤ 2,000 draws visible (shadow pass included), 0 GC alloc per frame in play.

## Recommendations

### M1 (cheap, do now)
1. **Keep a single manager loop.** Put civilians in the same pattern as cops: a `Crowd` module holds a `List<Agent>` of plain C# objects, and one `Tick(dt)` drives them all. No per-NPC MonoBehaviour `Update`. Use enums instead of `mode` strings and `sqrMagnitude` instead of `Vector3.Distance`.
2. **Pool people.** Pre-build ~40 bodies at load. A recolour swaps the cached `sharedMaterial` per SNX slot. Today a spawn means 3 `Instantiate`s, ~30 GameObjects and several `GetComponentsInChildren` allocations: estimated 0.3-1 ms each, so a backup wave of 4 cops makes a visible hitch. Also pool `Puff` spheres and `Tracer` lines.
3. **Shadows.** Turn shadow casting off for LOD1 renderers, hats, gear and flat ground items. For distant NPCs, consider one torso-only caster. This saves ~30-40% of NPC shadow draws.
4. **Combine the code-built town once after `Town.Build`.** The ~230 lane dashes are separate renderers that cast shadows. Merge them into one mesh with `Mesh.CombineMeshes`, or call `StaticBatchingUtility.Combine(town.root)` on the non-moving parts. Leave out palm crowns (sway), water (bobs) and cars (will drive). Note that the FBX imports have `isReadable: 0`, so the Blender buildings can't be static-batched at runtime unless Read/Write is turned on. Let SRP Batcher/GRD handle them.
5. **Animation culling.** Skip `Animate` when the body is off-screen. Test against camera frustum planes, computed once per frame, or use `isVisible` on the torso renderer.

### M2 (crowds arrive)
6. **One outfit shader:** the biggest win, together with the unity-shader-specialist and technical-artist. Bake the fixed colours into vertex colour or a small palette texture. Store a slot ID per vertex. Feed the 5 SNX colours (shirt/pants/skin/hair/hat) as material properties, with one cached material per outfit. Each part becomes 1 submesh, so an NPC drops from ~25 to **~7-8 draws per pass**. Keep it SRP-Batcher compatible: no `MaterialPropertyBlock`. This also brings the body under the art bible's 8-material cap.
7. **Distance tiers**, updated with staggered indices:

| Tier | Distance | AI think | Move | Animate | Shadows |
|---|---|---|---|---|---|
| Near | < 20 m | 10 Hz | every frame | every frame | on |
| Mid | 20-50 m | 4 Hz | every frame | every 2nd frame | torso only |
| Far | 50-90 m | 1 Hz | every frame, on rails | frozen pose | off |
| Gone | > 90 m or no view | simulated as data only | — | despawn to pool | — |

8. **Add LOD2** (900 tris, per the art bible) and cull crowds at ~90 m with a third `LOD` entry.
9. **Pedestrians move on the sidewalk graph** without per-agent physics queries. Use a 4 m spatial-hash grid for avoidance and "who saw that crime". Cops and story NPCs keep NavMesh (see ai-programmer). 100 NavMeshAgents is fine (~10-20 µs each, estimate). Rails are cheaper for background crowds.

### M3 (traffic)
10. **Cars are kinematic on lane splines** with follow distance and stop at junctions. Only a car the player hits or steals becomes a `Rigidbody`. ~13 draws per pass today (Body + 4 wheels, ~6 materials); merge wheels into one mesh at LOD1+. The car is built at 15,000 tris against a 9,000 budget (props.py:312).
11. **GPU Resident Drawer** (`SnowURP.asset:86` is off; it needs Forward+, and the renderer is Forward). Try it once crowds exist. It should instance the repeated NPC parts, cars, palms and lamps. Keep it only if Frame Debugger + Profiler show a gain. It does not batch statically batched renderers, so pick one per object group.
12. **Burst jobs (no Entities)**, only if profiling shows crowd logic > 1.5 ms: batch sight checks with `RaycastCommand.ScheduleBatch`, and move/avoid with an `IJobParallelFor` over `NativeArray<float3>`, then write back via `TransformAccessArray`. API not checked against the Unity 6.6 reference docs; mark unverified.

### When to move to Entities
Only if the design ever needs **500+ simulated agents at once** (for example a citywide 5-star riot). Even then, only that crowd would move to Entities Graphics. Entities would mean rewriting bodies, physics (Unity Physics), NavMesh use and save for a ~0.5-1.5 ms gain at our counts. **Not planned for M1-M6.**

## Findings

ID | Severity | File:line | Steps | Impact | Suggested fix
---|---|---|---|---|---
DOTS-01 | Medium | Town.cs:107-112, Shapes.cs:74 | Frame Debugger in town | ~230 dash renderers, each casting shadows, ≈ 460 draws for 2 cm stripes | One combined mesh, shadows off
DOTS-02 | Medium | characters.py:29-97 | Count submeshes on Char_Base | 12 materials → ~21 draws/NPC/pass (bible cap is 8) | Outfit shader (rec. 6)
DOTS-03 | Medium | SnowGame.Play.cs:549, 588 | Trigger backup or a raid | Instantiate/Destroy per cop → GC + frame spike (needs Unity test) | Pool bodies
DOTS-04 | Low | SnowArt.cs:68, Person.cs:129 | Inspect any NPC | Every part, LOD1 and face casts shadows; the comment says face parts don't, but no code does that | Shadows off on LOD1/hat/gear
DOTS-05 | Low | SnowArt.cs:110 | Lower quality level | LOD1 at ~5 m on Medium, no LOD2, cull ~380 m on Ultra | Distance-tuned LODs + LOD2
DOTS-06 | Low | SnowGame.Play.cs:507-515, 498-505 | Firefight | `Puff`/`Tracer` create GameObjects per hit | Pool or ParticleSystem

## Open questions
1. What is the peak number of people **visible at once** (not alive) at stars 4-5 and in the casino? That sets whether rec. 11 is needed.
2. Will pedestrians need ragdoll/knockdown physics, or is the scripted "tumble" enough? Ragdolls change pooling and LOD.
3. Is the cost of the outfit shader (rec. 6), which touches every character FBX, acceptable at M2?

## Depends on
ai-programmer (NavMesh vs rails split), unity-shader-specialist / technical-artist (outfit shader, LOD2), performance-analyst (profiling captures to confirm every estimate here), unity-specialist (Forward+/GRD decision), world-builder (crowd density per district).
