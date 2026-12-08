# network-programmer — Wave 1

**Summary**
- SNOW is single player now, but the README promises co-op on Netcode for GameObjects (NGO). Fixing that later means a rewrite. Following six rules from M1 on costs almost nothing.
- Today all run state is private fields on one `SnowGame` MonoBehaviour. The game has exactly one player, input is read deep inside the rules, and one RNG stream feeds both gameplay and cosmetics. Those are the four biggest blockers (table below).
- This doc builds no networking. It sets the rules for the Wave 2 `Sim/` split, plus a 12-point review checklist for lead-programmer.

## Target model (for later, so M1 code fits it)
- **Host-authoritative NGO.** The host runs the `Sim` and clients send commands. The host replicates snapshots of world state, plus each player's own private state.
- **No lockstep, so floats don't need to match across machines.** Only the host decides outcomes. Seeded RNG exists for save/load, replays in tests and debugging, not for peer sync.
- **Each client predicts only its own movement and view feel.** Economy, police, customers and combat results stay authoritative on the host.
- Design latency: 150 ms round trip. Sim tick: **20 Hz (50 ms)**, in `SnowConfig`, not in code.

## The rules (apply from M1)

| # | Rule | What it means in code |
|---|---|---|
| R1 | **State lives in `Sim/` as plain data** | `SimState` = plain C# classes/structs, `[Serializable]`, no `UnityEngine` types. Use ints/enums for ids, a `SimVec3` (or float x,y,z) for positions. The save system serializes this same object, so save/load and replication share one shape. |
| R2 | **Every change is a command** | The view/input layer never writes state. It builds commands like `BuyItem{playerId,shopId,itemId}`, `OfferDeal{playerId,customerId,productId,price}`, `Punch{playerId,tick,origin,dir}`, `Fire{...}`, `PackStart/Stop`, `Store`, `Launder{machineId,amount}`, `Bribe`, `HireCrew`, `SetMix`, `PayDex`. `Sim.Apply(cmd)` checks it (range, cash, cooldown, ownership) and returns accept/reject. Each command is a small struct with a `playerId`, so it could go over an RPC unchanged later. |
| R3 | **Sim owns a seeded, serializable RNG** | Use our own PCG/xorshift with its `ulong state` stored in `SimState` (`System.Random` state can't be saved), and never use `UnityEngine.Random` in `Sim/`. Cosmetics (sway, muzzle flash, puffs, shell kicks) get a **separate** view RNG, so adding a particle can't change who gets arrested. Give each subsystem its own stream (police, customers, combat) so adding a feature in one doesn't shift the others. |
| R4 | **No game state in MonoBehaviours or statics** | MonoBehaviours read `SimState` and draw it. Statics hold read-only data only (definitions, caches of meshes/materials). If it must survive save/load or be seen by another player, it belongs in `SimState`. |
| R5 | **Per-player vs world split** | Each player is a `PlayerState` in `SimState.players[]`, keyed by `playerId`. Nothing assumes "the player". Split shown below. |
| R6 | **Time is sim ticks** | `Sim.Tick()` runs at a fixed rate. Clocks and timers are `int` ticks (or game-minutes derived from ticks), not `Time.deltaTime` floats. The sim publishes **events** (`DealDone`, `StarsChanged`, `SearchStarted`, `TextReceived{playerId}`) that UI/SFX consume. The sim never calls `sfx.Play` or `AddNote`. Pause becomes a view/menu state and does not use `Time.timeScale` (a co-op host can't freeze the world for one player). |

### Per-player vs world state

| Per player (`PlayerState`) | Shared world (`WorldState`) |
|---|---|
| position/yaw (client-predicted, host-checked), health, loadout, ammo | clock, day, weather |
| wallet: dirty + clean cash | property ownership, stash contents and stash heat (M4: per property) |
| carried inventory (cans, packs, guns) | cops: positions, modes, squads, raids |
| **stars, suspicion, "known" level, last-seen position** | world alert level (citywide 4-5 star response) |
| phone: texts, unread, active job, mix setting | customers: trust, schedule, open orders (an order is *assigned to* a playerId) |
| rep with each trusted customer *(open question 1)* | crew (Dex etc.), wages, vending-machine laundering caps |
| | story flags (Dex arc), RNG streams |

Stars belong to each player: the one who punched the cop is the one hunted. Cops are world entities that each target one `playerId`.

## Biggest co-op blockers in current code

| ID | Severity | File:line | Steps | Impact | Suggested fix |
|---|---|---|---|---|---|
| NB-01 | Critical | `SnowGame.cs:28-44`, `SnowGame.Play.cs:13-15` | Read the fields | All run state (cash, inventory, stars, cops, orders, stashes) is private fields on the `SnowGame` MonoBehaviour. Nothing can serialize, replicate or unit-test it. Save/load (M1) is blocked for the same reason. | Move it into `Sim/SimState` (R1). M1 save writes that object. |
| NB-02 | Critical | `SnowGame.cs:30-36`; `SnowGame.Play.cs:13, 573-580, 597-608, 634-641` | Read `AnyCopSees`, `GoHostile`, `UpdateCops`, `CopFire` | There is exactly one player. `pos`, `health`, `dirty`, `invPacks`, `susp`, `wanted` are singletons. Cops chase, see and shoot "`pos`", and `GoHostile` makes every cop within 60 m hostile to the one player. | `PlayerState[]` plus a `targetPlayerId` on each cop. Sight and stars are worked out per player (R5). Do this as part of the M1 stars rewrite. |
| NB-03 | High | `SnowGame.Play.cs:162-229, 247-259`; `SnowGame.cs:258-339` | Read `UpdatePlay`, `Interact` | Input polling (`SnowInput.Held/Pressed`) and the rules are mixed together. `Interact()` spends cash and moves stock directly. There is no point where a client's intent could be checked by a host. | Input layer → command structs → `Sim.Apply` (R2). `Interact` becomes several commands. |
| NB-04 | High | `SnowGame.cs:108, 115`; `SnowGame.Feel.cs:76-78, 130, 176-177, 189`; `SnowGame.Play.cs:432, 437, 514, 639-641` | Add a muzzle-flash particle, then replay the same seed | One `System.Random` serves both gameplay (orders, arrests, searches, cop accuracy) and cosmetics (recoil sway, flash rotation, puffs, near-miss sound position). Any visual tweak changes gameplay outcomes. Its state can't be saved, and it is reset to `C.seed` every run (`:115`), so every run starts the same. | Serializable sim RNG per subsystem plus a separate view RNG (R3). Seed is stored per save and new games get a fresh seed. |
| NB-05 | High | `SnowGame.cs:426, 437`; `SnowGame.Play.cs:109-111, 262-266, 274` | Run at 30 vs 144 fps | Rules step on a variable frame `dt` clamped to 0.05 s. Day clock, order gaps, heat and dealer timers depend on frame rate, and the game pauses through `Time.timeScale`. | Fixed `Sim.Tick()` at 20 Hz with an accumulator. Timers count in ticks. Menu pause skips ticks in single player only (R6). |
| NB-06 | High | `SnowTypes.cs:12-13, 20, 31, 40, 46` | Read the types | The "plain data" types hold `Person`, `Transform`, `GameObject`, `Color` and `LineRenderer`. They can't be serialized and they tie rules to the scene. | Data holds ids. The view keeps an `id → GameObject` map. `Note`/`Effect` move to the view. |
| NB-07 | Medium | `SnowGame.cs:189-197, 267-333`; `SnowGame.Play.cs:655, 672` | Read `Say`, `Interact`, `ResolveSearch` | State changes call `sfx.Play`, `AddNote` and `Destroy` inline, so feedback can't be sent to the right player. | The sim emits an event list each tick, and the view turns events into SFX and notes for the local player (R6). |
| NB-08 | Medium | `SnowGame.Play.cs:428-457, 440, 477-487` | Read `Fire`, `Punch` | Hit checks use `cam.transform.position` plus spread rolled on the same machine. In co-op, a client could claim any hit. | `Fire/Punch` commands carry tick, origin and direction. The host rewinds cop positions ≤150 ms, re-tests the hit and rolls spread itself. M1 only needs the command shape. |
| NB-09 | Medium | `SnowGame.Play.cs:86-94, 197, 443, 570` | Read `Blocked`, `LineBlocked`, `CopSees` | Rules call `Physics.*` and `CharacterController.Move` directly. That works on an NGO host, but `Sim/` can't then be tested without Unity. | Put an `IWorldQuery` interface (line of sight, overlap, raycast) in `Sim/`, implemented by Unity physics in the view. Tests use a fake. |
| NB-10 | Low | `SnowTypes.cs:30`; `SnowGame.cs:354, 363-371`; `SnowGame.Play.cs:596-599` | Read the mode/id strings | Cop modes, stash keys and job ids are strings (`"hostile"`, `"order"+id`). That's fragile across save versions and wastes bandwidth. | Enums for modes. Int ids, plus string ids for data definitions. |
| NB-11 | Low | `SnowGame.cs:54-58` | Load any scene | `AutoStart` makes one singleton game object. In NGO, the NetworkManager must own the spawn order. | Keep it for M1. Later, the bootstrap scene creates the NetworkManager and the session. |

Not blockers: `SnowArt` caches (`SnowArt.cs:29-30`), the `Sfx` synth statics and the `CUSTOMERS` look table (`SnowGame.cs:46`) are read-only or view-only, which fits R4. No `UnityEngine.Random` call exists anywhere today.

## M1 vs later
- **M1 (do now):** R1-R6 in every new `Sim/` module. Fix NB-01 to NB-07 and NB-10 as part of the Wave 2 split. Use `PlayerState[]` with length 1, and add a save version number.
- **Later (when co-op is scheduled):** NGO transport, snapshot format, bandwidth (target ≤ 8 KB/s per client at 20 Hz), host-side rewind (NB-08), lobby, join-in-progress (the joiner gets a full `SimState` snapshot, the same bytes as a save), and fixing NB-11.

## Code review checklist (for lead-programmer)
1. Does any `Sim/` file `using UnityEngine`? → reject.
2. Is a new piece of state added outside `SimState`, as a MonoBehaviour field or a mutable static? → reject.
3. Does any state change happen outside `Sim.Apply(command)` or `Sim.Tick()`? → reject.
4. Does the command carry `playerId` and validate cash, range, cooldown and ownership itself (not trust the caller)?
5. Is state per-player but stored as a singleton, or world state stored on a player? Check against the split table.
6. Any `UnityEngine.Random`, `System.Random`, `Guid.NewGuid` or `DateTime.Now` in `Sim/`? Use the sim RNG stream.
7. Does cosmetic code draw from the sim RNG? → use the view RNG.
8. Any `Time.deltaTime`/`Time.time` in rules? Timers must count in ticks.
9. Does the rule call `sfx`, UI or `Destroy` directly? It should emit an event instead.
10. Is state holding a reference to a `GameObject`/`Transform`/`Component`? Store an id instead.
11. Is state still serializable, and if a saved field changed, is the save version bumped with a migration?
12. Is there a plain unit test that runs the rule from a seed and gives the same result twice?

## Open questions
1. In co-op, do players share one wallet, rep and crew ("same empire"), or does each have their own and trade? This changes the split table above.
2. Is the target 2-player or up to 4? This sets bandwidth and the cop budget per player.
3. Can a solo save be loaded into co-op later? If yes, the save format and `SimState` must be the same from M1.

## Depends on
- **lead-programmer / technical-director:** approve the `Sim/` layout, the tick rate and the command pattern for the Wave 2 split.
- **gameplay-programmer:** owns the commands, and must keep stars/suspicion per player when building stars 1-3.
- **engine-programmer:** the fixed-tick loop and the `IWorldQuery` interface.
- **save/tools programmer:** the save writes `SimState` with a version number.
- **security-engineer:** host validation bounds for `Fire/Punch` (later).
- **game-designer:** answer open question 1.
