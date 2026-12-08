# technical-director — Wave 1

**Summary**
1. Split `SnowGame` into a plain-C# **Sim** (`Snow.Sim` asmdef, `noEngineReferences`, tested with `dotnet test`) that *decides and counts*, plus Unity controllers that *sense, move and draw*. `SnowGame` stays as the single composition root and the only `Update`.
2. Content (products, customers, properties, crew, weapons) moves to JSON under `Resources/Data`. Saves are versioned JSON built only from Sim state, with migrations and fixture tests.
3. Wave 2 does a behavior-preserving port first (10 commits, each one smoke-testable), then the M1 features. Biggest risk: we can't compile Unity here. Mitigation: a dotnet "shadow compile" against the installed 6000.6.12f1 DLLs.

## 1. Layers and the contract between them

| Layer | Folder / asmdef | May use | Owns |
|---|---|---|---|
| Sim | `Scripts/Sim/` · `Snow.Sim` (`noEngineReferences: true`, `autoReferenced: true`) | BCL, `System.Numerics`, Newtonsoft (precompiled ref) | All rules and math, `SimState` (= the save), RNG, clock, defs |
| Runtime | `Scripts/` (rest) · `Snow.Runtime` → refs `Snow.Sim`, `Unity.InputSystem` | UnityEngine | Bodies, physics, LOS raycasts, NavMesh, view models, SFX, HUD |
| Editor | `Scripts/Editor/` · `Snow.Editor` (Editor only) | UnityEditor | Setup, art import, asset creation (PanelSettings, theme) |
| Tests | `C:/Dev/snow/Tests/Snow.Sim.Tests/` (outside `Assets`) | NUnit, net8 | Compiles `Sim/**/*.cs` by glob, `LangVersion 9` to match Unity |

**Runtime → Sim:** (a) *commands*: method calls on module facades that return a result, e.g. `sim.Economy.TryBuy("street_cut")` or `sim.Customers.Deliver(orderId, packIds)`. (b) A per-frame `SimInput` of facts: player position, crouch/sprint, item in hand, and the list of `Sighting {copId, distance, reasons}` from Unity raycasts. Then `sim.Tick(gameDt, input)`.

**Sim → Runtime:** (a) read-only state polled by a `HudModel` builder. (b) A pooled `SimEvent` buffer drained once per frame: `TextReceived`, `Note`, `Cue(sfxId)`, `StarsChanged`, `OrderSpawned/Removed`, `Dispatch{units, toPos}`, `SearchArea{pos, radius}`.

**Rules:** the Sim never holds a Unity object. Entities are referenced by string ids for content and int ids for runtime things. A module reads other modules' state but mutates it only through that module's methods. Dependencies are acyclic: Core ← Defs ← Economy ← Product ← {Customers, Police, Property, Player} ← {Raids, Crew, Story} ← Save. Randomness that affects rules uses `SimRng` (xorshift, serializable state). Visual-only randomness uses `UnityEngine.Random`.

Unity-side controllers are plain classes with `Init/Tick(dt)` that `SnowGame` owns: `PlayerController`, `CombatController` (+Feel), `PoliceDirector`, `WorldView`, `HudView`. I'm not adding more MonoBehaviours, so no script-execution-order problems.

## 2. Modules and M1 scope

| Module | Sim part | Unity part | M1 |
|---|---|---|---|
| Player | health, regen, inventory, loadout | movement, camera | **Build** |
| Combat | weapon defs, ammo, damage, fists | raycast, recoil/feel, tracers | **Build** (fists + pistol) |
| Economy | dirty/clean wallet, prices, laundering, purchases | vend view | **Build** |
| Product | product defs, quality, packaging (0-6 mix) | six-pack visuals | **Build** (2 products) |
| Customers | street haggle, trusted roster, trust, orders | NPC bodies, drop points | **Build** (street + 3 trusted) |
| Police | suspicion, stars 1-3, escape timer, "known" awareness, dispatch | cop bodies, LOS, NavMesh, shooting | **Build** |
| Story | beats/flags, phone texts, Dex opening | speech bubbles, phone | **Build** (linear beat list) |
| Save | DTOs, codec, migrations | file IO, slots | **Build** |
| UI | — (HudModel is Runtime) | UITK HUD + phone | **Build** |
| Property | stash defs, stock, heat, ownership | benches | **Port only** (motel, garage) |
| Crew | crew defs, wage, loyalty, dealer selling | Dex body | **Port** the existing Dex dealer behind a flag |
| Raids | heat → warning → raid decision | squad | **Port + fix bugs, off in M1** (flag). Raids need stars 3+ and burn/relocate (M4) |
| Vehicles | — | — | **Boundary only**: trunk = a Property-style container id; stolen car = a Police reason |
| Casino | — | — | **Boundary only**: Economy `Spend/Earn` with a table-limit cap; no folder yet |

