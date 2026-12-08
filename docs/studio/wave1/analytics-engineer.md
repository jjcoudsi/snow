# analytics-engineer — Wave 1

**Summary**
- Local only: dev builds write one JSONL balance log per session under `persistentDataPath/logs/`. Nothing is sent anywhere, and Unity Services are already off (`UnityConnectSettings.asset` has every `m_Enabled: 0`; no analytics package in `Packages/manifest.json`).
- The 1,000-run simulator drives M1's rules through `Sim/` with 3 balance bots (cautious, greedy, reckless) and 3 probe bots (idle, camper, random). It checks economy-designer's targets and hard invariants, and fails the build on broke-forever or runaway money.
- The game logs and the sim use **one event schema**, so the same `logreport` tool turns a real playthrough or a sim run into the same report. James can see his own run inside the bot band.

All M1. Numbers in the gates below come from `economy-designer.md` §11. The `balance.json` file holds them so designers can change them without code.

## 1. Local balance logs (M1)

**Where and when.** The file is `Application.persistentDataPath/logs/balance_<yyyyMMdd_HHmmss>_<runId>.jsonl`, one per new game or load. It is written only under `#if UNITY_EDITOR || DEVELOPMENT_BUILD`, plus a dev-menu toggle (on by default in the editor). Release builds compile the calls out. The game keeps the newest 20 files and deletes older ones, max 50 MB. Expect ~1,500-2,500 lines (~300 KB) per 45 minutes.

**Privacy.** `runId` is a random 8-hex local id. There's no username, machine name, path or IP. The game never makes network calls. A log is just a file James can delete.

**Envelope (every line):**
`{"v":1,"seq":412,"t":1534.2,"day":2,"hr":19.4,"ev":"economy.sale.completed", "cash":{"clean":200,"dirty":366}, "W":0,"K":0.12, ...payload}`
`t` = real seconds since the new game, accumulated across save/load. `day/hr` = game clock.

**Events** (naming `category.object.action`):

| Event | Fires when | Payload |
|---|---|---|
| `session.game.started` / `.loaded` / `.saved` | New game, load, save | build, commit, balanceHash, seed |
| `economy.sale.completed` | Pack handed over | channel (street/trusted), customer, product, mix, cut, quality, packs, basePrice, sat, deal, price |
| `economy.haggle.resolved` | Haggle ends | askRatio, rounds, result (accept/counter-accept/walk/call/rob), finalRatio |
| `economy.cash.changed` | **Any** wallet change | wallet, delta, reason, balance |
| `economy.item.purchased` | Bag, soda, pistol, ammo, clothes, bribe | item, qty, price, wallet |
| `story.debt.changed` | Front, vig, repay, "take from hand" | owed, due, lateDays, reason |
| `police.stars.changed` | W changes | from, to, cause, peak |
| `police.search.resolved` | A stop and search ends | packsFound, fled |
| `police.player.caught` | Arrest or knockout | kind, productLost, cashLost, hoursLost, Wpeak |
| `police.known.changed` | Escape sets K, clothes, bribe, decay crosses a 0.25 step | from, to, cause |
| `customer.trust.changed` | Any trust change | customer, from, to, cause, tier |
| `customer.relation.ended` | A regular leaves or snitches | customer, snitched |
| `progression.milestone.reached` | dex_repaid, beach_unlocked, gun_guy_unlocked, pistol_bought, stage2 | — |
| `economy.snapshot.minute` | Every 60 s of real time | clean, dirty, owed, productValue (at wholesale), carriedPacks, netWorth |

`reason` values for cash: sale, trusted_order, bag, soda, dex_repay, vig, dex_cut, pistol, ammo, bribe, clothes, clinic, bust, knockout, robbed, talk_down, launder_out, launder_in, rent, mercy_front. A test asserts that every `economy.cash.changed` delta sums to the final balance, which catches unlogged money paths.

