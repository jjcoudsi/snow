# SNOW — Game Plan (single source of truth)

Owner: producer. Built from the 48 Wave 1 reports in `docs/studio/wave1/` and James's `VISION.md`.
Rule of precedence: **James's VISION > this file > any Wave 1 report.** Where reports disagreed, design went to creative-director's view, tech to technical-director's, scope to the producer. Every resolved conflict is in the **Decisions log** (section 12). Items marked *(James to confirm)* are the producer's recommendation on something that is James's call.

Tags: **[M1]** = Milestone 1 "Fists and $200" (the build target). **[M2]..[M6]** = later milestone. Nothing here has been compiled or run; every feel, look and performance claim **needs a Unity test**.

All production stays abstract and fictional: "bags", "special cans", "packs", stations and timers. No real substances, recipes, quantities or steps, anywhere.

---

## 1. Identity

**Pitch (James):** You start with your fists and $200. Your best friend puts you on with a little coke. You climb from corner crook to kingpin in a sunny cartoon beach town where the cops are always watching. In game text the product is only ever "snow", "product", "the special cans" or its product name. The words "coke"/"cocaine" never appear in game.

**Positioning:** a friendship comedy with a corner-store economy and fair cops. First person, single player.

### 1.1 Pillars (creative-director; every department checks against them)

| # | Pillar | Test: "between X and Y we choose…" |
|---|---|---|
| P1 | **Sunny Side**: the joke is the contrast; the town never turns grim | the specific absurd detail over gritty realism |
| P2 | **Hidden in Plain Sight**: Snowcap Cola is the core verb | the mechanic that touches suspicion or cover |
| P3 | **People, Not Numbers**: every relationship has a name, face and memory; Dex is the heart | a person reacting over a stat bar |
| P4 | **Fair Heat**: the player always knows who sees them, why, and the way out | clearer cops over smarter cops; no cue = cut it |
| P5 | **New Verbs, Not Bigger Numbers**: each stage adds a new thing to do | the new action over +20% |

Anti-pillars: no grimdark, no gore, no sim spreadsheets, no grind walls, no real-world how-to, no online or real-money anything.

### 1.2 Tone rules
- Funny: deadpan texts, petty customer quirks, cops embarrassed by soda, Pike's "paperwork", cartoon tumbles, haggling farce, gulls.
- Never: showing use/overdose/withdrawal, real drug names or chemistry, minors as customers or dealers (every customer reads as an adult), sexual content, torture, slurs, ethnic stereotypes, real police-brutality imagery, real brands, rewarding violence on civilians or police with money or score.
- Downed cops are a cartoon **KO** (dizzy stars, carted off). No red "kill" marker or kill sting on anyone. Consequences (stars) stay. [M1]

