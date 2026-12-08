# unity-addressables-specialist — Wave 1

**Summary**
1. SNOW ships 32 FBX models (7.6 MB of source) plus 3 materials and 1 shader in `Resources/`, and makes all of its audio and most of its meshes in code. Addressables would add work and gain nothing at M1, so **stay on `Resources/` for M1**.
2. Do the cheap prep now: keep every model load behind `SnowArt.Load`, make the import rule not depend on the folder path, and measure how long boot takes. Then switching later only changes one function.
3. Switch when the first trigger below is hit. The likely point is M4 (warehouse interiors) or M5 (the casino as its own scene). Addressables (`com.unity.addressables`) is a free Unity Registry package, but it is not in `Packages/manifest.json`, and **adding it needs James's approval**.

## What exists today

| Folder | Contents | Size |
|---|---|---|
| `Assets/SNOW/Resources/Art/` | 11 `Bld_*` (346-499 KB each), `Char_Base`/`Char_Big` (308 KB), `Char_Gear`, 7 `Hat_*` (57-86 KB), `FP_Pistol` (387 KB), 10 `Prop_*` (61-355 KB) | ~7.5 MB FBX |
| `Assets/SNOW/Resources/` | `SnowBaseLit.mat`, `SnowBaseLitEmissive.mat`, `SnowBaseUnlit.mat` | ~10 KB |
| `Assets/SNOW/Resources/Shaders/` | `SnowSignText.shader` | 2 KB |
| `Assets/Scenes/SNOW.unity` | Nearly empty. The game starts itself from `SnowGame.cs:54` (`RuntimeInitializeOnLoadMethod`) | 9 KB |
| Audio | None on disk. `Sfx.cs` builds 24 sounds at boot (`AudioClip.Create`, 44.1 kHz mono) | RAM only |
| Textures | None. The art bible §6 bans textures and normal maps | 0 |

How assets load:
- **Models:** `SnowArt.Load` (`SnowArt.cs:38`) calls `Resources.Load<GameObject>("Art/"+name)` synchronously. The result is cached forever in a static dictionary and never unloaded.
- **Materials:** `SnowArt.Remap` and `Shapes.Mat` build materials at runtime from material names and hex colours, and cache them.
- **Shaders:** `Shapes.cs:24` and `Shapes.cs:207` load the shader and the fallback material from Resources.
- **Import settings:** the `SnowArtImport` postprocessor applies them only to the path prefix `Assets/SNOW/Resources/Art/`.

All loads already go through one place (`SnowArt.Load`), which is the ideal seam for a later switch.

## Is Addressables worth it at M1? No.

- **Resources' known costs don't apply yet.** Those costs are a slow boot-time index with thousands of assets, no way to unload part of the content, and shipping assets nobody uses. SNOW has 36 assets, and all of them are used.
- **There is one town scene and no interiors.** M1 has nothing to stream or unload.
- **Addressables has real costs.** It adds a build step, a group-schema learning curve, release-handle discipline, and a play-mode script mode to manage. It would also make every load async, which touches `Town.cs` and `Person.cs`.
- The unity-specialist's suggestion (an `ArtCatalog` ScriptableObject with direct references) is a good middle step. It is compatible with this plan.

## Triggers for switching (any one)

| Trigger | Threshold | Expected at |
|---|---|---|
| Separate scenes we enter and leave | First interior scene loaded additively (motel room, warehouse, casino, penthouse) | M4 / M5 |
| Resident asset memory | > 600 MB, or growing on every interior visit | M4+ |
| Boot to playable | > 15 s on an SSD, or > 25 s on an HDD (measure on the GTX 1660-class rig) | Any |
| Gameplay hitch from a sync load | Any single `Resources.Load` > 50 ms during play | M3 (cars) |
| Asset count | > 300 runtime-loaded assets, or > 150 MB in `Resources/` | M4-M5 |
| Textures or recorded audio arrive | The art bible allows textures, or music and voice go on disk | Any |
| DLC or patching without a full build | Any | Post-launch |

