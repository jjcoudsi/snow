# game-designer — Wave 1

**Summary**
1. Each stage adds one new verb: hustle strangers, keep appointments, delegate corners, defend stock, run production, play politics. Numbers grow too, but the verb is what changes.
2. Stars 1-5 come from visible triggers. You escape by breaking line of sight, then waiting out a search. After that you stay "known" for a while: cops spot you 1.5x faster and from 1.5x farther. Getting caught costs product, cash and time, never the save.
3. M1 runs about 38 minutes from Start to the Corner. Pressing Start puts you in control within 5 s and Dex hands you the bag by 0:45. There is a new, tense or funny beat about every 2 minutes, and all of it comes from 4 systems, not scripts.

---

## 1. Stage loops (M = milestone)

| Stage | New verb | 30-s micro loop | 5-15 min meso loop | Pressure | M |
|---|---|---|---|---|---|
| 1 Crook | **Hustle**: read a stranger, offer, haggle | Spot a buyer's tell, then pitch, haggle and hand over | Sell the bag, pay Dex, restock | Cops on foot, risky strangers | M1 |
| 2 Corner | **Keep appointments**: phone orders, schedules, quality matching | Plan the route, pack the right mix, deliver on time | A trust tier with a regular unlocks bigger orders and referrals | Too many orders to carry and late penalties. Vince offers loans | M1 (3 regulars) / M2 (all 8) |
| 3 Crew | **Delegate**: put dealers on corners, resupply them, protect turf | Drop stock off, collect cash, check corner heat | Claim a block, hire, handle an arrest or a skim | Every dealer adds heat. Dealers can be poached or arrested | M2-M3 |
| 4 Warehouse | **Defend and move**: storage, packers, guards, raids | Check the stations, the shelves and the heat gauge | Raid warning, then a choice: clear, bribe, sneak or fight, then relocate | Raids and forced moves | M4 |
| 5 Factory | **Produce and ship**: abstract lines (stations, timers, upgrade minigames), drivers, convoys | Tune a line and dispatch a truck | Hit a shipment quota while guarding against a rival hit, then make payroll | Rivals, payroll, the big drop | M5 |
| 6 Kingpin | **Broker**: several sites, casino stake, buy Pike's bosses, Dex's late choice | Pick which fire to put out | Finish a story act against Vince | Everyone wants you gone | M6 |

Rule for the stage gates: a gate opens on a **story beat plus a skill shown**, not on a cash number alone. Example: stage 2 opens once you have paid Dex *and* reached trust 2 with one regular.

## 2. The 5-star police system

**Suspicion first.** Each cop has a visible awareness pip: empty, then "?", then "!". Suspicious acts fill it only while that cop has line of sight (LOS). The existing rates are kept (`suspRate` 55/s for product seen close, `suspGun` 20/s). Running near cops, dealing in view, trespassing, curfew (00:00-06:00) and a stolen car are added. When the pip is full, the cop asks to stop and search you. Comply and the search finds whatever you carry visibly. Run and you get 1 star.

| Star | Triggers | Response | Lose-them timer (out of LOS) | Known after |
|---|---|---|---|---|
| 1 | Seen dealing, fleeing a search, a street buyer calls it in | 1-2 nearby foot cops chase to search or arrest. No shooting | 12 s | 3 min |
| 2 | Punching anyone in view, resisting arrest, stolen car (M3) | +2 units, patrol car circles (M3). Batons, tasers at 4 m | 20 s | 5 min |
| 3 | Gun drawn near cops, shooting at police | Armed response, cops fire (`copAccuracy`), roadblocks on the 2 bridges | 35 s | 8 min |
| 4 (M2) | Officer down, a shootout longer than 30 s | Tactical squad flanks and closes exits | 50 s | 12 min |
| 5 (M2) | Officers down at 4 stars for 90 s | Citywide response, helicopter spotlight | 70 s | 20 min |

**Escape:** when LOS breaks, cops go to your **last known position**, shown as a ghost marker on screen. From there they sweep a search cone that widens 2 m/s. The lose-them timer only counts down while no cop has LOS. Modifiers:
- Interiors (motel, diner, laundromat) and crowds of 4 or more NPCs within 3 m count the timer down 2x.
- Crouching in an alley counts it down 1.5x.
- Re-sighting resets the timer to 50%, not to 0, so escapes feel winnable.

