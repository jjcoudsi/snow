# unity-specialist — Wave 1

**Summary**
- The project runs on Unity 6000.6.12f1 with URP 17.6.0 and Input System 1.20.1, but the settings work against both: Active Input Handling is "Both", so `SnowInput` compiles the **legacy** branch, and the color space is **Gamma**.
- There are no asmdefs, no tests, no NavMesh and no IDE package. All code builds into Assembly-CSharp. The cops move by sliding along walls one axis at a time.
- Recommendations for M1: Linear color space, Input System only, 4 asmdefs with a pure-C# `Snow.Sim`, AI Navigation 2.0.17 with a runtime `NavMeshSurface` that bakes from colliders, and UI Toolkit for the HUD. Every item here **needs Unity test**.

## Version facts (checked on the web, 2026-12-08)
| Item | Fact | Source |
|---|---|---|
| Editor | `ProjectVersion.txt`: 6000.6.12f1. README.md:3 and :12 still say 6.3 LTS. 6.6 is not an LTS release; Unity names **6.7 LTS** as the next long-term line | Unity 6.5 upgrade guide |
| FindObjectsByType | In 6.4+, the `FindObjectsSortMode` overloads are deprecated. Use `FindObjectsByType<T>()` / `(FindObjectsInactive)`. The script updater does **not** migrate these | 6.5/6.6 ScriptReference |
| Built-in RP | Deprecated in 6.5. Do not use it for new projects | Unity 6.5 manual, render pipelines strategy 2026 |
| Legacy Input Manager | The manual calls it deprecated. "Both" is a transition setting only | 6.3/6.4 InputLegacy manual |
| AI Navigation | `com.unity.ai.navigation` latest is **2.0.17** (2026-11-23), min editor 6000.0. Runtime `NavMeshSurface.BuildNavMesh()` is supported. Open issue NAVB-39: areas missing when built in `Awake` | packages.unity.com, NavMeshSurface 2.0 API |
| UI Toolkit runtime | Built-in module `com.unity.modules.uielements`, already in the manifest | manifest.json |
| Test Framework | Core package in Unity 6, with its version locked to the editor. Add it through Package Manager so the editor picks the version (I could not confirm the exact 6.6 number) | packages.unity.com |

`SnowGame.cs:57,65,66` already use the new no-sort-mode `FindObjectsByType<T>()`. That is correct for 6.6, but it means the code **probably will not compile on 6.3**, so the README is wrong in practice, not just on paper (needs Unity test).

