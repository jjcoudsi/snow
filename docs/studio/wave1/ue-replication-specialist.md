# ue-replication-specialist — Wave 1

**Summary**
- SNOW keeps its run state as roughly 60 loose fields on one `SnowGame` MonoBehaviour. Game state, presentation and per-frame scratch values are mixed together. Several pieces of game state exist only as object references (`Order.drop`, `Order.cust`, `Raid.squad`, `searchCop`) or only in Transforms and Rigidbodies (tumbling cops). The M1 save can't be written cleanly until this is split.
- Every gameplay roll and every cosmetic roll share one `System.Random`, which can't be saved and always starts from seed 1. Money is `float`. The game clock and timers come from a frame-time value clamped at 0.05 s.
- None of this blocks the M1 build if the Save module defines a plain `RunState` with ids, integer money and saved RNG state first. All co-op items are **later**: the vision does not ask for co-op, but every fix below is also what co-op would need.

Note: my role file is written for Unreal. SNOW is Unity 6, so I use engine-neutral terms (authority, replicated state, ids). No engine networking API is recommended here; that is the unity-specialist's call. Everything below comes from reading the code and needs a Unity test.

## State map (what a save must hold, and where it lives today)

| Bucket | Fields today | Problem |
|---|---|---|
| Persistent run | `day, hour, dirty, clean, rep, strikes, debtPaid, invCans, invPacks, stash{}, mix, orders, orderId, texts, dealer, vendUsed, bribed, raid, health, ammo, slot, stats` | Mixed into the same class as the two buckets below; nothing marks which is which |
| Persistent world | cop `pos/mode/target/hp`, `Order.model` placement, Spot positions | Partly held only in GameObjects, or as references |
| Transient | `notes, effects, decals, intensity, beat, t, benchKey, phoneRaise, recoil*, bloom, springs, fireBuf, lockClick, shownModel, hitT, summary*` | `ResetRun` resets some of these and misses others (for example `hurtT`, `beat`, `t`) |

## Bugs and risks

