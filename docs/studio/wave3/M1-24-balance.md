# M1-24 balance: 16,000 simulated M1 playthroughs

Owner: economy-designer (M1-24). Runner: `tests/Snow.Sim.Runner` mode `m1` (`M1RunMode.cs`, `M1Bot.cs`), run from a `git archive HEAD` copy (HEAD 93421e8), so live-tree edits by other agents are not in these numbers.

## How it was run

```
dotnet run -c Release --project tests/Snow.Sim.Runner -- m1 --seeds 1000 --style all --full --quiet --cadence real --csv out.csv
```

- 1,000 seeds (1-1000) x 4 play styles x 2 street cadences = 8,000 runs per data set; 16,000 runs in all (before and after). Every run plays 45 real minutes (`--full` keeps going past the gate so net worth at minute 45 exists for every run).
- **Styles** (new `--style` flag, `M1Style` in `M1Bot.cs`):
  - Default: the original bot. Deals only with no cop within 25 m, mix 3, asks 1.05 x P0 then 0.95, sleeps at 20:00, buys the pistol after the scheduling squeeze with $150 spare.
  - Cautious: no cop within 40 m, mix 2, fair asks (1.00 / 0.92), safe zones only, steps away from any cop within 14 m while carrying, pistol only with $300 spare.
  - Greedy: 15 m gap, mix 4, asks 1.15 / 1.00, works Depot Flats, sells until 02:00 when carrying, pistol as soon as it has $450.
  - Fighter: Default selling, pistol at once and shown (robbers x0.3), chases robbers down and takes the pack back (a cop in sight sees a civilian punched), punches cops within 2 m and shoots cops within 20 m at 2+ stars.
- **Cadence** (`--cadence`, headless assumption, not data): `fast` = the original one walk-up every 6 s anywhere; `real` = every 10 s in busy zones, 18 s plain, 25 s risky, +3 s per sale panel (from GAME_PLAN 8.1 buyer density). Headline numbers below use `real`; `fast` is the upper bound.
- New metrics in the report: Dex repaid time and on-time flag, pistol time, net worth (dirty + clean + product at wholesale) every 5 minutes, robberies, KOs, mercy fronts, and a **soft-lock detector**: Dex open, 0 stars, no product anywhere, no bag affordable (or shop locked), mercy front refused for any reason except once-a-day, and nothing to pay down, held for 60 s of play. The bot also now pays down part of a late tab when it is empty-handed (a move a player has; without it the bot would wait forever).

## Results before tuning (HEAD data, real cadence, 1,000 seeds each)

| Metric | Target (GAME_PLAN) | Default | Cautious | Greedy | Fighter |
|---|---|---|---|---|---|
| Reached stage-2 gate by 45 min | all | 99.9% | 83.3% | 99.7% | 99.4% |
| Gate time min / median / p90 (min) | 30-45, target 38 | 11.7 / **17.8** / 22.8 | 18.5 / 22.7 / 34.2 | 12.7 / 22.6 / 27.1 | 12.4 / **17.8** / 24.2 |
| Dex repaid: median min, on time | beat 12 at 12-16 min; on time >= 85% | **0.2**, 100% | 0.2, 100% | 0.2, 100% | 0.2, 100% |
| Pistol by 35 / by 45 | greedy 60-80% / >= 90% | 50.9% / 69.2% | 62.1% / 73.1% | 100% / 100% (median 2.7 min) | 99.9% / 100% |
| Net worth @45 p10 / median / p90 | >= 250 / 650-950 / <= 2,000 | 219 / **705** / 1,660 | 1,531 / 1,885 / 2,414 | 450 / 1,114 / 1,979 | 297 / 1,072 / 2,137 |
| Busted per run (% runs >= 1) | - | 6.26 (99.6%) | 0.00 (0%) | 5.26 (99.7%) | 6.32 (99.9%) |
| Caught (arrest) / KO per run | - | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 0 |
| Passed out per run (% runs) | - | 0 (0%) | 0 (0.3%) | 0.02 (1.9%) | 0 (0.1%) |
| Robbed per run (% runs) | - | 4.91 (99.5%) | 4.74 (99.5%) | 4.41 (97.6%) | 1.79, all recovered |
| Mercy fronts per run (% runs) | - | 2.14 (54%) | 0 | 1.45 (51%) | 2.35 (69%) |
| **Soft locks** | **0** | **0** | **0** | **0** | **0** |