## Bugs
| ID | Severity | File:line | Steps | Impact | Suggested fix |
|---|---|---|---|---|---|
| U-01 | High | Assets/SNOW/Scripts/SnowInput.cs:5,15 + ProjectSettings/ProjectSettings.asset:686 (`activeInputHandler: 2`) | Open the project and play | With "Both", `ENABLE_LEGACY_INPUT_MANAGER` is defined, so the game reads the deprecated `UnityEngine.Input`. The Input System package is installed but never used, so there is no gamepad, rebinding or action maps | Set Active Input Handling to *Input System Package*. Replace `SnowInput` with an `.inputactions` asset and a generated C# class, keeping the `K`-style facade so call sites keep working |
| U-02 | High | ProjectSettings/ProjectSettings.asset:50 (`m_ActiveColorSpace: 0`) | Play and compare against the art bible swatches | URP lighting in Gamma is washed out and non-physical. Every lighting and palette decision made now will be wrong after the switch | Switch to Linear **before** any art or lighting tuning. Recheck the `Shapes.Hex` colors, sun intensity (SnowGame.cs:96) and fog. Also set `m_LightsUseLinearIntensity` (GraphicsSettings.asset:64) |
| U-03 | Medium | Assets/SNOW/Scripts/SnowGame.cs:105 | Play and look at shadows past 50 m | URP ignores `QualitySettings.shadowDistance`. The real value is the URP asset's 50 m with **1 cascade** (SnowURP.asset:57-58), which gives blocky first-person shadows | Remove the line. Set the URP asset to 60-80 m and 2-4 cascades, then profile on 1660-class hardware |
| U-04 | Medium | Assets/SNOW/Scripts/SnowGame.Play.cs:617-618 | Chase the player around a building corner | Cops move one axis at a time with `CheckCapsule` and get stuck on corners. They cannot route through alleys, which works against the vision's "escape" design | Use NavMesh (see below) |
| U-05 | Medium | ProjectSettings/ProjectSettings.asset:15-16 | Build and save | `DefaultCompany/snow` becomes `Application.persistentDataPath`. Renaming it after saves ship strands every player's save | Set final Company/Product names now, before the M1 save system |
| U-06 | Medium | Packages/manifest.json | Open in Rider or Visual Studio | There is no `com.unity.ide.*` package (no debugger or solution sync), no Test Framework and no AI Navigation | Add the IDE package, Test Framework and `com.unity.ai.navigation` 2.0.17 (needs technical-director sign-off) |
| U-07 | Low | Assets/SNOW/Scripts/SnowInput.cs:63 | Play under the legacy path | Mouse delta is `GetAxisRaw*10`, an approximation, so sensitivity differs from the Input System path | Goes away with U-01 |
| U-08 | Low | Assets/SNOW/Scripts/Shapes.cs:23,26; Editor/SnowSetup.cs:66-94,100-103 | — | The fallbacks to the Standard and Unlit/Color shaders target the deprecated built-in pipeline. The reflection-based URP setup is dead code, because the URP asset is already assigned in GraphicsSettings.asset:40 and in all 6 quality levels | Drop the built-in pipeline paths. Make URP a hard dependency once `Snow.Editor` references URP |
| U-09 | Low | Assets/SNOW/Scripts/Shapes.cs:12-14, SnowArt.cs:29-30 | Turn off "Reload Domain" in Enter Play Mode settings | The static material, mesh and prefab caches would hold destroyed objects on the second play. Reload is on today (EditorSettings.asset:27-28 = options 0) | Add a `[RuntimeInitializeOnLoadMethod(SubsystemRegistration)]` reset, or keep domain reload on and document why |
| U-10 | Low | Assets/SNOW/Scripts/SnowGame.cs:54-58 | Open any other scene, or a PlayMode test scene, and press Play | `AutoStart` spawns a full SnowGame (town, camera) in **every** scene, which will break menus and tests | Gate it on the scene name or a bootstrap flag |
| U-11 | Low | Assets/SNOW/Scripts/SnowGame.Hud.cs:17 | — | IMGUI `OnGUI` runs several times per frame and allocates. It cannot meet the new HUD bar | Use UI Toolkit (below) |
| U-12 | Low | README.md:3,12 | — | Says Unity 6.3 LTS. Line 3 also says "co-op", but the vision says single player | Change both lines to 6000.6.12f1 and single player |

## Recommendations

### Project settings to change (M1)
1. Color space: **Linear** (U-02).
2. Active Input Handling: **Input System Package** (U-01).
3. Company and Product name: final values (U-05).
4. URP asset (SnowURP.asset): shadow distance 60-80 m, 2-4 cascades, MSAA 4x or SMAA on the camera (MSAA is currently 1x, line 28). Try the **Forward+** renderer (Renderer.asset:49 is Forward) with **GPU Resident Drawer** (line 86 is off) for the repeated Blender props. Keep that change only if the profiler shows a gain.
5. Player: IL2CPP for release builds (currently Mono by default). Leave runInBackground off.
6. Enter Play Mode: keep "Reload Domain and Scene" until U-09 is fixed.

