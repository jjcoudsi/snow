# economy-designer — Wave 1

**Summary**
- M1 is a tight two-product loop (Street Cut, Beach Powder): Dex fronts one Street Cut bag for $150 owed, the player nets about $110-190 per bag, and the pistol ($400) lands at minute 28-38 for a typical run. Median cash at minute 45 is about $650-950.
- Price per pack = shell + special cans x product price x quality x cut x demand x trust/haggle. The 0-6 mix trades money per pack against search risk and stash heat. Cutting pays at most +13% and costs trust.
- Getting caught takes carried product and part of the dirty cash you carry, never clean cash or the stash, and there is a $50 floor. Dex's "mercy front" makes broke-forever impossible. Saturation, laundering caps and casino edge plus caps prevent infinite money.

Production stays abstract: a "bag" is a stock unit that fills 12 special cans. Packing, cutting and packaging are stations and timers.

## 1. Wallets and start
- **Clean $** (legit): property, Pike bribes, hiring fees, front businesses. **Dirty $** (street): bags, soda, guns, ammo, street costs.
- Start: **$200 clean** (your savings), fists, a motel room that Dex prepays for the first 3 game days, and an empty stash.
- Day length assumption: **15 real minutes per game day** (`daySeconds` 900), so M1's 45 minutes is about 3 days. Game-designer owns this. If it changes, the deadlines below scale with it.
- Rule: street purchases spend dirty money first. Clean money is spent only after a one-time prompt, "Use clean cash?". This fixes E-01.

## 2. Products

The street price is per special can. The bag cost is per 12 cans. Heat is per special can carried, packed or stored, and stacks with `heatPerSpecial`.

| Product | Stage / milestone | Bag cost | $/special can | Street demand* | Heat x | Base quality (1-5) | Who buys |
|---|---|---|---|---|---|---|---|
| **Street Cut** | 1 / **M1** | $130 (front: $150 owed) | $22 | 70% | 1.0 | 2 | Anyone |
| **Beach Powder** | 1-2 / **M1** | $300 | $38 | 50% | 1.4 | 3 | Most; 2 of the 3 M1 regulars |
| Rock | 2 / M2 | $160 | $26 | 85%, sells 40% faster | 2.2 | 2 | Street, quick buys |
| Fishscale | 2-3 / M2 | $720 | $105 | 10% | 1.6 | 5 | Rich regulars only (Dr. Feld, Chad) |
| Glacier | 5 / M5 | $30/can production | $85, +1% per brand rep level (max +30%) | 60% | 1.2 | 4 | Everyone, once branded |
| Blue Peak | 5-6 / M5-6 | $1,500 | $240 | 0% | 3.0 | 5 | Casino and penthouse clients, 2-4 orders/day |

*Street demand is the chance that a random street buyer wants that product.

**Demand saturation (all products):** each sale in a zone multiplies that product's price there by 0.96. The price recovers 2% per minute, and the floor is 60%. This is the main anti-spam tap.

## 3. Pack price, mix, quality, cut, packaging

`PackPrice = 10 (Snowcap shell) + s x P x Qm x Sat x Deal`

- s = special cans (0-6, existing mix)
- P = the product's $/can
- Qm = the quality multiplier (Q1 0.70, Q2 0.85, Q3 1.00, Q4 1.20, Q5 1.45)
- Sat = zone saturation
- Deal = the haggle result (0.8-1.3) or the trusted-customer rate

A real can costs **$1** (`sodaCost` drops from 3 to 1).

| Mix s | Street Cut pack | Beach Powder pack | Packs per bag | Search find chance (per pack) | Stash heat per pack |
|---|---|---|---|---|---|
| 1 | $29 | $48 | 12 | 45% | 1.6 x heat |
| 2 | $47 | $86 | 6 | 55% | 3.2 x |
| 3 (default) | $66 | $124 | 4 | 65% | 4.8 x |
| 4 | $85 | $162 | 3 | 75% | 6.4 x |
| 6 | $122 | $238 | 2 | 95% | 9.6 x |

