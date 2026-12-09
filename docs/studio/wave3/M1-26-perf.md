# M1-26: performance report for M1 (static and Sim-side)

Branch `feat/empire-m1` at HEAD `79faacc`. Target: GTX 1660, 1920x1080, 60 fps (16.6 ms per frame).

**What this report is, and what it is not.** The Unity editor was open, so nothing here was profiled in Unity. **This report claims no fps, frame time, batch count or GPU number.** Two kinds of evidence back it:
1. **Measured (Sim only):** a timing harness over the headless M1 bot, run from a `git archive HEAD` copy on .NET 8. It measures `M1Run.Tick` and the per-frame presenter path.
2. **Static:** reading every `Game/*` MonoBehaviour, plus `Shapes`, `SnowArt`, `Person`, `Town`, `Sfx`, the URP asset and the quality settings.

Every Unity-side cost below is an estimate. The section at the end, "James: measure in Unity", says how to replace each estimate with a real number.

## 1. Sim tick cost (measured)

Harness: a copy of `tests/Snow.Sim.Runner/M1Bot.cs` with a `Stopwatch` and `GC.GetAllocatedBytesForCurrentThread()` around `Run.Tick(input, _events)` only. The bot's own decision code is not counted. Before timing, one 5-minute seed runs as a JIT warm-up and is thrown away. Release build, .NET 8 CoreCLR, on the dev PC (not the target PC).

| Run | Ticks | p50 | p90 | p99 | p99.9 | max | Alloc per tick |
|---|---|---|---|---|---|---|---|
| 10 seeds, 45-min cap (all 10 reached the stage-2 gate) | 260,089 | **0.0021 ms** | 0.0035 ms | **0.0054 ms** | 0.013 ms | 2.6 ms (one-off) | mean 0.7 B, p50 0 B, p99 40 B, max 1,048 B; 2 gen0 GCs in the whole run |
| 3 seeds, with the presenter hook (below) | 66,632 | 0.0024 ms | 0.0036 ms | 0.0050 ms | 0.022 ms | 1.4 ms (one-off) | same |

**Presenter path per render frame** (measured on 1 tick in 20, n = 3,332): `M1Run.BuildJobs` + `JobBoard.ActiveTarget` + `SaveGate.Check` + `PhoneReadMarks.Prune` + `HudSnapshotBuilder.Build`, which `HudPresenter.RefreshJobs` runs every Play frame. Result: p50 0.0011 ms, p99 0.0047 ms. Allocation: p50 and p99 0 B, mean 20 B, max 32 KB once (a list growing on first use).

How to read this:
- At 20 Hz with 60 fps, a frame runs 0 or 1 Sim ticks (the clamp allows up to 1 per 0.05 s frame). That puts the Sim near **0.005 ms of the 16.6 ms frame at p99**. Even if Unity's Mono JIT is 5-10x slower than CoreCLR, the Sim stays under 0.1 ms. **The Sim is not a performance risk for M1.**
- The one-off 1.4-2.6 ms maximum shows up once per run, at a rare event. It could be a GC, a day rollover, or first use of a code path. In Unity, check it as a spike in the Profiler (scene B).
- **Caveat:** the bot plays to win and dodges cops, so it rarely holds 3 stars with the full 9-cop cap (`CopBrain.cs:119`). Tick cost grows with cop count. The 3-star chase capture (scene B) is the real test.
- The Game side of each tick is `CopDirector.FillPerception` (`CopDirector.cs:128-139`): 1 `Physics.Linecast` per cop, plus 1 `RaycastNonAlloc` per cop when the line is blocked. With 9 cops at 20 Hz that is at most 360 queries a second, which is negligible.

## 2. Frame budget (proposed; all estimates; technical-director owns the budgets)

| Category | Budget | Estimate (3-star chase, 9 cops) | Status |
|---|---|---|---|
| Sim (`M1Run.Tick` + presenter) | 0.5 ms | ~0.01 ms (measured on CoreCLR; Mono maybe 5x) | OK |
| Game scripts (SnowGame.Update, cops, street, feel, audio) | 2.0 ms | 0.3-0.8 ms | OK (est.) |
| UI (UI Toolkit HUD + leftover IMGUI) | 1.0 ms | 0.2-0.6 ms | OK (est.) |
| Physics (shells, mags, tumbles, capsule probes) | 1.0 ms | 0.1-0.5 ms | OK (est.) |
| Render thread / CPU submit | 5.0 ms | 3-6 ms | **AT RISK** (H1) |
| GPU | 12.0 ms | 5-10 ms | OK (est.) |
| GC alloc per frame | ≤ 1 KB | ~0 B walking; several KB in a firefight | **AT RISK** (H2) |
| Spikes | none > 33 ms | backup cop spawn, bench rebuild | **AT RISK** (H3, M5) |

