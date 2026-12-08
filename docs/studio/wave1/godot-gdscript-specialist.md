# godot-gdscript-specialist — Wave 1

**Summary**
- Bug hunt of orders, customers, jobs and the Dex dealer loop (`SnowGame.cs`, `SnowGame.Play.cs`, `SnowGame.Hud.cs`). SNOW is Unity C#, not Godot, so I reviewed only the logic, not GDScript style.
- I found no crash and no dangling `activeJob`: `RemoveOrder` clears it and `ActiveTarget` re-picks a job. Pack choice at a drop is correct (cheapest packs that qualify, removed by index from high to low).
- The real problems are at day end and around timing. Late orders never expire (no rep penalty), the same customer can hold several orders at once, order gaps and due times use different clocks, and a blackout expires every order in one frame. 13 findings: 0 Critical, 2 High, 5 Medium, 6 Low. Every one needs a Unity test.

## Bugs

| ID | Severity | File:line | Steps | Impact | Suggested fix |
|---|---|---|---|---|---|
| OJ-01 | High | SnowGame.cs:351, SnowGame.Play.cs:111, SnowGame.cs:411 | Take any order after 18:30 (due is capped at 22:00) and ignore it. | At 22:00 `EndDay()` runs and returns before the expiry loop (Play.cs:268), so the order never expires. `StartNextDay` then deletes it silently: no rep -1, no "Forget it" text. Ignoring late orders is free, while an order missed at 17:00 costs rep. | Run order expiry before the day-end check, or expire leftover orders in `EndDay` with the same penalty and message. Or stop new orders once `hour + orderHours > 22`. |
| OJ-02 | High | SnowGame.cs:348 | Play until 2-3 orders are open, then read the phone. | `Pick(CUSTOMERS)` never checks open orders, so "Brenda" can wait at two drops at once (two identical models). "Forget it" from Brenda doesn't say which order died. This blocks M1's "3 trusted customers", where each person must be unique. | Pick only from customers who have no open order. If none is free, skip this tick. |
| OJ-03 | Medium | SnowGame.Play.cs:685, :268 | Hold 3 orders, black out at 17:00. | The clock jumps +2 h, so every order that was due falls due in the same frame. That means up to -3 rep and 3 buzzes stacked with Tess's blackout text. | Push open orders' `due` forward by the same 2 h, or cap the penalty at -1 for a blackout. |
| OJ-04 | Medium | SnowGame.Play.cs:266 vs SnowGame.cs:351 | Set `daySeconds` to 900 in SnowConfig. | The gap between orders counts real seconds (10-20 s), but due times count game hours (3.5 h). At 900 s/day you get about 5x more orders per game hour, and the delivery window grows to about 225 s. At the default 180 s/day the window is about 45 s real, which is tight for a 140-200 m crossing at 7.8 m/s plus packing. | Put both on one clock: express the gap in game hours (`hour`) or scale it by `daySeconds/180`. Retune the window once travel times are measured. |
| OJ-05 | Medium | SnowGame.cs:354, :387 | Hire Dex, carry packs but no cans, and wait with no open order. | `ActiveTarget` falls back to the first job that has a target and writes `activeJob = "dex"`. `MakeOrder` only takes the compass when the active job is null, buy, pack, launder or debt, so "dex" keeps the compass and new orders don't get it. Also, `ActiveTarget` changes state from inside `OnGUI` (Hud.cs:92), which Unity calls several times per frame, and that runs during Pause too. | Keep "the player chose this" separate from "auto fallback", and let new orders take the compass from any auto pick. Choose the fallback in `Update` only; `OnGUI` should only read it. |
| OJ-06 | Medium | SnowGame.Play.cs:121-125, SnowGame.Hud.cs:268 | Open Jobs, highlight row 3, then let an order spawn or expire before you press Enter. | `Jobs()` is rebuilt every frame, so orders are inserted above buy/pack/dex. `phoneSel` keeps its index and now points at a different job, so Enter sets a job the player didn't highlight. | Store the selected job's `id`, not its index, and find the index again each frame. |
| OJ-07 | Medium | SnowGame.Play.cs:263-266 | Keep 3 orders open (the max) for a minute, deliver one, and time the next order. | When the cap is full, the timer still rolls a full 10-20 s gap, so the next order can lag up to 20 s after you free a slot. Dead time in the core loop. | When the cap is full, leave `nextOrder` at 0, or set a short gap such as 3 s, so a slot refills soon after it frees. |
| OJ-08 | Low | SnowGame.cs:335 | Reach rep 3, let an order expire (rep 2), then deliver again (rep 3). | Tess's "Dex might work for you" text fires every time rep comes back to 3, even after Dex is hired. | Send it once, using a flag, and only if `!dealer.hired`. |
| OJ-09 | Low | SnowGame.Play.cs:281 | Leave Dex holding stock with a patrol cop within about 25 m. | The arrest roll ignores line of sight and counts raid-squad cops. Jail takes the stock but keeps `dealer.box`, which you can't collect until the next day. That may be intended, but neither the Dex text nor the HUD says so. | Require `CopSees`-style line of sight. Have Dex's text state whether the box is safe. |
| OJ-10 | Low | SnowGame.cs:315, SnowGame.Play.cs:282 | Dex sells on day 2, and you collect on day 3. | `stats.sold`/`stats.dealer` count at the sale, but `stats.earned` counts at collection, so the day summaries don't match. Final `score` (SnowGame.cs:402) also leaves out `dealer.box` and Dex's stock. | Count earned at the sale, or show "Dex owes you" in the summary and add it to the score. |
| OJ-11 | Low | SnowGame.cs:350 | Reach rep 20 or more. | `Min(6, 1+int(Rng*(2+rep/4)))` squashes every high roll into 6. At rep 40, about 58% of orders need packs with all 6 special. The difficulty jumps instead of rising smoothly. | Roll inside 1..6 with weights instead of clamping. |
| OJ-12 | Low | SnowGame.cs:349 vs SnowConfig.cs:33 | Set `carryPacks` = 2 (the range allows it), then reach day 7 or rep 10. | A 3-pack order can't be carried, so it can never be filled. It's config-only, but the config range allows it. | Clamp `packs` to `C.carryPacks`, or raise the range minimum to 3. |
| OJ-13 | Low | SnowGame.cs:412 | Dex part-way through a sale at 22:00. | `dealer.timer` carries into the next morning, so his first sale comes early. Trivial, but it's state left over from the previous day. | Reset `dealer.timer` in `StartNextDay`. |

