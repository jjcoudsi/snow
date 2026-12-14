# SNOW on the Mac: Unity 6000.6.12f1 setup (wave 4)

Owner: unity-specialist. Status: investigation only. Nothing was installed and Unity was not launched.
Repo: `/Users/jamescoudsi/Dev/snow`, branch `feat/empire-m1`. The project pins `6000.6.12f1 (ab2f669eaf9f)`.
Target is unchanged: a Windows player on a GTX 1660 at 1920x1080 and 60 fps.

## TL;DR

1. Install 6000.6.12f1 (Apple Silicon) with **Windows Build Support (Mono)**. The download is about **5.36 GB**.
2. **Before the first open, move `Library/` aside.** It was built by 6000.3.30f1 (1.7 GB) and must not be reused.
3. The first open must be a **normal open of 6000.6.12f1**. Never open the project in 6000.3 again (see the stash below).
4. Run tests and compiles from the CLI with `unity test` / `unity run` (commands below).
5. All GTX 1660 profiling (PLAYTEST_M1 C6, TD sign-off J3) still has to happen **on the Windows PC**. Mac numbers do not count.
6. The stash `mac-6000.3-reimport-leftovers` has nothing worth keeping. It is safe to drop when James agrees.

---

## 1. Install

What is on the Mac now: only `6000.3.30f1` at `/Applications/Unity/Hub/Editor/6000.3.30f1`. `unity editors` lists `6000.6.12f1 arm64` as available but not installed.

Dry run (already done, downloads nothing):

```sh
unity install 6000.6.12f1 -a arm64 -m windows-mono --no-cm --dry-run --non-interactive
```

Result: editor 4,976,776,497 bytes, plus `windows-mono` (Windows Build Support (Mono)) 380,280,376 bytes, **total 5,357,056,873 bytes (about 5.36 GB / 5.0 GiB)**.

**Install command** (James runs it, or an agent once James says yes):

```sh
unity install 6000.6.12f1 -a arm64 -m windows-mono --no-cm --accept-eula --non-interactive
```

- `-a arm64`: native Apple Silicon editor. Do not use x86_64 under Rosetta, which is much slower.
- `-m windows-mono` is the only module needed. It builds the Windows x64 player from the Mac.
  - The project uses Mono (`scriptingBackend: {}` = default). **Windows IL2CPP cannot be built on a Mac**: it needs the MSVC toolchain on Windows. If we ever switch to IL2CPP, those builds must happen on the PC.
  - Not needed: Mac Build Support (the Mac editor plays in-editor without it), Android, iOS, WebGL, Documentation. Add a module later with `unity install-modules --editor-version 6000.6.12f1 -m <id>`. List them with `unity install-modules --editor-version 6000.6.12f1 --list` once the editor is installed.
- `--accept-eula` accepts the module licence on James's behalf. Drop it if James wants to read and accept it himself in the prompt.
- Disk: allow about 12 GB free. That covers the 5.4 GB download, the unpacked editor (larger than the download), and a fresh `Library/` (the old one was 1.7 GB). This is an estimate, not measured.
- Keep 6000.3.30f1 installed or uninstall it (`unity uninstall 6000.3.30f1`). It must **not** open SNOW.

Afterwards, check with `unity editors`. 6000.6.12f1 should show a location under `/Applications/Unity/Hub/Editor/`. `tests/shadow-compile.sh` finds it there automatically.

## 2. Will opening on the Mac rewrite the repo?

### What is already in place (good)

- `.gitattributes` forces `eol=lf` on `*.cs *.unity *.prefab *.asset *.mat *.meta` and marks `*.fbx` etc. as binary. `git ls-files --eol` shows every text file is LF in both index and work tree, so there is no CRLF churn between PC and Mac.
- `.gitignore` already excludes `Library/ Temp/ Obj/ Logs/ UserSettings/ Build(s)/ *.csproj *.sln .DS_Store`.
- `Packages/packages-lock.json` and the full ModelImporter `.fbx.meta` files were committed from **6000.6.12f1** (commit `ddbe818`: ModelImporter `serializedVersion: 24600`). Opening in the **same** version should leave them unchanged.
- `ProjectSettings/ProjectVersion.txt` already says 6000.6.12f1. Opening in that version does not rewrite it.
- No `.blend` files in Assets (43 `.fbx` only), so Blender does not have to be installed on the Mac for import.

### What can still produce diffs on the first open

