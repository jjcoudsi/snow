# live-ops-designer — Wave 1

**Summary**
- SNOW is offline and single-player, so "live ops" here means the **street event director**: a Sim/ pure-logic pacer that makes sure a beat (something new, tense or funny) lands at least every 120 real seconds, using 12 M1 events and 20 more later.
- Replay variety comes from **seeded runs with separate RNG streams**, a **3-of-8 trusted-customer shuffle**, and a **"Bayview Today" daily special** rolled each in-game day.
- Blocker: today the game always starts with `seed = 1` and uses one shared `System.Random`, so every new game plays the same and any new roll changes all the rolls after it. See bug LO-01.

## Ground truth from the code
- One in-game day (08:00-22:00) lasts 180 real seconds (`SnowConfig.daySeconds`), so 1 real second is about 4.7 game minutes. **All timings below are in real seconds.**
- Places events can use: 8 drop points (`MakeDrops`: diner, apts, laundro, apts2, arcade, shops, park fountain, beach huts), 3 Snowcap machines, the motel, the garage, the docks (Marco) and the police station (Pike).
- Organic beats already happen: orders arrive every 10-20 s (`orderGapMin/Max`), cops notice you, and you get texts. The director has to **count these** so it doesn't pile extra events on top of them.

## Bug
| ID | Severity | File:line | Steps | Impact | Suggested fix |
|---|---|---|---|---|---|
| LO-01 | Medium | `SnowConfig.cs:11`, `SnowGame.cs:115` | Start two new games | Same seed every run, and one `rand` is shared by orders, cops and everything else. Adding an event roll shifts every later roll, so runs can't be repeated for testing and there is no replay variety | Roll the run seed from the clock on New Game, show it, let the player type one in, and save it. Split it into named streams (see Replay) |

## Event table: M1 (12 events)
Cost: S = data plus existing systems (≤1 day), M = new small behaviour (2-3 days), L = new system.
Category tags: **F**unny, **T**ense, **O**pportunity, **C**over (helps you escape).

