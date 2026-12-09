# Technical sign-off: Milestone 1 (technical-director)

Branch `feat/empire-m1` at `cd126a5` (HEAD, pushed). Checked on a clean `git archive HEAD` copy with a junction to `C:/Dev/snow/Library`. Read only: no code edited. Date 2026-12-09.

## Verdict: SIGN WITH CONDITIONS

The architecture holds, both offline checks pass, the save path is sound, and nothing blocks M1 play-testing. M1 is not "done" until James has run the Unity checks below and conditions C1-C4 are closed or carried to M2 on purpose.

## Results

| Check | Result |
|---|---|
| `tests/run.cmd` | `Passed!  - Failed: 0, Passed: 1636, Skipped: 5, Total: 1641` / `runner ok (Snow.Sim)` / `RUN: PASS`. Build 0 warnings. The 5 skips are M1-12 A1/A2 advisories, the M1-02 mercy check (done by hand), and a Settings test whose target moved. |
| `tests/shadow-compile.cmd` | `SHADOW COMPILE: PASS (Parity, Player, Editor, EditorScripts)`. 3 warnings per runtime flavor: `Sfx.cs:858` CS0618 x2 (`FindObjectsByType(FindObjectsSortMode)` is obsolete), and "Unity.AI.Navigation.dll not in Library/ScriptAssemblies yet ... compiled without it". |

## Architecture (docs/ARCHITECTURE.md)

| Rule | State |
|---|---|
| Sim has no UnityEngine | PASS. No `UnityEngine`/`UnityEditor` under `Sim/`, no `System.Random`, no mutable statics. `Snow.Sim.asmdef` has `noEngineReferences: true`, no references. |
| Game reaches Sim only through M1Run/SimHost | Mostly PASS. `M1Run` is built only in `SimHost`. No direct `State.x =` writes outside `Game/Core`. Street sales go through `M1Run.SettleSale` (review M3 fixed). Two leftovers bypass M1Run: `InteractionSystem.cs:178-180` calls `Sim.Bench.MixDown/MixUp/Cancel` directly, and `CombatController.cs:232` writes `Sim.Player.Health` every frame (M1Run.Mirror already does this). See C3. |
| One owner per file | GAP. These files are not in the §9 table: `Game/Core/SimHost.cs`, `M1Driver.cs`, `GameContext.cs`; `Game/World/M1Interactions.cs`, `StreetController.cs`, `TalkController.cs`; `Game/UI/UiDriver.cs`, `ArrestRing.cs`; `Game/Fx/SirenRig.cs`, `MoodProfiles.cs`; `Sim/Customers/OrderRules.cs`. BUG_TRIAGE flagged the first two already. See C4. |
| Save versioning, golden, v1 fixture | PASS. Schema 1, `SaveMigrator` refuses newer schemas, `tests/fixtures/save_v1.json` and `save_golden.json` exist, and `FrozenFixtureV1LoadsKeepsValuesAndResavesIdempotently` and `GoldenMatchesCurrentShape` pass. Doc drift: ARCHITECTURE names `Sim/GameVersion.cs` (`"0.1.0"`); the real constant is `SaveData.CurrentGameVersion = "0.1.0-dev"`. Producer should fix the doc. |
| Composition root | PASS. `SnowGame.cs` is 239 lines. Other `Update`s are presentation only: audio, mood, HUD owner, dev panel. |
| asmdefs | PASS. Snow.Sim (no engine), Snow.Runtime (Sim, InputSystem, URP Runtime/Core, AI.Navigation), Snow.Editor (Editor only), Snow.Sim.Tests.Unity (Editor, `UNITY_INCLUDE_TESTS`, not auto-referenced). The parity check passes. |

## Legacy code paths
The Sim side is gone: no `LegacyRun`, `LegacyText`, `LegacyShim`, `SimMode`, `JobInputs` or strikes logic, and no Vince game over. Vince is still a story character, which is fine. What remains:
- `Sim/Story/StoryState.cs:12,29`: `RunEnd { DebtShort, BustedSearch, BustedRaid, DebtCleared }` and `SummaryDue`. These are dead legacy fields and still part of the saved shape. Remove them with a golden regen (legacy-removal step 7).
- `SnowConfig.cs:121`: an unused `strikes = 3` field.
- `SimHost.cs:36` `RaidRules.Legacy()`: only a name, since raids stay off until M4.
- The IMGUI fallback HUD (`HudPresenter` draw path, F9 `HudOwner`) is still live, along with 37 `ui.legacy.*` strings in en.json. ARCHITECTURE §7 says to delete it after M1-17 sign-off.
- Stale comments: `M1Driver.cs:5` ("Legacy mode ...") and `OrderRules.cs:2`.

