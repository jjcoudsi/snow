# PERF_BENCH: one-key frame benchmark (wave 8)

`Assets/SNOW/Scripts/Game/Debug/PerfBench.cs` (dev builds and the editor only) runs a fixed set of segments and writes
a markdown report. Stats come from `Assets/SNOW/Scripts/Sim/Dev/FrameStats.cs` (tested in `tests/Snow.Sim.Tests/FrameStatsTests.cs`).
The report only gives numbers. The decision table below shows what each number is for; technical-director makes the call.

## How to run

1. **Best: a Development Build** (Windows, 1080p, VSync off in the build's quality settings). The editor's Play mode
   works too, but the editor adds its own CPU cost, so editor numbers are only a rough guide.
2. Load into the town and stand somewhere ordinary. Close the F1 dev panel (F8 does nothing while it is open).
3. Press **F8**. A label at the bottom of the screen shows the segment and the seconds left. Don't touch anything for 80 s.
   Pressing F8 again stops the run and writes a partial report.
4. Headless start: launch the build with `SNOW.exe -snowbench`. The run starts 5 s after the first scene loads.

Segments (the `Segments` table in PerfBench.cs):

| Segment | Time | What happens |
|---|---|---|
| A idle | 20 s | Nothing. Baseline frame at the player's view |
| B camera sweep | 30 s | Camera.main flies a loop over the core town (35 m corners, two 8 m street passes), then goes back to where it was |
| C stress | 30 s | `stars 3`, then one `spawn buyer` every 2 s (8 total) via DevCommands. Stars go back to the earlier level at the end |

## Where the file goes

- Windows build: `%USERPROFILE%\AppData\LocalLow\Bayview Games\SNOW\bench\bench-YYYYMMDD-HHMMSS.md`
- The editor writes to the same folder. The full path is also in the Console / `Player.log` (`[PerfBench] report written: ...`).
- **Send james's file back as-is.** The header has the GPU, resolution, quality level, lodBias, VSync and the Unity version.

## What is in the report

There is one row per segment: frames, avg / P50 / P95 / P99 ms, 1% low fps, worst ms, and frames over 16.7 ms and
33.3 ms. Each counter is shown as avg / max: draw calls, batches, SetPass calls, GC alloc KB per frame, used MB,
main thread ms, and the active and visible SkinnedMeshRenderer counts (sampled once at the end of each segment).
Each segment also gets a line `meets 60 fps budget: yes/no (p95 <= 16.7 ms)`.
Render counters only show up in dev builds and the editor. If a column is `-`, the counter was not available.

## Budgets (from wave5/npc-budget.md §1, still waiting on technical-director)

- Frame: p95 ≤ 16.7 ms at 1080p on a GTX 1660 (60 fps).
- Crowd: Animator + skinning ≤ 2.5 ms CPU and ≤ 1.5 ms GPU at 30 NPCs.
- Draw calls: under the art bible's 1,500. The 30-NPC estimate is about 190-250 draw calls for the crowd.
- Tris: 2 M visible. The bench does not count tris; use the Stats overlay.
- Spawn hitch: < 2 ms (npc-budget M7).

## Decision table

| Question | Numbers that decide it | Reading |
|---|---|---|
| **GPU vs CPU skinning** (npc-budget M2) | C stress `main thread ms` and P95, run twice: Player Settings > GPU Skinning off, then on (Batched). Same `skinned visible` | Pick the run with the lower main thread ms if P95 is no worse. If main thread is low but P95 is high, the GPU is the limit and CPU skinning may win. Confirm in the Profiler (`MeshSkinning.Update`, GPU ms) |
| **Ultra lodBias 2 → 1** (npc-budget conflict 1) | B sweep and C stress P95, `draw calls`, `batches` on Ultra at bias 2 and at bias 1 (High, or Ultra changed for the test) | A big drop in draw calls / P95 at bias 1 with no visible popping supports bias 1 (or authoring for bias 2). If the difference is small, keep 2 |
| **Unity Mesh LOD vs Blender LODs** (npc-budget §5) | C stress `draw calls`, `SetPass`, `batches`, P95 with each LOD path on the same crowd | Mesh LOD keeps one renderer per body (fewer draw calls / SetPass). Blender LODGroups give more control. Choose on draw calls and P95, then check how it looks |
| **Cop pooling (H3)** | C stress `>33.3 ms` count, Worst ms, `GC alloc KB/frame` max during stars 3 backup spawns | Pre-pool cops if worst frames line up with spawns (Worst > ~20 ms, or GC max spikes while the rest of the run is flat). Confirm one spawn frame in the Profiler (< 2 ms target) |
| General: CPU or GPU bound? | `main thread ms` avg vs Avg frame ms | If main thread is close to the frame time, the CPU is the limit. If it is well under, the GPU or the render thread is: use the Profiler GPU module |

Run each A/B twice and keep the better pair. Differences under ~5% are within run-to-run noise.

Owners: rendering (LOD, batching) goes to technical-artist, skinning and the spawn pool go to engine/gameplay programmer, budgets go to technical-director.

## Caveats

- **Autosave spikes in C stress.** If an autosave fires during the 30 s stress segment it shows up as a single long frame (Worst ms, `>33.3 ms` count, GC alloc max). Do not read such a spike as cop-pool or spawn cost: check whether it lines up with an autosave in the log, and re-run (or disable autosave for the run) before deciding.
- **Skipped frames.** Frames with `Time.timeScale == 0` (paused) or the dev panel open are not sampled. The count is in the report header (`Skipped frames`) and the log. Segment time still runs on wall-clock, so a long pause shortens the sampled data.
