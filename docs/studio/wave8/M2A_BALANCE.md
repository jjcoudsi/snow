# M2a appointments: first balance run (runner mode `m2appt`)

Source spec: `docs/studio/wave8/M2A_APPOINTMENTS.md` §4.9 (capacity pressure), §4.10 (book income), §8 (tuning knobs).
Runner: `tests/Snow.Sim.Runner/M2ApptRunMode.cs`. Date: 2026-12-15. These are observations only. Design calls stay with the designer and James.

## Command

```
DOTNET_ROLL_FORWARD=Major dotnet run --project tests/Snow.Sim.Runner -c Release -- m2appt --seeds 125 --days 14 --quiet [--price-m2-products] [--cross 60]
```
The defaults (`--style all --book all`) give 2 styles x 2 books x 125 seeds = **500 runs** of 14 game days each. A run takes about 1 s per 100 runs.

## What the run models (and what it leaves out)

- **Data:** the real `Assets/SNOW/Resources/Data`. `features.m2` is flipped to true in memory, the same way the tests' `M2Fixture` does it. Five synthetic milestone-2 regulars (`sx_gus`, `sx_tony`, `sx_feld`, `sx_pham`, `sx_chad`) are added with the §3.8 numbers: products, mix, packs, windows, every-N-days offsets, evening_before texts, referral chain and snitchy. That makes **8 regulars**. Product ids use today's names: quick = `rock`, premium = `fishscale`.
- **Two books:**
  - **Full:** all 8 regulars are unlocked on day 1 at trust 60, matching §4.9's "full book, mean Tr ≈ 60".
  - **Progression:** Jo, Brenda and Walt start at trust 40, and the five new regulars arrive through the real referral and fallback rules.
- **Two bots:**
  - **Greedy:** always fills the bag to the carry limit (6), first with order packs and then with mix-4 spares, and delivers the *nearest* order its bag covers.
  - **Cautious:** carries at most 3 packs, loads only for orders that open within 3 game hours, and delivers the *earliest-due* order.
  - Neither bot ever declines an order.
- **Travel is synthetic.** Each drop id hashes to a fixed point in a unit square, with the stash at the centre. Travel time is distance x `--cross` game minutes (60 by default, about 37 real seconds across town). A handoff costs 2 game minutes and a stash reload costs 5.
- **Not modelled:** street sales, police, robbery, supply cost and Marco availability (the stash is infinite), Dex covers, quality (packs carry only product and mix), and real map distances.
- **Units:** one game day is 900 real seconds, which is 15 real minutes. The spec's 133 $/min and the 150 $/min Corner target are therefore **per real minute** (2,000 / 15 = 133). The runner prints $/real-min, $/game-day and $/game-minute.

## Finding 1: premium/quick orders pay $0 in current data

`rock` and `fishscale` are `milestone: 2, enabled: false` in `products.json`. `EconomyRules.Product()` therefore returns null and `Prices.PackPrice` returns **0**. With features.m2 on, the regulars on those products (Gus, Tony, Feld and Chad in the §3.8 shape) place orders, take deliveries and gain trust, but they pay **$0**. The first 500-run pass, without the flag, showed exactly this: income came only from Jo, Brenda, Walt and Pham (full greedy: $596/game-day = 39.8 $/real-min).

`--price-m2-products` flips those two products to enabled in memory. All the numbers below use that flag. In the shipped game, these products being purchasable depends on the separate Marco/premium spec.

## Results (500 runs, `--price-m2-products`, cross 60, 14 days)

| Metric | Full / Greedy | Full / Cautious | Progression / Greedy | Progression / Cautious |
|---|---|---|---|---|
| Order income $/real-min, days 1-14 | 116.1 | 100.0 | 71.5 | 54.1 |
| Order income $/real-min, days 8-14 | 120.7 | 106.9 | 98.0 | 75.5 (p10 72.1, p90 77.0) |
| Order income $/game-day, days 1-14 | 1,741 | 1,500 | 1,072 | 812 |
| Order income $/game-minute | 1.21 | 1.04 | 0.74 | 0.56 |
| Orders per run (14 days) | 91.0 | 91.0 | 76.0 | 74.0 |
| On time / late / missed | 100 / 0 / 0 % | 96.2 / 3.8 / 0 % | 100 / 0 / 0 % | 97.1 / 2.9 / 0 % |
| Mean open orders (cap 5) | 1.42 | 1.47 | 1.12 | 1.15 |
| Minutes at the open-order cap | 0 % | 0 % | 0 % | 0 % |
| Peak 3 h load / carry, per day (median, max) | 1.17, 1.17 | 1.17, 1.17 | 0.83, 1.17 | 0.75, 1.00 |
| Days with peak load in [1.2, 1.8] | 0 % | 0 % | 0 % | 0 % |
| Mean trust of active regulars, end of d1 / d7 / d14 | 63 / 75 / 86 | 62 / 73 / 82 | 43 / 48 / 65 | 43 / 45 / 60 |