## Layout ready for later (not created now)

**Folders.** Move the content out of `Resources/` only at switch time:

```
Assets/SNOW/Content/
  Core/        shaders, base materials, HUD/UI, fonts, player rig, fists
  Town/        Buildings/, Props/, Signs/
  Characters/  Bodies/, Hats/, Gear/
  Weapons/     Pistol/, SMG/, Shotgun/, Rifle/   (FP + world model each)
  Vehicles/    (M3)
  Interiors/   Motel/, Warehouse/, Factory/, Casino/, Penthouse/  (scene + its own props)
  Audio/       Music/ (streamed), Ambience/, SFX/ (only if moved off procedural)
  UI/          Phone/, Menus/, Icons/
```

**Groups.** Groups are organised by when things load, not by asset type. All bundles are local and LZ4-compressed.

| Group | Packing | Contents | Lifetime |
|---|---|---|---|
| `Core_AlwaysLoaded` | Pack together | Shaders, base materials, HUD, phone, fists, player | Whole session |
| `Town_Bayview` | Pack together | Buildings, street props, parked cars | Whole session (one open town) |
| `Characters_Shared` | Pack together | Bodies, hats, gear | Whole session |
| `Weapons` | Pack separately | One bundle per weapon | Loaded when owned or equipped |
| `Vehicles` | Pack separately | One bundle per car model | Loaded when nearby or owned |
| `Interior_<Name>` | Pack together, one per interior | Additive scene and its props | Loaded on entry, released on exit |
| `Audio_Music` | Pack separately, streaming clips | Tracks | Loaded per track |

- **Labels:** `preload`, `town`, `npc`, `weapon`, `vehicle`, `interior`, `casino`, `m1`.
- **Addresses:** `Town/Building/motel`, `Characters/Hat/cap`, `Weapons/Pistol/FP`, `Props/SixPack`. These map one-to-one from today's names (`Bld_motel` → `Town/Building/motel`), so the switch needs no data changes.

## Memory budget (PC, GTX 1660 6 GB, 16 GB RAM)

The art style uses flat colours with no textures, so mesh data dominates. Numbers are estimates: **needs a Memory Profiler capture in Unity** to replace them.

| Category | M1 estimate | Cap (M6) |
|---|---|---|
| Town meshes (buildings, props, LOD1) | 40 MB | 300 MB |
| Characters (bodies, hats, gear) | 15 MB | 150 MB |
| Weapons (FP + world) | 5 MB | 60 MB |
| Vehicles | 0 | 120 MB |
| Interiors (one resident at a time) | 0 | 250 MB |
| Audio (procedural today) | 20 MB | 200 MB (music streamed) |
| UI / fonts | 10 MB | 80 MB |
| Runtime-built meshes and materials (`Shapes` caches) | 30 MB | 100 MB |
| Shaders and variants | 30 MB | 80 MB |
| **Total** | **~150 MB** | **1.34 GB (hard ceiling 1.5 GB)** |

## Load-time targets

| Moment | Target (SSD) | Target (HDD) |
|---|---|---|
| Start pressed → can move | ≤ 10 s | ≤ 20 s (vision: playable inside 60 s) |
| Load a save | ≤ 5 s | ≤ 10 s |
| Enter or leave an interior | ≤ 2 s behind a door fade | ≤ 4 s |
| Any sync load during play | ≤ 50 ms | ≤ 50 ms |
| Any single async asset load | ≤ 500 ms | ≤ 500 ms |

All of these need testing in Unity. None has been measured.

## Migration path (no disruption to M1)

1. **M1, no package.**
   - Keep `Resources/` and keep `SnowArt.Load` as the only model entry point. Ban new `Resources.Load` calls elsewhere, apart from `Shapes` shader setup.
   - Add a boot-time `SnowArt.Preload(names)` so every load happens before the first frame of play.
   - Fix ADR-01 and ADR-03 (below).
   - Profile boot time and memory once as a baseline.
   - The TD's `Resources/Data/*.json` plan is fine, since it is a handful of small TextAssets.