## 3. Data-driven definitions

JSON, one file per kind, in `Assets/SNOW/Resources/Data/` (`products.json`, `customers.json`, `properties.json`, `crew.json`, `weapons.json`, `tuning.json`). Unity loads them as `TextAsset`. Tests read the same files from disk. Ids are `snake_case` and never renamed once shipped, because saves reference them. Example product entry (abstract, game-fiction only):

```json
{ "id": "street_cut", "name": "Street Cut", "basePrice": 30, "demand": 1.0, "heat": 0.6,
  "quality": [1, 3], "look": "can_white", "unlock": "start" }
```

Customer: `id, name, look, kind(street|trusted), favorite, minQuality, budget, schedule[{from,to}], trait, trustTiers[]`. Property: `id, anchor` (Town building id), `capacity, price, cleanOnly, heatDecay`. Crew: `id, role, wage, skill, loyalty, trait`. A `DefsValidationTests` test checks unique ids, that all references resolve and that ranges are sane. Rule tuning moves from `SnowConfig` into a `[System.Serializable] SimTuning` class nested in `SnowConfig`, so Inspector tuning still works. Feel tuning (recoil, FOV) stays in `SnowConfig`.

## 4. Save strategy

- **Format:** JSON through Newtonsoft (`com.unity.nuget.newtonsoft-json`, pinned. Tests use the same 13.0.x NuGet). DTOs are public fields only, with no polymorphism and no Unity types (positions are `{x,y,z}`). Add a `link.xml` that preserves `Snow.Sim` for IL2CPP.
- **Envelope:** `schemaVersion, gameVersion, savedUtc, playSeconds, rng, state{player, economy, product, customers, police, property, crew, story}`.
- **Versioning:** a chain of migrations `vN → vN+1` on `JObject`. Every schema bump commits a fixture `Tests/fixtures/save_vN.json` that must load forever.
- **Safety:** write to a temp file, then `File.Replace` with a `.bak`. If loading fails, try the backup and show a message. It never throws to the player. Files go in `persistentDataPath/saves/` (3 slots + autosave).
- **When:** autosave and manual save only at *safe points* (0 stars, not in a search or conversation). Loading rebuilds the world from defs + state. No scene objects are serialized.

## 5. Top-10 technical risks

| # | Risk | L | I | Mitigation |
|---|---|---|---|---|
| 1 | Unity 6.6 compile can't run here; a Runtime break ships unseen | H | H | `Tools/ShadowCompile` csproj references `C:/Program Files/Unity/Hub/Editor/6000.6.12f1/Editor/Data/Managed/**` (read only) with Unity's define symbols; Sim built as netstandard2.1/C# 9; one risky Unity change per commit; James runs a 5-step smoke checklist per commit. Still **needs Unity test**. |
| 2 | Adding asmdefs breaks the build (`Editor/` folder swallowed into Runtime, missing InputSystem ref) | M | H | Add all three asmdefs in one isolated commit. Reverting means deleting 3 files. |
| 3 | Behavior drifts while porting (prices, order odds, heat) | H | M | Characterization tests copy the current formulas and default values *before* any rule change. Port verbatim, then fix bugs in separate commits. |
| 4 | Save breaks across versions / corruption | M | H | §4: schema version, migrations, fixtures, atomic write + backup, string ids, safe points only. |
| 5 | NavMesh for a code-built town: `com.unity.ai.navigation` is not in the manifest; the bake has to run at runtime | H | M | Spike commit: add the package, `NavMeshSurface.BuildNavMesh()` after `Town.Build`, budget under 500 ms, agents with `updatePosition=false` feeding `cop.pos`. Fallback: A* over `town.nodes` in the Sim (testable). Needs Unity test. |
| 6 | IMGUI → UI Toolkit: PanelSettings/theme/font assets must exist in a world built in code; cursor-lock focus; per-frame GC | M | M | `HudModel` feeds both renderers. `SnowSetup` creates the assets. Migrate one screen at a time, keep an IMGUI fallback toggle until M1 sign-off, and update elements on change only. |
| 7 | Splitting the god object creates circular controller deps (shared `pos`, `health`, `cops`) | H | M | `GameContext` holds the shared refs. Extract leaves first (Feel → Combat → Police → Player). Controllers talk only through the context or events. |
| 8 | Serializer: Newtonsoft in a `noEngineReferences` asmdef, version skew, IL2CPP stripping | M | M | Pinned package, `overrideReferences` + precompiled ref, `link.xml`, a round-trip test for every DTO. Fallback: a hand-rolled JSON writer in the Sim. |
| 9 | Per-frame GC / perf misses 60 fps on a 1660 | M | M | Budgets: Sim tick ≤ 0.5 ms with 20 cops, 0 B allocated per steady frame (asserted in dotnet via `GC.GetAllocatedBytesForCurrentThread`), HUD ≤ 1 ms. Profiler capture per milestone (needs Unity test). |
| 10 | Moving/renaming `SnowGame.cs` loses the script GUID → missing-script object in `SNOW.unity` | L | M | `git mv` with `.meta` and keep the class name. `AutoStart` already recreates the object if it's missing. |