Income spread across seeds is close to zero when nothing is missed: p10 = p90 for both greedy books. Seeds only start to matter once travel produces lateness. See the sensitivity check below.

**Order $/game-day by regular, Full / Greedy:** Chad 604, Feld 283, Brenda 237, Pham 170, Gus 144, Walt 121, Tony 114, Jo 68.

### Referral timings (Progression, game day of unlock; identical across seeds)

| Regular (referrer) | Greedy | Cautious |
|---|---|---|
| sx_tony (Jo) | 4.32, by referral | 6.00, fallback |
| sx_gus (Brenda) | 5.53, by referral | 6.00, fallback |
| sx_pham (Walt) | 6.00, fallback | 6.00, fallback |
| sx_feld (Pham) | 6.00, fallback | 6.00, fallback |
| sx_chad (Feld) | 6.00, fallback | 6.00, fallback |

`referralFallbackGameDays 5` unlocks every remaining regular on day 6 in all 250 progression runs. The Walt→Pham→Feld→Chad chain never completes by referral before that point.

### Sensitivity: slower travel (`--cross 120 --book full`, 250 runs)

| | Greedy | Cautious |
|---|---|---|
| $/real-min | 103.2 (p10 99.5, p90 108.4) | 95.7 (p10 94.2, p90 97.3) |
| On time / late / missed | 80.1 / 8.1 / 11.8 % | 83.2 / 10.0 / 6.8 % |
| Peak load / carry (median) | 1.00 | 1.17 |

## Observations against the spec's targets

| Spec target / estimate | Spec value | Observed | Notes |
|---|---|---|---|
| §4.10 book orders per game day at Trusted | ≈ $1,530 | $1,500 (cautious) to $1,741 (greedy), full book | Greedy trust drifts from 60 to 86, so it includes Loyal tips and larger packs. **Requires premium/quick to be priced (Finding 1).** |
| §4.10 gross income incl. street ≈ $450/day | ≈ 133 $/real-min | orders only: 100 to 116 $/real-min (full); 54 to 72 (progression, days 1-14) | Street is not simulated. Adding the spec's $450/day estimate (+30 $/real-min) would give about 130 to 146. That figure is arithmetic, not a run. |
| GAME_PLAN 7.3 Corner | 150 $/real-min | see the previous row | |
| §4.9 peak 3 h load / carry at full book, Tr ≈ 60 | in [1.2, 1.8] | max 1.17 on every day of every run; median 1.17 (full), 0.83 (progression) | Matches the spec's own worked example (Tony 3 + Feld 2 + Jo 2 = 7/6 = 1.17). The band was never reached. The spec names Tony `packsMax` or Jo's window as the lever. |
| §8 `maxOpenTotal` 5 ("> 5 floods the phone") | cap 5 | mean 1.1 to 1.6 open; cap reached 0 % of minutes | With 8 regulars and these windows, the cap never binds. |
| §4.4 no-show curve / breaks | n/a | 0 misses at cross 60; 7 to 12 % at cross 120 | Miss pressure depends almost entirely on travel time, which is synthetic here. |
| §3.5 referrals by name | referrer reaches Trusted | 2 of 5 arrive by referral (greedy), 0 of 5 (cautious); the rest via the day-6 fallback | |

## What is missing / next

- Street sales, police and supply cost, to give true gross income comparable with 150 $/min. These could be layered on from M1Bot.
- Real drop coordinates from the level designer's places (the §3.8 place ids are provisional).
- A declining or triaging bot, to exercise decline costs and no-show streaks.
- Dex covers, and quality gating (Feld Q ≥ 5).
- A full-book run at the *shipped* roster once `customers.json` carries the real §3.8 entries, in place of the `sx_*` fixtures.