| Risk | Why | What to do |
|---|---|---|
| **Stale `Library/` from 6000.3.30f1** | `Library/` (1.7 GB) holds 6000.3.30f1 artifacts, and `~/Library/Logs/Unity/Editor.log` shows the Dec 7-10 imports were 6000.3.30f1. A downgraded Library is unsupported and may make the reimport write odd results back into `.meta` files. | **Before** the first 6000.6 open, rename it: `mv Library Library.6000.3-old` (delete it once 6000.6 imports cleanly). Unity rebuilds it. Expect a long first import of 10-30 min. |
| Opening in the wrong editor | The Hub or `unity open` might offer 6000.3 ("upgrade/downgrade project?"). That is how the stash leftovers were made. | Always use `unity open .` (it picks the version from ProjectVersion.txt), or pass `--editor-version 6000.6.12f1` to `unity test/run/build`. Never accept a version-change dialog. |
| `SnowSetup` `[InitializeOnLoad]` | On the first **interactive** open it runs `SetupPipeline/SetupMaterials/SetupScene`. With URP already assigned, the pipeline step does nothing. It can still re-point the three keeper materials in `Assets/SNOW/Resources` and call `AssetDatabase.SaveAssets()`, which flushes **every** dirty asset. | It is skipped in batch mode. After the first interactive open, run `git status`. Diffs in `SnowBase*.mat` should be empty. Revert anything else (see the next row). |
| Platform-dependent serialisation | Some ProjectSettings record per-editor-platform state, e.g. `EditorUserBuildSettings` (it lives in Library, so that is fine). Rarely, `ProjectSettings.asset` or `QualitySettings.asset` get re-serialised with new default keys. | Leave the **active build target on Windows** (File > Build Profiles > Windows) so nothing flips to macOS defaults. Do not switch the active target to macOS. Switching it rewrites `ProjectSettings` and forces a full reimport. |
| `.DS_Store` | Finder creates them. | Already ignored. |
| `unity test` default report path | `unity test` writes `test-results.xml` in the project root by default, and that path is **not** ignored. | Always pass `-o Logs/...` (ignored). See section 5. |
| `.idea/` / `.vscode/` | IDE folders. | Already ignored. |

**Rule for agents:** after any Mac editor session, run `git status --short`. Only commit changes you meant to make. A diff limited to a `serializedVersion` bump in ProjectSettings is expected **only** when moving to a new Unity version, and that is not happening here. Revert it with `git checkout -- <file>`.

## 3. Metal (Mac editor) vs DX11 (Windows player)

What the project contains:

- One custom shader: `Assets/SNOW/Resources/Shaders/SnowSignText.shader`. It is plain URP HLSL (`Core.hlsl`, `TEXTURE2D/SAMPLER`, `CBUFFER UnityPerMaterial`, `multi_compile_fog`), with no platform `#if`s and no compute shaders or Shader Graphs. It is portable to Metal and D3D11.
- URP 17.6: `Assets/SNOW/Settings/SnowURP.asset` and `SnowURP_Renderer.asset`. Forward path, MSAA off, HDR on (default precision), render scale 1, 1 shadow cascade at 50 m, soft shadows off, SRP Batcher on, GPU Resident Drawer off, Native RenderPass off, no renderer features. All six quality levels point at the same URP asset. Standalone default quality is 5 (Ultra).
- `GraphicsSettings`: URP asset and global settings assigned. Always-included shaders are the built-in defaults.
- `ProjectSettings.asset`: `m_BuildTargetGraphicsAPIs: []`, so **Windows uses the editor's automatic API list**. Color space is **Gamma** (`m_ActiveColorSpace: 0`). `metalAPIValidation: 1` and `metalEditorSupport: 1`.

Differences that matter:

1. **Which API the 1660 actually runs.** With an automatic API list, 6000.6 decides between D3D11 and D3D12 for the Windows player. Our docs and budgets assume DX11. On the PC, confirm it in `Player.log` ("Direct3D 11.0" vs "Direct3D 12") or with a one-off `SystemInfo.graphicsDeviceType` log. If we want DX11 guaranteed, pin it in Player Settings > Windows > Graphics APIs. That is a deliberate ProjectSettings change for James or the TD, not something a Mac session should do by accident.
2. **`half` precision.** On Metal (Apple GPUs) `half` is real 16-bit. On D3D11 desktop it is promoted to 32-bit. `SnowSignText` uses `half4` for colour and fog, which is fine. Any banding or precision artefact seen in the Mac editor may **not** exist on the 1660, and float-precision bugs on the 1660 will not show on the Mac.
3. **Shader variants and compile errors.** The Mac editor only compiles Metal variants. D3D11 variants (FXC/DXC) compile only when a Windows player is built. The first Windows build from the Mac will be slow, and D3D-only shader errors show up only then. Do one `unity build --target StandaloneWindows64` from the Mac before handing a build to the PC.
4. **GPU architecture.** Apple Silicon is tile-based (TBDR). URP's store-action optimisation (`m_StoreActionsOptimization: 0` = Auto) and MSAA resolve costs behave very differently there than on a Turing desktop GPU. Mac GPU timings, overdraw cost and shadow cost **do not predict the 1660**.
5. **Editor-only Metal API validation** (`metalAPIValidation: 1`) slows the Mac editor's rendering. Do not judge editor frame rate on the Mac.
6. **Gamma color space with URP.** Unity treats Gamma as legacy for URP. It renders the same on Metal and D3D11, so it is not a Mac issue. Watch the console on the first 6000.6 open for a deprecation warning, and flag it to the TD if one appears. Lighting would shift if we ever switch to Linear.
7. **Fullscreen and VSync.** The player uses exclusive/fullscreen window mode (`fullscreenMode: 1`) at 1920x1080, with `vSyncCount: 1` on Medium to Ultra. On a Mac display (ProMotion 120 Hz, Retina scaling), Play mode frame pacing and resolution do not match a 60 Hz 1080p monitor. Use the Game view's fixed 1920x1080 resolution when checking UI layout.

