# security-engineer — Wave 1

**Summary**
- SNOW is single player, so cheating hurts no one. The risk is **integrity**: lost saves, broken economies, and states the player can't recover from. No money duplication was found in today's code. The traps are NaN or negative money, float money, an unsellable zero-product pack that M1 street selling could turn into a money printer, and the way raids resolve.
- Save system rules: atomic temp+replace writes, one backup slot, SHA-256 checksum, a version field, and a validator that clamps and repairs. JSON only. No BinaryFormatter, no type names. A failed load must never crash.
- Sim/ tests must assert that money is finite, whole cents and never negative, that items are conserved across every transfer, and that save → load → save gives the same bytes.

Scope: everything under `Assets/SNOW/Scripts/*.cs` was read. There is no file IO, PlayerPrefs or serializer yet (only `Editor/SnowSetup.cs` uses `File.Exists`). `Packages/manifest.json` has no test framework. Nothing here has been run, so every fix needs a Unity test.

## 1. Audit: money and duplication

Checked and clean (no duplication found):
- Store/take stock: `SnowGame.cs:271-282`. It moves everything. Take only runs when the bag is empty and is capped by the carry limits.
- Order payout: `SnowGame.cs:324-333`. Indexes are removed high to low, each pack is paid once, and the order is removed in the same call.
- Dealer handover and collection: `SnowGame.cs:315-319`, `SnowGame.Play.cs:272-283`. Stock is moved, not copied. Box is paid out, then zeroed.
- Pike bribe: limited to once a day by `bribed` (`SnowGame.cs:292`).
- Debt payment: `SnowGame.cs:399`.

| ID | Severity | File:line | Steps | Impact | Suggested fix |
|---|---|---|---|---|---|
| SEC-01 | Medium | `SnowGame.cs:208-209` | Get `dirty`/`clean` to NaN (bad save, a future divide by zero), or call `Spend` with a negative amount | With NaN, `dirty + clean < a` is false, so **every purchase succeeds forever**. A negative `a` adds cash. A negative `dirty` makes `d = Min(dirty, a)` negative, which raises dirty while draining clean. | `Spend`/`SpendClean` reject any `a` that is not finite or is below 0. Money lives in one `Wallet` in Sim that can never go negative. |
| SEC-02 | Medium | `SnowGame.cs:30`, `SnowTypes.cs:36`, `SnowGame.cs:208` (`(int)a`) | Reach the kingpin stage, above $16.7M | `float` loses whole dollars above 2^24. `dealer.box` is an `int` while cash is a `float`, and `stats` truncates. Totals drift. | Store all money as `long` cents. Convert to text only in the UI. |
| SEC-03 | Medium (M1) | `SnowGame.cs:297-304`, `:409` | When saves exist: launder to the cap, save, reload | Today `vendUsed` only resets at `StartNextDay`. If it is not saved with a day stamp, every reload (or any new "sleep" action) resets the cap to $450 per machine, which skips the laundering bottleneck. `bribed` has the same problem. | Persist `vendUsed`, `bribed` and every per-day limit along with `lastResetDay`. Reset only when the in-game day number changes, never on load. |
| SEC-04 | Low | `SnowGame.cs:240`, `:247`, `:299`, `:363`, `SnowGame.Play.cs:211` | Load a save that is missing `"garage"` or `"v2"` | `KeyNotFoundException` on the first frame, so the save can't be loaded | Read with `TryGetValue` and a default. The validator fills in every id the content defines. |
| SEC-05 | Medium (M1) | `SnowGame.Play.cs:216-222`, `SnowGame.cs:206` | Set the mix to 0 and hold F | A pack with no product costs $3 (`sodaCost`), is worth $10 (`PackValue(0)`), makes no heat and can't be seized (`Play.cs:654`, `:671` only remove `s>0`). It is safe today only because orders need min ≥1 (`SnowGame.cs:350`) and Dex only takes `s>0` (`:318`). If M1 street buyers accept any pack, it prints about **$320 per real minute** at no risk. | Street buyers refuse product-free packs ("that's just soda"), or their sale value is ≤ cost. Add a Sim test: selling a zero-product pack is never profitable. |
| SEC-06 | Medium | `SnowGame.Play.cs:309-312`, `:662-676` | Kill the raid squad, or make them go hostile | `arrived` stays true when no cop is left in `"raid"` mode, so product is seized and a strike is added even if you win. This breaks item conservation for "fend them off". (The vision lists the same bug.) | Raids end in an explicit result: `Seized`, `Repelled` or `Empty`. A repelled raid seizes nothing and burns the site. |
| SEC-07 | Low | `SnowGame.Play.cs:293-297`, `SnowGame.cs:412` | Let a stash hit the raid line after 20:00 | The raid time `at = hour + 2` falls after 22:00, and `StartNextDay` sets `raid = null`, so the raid is skipped and heat only drops by 30 | Keep pending raids across the day change (and in the save) |
| SEC-08 | Low | `SnowGame.cs:332`, `:335`, `SnowGame.Play.cs:268` | Complete orders | Reputation has no upper limit and gains +1 whatever the order size. Tess's text fires again every time rep climbs back to 3. | For M1 trust: per customer, clamped to 0-100, gain scales with order value, one gain per customer per in-game day, the unlock text fires once (flag saved) |
| SEC-09 | Low | `SnowGame.cs:115` | Save and reload before a search or dealer roll | `System.Random` can't be saved without BinaryFormatter. A reload either rerolls the outcome or replays it exactly from the fixed seed. | Use your own PRNG in Sim (PCG32 or xorshift64) with its `ulong` state saved |
| SEC-10 | Medium (M1) | `SnowGame.Play.cs:106`, `:644-660`, `:316-329` | Save during a stop-and-search or a chase, then reload | `searchCop`, `wanted`/stars, the raid timer and lingering awareness exist only in memory, so a reload is a free escape | Allow saves only at safe points: 0 stars, no search, no raid window, not in combat. Otherwise save that state too. |

