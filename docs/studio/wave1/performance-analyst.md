# performance-analyst — Wave 1

**Summary**
- I audited by reading code only; nothing was profiled. **Every number below is an estimate and needs a Unity test.** I expect the prototype to stay under 60 fps budget on a GTX 1660 at today's scale. The risks grow with M1 (3-star chases, more cops, a new HUD).
- The biggest CPU waste is per-frame garbage. `Jobs()`, `LookTarget()`, `benchKey` and the IMGUI HUD together allocate an estimated 10-20 KB per frame, which means a GC every few seconds. The biggest render cost is ~1,000+ unbatched, all-shadow-casting town renderers.
- Art is mostly in budget: characters and buildings follow the art bible. `props.py` tri caps break art bible section 6 for 6 of 10 props, and no asset has an LOD2.

## Frame budget (proposed, 16.6 ms at 1080p, GTX 1660-class; technical-director to approve)

| Category | Budget | Est. now (9 cops, chase) | Status |
|---|---|---|---|
| Gameplay scripts (SnowGame Update) | 2.0 ms | 0.3-0.6 ms | OK (est.) |
| AI / cop sight + movement | 1.0 ms | 0.1-0.3 ms | OK, scales with cop count |
| Physics (shells, mags, tumbles) | 1.0 ms | 0.1-0.4 ms | OK |
| UI (IMGUI OnGUI) | 1.0 ms | 0.5-1.5 ms | AT RISK |
| Render thread / CPU submit | 5.0 ms | 3-6 ms | AT RISK |
| GPU | 12.0 ms | 6-10 ms | OK (est.) |
| GC Alloc per frame | 0-1 KB | 10-20 KB | OVER |
| Visible tris (bible: ≤ 1.5 M) | 1.5 M | 0.6-0.9 M main view | OK (est.) |

## Top-10 hot list