## 3. Since Wave 1 (`docs/studio/wave1/performance-analyst.md`)

**Fixed:**
- #1 `Jobs()` garbage: `BuildJobs` is pooled; measured at 0 B per frame at p99.
- #2 `LookTarget`: `InteractionSystem.cs:44-62` uses index and struct-enumerator loops with cached drop spots.
- #3 `benchKey`: it is now an int hash (`WorldView.cs:260-271`).
- #4 IMGUI HUD: the UI Toolkit `HudView` compares values before every set, and IMGUI only remains in a few places (M1).
- #10 Cop sight: computed once per cop per 20 Hz tick in `FillPerception`.
- #8 Prop tri caps (M1-20).

**Still open:**
- #5 Shot effects are not pooled (now H2).
- #6 and #7 Town shadows and batching (now H1).
- #9 / PERF-04 Cop spawns are not pooled (now H3).
- Minor: bench rebuild (now M5).

## 4. Risks, ranked

Owners follow `docs/ARCHITECTURE.md` §9. Rows marked "unlisted" are files missing from §9; lead-programmer assigns them.

### High

| # | File:line | What | Est. impact | Fix | Owner |
|---|---|---|---|---|---|
| H1 | `Shapes.cs:68-76` (every code-built renderer: `ShadowCastingMode.On`), `Town.cs:99-115` (kerbs, roads, ~200 separate lane-dash GameObjects), `Town.cs:82-160` (whole town built at runtime), `SnowArt.cs:55-78` (FBX instances), `SnowURP.asset:86` (`m_GPUResidentDrawerMode: 0`), `SnowURP_Renderer.asset:49` (`m_RenderingMode: 0`, Forward) | Nothing is batched. No `StaticBatchingUtility`, no GPU instancing, no `MaterialPropertyBlock` anywhere in Scripts (checked with grep). Materials are shared (cached by key in `Shapes.Mat`/`Unlit` and `SnowArt.SlotMat`), so the SRP Batcher (`SnowURP.asset:72`, on) cuts SetPass cost, but **draw calls stay one per renderer per submesh per pass**. Flat ground and lane dashes are drawn again in the shadow pass. | Estimated 1,000-1,500 draws (main + shadow), 2-4 ms of render-thread time. Biggest render risk. | (1) Turn shadows off for flat or ground-hugging parts: kerbs, roads, dashes, park lawn, sand, water. (2) Merge lane dashes into one mesh per road, or bake them into a road texture. (3) After `Town.Build`, call `StaticBatchingUtility.Combine(town.root)`. Keep moving parts out of it: palm `crown sway` pivots, `town.water`, doors. (4) Alternative to (3): GPU Resident Drawer, which needs the renderer switched to Forward+ and BatchRendererGroup variants kept. Decide after Profiler numbers. | technical-artist (`Shapes`, `SnowArt`), engine-programmer (`Town.cs`), lead-programmer (renderer and URP asset settings) |
| H2 | `Combat/CombatFx.cs:26-34` (`new GameObject` + `LineRenderer` per tracer, for player and cop shots), `CombatFx.cs:37-45` (`Puff`: a new sphere GameObject per particle), `CombatFx.cs:62` (`Destroy`), `Combat/WeaponFeel.cs:220-231` (8 puffs + bullet-hole GameObject per world hit; decals over 60 are destroyed, not recycled), `WeaponFeel.cs:281-293` (`EjectShell`: new GameObject + CapsuleCollider + Rigidbody per shot), `WeaponFeel.cs:296-322` (`DropMag`: `Instantiate`), `Shapes.cs:33` (each `Mat()` call builds a key string from 3 floats) | A 3-star firefight creates and destroys about 10-12 GameObjects per player shot and 1 per cop shot, with `AddComponent`, `GetComponent` and string keys each time. `Game/Fx/EffectPool.cs` is in the §9 table but does not exist. | Estimated 15-30 create/destroy calls per second in a fight. Each one allocates (~0.5-2 KB of GC per shot), plus Destroy-time spikes. GC.Collect hitches land on the 1% low frames. | Add `EffectPool`: pre-warm about 32 tracers (LineRenderer), 16 shells (Rigidbody set kinematic when parked), 60 decals (recycle the oldest), 2 mags. Replace puffs with one `ParticleSystem` and `Emit(n)`. Look up materials once and store them in the pool, never `Shapes.Mat(...)` per shot. | engine-programmer (`EffectPool.cs`), gameplay-programmer (`CombatFx`, `WeaponFeel` callers) |
| H3 | `Police/CopDirector.cs:77` (`Person.Make` per spawned cop), `CopDirector.cs:318-336` (`SpawnBackupAt`, `TopUpPatrol` mid-chase), `CopDirector.cs:200` and `:290` (`Object.Destroy` on despawn), `Person.cs:117-124` and `SnowArt.cs:55-78` (each Person = 3 `SnowArt.Spawn` = `Instantiate` + 5 `GetComponentsInChildren` + material remap + `LODGroup`) | Pedestrians are pooled (`StreetController.cs:62-66`). Cops are not, and backup arrives exactly when the frame is busiest (2-3 stars). The tumble path also adds a Collider and Rigidbody at runtime (`WeaponFeel.cs:255-266`). | Estimated 1-3 ms hitch per backup spawn, plus GC from the Person build. | Pre-build `CopCap` (9) cop Persons at load. On spawn, teleport and activate one. On despawn, deactivate it and reset its pose (remove or park the tumble Rigidbody). | ai-programmer (`CopDirector`), technical-artist (`Person` reset API) |