Fast cadence (before): gate median 18.1 / 26.1 / 24.2 / 18.5 min; net worth @45 median 1,085 / 2,347 / 1,738 / 1,606; soft locks 0.

Money curve, Default real (median net worth): 5 min $566-704, 10 min $622-845, 15 min $683, then flat at $600-700 to minute 45. The flat line is busts: ~6 per run at a 30% dirty fine each eat the income. Cautious, which never gets searched, climbs steadily to ~$1,900.

## Findings

1. **Gate far too early (Major, tuned).** The gate fires on Day 3 morning at ~18 min. Trust from 20 to 40 takes two on-time deliveries at +8 x (1 - Tr/150) + 2 per extra can (~+11 each with mix 3 for Jo), and each sleep skips 12 game hours, so Day 3 arrives at ~15 real minutes.
2. **Dex is repaid in the first 15 seconds (Major, not data-fixable by me).** The player starts with $200 dirty and the front is $150, so the tab can be paid the moment Dex hands it over. Every bot in every run does this (100% "on time", median 0.2 min). Beat 12 (12-16 min), the debt objective and the 50%/90% reminders never happen. Dropping `start.dirty` would not fix it: one Steve sale ($66) plus $100 still covers $150 at minute 1. Needs a rule or plan change: for example Dex takes payment only after the front packs are sold, a bigger front, or a start of $50 with a $150 front and 2 game-day due. Route to systems-designer / James (GAME_PLAN 7.1/7.4).
3. **Pistol timing is a policy, not a price, problem.** Greedy/Fighter can afford $400+$50 by minute 3 because the $200 start minus the instant $150 payback plus four fast front packs covers it. Default (buys after the scheduling squeeze) lands 50-62% by 35 min. Fixing finding 2 delays this too.
4. **Busts are the main money sink: ~6 per 45 min for any bot that walks past cops.** In the headless world cops have a clear line within 30 m (no walls) and the bot walks straight lines, so `product_concealed` (35/s within 11 m) fills the meter on most close passes. Cautious, which steps away from cops, gets 0. Real players are between the two; the net-worth target is met by the naive player (median $633-705) and beaten by the careful one. No police data changed: the numbers are GAME_PLAN 9.1 values and the gap is mostly the headless world.
5. **No arrests or KOs in 16,000 runs**, Fighter included. The bot sprints at 7.5 m/s against cops at 5.6 m/s in open ground, so tackles never land. This says nothing about the real game; EscapeLab (M1-14) is the right place to judge escape, not this runner.
6. **Robbers cost ~5 packs (~$330) per run** (8% share of ~60 approaches). Fighter's chase recovers all of them. Within plan.
7. **Cautious misses the gate in 40% of runs after tuning (17% before)**: with mix 2 it earns fewer extra-can trust points, its 6-pack bag is often full of street packs when an order comes in, and it misses orders (-15). This is a real design pressure (carry cap vs orders), not a lock: those runs reach the gate later.
8. **Soft locks: 0 of 16,000 runs** (before and after, all styles, both cadences). No Critical issue. The mercy front, the take cut and the partial-payment path keep every run playable.

## Change made (customers.json, held back from the live tree)

| Key | Before | After | Why |
|---|---|---|---|
| `trust.onTimeGain` | 8 | **5** | ~half the trust per delivery, so one regular needs ~4 on-time deliveries (Day 5-6), not 2 |
| `trust.perExtraCanGain` | 2 | **1** | extra mix was giving half the gain on its own (Jo min mix 1) |
| `trust.extraCanGainMax` | 6 | **3** | same |

