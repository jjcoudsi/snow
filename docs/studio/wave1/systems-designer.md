# systems-designer — Wave 1

**Summary**
- Starting formulas for every street-level system: suspicion, stars 1-5, escape, "known", trust, haggling and combat (all M1), plus crew loyalty and property heat (later).
- Each one is a pure static function in `Assets/SNOW/Scripts/Sim/`. It takes plain numbers plus a random roll `u` in [0,1), so a unit test can pin every outcome.
- Current `SnowConfig` values are kept wherever they work. The tables name each value that gets replaced (`wanted` bool, `strikes`, flat `suspDeal`, `loseSecs`).

Conventions: `dt` is in real seconds. One game hour = `daySeconds`/14 = 12.9 s. `clamp01(x)` = min(1, max(0, x)). Every tunable is a field of a plain `SimTuning` class that is copied from `SnowConfig` at load, so `Sim/` never touches UnityEngine. Tables give the **start** value and what it **replaces**.

---

## 1. Suspicion S (0-100) — M1

**Sees(cop)** stays the current `CopSees` (Play.cs:564): distance ≤ `R_sight`, angle ≤ `copFov` 55° (or distance ≤ 3 m), and no wall in the way. The one change is that `R_sight` now grows with Known (section 4).

```
distF(d)  = d <= 3 ? 1 : clamp01(1 - (d - 3) / (R_sight - 3))
rate      = max over seeing cops of [ Σ act_a · distF(d) ] · (1 + K) · curfewMul      (per second)
S        += rate·dt                                (when rate > 0)
S        -= suspDecay·dt                           (rate == 0 and 2 s since the last rise)
on instant act i seen at distance d:  S += inst_i · max(0.4, distF(d))
```
Taking the **max** over cops (not the sum) means three cops watching don't triple the gain, and the HUD can point at the one cop that matters.

| Act | Type | Start | Replaces |
|---|---|---|---|
| Product in hand (slot 2/3) | /s | 80 | `suspRate` 55 × 1.5 |
| Product concealed, cop ≤ `R_notice` | /s | 35 | `suspRate` 55 (now only within `noticeRange` 11 m) |
| Gun in hand | /s | 40 | `suspGun` 20 |
| Sprinting, cop ≤ 8 m | /s | 15 | ×1.4 sprint factor |
| Trespassing (tagged volume) | /s | 25 | new |
| Deal seen | instant | 70 | `suspDeal` 70 (flat today) |
| curfewMul 22:00-06:00 | × | 1.5 | new |
| `suspDecay` | /s | 16 | unchanged |

Output is clamped to 0..100. **S = 100 → stop and search** (keep the current search: 1.6 s, find chance `s/6 · searchSkill` per pack, loose cans are always found). Moving more than 4 m from the searcher during the search counts as fleeing (section 2).
*Example:* product in hand, cop 10 m away, K = 0. distF = 1 - 7/17 = 0.59, rate = 47/s, so S fills from 0 in 2.1 s. The same scene at K = 0.9: R_sight = 30.8 m, distF = 0.75, rate = 80·0.75·1.9 = 114/s, which fills in 0.9 s.

## 2. Stars W (0-5) — M1 for 1-3, M2 for 4-5

No points are involved. Each event raises the star level to a set **floor**: `W = max(W, floor_e)`, capped at `W_cap` (3 in M1). Stars never fall by themselves. Only escape (section 3) or arrest/blackout lowers them.

| Event (a cop must Sees it, or a call reports it) | floor |
|---|---|
| Fleeing a search; deal seen with distF ≥ 0.6 (≈ 10 m at K=0) | 1 |
| Punching a civilian or a cop; resisting arrest | 2 |
| Gun aimed at a cop (aim > 0.5 inside 30°); shot fired with a cop in LOS; a cop is hit | 3 |
| Officer down (M2) | 4 |
| At W=4: 2 more officers down, or 120 s of continuous contact (M2) | 5 |

| W | Units chasing | Weapons | Backup every | M |
|---|---|---|---|---|
| 1 | 2 on foot | none: arrest (1.6 s within 1.9 m) | — | M1 |
| 2 | 4 | batons (8 dmg / 1.2 s) | 12 s | M1 |
| 3 | 6 | pistols (section 7) | `backupSecs` 5 → 8 s | M1 |
| 4 | 9 = `copMax` | pistols plus flankers | 5 s | M2 |
| 5 | 12 | everything, citywide | 4 s | M2 |

Replaces `bool wanted`, `GoHostile()` and the "any cop within 60 m turns hostile" rule (Play.cs:579). Responders are now the nearest `units(W)` cops, not everyone in range.

## 3. Escape — M1

When no chasing cop has had LOS for 0.5 s, the state becomes **Searching**. The game stores LKP (last known position). Cops run to LKP, then walk random nodes within `R_search(W) = 15 + 10·W` m (25/35/45). The player fills **hide progress E** toward a target time:

```
T(W)  = [10, 18, 28, 40, 60][W-1]  seconds          (replaces loseSecs 6)
E    += dt · min(3, Π m_i)
E     = 0 when any cop re-acquires you (Sees for 0.5 s, or instantly within 8 m)
E >= T(W)  →  W -= 1, E = 0, R_search shrinks to the new W
```

| Modifier m_i | Value | M |
|---|---|---|
| More than R_search from LKP | 1.5 | M1 |
| In an alley volume | 1.3 | M1 |
| Inside an interior (door closed) | 1.6 | M1 |
| Crouched and still | 1.2 | M1 |
| Sprinting | 0.7 | M1 |
| An unseeing cop within 10 m | 0.5 | M1 |
| Within 4 m of ≥ 3 civilians (crowd) | 1.25 | M2 (needs civilians) |
| Clothes change (one-off, unseen) | E += 0.4·T(W) | M1 (motel wardrobe) |
| Car swap (one-off, unseen) | E += 0.3·T(W) | M3 |

Stars drop one at a time, so the threat visibly steps down. The output is bounded: the multiplier stays in [0.25, 3], so T is reached in at most 4·T and at least T/3.
*Example:* at W=3 the player hides indoors, 50 m from LKP: 1.6·1.5 = 2.4×, so 28/2.4 = 11.7 s to drop to W=2, then 7.5 s, then 4.2 s. About **23 s** from 3 stars to 0, against about 56 s staying still in the open.

## 4. Lingering awareness K (0-1, "known") — M1

```
on W reaching 0:  K = max(K, min(1, 0.3 + 0.2·W_peak))     (W1 0.5, W2 0.7, W3 0.9)
while W == 0:     K -= 0.0025·dt                            (0.9 fades in 6 real min)
R_sight  = copSight·(1 + 0.6K)        (20 → 32 m)
R_notice = noticeRange·(1 + 0.6K)     (11 → 17.6 m)
suspicion gain ×(1 + K)               (section 1)
recognition: Sees within 6 + 14K m → S += 30·K·dt, only up to S_cap = 100·K
new look (clothes, once per K episode):  K *= 0.3
Pike bribe (W == 0 only):  K = 0, cost_clean = 150 + 350·K
```
Recognition alone triggers a stop only when K = 1. At K = 0.7 it pushes S to 70, which leaves room for a real act to finish the job. That is fair and readable: show a "they're looking at you" eye icon whenever recognition is filling S.
The old Pike bribe (`bribePrice` 400 clean, −`bribeHeat` 50 stash heat, once a day) keeps its stash-heat part for M4. *Example:* K = 0.9 costs 465 clean. After a clothes change it is 0.27, which costs 245.

## 5. Customer trust Tr (0-100 per trusted customer) — M1 for 3 customers, M2 for all 8

```
gain  = base_o · (1 - Tr/150)        loss = base_o (no scaling)
Tr    = clamp(Tr + Δ, 0, 100);  starts at 20 (Dex's intro)
idle: no order filled in 2 game days → -3 per day, never below 30
```
| Outcome | base_o |
|---|---|
| On time, quality ≥ asked | +8 (+3 per quality tier above, max +6) |
| Late (≤ 1 game hour) | +2 |
| Short or under quality (refused) | −6 |
| Missed entirely | −15 |
| Seen by a cop at the drop (they got scared) | −5 |

| Tier | Tr | Unlocks |
|---|---|---|
| Cold | < 20 | 1-pack orders, may snitch |
| Customer | 20 | normal orders |
| Regular | 40 | packs = 1 + floor(Tr/30), capped by budget; price ×1.05 |
| Trusted | 60 | one **referral** (a new trusted customer) |
| Loyal | 80 | favors and side jobs, tips ×1.15, forgives one late order |

**Snitch:** on any loss that leaves Tr < 20, roll `p = clamp(0.05 + 0.01·(20 - Tr) + 0.10·snitchy, 0, 0.5)`. A hit sets K = max(K, 0.6) and sends a text so the player knows. At Tr = 0 the customer leaves for good. In M2+ their next order can be a sting.
*Example:* Tr = 50, on time with +1 tier: (8+3)·(1 - 0.33) = +7.3 → 57.3. Missed: −15 → 42.3.
Replaces `rep++` per drop (SnowGame.cs:332). Street rep becomes the count of filled orders, and Dex's unlock stays at `dealerRep` 3.

## 6. Street haggling — M1

`P0` is the product's street price (economy-designer sets it; today `PackValue = priceBase 10 + priceSpecial 42·s`). Ask ratio `r = Ask/P0`.

