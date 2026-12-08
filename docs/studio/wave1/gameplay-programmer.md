# gameplay-programmer — Wave 1

**Summary**
- M1 gameplay touches 6 systems; all rules move to plain C# under `Assets/SNOW/Scripts/Sim/` (asmdef with `noEngineReferences: true`), and `SnowGame` keeps only input, visuals and spatial checks.
- The biggest changes: `int slot` becomes a `Slot` enum with owned items (fists first), and `invCans`/`List<int> invPacks` become `Inventory` of `Pack{productId, quality 0-6}`. Strikes, debts and `days` are deleted.
- 14 bugs logged. 2 are High: raids resolve wrongly when you fight back, and a raid announced late in the day never happens.

## 1. Sim/ layout (M1)
None of these use UnityEngine. Defs are `[System.Serializable]` plain classes, held in arrays on `SnowConfig`, so designers can tune them in the Inspector and tests can build them in code.

| File | Types | Replaces |
|---|---|---|
| `Sim/SimRng.cs` | `SimRng` (xorshift128, state is 4 uints so it can be saved) | `System.Random rand` (SnowGame.cs:26, :115), which can't be saved |
| `Sim/Products.cs` | `ProductDef{id, name, bulkCost, basePrice, heatMul, demand, color}`, `Pack{productId, quality}`, `Pricing.PackValue(def, q)` | `PackValue` :206, `priceBase/priceSpecial/brickPrice/cansPerBrick` |
| `Sim/Inventory.cs` | `Inventory{Dictionary<string,int> bulk; List<Pack> packs; capPacks, capBulk}`, `HasProduct()`, `TakeBest(filter)` | `invCans`, `invPacks` :31, `Stash.cans/packs` (SnowTypes.cs:8) |
| `Sim/Wallet.cs` | `Wallet{dirty, clean}`, `Spend`, `SpendClean`, `Ledger{List<Debt>}`, `Debt{creditor, owed, paid}` | `Spend/SpendClean` :208-209, `debtPaid` |
| `Sim/Loadout.cs` | `enum Slot{Fists, Pistol, Bag, Cash}`, `Loadout{HashSet<Slot> owned; Slot current; int ammo, reserve}`, `Cycle(dir)` (skips slots you don't own) | `int slot` (Play.cs:15) |
| `Sim/StreetDeal.cs` | `StreetDeal` state machine + `HaggleMath` | new |
| `Sim/Customers.cs` | `CustomerDef`, `CustomerState`, `TrustRules`, `OrderBoard` | `CUSTOMERS` :46, `MakeOrder` :343, `Order` |
| `Sim/DexArc.cs` | `DexStage{Intro, Fronted, Owed, Square, Supplier}` + transitions | `Dealer` hire flow (M2 keeps `Dealer`) |
| `Sim/GameState.cs` | the root save DTO that holds all of the above, plus clock, rep and `known` | run fields :29-44 |

Tests (EditMode, `Tests/Sim/`): pricing, haggle outcomes against a fixed seed, trust transitions, the debt ledger, `Loadout.Cycle`. All need a Unity test run.

## 2. Fists-only start and the slot change
New slot order: **1 Fists, 2 Pistol (locked), 3 Bag, 4 Cash.** The brick slot goes, because bulk product lives in the bag.
- Delete `brickModel` and reorder `slotModels` (Play.cs:64) as `{fists, pistol, handPack, cashModel}`, indexed by `(int)Slot`.
- Every hard-coded slot number must change:

| Location | Change |
|---|---|
| Play.cs:129-130 | digit and scroll input go through `Loadout.Cycle` and `TrySelect`; selecting a locked slot plays `bad` and shows "No pistol yet" |
| Play.cs:170, :249-259 | `slot==0` becomes `Slot.Pistol`, `slot==1` becomes `Slot.Fists` |
| Play.cs:238, :419 (reload) | same |
| Play.cs:333-334 (suspicion) | `slot==3\|\|slot==2` becomes `Slot.Bag`; the gun check uses `Slot.Pistol` |
| Play.cs:395-409 | flash only when `show==(int)Slot.Pistol` |
| Feel.cs:245 (ADS) | same |
| Hud.cs:114, :177, :195+ | the crosshair spread, hotbar counts and icons follow the enum; draw the pistol slot as locked until owned |

- Start values: `ResetRun` (:126) sets `loadout.owned={Fists,Bag,Cash}`, `current=Fists`, `ammo=0`. `SnowConfig.startCash` (:35) changes from 400 to **200**.
- Punch (Play.cs:477) only hits cops. Fists need a `IPunchable` target list (cops plus pedestrians) so you can fight off a robber. Punching a civilian reports `Crime.Assault` to the police module and does **not** call `GoHostile()`. In M1 it is 2 stars, set by the police owner.

## 3. Gun dealer (pistol as a purchase)
- New `Spot` kind `"guns"`: a back room at the **Pixel Arcade** (`arcade`). The arcade is fictional and SNOW's own, so it is not a copy of another game's shop.
- `Prompt`/`Interact` (:233/:258) get a case for it, backed by `GunShopDef[]{slot, price, ammoPrice}` on the config. M1 stock: pistol **$600 dirty**, 12 rounds **$40**. The gun dealer only sells once rep ≥ 3, or after a text from Dex.
- Ammo becomes a real resource. `Loadout.reserve` caps reloads. `StartReload` (:417) and the ammo grant at :243 take rounds from `reserve`, not from the free `C.pistolMag`.

## 4. Data-driven products
- Keep the fiction: a six-pack hides 0-6 "special" cans, and **quality = special count**. The product is what's in the special cans. The bulk unit is a "bag", not a brick.
- `Pricing.PackValue(def,q) = def.basePrice * q * qualityCurve[q]`. M1 defs: **Street Cut** (bag $120, $9 per special can, heat x0.8) and **Beach Powder** (bag $260, $18 per can, heat x1.0). There are no real substances or steps anywhere; it's names and numbers only.
- Changes:
  - Packing (Play.cs:207-228): add a product picker. Q/E at the bench is free, because the phone isn't open there, so use it to cycle `ProductDef`s. Z/X stays as quality.
  - `sh.heat += heatPerSpecial*mix*def.heatMul`
  - Supplier `Interact` (:285-290): buy bulk per product, with the stock list from `SupplierDef`. In M1, Marco is locked and Dex sells instead.
  - Drop delivery (:322-337): filter by `productId` and `quality>=min`
  - `ResolveSearch` (:647-648), `ResolveRaid` (:665), `UpdateBenches` (:503-519) and `Jobs` (:367-368) read `Inventory`.
  - `Town.SixPack(parent, specials)` needs a product tint, from the `ProductDef.color` art slot.

## 5. Street selling
- New Unity class `Pedestrian` (model, walking between `town.nodes` like cop patrol, Play.cs:596). Spawn 8-12 within 40 m of the player and despawn them out of range.
- New `Spot` kind `"ped"`, added in `LookTarget` (:219-220) the same way as orders. Cache these spots: see bug G-01.
- `StreetDeal` (Sim) transition table:

| From | Input | To |
|---|---|---|
| Idle | E on a pedestrian | Read (shows mood: Keen / Wary / Broke / Sketchy) |
| Read | offer pack (product, q, price) | Haggle |
| Haggle | price ≤ WTP | Accept → `Sold` |
| Haggle | price > WTP, rounds < 3 | Counter (meets you at `(price+WTP)/2`) |
| Haggle | price > WTP×1.5 or rounds = 3 | Refuse |
| any | Sketchy roll (`robChance` 8%, 20% at night) | Rob → grabs a pack and runs; punch them to get it back |
| any | Wary + cop within `noticeRange` | CallCops → `Crime.SeenDealing` (1 star) |

- Willingness to pay: `WTP = PackValue × mood.mul × (0.85..1.15 roll) × demand[product]`.
- A sale gives +1 rep, and with 25% chance the buyer becomes a **lead**: the hook into trusted customers.
- Seen dealing: report to the police module instead of `susp += suspDeal` (:319, :334).

## 6. Trusted customers
- `CustomerDef{id, look, favProduct, minQuality, budget, windows[(from,to)], personality}`. The 8 looks move out of the `CUSTOMERS` array (:46-51) into config. M1 turns on 3: **Brenda** (Street Cut, q≥2), **Gus** (Beach Powder, q≥3, big budget), **Skater Jo** (Street Cut, any quality, late window).
- `CustomerState{trust -100..100, unlocked, leftForGood, lastOrderHour}`. `TrustRules`:
  - on time and correct: **+12**
  - right product, low quality: **+3**
  - late or expired: **−15**
  - robbed or shorted: **−30**
  - trust ≥ 30: orders can be 2-3 packs
  - trust ≥ 60: refers a street lead
  - trust < −40: leaves; 30% of the time they also snitch, which gives +heat to your most-used stash (a raid comes later; stars stay with the police module).
- `MakeOrder` (:343-356) changes:
  - pick only unlocked customers who aren't already waiting, inside their time window
  - order size scales with trust, not `rep/5 + day/3`
  - order expiry (Play.cs:268) runs through `TrustRules`
  - `rep--` becomes per-customer trust
- Unlock: a street lead who buys twice converts, or Dex introduces Brenda in the opening.

## 7. Dex: fronting and the debt
- `DexArc` replaces the hire flow at :248-251 and :305-320. The hired-dealer loop at Play.cs:270-285 is gated off until M2.
- **Intro:** Dex texts and meets you. Interact = he fronts 1 bag of Street Cut, which adds `Debt{Dex, owed 150}`. He also walks you through your first pack and sale with phone texts.
- **Owed:** `[E] Pay Dex` pays from dirty cash; partial payments are allowed. There is no timer. Reminder texts come at 10 and 20 minutes of play, and with each reminder Dex's mood drops a step. Dex never ends the run.
- **Square:** paid off. Dex sells bags for cash (the supplier role), suggests the gun dealer, and says Marco "when you're ready" (M2).
- Phone Jobs (:360-381): replace the "debt" job (:378-379) with "Pay Dex $X".

## 8. Removing the 7-day run and the strikes
Delete:
- the config fields `days`, `debtDay2/4/6/7`, `strikes` (Config :14, :93-96, :121)
- `DebtOn/DebtTotal/NextDebt` (:203-205)
- `strikes`, `debtPaid`, `score`, plus `Scene.Over` and `Scene.Results`
- `EndDay` lines 395-402
- the Vince opener text (:131)
- the strike lines at Play.cs:654-657 and :671-673
- the Hud.cs bits at :286, :306, :346, :366

`EndDay` stays as a nightly summary and autosave point. Getting busted now means seizure plus a cash fine (`bustFine` 25% of dirty) plus +2 hours, and you wake up outside the police station. It is never game over.

## Bugs found

| ID | Severity | File:line | Steps | Impact | Suggested fix |
|---|---|---|---|---|---|
| G-01 | Low | SnowGame.cs:219-220 | Any frame | `LookTarget` makes a new `List` and `Spot` per order every frame, and the HUD calls it again (Hud.cs:97) | Cache the order spots; compute the target once per frame |
| G-02 | High | Play.cs:311-312 | Kill or lure the whole raid squad | `arrived` stays true because no squad cop is in `raid` mode, so product is still seized and a strike is added | Resolve only if a squad cop is alive and at the stash; otherwise the raid fails (burn later) |
| G-03 | High | Play.cs:579, :573 | Shoot a raid cop | `GoHostile` skips `raid` cops; they never fire back or see you | Switch them to hostile when hit or shot at |
| G-04 | High | Play.cs:295 + :411-412 | Heat crosses the line after 20:00 | `raid.at` > 22, and `StartNextDay` clears `raid` before it fires | Clamp `at` to `min(hour+warn, 21.5)` or carry the raid over |
| G-05 | Low | Play.cs:306, :666 | Every raid | Squad cops stay as extra patrols until the next day | Despawn the squad after it resolves |
| G-06 | Medium | Play.cs:162 | Hold F at a bench with the phone open | Packing still runs | Add `&& !phoneOpen` |
| G-07 | Low | Play.cs:207-208 | Press Z/X anywhere | Mix changes off-bench with no feedback | Only change the mix while looking at a bench |
| G-08 | Medium | SnowGame.cs:348 | Several orders | The same customer can wait at two drops at once | Exclude customers who already have an order |
| G-09 | Low | Play.cs:681 | Black out while carrying bulk | Bulk is wiped but `stats.seized` doesn't count it | Count bulk too |
| G-10 | Medium | Play.cs:647 | Searched while carrying any bulk | Always found, even 1 can; quality-0 decoy packs give no cover | Scale the find chance by bulk amount; decoys lower it |
| G-11 | Low | Play.cs:280 | Cops near the corner | `dealer` arrest check ignores line of sight | Use `CopSees` |
| G-12 | Medium | SnowGame.cs:115 | Every new game | The same seed every run, so orders and robbers repeat; it can't be saved | Use `SimRng` seeded from time and save its state |
| G-13 | Low | Play.cs:485, :491 | Punch a cop | `GoHostile` runs twice and the note can double | Call it once |
| G-14 | Low | Play.cs:177/Hud.cs:177 | Switch to the brick slot with nothing | The brick model shows while empty | Grey out empty slots (moot after §2) |

## Open questions
1. At 22:00, do we keep a forced end-of-day summary (simplest), or is the night playable and you sleep at the motel to save? This changes `EndDay` and the lighting.
2. Are Dex's prices fixed (bag $120 cash after he's paid back), or does his price fall as trust grows? It decides whether `DexArc` needs its own trust value.
3. Does a robbery always give the player a chance to chase and punch, or is it sometimes a gun pulled on you (which needs pedestrian weapons)?

## Depends on
- **ai-programmer / police owner:** the `Crime` report API and stars 1-3, replacing `wanted`, `susp` and `GoHostile`. Pedestrians share the walking code.
- **lead-programmer:** the Sim asmdef, module split order, and the save format (`GameState` DTO).
- **game-designer / systems-designer:** final prices, trust numbers, haggle curve, robbery rates.
- **ui-programmer:** hotbar lock state, haggle panel, trust display in the phone.
- **narrative:** Dex texts for each `DexStage`.