| ID | Severity | File:line | Steps | Impact | Suggested fix |
|---|---|---|---|---|---|
| REP-01 | Critical (M1) | SnowGame.cs:26,108,115; Play.cs:432-437,514,552,639-641; Feel.cs:76-78,126,176-177,189 | Start a run and buy, pack and sell without shooting. Note which customer and drop come next. Reset, fire 3 shots, then do the same. | One shared `System.Random` drives orders, the dealer arrest roll, the search roll and backup spawns. It also drives cosmetics (spread, recoil yaw, flash, shells, puffs, tumble torque, near-miss sounds). Each shot uses about 12 rolls, so future gameplay outcomes depend on how many cosmetic effects have played. `System.Random` state can't be saved, so a reload re-rolls everything (save-scumming), and two peers would drift apart after the first shot. | Use separate streams: `simRng` (saved; a serialisable integer state such as xorshift or PCG) for gameplay, and an unsaved `fxRng` for cosmetics. |
| REP-02 | High (M1) | SnowConfig.cs:11; SnowGame.cs:115 | Start a new game twice. | `seed = 1` is reseeded on every `ResetRun`, so every new game plays out the same order sequence. | Pick a fresh seed for each new game and store it in the save. |
| REP-03 | High (M1) | SnowTypes.cs:20; SnowGame.cs:346,351 | Save while an order is open. | `Order.drop` is a reference into `drops`, and `cust` is a reference into the static `CUSTOMERS` array. The busy-drop check uses reference equality (`o.drop == d`). After a load these references won't match. Two orders can also come from the same "Brenda" with nothing to tell them apart, and M1's three trusted customers need a stable identity. | Store `dropId` and `customerId`, and look them up on load. |
| REP-04 | High (M1) | SnowTypes.cs:13,20,31; Play.cs:627,629,285 | Load a save before the presentation layer has respawned `Order.model`. | `UpdateCops` dereferences `o.model.transform` and `dex.model` every frame, so a missing model throws a NullReferenceException. The view is required for the game to run. | Keep models in a separate view registry keyed by id, rebuilt from state, and null-safe. |
| REP-05 | High (M1) | SnowTypes.cs:34; SnowGame.cs:36; Play.cs:306,347,591 | Kill a raid-squad cop. Ten seconds later it is removed from `cops`, but `raid.squad` still holds the dead object. | `Raid.squad` and `searchCop` are object references and `Cop` has no id, so neither can be saved. Restoring them on load would create duplicate cops. | Give each cop an `int id` and store `squadIds` and `searchCopId`. |
| REP-06 | High (M1) | Feel.cs:114-127; Play.cs:590 | Shoot a cop dead and save while its body is tumbling. | A tumbling cop's position lives only in its Rigidbody, so `c.pos` is stale. | Don't save `down` cops; let them despawn. If bodies must persist, copy the Rigidbody position back into `c.pos` on settle. |
| REP-07 | High (M1) | SnowGame.cs:29; Play.cs:295,351; SnowTypes.cs:20,34 | Let stash heat cross `raidLine` after 20:00. | `raid.at` is greater than 22, so the raid never resolves. `StartNextDay` sets `raid = null`, and heat that is still high starts a new raid the next morning. `Order.due` and `Raid.at` store only the hour of the day, so an open-ended campaign can't express "tomorrow". | Use one absolute clock, `long simMinutes` (day × 1440 + minute), for all deadlines. |
| REP-08 | Medium | SnowGame.cs:437; Play.cs:109-110,274-277,212-215 | Run at 15 fps. | `dt` is clamped to 0.05 s, so below 20 fps the in-game clock, heat, dealer sales and order gaps all run slower than wall time. `dealer.timer = 0` and `packT = 0` throw away the overflow, so the sale rate depends on frame rate. Two peers at different frame rates would disagree about the time. | Use a fixed simulation tick (for example 20 Hz with an accumulator) and carry the remainder (`timer -= period`). |
| REP-09 | Medium | SnowGame.cs:30,202,208,301; Play.cs:680 | Set `priceBase` to 10.5 in the config. Sell, launder at a rate of 0.8, black out. | `dirty` and `clean` are `float`. Fractional cents build up while `Money()` floors the display, so you can see "$399" while holding 399.6, and `stats` truncates with `(int)`. Above $16.7M, adding $1 is lost, and the vision's kingpin economy will get there. | Store money as `long` cents (or whole dollars) and round once at each multiply. |
| REP-10 | Medium | Play.cs:303-312 | Kill all three raid cops before `raid.at`. | Downed cops are skipped by the arrival check, so `arrived` stays true and the raid still seizes product with no squad left. | Resolve as "raid repelled" when every squad cop is down. |
| REP-11 | Medium (later, co-op) | Play.cs:440,13; SnowGame.cs:36-37,217 | Think through two players. | `pos`, `susp`, `wanted`, `health`, inventory and `searchCop` are single values. `CopSees`, `CopFire` and `LookTarget` assume one player. The shot origin is `cam.transform.position`, which includes head bob, so an authority can't rebuild the shot from saved or shared state. | Move per-player state into `PlayerState[]` and take the shot origin from `pos + eye` without bob. Do not do this in M1, but avoid adding more singletons. |
| REP-12 | Medium | Play.cs:106 | Get stopped and searched. | The early return during a search (1.6 s) freezes the clock, heat and orders. A save made during a search can't hold `searchT` against a cop that has no id. | Block saving during a search or a chase, and only save in `Play` with `searchCop == null && !wanted`. |
| REP-13 | Low | SnowGame.cs:125,247,409 | Add a fourth vending machine. | `vendUsed` keys are hard-coded, so `vendUsed[s.id]` throws KeyNotFoundException. | Build the dictionary from the spots list. |
| REP-14 | Low | Shapes.cs:12-14,203-212; SnowArt.cs:29-30; EditorSettings.asset:27-28 | Turn on "disable domain reload" and press Play twice. | The static material and mesh caches keep materials that were destroyed when play mode exited. `Font.textureRebuilt +=` adds a new lambda each time. This is safe today (options = 0) but breaks once the setting changes. These are asset caches, not save state. | Clear them with `[RuntimeInitializeOnLoadMethod(SubsystemRegistration)]`. |
| REP-15 | Low | SnowGame.cs:46-51 | Mutate a `CUSTOMERS` entry. | The array is `static readonly` but its elements are mutable classes, so a change persists for the whole session. | Make the entries immutable records. |
| REP-16 | Low | SnowGame.cs:440; Sfx.cs:61 | Mute the game, save, quit and reload. | `muted` is a setting, not run state. | Save it in settings (PlayerPrefs), not in the save file. |
| REP-17 | Low | SnowGame.cs:40,396 | Save during the Summary screen. | `summaryStats` refers to the same object as `stats` until the next day starts. | Save only at the start of a day or from the pause menu, and copy the stats. |

## Recommended save shape (for the M1 Save module, plain C# in `Sim/`)
- A `RunState` holding: `seed`, `rngState`, `simMinutes`, `long cashDirty/cashClean`, `rep`, `strikes`, inventory, `Dictionary<string,StashState>`, `List<OrderState{id,dropId,customerId,packs,min,dueMin}>`, `DealerState`, `RaidState{stashId,atMin,squadIds}`, `List<CopState{id,pos,mode,targetNode,hp}>`, `texts`, `vendUsed`, `bribed`, `version`. No `UnityEngine.Object` fields anywhere.
- Store Vector3 values as three floats. Store cop targets as `town.nodes` indices; the town is built the same way every time, with no RNG in `Town.cs`.
- The view rebuilds from `RunState` on load (`OnLoaded()`) and never feeds data back into it.
- Save integrity: add a `version` field and a CRC on the file. For co-op later, the same `RunState` becomes the replicated authority state, and cosmetics stay local.

## Open questions
1. Is co-op ever planned? If not, REP-11 drops to Low.
2. Save anywhere, or only at safe points (motel bed / start of day)? Safe points remove REP-12 and REP-17.
3. What is the save-scum policy: should a reload restore the RNG state exactly (my recommendation), or re-roll?

## Depends on
- **lead-programmer / technical-director**: the module split and the `Sim/` boundary.
- **economy-designer**: the money unit (cents or dollars) and maximum values.
- **gameplay-programmer**: cop ids, the fixed tick and the order and customer ids.
- **unity-specialist**: serializer choice (JsonUtility can't handle Dictionary) and the domain-reload setting.