### Medium

| # | File:line | What | Est. impact | Fix | Owner |
|---|---|---|---|---|---|
| M1 | `SnowGame.cs:105` (`OnGUI` always defined), `World/TalkController.cs:89-115`, `UI/ArrestRing.cs:17-37`, `Debug/DevPanel.cs:204-210` | IMGUI still runs every frame. Because `SnowGame` declares `OnGUI`, Unity sends Layout and Repaint events even when `HudOwner.DrawImgui` is false. The same goes for `DevPanel` in dev and editor builds while the panel is closed. `TalkController.Draw` allocates on every Repaint while a talk is open: `"name." + _c.Speaker` (`:100`) and 1-2 `Loc.Format` calls (`:104`, `:111`, `:114`), plus GUIStyle text layout. `ArrestRing` draws up to `Ticks` `DrawTexture` calls on Repaint only and does not allocate. | Estimated 0.05-0.3 ms per frame, plus ~0.3-1 KB per frame while talking. | Move the talk box and arrest ring into UI Toolkit (`HudView` already pools labels and icons). Format talk strings once per line change. Once M1-17 signs off, delete `SnowGame.OnGUI`. In `DevPanel`, put `OnGUI` on a child component that is only enabled while the panel is open (keep `Update` for the F1 key), or set `useGUILayout = false` while closed. | unity-specialist (`SnowGame.cs`), tools-programmer (`DevPanel`), lead-programmer to assign `TalkController.cs` and `ArrestRing.cs` (unlisted; ui-programmer or unity-ui-specialist fits) |
| M2 | `ProjectSettings/QualitySettings.asset:51-316` (all 6 levels point at the same pipeline asset), `SnowURP.asset:46-58` | Every quality level uses one URP asset: 2048 shadow map, 1 cascade, 50 m shadow distance, HDR on. Choosing Low or Medium in Settings does not cut GPU cost (only `shadows`/`vSyncCount` differ, and URP ignores the built-in `shadows` field). | No scaling lever if the 1660 misses the target. | Add 2-3 URP assets (High = current; Medium = 1024 shadows, 35 m, bloom off; Low = no main-light shadows, render scale 0.85) and assign them per quality level. | lead-programmer (ProjectSettings, URP asset), unity-shader-specialist (Rendering) |
| M3 | `World/WorldView.cs:49-51` (sun `LightShadows.Soft`) vs `SnowURP.asset:66` (`m_SoftShadowsSupported: 0`) | The sun asks for soft shadows, but the URP asset gives hard ones. That costs nothing, but what you see in the editor may not match the art direction. Shadow cost is driven by caster count (H1), not by the filter. | GPU cost depends on caster count (see H1). | Decide hard or soft on purpose. If soft is wanted, measure its GPU cost on the 1660 first. | unity-shader-specialist |
| M4 | `Police/CopDirector.cs:350-356` (`NavMesh.CalculatePath` whenever the goal moves more than 1 m), `CopDirector.cs:372-374` (up to 3 `Physics.CheckCapsule` per cop per frame), `GameContext.cs:54-58` | There are no NavMeshAgents (count: 0). Cops path with `CalculatePath` plus capsule probes. A chasing cop's goal follows the player, so a sprinting player (7.5 m/s) can trigger about 7 repaths per second per cop. With 9 cops that is about 60 synchronous `CalculatePath` calls per second and up to 27 capsule checks per frame. | Estimated 0.1-0.5 ms per frame at 3 stars (small mesh). Scales with cop count. | If the Profiler shows it: repath only when the goal leaves a 3 m radius or every 0.25 s, staggered per cop (round-robin), and drop the third probe. | ai-programmer |
| M5 | `World/WorldView.cs:274-289` (`UpdateBenches`) | On any stash change, all the six-pack props are destroyed and rebuilt: up to 8 `Town.SixPack` plus an RBox, each made of several GameObjects. This was a Wave 1 minor item and is still open. | Estimated 0.5-2 ms hitch per packed pack. | Keep 8 pack slots alive and toggle or recolour only the slot that changed. | gameplay-programmer |

