# M2a: Keep Appointments (build spec)

Owner: game-designer. Status: **build-ready draft, not playtested.** Sources: GAME_PLAN §2, §4.1-4.2, §5.1-5.2, §7.3, §8.2, §9.5;
`docs/studio/M2_RECOMMENDATION.md`; ROADMAP M2; `Sim/Customers/{Regulars,OrderBoard,Trust}.cs`; `customers.json`; `tuning.json`.

Legend: **[BUILD]** buildable now from this doc. **[JAMES]** needs James (feel, names, tone) before it ships; the build uses the
provisional value shown until he answers. Product ids are the neutral `quick` (GAME_PLAN's "Rock") and `premium` ("Fishscale").

> **Parked branch `claude/project-thread-e9vz8v`: NOT JUDGED.** This agent had no shell, and the branch is not fetched in the
> local clone (only `origin/main`, `origin/feat/empire-m1`, `origin/claude/project-thread-8syy4x` exist under `.git/refs`).
> Whoever picks this up: run the diff, keep anything in it that matches §3/§7 below, and drop the rest. Known from HANDOFF: it is
> untested and its text ids are not in en.json, so treat it as a reference, not a base.

---

## 1. Overview

Stage 2 "The Corner" turns the M1 trio of regulars into a book of eight. Each regular has an **appointment schedule**: which days,
what time window, where, which product, how many packs, and what standard (min mix, min quality). The player keeps appointments,
and each one kept, late, declined or missed changes that person's trust. Kept trust brings **referrals by name** (a Trusted
regular introduces the next person). At a full book, the appointments ask for **more packs, products and places than one trip can
cover** (carry is 6 packs), so the player has to triage: plan routes, decline early, or ask Dex to cover. That last option spends
Dex's **Bond**. All of this is pure `Snow.Sim` C# behind the data flag `tuning.features.m2` (default `false`). With the flag off,
M1 is byte-for-byte unchanged.

## 2. Player Fantasy