Sweeps (200 seeds x 4 styles, real cadence), gate median Default / Cautious / Greedy / Fighter and reach rate for Default: 8/2/6 = 17.8/22.7/22.6/17.8 (99.9%); 6/1/3 = 25.1/31.2/32.4/25.0 (97.5%); 5/2/4 = 25.2/34.5/31.8/25.1 (99%); **5/1/3 = 30.7/34.7/32.4/31.1 (94.5%)**; 4/1/3 = 32.4/42.0/39.9/31.8 (93%, Greedy reach 69%, Cautious 26%). 5/1/3 is the closest to 38 without large miss rates.

### After (5/1/3), real cadence, 1,000 seeds each

| Metric | Target | Default | Cautious | Greedy | Fighter |
|---|---|---|---|---|---|
| Reached gate by 45 min | all | 95.3% | 59.9% | 92.5% | 88.1% |
| Gate min / median / p90 | 30-45, 38 | 21.4 / **30.4** / 37.0 | 26.0 / **34.8** / 41.8 | 21.0 / **33.1** / 39.0 | 22.6 / **30.7** / 37.1 |
| Net worth @45 p10 / median / p90 | >= 250 / 650-950 / <= 2,000 | 199 / **633** / 1,635 | 1,512 / 1,874 / 2,378 | 443 / 1,043 / 1,933 | 313 / 992 / 2,058 |
| Busted / robbed / passed out per run | - | 6.26 / 5.00 / 0 | 0 / 4.73 / 0.01 | 5.26 / 4.52 / 0.02 | 6.37 / 1.74 recovered / 0 |
| Soft locks | 0 | 0 | 0 | 0 | 0 |

Fast cadence after: gate median 30.1 / 34.7 / 34.4 / 30.8 min; reach 95.4 / 52.9 / 93.0 / 91.0%; soft locks 0.

Example Default runs that miss the gate by minute 45 after tuning (all keep playing, none locked): seeds 17, 36, 64, 68, 88. Repro (with the tuned customers.json in place): `m1 --first 17 --seeds 1 --cadence real --trace`.

**Why it is held back:** 18 unit tests pin the GAME_PLAN 8.2 numbers by reading the shipped `customers.json` (`M1RegularsTests.OnTimeGain` x9, `RegularsReviewTests.OnTimeGainRoundsHalfAwayFromZeroForEveryTrust`, `CopSeenHandoverCostsFive`, `PayUsesTheTierRate`, `WaltTextsTheEveningBeforeAndOpensAtNine`, `InterfaceView`, `GateReachableEvenAfterJoLeaves`, `AllThreeLostThenWonBackThreeTimesThenTheGateIsReached`, `TwelveDaysOfRandomPlayKeepEveryRule(2,3)`). With the edit, `tests/run.cmd` ends `RUN: FAIL (step: test)` (18 failed / 1,735 passed). Applying it needs GAME_PLAN 8.2 updated to "+5 x (1 - Tr/150), +1 per special can above the minimum (max +3)" and those tests' expected values updated by their owners, in the same commit.

## Still open

- Finding 2 (instant payback) is the biggest gap against GAME_PLAN 4.3 and 7.4 and cannot be fixed in the three files I own.
- Net worth @45: Default p10 ($199) is just under the $250 floor because of busts; median and p90 are inside the band. Careful play is above the band ($1,874 median). If James wants careful play inside the band, the lever is prices (`products.json`, not mine) or street demand, not trust.
- Next: re-run after the instant-payback fix; then a bust-rate check with walls (Runtime playtest or EscapeLab) before touching police numbers.

## After Day-2 payback (HEAD 540b79a: trust 5/1/3 + Dex takes payment from Day 2 07:00)

