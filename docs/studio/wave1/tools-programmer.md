# tools-programmer — Wave 1

**Summary**
- Every cheat is a **text command** (`stars 3`, `cash dirty 500`) that runs through one `DevCommands` registry in `Sim/Dev/`. The IMGUI panel, the Editor menu, EditMode tests and the headless SimRunner all call that same registry.
- Rule commands only touch `GameState` through the Sim services (wallet, inventory, wanted, trust, clock). World commands (spawn, teleport, god mode, gizmos, save files) go through one Unity-side interface, `IDevWorld`.
- The panel opens with **F1** and only exists in the Editor and Development builds. Adding AI Navigation 2.0.17 stays behind James's package approval, and lead-programmer commits it.

## 1. Where the code lives (follows lead-programmer's layout)

| File | Owner | Build | Contents |
|---|---|---|---|
| `Scripts/Sim/Dev/DevCommand.cs` | tools | all (pure C#) | `IDevCommand`, `DevArgs`, `DevResult` |
| `Scripts/Sim/Dev/DevCommands.cs` | tools | all | registry, parser, `Run(GameState, IDevWorld, string)`, help text |
| `Scripts/Sim/Dev/StagePresets.cs` | tools + game-designer data | all | the starting state for each stage and story beat |
| `Scripts/Game/Debug/DevPanel.cs` | tools | `#if UNITY_EDITOR \|\| DEVELOPMENT_BUILD` | IMGUI window, console line, log |
| `Scripts/Game/Debug/UnityDevWorld.cs` | tools | same `#if` | implements `IDevWorld` using CopDirector, SaveStore and the player motor |
| `Scripts/Game/Debug/DevViews.cs` | tools | same `#if` | cop cones, awareness labels, director log overlay |
| `Scripts/Editor/SnowDevMenu.cs` | tools | Editor asmdef | `SNOW/Dev/*` menu items |

`SnowSetup.cs` stays as it is: its job is first-open setup, and mixing cheats into it would blur that. The Sim/Dev code compiles into every build because tests and SimRunner need it. Nothing calls it in a release build, because the panel and the `UnityDevWorld` are compiled out there.

## 2. Command pattern

```csharp
namespace Snow.Sim.Dev {
  public interface IDevCommand {
    string Name { get; }            // "stars"
    string Usage { get; }           // "stars <0-5>"
    bool NeedsWorld { get; }        // true = needs IDevWorld (unavailable headless)
    DevResult Run(GameState s, IDevWorld w, DevArgs a);   // never throws; validates and returns Ok/Error text
  }
  public interface IDevWorld {      // Unity side; SimRunner passes a NullDevWorld
    bool Teleport(string place); void SpawnCop(int count); void SpawnStreetCustomer();
    bool God { get; set; } bool Invisible { get; set; }
    bool Save(int slot); bool Load(int slot); bool DeleteSlot(int slot);
    void SetView(DevView v, bool on);   // CopCones, Awareness, DirectorLog, NavMesh(later)
  }
}
```

Rules:
1. A command **never writes a field directly**. It calls the same service method the game uses, for example `wallet.Earn`, `wanted.ForceStars`, `trust.Set` or `clock.SetHour`, so every invariant holds: whole-dollar ints, no negative money, stars clamped 0-5. Where no method exists yet, I write down the interface and hand it to the owner (section 5).
2. Every command pushes `SimEvent(Note, "DEV: stars 3")` and sets `GameState.Meta.CheatsUsed = true`. The save keeps that flag, so playtest data and analytics can leave out cheated runs.
3. Randomness comes only from the state's `IRandom`, so `seed 1` followed by the same command list always gives the same run. QA can paste the command list into a bug report as an exact repro.
4. Tests set up their fixtures with it: `DevCommands.Run(s, null, "product street 5 q3")`. SimRunner bots are lists of command strings, for example `skipto 2; cash dirty 2000; trust brenda 80`.
5. A world command run headless returns `Error("needs world")`. It never crashes.

## 3. Command list

| Command | Example | Layer | M1? |
|---|---|---|---|
| `cash dirty\|clean <n>` (negative takes money away, floor 0) | `cash clean 1000` | Sim: Wallet | M1 |
| `product <id> <count> [q0-q6]` | `product beach 4 q5` | Sim: Inventory (refuses unknown ids and lists the valid ones) | M1 (street, beach) |
| `stars <0-5>` | `stars 2` | Sim: WantedSystem.ForceStars (4-5 accepted, logged as "no response until M2") | M1 for 0-3 |
| `known on\|off [secs]` | `known on 300` | Sim: Wanted.Known timer | M1 |
| `trust <customer> <0-100>` | `trust brenda 80` | Sim: Trust | M1 |
| `time <0-24>` / `day <n>` | `time 21.5` | Sim: GameClock (the Unity side drives the sun from the clock) | M1 |
| `pistol give\|take [ammo]` | `pistol give 36` | Sim: Loadout | M1 |
| `skipto <stage>[.<beat>]` | `skipto 1.dex_paid` | Sim: StagePresets (applied to a fresh `GameState`) | M1 beats only; stages 2-6 later |
| `seed <n>` | `seed 42` | Sim: restarts the run with that seed | M1 |
| `tp <place>` | `tp motel` | World | M1 |
| `cop [n]` / `customer` | `cop 2` | World: spawns at the nearest NavMesh point 15 m ahead, out of view | M1 |
| `god` / `invisible` | `god` | World (health never drops; cops never see you) | M1 |
| `save <1-3>` / `load <1-3>` / `wipe <1-3\|all>` | `save 2` | World: SaveStore, `dev_N.json` slots kept apart from the player's slots | M1 |
| `view cones\|aware\|director\|nav` | `view cones` | World: DevViews | M1 (`nav` comes later) |
| `raid <property>` | `raid motel` | Sim: RaidSystem | later (M4). Returns "raids off in M1" |
| `help [cmd]`, `last` (repeat), `log copy` | | panel | M1 |

Teleport names come from data, not hard-coded coordinates: `motel, garage, docks (Marco), police (Pike), dex, diner, apts, laundro, apts2, arcade, shops, park, beach`, plus `v1-v3` for the vending machines. `UnityDevWorld` reads them from the interactables and drops (`Town.buildings`, `MakeSpots`, `MakeDrops` in today's code), so new places show up without anyone editing the list.

`wipe all` asks twice in the panel ("press again to delete 3 dev saves") and opens a dialog from the Editor menu. It only ever deletes `dev_*` files.

## 4. UI (IMGUI, dev-only)

- **F1** toggles the panel. While it is open the cursor is unlocked and player input is blocked. Time keeps running unless the **Pause sim** checkbox is ticked. Esc closes the panel before it reaches pause.
- A 440 × 600 px window docked on the right, with 5 tabs: **Player** (cash, product, pistol, god, tp), **Police** (stars, Known, cop, invisible, views), **People** (trust sliders for the 3 trusted customers, spawn customer), **World** (time, day, seed, skipto), **Save** (slots 1-3, wipe).
- Every button runs the text command it shows. Clicking "Stars 2" runs `stars 2`, so the log is always a replayable script.
- Underneath sits a console line with history (Up and Down arrows), Tab completion over command names and place or customer ids, and the last 50 lines of output in red for errors and green for success. **Copy log** puts the commands on the clipboard so they can be pasted into a bug report.
- No allocations per frame: the styles are cached and the log uses a fixed ring buffer (code-review rule 6).
- **Views:** cop sight cones are drawn as a pooled LineRenderer fan, one per cop, sized from `PoliceTuning`. Awareness shows as a world-to-screen label above each cop (`SEARCH 64%`). The director log is a corner list of the last 20 director and Sim events with timestamps and the reason each one fired (for example "quiet 118 s → street event"). That needs the event director to push a `SimEventKind.Director` event with a reason string.

## 5. Interfaces I need from owners (not added by me)

| Need | Owner |
|---|---|
| `K.F1` in `SnowInput.cs` (no F keys exist today) | engine-programmer |
| A `SnowGame.InputBlocked` flag that UpdatePlay and the global `M` mute check | unity-specialist |
| `WantedSystem.ForceStars(int)`, `Known.Set(float)` | ai-programmer |
| `Trust.Set(id, v)`, `Loadout.Grant/Revoke`, `Inventory.TryAdd` with a quality | gameplay-programmer |
| `GameClock.SetHour/SetDay`, `GameState.Meta.CheatsUsed` | lead-programmer |
| `SaveStore` that accepts a slot name prefix (`dev_`) | engine-programmer |
| A `SimEventKind.Director` event with a reason | owner of the event director (game-designer spec) |
| `StagePresets` numbers for each M1 beat | game-designer / systems-designer |

## 6. Editor menu (`Scripts/Editor/SnowDevMenu.cs`)

- **Play mode only.** A `[MenuItem(..., true)]` validate function returns `EditorApplication.isPlaying`. The items are: `SNOW/Dev/Give $1000 Dirty`, `Stars/0..3`, `Clear Known`, `Teleport/<place>` (the common 6), `Toggle God Mode`, `Save Dev Slot 1`, `Load Dev Slot 1`. Each item calls `DevPanel.Instance.Run("<command>")`, the same path the panel uses.
- **Any time:** `SNOW/Dev/Open Save Folder` (`EditorUtility.RevealInFinder(Application.persistentDataPath)`), `SNOW/Dev/Delete Dev Saves…` (confirm dialog), and `SNOW/Dev/Start Next Play At Stage…`. The last one stores a `skipto` string in `SessionState`, and the panel runs it once after the run starts. That cuts iteration on stage-2 work from about 30 minutes to about 5 seconds.
- `SNOW/Dev/Check Packages` logs whether AI Navigation, the Test Framework and the IDE package are present, with their versions.
- No keyboard shortcuts on menu items for now, so they cannot clash with Unity's own.

## 7. Adding AI Navigation (if adopted)

1. **Ask James first.** Packages are an ask-James gate. The request is `com.unity.ai.navigation` **2.0.17** (the version unity-specialist found). I can't confirm it against this editor from here, so it **needs Unity test**.
2. Once James says yes, lead-programmer, who owns `Packages/`, adds `"com.unity.ai.navigation": "2.0.17"` to `Packages/manifest.json`. `com.unity.modules.ai` is already there. Unity resolves the package and rewrites `packages-lock.json`, and both files are committed together.
3. Add the `Unity.AI.Navigation` reference to `Snow.Game.asmdef`. The Editor asmdef only needs it for the nav view.
4. engine-programmer owns `World/TownNavMesh.cs`, which builds the NavMesh at runtime after `Town.Build` (in `Start`, not `Awake`, because of issue NAVB-39). My part: the `SNOW/Dev/Check Packages` menu item, `view nav`, which draws `NavMesh.CalculateTriangulation()` edges, and a PlayMode smoke test that checks "the NavMesh exists and a cop path from the motel to the police station is complete".
5. Rollback: delete the line, let the lock file regenerate, and run the cops on today's axis sliding again. Wave 2 keeps the `CopAgent` mover behind an interface so this stays possible.

## 8. Findings

| ID | Severity | File:line | Steps | Impact | Suggested fix |
|---|---|---|---|---|---|
| T-01 | Low | SnowGame.cs:440 | Type "m" into any future text field (dev console, naming a save) | `M` mutes the game in every scene, whatever has focus | Skip the global hotkeys while `InputBlocked` is set or an IMGUI text control has keyboard focus |
| T-02 | Low | SnowInput.cs:10 | Bind a dev key | The `K` enum has no F keys or backquote, so the panel can't be opened without editing an engine-owned file | Add `K.F1` (engine-programmer) |

## Open questions
1. Is F1 OK as the panel key, or should it be backquote? Backquote sits in a different place on non-US keyboards.
2. Should a Development build ship to outside playtesters with the panel enabled, or only `CheatsUsed` logging? My recommendation: panel enabled, flag logged.
3. Does James approve AI Navigation 2.0.17 and the Test Framework package?

## Depends on
lead-programmer (asmdefs, `GameState.Meta`, `Packages/`), ai-programmer (Wanted and Known setters, cop tuning for the cones), gameplay-programmer (Wallet, Inventory, Trust and Loadout methods), engine-programmer (`K.F1`, the SaveStore slot prefix, TownNavMesh), unity-specialist (InputBlocked), game-designer / systems-designer (stage preset numbers, event director spec), qa-lead and devops-engineer (tests and SimRunner using the command strings).
