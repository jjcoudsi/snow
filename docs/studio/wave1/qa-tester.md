# qa-tester — Wave 1

**Summary**
- 78 concrete M1 test cases across 13 areas, mapped to qa-lead's gate rows (A1-A10). Tag **Sim** = NUnit test in `Sim/` (Logic, BLOCKING). **Unity** = James's manual check (Integration/UI/Feel, BLOCKING, screenshot in `docs/studio/evidence/`). **Both** = rule tested in Sim, feel checked in Unity.
- Most M1 features (Dex front, haggle, stars, Known, save) don't exist in code yet. These cases are written against the Wave 1 designs and use tuning names, not hard numbers, wherever the designers disagree (see Open questions).
- I found 5 new bugs by reading the code (QT-01..05), none of them in any other Wave 1 table. QT-03 (broke with no way to earn) becomes a **Critical softlock** once the debt game-over is removed. QT-01 already breaks regression rule R4. Nothing here has been run, so every case needs a Unity test or a Sim test.

Tuning names used: `FRONT_OWED` (Dex front: $150 econ vs $300 design), `PISTOL_PRICE` ($400 vs $600), `PISTOL_UNLOCK` (rule TBD), `TRUST_START`, `TRUST_MAX`, `K_DUR(W)` (Known duration per star level).

## 1. New game (A1)

| ID | Pre | Steps | Expected | Run |
|---|---|---|---|---|
| NG-01 | Fresh install, no save | Launch, press New Game, start a stopwatch | WASD moves the player in ≤5 s (hard limit 60 s). Fists in hand, $200, motel room, no pistol in any slot or on the wheel | Unity |
| NG-02 | — | `GameState.NewGame(seed)` | cash 200, weapons = {fists}, stars 0, K 0, Dex debt 0, 0 products, every regular at `TRUST_START` | Sim |
| NG-03 | — | New game, read the phone and HUD | No Vince day-2 debt text, no strike counter, no "day X of 7". Phone shows only Dex: "Outside. Now." | Unity |
| NG-04 | A manual save exists | New Game | Warns "This won't delete your saves". The old slot still loads afterwards | Unity |
| NG-05 | — | Two new games with no fixed seed | Different first street-buyer rolls (fixes G-12/LO-01) | Sim |

## 2. Dex front and payback (A2, A3)

| ID | Pre | Steps | Expected | Run |
|---|---|---|---|---|
| DX-01 | NG-01 | Walk out, talk to Dex | Conversation of 3 lines or fewer. +1 Street Cut bag. Debt = `FRONT_OWED`, shown on the HUD. Happens by 0:45 | Both |
| DX-02 | After DX-01 | Talk to Dex 10 more times | Still 1 bag and the same debt. No second front | Sim |
| DX-03 | Cash ≥ owed | Pay Dex | cash -= owed exactly, debt 0, Beach Powder/Marco unlock, autosave toast, Dex loyalty +10 | Sim |
| DX-04 | Cash = owed - 1 | Pay Dex | Refused (or partial if design allows). Cash never < 0. No unlock | Sim |
| DX-05 | Debt unpaid | Advance the clock past the deadline, +1 day, +2 days | Escalation steps fire once each. Vig stops at its cap. No game over, ever | Sim |
| DX-06 | Worth < $130, owes $0 | Visit Dex twice in one game day | Mercy front once, the second visit refused. Next day it is allowed again with -5 loyalty | Sim |
| DX-07 | Bag full | Talk to Dex for the front | Front waits ("make room first"). The bag is not lost and the debt is not added | Both |

## 3. Street sale (A3, A4)

| ID | Pre | Steps | Expected | Run |
|---|---|---|---|---|
| SS-01 | 1 pack, normal buyer | Offer at 1.0× P0 | Accepted. cash += price shown, pack -1, zone saturation ×0.96 | Sim |
| SS-02 | Seeded 1,000 buyers per ratio | Offer 1.0/1.1/1.2/1.3/1.31× | Accept rate within ±3 points of the econ table (92/70/45/20/0) | Sim |
| SS-03 | Haggler | Counter 3 times, too high | At most 3 rounds. 2 refusals means the buyer walks. The price charged = the last price shown | Both |
| SS-04 | Any buyer | Player refuses | No change to cash, product or stars. Buyer leaves | Sim |
| SS-05 | Robber roll forced | Let him grab, chase, punch him to 0 | 1 pack taken then recovered. 0 stars if no cop saw, 2 if one did | Both |
| SS-06 | Caller roll forced | (a) pay the $10 talk-down within 5 s (b) do nothing | (a) No call, cash -10. (b) After the dial tell, the nearest cop investigates and S += 40. No direct star | Both |
| SS-07 | Cop facing you 10 m away / cop behind a wall | Sell | In view: suspicion or 1 star per spec, with a toast. Behind a wall: no change | Both |
| SS-08 | 0 packs | Approach a buyer | "Nothing to sell" prompt, no panel, no exception | Sim |
| SS-09 | — | Price both products, and an unknown id | Street Cut ≠ Beach Powder price and demand. Unknown id rejected, no crash | Sim |
| SS-10 | Selling | Cop walks into view mid-haggle | Panel stays (clock runs, per UX). Suspicion rises, the sale can still finish or be dropped | Unity |