### Low

| # | File:line | What | Fix | Owner |
|---|---|---|---|---|
| L1 | `UI/Views/HudView.cs:364-365`, `:380-385` (`Place` sets left/top/width/height) | The hit-marker animation changes layout properties, so each hit frame dirties UI Toolkit layout. The rest of `HudView` only touches translate, opacity and class (repaint only) and compares before every set: `ViewKit.cs:51-80`, `SetText` (`:59`), cached formatted strings for clock, known and clean, and keyed captions and notes. **The UI Toolkit rebuild rate is low:** layout runs only when text or display changes. | Animate the hit arms with `style.translate`/`style.scale` and fixed sizes from USS. | unity-ui-specialist |
| L2 | `Fx/MoodDirector.cs:170-189` | Sun colour and intensity, 3 ambient colours, fog colour and camera background are written every frame without a compare. The 4 global Volumes use `SetWeight` with compare (`:135`). `SirenRig` is clean: 1 pooled point light with no shadows, disabled at weight 0, emission set only on change (`SirenRig.cs:72-88`). | Compare before set, or skip while the weights are steady. | unity-shader-specialist (MoodDirector; `SirenRig.cs` is unlisted, same owner suggested) |
| L3 | Lights: sun (shadowed) + siren point (`SirenRig.cs:38`) + muzzle point (`WeaponFeel.cs:97`) + Room 7 point (`SnowArt.cs:283`) + Lefty lamp point (`SnowArt.cs:345`). None of the points cast shadows (`m_AdditionalLightShadowsSupported: 0`). Per-object limit is 4 (`SnowURP.asset:48`). | Fine for Forward. Check in the Frame Debugger that the Room 7 and Lefty lights are disabled when the player is far away or outdoors. Otherwise every object near them pays for extra per-pixel lights. | technical-artist |
| L4 | `Sfx.cs:849-863` (`HookLimiter`: `FindObjectsByType<AudioListener>` once a second), `Audio/MusicDirector.cs:132-160` (sets 9 stem volumes and LP cutoffs every frame) | The Find call allocates an array and walks the scene once a second; this shows up as a small GC tick. | Cache the listener and re-scan only on scene or camera change. Compare before setting `cutoffFrequency`. | sound-designer |
| L5 | `Person.cs:302-311` (`Animate`), `WorldView.cs:230-231` (palm sway, water bob) | Cheap transform writes: about 5 per NPC, about 17 palms. | None now. | — |

## 5. Things checked and found clean

- No LINQ in any `Game/*` Update path. The only `.Select(` hits are `cb.Select(k)` and `Board.Select` (game methods), and `SnowArt.cs:157` `ToArray` runs at build time only.
- No `GetComponent`, `Find` or `Camera.main` misuse per frame. `Camera.main` in `Sfx.cs:653/661` is cached by Unity since 2020. All other GetComponent calls run at build or spawn time.
- No per-frame `new Material` and no `.material` clones. `CopDirector.cs:88` and `MoodDirector.cs:105` deliberately use `sharedMaterial` and `sharedProfile`.
- No per-frame closures in hot paths. `StreetController.cs:344` (`TryTake` lambda) runs once per deal.
- `HudPresenter.RefreshJobs`/`BuildSnapshot` allocate 0 B at p99 (measured above). `PhoneView.Tick` rebuilds only on an allocation-free change key (`PhoneView.cs:111-115`).
- Audio synthesis runs on a worker thread (`MusicDirector.cs:118-128`), and each clip upload is spread over its own frame. Startup cost belongs to the load-time check (scene D below), not the frame budget.
- NavMesh: baked once in `SnowGame.Start` (`SnowGame.cs:91-97`). Agents: 0.

## 6. James: measure in Unity