## Checked, works as written
- `RemoveOrder` clears `activeJob` if it pointed at that order. Nothing dangles, because `ActiveTarget` falls back to another job.
- Packs handed over at a drop: the code picks the cheapest packs that qualify and removes them by index from high to low (no shift bug). Pay is the sum of those packs' values.
- No two open orders share a drop (`busy` check). The expiry loop iterates backwards. Order ids are unique within a run.
- Restocking Dex hands over the cheapest packs first and skips 0-special packs.
- While a cop searches you (Play.cs:106), order and Dex timers freeze, along with the clock.
- Needs Unity test: whether door+(-4,0,0) drops and the park drop (+4 from the fountain) are clear of colliders, and whether `LookTarget` picks the right target when a drop is near a vend machine or Dex.

## M1 notes
- OJ-01, OJ-02, OJ-04 and OJ-05 must be fixed before the "3 trusted customers" rework. Fix them in the new customer model rather than patch them here.
- `CUSTOMERS` is a static list of looks with no state. M1 needs per-customer trust, the drop they prefer and a cooldown, and all of that must be saved (save/load is in M1).

## Open questions
1. Should orders that are still open at 22:00 cost rep (OJ-01), or carry over to the next morning?
2. Should Dex's cash box survive an arrest (OJ-09)?
3. Should order timing run on game hours or real seconds (OJ-04)?

## Depends on
- systems-designer / economy designer: order pacing, pay and how fast rep raises the special count required (OJ-04, OJ-07, OJ-11).
- gameplay-programmer: owns the customer and trust model for M1, and the save format for orders and Dex.
- level-designer: clearance at drop points and spacing between interaction spots.