| # | Name | Cat | Trigger conditions | Stage | Cooldown | What the player sees and hears | Choices | Outcomes | Cost |
|---|---|---|---|---|---|---|---|---|---|
| 1 | Lost Tourist | F/T | Carrying product, on foot, a cop within 40 m | 1-6 | 6 min | A sunburnt tourist with a map waves you down: "Excuse me! Which way to the pier?" A map rustle and a bright voice bark | Point the way (hold E 3 s) / brush off / walk past | Point: you count as "with a civilian" and cop notice is halved for 20 s, plus a $5 tip. Brush off: the tourist huffs loudly, +10 suspicion if a cop sees. Walk past: nothing | S |
| 2 | Seagull Heist | F | Within 30 m of the beach or a drop at the beach huts, holding a pack | 1-6 | 10 min | A screech, a shadow overhead, and one pack is gone. The gull flaps to a rooftop or bin, marked on the compass for 25 s | Chase it / let it go | Chase: the gull lands, then you grab the pack (3% chance it drops on a cop's hat: a free 1-star moment, the "funny" payoff). Let go: lose 1 pack | M |
| 3 | Rival Tag | T | Day 2 or later, no stars | 1-3 | 8 min | Fresh spray paint on a wall near a drop point and a hiss of spray. Dex texts: "Someone's marking our block." | Paint over it (hold E 4 s, counts as suspicious if seen) / ignore | Paint: +1 rep. Ignore: street prices near that drop -15% for 3 min. This sets up Vince's crew for M2 | S |
| 4 | Busker Crowd | C/F | Any time, at the park or the strip mall. 40% more likely while you have stars | 1-6 | 5 min | A steel-drum busker draws a crowd of 6-10 people for 90 s, with music you can hear from 30 m | Blend in (stand in the crowd) / tip $5 | In the crowd, cops' sight range is halved and stars drop 1.5x faster. A tip makes the crowd stay 45 s longer | M (reuses the M1 crowd-hiding rule) |
| 5 | Cop on Lunch Break | F/O | No stars, a patrol cop is near the diner or a food stand | 1-6 | 7 min | A cop sits on a bench with a hot dog and a tray balanced on his knee. Munching sounds. His sight cone shows narrow | Sneak a sale nearby / buy him a coffee ($8) / avoid him | Selling within 15 m pays +40% (a thrill buyer). If he looks up (20% chance per sale), 1 star. Coffee: "known" fades 30 s sooner | S |
| 6 | Snowcap Jackpot | F | Near a Snowcap machine | 1-6 | 8 min | The machine rattles and spits out 12 cans, and kids run in shouting | Grab cans / let the kids have them | Grab: +6 empty cans for packing (no product), kids boo you, -1 rep. Leave them: +1 rep and a kid gives a tip about a cop position | S |
| 7 | Narc Buyer | T | A street customer approaches, you are "known", or rep is 3 or more | 1-6 | 6 min | A buyer who looks a bit too clean: new shoes, an earpiece glint, asks "So what's the price for, like, a lot?" | Sell / refuse / haggle to read him | Sell: 1 star and the pack is seized. Refuse: +1 rep and Dex texts "good eye". The tells must be visible every time (fairness rule) | M |
| 8 | Dex Hot Tip | O | No stars, and no event in the last 60 s | 1-3 | 4 min | A phone buzz: "Party at the arcade, they pay double for the next 2 min." A compass marker appears | Go / ignore | Go: 2 buyers at +50% for 120 s. Ignore: nothing | S |
| 9 | Skater Pickpocket | T/F | Carrying $50 or more in dirty cash, in a busy area | 1-6 | 8 min | A bump, a "my bad!", and a skater rolls off fast with $20-60 | Chase (catch up and press E) / punch / let go | Catch: get the cash back and +1 rep. Punch: get the cash back, but it counts as assault (2 stars if seen). Let go: lose the cash | S |
| 10 | Stop-and-Frisk Corner | T | Day 2 or later, a cop count of 2 or more is free | 1-6 | 6 min | Two cops set up on one block for 90 s, behind cones and a sign. The block is marked on the map | Go around / walk through clean / walk through carrying | Carrying: a guaranteed search. Clean: they nod at you, and known fades 20 s sooner | S |
| 11 | Ice-Cream Truck | O/F | Afternoon (13:00-18:00 in-game), no stars | 1-6 | 7 min | The jingle gets louder, the truck parks, and a line of 5 people forms | Sell in the line / buy a cone ($3) | Selling in the line: demand +30% for 60 s. A cone heals 10 HP and plays a dumb happy animation | S |
| 12 | Wrong-Number Text | T/O | Rep is 2 or more, no stars | 1-3 | 6 min | A text from an unknown number: "u selling? meet behind laundromat" | Go / ignore / ask Dex ($10) | 60% real buyer (+1 new street regular), 40% a setup (a mugger with fists). Asking Dex shows which one it is | S |

## Later events (20, by milestone)
| Name | Cat | Stage | MS | Hook | Cost |
|---|---|---|---|---|---|
| Vince's Collector | T | 2+ | M2 | A goon asks for a "street tax". Pay, refuse, or fight | M |
| Corner Rival | T | 2+ | M2 | Another dealer on your drop. Talk, undercut him, or have a fist fight | M |
| Street Fight Ring | F/O | 2+ | M2 | A circle in an alley. Bet on a fight or join it | M |
| Snitch Spotted | T | 2+ | M2 | A regular is seen talking to Pike. Confront or pay him off | M |
| Police Chase Passes | C | 1+ | M3 | A car chase of someone else goes by, and cops are distracted for 40 s | M |
| Keys in the Ignition | O | 1+ | M3 | An unlocked convertible. Steal it (2 stars) or tip the owner | S |
| Car Alarm Chorus | F | 1+ | M3 | Bumping one car sets off the whole street | S |
| Tour Bus Unloads | C | 1+ | M2 | 20 tourists to hide in, and a few buyers among them | M |
| Sea Squall | C/T | 1+ | M2 | 60 s of rain. The streets empty, and cop sight drops 40% | M |
| Night Blackout | C | 2+ | M4 | The street lights go out for 2 in-game hours. Stealth gets easier, and robbers come out | M |
| News Van | T | 3+ | M3 | A camera crew films the block. Dealing on camera means +1 known | S |
| Dealer Arrested | T | 3+ | M3 | A crew member texts "cuffed". Bail him, leave him, or get Pike | M |
| Raid Tip-Off | T | 4+ | M4 | Pike warns you: a raid in 1 day. Clear out or prepare | S |
| Marco Spill | F/O | 2+ | M2 | A crate falls at the docks. Grab the loose stock before the harbor cop does | S |
| Block Party | F/O | 2+ | M5 | Music and a crowd at night. Big demand, and hiding is easy | M |
| Drive-By | T | 5+ | M5 | A rival car rolls past your site and someone shoots | L |
| Fake Product | T | 3+ | M5 | Street cut with your brand logo. Find the seller | M |
| Casino Whale | O | 6 | M5 | A Blue Peak buyer at the casino with a strict deadline | M |
| Lifeguard Rescue | F | 1+ | M2 | Someone flails in the surf. Save them for rep and cover | M |
| Fireworks Night | F/C | 1+ | M6 | The sky lights up, everyone looks up, and sight drops for 60 s | S |

## Event director (pure logic, `Sim/Events/EventDirector.cs`)
**Inputs** each tick, as a plain snapshot struct: `time`, `stage`, `stars`, `knownSecs`, `carrying`, `cashDirty`, `rep`, `gameHour`, `zoneTags` (beach, park, diner...), `freeCops`, and `organicBeat` (true when an order, sale, search, star change or story text happened this tick).
**Output:** `EventId` or none, plus a spawn zone. Unity code turns that into people and sounds. The director never touches GameObjects.

**Rules (all numbers go in `SnowConfig`):**
1. **Beat clock.** `sinceBeat` resets on any organic or director beat. At 75 s it starts rolling: a 15% chance every 5 s. At 120 s it **forces** the best eligible event. Target: the gap between beats is never over 120 s.
2. **Quiet minute.** After stars reach 0 or a chase ends, there are 30 s with no director events. For the next 30 s, only F or O events can fire. Tension needs a rest to land.
3. **Busy cap.** At most 1 director event is live at a time. When 2 or more organic beats happened in the last 30 s, rolls are skipped.
4. **No repeats.** Each event has its own cooldown (table above). The same event can't fire twice within **8 min** or in the last 4 events. The same category can't fire twice in a row (two T events back to back become an F instead).
5. **Weighting.** `w = base × stageMul × condMul`. T weight is ×(1 + 0.25 × (stage−1)). While stars are 1-3, only C events can fire: one chance (30%) per chase, so they feel like luck, not a crutch. While known, Narc Buyer and Stop-and-Frisk get ×2.
6. **Safety gates.** No events during the opening's first 60 s, conversations, the phone, packing, or the first sale tutorial. No T event in the first 5 min of a new save.
7. **Save.** Persist the stream state, the cooldown timestamps, `sinceBeat` and the last-4 list. Loading must give the same next roll.

**Tests** (they run without Unity): (a) 30 simulated minutes at stage 1 have no gap over 120 s; (b) no event repeats within 8 min; (c) no T event fires within 30 s of stars clearing; (d) the same seed gives the same sequence after a save-load round trip.

## Replay variety
- **Seeds.** New Game rolls a 6-character seed (for example `SUNNY4`), shows it in the pause menu, and lets the player type one in. The seed is split into streams: `world` (customer picks, daily specials), `events`, `street` (walk-up customers, haggling), and `combat`. Each stream is its own xorshift, so a new feature in one stream can't shift the others.
- **Customer shuffle (M1).** 3 of the 8 trusted customers per seed, with constraints: one budget regular, one picky high payer, one strict-schedule customer. Their favorite product, schedule window (±2 in-game hours) and one quirk line get rerolled. Dex is always fixed.
- **Bayview Today (daily special).** At 08:00 a radio sting plays and a phone "Bayview Today" card shows one modifier per in-game day, never the same twice in a row. Day 1 is always Normal.
  - M1 (4): **Heatwave** (beach demand +25%, cops walk 15% slower), **Payday** (budgets +25%), **Patrol Week** (+1 cop, known fades 25% slower), **Snowcap Promo** (cans cost $0).
  - Later: Festival, Fog Morning, Election Day (Pike can't take bribes), Surf Contest, Marco Delay.
- **Small extras:** 3 line variants per customer and Dex beat, and street customer looks rolled from the `street` stream.

## Open questions
1. Should a forced event at 120 s ever be T while the player is idle in the motel, or only F/O indoors?
2. Is the seagull allowed to drop a pack on a cop's head (comedy that gives a star), or is that unfair?
3. Can the seed be typed in for M1, or just shown?

## Depends on
game-designer (stars, known and crowd-hiding rules), economy-designer (tips, price modifiers), ai-programmer (crowd and lunch-break cop behaviour), gameplay-programmer (Sim/ module layout, save format), narrative-director and writer (event lines, Vince setup), audio-director (stings and jingles), qa-lead (the director tests).