## 4. Trusted customers (A5)

| ID | Pre | Steps | Expected | Run |
|---|---|---|---|---|
| TC-01 | Regular's order active | Deliver the right product, standard and count, on time | Trust +Δ once. HUD/Contacts shows the new value and tier | Both |
| TC-02 | Same | Deliver 1 min late / below standard / wrong product | -Δ each. A wrong product is refused and no packs are taken | Sim |
| TC-03 | — | 200 on-time deliveries, then 200 failures | Clamped to `TRUST_MAX` and 0. Never out of range | Sim |
| TC-04 | Trust at tier line -1 | One good delivery | Tier unlock fires exactly at the line, once | Sim |
| TC-05 | Old Walt | Let him down twice | Leaves, snitches (K up) and says so in a text | Sim |
| TC-06 | Order active | Get caught (time skip) so it expires | One late penalty, not one per frame or per hour skipped | Sim |
| TC-07 | 3 orders open | Generate orders 1,000× | No customer has 2 open orders at once (G-08) | Sim |

## 5. Fists (A6, R8)

| ID | Pre | Steps | Expected | Run |
|---|---|---|---|---|
| FI-01 | Cop or robber in front | Punch at 1.9 m, 2.1 m, and from behind | Hit, miss, miss | Unity |
| FI-02 | Fists out | Hold LMB 5 s | At most 1 punch per `punchRate` (0.45 s), each with sound, kick and a hit puff | Unity |
| FI-03 | Cop sees | Punch a civilian or robber | Stars = max(W, 2), toast "Assault ★★" | Both |
| FI-04 | — | Punch a cop to 0 hp | KO, not a kill. 2 stars, not 3. No "officer down" | Sim |
| FI-05 | Fists out, cop 1.5 m ahead | Alt-tab, click back into the window | No punch, no star (see QT-01) | Unity |

## 6. Pistol purchase and use (A9)

| ID | Pre | Steps | Expected | Run |
|---|---|---|---|---|
| PI-01 | `PISTOL_UNLOCK` not met, cash ≥ price | Talk to the gun seller | Refused, with the reason shown. Cash unchanged | Sim |
| PI-02 | Unlocked, cash = `PISTOL_PRICE` | Buy | Cash 0, pistol owned, 1 mag (12), autosave | Sim |
| PI-03 | Unlocked, cash = price - 1 | Buy | Refused, cash unchanged | Sim |
| PI-04 | Not owned | Press 1-5, scroll the wheel | The pistol can't be selected or shown (slot 0 hidden) | Unity |
| PI-05 | Owned | Switch fists↔pistol with keys and wheel | Both always available | Unity |
| PI-06 | Owned, range | 12 shots, reload, ADS, headshot a cop | R6/R7 unchanged: reload grants ammo at 70%, ADS FOV −11, headshot 2× | Unity |
| PI-07 | Cop sees you | Draw the pistol, then shoot near or at the cop | Suspicion rises while drawn. Aiming at or shooting police gives 3 stars | Both |
| PI-08 | No cop sees, none within 5 m of the bullet | Fire | No star (fixes SD-1) | Sim |
| PI-09 | Owned | Get caught | Pistol kept or taken, per design, the same way every time | Sim |

## 7. Stars 1-3, escape, drop (A6, A7)

| ID | Pre | Steps | Expected | Run |
|---|---|---|---|---|
| ST-01 | W=0..3 | Fire each trigger event | W = min(3, max(W, floor)). Never 4+ in M1 | Sim |
| ST-02 | W=2, a cop has LOS | Run the hide timer 120 s | W stays 2 | Sim |
| ST-03 | W≥1 | Break LOS for 0.5 s | State becomes Searching. LKP stored, ghost marker at LKP, cops go there, not to the live position (AI-04) | Both |
| ST-04 | W=3 | Hide indoors 50 m from LKP vs stand still in the open | Drops one star at a time. ≈23 s vs ≈56 s (±10%) | Sim |
| ST-05 | Searching | A cop re-sees you | Hide progress resets, W unchanged | Sim |
| ST-06 | W=1 | Lead the cop round 10 building corners, the pier and the billboard | The cop reaches LKP within 15 s each time and doesn't pin (QA-3, LD-01/02) | Unity |
| ST-07 | — | Gain each star level | Toast with the reason, a sound, and the HUD star changes shape (not colour only) | Unity |
| ST-08 | Day 1, 3 patrols | Get 3 stars, let backup spawn, escape | Cop count goes back to baseline within 60 s (QT-04) | Both |