*"I'm the guy people text."* The phone fills with names you know: Gus at the pier at 7, Walt on the bench at 9 sharp, Tony
whenever. You feel **reliable** when a day goes right and **overbooked** when it doesn't. The target MDA aesthetics are
**Challenge** (route and carry planning against the clock) and **Fellowship-with-NPCs** (P3: every order has a name, a face and
a memory). The second aesthetic is why a referral arrives as a text from a person you already know, not as a menu unlock. SDT:
*competence* comes from readable outcomes (each order shows on time, late or missed, with a named reaction). *Autonomy* comes
from triage, because no single plan can serve everyone at a full book. *Relatedness* comes from referral chains and Dex. P5
holds because the new verbs are **decline** and **ask Dex to cover**, not bigger numbers. The phone shows sentences ("Tony ·
pier steps · 2 quick · by 14:00") and never a spreadsheet (anti-pillar).

## 3. Detailed Design

### 3.1 Feature flag [BUILD]
- `tuning.features.m2` (bool, default `false`). Read once into `AppointmentRules.Enabled`.
- **Off:** `RegularsRules.FromDefs` loads only entries with `milestone <= 1`. The `tuning.appointments` section is not read.
  `Regulars.Appointments == null`, and every code path is today's.
- **On:** regulars and tiers load when `enabled == true` **and** `milestone <= 2`. `Regulars.Appointments` is set, and the
  hooks in §7.2 run. The M1 three keep their M1 data unless their own `schedule` overrides it.

### 3.2 Schedules [BUILD]
A regular has a `schedule` list. Each entry is one recurring appointment. Fields the entry omits are taken from the regular.

| Entry field | Meaning | Default |
|---|---|---|
| `from`, `to` | window "HH:MM", `from < to`, no midnight crossing (existing rule) | required |
| `everyDays`, `dayOffset` | scheduled on day d when `(d - 1) % everyDays == dayOffset` | 1, 0 |
| `product` | product id | regular `favoriteProduct` |
| `places` | drop ids; one free one is picked (existing `Place`) | regular `places` |
| `packsMin`/`packsMax` | clamp for `PacksFor` | regular's |
| `minMix`, `minQuality` | standards | regular's |
| `orderTextAt` | `window_start` or `evening_before` (+`orderTextTime`) | regular's |

- An M1 regular with no `schedule` turns `windows[]` into entries with `everyDays 1`. **At most one appointment per regular
  per game day** (the first entry that matches wins), so `RegularState.LastWindowDay` still guards repeats.
- An order is placed only when all of these hold: the regular is unlocked, has not left, and is not on a break (§3.4); no open
  order of theirs exists; `board.Open.Count < appointments.maxOpenTotal`; the entry is scheduled on that day; and
  **`ProductAvailable(product)`** is true (a transient input like `SupplyAvailable`: the player can buy the product or holds
  some). If the product is unavailable, the order is not placed and nothing is charged.
- **Spawn fairness:** with 8 regulars and a cap, data-order iteration starves the last entries. Iterate starting at index
  `day % regulars.Count` and wrap around.
- **Standards check on hand-over (extends Refused):** product matches, `mix >= minMix`, and **product base quality >=
  minQuality** (looked up from `ProductDef`; per-pack quality comes with the stretch station, a separate spec).

### 3.3 Lateness [BUILD numbers, JAMES feel]
Let `L = now - DueAt` in game minutes, with a regular's order deliverable until `ExpiresAt = DueAt + lateWindow`
(existing behaviour).
- `L <= 0`: **on time.** Trust uses the existing `OnTimeGainFor`. Pay is the tier rate, plus the Loyal tip (§3.6).
- `0 < L <= lateWindow`: **late.** Trust `+= appointments.lateGain` (M2 default **0**, where M1 is +2), and pay `×=
  latePayMul` (0.9). A Loyal regular forgives it (treated as on time) once per `loyal.forgiveEveryGameDays`.
- Late does **not** add to the no-show streak and does not reset it.

### 3.4 No-shows, breaks, declines [BUILD numbers, JAMES feel]
- **No-show** (the order expires): trust loss is `NoShowLoss(streak)` (§4). `NoShowStreak++`. Then the existing snitch/leave
  logic in `ApplyLoss`, then vouch (§3.5) and Bond (§3.7). Any delivery, on time or late, sets `NoShowStreak = 0`.
- **Break:** when `NoShowStreak >= breakAfterNoShows`, the regular texts "taking a break", gets `BreakUntilSec = now +
  breakGameDays`, and places no orders until then. The streak resets when the break ends.
- **Decline** (new phone action on an open order). With notice of at least `declineNoticeGameMin` before `OpenAt` (or before
  `DueAt` for `window_start` orders), trust `+= declineLoss` (−2). With less notice, `lateDeclineLoss` (−6, same as Refused).
  The order closes with cue `declined`. It does not count toward the streak and does not reset the idle clock (so declining a
  person forever still decays them to `idleFloor`).
- Time skips (sleep, caught, pass out) keep today's rules: an order that expires inside a skip is one no-show. A window
  skipped entirely is never charged.

### 3.5 Referrals by name [BUILD rules, JAMES names/text]
- A regular whose `unlock.rule == "referral"` names `unlock.from` (a regular id). When `from` first reaches tier
  `appointments.referralTier` ("trusted", 60), **and** the referred regular's product is available, the referrer texts an
  introduction that names them (`<from>.refer.<id>`). The referred regular unlocks at `referralStartTrust` (30), and their
  first order follows their own schedule.
- If the product is not available yet, the referral **waits** and fires on the first Tick after it becomes available
  (the referrer's tier at that moment does not matter).
- **Vouch:** while the referred regular's trust < `vouchUntilTrust`, each of their no-shows also costs the referrer
  `vouchLoss`. P3: people talk.
- **Fallback (no softlock):** if `referralFallbackGameDays` pass after M2 starts (`AppointmentsState.StartedAtSec`) and a
  referral has not fired because the referrer left or never reached Trusted, Dex introduces the person instead (`dex.refer.<id>`),
  and they count as Dex-introduced for Bond. A product gate still applies.

### 3.6 Loyalty (Loyal tier, 80) [BUILD]
Enable the existing `loyal` tier (milestone 2): pay `× tipMul` 1.15 on top of the tier rate. It forgives one late per
`forgiveEveryGameDays` (`RegularState.LastForgiveDay`). **It never forgives a no-show.**

### 3.7 Dex's Bond and "Dex covers" [JAMES: whether to ship, and the Bond numbers]
- **Bond writes:** each no-show by a **Dex-introduced** regular (`unlock.rule == "dex_repaid"` or a fallback introduction)
  gives Bond `+= bond.dexRegularNoShow` (−2), capped at `bond.dailyLossCap` per game day. At 06:00, the previous day gives Bond
  `+= bond.cleanDayGain` (+1) when it had `>= cleanDayMinDeliveries` deliveries and 0 no-shows. Writes go through
  `IBondSink.AddBond` (Dex's existing clamp 0-100). This is GAME_PLAN 4.2's "not overloading his corner".
- **Bond read, "Dex covers"** (new phone action on one open order, while it is live). It needs `dexCover.enabled`,
  `Bond >= dexCover.minBond`, fewer than `perGameDay` covers today, and Dex not in his "no bags until paid" state. Effect: the
  order closes as delivered with cue `covered`; **no packs are taken**; the player earns `round(payShare × order value)`;
  trust delta is 0 (no gain, no loss); the streak resets; and Bond `+= dexCover.bondCost` (−3). It foreshadows stage 3
  (Dex becomes the first crew member) without building delegation.

### 3.8 The roster (regulars 4-8) [BUILD numbers, JAMES names/personality; places need level-designer]
All read as adults (GAME_PLAN 1.2; the writer should make "Lil" Tony clearly grown). The places are **new provisional drop
ids**.

| id | product | standards | packs | schedule | places | unlock | snitchy |
|---|---|---|---|---|---|---|---|
| `gus` | quick | mix ≥ 1 | 2-3 | 07:00-09:00 daily | `pier_bait_shack` | referral from `brenda` | 0 |
| `lil_tony` | quick | mix ≥ 1 | 1-3 | 11:00-15:00 daily | `seaview_steps`, `garage_alley` | referral from `skater_jo` | 1 |
| `dr_feld` | premium | mix ≥ 2, Q ≥ 5 | 1-2 | 12:00-13:00, every 2 days (offset 0), evening_before 20:00 | `palm_apts_lobby` | referral from `mrs_pham` | 0 |
| `mrs_pham` | beach_powder | mix ≥ 4, Q ≥ 3 | 2 | 15:00-16:00, every 2 days (offset 1), evening_before 20:00 | `suds_back_door` | referral from `old_walt` | 2 |
| `chad` | premium | mix ≥ 3 | 1-2 | 21:00-23:30, every 2 days (offset 1) | `beach_huts` | referral from `dr_feld` | 0 |

The referral chain is Jo→Tony, Brenda→Gus, Walt→Pham→Feld→Chad. Premium regulars wait on premium being purchasable (Marco,
separate M2a spec). The rich clients come last and are earned through the most demanding regulars.

## 4. Formulas
All integers. Fractions round half away from zero (the existing `Trust.cs` convention). Money is `long`.

1. **Scheduled:** `Scheduled(e, d) = ((d - 1) mod e.everyDays) == e.dayOffset`. Requires `0 <= dayOffset < everyDays`;
   the loader clamps it.
2. **Order packs (unchanged):** `clamp(packsBase + floor(Tr / packsPerTrust), packsMin, min(tier.maxPacks, packsMax))`.
   M2 data: trusted `maxPacks 4`, loyal `maxPacks 4`. Example: Gus, Tr 70 → 1 + 2 = 3; Tr 90 → 4, clamped to 3 by `packsMax`.
3. **Order value:** `V = Σ PackPrice(econ, p, mix, Sat 1.0, rateBp)` (existing). On time:
   `Pay = round(V × tipMul)` for Loyal, else `V`. Late: `Pay = round(V × latePayMul)` (no tip). Example: Chad,
   premium mix 3, Q5: `10 + 3 × 105 × 1.45 = 466.75 → $467` per pack; 2 packs at Trusted (×1.05) → $980; Loyal on time →
   `round(980 × 1.15) = $1,127`.
4. **No-show loss:** `NoShowLoss(s) = round(missedLoss × min(noShowMaxMul, 1 + noShowStreakStep × (s - 1)))`, where s is the
   streak including this miss. Defaults −15, 0.5, 2.0 → s1 −15, s2 −23 (−22.5), s3+ −30.
5. **Decline:** `notice = OpenAt' - now`, with `OpenAt' = OpenAt` for evening_before orders and `DueAt` otherwise. Delta =
   `notice >= declineNoticeGameMin ? declineLoss : lateDeclineLoss`.
6. **Vouch:** on a no-show by R with `Tr(R) < vouchUntilTrust`, `Tr(referrer) += vouchLoss`. This goes through `ApplyLoss`,
   so it can trigger the referrer's snitch roll.
7. **Bond/day:** `ΔBond_loss = max(dailyLossCap, Σ dexRegularNoShow)`; `ΔBond_clean = cleanDayGain` when
   `deliveries >= cleanDayMinDeliveries ∧ noShows == 0`.
8. **Dex covers:** `Pay = round(payShare × V)`, `ΔBond = bondCost`. Example: Brenda 2 × BP mix 2 at ×1.05: V = 180 →
   Pay $45, Bond −3.
9. **Capacity pressure (design target, balance-runner metric):** for a block B of `peakBlockGameHours`,
   `PeakLoad(B) = Σ_{r active, window ∩ B ≠ ∅, scheduled} E[packs_r] / carry.packs`. Target at a full book with mean
   Tr ≈ 60: the busiest block lies in **[capacityTarget.min, max] = [1.2, 1.8]**. Example (11:00-14:00, Trusted, Feld
   day): Tony 3 + Feld 2 + Jo 2 = 7 / 6 = **1.17**. That is just under target, and it uses 3 products and 3 places. The
   tuning lever is Tony `packsMax` or Jo's window.
10. **Book income check (vs GAME_PLAN 7.3 Corner 150 $/min):** at Trusted, the full book averages about **$1,530 per game
    day** in orders (every-2-days regulars counted at half) plus street ≈ $450 → ≈ $2,000/day ≈ **133 $/min gross**.
    Inside the band, but the analytics runner must confirm it.

## 5. Edge Cases
- **Flag off:** no M2 regulars, tier, keys or hooks. Golden test: M1 balance runner seeds produce identical event streams.
- **Save made with the flag on, loaded with it off:** orders whose customer is not a loaded regular are closed on the first
  Tick with cue `withdrawn` and no penalty. M2 `RegularState` rows stay in the save untouched (a dormant state).
  `OrderBoard.IsValid` accepts up to `max(orders.maxOpenTotal, appointments.maxOpenTotal)` so the file is never refused.
- **Old v1 save loaded with the flag on:** new fields take their constructor defaults (StateJson keeps defaults for missing
  keys). On the first Tick, `AppointmentsState.Started` is false, so it is set and `StartedAtSec = now`.
- **Product never available** (Marco not met): the premium regulars stay locked, and Feld's referral of Chad waits. No
  penalty and no softlock, because the stage 2→3 gate must not need premium (flag for the gate spec).
- **Cap reached:** rotation (§3.2) means every regular gets the first slot at least once every 8 days. With cap 5 and 8
  regulars, a skipped regular is not charged and their idle clock still runs (accepted: it is mild pressure).
- **Drop busy:** if all of an entry's places are busy, no order is placed that day for that entry (existing behaviour).
  Places are distinct per regular, so this only arises from data errors. The validator warns on duplicate places.
- **Referrer leaves before Trusted:** the fallback (§3.5) fires after N days. Win-back does not re-trigger a referral that
  already fired (`ReferralDone` flag).
- **Referred regular unlocked twice** (fallback and referrer on the same Tick): `Unlock` returns false the second time, so only
  one text is sent (check the referral first, then the fallback).
- **Decline with Dex cover available:** the two are independent actions. The UI shows both. Cover wins if the player picks it.
- **Dex covers abuse:** limited by `perGameDay` and the Bond cost. At Bond < minBond it is unavailable, with a reason text
  ("Dex: 'cover your own corner'"). P4-style clarity: always say why.
- **Bond at 0 or 100:** clamped by `Dex.AddBond`. The daily loss cap stops one bad night from burning the whole relationship.
- **Loyal forgiveness with the late window expiring the same second** (`now == ExpiresAt`): still deliverable (existing
  `IsLive`), and counts as late, so forgiveness can apply.
- **Break during an evening-before text:** no text, no order. A break that ends mid-window does not place an order that day
  (orders only come at window start or text time).
- **Degenerate strategies (Sirlin):** (a) serve only premium clients and decline the rest. That is legitimate mastery: idle
  decay floors the others at 30, referrals still need the chain, and vouch costs make burning the low end risky. (b) Hoard
  stock at the garage stash and run sequential deliveries. Intended. (c) Over-mix to farm trust: the existing extra-can
  bonus cap is +3. (d) Decline everything early, every day. That gives −2/day/regular with no gain, which is strictly worse than
  idling, so it is self-limiting.

## 6. Dependencies
| System | Direction | Contract |
|---|---|---|
| `Regulars`/`OrderBoard`/`TrustRules` (Sim/Customers) | extended | §7.2 hooks; M1 paths untouched when `Appointments == null` |
| Products `quick`/`premium` (`products.json`, milestone 2) | reads | `ProductDef.BaseQuality`, price; availability via `ProductAvailable` |
| Marco supplier (separate M2a spec) | reads | makes `quick`/`premium` purchasable → `ProductAvailable` true |
| Dex (Sim/Story/Dex.cs) | writes/reads Bond | `IBondSink { int Bond; void AddBond(int); bool SellingBags; }` |
| DayFlow time skips | listens | existing `ITimeSkipListener`; daily 06:00 roll for the Bond clean-day check |
| Phone UI (`PhoneModel`) | provides | decline and cover commands, plus reason strings; the UI owner wires them |
| Loc (en.json) | provides keys | `<prefix>.declined`, `.break`, `.refer.<id>`, `dex.refer.<id>`, `dex.cover.{ok,no}`, per-regular order/happy/late/missed sets for the 5 new prefixes |
| Level design | needs | 6 new drop ids (§3.8) placed in Town |
| Balance runner (analytics) | consumes | `Appointments.PeakLoad`, income per day, no-show rate |
| Stage 2→3 gate (separate spec) | consumes | trust, book size; must not require premium |

## 7. Sim API [BUILD]

### 7.1 New types (namespace `Snow.Sim`, folder `Sim/Customers/`)
- `AppointmentRules` holds every `tuning.appointments` value plus `Enabled`. It provides
  `static AppointmentRules FromDefs(GameDefs)` and `int NoShowLoss(int streak)`.
- `ScheduleEntry` holds `From, To, EveryDays, DayOffset, ProductId, Places, PacksMin, PacksMax, MinMix, MinQuality,
  OrderEveningBefore, OrderTextMinute`, with `bool ScheduledOn(int day)`. It replaces the iteration over `RegularWindow`. Keep
  `RegularWindow` for the M1 loader.
- `RegularDef` gains `List<ScheduleEntry> Schedule`, `string ReferredBy`, and `bool DexIntroduced` (derived).
- `IBondSink`, implemented by `Snow.Sim.Story.Dex`.
- `Appointments` contains rules only, over `AppointmentsState` and `RegularsState`:
  - `ScheduleEntry PickNextEntry(RegularDef, int day)`
  - `bool CanSpawn(RegularDef d, RegularState s, long now)`, which checks break, product and cap
  - `int RotationStart(int day, int n)`
  - `void OnDelivered(RegularState s, Order o, bool late, ref long pay, ref int trustGain, long now)`, which applies the
    late pay multiplier, the tip and forgiveness, and resets the streak
  - `void OnNoShow(RegularDef d, RegularState s, Order o, long now, EventQueue ev)`, which handles the streak, break, vouch
    and Bond
  - `DealResult Decline(OrderBoard b, int orderId, long now, EventQueue ev)`
  - `DealResult DexCover(OrderBoard b, int orderId, EconomyRules econ, Wallet w, long now, EventQueue ev)`
  - `List<string> CheckReferrals(long now, EventQueue ev)`, called from `Regulars.Tick` after idle handling
  - `void OnDayStart(int newDay, EventQueue ev)`, which runs the Bond clean-day check and resets the daily counters
  - `static double PeakLoad(RegularsRules r, RegularsState s, int day, int fromMin, int blockMin, int carryPacks)`
- `DealOutcome` gains `Declined` and `Covered`. `OrderBoard` cue constants gain `declined`, `covered` and `withdrawn`.

### 7.2 Hooks in existing code (each guarded by `Appointments != null`)
`RegularsRules.FromDefs` applies the milestone filter and reads `schedule`. `Regulars.SpawnOrders` uses rotation,
`ScheduledOn`, `CanSpawn` and the entry's product and standards. `Regulars.Deliver` adds the quality check and calls
`OnDelivered`. `Regulars.OnMissed` takes the streak loss instead of the flat `MissedLoss`. `Regulars.Tick` calls
`CheckReferrals` and handles break expiry. `Regulars.Place` uses `Appointments.MaxOpenTotal`. `OrderBoard.Tick` withdraws
orders from unknown customers. New transient input: `Func<string,bool> ProductAvailable`.

### 7.3 Save fields (all additive; the defaults are the correct "never happened" values)
- `RegularState`: `int NoShowStreak`, `long BreakUntilSec`, `bool ReferralDone` (this regular's referral fired),
  `int LastForgiveDay`
- `Order`: `int MinQuality` (0 = any). Verify that `ProductId`/`OpenAt`/`Refused` really are saved: the field walker saves
  all public fields, so the "derived, not saved" comment in OrderBoard.cs looks stale. Fix the comment or the field.
- `CustomersState.Appointments = new AppointmentsState { bool Started; long StartedAtSec; int CoverDay; int CoversToday;
  int BondDay; int BondLossToday; int DeliveriesToday; int NoShowsToday; }`
- **Migration:** keep `SaveData.CurrentSchema = 1`, since StateJson loads missing keys as defaults. No step is needed. If a
  field ever changes meaning, bump to 2 with a step and a fixture. `SaveValidator` gains these checks: streak ≥ 0;
  `BreakUntilSec` ≥ 0; counters ≥ 0; open orders ≤ the larger cap.

### 7.4 Unit tests to write first (`Assets/Tests/EditMode/Customers/`, deterministic seeds, fixtures from data constants)
1. `FlagOff_M1RegularsOnly_EventStreamMatchesGolden`
2. `FlagOn_LoadsMilestone2Regulars_AndLoyalTier`
3. `ScheduledOn_EveryTwoDaysOffset_MatchesFormula` (days 1-6, offsets 0/1; out-of-range offset clamped)
4. `SpawnRotation_CapFive_EightRegulars_NoRegularStarvedOver8Days`
5. `ProductUnavailable_NoOrder_NoPenalty`
6. `Deliver_BelowMinQuality_Refused_TrustLossOnce`
7. `Late_PaysLatePayMul_TrustLateGain_StreakUnchanged`
8. `Loyal_ForgivesOneLatePerWindow_NeverForgivesNoShow`
9. `NoShowLoss_Streak_15_23_30_Capped`
10. `TwoNoShows_StartsBreak_NoOrdersUntilBreakEnds_StreakReset`
11. `Decline_EarlyIsMinus2_LateIsMinus6_IdleClockNotReset`
12. `Referral_FiresAtTrusted_NamesRegular_StartsAt30_Once`
13. `Referral_WaitsForProduct_ThenFires`
14. `Referral_Fallback_AfterNDays_DexIntroduces`
15. `Vouch_ReferredNoShow_CostsReferrer_OnlyBelow40`
16. `Bond_DexRegularNoShow_DailyCap_CleanDayGain`
17. `DexCover_TakesNoPacks_PaysShare_CostsBond_OncePerDay_BlockedBelowMinBond`
18. `Save_V1Fixture_LoadsWithFlagOnAndOff`, and `Save_M2Orders_FlagOff_WithdrawnNoPenalty`
19. `PeakLoad_FullBookTrusted_InTargetBand` (a data test; fails loudly when the roster is retuned out of band)

## 8. Tuning Knobs

**`tuning.json`**, new sections (category in brackets):
```json
"features": { "m2": false },
"appointments": {
  "maxOpenTotal": 5,                       // [gate] 4-6; >5 floods the phone
  "lateGain": 0, "latePayMul": 0.9,        // [feel] 0..2 / 0.8-1.0  [JAMES]
  "noShowStreakStep": 0.5, "noShowMaxMul": 2.0,   // [curve]
  "breakAfterNoShows": 2, "breakGameDays": 1,     // [gate] [JAMES]
  "declineNoticeGameMin": 60, "declineLoss": -2, "lateDeclineLoss": -6,  // [feel]
  "referralTier": "trusted", "referralStartTrust": 30, "referralFallbackGameDays": 5,  // [gate]
  "vouchLoss": -3, "vouchUntilTrust": 40,         // [curve]
  "bond": { "dexRegularNoShow": -2, "dailyLossCap": -6, "cleanDayGain": 1, "cleanDayMinDeliveries": 3 },  // [JAMES]
  "dexCover": { "enabled": true, "minBond": 40, "perGameDay": 1, "payShare": 0.25, "bondCost": -3 },    // [JAMES]
  "loyal": { "forgiveEveryGameDays": 3 },
  "capacityTarget": { "peakBlockGameHours": 3, "min": 1.2, "max": 1.8 }   // runner target, not gameplay
}
```
(Comments here are for the reader only. Put rationale in `_doc` keys in the real file, as the existing data does.)

**`customers.json`:**
- **Per regular:** `schedule[]` (`from`, `to`, `everyDays`, `dayOffset`, `product`, `places`, `packsMin`, `packsMax`,
  `minMix`, `minQuality`, `orderTextAt`, `orderTextTime`); `unlock.rule: "referral"` plus `unlock.from`. Regulars 4-8 get
  `enabled: true`, `milestone: 2`, and the §3.8 values. `favoriteProduct` becomes `quick` or `premium`, replacing `fishscale`.
- **Tiers:** `trusted.maxPacks: 4`; `trusted.referral.enabled: true`; `loyal.enabled: true`, `loyal.maxPacks: 4` (keeps
  `tipMul 1.15`, `forgivesLate 1`).

**`products.json`:** rename ids `rock` → `quick` and `fishscale` → `premium`, keeping GAME_PLAN 5.1 numbers. Display names are
**[JAMES]**.

Rationale anchors: the −15/−30 no-show curve keeps one miss recoverable (≈3 on-time fills at Tr 50) and makes a habit of
missing costly. Decline −2 is 1/7 of a miss, so honest triage is clearly cheaper than ghosting (the core autonomy choice).
`payShare` 0.25 makes Dex's cover a save, not a profit.

## 9. Acceptance Criteria

**Functional [BUILD]:** all §7.4 tests pass. With `features.m2: false`, the M1 suite and balance runner are unchanged. Each new
order on the phone shows name, place, product, packs, min mix and time. Every trust change sends a named text (no silent stat
changes, P3).

**Balance-runner gates [BUILD, analytics-engineer]**, over 200 seeded runs of a greedy and a careful bot from the stage-2 gate
for 6 game days with the flag on:
- busiest-block `PeakLoad` is in [1.2, 1.8] on ≥ 4 of 6 days once 8 regulars are active
- median gross $/min on days 4-6 is 130-170
- careful-bot no-show rate is ≤ 10%; greedy-bot no-show rate is 15-35% (pressure exists but is survivable)
- all 8 regulars are unlocked by game day 8 in ≥ 90% of runs (with premium available from day 3)
- no run has Bond < 20 from appointments alone

**Experiential [JAMES playtest]:**
- At least once per game day at a full book, the player faces a real "who do I let down" choice.
- The player can say why each trust change happened.
- A referral text feels like a person vouching, not a menu unlock.
- The ×0.9 late pay and the "late = 0 trust" rule feel fair, not punishing.
- Dex covering reads as friendship with a cost.
- The new regulars' names, voices, places and the product display names are approved.