Sweep advice for SEC-01: every `+=`/`-=` on `dirty`, `clean`, `dealer.box`, `invCans`, `sh.cans` and `rep` should go through Sim methods that check their inputs. There are about 25 sites today.

## 2. Save system rules (M1)

**Format and safety (non-negotiable)**
1. Data is plain JSON only (`JsonUtility`, or a hand-written reader in Sim). **No BinaryFormatter, NetDataContractSerializer, SoapFormatter or `LosFormatter`**, and no Newtonsoft `TypeNameHandling` other than `None`. The save never stores type names, assembly names, delegates, `Type.GetType` strings or script paths.
2. DTOs are sealed, flat `[Serializable]` classes made of primitives, strings and lists. Each save type is a class with no polymorphism. Save data never names a method to call, an asset path to load, or code to run. Ids are looked up in a fixed content table, never by reflection.
3. Strings have length limits (ids ≤ 64, names ≤ 64), and lists have size limits (packs ≤ 10,000, texts ≤ 50). Reject a file over 5 MB before parsing it.

**File layout and writing**
- Write to `Application.persistentDataPath/saves/slotN.json`, keeping `slotN.bak` next to it.
- Write in this order: serialize → `slotN.tmp` → `FileStream.Flush(true)` → `File.Replace(tmp, json, bak)`. On the first save, `File.Move(tmp, json)`. The live file is never half-written.
- Only one save at a time. Don't save while one is already running.
- Envelope: `{ "magic":"SNOWSAVE", "version":1, "gameVersion":"…", "savedAtUtc":"…", "sha256":"<hex of payload>", "payload":{…} }`.

**Loading order**
1. Read the file. If it is missing, empty, too large, fails to parse, has the wrong magic or the hash doesn't match, it counts as **corrupt**. Try `.bak` next. If both fail, show "This save is damaged" with **Start new** and **Keep file**. Never delete the file or crash.
2. `version` > current → refuse ("made by a newer SNOW"). `version` < current → run migrations step by step (v1→v2→…) on the DTO, after copying the original to `slotN.v<old>.bak`.
3. **Validate and repair** (log every fix):
   - Money: not finite → 0. Below 0 → 0. Above the cap (`long` max / 4) → cap.
   - Counts (cans, packs, ammo, stock): clamp to 0…max. Product level of each pack: clamp to its product's range. Bag over capacity: move the extra to the home stash.
   - Unknown product, customer, stash, property or weapon ids: drop the entry and refund nothing. Missing known ids: create them with defaults.
   - Trust, heat, stars, awareness and health: clamp to their defined ranges. Day ≥ 1. Hour 0-24.
   - Cross-checks: the dealer has stock but isn't hired → move the stock to the home stash. The player owns a pistol they never unlocked → keep it (the player's own edit is their business), but it can't be NaN or broken.
4. Only then build the world from the validated Sim state.

**Checksum stance:** SHA-256 detects corruption, not tampering. It is a single-player game, so a player can edit their own save. Don't encrypt it and don't punish it. Validation makes sure an edited save can't crash or soft-lock the game.

## 3. Invariants for Sim/ tests

| # | Invariant | Checked after |
|---|---|---|
| I1 | `dirty`, `clean` and every box are whole cents, finite, and ≥ 0 | every Sim operation, plus a fuzz test of 10k random actions |
| I2 | `Spend(a)` with `a` < 0, NaN or ∞ is rejected and changes nothing | unit test |
| I3 | A failed purchase changes nothing (money, items and stats are unchanged) | buy brick, garage, bribe, pistol, hire |
| I4 | **Items are conserved:** product units in bag + stashes + dealers + vehicles + in transit = before − sold − seized − consumed, and the ledger balances for every transfer | store, take, pack, hand to dealer, deliver, search, raid, blackout |
| I5 | **Money is conserved:** Δ(total cash) = income − spend − launder loss − seizures. No operation creates money unless the ledger records income for it. | every operation |
| I6 | Laundering per machine per day ≤ the cap, including after a save/load in the middle of the day | launder → save → load → launder |
| I7 | Packing with no product never makes a profit when sold through any channel | pack mix 0 → every sell path |
| I8 | A repelled raid seizes nothing. A seized raid removes only that site's product. | raid outcomes |
| I9 | Trust/rep stays within its range. Gain per customer per day is ≤ the limit. | delivery spam test |
| I10 | `Load(Save(s)) == s`, and the bytes of save → load → save are identical (PRNG state included) | round trip |
| I11 | Corrupt, truncated, wrong-hash, future-version and hostile JSON (`$type`, huge lists, NaN, −1e30, unknown ids) all load as "repaired" or "damaged" and **never throw** | fuzz corpus |
| I12 | Same seed and same inputs give the same state (deterministic Sim) | replay test |

## Open questions
1. Should saving be allowed anywhere at 0 stars (with autosave at the motel and at the start of each day), or only at the motel bed?
2. Should more than one save slot ship in M1, or one slot plus its backup?
3. Should players be able to see a hand-edited save as "modified" (silent repair vs. a small note)?

## Depends on
- **lead-programmer / gameplay-programmer:** the Sim/ module split, the Wallet and Ledger types, and the PRNG choice
- **economy-designer:** money caps, street pricing for zero-product packs, trust gain rules
- **qa-lead:** adding `com.unity.test-framework` and owning the I1-I12 suite
- **game-designer:** where saving is allowed (SEC-10) and raid outcomes (SEC-06)
