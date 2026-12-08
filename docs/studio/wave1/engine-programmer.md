# engine-programmer — Wave 1

**Summary**
- Save/load: one versioned JSON `RunState` per file. A plain-C# serializer in `Sim/Save/` writes it with no reflection and invariant-culture floats. Each slot keeps 1 manual file and 2 rolling autosaves, written atomically (tmp, flush, replace, .bak) with a CRC. Corrupt files fall back to a backup and are never deleted.
- Time: the 7-day run and the 22:00 hard stop go away. The clock runs 24 h. Sleeping at an owned bed ends the day (summary card and autosave). Staying up past 04:00 means you pass out. Daily resets happen at 06:00 whether or not you slept.
- Scene flow (M1): keep the one scene. The states are Title → New/Continue → Play, and "loading" means rebuilding the dynamic objects from `RunState`. I logged 11 bugs in reset, day, scene and timeScale handling. Two block saves: an RNG that can't be saved, and game-over states that would wipe a save.

## 1. What is saved (from `SnowGame` today, M1)

The rule: a save holds **facts**, never objects. We rebuild Spots, Drops, models, cops and benches from data plus `RunState`.

| Persist | Fields (current name → save key) | Notes |
|---|---|---|
| Meta | — → `v, savedAtUtc, playSeconds, buildId, slot, label` | `label` = "Day 4 · $1,240 · Motel" for the slot UI |
| Clock | `day, hour` | `hour` as an exact float |
| Player | `pos` (xyz), `yaw`, `health`, `slot` → `equipped`, `ammo` | Pitch is reset to 0. New: `weaponsOwned[]`, `reserveAmmo` |
| Money | `dirty, clean` | Becomes the Economy module |
| Rep / trust | `rep` | New M1: `customers[] {id, trust, lastOrderDay}` for the 3 trusted regulars |
| Carry | `invCans, invPacks[]` | Becomes `items[] {productId, quality}` once there are two products |
| Packing pref | `mix` | Cheap to keep |
| Stashes | `stash{id: owned, cans, packs[], heat}` | Keyed by string id, never by list index |
| Orders | `orders[] {id, custId, dropId, packs, min, due}`, `orderId, nextOrder, firstOrder` | Save `cust`/`drop` as **ids**, not object refs |
| Phone | `texts[] {from,msg,time,day}` (cap 20), `unread`, `activeJob` | |
| Police (calm only) | `susp`; new `stars` (must be 0), `awareness`, `awarenessT` | Lingering awareness has to survive a reload |
| Daily flags | `bribed`, `vendUsed{v1..v3}` | Reset at 06:00 |
| Raid | `raid {stash, at}` (warning only) | Saving is blocked once the squad has spawned |
| Dealer | `dealer {hired, jailed, stock[], box, timer}` | Dex becomes a story NPC plus crew member |
| Stats | `stats` (today's DayStats) | |
| Story (new) | `flags{}` (e.g. `dex_fronted`, `dex_repaid`, `pistol_bought`), `debtStory` | Replaces `debtPaid` and `strikes` |
| RNG | `rngState` (2×u64) | Needs a replacement RNG, see bug E1 |

**Transient (never saved):** `t, scene, effects, notes, cops` (respawned from `day` and awareness), `searchCop/searchT, lostT, backupT, wanted` (always false when calm), `phoneOpen/phoneApp/phoneSel/phoneRaise, packT, intensity, beat, damageFlash, hurtT`, every Feel field (`recoilP/Y, bloom, springs, aim, sway, trauma, fireBuf, sprintBlend, reloadT, reloadGranted, magDropped, hitT`), `fireT, flashT, punchT, vel, pitch, crouch, bob, fov, onGround, lockClick`, `spots, drops, benchKey, shownModel`, `summaryStats/summaryDay/summaryDue, endText, score`.

Player settings (volume, sensitivity, mute, keybinds) go in a separate `settings.json`, not in a slot.

## 2. Format and code layout

- `Assets/SNOW/Scripts/Sim/Save/` uses an asmdef with `noEngineReferences: true`. It holds `RunState` (POCO DTOs with `float x,y,z` and no `Vector3`), `JsonWriter`/`JsonReader` (~300 lines, hand-written), `SaveCodec` (ToJson/FromJson written out per DTO) and `Migrations`.
- **Why hand-written:** `JsonUtility` is UnityEngine and can't be tested outside Unity. Newtonsoft works too, but it adds a package and relies on reflection, which IL2CPP stripping can break. Explicit codecs give a fixed key order, so the same state always produces the same bytes, which makes diffs and tests easy.
- Floats are written with `ToString("R", CultureInfo.InvariantCulture)`. On a German-locale PC, `1,5` would otherwise corrupt every save.
- Envelope: `{"v":1,"crc":"<crc32 of data>","data":{...}}`. Missing fields take defaults. Unknown fields are ignored.
- **Migrations:** a chain of steps `JsonNode Migrate(int from, JsonNode)` that runs v1→v2→…→current on the parsed tree before decoding. A save from a newer build is refused with a message and never overwritten. Every released version leaves a fixture behind: `Tests/Fixtures/save_vN.json`.

## 3. Slots, files, writes

- **Path:** `Application.persistentDataPath/saves/slot{1..3}/` (on Windows: `%USERPROFILE%/AppData/LocalLow/<company>/<product>`). `companyName` is still `DefaultCompany` and `productName` is `snow`, so **set both before the first public build**: changing them later moves the folder and orphans every save.
- Each slot holds `manual.json`, `auto_a.json`, `auto_b.json` (autosaves alternate between the two), and `*.bak`.
- **Continue** picks the newest valid file across all slots by `savedAtUtc`.
- **Atomic write:** serialize on the main thread (about 20–50 KB, well under 1 ms; needs Unity test), then write `X.tmp` with `FileStream.Flush(true)`, then `File.Replace(tmp, X, X.bak)`. If `X` doesn't exist yet, use `File.Move`. One write queue, so two saves are never in flight at once. The loader ignores `.tmp` files.
- **Corruption:** a load can fail on parse error, CRC mismatch, zero bytes or a future version. When it does, try `X.bak`, then the other autosave, then the manual save, and tell the player plainly ("Slot 2's save was damaged. Loaded the backup from 21:14, Day 5."). The bad file is renamed to `X.corrupt-<utc>`, never deleted.

## 4. When saving is allowed and autosaves

**Calm** means: 0 stars, no search in progress, no raid squad spawned, no conversation open, and on the ground. If a save trigger fires while the player isn't calm, it is deferred until they are.

| Trigger | Type | M1? |
|---|---|---|
| Sleep at an owned bed (motel first) | Autosave plus day summary | M1 |
| Story beats: Dex fronts the bag, Dex repaid, pistol bought, first trusted regular | Autosave | M1 |
| Pause → "Save & Quit to Title", phone "Save" app | Manual | M1 |
| Every 5 real minutes while calm | Autosave | M1 |
| `OnApplicationQuit` | Autosave only if calm | M1 |
| Property bought, raid survived or relocated | Autosave | Later |

Being caught never touches the save, as the vision requires.

## 5. Day/time cycle without the 7-day run

- The clock runs 24 h at about 70 s of real time per game hour, so roughly 28 min per day (design tuning). A day starts at 06:00 instead of the current hard stop at 22:00 (`SnowGame.Play.cs:111`).
- **06:00 rollover** (separate from sleeping): resets `vendUsed` and `bribed`, decays stash heat, frees Dex from jail, and expires stale orders.
- **Sleep** at the motel bed (later at any owned home) between 20:00 and 04:00. It skips to 08:00, fast-forwards the Sim over the skipped hours (Dex sales, heat, awareness fade), shows the summary card and autosaves. Sleep is the only thing that restores full health.
- **Pass out** at 04:00 if you're still awake. You wake at the motel at 11:00, minus 10% of dirty cash, with no strike.
- Marco's opening hours and the order window move to data. Night lighting below dusk needs technical-artist work. Vince's debt becomes story flags, not `DebtOn(day)`.

## 6. Scene flow and loading

- **M1:** keep `SNOW.unity`. The states are Boot, then Title (live orbit over the town), then **New** (`ClearWorld(); NewCampaign(); OpeningWithDex()`) or **Continue/Load** (`ClearWorld(); Apply(RunState)`), then Play.
- Loading is a 0.3 s fade to black, a rebuild of the dynamic objects from `RunState`, one physics step, then the fade back in. `Scene.Over` and `Scene.Results` are removed, and `Summary` becomes `SleepSummary`.
- Split `SnowGame` into `GameSession` (a Sim object that owns `RunState`) and a view. Saving reads `RunState`, never MonoBehaviour fields.
- One `TimeControl` owns `Time.timeScale`, using a set of reasons (Menu, Pause, Loading, Hitstop). Pause also sets `AudioListener.pause`, and focus loss triggers Pause.
- **M3+ (bigger map):** a Boot scene plus an additive Town scene loaded with `LoadSceneAsync` behind a loading screen.

## 7. Round-trip test plan

1. **Unit (Sim, EditMode or `dotnet test`):** fill a `RunState` with every field set to a non-default value, then check encode → decode → deep-equal, and that re-encoding gives byte-identical output.
2. **Fuzz:** 1,000 seeded random states round-trip.
3. **Culture:** run the round-trip under `de-DE` and `tr-TR`.
4. **Migrations:** each fixture `save_vN.json` loads to current with the expected values.
5. **Corruption:** truncated, zero-byte, bad CRC, invalid JSON, future `v`, missing fields, an orphan `.tmp`. Each one must fall back as described in §3 and never throw.
6. **Continuity:** run the Sim N ticks from state S, and compare against saving S, loading, then running N ticks. The results must be equal, which proves the RNG and timers are covered.
7. **PlayMode (needs Unity test):** play the M1 path, save, quit to title, Continue, and compare the `RunState` snapshot. Also kill the process during a write and check the next start.

## 8. Later: drivable cars (M3, note only)

Recommend an **arcade raycast vehicle**: a Rigidbody with 4 suspension raycasts, a custom grip curve, and downforce and steering assist tuned for the chunky cartoon feel. Two reasons. First, cop AI cars can share the same simple controller. Second, `WheelCollider` is finicky at low speed and with light mass ratios, and drifts are hard to make fun with it. The project has no `docs/engine-reference/` for Unity 6.6, so the vehicle and physics APIs are **unverified**. For the save, keep a `vehicles[] {id, model, pos, rot, color, damage, trunk[], stolen}` array reserved in schema v1 now, so M3 doesn't need a migration.

## 9. Bugs

| ID | Sev | File:line | Steps | Impact | Suggested fix |
|---|---|---|---|---|---|
| E1 | High | SnowGame.cs:115 | Any load | `System.Random(C.seed)` can't be saved, and every run plays out identically | Plain-C# `SimRng` (xorshift128+) with its state in `RunState` |
| E2 | High | SnowGame.Play.cs:657,673; SnowGame.cs:400 | 3 strikes or debt short | `Scene.Over` ends the campaign, which conflicts with "never deletes the save" | Remove the strikes and game-over paths; getting caught becomes a cost |
| E3 | Medium | SnowGame.cs:113-135 | Launch, or Continue | `ResetRun` is the only init path and it calls `Say()`. The title screen buzzes twice at launch (Awake:83 plus Enter:445), and a Continue would replay the intro texts | Split into `ClearWorld()`, `NewCampaign()` and `Apply(save)` |
| E4 | Medium | SnowGame.cs:406-418 | Fight at 21:59, sleep | `StartNextDay` doesn't reset `phoneOpen, packT, lostT, backupT, intensity, dealer.timer`, and doesn't clear `effects`: shells, mags and tracers hang frozen in the air during Summary, then fall on the next day | Reset everything that is transient and clear effects at the day change |
| E5 | Medium | SnowGame.Play.cs:295; SnowGame.cs:412 | Heat crosses the raid line after about 21:00 | `raid.at` lands past 22:00, then `raid = null` drops it silently. Heat is still above the line after the night's decay, so a new raid warning fires on frame 1 of the next day | Clamp `at`, or persist the raid across the night |
| E6 | Medium | SnowGame.Play.cs:312,375 | A raid or search sends you to Over | `UpdatePlay` keeps running after `GoTo(Over)`, so `BlackOut` and `Say` can fire on the game-over frame | After each resolve: `if (scene != Scene.Play) return;` |
| E7 | Medium | SnowGame.cs:420-427 | Pause | `GoTo` writes `timeScale` as a side effect of the scene. Audio isn't paused. Nothing pauses on focus loss (`runInBackground: 0` only helps in builds; the Editor keeps the clock running) | `TimeControl` with reasons, `AudioListener.pause`, `OnApplicationFocus(false)` → Pause |
| E8 | Medium | SnowGame.cs:220, Types.cs:20 | Save orders | `Order.cust`/`drop` and `Spot.order` are object references | Add an `id` to each and resolve it on load |
| E9 | Low | SnowGame.cs:85,88 | Scene reload | Awake sets `timeScale=0` and OnDisable sets it to 1. `AutoStart` runs only once per domain, so a reload works only because `SNOW.unity` has a SnowGame | Keep the component in the scene and don't rely on AutoStart for loads |
| E10 | Low | SnowGame.cs:437 | Under 20 fps | The 0.05 s dt clamp makes the game clock run slow | Track `playSeconds` from unclamped unscaled time |
| E11 | Low | SnowGame.Feel.cs:259 | Pause during screen shake | Shake uses scaled `Time.time` while everything else is unscaled, so a future hitstop will freeze the shake | Use the game's own `t` |

## Open questions
1. Should sleeping be required, or optional with pass-out as the only penalty? This decides the hp-regen and fast-forward rules.
2. Are 3 slots right, or should there be one campaign plus an "ironman" toggle?
3. Is saving allowed anywhere when calm, or only at the bed and phone? (I recommend anywhere when calm.)

## Depends on
lead-programmer and technical-director (the Sim split and asmdef layout), game-designer (day length, pass-out cost, autosave beats), narrative (story flags list), ui-programmer (slot, Continue and loading screens), technical-artist (night lighting), qa (fixtures and the PlayMode path).