**Known (lingering awareness):** a meter starts at the duration above.
- While known, cop notice range is 1.5x and the pip fills 1.5x faster. Cops who spot you say a line ("Hey, it's you again").
- It fades in real time.
- A change of clothes at the motel wardrobe ($40 thrift shirt) halves what is left.
- Pike's bribe clears it.
- A HUD eye icon with a draining ring always shows it.

**Caught:**
- You lose the product you carry and 30% of carried dirty cash (`deathCashLoss`).
- You wake in the motel the next morning, 8 hours later. Orders missed in that time cost trust.
- Stash, clean cash and the save are untouched. No strikes, no game over.

**Fairness rules:** only cops with a pip can raise suspicion. Every star gain shows its reason as a HUD toast ("Seen dealing ★"). Cops never spawn in your view.

## 3. Raid and relocate loop (M4)

1. **Heat per property** comes from stored units per hour, foot traffic (deliveries, crew), and snitches (a regular you let down, or an arrested dealer).
2. **Thresholds:**

   | Heat | What happens |
   |---|---|
   | 50 | Warning signs: an unmarked car parks outside, Pike texts |
   | 75 | Surveillance: plainclothes walk-bys, cameras across the street |
   | 100 | Raid at a set hour, 2 in-game hours out |

3. **Choices:**
   - Clear out: move the stock yourself.
   - Bribe Pike: heat -50, escalating price.
   - Sneak stock out the back.
   - **Fight**: guards, doors and cameras slow the squad.
4. **Fend them off → the site is burned.** A 3:00 real-time relocate window starts. You load product, cash, stations and crew into vehicles. Each vehicle has a capacity in crates, and crew carry 1 each. You drive to a pre-owned backup site, or to an expensive "emergency lockup". Whatever is left behind is seized, and you get 2 stars plus 10 min known.
5. **Lose the raid:** stock and stations are seized and present crew are arrested (bail later). The property survives with heat at 0.
6. **Never** game over. A burned site can be rebought after 3 in-game days.

## 4. Milestone 1 contents

- **Products:**

  | Product | Price | Heat | Buyers | Source | Look |
  |---|---|---|---|---|---|
  | Street Cut | $20/pack | Low | Easy to sell | Dex's front | Plain Snowcap can |
  | Beach Powder | $45/pack | Medium | Picky buyers | Marco, after Dex introduces him | Gold-tab can |

  The existing 0-6 special-can mix becomes **cut level**. More real cans means a cheaper pack, but it fails picky buyers.
- **Trusted customers (3 of the 8):**

  | Name | Wants | Standard | Budget | Schedule | Personality: what it teaches |
  |---|---|---|---|---|---|
  | **Skater Jo** | Street Cut, 1-2 packs | Any cut | $40 | Afternoons, the boardwalk | Funny and flaky. Sometimes pays in skate-shop credit. Teaches: easy trust |
  | **Brenda** | Beach Powder, 2 packs | Cut ≤3 | $100 | After her 18:00 diner shift | Reliable and blunt. Gives the first referral. Teaches: schedules |
  | **Old Walt** | Beach Powder, 1 pack | Cut ≤1 | $50 | 09:00, the park bench, exact time | Gentle but proud. **Snitches if let down twice.** Teaches: stakes |

  Trust runs from 0 to 5. On time and to standard: +1. Late or below standard: -1. Tier 2 unlocks bigger orders, tier 3 a referral or a favor.
- **Street selling:** NPCs with a buyer tell (lingering by a Snowcap machine, looking around) can be approached with E. Each has a hidden type that leaves a readable hint:

  | Type | Share | Hint | What happens |
  |---|---|---|---|
  | Buyer | 60% | Normal manner | Buys |
  | Haggler | 20% | Counts coins | Haggles |
  | Robber | 10% | Hands in pockets, a nervous glance | Grabs 1 pack and runs. Catch him and punch him to get it back. Being seen punching gives ★★ |
  | Caller | 10% | Phone already out | Refuses, then walks off dialing. You have 5 s to talk them down ($10) or leave, otherwise ★ |

  The haggle is 3 rounds. Each counter-offer that is too high risks a walk-off. You can refuse any buyer.