Fresh `git archive HEAD` copy, 1,000 seeds x 4 styles, real cadence, `--full`. One bot fix first: the bot kept walking to Dex to pay on Day 1 and got refused all day (a bot loop, not a game lock). For these numbers `M1Bot.cs` pays only when `Dex.TakesPayment(clock)`, and the soft-lock check only counts "can pay down" when Dex takes payment (3 lines). **That fix is not in the live tree:** with it, `M1RunTests.ScriptedBot_ReachesStageTwoGate_Inside45Minutes(5)` fails (seed 5 at fast pace: 7 busts, no gate by 45 min, no lock; ~5% of runs miss by 45 since the trust tuning), so `run.cmd` ends `RUN: FAIL (step: test)`. The live bot stays at HEAD (it idles at Dex through Day 1, which passes that test by luck). Change request for the test owner: make the test pass when 4 of the 5 seeds reach the gate, or pick 5 seeds that do, then apply the 3-line bot fix.

| Metric | Target | Default | Cautious | Greedy | Fighter |
|---|---|---|---|---|---|
| Reached gate by 45 min | all | 94.7% | 53.6% | 92.2% | 91.7% |
| Gate min / median / p90 (min) | 30-45, 38 | 22.1 / **31.7** / 37.5 | 33.4 / **34.4** / 42.1 | 22.3 / **32.7** / 40.8 | 21.7 / **31.5** / 38.2 |
| Dex repaid median (p10-p90), on time | 12-16 min; >= 85% | 7.0 (5.5-8.0), 97.8% | 7.9 (7.7-8.0), 100% | 7.7 (6.1-9.4), 100% | 6.6 (5.6-7.9), 99.7% |
| Pistol median; by 35 / by 45 | greedy 60-80% / >= 90% | 29.2; 39.0% / 59.1% | 29.9; 47.7% / 59.0% | 8.7; **99.9%** / 100% | 8.0; 100% / 100% |
| Net worth @45 p10 / median / p90 | >= 250 / 650-950 / <= 2,000 | **217** / 631 / 1,591 | 1,529 / 1,955 / 2,471 | 396 / 1,044 / 1,871 | 298 / 989 / 1,998 |
| Busted / robbed / mercy fronts per run | - | 6.28 / 5.24 / 2.28 | 0 / 4.76 / 0 | 5.26 / 4.93 / 1.27 | 6.42 / 2.21 / 2.17 |
| Soft locks | 0 | **0** | **0** | **0** | **0** |

Misses: payback lands at ~7 min (Day 2 07:00 comes right after the 20:00 sleep at 7.5 real min), short of beat 12's 12-16 min; greedy pistol by 35 is 99.9% (target 60-80%); Default p10 net worth $217 (< $250, busts); Cautious reaches the gate in only 54% (full bag vs orders, see finding 7).

**Proposed, not applied (dex.json, not mine): `dex.front.paybackFromTime` "07:00" -> "13:00".** Checked on 200 seeds x 4 styles: payback median 9.8 / 10.9 / 10.3 / 9.6 min (on time 96-100%), greedy pistol median 11.3 min (still 99.5% by 35), gate medians unchanged (31.9 / 34.4 / 32.9 / 31.3), net worth @45 Default median $663, soft locks 0. It moves payback closer to the 12-16 min window without touching the gate; greedy pistol timing would still need a price or unlock change (weapons.json / Lefty rule).

## Seed 9 (no sale, 4 pass-outs): bot-only, no player soft lock

Trace (`m1 --first 9 --seeds 1 --trace`): the bot is busted before Steve's sale, so it loses the 4 fronted packs while beat 3 (FirstBuyer) has fired and beat 4 (FirstSale) has not. M1Bot's `steve` branch (`FirstBuyer && !FirstSale` → `SellToSteve`) runs before sleep, mercy and street, and `SellToSteve` returns 0 with no pack. The bot spins there for 45 min and passes out every night because it never reaches the sleep branch.

A real player is not stuck:
- With no product and $93 dirty (< $130 net worth), Dex's mercy front is open.
- Any street sale fires FirstSale (`Opening.OnSale`), so Steve is not required.

Check on a scratch copy: gating that branch on `Run.HoldsProduct` takes seed 9 to the gate at 39.4 min (first sale 227 s), 48/50 at 45 min, 0 soft locks. No rule change is needed. The one-word bot fix (`&& Run.HoldsProduct` on the steve branch) is economy-designer's call; it is not applied, so M1Bot.cs is unchanged.