## 6. Bugs confirmed in code

| ID | Severity | File:line | Steps | Impact | Suggested fix |
|---|---|---|---|---|---|
| TD-01 | High | SnowGame.Play.cs:578 (also :573) | Shoot a raid squad cop | `GoHostile` and `AnyCopSees` skip `mode=="raid"`, so the squad never fights back | Raid cops turn hostile when attacked; decide this in Raids Sim |
| TD-02 | High | SnowGame.Play.cs:311-312 | Kill all 3 raid cops before `raid.at` | `arrived` only checks live `raid` cops, so it stays true → product seized + strike | `arrived` requires ≥1 live squad cop at the stash; squad wiped = raid repelled |
| TD-03 | Medium | SnowGame.cs:219, :483-485, :504-506 | Any frame in Play | `LookTarget` copies a list, `Jobs()` rebuilds every frame, `benchKey` string concat every frame → steady GC | Cache; dirty-flag events from Sim |
| TD-04 | Low | SnowGame.Play.cs:550, SnowGame.cs:148 | — | Cop shirt `#3b4f84` vs art bible `#2d3e6b` | Move to look defs |

## 7. Wave 2 commit order (each one leaves the game playable)

1. `build: Snow.Sim asmdef + dotnet test project + ShadowCompile` (empty Sim, 1 smoke test)
2. `build: Snow.Runtime and Snow.Editor asmdefs` (no code change)
3. `sim: core` — SimRng, clock, event buffer, defs loader, JSON for *current* content and SimTuning (same values)
4. `sim: economy + product port` — wallet, launder, inventory, PackValue; SnowGame reads `sim.State`
5. `sim: customers/orders port`
6. `sim: property + crew + raids port` (bugs kept, tests mark them `[Explicit]` known-bad)
7. `sim: police rules port` (suspicion/wanted state machine; perception stays in Unity)
8. `sim: day flow + story/phone port`
9. `refactor: split partials into controllers` — SnowGame.cs becomes the composition root (< 300 lines)
10. `save: v1 codec, slots, migrations, fixtures` → tag `pre-m1`
11. `fix: TD-01, TD-02` with tests
12. M1 features, in the order the producer sets: open campaign + fists/$200 → 2 products → stars 1-3 + "known" (+ NavMesh spike as its own commit) → 3 trusted customers → Dex opening → gun purchase → UITK HUD → save v2

## Open questions
1. May a later wave run Unity in `-batchmode` to compile, or is the shadow compile the ceiling?
2. Are raids switched off in M1 (my recommendation), or kept on with the bug fixes?
3. Is saving allowed only at safe points (0 stars), or anywhere?

## Depends on
lead-programmer (controller split detail), game-designer / economy-designer (def fields and M1 numbers), systems/AI programmer (NavMesh spike), ui-programmer + ux-designer (HudModel and UITK), producer (final ordering of M1 commits), qa-lead (per-commit smoke checklist).