## 8. Known (A8)

| ID | Pre | Steps | Expected | Run |
|---|---|---|---|---|
| KN-01 | Escape from W | Read K | K = `K_DUR(W)`, eye icon on | Sim |
| KN-02 | Same cop, same spot | Measure notice distance and fill time at K=0 and K=1 | ×1.5 range, ×1.5 fill rate. Cop says "it's you again" | Both |
| KN-03 | K>0 | Wait | Reaches 0 by `K_DUR`. Multipliers exactly 1.0 after | Sim |
| KN-04 | K>0 | Change clothes / bribe Pike | Halved / cleared | Sim |

## 9. Caught (penalty, not game over)

| ID | Pre | Steps | Expected | Run |
|---|---|---|---|---|
| CA-01 | W=1, carrying product and dirty cash | Get arrested | Carried product gone, set % of carried dirty cash gone, clean and stash untouched. Time skip, W=0, K += 0.2 | Sim |
| CA-02 | — | Get caught 10 times in a row | No game-over screen. The $50 floor holds and the save keeps working | Sim |
| CA-03 | W=3 | Health reaches 0 | Blackout rules apply, wake at the motel, W=0 | Both |
| CA-04 | $0, nothing carried | Get caught | No negative values. Mercy front reachable (QT-03) | Sim |

## 10. Save / quit / reload / continue (A10)

**State matrix (SV-M).** For each state: save, **quit to desktop**, relaunch, Continue. Pass = restored equal, *or* save is refused with a visible reason and the last good save loads.

| # | State | Expected |
|---|---|---|
| 1 | Pre-Dex (0:10) | Saves, restores |
| 2 | Mid Dex conversation | Blocked, or saved at the conversation start |
| 3 | Front unpaid, half the bag sold | Debt, packs, cash equal |
| 4 | Mid haggle | Blocked. No duplicated or lost pack |
| 5 | Trusted order active | Order, due time, trust equal |
| 6 | Pistol owned, 5/12 ammo | Weapon and ammo equal |
| 7 | Known, 40% left | K equal (±1 s) |
| 8 | W=1/2/3 or Searching | **Blocked** ("Can't save while wanted"). Autosave skipped |
| 9 | Being searched / caller dialing | Blocked |
| 10 | Paused, phone open | Saves. Continue resumes unpaused, phone closed |

| ID | Pre | Steps | Expected | Run |
|---|---|---|---|---|
| SV-01 | 1,000 random seeded states | Capture → JSON → Restore → Capture | Byte-equal. Includes RNG state, vend caps with day stamp (SEC-03), every regular, K, debt | Sim |
| SV-02 | 15 min of play | Save, quit to desktop, Continue | Cash, both products, trust ×3, debt, pistol, ammo, K, clock, position ±0.5 m all match a written note | Unity |
| SV-03 | Save before a search roll | Reload 5× | The same outcome each time (no reroll by reloading) | Sim |
| SV-04 | — | Load empty, truncated, garbage and future-version files | Message and fallback to `.bak` or the menu. No exception | Sim |
| SV-05 | `save_v1.json` fixture | Load | Migrates. Values as the fixture says | Sim |
| SV-06 | Slot holds save A | Save B to the same slot; autosave fires | Slot = B. Autosave never overwrites a manual slot | Sim |
| SV-07 | — | Kill the process during a save write | Next launch loads the old file or the `.bak` | Unity |
| SV-08 | In play | Load another save from Pause | No duplicate cops, customers or Dex. Cop count = saved count | Unity |
| SV-09 | No save | Title | Continue is disabled, not hidden. No crash | Unity |

## 11. Edge cases