## 4. Input System and Windows-only code paths

Grep over `Assets/**/*.cs` (149 files) for `Application.platform`, `RuntimePlatform`, `UNITY_STANDALONE*`, `UNITY_EDITOR_WIN/OSX`, `DllImport`, `user32`, `C:\`, `Process.Start`, `.exe`, backslash paths:

- **No Windows-only code paths.** There is no `UNITY_STANDALONE_WIN`, no P/Invoke and no hard-coded drive paths. The only platform `#if`s are `UNITY_WEBGL && !UNITY_EDITOR` in `AmbienceDirector` and `MusicDirector`, plus `UNITY_EDITOR` / `DEVELOPMENT_BUILD` guards for the dev panel.
- **Saves and settings** (`SaveStore.TryUnder`, `Autosaver`, `SettingsController`) use `Application.persistentDataPath` and `Path.*` with `Path.IsPathFullyQualified`. This works on macOS. On the Mac, saves live under `~/Library/Application Support/Bayview Games/SNOW/`. **PC saves do not come across**: copy `saves/` over by hand if a playtest needs one. `File.Replace` works under Mono on macOS.
- **Input:** Input System only (`activeInputHandler: 1`). Bindings are in `Assets/SNOW/Resources/Input/Snow.inputactions` (keyboard and mouse only, no gamepad). Mac points:
  - `<Keyboard>/leftCtrl` (crouch or similar) is the Control key. It works, but Ctrl+click on a trackpad is a macOS right-click, so test with a real mouse.
  - Use a USB/Bluetooth mouse for `<Mouse>/delta` look. Trackpad deltas and macOS mouse acceleration make look sensitivity feel different from the PC. **Do not retune sensitivity on the Mac.**
  - The F1 dev panel needs `fn+F1` on Mac keyboards, unless "Use F1, F2, etc. keys as standard function keys" is on.
  - Cmd+Q / Cmd+Tab are handled by macOS. Losing focus releases the cursor lock (`Cursor.lockState`). Click back into the Game view.
- **Editor scripts** normalise `\` to `/` (`SnowSetup`, `SnowArtImport`) and are fine on macOS.

## 5. CLI: EditMode tests and batchmode compile (once 6000.6.12f1 is installed)

Run these from the repo root. Unity must **not** already have the project open: a second instance fails on the project lock. Use `unity status` to check, and `unity close .` to close it.

**EditMode tests** (the `Snow.Sim.Tests.Unity` asmdef, `Assets/SNOW/Tests/EditMode`):

```sh
cd /Users/jamescoudsi/Dev/snow
unity test . --mode EditMode --editor-version 6000.6.12f1 -a arm64 \
  -o Logs/editmode-results.xml --timeout 1800 --non-interactive
```

Exit code 0 means pass, 8 means tests failed. `-o` keeps the report inside the ignored `Logs/`. The first run includes the full reimport, so give it the long timeout.

**Batchmode compile check** (import and compile all assemblies, then quit; compile errors appear in the log and give a non-zero exit):

```sh
unity run . --editor-version 6000.6.12f1 -a arm64 --timeout 1800 \
  --log-file Logs/batch-compile.log --non-interactive -- -quit
grep -E "error CS|Scripts have compiler errors" Logs/batch-compile.log && echo COMPILE: FAIL || echo COMPILE: PASS
```

(`unity run` already runs the editor in batch mode, so `SnowSetup` does nothing because it checks `Application.isBatchMode`.)

**Faster checks that need no Unity:**

```sh
tests/run.sh              # plain .NET Sim tests (dotnet)
tests/shadow-compile.sh   # compiles Assets/SNOW/Scripts against the installed editor's DLLs; needs Library/ScriptAssemblies from one real open
```

**With the editor open** (an interactive session), `unity recompile . --timeout 300` recompiles and reports errors without a second instance.

**Windows player build from the Mac** (Mono, no profiling):

```sh
unity build . --target StandaloneWindows64 -o Builds/Win64/SNOW.exe \
  --editor-version 6000.6.12f1 -a arm64 --timeout 3600 --non-interactive