2. **Switch, at trigger and with James's approval.**
   - Install the package. Check the exact version that supports 6000.6 in Package Manager; it is not verified here.
   - Move the FBX files to `Content/` and mark them with an editor script that uses today's names as addresses.
   - Change `SnowArt.Load` to read from a dictionary that `Addressables.LoadAssetsAsync(label "preload")` fills behind a loading screen. `Spawn` stays synchronous from that cache, so `Town.cs` and `Person.cs` don't change.
   - Hold every handle in one `AssetLoader` and release it on scene exit.
3. **Interiors.** Load each interior with `Addressables.LoadSceneAsync(..., Additive)` and release it with `UnloadSceneAsync` on exit. Weapons and vehicles load per item, with a `Release` in the owner's `OnDestroy`.
4. **Remote or CDN:** not planned. Single-player PC, everything local.

## Loading bugs

| ID | Severity | File:line | Steps | Impact | Suggested fix |
|---|---|---|---|---|---|
| ADR-01 | Medium | `Editor/SnowArtImport.cs:12` | Move or copy any FBX out of `Resources/Art/` (for example, a migration to `Content/`) | The postprocessor silently stops applying. Models re-import with default axis, scale, colliders, tangents and readable meshes. `SnowArt.Orient` hides part of this, but colliders, memory and tangents change | Match a list of art folders, or an asset label or `userData` tag, not one hardcoded path. Fix before any folder move |
| ADR-02 | Low | `SnowArt.cs:124-126` | Give a character the same hex for `skin` and another `SNX_` role | The cache key is `"SNX#"+hex`, so both roles share whichever smoothness was cached first (0.3 vs 0.2) | Put the role's smoothness in the key: `"SNX#"+hex+"|"+smooth` |
| ADR-03 | Medium | `SnowGame.cs:54`, `Town.cs`, `Sfx.cs:244-256` | Press Play | The whole town, every NPC model and 24 synthesized sounds are built in one frame with sync loads. There is no loading screen or progress, and the time is unmeasured. It is a risk for the "playable in 60 s" goal and the no-hitch bar | Profile first (needs Unity test). If it takes more than 1 frame budget, split boot into coroutine steps behind a loading screen and synthesize audio on a worker thread |
| ADR-04 | Low | `SnowArt.cs:29-30`, `Shapes.cs:12-14` | Turn off Domain Reload in Enter Play Mode settings (today `m_EnterPlayModeOptions: 0`, so it is still on) | Static caches keep destroyed runtime Materials and Meshes from the last play session, giving pink or missing objects | Clear the caches in a `[RuntimeInitializeOnLoadMethod(SubsystemRegistration)]` method |
| ADR-05 | Low | `SnowArt.cs:107` | Export a `*_LOD2` mesh (the art bible §6 budgets LOD2) | Anything not named `_LOD1` goes into LOD0, so LOD2 would draw on top of LOD0 and double the triangles | Parse the `_LOD<n>` suffix generically before Blender exports LOD2 |

Note: `SnowArtImport` must keep `ImportStandard` materials. `Remap` needs the material names, even though the imported materials are replaced at runtime.

## Open questions
1. Is a 16 GB RAM / 6 GB VRAM PC the minimum spec, or should the budgets target 8 GB RAM? An 8 GB target would halve the caps.
2. Will interiors (motel room, warehouse, casino) be separate additive scenes or rooms built inside the one town scene? This decides whether the main trigger fires at M4.
3. Will music and voice ever be recorded audio files, or will all audio stay procedural? This changes the audio cap by about 10x.

## Depends on
- **unity-specialist:** `ArtCatalog` decision and the boot sequence.
- **engine-programmer:** loading screen and boot split (ADR-03).
- **performance-analyst / qa-lead:** baseline boot and memory profile on the GTX 1660-class rig.
- **level-designer / world-builder:** whether interiors are separate scenes.
- **technical-director:** approval of the `Resources/Data` JSON plan and the package-approval process.
