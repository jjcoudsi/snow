# Studio handoff (local Mac ⇄ cloud)

James switches between working on his Mac (Unity, live dashboard, Mixamo downloads) and the cloud (code, plain-C# tests, docs, pushes) while he is away. Whoever picks up reads this first and updates it before handing back.

**Branch:** `feat/empire-m1`. Push after every finished piece so the other side starts from it.
**Gates that run anywhere:** `tests/run.sh` (plain C#, .NET 8; set `DOTNET_ROLL_FORWARD=Major` on a newer SDK). `tests/shadow-compile.sh` needs a Unity 6000.6.12f1 install and is local only.
**Local only:** Unity editor and batch-mode tests, `node Tools/StudioDashboard/server.mjs` (http://localhost:4747), Mixamo downloads (James's sign-in).
**Rules:** free assets only; target GTX 1660 at 1080p 60fps; the repo is public, so Mixamo files stay git-ignored (`/Assets/SNOW/ThirdParty/Mixamo/`).

## State (2026-12-14, Mac session)

Done in wave 4 (all pushed or committed on the branch):
- Live agent dashboard (Tools/StudioDashboard), Mac test gates, Mac save-path fixes.
- Phone: Tab is read in one place with a held-key guard, and every close logs `SNOW phone closed: <reason>`. The root cause of James's "phone closes right away" is **not proven**: he must retest in Unity and send the Console line if it still happens.
- Phone texts now get marked read in router mode (the unread badge clears).
- Art Direction C (grounded semi-real, Mixamo), which James picked: `docs/studio/wave4/ART_BIBLE_C.md`, `MIXAMO_DOWNLOADS.md`.
- Rigged character path with a fallback to today's procedural people (Game/Characters, Sim/Look, characters.json, SNOW/Build Character Animator).
- Unity 6000.6.12f1 is installed on the Mac; the first import was clean; EditMode tests and shadow compile pass.

Also done (wave 4, late):
- Phone texts are marked read in router mode (the unread badge clears).
- Town re-art system: `SNOW/Triplanar Lit` shader, `Resources/Data/town_materials.json` (24 surfaces, 11 buildings), texture importer, and **SNOW/Art/Bake Town Materials**. Buildings stay flat-coloured until each one's wall texture folder exists under `Assets/SNOW/Art/Textures/<id>/`.
- Poses: customers talk during a sale; pedestrians put their hands up when aimed at (cosmetic, rigged only); cops flinch when hit and hold their aim. Rigged first-person arms with WeaponFeel on top. Eye height comes from characters.json.

## State (2026-12-14, cloud session, wave 5)

Done in the cloud (pushed; notes in `docs/studio/wave5/`). Plain-C# gate `tests/run.sh` passes (1696 pass, 6 skipped). Nothing below was opened in Unity yet.
- **Town textures downloaded** (James said yes): 21 CC0 sets, ~109 MB, in `Assets/SNOW/Art/Textures/<folder>/`, sources in `CREDITS.md` there. On the Mac, the first import should auto-bake the materials; if not, run **SNOW/Art/Bake Town Materials**.
- Ground in `Town.cs` (roads, sidewalks, sand, park grass and paths, pier deck) now takes the library material once baked; unbaked it is unchanged. Lawn will go from bright green to the dry-grass tint.
- `town_materials.json`: `Int_MotelRoom`, `Int_LeftyDoor`, garage roller door slot, and a church `Roof` part slot (does nothing until `buildings.py` outputs the roof as its own `Roof` child). The motel door keeps its v1 material (triplanar would slide on a moving door).
- `FP_Gun` built in Blender from our own geometry (`Tools/Blender/fp_gun.py`, 2,244 tris, parts Body/Slide/Mag + empties Muzzle/Sight/Eject, real scale, origin at the palm). Previews in `Tools/Blender/previews/fp_gun_*.png`. Its `.fbx.meta` was written outside Unity; let Unity fill it in.
- Cast bodies: Pike = Big Vegas recoloured as a cop; Lefty and Marco get dedicated bodies (MIXAMO_DOWNLOADS.md 2b; Lefty now, Marco M2). Tint sets added for the named cast.
- NPC budget for 30+ bodies: `docs/studio/wave5/npc-budget.md`. Code: skinned motion vectors off, LOD1+ skins with 2 bones, LOD2+ casts no shadows.
- Flaky test: not reproducible in 10 runs; most likely a test reading a data file while an agent was editing it (`wave5/flaky-test.md`).

Check on the Mac / Windows PC:
- Import: Console clean, textures import with the right types (NormalGL as normal map), materials bake, town looks right; retained screenshot in `production/qa/evidence/`.
- FP_Gun in Play mode: tune `firstPerson.gripPos/gripEuler`, slide travel, eject point.
- PC profiling: `gpuSkinning: 0` (CPU skinning) and Ultra's `lodBias: 2` are the two open perf risks (npc-budget.md section 7).

Also done in the cloud (wave 5b):
- `buildings.py`: church `Roof` and garage/depot `RollDoor` are separate parts (FBXs rebuilt with bpy 5.0.1; church is 19,332 / 5,798 tris, near the caps). Mapped to clay tile and corrugated; the garage AC boxes/vents go back to painted metal.
- `SNOW/Triplanar Lit` has an `_OBJECTSPACE` toggle (object-space projection for moving parts); slots can set `"objectSpace": true`. The motel door uses it. **Not compiled yet**: check the shader on the Mac (Metal) and the PC (D3D11). The first bake will touch the `.mat` files (new property).
- Test gate: `tests/run.sh`/`run.cmd` take a `tests/.run.lock` lock (a second run waits up to 600 s), keep a TRX in `tests/TestResults/` only on failure and print failing names; empty or truncated data files now fail with the file name. `run.cmd` is untested on Windows.

- M2 entry cleanup (TD C3/C5): `LiteralRatchet` 42 -> 0, `loc-baseline.txt` 173 -> 7 (left: MoodDirector 4, TownNavMesh 2, EventDefs 1), building sign text now comes from en.json `sign.*`, Sfx.cs CS0618 switched to the no-argument `FindObjectsByType`. C3 code work was already done; IMGUI HUD removal still waits on J2. **Run `tests/shadow-compile.sh` on the Mac first**: this wave touched UI views, Town.cs and Sfx.cs without a Unity compile.

- **James decided (2026-12-14): rename Rock and Fishscale** before M2. Data uses neutral ids `quick` and `premium`; the writer proposes snow-themed names for James to pick.
- Parked, unreviewed: a partial start on M2 data (regulars 4-8 in customers.json, quick/premium in products.json, tuning) on branch `claude/project-thread-e9vz8v`. Not tested, text ids not in en.json. Pick it up or redo it when M2 starts.

Open items (no Unity needed):
- Decide: Unity Mesh LOD (bible) vs Blender-made LODs (npc-budget.md) for Mixamo bodies.
- Lefty's wardrobe/crate doors could use `objectSpace` if they move.

Waiting on James:
- Mixamo downloads, using the list in MIXAMO_DOWNLOADS.md.
- Keep the repo public (Mixamo files stay out of git) or make it private.
- Playtest in Unity: the phone, plus PLAYTEST_M1 checks J1-J4. GTX 1660 profiling happens on the Windows PC.

Next up after that: import Mixamo files and build the animator; re-texture the town; the semi-real first-person pistol (needs a clean licence); measure triangles and LODs for 30+ NPCs.

## Parallel cloud stream (2026-12-15, branch `feat/m1-parallel`, PR into `feat/empire-m1`)

Code-only work alongside the Mac session; no scenes, prefabs, Mixamo, Blender or sound call sites. `tests/run.sh` passes (1775 pass, 5 skipped). Nothing here was compiled in Unity yet: **run `tests/shadow-compile.sh` or open the editor first.**
- **Build (M1-25):** `Tools/Build/build.cmd win [-snowDev]` / `Tools/Build/build.sh mac`, editor menu SNOW/Build, entry `Snow.EditorTools.SnowBuild.BuildWindows`. Output `Builds/<Windows|Mac>/SNOW-0.1.0-dev/`. `Sim/GameVersion.cs` is the one version source (test keeps it equal to `bundleVersion`). Folder is `Tools/Build`, not `tools/`, because `tools/` and `Tools/` collide on Mac/Windows. Needs the Windows Build Support module.
- **Benchmark:** F8 in Play mode or a dev build (or `-snowbench`) runs idle / camera sweep / 3-star stress segments and writes `persistentDataPath/bench/bench-*.md`. How to read it and what each number decides: `docs/studio/wave8/PERF_BENCH.md`.
- **M1-16 F5 fixed:** phone read marks are saved (`readIds`, optional; old saves load). Touches `Autosaver.cs`, `SnowGame.cs` ResetRun (one line).
- **M2a appointments, first slice:** spec `docs/studio/wave8/M2A_APPOINTMENTS.md`; schedules, rules and order rotation in the Sim behind `tuning.features.m2` (false). M1 behaviour proven unchanged by flag-off golden tests. Next slice: wire outcomes into delivery/miss, save fields, referrals, Bond; rotate over active regulars only.