```

`Builds/` is ignored. The build refuses uncommitted changes unless you pass `--allow-dirty-build`. A **development** build with Autoconnect Profiler is not a flag of the zero-code build. Either make it from the Build Profiles window, or add a committed Windows Build Profile with Development Build on and build with `--profile` (`unity build --create-profile` writes a new asset under `Assets/Settings/Build Profiles`, so get the team's agreement first).

## 6. What still has to happen on the Windows PC (GTX 1660)

The Mac cannot stand in for any of this:

- **PLAYTEST_M1 C6 / TD sign-off J3 / M1-26 §6:** Profiler scenes A-D in a Windows development build at 1920x1080 fullscreen on Ultra with VSync off. Check main thread under 16.6 ms, 60 fps median in scene B, batches and SetPass calls and shadow casters, GC per frame (`HudOwner.LateUpdate` at 0 B), backup-spawn spikes (H3), and time from exe launch to moving.
- **M1-21 post-processing cost:** GPU time for post under 0.5 ms at ★3 night, measured on the 1660.
- **Confirm the graphics API** the player actually picks (D3D11 vs D3D12, section 3.1). Decide whether to pin it.
- **Shader warm-up hitches** on D3D11 (first-time variant compiles in the player) and any D3D-only shader errors.
- **Decision input for M2** (Forward+ / GPU Resident Drawer, M2_RECOMMENDATION item 4) depends on those numbers.
- Profiling **can** be driven from the Mac over the network: build a dev player on the Mac, copy it to the PC, then attach the Mac editor's Profiler to the PC's IP. The numbers are still the PC's. Mac-side Play-mode profiling is only good for **CPU-side GC alloc regressions** (GC Alloc in CPU Usage is platform-independent enough to catch new per-frame allocations), not for frame time.

## 7. The stash `mac-6000.3-reimport-leftovers` (inspected, not applied)

`stash@{0}: On main: mac-6000.3-reimport-leftovers 2026-12-14`, based on `3103e05` (an ancestor of HEAD). It has 385 files, all additions:

- **Tracked part, 32 files:** `Assets/SNOW/Resources/Art/*.fbx.meta` filled in by **6000.3.30f1** (`ModelImporter serializedVersion: 24300`, `materialLocation: 0` = legacy "extract materials" mode, `isReadable: 0`). HEAD already has these metas written by **6000.6.12f1** (`serializedVersion: 24600`, `materialLocation: 1`, same GUIDs). Applying the stash would downgrade them and conflict.
- **Untracked part, 353 files:** `Assets/SNOW/Resources/Art/Materials/` (the folder meta plus 176 extracted `.mat` files and their metas, e.g. `Prop_VendingMachine-SN_ffd34d_m8_s6.mat`). They are a side effect of `materialLocation: 0`. SNOW does not use them: `SnowArt.cs` rebuilds materials by name at runtime, and HEAD's importer settings keep materials embedded. They would add about 176 unused assets to `Resources/`, which also bloats player builds, because everything under `Resources` ships.

**Verdict: nothing is worth keeping.** It is safe to `git stash drop stash@{0}` once James agrees (dropping is permanent, which is why this doc does not do it). If the 6000.6 reimport ever produces an `Art/Materials/` folder, something has set `materialLocation` back to 0. Investigate rather than committing it.

## Top risks (ranked)

1. **Opening SNOW in 6000.3 (or accepting a version-change dialog).** This produced the stash leftovers. It downgrades `.fbx.meta` and extracts 176 junk materials into `Resources/`.
2. **Reusing the 6000.3-built `Library/`.** Move it aside before the first 6000.6 open, or the reimport can be unreliable and write noisy `.meta` diffs.
3. **Treating Mac or Metal performance as 1660 evidence.** TBDR GPU, `half` precision, ProMotion VSync and Metal validation all differ. Every perf gate stays on the PC.
4. **The automatic Windows graphics API list.** The 1660 may run D3D12, not the DX11 our budgets assume. Confirm on the PC, and pin it deliberately if needed.
5. **Accidental commits of Mac-session churn.** These include `SnowSetup`'s `SaveAssets()` flush, switching the active build target to macOS, `test-results.xml` in the repo root, and look sensitivity retuned on a trackpad. Run `git status` after every editor session and keep the build target on Windows.