### NavMesh for cops and civilians (M1: cops; civilians later)
- Package: `com.unity.ai.navigation` 2.0.17.
- Add one `NavMeshSurface` on the `World` root and call it after `Town.Build` (SnowGame.cs:69). Set collectObjects = Children and **useGeometry = PhysicsColliders**. The FBX meshes are imported with `isReadable = false` (Editor/SnowArtImport.cs:16), so a runtime build from render meshes would skip them. The town's BoxColliders (Town.cs:66-96 and others) are exactly the walkable and blocking shapes the NavMesh needs.
- Build in `Start`, or one frame later, not in `Awake` (issue NAVB-39). Use `NavMeshBuilder.UpdateNavMeshDataAsync` behind the title screen so there is no hitch. The town is about 600 × 600 m, so set `overrideVoxelSize` ≈ 0.2 and `tileSize` 128, then time the build (needs Unity test).
- One agent type, "Pedestrian" (radius 0.35, height 1.8), shared by cops and civilians. Add area costs with `NavMeshModifier`: sidewalk 1, road 3 for civilians. Cops can ignore those costs through `areaMask` and costs on the agent.
- Cops get a `NavMeshAgent` with avoidance on. Civilians get `NavMesh.CalculatePath` plus simple corner-following, with no agent avoidance (cheaper at 50+ civilians). Parked cars get a `NavMeshObstacle` that carves only while stationary. Doors and interiors use `NavMeshLink` (later).
- Vision checks stay as raycasts, so the player can still read who sees them. `NavMesh.SamplePosition` turns the player's last known position into a valid search point for the escape loop.

### Asmdef layout
| Assembly | Folder | References | Notes |
|---|---|---|---|
| `Snow.Sim` | Scripts/Sim | none; `noEngineReferences: true` | Economy, products, orders, trust, stars and awareness state machines, save DTOs. Uses its own math or `System.Numerics`, no `Mathf` or `Debug` |
| `Snow.Runtime` | Scripts/Runtime | Snow.Sim, Unity.InputSystem, Unity.RenderPipelines.Universal.Runtime, Unity.AI.Navigation | MonoBehaviours, presentation, NavMesh, UI. `SnowConfig` SO wraps a plain `Snow.Sim` config class |
| `Snow.Editor` | Scripts/Editor | Runtime, Sim, URP | Editor platform only. **It must have its own asmdef.** Without one, an `Editor/` folder under a runtime asmdef compiles into the player build and breaks it |
| `Snow.Sim.Tests` | Tests/EditMode | Sim, nunit (`overrideReferences`), `UNITY_INCLUDE_TESTS` | Fast unit tests: pricing, heat, star decay, save round-trip |
| `Snow.Runtime.Tests` | Tests/PlayMode | Runtime, Sim | Smoke tests: the town builds, the NavMesh exists, a cop reaches a point. Needs U-10 fixed first |

### Other
- **Resources** (SnowArt.cs:38, Shapes.cs:24,207): fine for M1 with 32 FBX files. Later, swap them for an `ArtCatalog` ScriptableObject with direct references. Addressables are not needed until content packs exist.
- **UI Toolkit** for the HUD, phone and menus: a UIDocument with a PanelSettings asset and a Theme Style Sheet, both created in the Editor. Keep the UI bound to read-only views of `Snow.Sim` state. Keep world-space sign text on its current mesh shader. TextMesh (Shapes.cs:184) can move to TextMeshPro later.

## Open questions
1. Should we stay on 6.6, or plan to move to 6.7 LTS when it ships (before M1 lock)?
2. Gamepad support in M1, or keyboard and mouse only? This changes the Input System scope.
3. Is technical-director sign-off granted for AI Navigation, Test Framework and an IDE package?

## Depends on
technical-director (package approval), lead-programmer (Sim/Runtime split, save format), gameplay-programmer and ai-programmer (cop states on NavMesh), unity-ui-specialist (UI Toolkit HUD), technical-artist (Linear color pass, URP shadow settings), performance-analyst (NavMesh build time, agent counts at 60 fps on a 1660).