(The prices above use Qm for each product's base quality. Find chance = min(0.95, 0.35 + 0.10 x s). A pack with 0 special cans is never seized.)

Low mix means more packs, more sales, more time and a lower bust risk. High mix means fast money and the bust takes more of your product.

**Cut (abstract "stretch" station):**

| Cut | Cans per bag | Quality | Bag value vs clean | Trust effect | Street refusal |
|---|---|---|---|---|---|
| 0 Clean | 12 | base | 1.00 | +2 with picky regulars | normal |
| 1 Stepped | 16 | -1 | 1.13 | -3 if below their standard | +5% |
| 2 Stomped | 20 | -2 | 1.08 (Q floor 1) | -8, 25% complaint | +15%, plus +5% call-cops chance |

**Packaging:**

| Packaging | Milestone | Cost | Effect |
|---|---|---|---|
| Plain bag | M1 | $0 | No disguise: cop notice range x1.5, search finds 100% |
| Snowcap six-pack | M1 (default) | soda cans | The table above |
| Snowcap Gold foil | M2 | +$3 per pack | +10% price to trusted customers, +2 trust, find chance -10% |

## 4. Customers and haggling (M1)

- **Haggle accept chance:** 92% at an offer of 1.0x, 70% at 1.1x, 45% at 1.2x, 20% at 1.3x. Above 1.3x is always refused, and two refusals make the buyer walk.
- **Street risk per approach:** 3% they try to rob you (1% if your pistol is visible; you lose 1 pack or $20-60, and you can chase them). 4% they call the cops, x2 while you are Known.
- **M1 regulars (proposal; narrative-designer picks):**
  - Lil Tony: Street Cut, any quality, budget $80.
  - Brenda: Beach Powder, Q3+, evenings, budget $160.
  - Gus: either product, mix 2+, budget $120.
- **Trust (0-100):**

  | Event | Trust change |
  |---|---|
  | On-time correct order | +8 |
  | Late | -5 |
  | Wrong product or below their standard | -10 |

  | Trust level | Unlock |
  |---|---|
  | 25 | Orders of 2 packs |
  | 50 | Pays 1.10x, plus 1 referral |
  | 75 | 3 packs, pays 1.20x, a side job |

  Below 0 they leave, and 30% of leavers snitch (+1 Known level).

## 5. Dex's front (M1 story pressure)

- **Front:** 1 Street Cut bag (12 cans) for **$150 owed** (wholesale $130). It sells for about $260-300, so the first bag nets about $110-150.
- **Due:** "by tomorrow night", which is 22:00 on game day 2 (about minute 28). Dex texts at 50% and 90% of the time left.
- **Late escalation (never a game over):**

  | When | What happens |
  |---|---|
  | At the deadline | Dex won't sell Beach Powder or front anything until you pay; -10 Dex loyalty |
  | +1 day | Vig: owed +$25 per day, up to a cap of $225 owed |
  | +2 days | Dex "takes it out of your hand": 50% of each sale goes to him until you're square |
- **Repaid on time:** +10 loyalty, Beach Powder unlocks (if rep is 4 or more), and he introduces the back-room gun guy at rep 8.
- **Mercy front (anti-broke):** if dirty + clean + the value of carried and stashed product is below $130 and you owe nothing, Dex fronts another Street Cut bag. It is at most once per game day and costs -5 loyalty after the first time. A bag always restores about $110 or more of profit.

## 6. Pistol and guns
- **Pistol: $400 dirty**, comes with 1 magazine. Ammo is **$15 per 12-round magazine**. The gun guy unlocks after Dex is repaid and you reach rep 8 (about 8 sales).
- Earliest skilled run: about minute 22. Median: minute 30-35. 90% of runs by minute 45 (sim target).
- Later guns (M2+): SMG $1,800, shotgun $1,400, rifle $4,500, armor $350, armor plate refill $60.

## 7. Laundering

| Channel | Milestone | Rate (clean per $1 dirty) | Daily cap |
|---|---|---|---|
| Snowcap machines (v1-v3) | **M1** | 0.85 | $200 each, $600/day total |
| Laundromat front | M4 | 0.90 | $1,500 |
| Car wash front | M4-5 | 0.90 | $4,000 |
| Casino stake | M6 | 0.93 | $15,000 |

Clean money sinks in M1:
- Pike bribe: **$150 clean**. Clears the Known level and costs nothing in stars; 1 per day. Scales x stage number.
- Garage: $900 clean (M2+, as the future stash).

Laundering always loses value, so there is no arbitrage. The caps keep property purchases paced.

## 8. M1 money flow and target cash curve (dirty + clean)

Faucets: street sales and trusted orders. Sinks: bags, soda, Dex, pistol, ammo, bribes, busts, laundering fees. Assumes about 75 seconds per sale on average and one bust in 45 minutes (about -$200).

| Minute | Event | Cash |
|---|---|---|
| 0 | Meet Dex, bag fronted (owe $150) | $200 |
| 4 | Packed 4 Street Cut packs at mix 3 | $188 |
| 11 | Bag 1 sold (4 x ~$66 plus haggle) | ~$460 |
| 12 | Pay Dex $150, buy a Street Cut bag $130 | ~$170 |
| 19 | Bag 2 sold | ~$440 |
| 20 | Beach Powder unlocks; buy a bag $300 | ~$130 |
| 28 | Beach Powder bag sold (4 x ~$124 plus a regular's bonus) | ~$660 |
| 30-35 | **Pistol $400 + 1 magazine $15**, next Beach Powder bag | ~$250 → ~$770 |
| 45 | 1 more bag, one bust, $150 bribe | **target median $650-950** |

Income runs about $25/min early (Street Cut) and about $30/min with Beach Powder (bag profit about $184). Later-stage targets in $ per minute gross: Corner 150, Crew 400, Warehouse 1,200, Factory 3,000, Kingpin 6,000. Payroll and upkeep should take 30-45% of gross from stage 3 on.

## 9. Getting caught (sting, not delete)

None of these ever touch clean cash or stashes. Cash floor: no penalty takes you below $50.

| Event | Loss |
|---|---|
| Busted (search finds product, or caught at 1-3 stars) | All carried special packs and loose cans. 20% of carried dirty cash (cap $300). About 3 game hours in holding. +1 Known level. The gun is confiscated and Pike sells it back at 50% for 1 day. |
| Knocked out | Carried product. 25% of dirty cash (cap $400; `deathCashLoss` currently has no cap). $60 clinic bill. Wake at the motel. |
| Dealer arrested (M2) | His stock. Bail is $100 x stage, or he is out the next day. |
| Raid lost (M4) | That site's product. Each piece of equipment has a 50% chance to be lost. Crew there arrested (bail $150 each). Cash in the safe is lost only if it is not in a vault upgrade. |

Remove the strikes and the 3-strike game over.

## 10. Later stages: wages, property, casino

**Wages** (paid daily in dirty money; the hire fee is 2 days' wage in clean money):

| Role | Wage per day | Notes |
|---|---|---|
| Dealer | $60 | Plus a 20% cut |
| Packer | $80 | |
| Driver | $100 | |
| Guard | $120 | |
| Manager | $250 | Plus 5% of the site |

Unpaid wages drop loyalty by 15 per day, which raises the chance of theft or poaching.

**Property** (bought with clean money; upkeep is per day):

| Property | Cost | Upkeep per day |
|---|---|---|
| Motel | — | $25 rent after day 3 (accrues and never evicts) |
| Garage | $900 | $15 |
| Safehouse | $2,500 | $30 |
| Warehouse | $12,000 | $150 |
| Factory | $60,000 | $600 |
| Laundromat | $6,000 | — |
| Car wash | $18,000 | — |
| Casino stake | $150,000 | — |
| Penthouse | $250,000 | $500 |

**Casino (M5; in-game cash only; odds shown on every table)** — buy chips with dirty money, cash out as clean up to the laundering cap:

| Game | House edge | Limits (M5) | Limits (VIP, M6) |
|---|---|---|---|
| Blackjack | ~0.5% (6 decks, reshuffle every hand, 3:2, dealer stands on soft 17) | $10-$500 | $50-$5,000 |
| Roulette (single zero) | 2.7% | $5-$1,000 total per spin | |
| Slots | 10% (RTP 90%, max 500x the bet) | $1-$100 | |

Casino caps: winnings cashed out per day are capped at $10,000. The RNG state is saved and you cannot save inside the casino, so there is no save-scumming. The expected value is always negative, so the casino is a sink.

## 11. Infinite-money and broke-forever risks

| Risk | Prevention |
|---|---|
| Spamming one corner | Saturation 0.96 per sale, 60% floor |
| Endless high-mix margins (current code: $10 + $42 x s, $15/can cost, about 280% margin) | New table: margins of 70-90% |
| Laundering loops or casino as a mint | Rate below 1, daily caps, house edge, win cap, saved RNG |
| Trusted order size growing without limit | Capped at 3 packs (M1) and 6 (M2) |
| Cut exploit | Maximum +13% value, paid for in trust |
| Mercy front abuse | Only when broke and owing nothing; once a day; costs loyalty |
| Broke forever | $50 floor, mercy front, no clean cash or stash loss, Street Cut always in stock |
| Death spiral from busts | Known decays; Pike bribe; low-mix packs hide 45% of the time |

**Sim targets for analytics-engineer (1,000 runs):**
- Dex repaid on time: 85% or more.
- Pistol by minute 35: 60-80%. By minute 45: 90% or more.
- Cash at minute 45: median $650-950, p10 ≥ $250, p90 ≤ $2,000.
- Broke after minute 12: under 10% of runs, with 95% of those recovering within 6 minutes.

Sim inputs:
- Sale time: lognormal, mean 75 seconds, sd 30.
- Haggle and risk: as in §4.
- Search: 1 per 6 minutes carried, x1.5 while Known.
- Escape after a failed search: 50%.

## 12. Bugs found

| ID | Severity | File:line | Steps | Impact | Suggested fix |
|---|---|---|---|---|---|
| E-01 | Medium | SnowGame.cs:208 | Have both clean and dirty money, then buy a brick with more than your dirty cash | Spend() silently uses clean money, so a property purchase is blocked later | Dirty-first, then prompt before using clean |
| E-02 | High | SnowGame.Play.cs:654, 671 | Get busted or raided 3 times | Strikes lead to game over, which goes against "sting, not delete" | Use the penalties in §9 |
| E-03 | Medium | SnowGame.cs:206, SnowConfig.cs:71-75 | Buy a brick and pack mix 6 | $180 brick → about $1,000 in sales, with no saturation, so money runs away | Use the tables in §2-3 |
| E-04 | Low | SnowGame.Play.cs:680 | Black out with a large amount of dirty cash | 30% loss with no cap | Cap it at $400, with the $50 floor |

## Open questions
1. Is 15 minutes per game day right? Dex's deadline and the laundering caps both depend on it.
2. Does Dex supply Beach Powder, or does Marco take over in M2?
3. Should a bust confiscate the pistol (a strong sting), or only its ammo?

## Depends on
game-designer (day length, stage gates), narrative-designer (Dex arc, the 3 regulars), systems-designer (heat/Known formulas), analytics-engineer (the 1,000-run sim), gameplay-programmer (data-driven product and wallet structures).