## Assets, input, packages
- **Binary assets:** the branch adds 19 `.fbx` and 26 `.png` files. Every FBX name is produced by a script in `Tools/Blender/*.py`, and the PNGs are previews and renders under `Tools/` and `docs/`. No hand-authored binaries in Assets. PASS.
- **Input:** `activeInputHandler: 1` (Input System only). No `UnityEngine.Input` calls. PASS.
- **Packages:** `Packages/manifest.json` changes vs main: added `com.unity.ai.navigation` 2.0.17, `com.unity.ide.rider` 3.1.0, `com.unity.ide.visualstudio` 2.0.26 and `com.unity.test-framework` 1.8.0. All are free Unity packages and match ARCHITECTURE §1. **But** `Packages/packages-lock.json` at HEAD has no `com.unity.ai.navigation` entry and still pins test-framework through older deps, and `Library/PackageCache` has no navigation package. The editor has not resolved it yet (see the shadow warning and J1).

## Lint ratchets (target 0)
- **LocLint `KnownMissing`: 0** (446 id refs, 0 missing). Done.
- **LocLint `LiteralRatchet`: 42/42**, not 0. engine-programmer has 20: 13 `Town.cs` sign texts, which really are player-facing, plus 8 SaveFlow/SettingsFile reason strings. unity-ui-specialist has 17 USS class names. live-ops-designer has 5 EventDirector log reasons. The 30 non-player ones need `// loc-ok:` markers; the Town signs need string ids.
- **HardcodedStringRatchet:** 49 found against a baseline of 173 in `tests/Snow.Sim.Tests/Text/loc-baseline.txt`. The baseline is stale and should be lowered to 49, or the test retired in favour of LocLint.
- **Analyzer ratchet:** none exists. No analyzers, no `TreatWarningsAsErrors`. The only compiler warning is CS0618 at `Sfx.cs:858`.
- 265 en.json ids are unreferenced. That is informational only.

## Performance (docs/studio/wave3/M1-26-perf.md)
- **H1 batching: fixed in code.** `SnowArt.BatchStatic` (StaticBatchingUtility) runs on the town, Room 7 and Lefty's. `Shapes.AutoShadow` turns shadows off for small and flat parts. FBX import is set readable. Not measured. GPU Resident Drawer and Forward+ are still off, pending Profiler numbers.
- **H2 effect pool: fixed.** `Game/Fx/EffectPool.cs` exists and `CombatFx` draws from it.
- **H3 cop pooling: OPEN.** `CopDirector.cs:77` still calls `Person.Make` on each spawn, and `:200` and `:290` call `Object.Destroy`. Expect a 1-3 ms hitch per backup spawn at 2-3 stars.

## Save-loading security
PASS. The file size is checked with `FileInfo` before the read (2 MB; settings 64 KB). The JSON parser caps depth (64) and length. `StateJson` caps depth (32) and list length, and walks declared concrete types only: no type names, no polymorphism, no BinaryFormatter. CRC32 is checked. Over 64 RNG streams is refused. Wallets are clamped to 10^12. Enum values are checked with `IsDefined`. Newer schemas are refused without touching `.bak`. Slot paths are whitelisted and resolved under the data root. Writes are atomic (tmp, `Flush(true)`, `File.Replace`). Exceptions become `LoadResult`. SaveSecurityTests has 94 cases. CRC32 is integrity, not tamper-proofing, which is acceptable for single player.

## Conditions
- **C1 (before M1 close):** James runs J1-J4 and they come back clean.
- **C2 (before M1 close):** H3 cop pooling (ai-programmer, technical-artist), or James's Profiler run (J3) shows backup-spawn spikes under 33 ms and H3 is moved to M2 on purpose.
- **C3 (M1 close or first M2 task):** route `Bench.MixUp/MixDown/Cancel` and the player-health write through M1Run commands. Delete the `RunEnd`/`SummaryDue` legacy fields with a golden regen, plus `SnowConfig.strikes`. Delete the IMGUI fallback HUD and the `ui.legacy.*` strings once J2 signs off the UI Toolkit HUD.
- **C4 (now, lead-programmer and producer):** add the unowned files above to ARCHITECTURE §9. Fix the `GameVersion.cs` doc drift.
- **C5 (M2 entry):** LiteralRatchet to 0 (loc-ok markers plus Town sign ids). Lower loc-baseline.txt to 49. Fix CS0618 at `Sfx.cs:858`. Consider adding an analyzer or warnings-as-errors ratchet.

## Only James can verify (Unity)
- **J1.** Open the project and let Package Manager resolve `com.unity.ai.navigation` and `test-framework` 1.8.0. Confirm the Console shows 0 red errors. Commit the updated `Packages/packages-lock.json` and any new `.meta` files. Re-run shadow-compile, and the AI.Navigation warning should be gone.
- **J2.** Play a new game from boot to beat 17 on the UI Toolkit HUD (F9 off), including save, quit, load and the gate talk.
- **J3.** Run the Profiler scenes A, B and C from M1-26 §6 on the GTX 1660 at 1080p. Capture batches and SetPass (H1), GC per frame (H2), and spikes on backup spawn (H3). The target is 16.6 ms.
- **J4.** Run the EditMode tests (Test Runner) and confirm `Active Input Handling = Input System Package`. Also confirm static batching does not freeze moving parts: the palm sway, the doors, the wardrobe doors and the water.