### 1.3 Identity guardrails
Never copy names, characters, maps, UI, missions or art from Schedule I, GTA or any other game. Specific rulings:
- **Stars stay stars** (James's word). They are drawn in SNOW's chunky rounded style, gold `#ffd34d`, never a "WANTED" text label. *(James to confirm)*
- The 0-6 "special cans" mix is about **concealment and value**, never ingredient mixing or effects.
- The opening has no disaster intro. It starts warm: Dex outside the Sunrise Motel.
- "Known" (lingering awareness, in-world the BPD **Lookout Sheet**) is SNOW's police hook.

---

## 2. The climb (all milestones)

| Stage | You are | New verb | Pressure | Milestone |
|---|---|---|---|---|
| 1 Crook | alone, fists, $200, motel room | **Hustle**: read a stranger, offer, haggle | foot cops, risky strangers | **M1** |
| 2 Corner | dealer with regulars | **Keep appointments**: orders, schedules, standards | too many orders to carry | **M1** (3 regulars) → M2 (all 8) |
| 3 Crew | boss with dealers | **Delegate**: dealers on corners, resupply, protect turf | heat per dealer, poaching, arrests | M2-M3 |
| 4 Warehouse | operator | **Defend and move**: storage, packers, guards, raids, relocate | raids, forced moves | M4 |
| 5 Factory | supplier | **Produce and ship**: abstract stations/timers/minigames, drivers | rivals, shipments, payroll | M5 |
| 6 Kingpin | running Bayview | **Broker**: several sites, casino stake, politics | everyone wants you gone | M6 |

Stage gates open on **a story beat plus a skill shown**, never on cash alone. Stage 1 → 2 takes **30-45 minutes** (target 38).

**Stage 2 gate (end of M1):** Dex's first front repaid **and** one regular at trust tier "Regular" (≥ 40) **and** it is Day 2 or later. Dex: "You've got more orders than you can carry." Autosave. The Corner's new content is M2.

---

## 3. World [M1 subset marked]

Bayview is today's 4×3 `Town.cs` grid (blocks 46×40 m, roads 9 m). Grow the grid later; never rebuild it.

| District | Places | Police | Milestone |
|---|---|---|---|
| **Sunrise Row** (NW) `sunrise_row` | Sunrise Motel (home, Room 7), Mel's Diner, Suds Laundromat | low | **M1** |
| **Fountain Square** (centre) `fountain_square` | park + fountain, police station (Pike), Palm Apts, chapel | high: 2 cops within 40 m | **M1** |
| **The Boardwalk** (south + beach) `boardwalk` | Pixel Arcade (Lefty's back door), Strip Mall, beach huts, billboard | medium | **M1** |
| **Depot Flats** (east) `depot_flats` | Snowcap depot, garage, Seaview Flats, vending v2/v3 | low by day | **M1** (walkable; garage M2) |
| **The Pier** | Marco's stall | very low | M1 walkable, Marco M2 |
| Gull Point / Saltworks / The Bluffs | warehouses / factories / casino + penthouse | — | M4 / M5 / M5-6 |

- **Snowcap Cola** is the town's legal hometown soda. The hot-pink top **"Pink Peak"** flavour famously tastes like a candle, so nobody buys it and nobody looks twice. Pink means contraband, always.
- **Living-town rules:** M1 has only **Lights Out** (00:00-06:00, suspicion ×1.5). Shift change, pie break, soda trucks and gossip are [M2]+.
- **Factions** (world-builder, provisional canon): your crew "the Six-Pack" (Dex coins it, M2), Vince's "Easy Terms" outfit (Pixel Arcade upstairs office; Lefty rents the back room from Vince) [M2], Low Tide Club [M3], Polar Pop syndicate [M5], Marco's line [M2].
- **BPD:** ~14 officers. Rank on scene follows stars: Officer (1), Sgt. Rhonda Okafor (2), Lt. Cal Brisket (3) [M1]; Captain Joan Vexley's BTU (4) and Chief Dunmore's "Code Sunburn" (5) [M2].

---

## 4. Story

Told through phone texts, conversations of 4 lines or fewer (no camera lock, max 2 reply choices) and world events. No long cutscenes. At most 1 story text per 2 minutes in M1. Player is **silent**; Dex calls the player **"Sunny"** (writer's full M1 script uses it; fits P1). *(James to confirm)*

### 4.1 Cast

| Who | Role | Arc | First appears |
|---|---|---|---|
| **Dex** | best friend, purple shirt, cap, backpack | patron (S1) → peer (S2) → first crew member (S3) → employee (S4) → the late choice (S5) → ally, rival or gone (S6) | **M1**, on screen < 60 s |
| **Tess** | cousin, logistics, signs "—T" | disapproving texts → runs stashes/laundering → wants to go legit | **M1** (texts) / M2 (3D) |
| **Marco** | docks supplier, fishing talk | neutral seller; ally or Polar Pop's supplier depending on your Glacier choice | teased M1, met **M2** |
| **Officer Dale Pike** | crooked desk cop, "paperwork" | price rises with your size; inside man or the final raid leader | **M1** (bribe clears Known) |
| **Vince** | loan shark → rival boss | Uncle Ray's $8,000 is a relationship, never a timer; offers a job end S3; rival from S4; owns the casino S5-6 | **M1** (2 texts + diner cameo) |
| **Lefty** | back-room gun seller behind Pixel Arcade, apron, beanie | sells bigger guns as you grow | **M1** |
| Regulars | Brenda, Skater Jo, Old Walt **[M1]**; Lil Tony, Gus, Dr. Feld, Mrs. Pham, Chad **[M2]** | trust, referrals, favours | M1 / M2 |

### 4.2 Dex arc (creative-director rules + narrative-director beats)
- No surprise "best friend betrays you" twist. Any break comes from the player's choices. Dex never dies for shock value. At least one Dex beat per stage; he reacts to your first sale, first bust, first pistol.
- **Bond** (hidden, 0-100, start 50) [M1 tracked, read from M2]: + paying on time (+10), bailing him out, wages on time, not overloading his corner; − late payback (−10), each mercy front after the first (−5), stage 2/4 choices.
- S2 [M2] choice: keep his 10% middleman cut or go direct to Marco behind his back. S4 [M4]: missing warehouse cash turns out to be a terrible boat named after you; dock his pay or laugh. S5 [M5] **late choice "Someone takes the fall"**: A cover for Dex (huge bribe, lose a site; "Ride or Die"), B let him take it ("Ice Cold": he joins Vince, is beaten in the finale, leaves on the ferry, never killed), C Bond ≥ 80 only, Dex takes the fall willingly and opens a taco truck ("Clean Break"). Ending tone is an open question for James before M5.

### 4.3 M1 story beats (what fires, in order; timing in real minutes is a target)

Clock: Day 1 starts 08:00; 1 game hour = 37.5 real s (section 6.1).

| # | ~Min | Beat | Delivery | Teaches |
|---|---|---|---|---|
| 0 | 0:00 | New Game → in control ≤ 5 s in Room 7, Sunrise Motel, morning. $200, fists. Uncle Ray's funeral card on the bed (look-at prop) | world | move |
| 1 | 0:01-0:10 | Texts: Vince ×2 (Ray's $8,000, "no deadline, I'm patient"), Dex ×2 ("SUNNY… come outside"), Tess ×1. Hint: "Your compass points to Dex" | texts | phone |
| 2 | ~0:25 | Dex at the motel lot by the Snowcap machine. 5-beat talk (≤ 25 s), reply *"I'm in." / "Is this a good idea?"* | conversation | talk |
| 3 | ~0:45 | Dex fronts **1 bag of Street Cut, pre-packed as 4 six-packs (mix 3)**. HUD: "Owe Dex $150". Objective: sell, pay Dex. Autosave | HUD | debt |
| 4 | ~1:00 | Scripted friendly buyer "Sandals Steve" walks up; offer-only panel, guaranteed accept | world | sell |
| 5 | ~1:30 | First sale. Dex: "Now don't do that in front of a cop." | bark | — |
| 6 | 2-5 | Street hustle. 2nd approach is a forced Haggler. ~4:00 Tess: "if a cop looks at you, stop selling." | play | haggle |
| 7 | ~5 | A patrol crosses; cop eye fills, chip "Product in hand", hint "Put it away" | world | suspicion |
| 8 | 5-9 | First Robber or Caller from the normal rolls (no tense event before 5:00) | play | tells, fists |
| 9 | ~7:30 | 20:00. Dex: "get some sleep, bed = save." (Sleep is optional) | text | sleep/save |
| 10 | 8-12 | **Skater Jo** converts from a boardwalk street sale ("you the Snowcap guy? gimme your number") → first regular, first order | text | regulars |
| 11 | 9-14 | First chase: seen dealing or a call completes → ★. Dex: "Okay, now run. Break line of sight." Hide, stars drop, **Known** starts. Pike text: "your face is on our board…" | play | stars, escape, Known, bribe |
| 12 | 12-16 | **Pay Dex** at the motel lot. Beach Powder unlocks (Dex sells bags), Dex sends **Brenda's** and **Old Walt's** numbers, mentions **Lefty**. Autosave | conversation | product 2 |
| 13 | 16-24 | Buy a Beach Powder bag, pack at the motel bench (choose mix). Brenda's evening order; Walt's "bench, 9 sharp" order for the next morning | play | packing, schedules |
| 14 | ~16 | Vince sits in Mel's Diner window booth, raises a fork (world cameo, no talk) | world | story hook |
| 15 | 22-32 | Scheduling squeeze (Jo + Walt windows overlap); a random street event | play | stakes |
| 16 | 25-35 | **Buy the pistol** from Lefty ($400). Dex: "you can't just run forever." Autosave | shop | pistol, ★3 risk |
| 17 | 30-45 | **Stage 2 gate** (section 2). Sunset at the motel lot, Dex: "more orders than you can carry… split my corner. And I know a guy at the docks." Autosave | conversation | → M2 |

Failure never stops the flow: robbed or busted, Dex fronts again with a sarcastic text (mercy front, 7.4).

### 4.4 Retired text
The 7-day intro, nightly Vince deadline, Vince game over and strike texts are deleted (`SnowGame.cs:131-132, 400, 416`; `SnowGame.Hud.cs:346`). Vince's $8,000 becomes story only.

---

## 5. Product

### 5.1 Products (game fiction only)

| Product | Stage / M | Bag cost (12 special cans) | $ per special can (P) | Base quality | Street demand | Heat × | Carrier band colour | Who buys |
|---|---|---|---|---|---|---|---|---|
| **Street Cut** | 1 / **M1** | $130 (Dex front: $150 owed) | $22 | Q2 | 70% | 1.0 | kraft `#c9b38a` | anyone |
| **Beach Powder** | 1-2 / **M1** | $300 | $38 | Q3 | 50% | 1.4 | sunset `#f4a259` | most; Brenda, Walt |
| Rock *(name: James to confirm)* | 2 / M2 | $160 | $26 | Q2 | 85%, sells 40% faster | 2.2 | brick `#e2574c`, 4-pack carrier | quick street buys |
| Fishscale *(name: James to confirm)* | 2-3 / M2 | $720 | $105 | Q5 | 10% | 1.6 | seafoam `#7fd1b9`, silver tab | rich regulars (Feld, Chad) |
| Glacier | 5 / M5 | production | $85 (+1%/brand level, max +30%) | Q4 | 60% | 1.2 | inverted white can | everyone |
| Blue Peak | 5-6 / M5-6 | $1,500 | $240 | Q5 | 0% (orders only) | 3.0 | violet, emissive logo | casino and penthouse clients |

- Product identity shows on the **carrier handle band and pull tab** (`SNX_product` slot); the **hot-pink top `#ff6fa8` always means "contraband can"**, whatever the product.
- Raw stock is a kraft **Snowcap supply box**, never a white brick or a bag of powder.

### 5.2 Packs, mix and price [M1]

- A six-pack holds **s special cans (mix 1-6)** plus soda. Mix 0 is not allowed (fixes the zero-product exploit). Quality = the product's base quality in M1.
- **Pack price:** `PackPrice = 10 + s × P × Qm × Sat × Deal`
  - Qm: Q1 0.70, Q2 0.85, Q3 1.00, Q4 1.20, Q5 1.45
  - Sat: zone saturation (5.3); Deal: haggle ratio (8.2) or the regular's rate
- Packing is **free** (soda cost is folded into the bag price), 1.3 s per pack, hold F at the motel bench. Mix keys Z/X and product cycle Q work **only at the bench**.
- Reference prices at default mix 3: Street Cut **$66**, Beach Powder **$124**. One bag = 12/s packs (mix 3 → 4 packs).
- **Carry:** 6 packs + 24 loose special cans (existing limits). Loose cans are visible product: a search always finds them (HUD warns "Loose product: pack it").
- **Search find chance per pack** = min(0.95, 0.35 + 0.10·s). Low mix = more, safer packs; high mix = fast money, bigger losses.

| Mix s | Street Cut pack | Beach Powder pack | Packs per bag | Find chance per pack |
|---|---|---|---|---|
| 1 | $29 | $48 | 12 | 45% |
| 2 | $47 | $86 | 6 | 55% |
| 3 | $66 | $124 | 4 | 65% |
| 4 | $85 | $162 | 3 | 75% |
| 6 | $122 | $238 | 2 | 95% |

### 5.3 Demand saturation [M1]
Four M1 zones (Sunrise Row, Fountain Square, Boardwalk, Depot Flats). Each sale multiplies that product's price in that zone by **0.96**; it recovers **2% per real minute**; floor **60%**.

### 5.4 Later [M2+]
- **Stretch station** (the old "cut" idea, renamed so it never clashes with "Street Cut"): +4/+8 cans per bag, −1/−2 quality, max +13% value, costs trust. [M2]
- **Snowcap Gold foil** packaging: +$3/pack, +10% to regulars, −10% find chance. [M2]
- Production lines for Glacier: stations, timers, upgrade minigames only. [M5]

---

## 6. Time, saving, home

### 6.1 Clock [M1]
- 24-hour clock, **15 real minutes per game day** (1 game hour = 37.5 s). Open-ended campaign; no day limit. Clock shown as `22:00`.
- New game: Day 1, 08:00. Daily reset at **06:00** (laundering caps, Pike's once-a-day, stale orders).
- **Sleep** at the motel bed between 20:00 and 04:00: skip to 08:00, full health, Known ×0.5, day recap card, autosave.
- **Pass out** at 04:00 if still awake: wake at the motel at 11:00, lose 10% of dirty cash (floor $50).
- **Lights Out** 00:00-06:00: all suspicion gain ×1.5.
- Night look [M1 minimal]: night volume + emissive cop badges so cops stay readable at 40 m. Full neon/night [M5].

### 6.2 Saving [M1] *(James to confirm)*
- **Save anywhere when calm**: 0 stars, not being searched, not in a sale panel or conversation, no caller dialling, on the ground. Otherwise Save is greyed out with the reason ("Can't save while the cops are after you").
- **3 manual slots + 2 rolling autosaves** (`auto_a`/`auto_b`, autosave never overwrites a manual slot).
- **Autosave on:** sleep at the motel, Dex's front received, Dex repaid, first trusted delivery, pistol bought, stage-2 gate. A trigger that fires while not calm waits until calm.
- Loading restores the exact RNG state (no save-scumming a search). Getting caught never touches the save.
- Settings (volumes, sensitivity, bindings, accessibility) live in a separate `settings.json`, not in a slot.

### 6.3 The motel [M1]
Room 7 is the one modelled M1 interior: bed (sleep/save), packing bench + stash (take: E, store: hold E), wardrobe (outfits). Dex prepays the first 3 days; from Day 4 rent is $25/day, accrues, never evicts [M2 economy pass]. Second stash (garage) is [M2].

---

## 7. Economy

### 7.1 Wallets [M1]
- **Dirty $** (street) and **clean $** (laundered). Money is stored as whole dollars (`long`). Start: **$200 dirty**, $0 clean.
- Street buys (bags, pistol, ammo) spend dirty only. Clean-only: Pike's bribe, later property. Clean never gets spent silently.
- HUD shows one cash number (dirty). A small clean line appears only when clean > $0.
- **Laundering** [M1, ported]: Snowcap machines v1-v3, **0.85** clean per $1 dirty, **$200 per machine per game day** ($600/day), refused below $2. Caps are day-stamped and saved.
- The cap counts **dirty in** (W2-04 ruling): at most $170 clean per machine and $510 clean per day.

### 7.2 Prices and sinks [M1]

| Item | Price | Notes |
|---|---|---|
| Street Cut bag (Dex, from the front on) | $130 dirty | always in stock (not after a missed deadline until paid) |
| Beach Powder bag (Dex, after payback) | $300 dirty | |
| Pistol (Lefty) | **$400 dirty** | 12-round magazine loaded |
| Pistol ammo | $15 per 12 rounds | reserve max 48 |
| Pike's "filing fee" | **$150 clean** | clears Known; 0 stars only; once per game day |
| Outfits | free | 3 owned from the start, motel wardrobe |

### 7.3 Target cash curve [M1] (sim gates, section 11)
Median net worth at minute 45: **$650-950** (p10 ≥ $250, p90 ≤ $2,000). Pistol bought by minute 35 in 60-80% of greedy runs, by 45 in ≥ 90%. Dex repaid on time ≥ 85%. Income ~$25/min early, ~$30/min with Beach Powder. Later-stage gross targets ($/min): Corner 150, Crew 400, Warehouse 1,200, Factory 3,000, Kingpin 6,000; payroll/upkeep 30-45% of gross from stage 3.

### 7.4 Dex's front and the mercy front [M1] *(James to confirm)*
- **Front:** 1 Street Cut bag (pre-packed as 4 packs at mix 3), **$150 owed**. Partial payments allowed at Dex.
- **Payback opens Day 2, 13:00** (Dex: "Tomorrow. I don't take motel money."). Before that he still sells Street Cut bags at $130, so the $200 start buys a restock, not an instant payoff. *Why:* with $200 in hand the $150 tab was paid at 0:15 in every M1-24 run, which skipped beat 12, the debt objective and the reminders; this keeps "fists and $200" and lands payback at ~10-14 min. *M1-24 re-run:* 07:00 → 13:00 (data `dex.front.paybackFromTime`).
- **Due:** Day 2, 22:00 ("tomorrow night"). Reminder texts at 50% and 90% of the time left. Soft deadline, never a game over:

| When | Effect |
|---|---|
| At the deadline | Dex sells no new bags until paid (mercy front still works); Bond −10 |
| Each 06:00 after the deadline | vig +$25 (owed capped at $225) |
| From the 2nd 06:00 after | Dex takes 50% of each street sale until square |
| Repaid on time | Bond +10; Beach Powder unlocks; Dex sends Brenda + Walt numbers; Lefty unlocks |

- **Mercy front (no softlock, ever):** whenever net worth (dirty + carried/stashed product at wholesale; clean excluded, since bags need dirty) < $130 **and** you hold no product (carried or stashed), Dex fronts another Street Cut bag (4 packs) for +$150 owed. With $130+ clean, at most one mercy front per day. A mercy front adds to the tab; "repaid" means the tab reaches $0. The deadline, vig and take cut apply only to the opening $150; the take cut, once started, runs until the tab is $0. Total owed never goes above $450 (fronts past that cap add nothing). Bond −5 from the second mercy front on. Dex is always reachable at the motel lot (07:00-23:00) or by phone ("come by").

### 7.5 Getting caught [M1] (sting, not delete) *(James to confirm)*

| Event | Loss | Time | After |
|---|---|---|---|
| **Caught**: tackled and cuffed at 1-2★, or knocked out at 3★ | **all carried product** + **30% of carried dirty cash**, never leaving you below $50 | +6 game hours | wake outside the police station (arrest) or at the motel (KO); stars 0; Known = max(K, 0.7); Tess bail text |
| **Busted on a search** (product found at 0★) | the found packs and all loose cans + 30% dirty fine (floor $50) | +2 game hours | stars stay 0; Known = max(K, 0.5); "paperwork" text |
| Pass out at 04:00 | 10% dirty (floor $50) | wake 11:00 | — |

Never touched: clean cash, the stash, the pistol and its ammo, the save. Orders missed during a time skip each take a single "missed" penalty. No strikes, no game over.

### 7.6 Later economy [M2+]
- Guns [M2]: SMG $1,800, shotgun $1,400, rifle $4,500, armor $350, plate refill $60.
- Wages/day [M2-M4] (dirty; hire fee 2 days' wage, clean): dealer $60 + 20% cut, packer $80, driver $100, guard $120, manager $250 + 5% of site. Unpaid wages: loyalty −15/day.
- Property (clean) [M2-M6]: garage $900 (+$15/day), safehouse $2,500, warehouse $12,000 (+$150), factory $60,000 (+$600), laundromat $6,000, car wash $18,000, casino stake $150,000, penthouse $250,000.
- Laundering fronts: laundromat 0.90/$1,500 day [M4], car wash 0.90/$4,000 [M4-5], casino 0.93/$15,000 [M6].
- Casino [M5]: in-game cash only, odds on every table; blackjack ~0.5% edge ($10-500; VIP $50-5,000 in M6), single-zero roulette 2.7% ($5-1,000/spin), slots 10% (RTP 90%, max 500×, $1-100). Winnings cashed out capped at $10,000/day; RNG state saved; no saving inside the casino.

---

## 8. Customers

### 8.1 Street selling [M1]
- 16 pooled pedestrians walk the sidewalk graph; up to 12 active within 50 m. Busy zones (Fountain Square, Boardwalk) get 2-3× buyers and more patrols; the risky zone (Depot Flats; night risk comes from the robber ×1.5 at night) gets 0.5× buyers, +30-50% price and more robbers/callers.
- Buyers show a **can icon at 15 m** and slow down. E opens the **sale panel** (world keeps running; player can't move while it is open, mouse-look stays; Q walks away). The panel closes as "walked" if a search starts, stars go above 0, you take damage, or the buyer gets out of reach.
- **Hidden type, visible tells** (2 tells per buyer from outfit, body language, greeting):

| Type | Share | Tell | Behaviour |
|---|---|---|---|
| Buyer | 65% | relaxed | buys at a fair ask |
| Haggler | 20% | counting coins | lower acceptance (r50 −0.10), counters |
| Robber | 8% (×0.3 if pistol visible, ×1.5 at night) | hands in pockets, nervous glance | grabs 1 pack and runs (60 hp, 4.5 m/s); punch him down to recover it |
| Caller | 7% (×2 while Known) | phone already out | refuses, then a 3 s dial tell; E pays a $10 talk-down; if the call completes, the nearest cop goes to investigate the spot and its meter gains +40 (never a direct star) |

- The first 3 approaches of a new game are forced Buyer/Haggler. No Robber/Caller before minute 5.
- **Haggle:** ask in $5 steps against P0 (the pack price at Deal 1.0). `p_accept = 1 / (1 + exp(12.8 × (r − 1.19)))`, r = ask/P0: 92% at 1.0×, 76% at 1.1×, 47% at 1.2×, 20% at 1.3×; above 1.35× always refused. A refusal may counter at P0·(0.85 + 0.2u). Patience = 3 rounds; 2 refusals and they walk. The "usual price" range shows after your 3rd sale of that product.
- Punching a robber is not a star event unless a cop sees it. Finishing a deal while a cop's eye is on you still counts as "seen dealing".

### 8.2 Trusted regulars [M1: 3] *(James to confirm the three)*

| Regular | Wants | Min mix | Packs | Window | Where | Personality / teaches | Unlock |
|---|---|---|---|---|---|---|---|
| **Skater Jo** (adult; works at the skate shop) | Street Cut | 1 | 1-2 | 13:00-18:00 | arcade front / boardwalk billboard | breathless, "dude", sometimes pays in skate-shop credit (cosmetic joke); easy trust | street conversion on a boardwalk sale (guaranteed by the 3rd boardwalk sale after minute 6) |
| **Brenda** | Beach Powder | 2 | 2 | 18:00-21:00 (after her diner shift) | Mel's Diner back door / park fountain | gossips, calls you "hon", blunt; schedules | Dex, at payback |
| **Old Walt** | Beach Powder | 3 | 1 | 09:00-10:00 sharp | park bench by the fountain (Fountain Square, near the station) | proud, haggles in coupons, **snitchy**; stakes | Dex, at payback; texts the order the evening before |

- Orders arrive by text: product, packs, min mix, place, by-time (due = 3 game hours, or the window end). **One open order per customer; max 3 open.** No new orders if you hold no product and Dex isn't selling.
- **Trust Tr 0-100**, starts at 20, shown as **5 pips** (floor(Tr/20)).
  - On time, right product, mix ≥ asked: **+5 × (1 − Tr/150)**, +1 per special can above the minimum (max +3) (tuned from 8/2/6 by M1-24 so the stage-2 gate lands at ~30-35 min)
  - Late ≤ 1 game hour: +2 · Short, wrong or under-mix (refused, no packs taken): −6 · Missed: −15 · A cop sees the handover: −5
  - Idle 2 game days with no order filled: −3/day, never below 30 by idling
- **Tiers:** Cold < 20 (1-pack orders, may snitch) · Customer 20 · **Regular 40** (packs = 1 + floor(Tr/30), max 3 in M1; pays ×1.05) · Trusted 60 (one referral [M2 names]) · Loyal 80 (favours, side jobs, tips ×1.15, forgives one late) [M2].
- **Snitch:** on any loss that leaves Tr < 20, roll p = clamp(0.05 + 0.01·(20 − Tr) + 0.10·snitchy, 0, 0.5) (Walt snitchy = 3). A hit sets Known K = max(K, 0.6) and you get a text saying so. Tr = 0: they leave. **Win-back:** after 2 game days Dex texts "I smoothed it over" and they return at Tr 20 (once per regular), so the stage gate can't be blocked.
- **[M2]:** the other five regulars (Lil Tony, Gus, Dr. Feld, Mrs. Pham, Chad), referrals by name, favours, side jobs, stings from snitches, Loyal tier, per-seed customer shuffle.

---

## 9. Police

### 9.1 Seeing and suspicion [M1]
- **Sight:** one cone, **20 m, ±55°**, plus anything within 3 m. Ray from the cop's eye (1.6 m) to the player's current eye height (crouch-aware) and chest. Crouching cuts range ×0.7. Known widens it (9.4).
- **Per-cop awareness meter (0-100).** Only a cop who sees you fills his own meter; the HUD shows an eye over each cop (P4). Fill per second (× distance falloff `distF = d ≤ 3 ? 1 : clamp01(1 − (d−3)/(R−3))`, × (1 + K), × 1.5 during Lights Out):

| Act | Rate | Notes |
|---|---|---|
| Product in hand (bag/pack slot) | 80/s | |
| Product carried, concealed, cop within 11 m (×(1+0.6K)) | 35/s | |
| Pistol in hand | 40/s | |
| Sprinting within 8 m | 15/s | |
| Trespassing volume | 25/s | |
| Deal seen | +70 instant (×max(0.4, distF)) | and ★1 if distF ≥ 0.6 (~10 m) |
| Recognition while Known | +30·K/s up to 100·K | within 6 + 14K m in cone |
| Decay when unseen 2 s | −16/s | |

- **Meter 100 → that cop stops you.** Comply (stand still) → 1.6 s search (find chance 5.2). Walk > 4 m or sprint off → fleeing → ★1.
- **Hearing:** gunshot 40 m, punch/fight 12 m, sprint 5 m; each wall in between halves it; 0.3-0.6 s reaction → the cop goes to **Investigate** the spot. Hearing alone never adds a star.
- An **investigating** cop's meter does not decay while he investigates; the investigation ends after at most 20 s (`hearing.investigateMaxSec`), so the meter can't hold forever.
- **Recognition** is flat **30·K/s** (not scaled by distance) while you are inside its range (6 + 14K m) and cone, up to 100·K.

### 9.2 Stars [M1: 1-3, M2: 4-5]
Stars only go up to a **floor** (`W = max(W, floor)`), capped at **3 in M1**. Every gain shows its reason as a chip and a sound ("Seen dealing ★").

| ★ | Trigger (a cop must see it) | Response | Weapons | Backup | M |
|---|---|---|---|---|---|
| 1 | deal seen close, fleeing/resisting a search | 2 nearest foot cops chase | none: tackle-arrest (1.6 s within 1.9 m) | — | M1 |
| 2 | punching anyone, resisting arrest | up to 4 | batons 8 dmg / 1.2 s + arrest | every 12 s | M1 |
| 3 | pistol aimed at a cop (within 30°), shot fired with a cop in sight or a bullet within 5 m of one, a cop hit | up to 6; 2 nearest intersections held | pistols, 0.7 s "Drop it!" aim telegraph, max 2 shooters, first shot after re-acquiring always misses | every 8 s | M1 |
| 4 | officer down, shootout > 30 s | BTU flanks, exits closed | + flankers | 5 s | M2 |
| 5 | at ★4: 2 more officers down or 120 s contact | Code Sunburn, helicopter | everything | 4 s | M2 |

- Cop cap in M1: **9 total** (3 baseline patrols on Days 1-2, 4 from Day 3). Backup spawns ≥ 30 m away **out of view** or at the police door. When stars clear, backup cops walk back and despawn out of view, returning to the baseline count.
- Cop accuracy at ★3: `acc = clamp(0.40 − 0.012·d − move − 0.10·crouch − 0.15·cover, 0.05, 0.85)` (move 0.22 above 5 m/s, 0.10 above 2); fire interval 1.32 s × (0.7 + 0.6u); damage 11. The tracer is aimed from the hit roll (hit = at you, miss = away). [M2: ★4 a = 0.55, ★5 0.65.]
- Roadblock sawhorses at the 4 road ends: [M3] (with cars).

### 9.3 Escape [M1]
- When no chasing cop has seen you for 0.5 s → **Searching**: stars turn grey, a **ghost marker** shows your last known position (LKP), cops run to the LKP then sweep sidewalk nodes within `15 + 10·W` m. Cops never steer to a position they don't perceive.
- **Hide progress E** toward `T(W)` = **10 / 18 / 28 s** (★1/2/3; [M2] 40/60): `E += dt × clamp(Π modifiers, 0.25, 3)`. E ≥ T → **drop one star**, E = 0, the search radius shrinks. Stars drop one at a time.

| Modifier | × | M |
|---|---|---|
| farther than the search radius from the LKP | 1.5 | M1 |
| in an alley volume | 1.5 | M1 |
| in an interior via door-hide (only if no cop saw you go in) | 1.6 | M1 |
| crouched and still | 1.3 | M1 |
| sprinting | 0.7 | M1 |
| an unseeing cop within 10 m | 0.5 | M1 |
| clothes change unseen | one-off E += 0.4·T | M1 |
| crowd of ≥ 3 civilians within 4 m | 1.25 | M2 |
| car swap unseen | one-off E += 0.3·T | M3 |

- **Re-sighted** (a cop sees you for 0.5 s, or instantly within 8 m): **E halves** (not to zero), stars stay. Staying where you broke line of sight never works (cops go to the LKP and re-sight you), so the HUD/tutorial says "get away from the ghost".
- **Example at ★3, measured by EscapeLab (M1-14), median seconds from the chase start to 0 stars:** door-hide ~51 s, alley crouched ~52 s, run beyond the search radius and stand ~57 s, keep sprinting ~70 s (p90 72-80 s). All inside the 30-90 s target; Known 0.9 roughly doubles it.
- Tuned from EscapeLab (docs/studio/wave3/M1-14.md). If playtests call ★3 slow, the fallback is T = 8/14/22 (about −7 to −11 s at every percentile).

### 9.4 Known (the Lookout Sheet) [M1]
- On stars reaching 0: `K = max(K, 0.3 + 0.2·W_peak)` → 0.5 / 0.7 / 0.9.
- While W = 0, K fades **0.0025 per real second** (0.9 → 0 in 6 min).
- While Known: sight range and notice range × (1 + 0.6K) (20 → 31 m at 0.9), all suspicion gain × (1 + K), recognition fill (9.1). Cops who recognise you bark ("Hey… you're from the sheet").
- **Clear it:** wait; **change outfit** at the motel wardrobe unseen (K × 0.3, once per Known episode); **Pike's $150 clean filing fee** (K = 0, W must be 0, once per game day); sleeping halves it.
- HUD: eye-with-clock badge with a draining ring under the stars, "KNOWN 2:10".

### 9.5 Fairness rules (non-negotiable, ai-programmer + creative P4)
1. Every cop building awareness shows an eye icon over his head (shape changes per state), with an edge arc when off-screen.
2. Every state change has a bark and a sound. 3. No cop steers to a position he doesn't perceive. 4. Aim telegraph before any shot; max 2 shooters. 5. No spawns in view. 6. Stars pulse while seen, steady and grey while hidden. 7. Gunshots without a witness bring an investigation, not stars.

### 9.6 Pathing [M1]
A Sim-side **sidewalk graph** (the 80 corner nodes plus mid-block nodes every ~12 m) decides where cops and pedestrians go; it is testable without Unity. Movement uses the **AI Navigation NavMesh** (runtime bake after `Town.Build`) if James approves the package; otherwise cops follow the graph with corner-aware steering. Either way: a **stuck watchdog** (moved < 0.2 m in 1.5 s → repath; still stuck → reposition out of view), cop–player separation 1.2 m, cops can walk onto the pier.

---

## 10. Combat, gear and the player

### 10.1 Player [M1]
HP 100, regen 12/s after 5 s without damage. Walk 4.6, sprint 7.8, crouch 2.4 m/s (cops run 5.6, search 4.5). Hotbar: **1 Fists · 2 Pistol (locked until bought) · 3 Bag · 4 Cash**. Locked or empty slots can't be selected and show no model. Fists are the default.

### 10.2 Weapons [M1]

| | Damage | Rate | Other |
|---|---|---|---|
| Fists | 18 | 0.45 s | reach 2 m, 53° cone, needs line of sight; 3rd hit in a combo ×1.6 + 0.4 s stagger |
| Pistol | 34, head ×2 | 0.15 s, semi-auto | 12-round mag, 1.4 s reload (ammo granted at 70%, no cancel after the mag drops), falloff ×clamp(1 − (d−20)/40, 0.6, 1). Feel unchanged from today |
| Cop baton (★2) | 8 | 1.2 s | |
| Cop pistol (★3) | 11 | 9.2 | |

HP: cops 100, civilians/robbers 60. Anyone reaching 0 HP is **KO'd** (cops carted off after 10 s). Everyone is hittable (cops, pedestrians, robbers, regulars, Dex, Pike) through one hit registry; hitting a non-cop in view of a cop is ★2. [M2: officer down → ★4.]

### 10.3 Outfits [M1]
3 outfits in the motel wardrobe: Starter jacket, Beach tee, Night hoodie. Shown as first-person sleeve/cuff colour plus an HUD chip; changing unseen applies the Known and escape effects above.

---

## 11. Feel, HUD, audio, pacing

### 11.1 Something every 2 minutes [M1]
A pure-logic **street event director**: when nothing happened for 75 s it starts rolling (15% every 5 s), at 120 s it forces the best eligible event. Organic beats (texts, orders, sales, cop contact, stars) reset the clock. 30 s of quiet after a chase ends, then only funny/opportunity events for 30 s. At most one director event live; no repeat within 8 min, except that a forced pick at 120 s may repeat an event once that event's own cooldown has passed (5 location-gated events can't fill every 120 s gap otherwise; systems-designer ruling, M1-22); no tense event in the first 5 minutes. While the player is blocked (menu, bench, sleep, caught) nothing starts, barks wait and end lines are held until they are free. **Pacing bar (metric D):** in 95% of minutes the quiet clock never passes 120 s, counting only minutes with no blocked tick and counting chase time as activity (blocked time is quiet by design). **M1 events (5):** Dex Hot Tip, Cop on Lunch Break, Snowcap Jackpot, Stop-and-Frisk Corner, Seagull Heist. [M2+]: Lost Tourist, Busker Crowd, Narc Buyer, Rival Tag, Skater Pickpocket, Ice-Cream Truck, Wrong-Number Text, "Bayview Today" daily special, and the 20 later events from live-ops-designer's list.

### 11.2 HUD [M1] (UI Toolkit; IMGUI only for the dev panel)
- **Layout:** stars (3 in M1), grey "hide" ring, Known badge and reason chips top-left · compass with active job top-centre · notes/toasts right (max 3, alerts never pushed out) · health bottom-left (only when hurt) · hotbar bottom-centre (dims when idle) · cash bottom-right · phone badge · interact prompt (key glyph from the live binding) · search banner above the hotbar · "Saved" disc · captions line bottom-centre · direction pips at screen edges for damage, gunfire, whistle and siren.
- **Cop eyes** (world-to-screen, min 18 px, dark outline, shape **and** colour): sees you = open white eye · noticing = eye filling yellow bottom-up · wants to stop you = yellow "!" in a rounded square · chasing = red "!" in a triangle, pulsing · lost you = grey "?" in a circle.
- **Phone** (Tab; world keeps running; walk 60%, no sprint; mouse-look stays live): 5 apps — **Texts** (threads, scroll, "Set waypoint"), **Map** (town, waypoints, job list), **Contacts** (3 regulars: favourite, 5 trust pips, usual times; Pike's card), **Stash** (carried vs motel, Dex debt, Known and how to clear it), **Settings/Save**. Opens straight on an unread thread. Q/Backspace back, Esc closes the phone before pausing.
- **Menus:** Main (Continue, New Game, Load, Settings, Quit) · Pause (works anywhere, combat included: Resume, Save, Load, Settings, Quit to menu, Quit to desktop) · Slots (3 manual + autosaves, "Day 2 · 21:40 · $612") · Confirm. No controls wall on the title screen; controls live in Settings.
- **Settings [M1]:** mouse sensitivity 0.25-4×, ADS multiplier, invert Y, FOV 70-100, key rebinding (keyboard + mouse), hold/toggle for sprint/crouch/aim, UI scale 0.8-1.5, volumes (master, music, SFX, UI, voice), reduce flashing, camera shake 0-100%, head-bob 0-100%, captions on/off and size.
- **Look:** art-bible palette as USS tokens; Fredoka (headings) + Nunito (body), both OFL; icons drawn in code (Painter2D); text ≥ 21 px at 1080p; HUD text ≥ 4.5:1 contrast via panels or a 2 px outline; contraband pink only on product icons. Phone screen neutral `#101318` (navy stays police-only).

### 11.3 Audio [M1]
- Sunny surf-pop: one 120 BPM grid in E, the 4-note **Snowcap jingle** (cash, ringtone, chase motif in minor). No trap menace.
- **Music** synthesized in code at startup into looping stems played in sync; states Roam / Suspicion / Search / ★1 / ★2 / ★3 / Hiding / Lost them / Known; up-transitions on the next beat, down after 6 s hold over 2 bars. [M2]: ★4-5 stem; self-made `.ogg` stems can replace code stems with no system change. *(code-made music: James to confirm)*
- **SFX:** sound-designer's 58 M1 event ids (fist whoosh/hit/KO, `copHey` whistle, 3D `sirenLoop` from ★2, star gain/loss stingers, hide ticks, Known motif, sale/haggle/register, phone, save/load chimes, surface footsteps). `bad`/`win` are split so threat never sounds like "can't afford".
- One **AudioMixer** (Music, Ambience, World, Player, UI, Alerts, Dialogue) with ducking. Ambience beds: beach, north strip, centre, night crickets.

### 11.4 Visual mood [M1]
Global post volumes driven by stars: Roam (0), suspicion up to 0.25, ★1 0.40, ★2 0.70, ★3 or any shot in the last 8 s 1.00. Blend in 1.2 s; hold 8 s after the last shot, then out over 4 s. Warm dim per art bible §8 (sun `#ffb98a`, ambient `#7a8fb0`), never grey, never a red full-screen tint. Sirens: two shared emissive materials plus one pooled point light near the player at 2 Hz; "reduce flashing" makes them steady.

---

## 12. Decisions log

| # | Topic | Options seen (who) | Decision | Who / why |
|---|---|---|---|---|
| D1 | M1 regulars | Jo/Brenda/Walt (game-designer); Brenda/Jo/Feld (narrative, writer, art); Tony/Brenda/Gus (economy); Brenda/Gus/Jo (gameplay) | **Brenda, Skater Jo, Old Walt**; Feld's lines move to M2 | producer (orchestrator default); three clear personalities and schedules. *Recommended, James to confirm* |
| D2 | Dex's front | 6 packs/$300 (game-designer); 1 bag/$150 (economy, narrative) | **1 Street Cut bag (4 packs at mix 3), $150 owed**, soft deadline Day 2 22:00, vig/lost supply, never game over | economy-designer owns money; pre-packed so the first sale is < 90 s. *James to confirm* |
| D3 | Softlock protection | Marco credit, half bricks (ue-blueprint); mercy front once/day (economy) | **Mercy front whenever broke with no product**, owed capped $450, Bond −5 after the first | orchestrator default "always fronts again"; QT-03/B01 Critical |
| D4 | Pistol | $600 behind pawn shop at min 30 (game-designer); $400 at rep 8 (economy); Lefty behind Pixel Arcade (writer, art, level) | **$400 dirty, Lefty, back door of Pixel Arcade, unlocked when Dex's first front is repaid**, target minute 25-35 | orchestrator default; economy curve supports it. *James to confirm* |
| D5 | Pistol on arrest | confiscate, buy back 50% (economy); open (qa) | **Kept** (with its ammo) | producer: losing $400 for a 1-star arrest over-stings and re-gates the M1 done path |
| D6 | Getting caught | 8 h + 30% (game); 3 h + 20% cap $300 (economy); 6 h + 20% (systems); 25% (ai, gameplay) | **All carried product + 30% carried dirty (floor $50), +6 game hours, Known ≥ 0.7**; search-found: found packs + 30% fine, +2 h | orchestrator default; time from systems-designer. *James to confirm* |
| D7 | Raids in M1 | on with fixes (TD Q) ; off (lead, TD, ai, game) | **Off in M1** behind a flag; ported to Sim with all raid bugs fixed in Wave 2 | orchestrator default; property is M4 |
| D8 | Save rules | anywhere at 0★ (ux, engine, security); bed + autosave only (lead) | **Anywhere when calm, 3 manual slots + 2 rolling autosaves**, autosave on sleep + 5 story beats | orchestrator default + ux. *James to confirm* |
| D9 | Day length | 180 s (code); 900 s (economy); ~28 min (engine) | **24 h, 900 s per day** (37.5 s/hour), sleep 20:00-04:00, pass out 04:00 | orchestrator default |
| D10 | HUD tech | IMGUI in M1, UITK M2 (ui-programmer); UITK now (unity-ui, unity-specialist, TD, ue-umg) | **UI Toolkit in M1**, migrated widget by widget behind `HudOwner`; IMGUI kept only for the dev panel | James asked for a new HUD; TD supports with a fallback toggle until sign-off |
| D11 | Input | legacy "Both" (today); Input System only (unity-specialist, accessibility) | **Input System only**, action asset, `K` facade kept, rebinding in M1 | orchestrator default; unblocks rebinding (A11Y-01) |
| D12 | Colour space | Linear now (unity-specialist); risk on sign text/emission (shader) ; art-director and technical-artist silent | **Stay Gamma in M1; switch to Linear as the first M2 art task** with a retune pass | orchestrator rule: only if art reports agree it's safe; they didn't address it |
| D13 | Product names | VISION names; rename line to snow theme (creative R1) | **VISION names kept**; Rock/Fishscale don't appear in M1; rename is a James question | James's words beat everyone |
| D14 | Stars vs pips | snowflake/siren pips (creative R5, community) | **Stars**, chunky rounded SNOW style, no "WANTED" label | James's words |
| D15 | Dex's nickname | "Ace" (narrative); "Sunny" (writer) | **"Sunny"**; player silent | writer's full M1 script uses it; fits P1. *James to confirm* |
| D16 | Cop takedowns | kill with markers (code); KO (creative R2, systems for fists) | **All takedowns are cartoon KOs**; no red kill marker or kill sting | creative-director (design authority), P1 |
| D17 | Trust scale | 0-5 (game, ux); 0-100 (economy, systems); −100..100 (gameplay) | **0-100 internally, 5 pips on screen**; systems-designer's formula and tiers | systems-designer owns formulas; pips readable (community) |
| D18 | Haggle curve | 92/70/45/20 table (economy); logistic r50 1.15 (systems); WTP midpoint (gameplay) | **Logistic fitted to economy's table** (k 12.8, r50 1.19), 3 rounds, 2 refusals walk | economy owns the numbers, systems the shape; HaggleBench verifies |
| D19 | Street types | 60/20/10/10 (game); 3% rob, 4% call (economy) | **65/20/8/7** with tells; first 3 approaches safe | producer: between both, tuned by HaggleBench |
| D20 | Escape | T 12/20/35, reset to 50% (game); T 10/18/28, reset 0 (systems); 10/18/30 pause near cops (ai) | **T 10/18/28, progress halves on re-sight, one star at a time**, systems' modifiers | systems-designer formula + game-designer's "winnable" reset (creative P4); EscapeLab tunes |
| D21 | Known | 1.5× for 3/5/8 min (game); K 0-1 decaying (systems); 240 s ×2.5 (ai) | **Systems' K model** (0.5/0.7/0.9, 6 min fade, ×(1+0.6K) range, ×(1+K) fill) | systems-designer; matches game-designer's ~1.5× |
| D22 | Suspicion | one global meter (systems, code); per-cop meters (ux, ai, accessibility) | **Per-cop meters** with systems' rates | creative P4 "clearer cops" |
| D23 | "Cut" naming | cut level (game, economy); confusion flagged (community) | M1 has **mix only**; the cut idea becomes the **stretch station** in M2 | producer scope + clarity |
| D24 | Packing cost | soda $3 (code), $1 (economy) | **Free** in M1 | removes the "cans but no money to pack" dead end (B02) |
| D25 | Who sells Beach Powder in M1 | Marco after Dex intro (game); Dex (gameplay, economy) | **Dex sells both bags** at the motel lot after payback; Marco is teased, met in M2 | producer scope; one supplier spot |
| D26 | Dex's location | depot corner (narrative, code x=132 wrong) ; motel lot (level) | **Motel lot** in M1; depot corner when he joins the crew (M2) | level-designer; fixes B18, short walks |
| D27 | Motel | Seashell Inn / surf shop (creative R3); Sunrise Motel (code, world, level) | **Sunrise Motel, Room 7**, warm opening with Dex, no disaster intro | world-builder L4 (no churn) + creative's mitigation |
| D28 | Interiors in M1 | motel + gun shop rooms (art, tech-art); door-hide only (level) | **Motel Room 7 modelled; Lefty is a doorway counter; hiding interiors are door-hide fades** | producer scope |
| D29 | Clothes change in M1 | M2 (ai); M1 (game, systems, art, level) | **M1**, 3 free outfits at the motel wardrobe | VISION lists "a new look"; cheap with sleeve slots |
| D30 | Curfew | M1? (game Q); clock conflict (world L1) | **Lights Out 00:00-06:00, suspicion ×1.5, M1**; other town rules M2 | 24 h clock makes it reachable; one multiplier |
| D31 | Fixed sim tick | frame dt clamped (today); 20 Hz (network, replication) | **Fixed 20 Hz Sim tick** with an accumulator | fixes frame-rate dependent timers; TD to confirm (no conflict with TD plan) |
| D32 | Save serializer | Newtonsoft (TD); hand-written (engine, TD fallback); JsonUtility (lead) | **Hand-written JSON reader/writer in Sim**, shared with defs and strings | TD's own fallback: no package gate, no IL2CPP stripping, deterministic bytes. *TD to confirm* |
| D33 | Tuning source | SimTuning in SnowConfig (TD) + tuning.json (TD) | **JSON files under `Resources/Data/` are the single source for rules**; SnowConfig keeps feel/visual values | the headless runner and dotnet tests must read the same numbers |
| D34 | Money type | int (lead); long cents (security) | **`long` whole dollars** | no cents anywhere in the UI; no overflow at kingpin scale |
| D35 | Test framework | xUnit (devops); NUnit (TD, lead) | **NUnit, dotnet `tests/` outside Assets**; Unity Test Framework PlayMode smoke tests if the package is approved | TD's call; shareable with Unity later |
| D36 | UI state machines | HudModel in Runtime (TD); PhoneModel etc. in Sim/UI (ui-programmer) | **Phone/Sale/Menu/Focus/SaveGate models in `Sim/UI`**, HudPresenter in Runtime | both: pure state is testable, presenters touch Unity |
| D37 | Gun shop / Vince at the arcade | arcade is Vince's front (world); Lefty there (writer, art, level) | Lefty **rents the arcade's back room from Vince** (M2 story hook) | narrative-director to confirm in M2 |
| D38 | Art-bible v1.1 | product bands, cast looks, cop shirt rule ≤45%, outfits, stars/eyes, phone (art-director) | **Approved for M1 scope**; prop scripts are cut to the bible's triangle caps (not the bible raised) | producer approval requested by art-director; creative-director signs |
| D39 | Fonts / icons | Fredoka + Nunito OFL, Painter2D icons (unity-ui) | **Accepted** | free, licence-clean, matches code-built style |
| D40 | Pause in combat | outside combat (task text); anywhere (accessibility) | **Pause anywhere**; only saving is gated | single player, accessibility A9 |
| D41 | Co-op | README says co-op (network) | **Single player**; Sim follows the six network rules so co-op stays possible; README fixed | VISION says single player for now |
| D42 | Addressables / DOTS | — | **Neither in M1** (Resources + plain loops) | addressables and dots specialists' own advice |
| D43 | Localization | — | **English only, fully keyed** (`en.json`, `Loc` in Sim, pseudo-locale, ratchet lint) | localization-lead; cheap now, costly later |
| D44 | Live-ops | 12 M1 events (live-ops) | **5 events in M1** + director; rest later | producer scope |
| D45 | Version | 1.0 (today) | **0.MILESTONE.PATCH**; M1 ships 0.1.0, save schema 1 | release-manager |

## 13. Open questions for James (also in `docs/studio/wave1/SUMMARY.md`)
1. Add the free Unity packages AI Navigation 2.0.17, Test Framework and an IDE package? (recommended: yes)
2. Company and product name for the save folder (permanent once saves ship)? (recommended: product `SNOW`, company = your studio name)
3. Keep "Rock" and "Fishscale" (real slang) or rename them before M2? (recommended: rename those two only)
4. Which GPU/PC do you test on? (recommended: tell us; if not GTX 1660-class we use a stated proxy)
5. Code-made music for M1? (recommended: yes; self-made stems from M2)