**Who builds it:** the event records and an `IBalanceLog` interface live in `Sim/` (pure C#). The Unity-side file sink (`StreamWriter`, flush every 5 s and on save/quit) lives outside `Sim/`. The sim gets an in-memory sink. CSV is not written by the game. `logreport` derives it, so there is only one format to maintain.

## 2. The 1,000-playthrough simulator (M1)

**Model.** It's event-driven, not a 0.1 s tick, so 1,000 runs stay far under devops' 60 s target (needs measurement). Rules (prices, haggle, trust, stars, escape, K, penalties, Dex debt, mercy front, laundering) **must call the same `Sim/` functions the game calls**. Only the "world" layer is sim-only, and its numbers sit in `balance.json → simWorld` and come from economy-designer §11: sale time lognormal mean 75 s / sd 30, a search check every 6 min carried (x1.5 while Known), 50% escape after a failed search, plus walk times between 6 abstract nodes (motel, boardwalk, plaza, diner, park, pawn shop) and patrol crossings every 8 min.

**Seeds.** Run i uses `seed = base + i`. Each run splits two streams from it, `world` and `bot`, so swapping a bot does not shift the world's dice. A PCG32 in `Sim/` replaces `System.Random`, whose output can differ between Unity's Mono and .NET. Any run can be replayed with `--bot greedy --runs 1 --seed N --trace`, which writes its full JSONL.

**Length.** Standard: 60 real minutes (M1's 45 plus a 15 min buffer), 1,000 runs per balance bot. Long run: 240 min, 200 runs per bot, with stage-2 content off. It only checks for runaway money.

**Bots**

| Bot | Policy | Purpose |
|---|---|---|
| cautious | Mix 2, cut 0, asks 1.0x, conceals product, routes around cops, complies with searches, repays Dex first, bribes Pike when K > 0.5, buys the pistol only with $200 to spare | Floor: the slowest sane player must still progress |
| greedy | Mix 4, cut 1, asks 1.2x, Beach Powder as soon as it unlocks, pays Dex at the deadline, not before, launders nothing | Target player; the main gate bot |
| reckless | Mix 6, cut 2, asks 1.3x, deals in view, flees every search, buys the pistol at once and carries it drawn, punches robbers in view | Stress: busts, stars and death spirals |
| idle | Takes the front, then does nothing | Money must never grow by itself |
| camper | Greedy, but sells from one node only and never hides | Saturation and risk-free money check |
| random | Uniformly random legal intent | Softlocks, exceptions and invariants only; excluded from balance gates |

**Metrics per run** (one row in `runs.csv`): seed, bot, t_dex_repaid, dex_late_days, t_beach_unlocked, t_pistol, t_stage2 (Dex paid + trust tier 2 with one regular, per game-designer), netWorth every 5 min (`curve.csv`), cash at minute 45, minNetWorth after minute 12, broke_episodes, longest_broke_s, mercy_fronts, sales, haggle accept rate, $/min per 15-min window, searches, times_caught (arrest/KO), cash_lost_to_police, star_peak, star_minutes, escapes, known_minutes, trust per regular, snitches, sinks by reason, softlock, exception.

**Definitions.** Net worth = clean + dirty + product at wholesale − owed. **Broke** = net worth below the cheapest bag ($130) and no bag in hand. **Broke-forever** = broke with no mercy front available for 10 sim minutes, or broke at run end.

**Pass/fail gates** (exit code ≠ 0 on any FAIL):

| # | Gate | Limit | Bots |
|---|---|---|---|
| G1 | Invariants every step: cash ≥ 0, no NaN, clean never cut by a penalty, $50 floor after penalties, owed ≤ $225, trust in range, W ≤ 3, K in [0,1], cash ledger sums | 0 violations | all |
| G2 | Exceptions or softlocks (no legal intent for 5 min while broke) | 0 | all |
| G3 | **Broke-forever** | 0 runs | all |
| G4 | Broke after minute 12 | < 10% of runs; 95% recover within 6 min | cautious, greedy |
| G5 | Dex repaid on time | ≥ 85% | cautious, greedy |
| G6 | Pistol by min 35 / by min 45 | 60-80% / ≥ 90% | greedy |
| G7 | Stage 2 reached | p50 in 30-45 min | greedy |
| G8 | Net worth at min 45 | p50 $650-950, p10 ≥ $250, p90 ≤ $2,000 | greedy |
| G9 | **Infinite money, no growth from nothing:** idle bot net worth change after taking the front | ≤ $0 | idle |
| G10 | **Infinite money, risk-free:** camper $/min in minutes 30-45 vs minutes 0-15 | falls ≥ 25% (saturation bites) | camper |
| G11 | **Infinite money, compounding:** long-run $/min in minutes 180-240 vs 60-120 | ≤ 1.2x (linear is fine, accelerating fails) | all balance bots |
| G12 | Risk must cost: reckless net worth at min 45, p50 | < greedy p50, and reckless times_caught p50 ≥ 1 | reckless |
| G13 | Cautious still progresses | Dex repaid in ≥ 75%, stage 2 p50 ≤ 55 min | cautious |

G4-G8 are WARN rather than FAIL until the conflicts below are settled. G1-G3 and G9 are FAIL from day one.

## 3. Report James reads

`tests/out/summary.md`, also printed at the end of `.\tests\run.cmd`:

```
SNOW balance sim — commit 2bf15e6, balance.json a91c…, seed 1, 6x1000 runs, 41 s
VERDICT: FAIL (1 fail, 2 warn)

Gate                      Target         Result      Status
G3 Broke-forever          0 runs         3 (reckless) FAIL  -> replay: --bot reckless --seed 418
G6 Pistol by min 35       60-80%         54%         WARN
G8 Net worth min 45 p50   $650-950       $812        PASS
...

Bot       Dex repaid  Pistol p50  Stage2 p50  NW@45 p10/p50/p90  Caught p50  Star-min p50
cautious  97%         41:10       47:30       $310/$560/$790     0           0.8
greedy    88%         33:40       38:10       $420/$812/$1,390   1           3.1
reckless  61%         24:05       —           $90/$240/$900      3           11.6

Net worth by minute (greedy p10 | p50 | p90)
  10  $150 | $320 | $480   ████
  20  $180 | $410 | $700   ██████
  ...
Worst 5 seeds per bot, each with a replay command.
Money sinks (greedy, mean per run): bags 41%, Dex 12%, pistol 14%, police 9%, ...
```

Plain text, one screen first, details below. `logreport <file.jsonl>` prints the same layout for one real playthrough and marks where James's curve sits against the greedy p10-p90 band.

## 4. Conflicts to settle before G4-G8 mean anything

| Value | economy-designer | game-designer |
|---|---|---|
| Dex front | 12-can bag, $150 owed | 6 packs, $300 owed |
| Pistol | $400, at rep 8 | $600, around min 30 |
| Trust scale | 0-100 (systems-designer agrees) | 0-5 tiers |
| Cash lost when caught | 20% (cap $300) | 30% (`deathCashLoss`) |
| Day length | 900 s | — (code today: `daySeconds` 180, SnowConfig.cs:13) |

No new bugs. There is no logging code today, so there's nothing to break. `deathCashLoss` has no cap (E-04).

## Open questions
1. Should the sim's world layer (walk times, encounter rates) be tuned from James's real JSONL logs after the first M1 playtest? I recommend yes, once 3+ logs exist.
2. Who signs off on `balance.json` gate numbers: economy-designer alone, or with game-designer?
3. Should G4-G8 block merges, or only report, during M1?

## Depends on
lead-programmer (`Sim/` API: intents in, state out, `IBalanceLog`, PCG32), devops-engineer (runner, `run.cmd`, `tests/out`), economy-designer + game-designer (one `balance.json`, the conflicts in §4), systems-designer (stars/K/trust functions), qa-lead (softlock definition), gameplay-programmer (file sink, dev-build gating).