- **Fists only** at the start. The **pistol** costs $600 dirty from the back-room seller behind the pawn shop. Dex points you there at around minute 30.
- **Stars 1-3**, escape, known, caught (all as above).
- **Kept as they are:** laundering at the vending machines, and Pike's bribe (it clears known).

## 5. M1 minute by minute (target: stage 2 at 38 min, range 30-45)

N = new, T = tense, F = funny.

| Min | Beat | Type |
|---|---|---|
| 0:00 | Start. Motel room, control in under 5 s. Phone buzzes, Dex: "Outside. Now." | N |
| 0:45 | Car park. Dex fronts 6 Street Cut packs: "$300. Pay me back, you're on." A 3-line scene | N |
| 2 | Dex walks you to the boardwalk, points out a buyer tell, and you make a first easy sale | N |
| 4 | Solo hustle. First haggler, using the haggle UI | N |
| 6 | First Caller. A phone-out stranger: talk them down or walk | T |
| 8 | A cop patrol crosses the plaza. The suspicion pip appears and you learn to hide the bag | T |
| 10 | Skater Jo buys, gives you her number and becomes the first regular | N/F |
| 12 | First Robber grabs a pack. Chase and punch. If a cop sees it, 2 stars | T |
| 14 | Escape tutorial through play: ghost marker, hide in the laundromat, stars drop | T |
| 16 | Walking past cops. They recognize you ("known") and the eye icon shows | N/T |
| 18 | Bag sold. Pay Dex $300. Dex introduces Marco and Beach Powder | N |
| 20 | Buy Beach Powder, pack at the bench, and pick a cut level | N |
| 22 | Brenda texts (a Jo referral): 2 Beach Powder, cut ≤3, after 18:00 | N |
| 24 | Night curfew patrols make you route around them | T |
| 26 | Brenda delivery. A funny diner exchange | F |
| 28 | Day 2, 09:00. Old Walt on his bench wants cut ≤1 and stresses exactness | N |
| 30 | Dex: "You need a piece." Pawn shop back room. Buy the pistol for $600 | N |
| 32 | Jo orders while Walt's time window overlaps. The first scheduling squeeze | T |
| 34 | A random street event, such as a rival kid shoving a fight on you or a cop shaking down Jo | T/F |
| 36 | Trust 2 with Brenda. She refers 2 new names, which arrive in M2 | N |
| 38 | Dex: "More orders than you can carry. Let's talk crew." **Stage 2: Corner.** Autosave | N |

The beats come from 4 sources: **story texts** (Dex, regulars), **street type rolls** (callers and robbers every 4-6 min), **police patrols** crossing routes (8-min spacing), and **random street events** (a 6-min timer from minute 20). Sleeping in the motel bed saves. There is also an autosave after each paid debt and after the stage change.

## 6. What the old 7-day debt run becomes

| Old | New |
|---|---|
| Vince's $8k uncle-Ray debt with day deadlines | Story. Vince texts at stage 2 offering loans with interest and becomes the rival by stage 4. No timer |
| `debtDay2-7` amounts | Removed. Dex's $300 front is the M1 goal |
| 3 strikes, then game over | Removed. Caught = penalties (§2) |
| `Scene.Over`, final score | Removed. The day recap remains on sleep |
| 7 days, `daySeconds` | The day clock stays, for schedules and curfew. Open-ended |
| Stash heat raids, Pike's raid tip | Shelved to M4 (raid loop) |
| Marco bricks, packing bench, special-can mix | Kept. The mix becomes cut level |
| Dex hired at rep 3 for $350 clean | Dex becomes the friend who fronts the bag, and is the first crew member at stage 2-3 |
| Garage | M2 (second stash), then M4 property |

## Open questions
1. Should the pistol be gated behind stage 2, or only behind $600 (an early buy is possible but risky because it adds 3-star triggers)?
2. Should getting caught skip 8 hours (missed orders hurt) or just respawn (softer)?
3. Is curfew in M1, or does it pile on too much at once?

## Depends on
narrative-director (Dex arc, text lines), systems-designer/economy-designer (prices, trust math), level-designer (hide spots, pawn shop, boardwalk routes), ai-programmer (LOS search, ghost marker), ux-designer (pip, stars, known eye, haggle UI), lead-programmer (save points, Sim/ split).
