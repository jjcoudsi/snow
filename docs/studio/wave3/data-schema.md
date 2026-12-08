# M1-01 data schema (systems-designer)

Files: `Assets/SNOW/Resources/Data/{products,customers,police,weapons,tuning,dex,events}.json`. All parse (checked with Python `json.load`). `strings/en.json` belongs to the writer and is not covered here.

## Conventions (apply to every file)
- Top level is an object with `"version": 1` and named **blocks**. Each block or def carries `"_src"` (the GAME_PLAN section the numbers come from). `_src` and `_doc` are comments: the loader skips every key that starts with `_`.
- **Ids:** lowercase `snake_case`, stable. Cross-file references are by id (for example `customers.regulars[].favoriteProduct` → `products.products[].id`). `nameKey` points into `strings/en.json` (writer adds the keys).
- **Money:** whole dollars, JSON integers (→ `long`). `wallet` is `"dirty"` or `"clean"`.
- **Units by suffix:** `Sec` real seconds · `GameHours`/`GameDays` game time · `M` metres · `Mps` metres per second · `Deg` degrees · `PerSec` per real second · `Frac`/`Mul`/`share`/`chance` are 0-1 fractions or multipliers.
- **Clock times** are `"HH:MM"` strings (24 h). The loader parses them to minutes after midnight; validation rejects anything else.
- **Milestone gating:** every entry that carries `milestone` ≥ 2 also carries `"enabled": false` (checked by script: no exceptions in any file). An entry is live only if `enabled` is not false. M1 loads only live entries. Later content is listed with its known numbers.
- `null` means "not decided / not applicable in M1". Validation must allow `null` only on disabled defs (except the documented nullable keys below).
- **Single source:** a number lives in exactly one key. Where a rule needs another file's number, it reads it there (for example the pack price uses `products.pricing`, search find chance uses `police.stop`).
- **Tier/level lists inherit upward:** in `customers.tiers` and `police.stars.levels`, a key not repeated on a higher entry keeps the lower entry's value.

## products.json

| Key | Type | Unit | Meaning | Source |
|---|---|---|---|---|
| `pricing.packBase` | int | $ | flat part of every pack price | 5.2 |
| `pricing.qualityMul` | map "1".."5" → float | × | Qm per quality | 5.2 |
| `pricing.contrabandTopColor` | hex string | — | pink top on every contraband can | 5.1 |
| `products[].id` | id | — | `street_cut`, `beach_powder`, `rock`, `fishscale`, `glacier`, `blue_peak` | 5.1 |
| `.nameKey` | string key | — | display name | ARCH 5 |
| `.milestone` / `.enabled` | int / bool | — | M1: street_cut, beach_powder on | 5.1 |
| `.stage` | int | — | climb stage the product belongs to | 5.1 |
| `.supplier` | id or null | — | `dex` in M1; `production` for Glacier | D25 |
| `.unlock` | rule id or null | — | `start`, `dex_repaid` | 7.4, 4.3 |
| `.bagCost` | int or null | $ dirty | price of one bag (12 special cans); null = produced | 5.1, 7.2 |
| `.cansPerBag` | int | cans | special cans per bag | 5.1 |
| `.pricePerCan` | int | $ | P in the pack price | 5.1 |
| `.quality` | int 1-5 | — | base quality (M1 quality always = base) | 5.1, 5.2 |
| `.streetDemand` | float | chance | share of random street buyers who want it | 5.1 |
| `.heatMul` | float | × | heat per special can (used from M4 stash heat) | 5.1 |
| `.sellSpeedMul` | float | × | sale speed (Rock 1.4 = "sells 40% faster") | 5.1 |
| `.carrier` | id | — | carrier model variant | 5.1 |
| `.bandColor` | hex | — | carrier band / tab colour | 5.1 |
| `.brandBonusPerLevel`, `.brandBonusMax` | float | fraction | Glacier only | 5.1 |
| `.ordersOnly` | bool | — | Blue Peak: never sold on the street | 5.1 |

Pack price check (Sat 1, Deal 1): Street Cut 29/47/66/85/122, Beach Powder 48/86/124/162/238 at mix 1/2/3/4/6, matching GAME_PLAN 5.2 exactly.