| # | File:line | What | Est. cost | Fix | Owner |
|---|---|---|---|---|---|
| 1 | SnowGame.cs:360-389 (called at SnowGame.cs:483, Hud.cs:92, Hud.cs:268, Play.cs:121) | `Jobs()` builds a new List, ~6 `Job` objects and ~10 concatenated strings (`Money()` → `ToString("N0")`, `Fmt`). `ActiveTarget()` calls it 3-5× per frame (OnGUI runs ≥2×) | 5-10 KB/frame, 0.05-0.15 ms | Build once per frame into a reused list; rebuild strings only when the inputs change; HUD reads the cache | gameplay-programmer |
| 2 | SnowGame.cs:219-220 (called at Play.cs:161, Hud.cs:97) | `LookTarget()` copies `spots` into a new List and does `new Spot` per order, ~3× per frame | ~1 KB/frame | Loop `spots` and then `orders` in place; cache the result per frame | gameplay-programmer |
| 3 | SnowGame.cs:504-506 | `benchKey` concat + `ConvertAll` + `ToArray` + `string.Join` + `new[]{"motel","garage"}` every frame | 0.5-1 KB/frame | Keep an `int stashVersion` that you bump on any stash change | gameplay-programmer |
| 4 | SnowGame.Hud.cs:17 onward (~22 concat sites) | IMGUI HUD: Layout + Repaint passes, string building, ~80-120 IMGUI draws | 2-5 KB/frame, 0.5-1.5 ms | M1 new HUD in UI Toolkit or uGUI, with text set only on value change; no `OnGUI` in shipping | ui-programmer |
| 5 | Play.cs:498-515, Feel.cs:85-97, Feel.cs:182-220 | Each player shot creates ~10-12 GameObjects (tracer + LineRenderer, shell + Rigidbody + collider, 6-8 puff spheres, decal) and destroys them within 0.35-6 s; each cop shot adds a tracer | 3-star firefight: 15-30 Instantiate/Destroy per s, 0.02-0.1 ms each + GC + spikes | Pool tracers, shells and decals (decals already cap at 60: recycle instead of Destroy); replace puffs with one ParticleSystem and `Emit()` | gameplay-programmer + technical-artist |
| 6 | Shapes.cs:74; Town.cs:105-112 | Every code-built renderer casts shadows, including ~210 lane dashes (each its own GameObject), roads, sidewalks and sand | +200-400 shadow-pass draws | Shadows off for flat ground; merge dashes into one mesh per road | technical-artist |
| 7 | Town.cs:79-148, SnowArt.cs:50-73 | Town is built at runtime and nothing is static: no static batching; buildings have 7-8 materials (submeshes) each; GPU Resident Drawer is off (SnowURP.asset:86) | ~1,000-1,500 batches main + shadow; 2-4 ms render-thread time | After `Build`, call `StaticBatchingUtility.Combine(town.root)`; or turn on GPU Resident Drawer (needs Forward+); longer term, one palette-texture material | technical-artist + engine-programmer |
| 8 | Tools/Blender/props.py:310-316 | Tri caps over art bible section 6: Car 15k (bible 9k), Palm 8k (2.5k), VendingMachine 6k (3k), SixPack 4k (1.5k), Trash 3k (1.5k), Hydrant 3k (1.5k). Only 3 props get an LOD1; nothing gets an LOD2 (SnowArt.cs:110 builds 2 levels) | Palms alone are up to 17 × 8k = 136k tris; shadow pass doubles it | Lower the caps to the bible; add LOD1/LOD2 for every prop and character; a third LOD in `BuildLods` | technical-artist |
| 9 | Person.cs:89-131; Play.cs:551, Play.cs:363-365 | Each NPC = 3 `SnowArt.Spawn` calls (body, hat, gear) → 3 LODGroups, ~8-10 renderers, ~12 material slots (~15-20 draws + shadows). Backup cops spawn mid-chase | 15 NPCs ≈ 300 main + 300 shadow draws; 1-3 ms hitch per spawn | Pre-spawn a cop pool (copMax) at load and reuse it; shadows off on face parts and LOD1 (Person.cs:129 has the comment but no code); later merge parts per material | gameplay-programmer + technical-artist |
| 10 | Play.cs:318-321, 573-575, 602, 620-621 | `CopSees` runs up to 3× per cop per frame (each one is a Linecast), plus `LineBlocked`, plus 4 `CheckCapsule` move tests. Mode is a string compare | 9 cops ≈ 45 linecasts + 36 overlaps ≈ 0.1-0.3 ms; 25 cops at 3 stars ≈ 0.5-1 ms | Compute sight once per cop per frame and cache it; time-slice to 10 Hz round-robin; enum modes; NavMesh agents replace the capsule probing | ai-programmer |

**Minor (not top 10):** `UpdateBenches` (SnowGame.cs:509-520) destroys and respawns up to 8 six-packs on every stash change (est. 0.5-2 ms hitch while packing), so update only the changed slot. `Shapes.Mat` and `RoundedBoxMesh` build key strings with float `ToString` on every call (Shapes.cs:35, 297), which costs a few hundred bytes per puff or decal; cache the material in the pool. `Person.Animate` is cheap (4 rotations per NPC, <0.05 ms for 15). Material creation is cached correctly in `Shapes.Mat`/`SnowArt.Remap`; I found no per-frame `new Material`.

## Bugs

ID | Severity | File:line | Steps | Impact | Suggested fix
---|---|---|---|---|---
PERF-01 | Medium | SnowGame.cs:483, Hud.cs:92 | Play for 60 s; Profiler → GC Alloc column | Est. 10-20 KB/frame → GC hitch every few s | Items 1-3
PERF-02 | Medium | Tools/Blender/props.py:310 | Read PROPS caps vs art-bible §6 | 6 props may export over budget | Fix caps, re-export, keep the printed report
PERF-03 | Low | SnowArt.cs:110 | Inspect any LODGroup | No LOD2 / cull tier; LOD1 switch at 25 % screen height ≈ 7 m for an NPC (bible says 15 m) | 3 LODs, thresholds from the bible distances
PERF-04 | Low | Play.cs:363-365, 551 | Shoot a cop at 2 stars; watch Profiler for a spike when backup spawns | Hitch mid-chase | Cop pool