**Build:** File > Build Profiles > Windows, tick **Development Build** and **Autoconnect Profiler**, then build. Run it at 1920x1080 fullscreen on the GTX 1660 PC, quality **Ultra** (the default). Every quality level currently has `vSyncCount: 1`, so turn VSync off for the test (Settings screen, or temporarily set Quality > VSync Count = Don't Sync). Close the editor's Game view while the player build runs. For a quick count of batches and tris, use the editor **Stats** overlay once. Never quote editor fps.

**Scenes** (60 s each, record 3 times, take the median):
- **A. Quiet walk.** Noon, 0 stars. Motel > Fountain Square > pier > motel.
- **B. 3-star chase.** Dev panel (F1) `stars 3`, then sprint from the police station through downtown to the pier while firing 3 full mags into walls, so backup spawns. This is the worst case for H1, H2, H3 and M4.
- **C. Packing and talk.** Pack 8 packs at the motel bench (M5), then talk to Dex through a whole conversation (M1 IMGUI).
- **D. Load.** Time from launching the exe to being able to move.

**Profiler steps:**
1. Window > Analysis > Profiler. Connect to the player (Play Mode dropdown, choose the build). Record about 600 frames per scene.
2. **CPU Usage module, Timeline view:** read the median and worst frame for Main Thread ms and Render Thread ms. Switch to **Hierarchy**, sort by Time ms, and read `SnowGame.Update`, `HudOwner.LateUpdate` (also on screen as `HudOwner.LastTickMs`), `MoodDirector.LateUpdate`, `GUI.Repaint`/`OnGUI` (M1), `Physics.Processing`/`Physics.CheckCapsule`/`NavMesh.CalculatePath` (M4), `Gfx.WaitForPresent`/`WaitForGfxCommandsFromMainThread` (tells you whether you are GPU-bound or CPU-bound).
3. **Hierarchy sorted by GC Alloc:** read KB per frame in scenes A and B, and expand the top callers. Expect `CombatFx.Tracer`, `Puff`, `EjectShell` and `Shapes.Mat` in B (H2), and `TalkController.Draw` in C. In the **Memory** module, read the GC.Collect count per 60 s.
4. **GPU Usage module** (Profiler > Profiler Modules > GPU Usage): read GPU ms, plus the Shadows / Opaque / PostProcessing split. If the GPU module is not available on your driver, use the Frame Debugger instead.
5. **Rendering module:** Batches, SetPass Calls, Triangles, Shadow Casters, in scenes A and B (H1).
6. **Frame Debugger** (Window > Analysis): one frame in scene B. Count draws in `MainLightShadow` and `DrawOpaqueObjects`, and check that the Room 7 and Lefty lights are not lighting the street (L3).
7. **Spikes:** in scene B, click the tallest bar and note what is under it (`Person.Make`/`Instantiate` = H3; `GC.Collect` = H2). Do the same during packing in C (M5).
8. **Memory Profiler** package (Window > Analysis > Memory Profiler, if installed): take one snapshot after scene B and read Total Committed.

**Numbers to send back, and the pass line for each:**

| Metric | Pass |
|---|---|
| Average frame time, A and B | ≤ 16.6 ms |
| 1% low | ≤ 22 ms (≥ 45 fps) |
| Worst single frame after load | ≤ 33 ms |
| Main thread average | ≤ 10 ms |
| Render thread average | ≤ 5 ms |
| GPU average | ≤ 12 ms |
| GC Alloc per frame, A / B | ≤ 1 KB / ≤ 4 KB; 0 GC.Collect in 60 s of A |
| Batches / SetPass / Shadow casters | ≤ 1,500 / ≤ 150 / record |
| Triangles (main view) | ≤ 1.5 M |
| Memory total committed | ≤ 1.5 GB |
| Load to playable (D) | ≤ 10 s |

If scene B misses 16.6 ms: Render thread over budget points to H1, spikes to H3, GC.Collect to H2. Send the numbers back and I will re-rank the risks against them.

## 7. Repro for the Sim numbers

The harness is outside the repo (a scratch copy; nothing was added to `tests/`). To repeat it: copy `tests/Snow.Sim.Runner/M1Bot.cs` into a new net8.0 console project that references `tests/Snow.Sim/Snow.Sim.csproj`, wrap `Run.Tick(input, _events)` with `Stopwatch.GetTimestamp()` and `GC.GetAllocatedBytesForCurrentThread()`, run `new M1Bot(defs, seed).Play(45*60)` for seeds 1-10 after one warm-up seed, and sort the samples for p50/p99. If the analytics-engineer wants this permanent, it could become a `perf` mode in `tests/Snow.Sim.Runner` (their file per §9).

Checks on the archive copy: `tests/run.cmd` gives **Passed! Failed: 0, Passed: 1631, Skipped: 5, Total: 1636; RUN: PASS**. This task changed no code, so I did not run the shadow compile; it needs the live `Library/` folder.