## customers.json

| Key | Type | Unit | Meaning | Source |
|---|---|---|---|---|
| `street.pedestrianPool` | int | people | pooled walkers | 8.1 |
| `street.maxActive` / `activeRadiusM` | int / float | — / m | active walkers near the player | 8.1 |
| `street.buyIconRangeM` | float | m | can icon shows and buyer slows | 8.1 |
| `street.tellsPerBuyer` | int | — | visible tells per buyer | 8.1 |
| `street.forcedSafeApproaches` | int | — | first N approaches are Buyer/Haggler | 8.1 |
| `street.noRiskTypesBeforeSec` | float | s | no Robber/Caller before this play time | 8.1 |
| `street.busyZones`, `riskyZones` | id[] | — | zone volume tags | 8.1 |
| `street.busyBuyerMulMin/Max` | float | × | buyer density in busy zones (2-3×) | 8.1 |
| `street.riskyBuyerMul` | float | × | buyer density in risky zones | 8.1 |
| `street.riskyPriceBonusMin/Max` | float | fraction | +30-50% price in risky zones | 8.1 |
| `haggle.askStep` | int | $ | ask increments | 8.1 |
| `haggle.k`, `haggle.r50` | float | — | logistic accept curve | 8.1, D18 |
| `haggle.maxRatio` | float | × P0 | above this always refused | 8.1 |
| `haggle.counterBase`, `counterSpread` | float | × P0 | counter = P0·(base + spread·u) | 8.1 |
| `haggle.patienceRounds` / `refusalsToWalk` | int | — | 3 rounds; 2 refusals walk | 8.1 |
| `haggle.usualPriceAfterSales` | int | sales | "usual price" hint appears after N sales of a product | 8.1 |
| `buyerTypes[].id` | id | — | `buyer`, `haggler`, `robber`, `caller` | 8.1 |
| `.share` | float | chance | base type share (sums to 1.0) | 8.1, D19 |
| `.tells` | id[] | — | tell ids (art + text) | 8.1 |
| `.r50Offset` | float | — | shift of r50 (haggler −0.10) | 8.1 |
| `.counters` | bool | — | may counter-offer | 8.1 |
| robber `.pistolVisibleMul`, `.nightMul` | float | × | share modifiers | 8.1 |
| robber `.hp`, `.runSpeedMps`, `.packsGrabbed` | int/float/int | hp, m/s, packs | robber body | 8.1 |
| caller `.knownMul` | float | × | share × while Known | 8.1 |
| caller `.dialSec`, `.talkDownCost` | float / int | s / $ dirty | dial tell; E talk-down price | 8.1 |
| `orders.maxOpenTotal` / `maxOpenPerCustomer` | int | — | 3 / 1 | 8.2 |
| `orders.dueGameHours` | float | game h | due time when no window applies | 8.2 |
| `orders.needsSupply` | bool | — | no orders when no product and Dex not selling | 8.2 |
| `trust.start`, `max`, `pipSize`, `pips` | int | trust | 20, 100, 20, 5 | 8.2 |
| `trust.onTimeGain`, `gainScale` | int | — | +8·(1 − Tr/150) | 8.2 |
| `trust.perExtraCanGain`, `extraCanGainMax` | int | trust | +2 per can above minMix, max +6 | 8.2 |
| `trust.lateWindowGameHours`, `lateGain` | float / int | game h / trust | ≤1 h late: +2 | 8.2 |
| `trust.refusedLoss`, `missedLoss`, `copSeenLoss` | int | trust | −6 / −15 / −5 | 8.2 |
| `trust.idleAfterGameDays`, `idleLossPerDay`, `idleFloor` | int | days / trust | −3/day after 2 idle days, never below 30 by idling | 8.2 |
| `trust.leaveAt` | int | trust | at this trust the regular leaves | 8.2 |
| `tiers[].id`, `.minTrust` | id / int | trust | cold 0, customer 20, regular 40, trusted 60, loyal 80 | 8.2 |
| `.maxPacks` | int | packs | order size cap | 8.2 |
| `.packsBase`, `.packsPerTrust` | int | — | packs = clamp(base + floor(Tr/perTrust), regular.packsMin, min(maxPacks, regular.packsMax)) | 8.2 |
| `.enabled` | bool | — | loyal is `false` (M2) | 8.2 |
| `.priceMul` | float | × | the regular's Deal rate | 8.2 |
| `.maySnitch` | bool | — | cold tier may snitch | 8.2 |
| trusted `.referral.count/milestone/enabled` | int / int / bool | — | 1 referral, M2, off | 8.2 |
| `.tipMul`, `.forgivesLate` | float / int | — | loyal [M2] | 8.2 |
| `snitch.*` | float | — | p formula and K floor 0.6 | 8.2 |
| `winBack.afterGameDays`, `returnTrust`, `oncePerRegular` | int / int / bool | — | Dex smooths it over after 2 days, back at Tr 20; `oncePerRegular: false` = every time, so the stage gate is always reachable | 8.2, QA R2 |
| `regulars[].id` | id | — | `skater_jo`, `brenda`, `old_walt` (M1); `lil_tony`, `gus`, `dr_feld`, `mrs_pham`, `chad` (M2 stubs) | 4.1, D1 |
| `.favoriteProduct` | product id or null | — | what they order | 8.2 |
| `.minQuality` | int | — | quality standard (= product base in M1) | 8.2 |
| `.minMix` | int | cans | special cans per pack they accept | 8.2 |
| `.packsMin/Max` | int | packs | hard order-size bounds for this regular in M1 (the tier formula can't exceed `packsMax`) | 8.2 |
| `.windows[]` | {from,to} "HH:MM" | clock | delivery window; due = window end | 8.2 |
| `.orderTextAt`, `.orderTextTime` | enum / "HH:MM" | — | `window_start` or `evening_before` | 8.2, **gap** for times |
| `.places` | id[] | — | drop spot ids (level-designer places them) | 8.2 |
| `.personality`, `.traits` | id / id[] | — | writer/art hooks; `snitchy` trait is cosmetic, the number is below | 8.2 |
| `.snitchy` | int | — | weight in the snitch roll (Walt 3) | 8.2 |
| `.unlock.rule` | enum | — | `street_conversion` or `dex_repaid` | 8.2 |
| Jo `.unlock.zone`, `afterSec`, `guaranteedBySale` | id / s / int | — | boardwalk, after minute 6, by the 3rd sale | 8.2 |
| Jo `.unlock.chancePerSale` | float | chance | conversion chance before the guarantee | **gap** |

## police.json

| Key | Type | Unit | Meaning | Source |
|---|---|---|---|---|
| `sight.rangeM`, `halfAngleDeg`, `nearRadiusM` | float | m, ° | 20 m ±55°, plus anything within 3 m | 9.1 |
| `sight.eyeHeightM` | float | m | cop eye for LOS rays | 9.1 |
| `sight.crouchRangeMul` | float | × | crouching cuts range | 9.1 |
| `sight.knownRangeMul` | float | — | range × (1 + this·K) | 9.4 |
| `awareness.meterMax` | int | pts | stop at 100 | 9.1 |
| `awareness.knownFillMul` | float | — | fill × (1 + this·K) | 9.1, 9.4 |
| `awareness.lightsOutMul` | float | × | fill during Lights Out (window in tuning.clock) | 6.1, 9.1 |
| `awareness.decayDelaySec`, `decayPerSec` | float | s, pts/s | unseen 2 s → −16/s | 9.1 |
| `awareness.acts[].id`, `.ratePerSec` | id / float | pts/s | per-act fill | 9.1 |
| `acts[].chipKey`, `awareness.lightsOutChipKey`, `recognition.chipKey` | string key | — | HUD reason chip in `en.json` | 9.2, 11.2 |
| `acts[].withinM` | float | m | act only counts within this range | 9.1 |
| `acts[product_concealed].knownRangeMul` | float | — | its 11 m × (1 + 0.6K) | 9.1 |
| `awareness.dealSeen.instant`, `minDistFMul`, `starAtDistF` | float | — | +70·max(0.4, distF); ★1 if distF ≥ 0.6 | 9.1 |
| `awareness.recognition.*` | float | — | +30K/s up to 100K, within 6 + 14K m | 9.1 |
| `awareness.callerInvestigateGain` | int | pts | investigating cop's meter gain when a caller's call completes (never a star); the only copy | 8.1 |
| `stop.searchSec`, `fleeDistanceM` | float | s, m | 1.6 s search; > 4 m = fleeing | 9.1 |
| `stop.findBase`, `findPerSpecial`, `findMax` | float | chance | min(0.95, 0.35 + 0.10·s) per pack | 5.2 |
| `stop.looseAlwaysFound` | bool | — | loose cans always found | 5.2 |
| `hearing.gunshotM`, `fightM`, `sprintM` | float | m | hearing radii | 9.1 |
| `hearing.perWallMul` | float | × | each wall halves | 9.1 |
| `hearing.reactionMinSec/MaxSec` | float | s | reaction delay | 9.1 |
| `hearing.addsStars` | bool | — | always false (fairness rule 7) | 9.1, 9.5 |
| `stars.capM1`, `max` | int | ★ | 3 in M1, 5 later | 9.2 |
| `stars.floors[].id`, `.floor` | id / int | ★ | crime → W = max(W, floor) | 9.2, 10.2 |
| `stars.floors[].chipKey` | string key | — | reason chip ("Seen dealing ★"); M2 floors have none | 9.2 |
| `floors[].aimConeDeg`, `withinM`, `afterSec`, `officersDown`, `contactSec` | float/int | °, m, s | per-crime condition | 9.2 |
| `stars.levels[].responders` | int or null | cops | 2/4/6 in M1 (★4-5 not in GAME_PLAN: null) | 9.2 |
| `levels[].weapon` | weapon id or `none` | — | cop weapon at that level | 9.2 |
| `levels[].backupEverySec` | float or null | s | backup cadence | 9.2 |
| `levels[].intersectionsHeld`, `flankers`, `helicopter` | int / bool | — | level extras | 9.2 |
| `stars.arrest.tackleSec`, `rangeM` | float | s, m | 1.6 s within 1.9 m | 9.2 |
| `force.copCap` | int | cops | M1 total cap 9 | 9.2 |
| `force.baselineCopsDay1to2`, `baselineCopsFromDay`, `baselineCopsLater` | int | — | 3 patrols Days 1-2, 4 from Day 3 | 9.2 |
| `force.backupMinSpawnM` | float | m | backup spawns ≥ 30 m, out of view | 9.2 |
| `force.runSpeedMps`, `searchSpeedMps` | float | m/s | 5.6 / 4.5 | 10.1 |
| `force.fountainSquareCops`, `fountainSquareCopsWithinM` | int / float | — | 2 cops within 40 m | 3 |
| `accuracy.baseByStars` | map ★ → float | — | 0.40 / 0.55 / 0.65 | 9.2 |
| `accuracy.perMeter`, `moveFast*`, `moveSlow*`, `crouch`, `cover`, `min`, `max` | float | — | acc formula | 9.2 |
| `accuracy.aimTelegraphSec`, `maxShooters`, `firstShotAfterReacquireMisses` | float/int/bool | — | fairness | 9.2, 9.5 |
| `escape.lostSightSec` | float | s | no LOS for 0.5 s → Searching | 9.3 |
| `escape.searchRadiusBaseM`, `searchRadiusPerStarM` | float | m | 15 + 10·W | 9.3 |
| `escape.hideSec` | map ★ → float | s | T(W) 10/18/28 (M2 40/60) | 9.3 |
| `escape.mulMin/Max` | float | × | clamp of the modifier product | 9.3 |
| `escape.modifiers[]` | {id, mul, milestone, ...} | × | hide-progress modifiers | 9.3 |
| `escape.oneOffs[].addFracOfT` | float | × T | one-off E bonus | 9.3 |
| `escape.resight.seenSec`, `instantWithinM`, `progressMul` | float | s, m, × | E halves on re-sight | 9.3, D20 |
| `known.onClearBase`, `onClearPerPeakStar` | float | K | K = max(K, 0.3 + 0.2·W_peak) | 9.4 |
| `known.fadePerSec` | float | K/s | fades while W = 0 | 9.4 |
| `known.outfitMul`, `outfitOncePerEpisode`, `sleepMul` | float/bool | × | clearing | 9.4, 6.1 |
| `pikeBribe.cost`, `wallet`, `setsKnown`, `requiresStars`, `oncePerGameDay` | int/enum/float/int/bool | $ clean | Pike's filing fee | 7.2, 9.4 |
| `agents.stuckMoveM`, `stuckSec`, `playerSeparationM` | float | m, s | stuck watchdog, separation | 9.6 |
| `agents.hp`, `koCartOffSec` | int / float | hp, s | cop HP 100; KO carted off after 10 s | 10.2 |

## weapons.json

| Key | Type | Unit | Meaning | Source |
|---|---|---|---|---|
| `weapons[].id` | id | — | `fists`, `pistol`, `cop_baton`, `cop_pistol`; M2 stubs `smg`, `shotgun`, `rifle` | 10.2, 7.6 |
| `.user` | `player`/`cop` | — | who wields it | 10.2 |
| `.slot` | int | — | hotbar slot (1 Fists, 2 Pistol; 3 Bag and 4 Cash are not weapons) | 10.1 |
| `.price`, `.wallet`, `.seller` | int / enum / id | $ | 400 dirty from Lefty | 7.2, D4 |
| `.unlock` | rule id | — | `start`, `dex_repaid` | D4 |
| `.keptWhenCaught` | bool | — | pistol and ammo survive arrest | 7.5, D5 |
| `.damage`, `.intervalSec` | int / float | hp, s | per hit, min time between hits/shots | 10.2 |
| `.minStars` | int | ★ | cop weapon available from this level | 9.2 |
| fists `.reachM`, `.coneDeg`, `.needsLineOfSight` | float/float/bool | m, ° | melee check | 10.2 |
| fists `.combo.hit`, `damageMul`, `staggerSec` | int/float/float | — | 3rd hit ×1.6 + 0.4 s stagger | 10.2 |
| fists `.combo.windowSec` | float | s | max gap between combo hits | **gap** |
| pistol `.headMul`, `.semiAuto` | float / bool | × | head ×2 | 10.2 |
| pistol `.magSize`, `.startLoaded`, `.reloadSec`, `.reloadGrantAt` | int/int/float/float | rounds, s, fraction | 12, 12, 1.4, 0.7 = SnowConfig today | 10.2, 7.2 |
| pistol `.falloff.startM`, `spanM`, `minMul` | float | m, × | ×clamp(1 − (d−20)/40, 0.6, 1) | 10.2 |
| pistol `.ammo.price`, `rounds`, `reserveMax`, `startReserve` | int | $, rounds | $15 per 12, reserve max 48 | 7.2 |
| cop_pistol `.intervalJitterMin/Span` | float | — | interval × (0.7 + 0.6u) | 9.2 |
| `gear[]` | {id, price, ...} | $ | armor 350, plate 60 [M2] | 7.6 |

Feel values that stay in `SnowConfig` (not rules): `fireBuffer`, `pistolSpread`, `recoil*`, `firstShotIdle`, `bloom*`, `moveSpread`, `airSpread`, `adsSpreadMul`, ADS/sprint blends, tracer, head hit sphere.

## tuning.json

| Key | Type | Unit | Meaning | Source |
|---|---|---|---|---|
| `start.dirty`, `clean` | int | $ | $200 dirty, $0 clean | 7.1 |
| `start.day`, `time`, `spawn` | int / "HH:MM" / id | — | Day 1 08:00, Room 7 | 4.3, 6.1 |
| `clock.daySec` | float | s | real seconds per 24 h game day (900) | 6.1, D9 |
| `clock.resetTime` | "HH:MM" | — | daily reset 06:00 | 6.1 |
| `clock.lightsOutFrom/To` | "HH:MM" | — | 00:00-06:00 (multiplier in police.awareness) | 6.1 |
| `clock.nightFrom/To` | "HH:MM" | — | "night" for robber share | **gap** |
| `sleep.from`, `to`, `wakeTime`, `healFull`, `autosave` | — | — | sleep 20:00-04:00 → 08:00 (Known × in police.known) | 6.1 |
| `passOut.at`, `wakeTime`, `wakeAt`, `dirtyLossFrac`, `cashFloor` | — | —, fraction, $ | 04:00 → 11:00, −10% dirty, floor $50 | 6.1, 7.5 |
| `player.hp`, `regenPerSec`, `regenDelaySec` | int/float | hp | 100, 12/s after 5 s | 10.1 |
| `player.walkMps`, `sprintMps`, `crouchMps` | float | m/s | 4.6 / 7.8 / 2.4 (SnowConfig copies to be removed by lead) | 10.1 |
| `npcHealth.civilianHp` | int | hp | civilians (robber HP in customers) | 10.2 |
| `carry.packs`, `looseCans` | int | — | 6 packs + 24 loose cans | 5.2 |
| `packing.cost`, `secPerPack`, `mixMin/Max/Default`, `benchOnly` | int/float/int/bool | $, s | free, 1.3 s, mix 1-6 default 3, bench only | 5.2, D24 |
| `saturation.zones` | id[] | — | the four M1 zones | 5.3 |
| `saturation.perSaleMul`, `recoverPerRealMin`, `floor` | float | ×, fraction/min | 0.96 per sale, +0.02 per real minute, floor 0.60 | 5.3 |
| `laundering.machines`, `cleanPerDirty`, `capPerMachinePerDay`, `minDirty` | id[]/float/int/int | $ | 0.85, $200/machine/day, refused below $2 | 7.1 |
| `caught.caught.*` | — | fraction, $, game h, K | all carried product, 30% dirty, floor $50, +6 h, K ≥ 0.7, wake spot | 7.5, D6 |
| `caught.busted.*` | — | — | found packs + loose, 30%, floor $50, +2 h, K ≥ 0.5 | 7.5 |
| `caught.missedOrderPenaltyPerSkip` | int | — | each order missed in a skip takes one "missed" penalty | 7.5 |
| `stageGate.*` | — | — | front repaid + one regular ≥ 40 + Day ≥ 2; autosave | 2 |
| `story.minSecBetweenStoryTexts` | float | s | max 1 story text per 2 min | 4 |
| `outfits.outfits[].id`, `.nameKey`, `price`, `at` | id / key / int / id | $ | 3 free outfits (`outfit.starter/beach/night`) at the wardrobe | 10.3 |
| `motelRent.*` | — | $ | $25/day from Day 4, never evicts [M2, off] | 6.3 |

## dex.json

| Key | Type | Unit | Meaning | Source |
|---|---|---|---|---|
| `availability.place`, `from`, `to`, `phone` | id / "HH:MM" / bool | — | motel lot 07:00-23:00, or by phone | 7.4, D26 |
| `shop.sells`, `opensOn`, `wallet` | id[] / rule / enum | — | Dex sells both bags after payback (prices = products.bagCost) | 7.2, D25 |
| `front.product`, `bags`, `prePackedPacks`, `prePackedMix` | id / int | — | 1 Street Cut bag as 4 packs at mix 3 | 7.4, D2 |
| `front.owed` | int | $ | 150 | 7.4 |
| `front.dueDay`, `dueTime` | int / "HH:MM" | — | Day 2 22:00 | 7.4 |
| `front.reminderAtFrac` | float[] | fraction of time left | texts at 50% and 90% | 7.4 |
| `front.partialPayments`, `autosaveOnReceive` | bool | — | | 7.4, 6.2 |
| `late.atDeadlineStopsBagSales`, `atDeadlineBond` | bool / int | Bond | no new bags until paid (mercy still works); −10 | 7.4, 4.2 |
| `late.vigPerReset`, `vigOwedCap` | int | $ | +$25 each 06:00 after deadline, owed ≤ $225 by vig | 7.4 |
| `late.takeCutFromReset`, `takeCutFrac` | int / float | resets / fraction | from the 2nd 06:00 Dex takes 50% of each street sale | 7.4 |
| `repaid.onTimeBond`, `unlocks`, `autosave` | int / id[] / bool | Bond | +10; Beach Powder, Brenda, Walt, Lefty | 7.4, D4 |
| `mercyFront.netWorthBelow`, `requiresNoProduct` | int / bool | $ | net worth < $130 and no product | 7.4, D3 |
| `mercyFront.netWorthCountsClean`, `wholesaleRounding` | bool / enum | — | `false` / `floor`: net worth = dirty + floor(Σ special cans × bagCost/cansPerBag); clean excluded (bags are dirty-only) | 7.1, QA R1 |
| `mercyFront.product`, `prePackedPacks`, `prePackedMix`, `owedAdd`, `owedCap` | — | $ | 4 Street Cut packs, +$150, total owed ≤ $450 | 7.4 |
| `mercyFront.bondLossFromNth`, `bondLoss` | int | Bond | −5 from the 2nd mercy front | 7.4, 4.2 |
| `bond.start`, `min`, `max`, `readFromMilestone` | int | Bond | 50, 0-100, tracked M1, read M2 | 4.2 |

## events.json

| Key | Type | Unit | Meaning | Source |
|---|---|---|---|---|
| `director.rollAfterQuietSec`, `rollEverySec`, `rollChance` | float | s, chance | after 75 s quiet: 15% every 5 s | 11.1 |
| `director.forceAfterQuietSec` | float | s | force best eligible event at 120 s | 11.1 |
| `director.postChaseSilentSec`, `postChaseLightOnlySec`, `lightCategories` | float / id[] | s | 30 s quiet then 30 s funny/opportunity only | 11.1 |
| `director.maxLive`, `noRepeatSec`, `noTenseBeforeSec` | int / float | —, s | 1 live, 8 min no repeat, no tense in first 5 min | 11.1 |
| `events[].id` | id | — | M1: `dex_hot_tip`, `cop_lunch_break`, `snowcap_jackpot`, `stop_and_frisk_corner`, `seagull_heist`; M2 stubs | 11.1 |
| `.categories` | id[] | — | `funny`, `tense`, `opportunity`, `cover` | live-ops |
| `.cooldownSec` | float | s | per-event cooldown | **gap** (live-ops) |
| `.needs` | object | — | eligibility (`maxStars`, `minDay`, `freeCops`, `noEventForSec`, `nearMachineM`, `nearBeachM`, `holdingPack`, `patrolNear`) | live-ops |
| per-event effect keys | — | — | see file; all from live-ops-designer's table (`snowcap_jackpot.propCansDropped` is visual only, `grantsItems: false`; `cop_lunch_break.coffeeWallet` dirty) | **gap** (live-ops) |

## GAME_PLAN gaps filled (producer to confirm)

| # | File.key | Chosen value | Why / where it came from |
|---|---|---|---|
| G1 | regular budgets | **removed** (QA R3) | GAME_PLAN gives no budgets, and a dollar budget only held pack sizes at one mix. `packsMin/packsMax` are now the hard M1 caps (Jo 1-2, Brenda 2, Walt 1); pay = pack price × tier rate. A dollar budget can return in M2 if needed. |
| G2 | `regulars[].orderTextAt` | Jo, Brenda `window_start`; Walt `evening_before` at 20:00 | GAME_PLAN says Walt texts "the evening before", no time; others unstated. |
| G3 | order due time for regulars | due = window end; `orders.dueGameHours` 3 used when no window | GAME_PLAN says "due = 3 game hours, or the window end"; I read it as window end for regulars. |
| G4 | `skater_jo.unlock.chancePerSale` | 0.34 | GAME_PLAN only says "guaranteed by the 3rd boardwalk sale after minute 6". |
| G5 | `tuning.clock.nightFrom/To` | 20:00-06:00 | Robber ×1.5 "at night" is undefined. Alternative: reuse Lights Out 00:00-06:00. |
| G6 | `weapons.fists.combo.windowSec` | 1.0 s | "3rd hit in a combo" needs a window; 1.0 s allows 0.45 s cadence with slack. Needs a Unity feel test. |
| G7 | `events.*.cooldownSec` and all event effect numbers | live-ops-designer's wave 1 table (Hot Tip 240, Lunch 420, Jackpot 480, Frisk 360, Gull 600 s) | GAME_PLAN names the 5 events only. |
| G8 | `snowcap_jackpot` effects | grab = comedy only (no cans granted); leave = a cop-position tip | live-ops' "+6 empty cans, −1 rep" means nothing in M1: packing is free and there is no rep stat. |
| G9 | `seagull_heist.copHatChance` | 0.0 | live-ops' 3% "pack lands on a cop's hat → ★1" breaks fairness (star without the player's act); left in as a 0 switch. |
| G10 | `snowcap_jackpot.needs.nearMachineM` | 10 m | live-ops says "near a Snowcap machine". |
| G11 | `products.blue_peak.bandColor` `#8a5cff`, `glacier.bandColor` `#ffffff` | — | GAME_PLAN gives "violet" and "inverted white can" only. M5, disabled. |
| G12 | M2 regulars' `favoriteProduct` | Dr. Feld, Chad → `fishscale`; others null | Only 5.1 names Fishscale buyers. |
| G13 | `stars.levels[4,5].responders` | null | GAME_PLAN gives none (systems wave 1 had 9/12). M2. |
| G14 | Beach Powder / Brenda / Walt / Lefty unlock | on repaying the first front at any time (`dex_repaid`), not only on time | 7.4 lists them under "Repaid on time", but locking them forever after a late payback would block the stage gate. On-time only adds Bond +10. |
| G15 | `saturation.recoverPerRealMin` | additive +0.02 of base per real minute, toward 1.0 | "recovers 2% per real minute" could also mean multiplicative. |
| G16 | GAME_PLAN 7.4 "vig cap $225" vs "total owed cap $450" | both kept: vig can raise owed only up to $225; mercy fronts can raise it up to $450 | The two caps read as different rules. |

## Conflicts / notes for the producer
- **Mercy front wording (QA R1, orchestrator approved):** GAME_PLAN 7.4 says net worth is "dirty + clean + carried/stashed product at wholesale". The data leaves **clean out** (clean can't buy bags, so counting it softlocks a player with laundered cash) and floors the wholesale value to whole dollars. GAME_PLAN 7.4's text should be updated by the producer to match.
- **Win-back (QA R2):** unlimited, so losing all three regulars can never block the stage gate.
- **dex.json vs tuning.json:** the task put Dex front/vig/mercy in tuning.json; ARCHITECTURE §5 lists a separate `dex.json`. I followed ARCHITECTURE (Dex rules only in dex.json, nothing duplicated in tuning).
- **Caller investigate gain:** only `police.awareness.callerInvestigateGain` (40) now; the customers copy is deleted (QA R5).
- **Writer:** please add `chip.hitCivilian` (hitting a non-cop in a cop's view, ★2; used by `police.stars.floors[hit_noncop_seen].chipKey`). All other chip/outfit keys referenced already exist in `en.json`.
- **Pike bribe**: GAME_PLAN 7.2 flat $150 wins over systems wave 1 (`150 + 350K`).
- **Mercy front**: GAME_PLAN has no "once per day" limit (economy wave 1 did); followed GAME_PLAN.
- `SnowConfig` duplicates (start cash 400, carry, pack secs, launder 0.8/450, bribe 400, damage/rates, speeds) must be removed or ignored by lead-programmer as systems move to JSON (ARCH §5).
- `en.json` needs the `nameKey`s used here (`product.*`, `customer.*`, `weapon.*`, `gear.*`, `event.*`) — writer.
- Spot/zone ids (`motel_lot`, `arcade_front`, `park_bench_fountain`, `diner_back_door`, `park_fountain`, `boardwalk_billboard`, `motel_room_7`, `motel_wardrobe`, `police_station`, `park_west`, `depot_yard`, `north_road_night`, `snowcap_v1..v3`) must exist in the level data; `DefsValidationTests` should check them once a place registry exists.