| ID | Pre | Steps | Expected | Run |
|---|---|---|---|---|
| ED-01 | W=2 chase | Pause → Save, phone → Save, sleep at the bed | All three refused with the reason (= SV-M 8) | Both |
| ED-02 | $0 and $2 | Buy a bag, buy the pistol, pack (soda), pay Dex, bribe | Each refused with a message and sound. Cash never negative | Sim |
| ED-03 | Bag full | Dex front, buy a bag, take from stash, recover from a robber | Refused or overflowed to stash, with a message. Nothing silently deleted | Sim |
| ED-04 | Next to Dex, seller, buyer, gun seller | Mash E at 20/s for 10 s, also E+Enter in one frame | One transaction per confirm. No double charge or double pack removal | Both |
| ED-05 | W=3, cops firing | Alt-tab for 10 s, come back | Game is paused (Pause menu). No damage taken while away. The return click doesn't fire or punch | Unity |
| ED-06 | Haggle panel open | Esc | Haggle timer and clock frozen. Resume shows the same offer | Unity |
| ED-07 | Being searched / caller dialing | Pause 30 s | Timers frozen. The outcome is the same as without the pause | Unity |
| ED-08 | Mid sale or mid chase | Clock reaches end of day | Sale resolves or cancels cleanly. Stars persist. No forced summary that loses stars | Sim |
| ED-09 | Holding F at a bench | Open the phone | Packing stops (G-06) | Unity |
| ED-10 | Window not focused | Press keys and mouse | No input applied until focus returns | Unity |

## 12. Bugs found by reading (new)

| ID | Severity | File:line | Steps | Impact | Suggested fix |
|---|---|---|---|---|---|
| QT-01 | High | SnowGame.Play.cs:259 (vs :158, :424); SnowGame.cs:450 | Fists out (slot 2), cop within 2 m in front. Alt-tab or Esc out, then click the window to recapture the cursor | The pistol path ignores the capture click (`FireClick` checks `lockClick`), but fists use `SnowInput.FireHeld()` directly. :450 locks the cursor on the same frame, so `ready` is true and the capture click **punches** and makes you wanted. Breaks R4. In M1 fists are the default, so every refocus near anyone risks 2 stars | Use `!lockClick && (FireHeld() \|\| fireBuf > 0)` for punches. Add a PlayMode test |
| QT-02 | Medium | SnowGame.cs:432; ProjectSettings.asset:89 (`runInBackground: 0`) | In a build, get 3 stars, alt-tab away, come back | Losing focus never opens Pause. The game freezes, then resumes mid-gunfight with the cursor unlocked, so you can't look or shoot until you click (and the click punches, QT-01). Needs Unity test in the Editor too | `OnApplicationFocus(false)` → `GoTo(Pause)` while in Play |
| QT-03 | Critical (M1) | SnowGame.cs:287-288; SnowGame.Play.cs:647-654, :224 | New run ($400). Buy 2 bricks ($40 left). Walk near a cop until searched: bulk is always found (G-10) and seized | $40, no product, no stash stock, garage unowned, Dex not hired, and no orders ever spawn (`firstOrder` needs a pack). No action earns money. Today this ends at day 2 in a debt game over. With the debt removed in M1 it is a **permanent softlock** | Mercy front (econ §5), plus Sim invariant "from any state, money can be earned" in the 1,000-run sim |
| QT-04 | Medium | SnowGame.Play.cs:361-365, :326, :683; SnowGame.cs:414 | Day 1 (3 patrols). Get wanted, kill one cop, let backup spawn every 5 s, then escape or black out | Backup cops are switched to `patrol` and never despawn until the next day, so the town can hold `copMax` 9 patrols instead of 3. Every later sale or walk is far more likely to start a search. Unfair after escaping, and it skews A8 "known" testing | Tag backup cops. On escape or blackout send them to the station and despawn out of view, back to the baseline count |
| QT-05 | Low | SnowGame.cs:299-302 | Have $1 dirty, use a Snowcap machine | `got = Floor(1 × 0.8) = 0`. $1 is taken, the note says "+$0 clean" with the cash sound. Any amount under $1.25 is lost. Shows up in ED-02 zero-cash testing | Refuse below the amount that launders to $1, or round per transaction in the player's favour |

## Open questions
1. Which numbers rule: Dex front $150 (econ) or $300 (design), pistol $400 (econ) or $600 (design), and is the unlock "Dex repaid + rep 8" or "$ only"? FRONT/PI cases can't be fixed until this is settled.
2. Save rules: save anywhere at 0 stars (UX), or only at the motel bed plus autosave (lead-programmer)? This changes SV-M rows 1-7 and ED-01.
3. Is the pistol taken when you're caught? PI-09 needs a fixed answer.

## Depends on
- **qa-lead:** a ruling on the open questions above, and on QT-03 as Critical.
- **economy-designer / game-designer / systems-designer:** one table for front, pistol, trust scale (0-5 vs 0-100) and the 3 regulars (the docs list different customers).
- **lead-programmer / technical-director:** `Sim/` test assembly, `GameState.NewGame(seed)`, save codec API, and a forced-roll hook for robber and caller tests.
- **ux-designer:** final save-blocked wording and the star shape states (ST-07).
- **gameplay-programmer / ai-programmer:** LKP search and NavMesh (ST-03, ST-06), backup despawn (QT-04).