## Tri check vs art bible §6 (from script caps; no tri report is saved, so the actual counts need a Blender re-run)

| Asset | Script cap | Bible LOD0 | Status |
|---|---|---|---|
| Char body (characters.py:11) | 7,000 / LOD1 3,000 | 7,000 / 3,000 | OK, no LOD2 |
| Hat / Gear | 1,200 / 1,000 | 1,200 / 1,000 | OK |
| Building (buildings.py:12) | 19,500 + LOD1 30% | 20,000 / 6,000 | OK, no LOD2 |
| FP pistol hands | 2 × 2,600 + gun | 18,000 | Likely OK; needs count |
| Car / Palm / Vending / SixPack / Trash / Hydrant | 15k / 8k / 6k / 4k / 3k / 3k | 9k / 2.5k / 3k / 1.5k / 1.5k / 1.5k | OVER |

Estimated chase scene: 11 buildings ≈ 215k, 17 palms ≈ 136k, 6 cars ≈ 90k, 20 lamps ≈ 60k, 15 NPCs ≈ 135k, about 0.6-0.7 M before culling and shadows. That is under the 1.5 M cap, but only because the town is small.

## M1 perf test (James runs this in Unity)

**Setup:** Windows standalone **Development Build** with "Autoconnect Profiler" on. Run at 1920×1080 fullscreen, quality "Ultra" (current default). Turn VSync off for the test (Ultra has vSyncCount 1) so frame time isn't capped. Close the editor's Game view. Do one quick pass in the Editor as well, with the **Stats** window on, for batches and tris.

**Scenes (60 s each, 3 runs, take the median):**
1. **Quiet walk:** from the motel to the park and back at noon, no stars.
2. **3-star chase:** reach 3 stars (debug key from gameplay-programmer, or shoot at a cop), then sprint from the police station through downtown to the pier with every cop on you and backup spawning. Fire 3 full mags along the way.
3. **Packing:** hold F at the bench until 8 packs are done (catches the bench-rebuild hitch).

**Capture:** Profiler, 600 frames per scene. Record: CPU main thread ms, render thread ms, GPU ms (GPU module), GC Alloc per frame (Hierarchy sorted by GC Alloc), GC.Collect count, Physics ms. From Stats: Batches, SetPass, Tris, Shadow casters. From Memory Profiler: total committed.

**Pass thresholds (GTX 1660-class, 1080p):**

| Metric | Pass |
|---|---|
| Average frame time | ≤ 16.6 ms (60 fps) in all 3 scenes |
| 1 % low | ≥ 45 fps (≤ 22 ms) |
| Single spike | none > 33 ms after load |
| CPU main thread | ≤ 10 ms avg |
| GPU | ≤ 12 ms avg |
| GC Alloc in Play | ≤ 1 KB/frame avg; 0 GC.Collect in 60 s quiet walk |
| Script time (SnowGame.Update + UI) | ≤ 2 ms |
| Batches / SetPass (Stats) | ≤ 1,500 / ≤ 150 |
| Tris (Stats, main view) | ≤ 1.5 M |
| Memory total | ≤ 1.5 GB |
| Start → playable | ≤ 10 s (vision: opening playable within 60 s) |

If James's GPU isn't a 1660-class card, multiply GPU ms by the ratio of the two cards' benchmark scores, or borrow one. Treat that conversion as a rough guide only.

## Open questions
1. What GPU and CPU does James test on? If it isn't 1660-class, can we get a reference PC?
2. Will M1 move to GPU Resident Drawer / Forward+ (it needs the URP renderer changed), or stay on static batching?
3. What cop cap does M1 have at 3 stars, including roadblock units? This sets the AI budget.

## Depends on
technical-director (approve budgets), gameplay-programmer (items 1-3, 5, 9; debug star key), ui-programmer (item 4, new HUD), ai-programmer (item 10, NavMesh), technical-artist (items 6-8, LOD2, tri report saved on every export), devops-engineer (dev build with Profiler for James).