```
p_accept = 1 / (1 + exp(8·(r - r50)))   r50 = 1.15 (+0.05 desperate, -0.05 at K>0.5)
refused & r < 1.6 → counter at P0·(0.85 + 0.2u); 2 rounds max, then walks
p_rob   (rolled once on approach) = clamp((0.03 + 0.05·night + 0.04·[≥4 packs] - 0.03·[pistol visible]) · traitMul, 0, 0.25)
p_call  (rolled on refuse)       = clamp(0.02 + 0.10·[r ≥ 1.6] + 0.05·[cop ≤ 30 m] + 0.10·K, 0, 0.35)
```
r = 1.0 gives 77% accept. r = 1.15 gives 50%. r = 1.3 gives 23%. A **call** plays a 3 s phone-dial tell. If it finishes, the nearest cop investigates the spot and S += 40. It never jumps straight to a star. A **rob** takes 1 pack and starts a fistfight (the robber has 60 hp), and punching a robber is not a star event unless a cop sees it. Robber `traitMul` is 3.

## 7. Combat — M1 (fists, pistol, cops W1-3)

| Value | Start | Note |
|---|---|---|
| Fist | 18 dmg / `punchRate` 0.45 s (40 DPS) | keep |
| Fist, third hit in a combo | ×1.6 = 29 + 0.4 s stagger | new |
| Pistol | `pistolDamage` 34, head ×2 | keep: cop dies to 3 body or 2 head shots |
| Pistol falloff | ×clamp(1 - (d-20)/40, 0.6, 1) | new |
| HP: player / cop / civilian | 100 / 100 / 60 | civilian new |
| At 0 hp from fists | KO, not a kill (no officer-down star) | new |

Cop hit chance (replaces Play.cs:637):
```
acc = clamp(a_W - 0.012·d - mv - 0.10·crouch - 0.15·cover, 0.05, 0.85)
mv = 0.22 if speed>5, 0.10 if >2, else 0
a_W: W1-2 = 0 (no shooting), W3 0.40, W4 0.55 (= copAccuracy), W5 0.65
fire interval = copFireRate 1.1 · [1.2, 1.0, 0.8] for W3/4/5 · (0.7 + 0.6u)
first shot after acquiring you: 0.8 s "Drop it!" delay
```
*Example:* W3, 10 m, standing in the open: acc 0.28, about 2.3 DPS per cop (`copDamage` 11). Three cops add up to about 7 DPS, so 14 s to blackout. That is enough time to break LOS. At W4 it rises to about 4.3 DPS per cop.

**Penalties** (replace `strikes`, which the open-ended campaign drops):
- Arrest: lose carried product and 20% of dirty cash, skip 6 game hours, K += 0.2.
- Blackout: keep `deathCashLoss` 0.3 and lose carried product.

## 8. Crew loyalty L (0-100) — M2
```
ΔL/day = 10·(wage/marketWage - 1) + 2·[paid] - 8·[missed pay] - 5·[arrested on your job] + trait
p_steal/day  = clamp(0.15 - 0.003·L, 0, 0.15) · (2 if greedy)
p_poached    = L < 40 and offer ≥ 1.2·wage
p_snitch_on_arrest = clamp(0.5 - 0.008·L, 0, 0.5)
```

## 9. Property heat H — M4
```
dH/hour = heatStoredHour 0.12 · storedUnits · productHeat + 2 · visitsPerHour + 15 per snitch
night: -heatNightDecay 30;  empty property: -1.5/hour
warnings at 60 (unmarked car), 80 (scanner chatter); raid at raidLine 100 after raidWarning 2 h
productHeat: Street Cut 0.8, Beach Powder 1.0, Rock 1.6, Fishscale 1.1
```

---

### Current-code issues these formulas fix
ID | Severity | File:line | Steps | Impact | Suggested fix
---|---|---|---|---|---
SD-1 | High | SnowGame.Play.cs:456-457 | Fire the pistol within 30 m of a cop who can't see you | Instant wanted with no LOS. This breaks "always tell who sees you" | Star event only if a cop Sees you or a bullet passes within 5 m of a cop
SD-2 | Medium | SnowGame.Play.cs:485 / 491 | Punch a cop | Goes straight to full hostile gunfire | Floor 2 (batons), per section 2
SD-3 | Medium | SnowGame.cs:334 | Deal 19 m from a cop at the edge of his view | Same +70 as dealing at 2 m | Scale by distF, per section 1

All the formulas above need Unity tests for feel. The Sim functions themselves can be unit-tested in EditMode with no scene.

### Open questions
1. Drop stars one at a time (my pick: tension steps down visibly) or all at once when E fills?
2. Should arrest at W1-2 be possible at all in M1, or do the first 3 stars only end through escape or blackout?
3. Can Pike's bribe ever remove an active star (M2, about 1000 clean per star), or does it only clear K?

### Depends on
economy-designer (P0 per product, wages), game-designer (star floors, penalty severity), ai-programmer (LKP search, re-acquire), level-designer (alley/interior/trespass volumes, wardrobe spot), narrative (snitch and referral texts), ux-designer (S/K/E readouts, dial tell).
