# ue-blueprint-specialist — Wave 1

**Summary**
- Fresh-eyes hunt over LookTarget / Prompt / Interact and every interaction case: 25 bugs, 1 Critical, 4 High. None of the fixes below were run in Unity; each one needs a Unity test.
- The worst problems are dead ends. With no cash and no product the run is stuck for good. Cans you cannot afford to pack have no use. A raid "clear it out" order can be impossible to follow. A bribe does not stop a raid that is already announced.
- Under the M1 rules ($200 start, no debt timer) B01 and B02 turn into permanent softlocks. Fix them before building anything on top.

Line numbers refer to the current `feat/empire-m1` tree. Files: `SnowGame.cs` (G), `SnowGame.Play.cs` (P), `SnowGame.Hud.cs` (H), `Town.cs` (T).

## Bugs

ID | Severity | File:line | Steps | Impact | Suggested fix
---|---|---|---|---|---
B01 | Critical | G:288, P:654, P:681 | Start, buy bricks until under $180, get searched (or black out). All product is seized and you have <$180 left. | **Hard dead end.** Bricks are the only source of product, and only product makes money. In M1 ($200 start, one brick = $180) one search ends the save. | Add a fallback. Dex fronts a bag on credit (this matches the vision's opening), or Marco sells half bricks or on tick. Never leave cash < brick price with no product and no credit.
B02 | High | P:216-218 | Hold cans, have < $3 total (for example after buying a brick at $181-$182), hold F at a bench. | Repeats "Not even enough for soda." forever. Cans can't be sold, given to Dex or delivered, so the run is dead. | Take the soda cost out of the sale price, or make packing free. At minimum, warn before a brick buy leaves less than one pack's cost.
B03 | High | G:271-281, P:222, P:296 | Let the motel stash hold >6 packs or >24 cans (packing past 6 in the bag overflows there silently), get the raid text "Clear it out", press E at the bench. | E **stores** if you carry anything, and **takes** at most 6 packs / 24 cans. Without the garage you can't clear the stash, so the hot job is impossible and the strike is certain. | Split E into take and store (E take, hold E store), or add a "dump/bin" option. Let a raid warning allow carrying over the limit. Tell the player when a packed pack goes to the stash instead of the bag.
B04 | High | G:291-295, P:293 | Get a raid warning, then bribe Pike $400 clean. | Heat drops but `raid` stays scheduled and the raid still lands. The player paid to stop it and the prompt implied it would. Bribing with 0 heat also wastes $400 without a word. | When heat goes under `raidLine` after a bribe, cancel the pending raid. Show what the bribe will do in the prompt.
B05 | High | P:311, P:573, P:579 | During a raid, kill all 3 raid cops. | `arrived` only checks living `raid` cops, so it is true and `ResolveRaid` seizes product plus a strike anyway. Raid cops are also skipped by `AnyCopSees` and `GoHostile`. Confirms the vision's suspected bug. | Count squad cops still alive. If none are left, the raid is "fended off": burn the location, start the move window, no seizure.
B06 | Medium | P:295-296, P:303-309 | Push stash heat over the line after 20:00. | `at = hour + 2` lands past 22:00. Pike texts "raid at 23:xx", which never comes. The red job sits in the list until the day ends. | Clamp `at` to ≤ 21:30, or roll the raid over to the next morning and say so.
B07 | Medium | P:217, G:243, P:670, P:681 | Press Z to mix 0 and hold F with no cans. | Makes 0-special packs for $3 each, even with no product. They can't be sold, delivered or given to Dex, and they can't be thrown away. They fill the 6-slot bag and count as "seized" in raid and blackout stats. | Clamp mix to 1-6, or let a 0-pack be dumped. Count only s>0 packs as seized.
B08 | Medium | G:315-318 | Take an order (2x 3+ special), carry 2 such packs, press E at Dex to collect cash. | Collecting also hands Dex every pack with >0 special, so the order packs are gone. There's no way to only collect. | E collects, hold E restocks. Or keep back packs that an open order needs.
B09 | Medium | P:265, P:268, G:245 | Have no product after 19:00. | Orders keep coming until 20:30, but Marco shuts at 20:00. Each missed order costs 1 rep, and that can push you back under Dex's rep 3. | Stop new orders when the player has no product and Marco is closed, or have customers wait until tomorrow.
B10 | Medium | G:252-253 | Stand at a drop without qualifying packs. | The prompt still says "[E] Hand Brenda 2 packs". It lies until you press E. | Show "Need 2x 4+ special (you have 1)" in grey.
B11 | Medium | G:126, P:334 | Start a run and walk past a cop. | The default slot is 0, the **pistol**, so being seen adds +20 suspicion a second. A new player gets stopped for a gun they never drew. | M1: make fists the default (slot 1). Holstered should mean not suspicious.
B12 | Low | H:177, P:333, P:407 | Press 3/4/5 with an empty bag. | The brick, six-pack and cash models show with nothing in them. Holding 3 or 4 multiplies suspicion by 1.5, and none of these slots does anything. | Hide empty slots, or give them a use (hand a pack to a customer). Otherwise cut them for M1.
B13 | Medium | G:367, G:372-376 | Use up all 3 machines with >$250 dirty, or stay past 20:00 with nothing. | The "Launder" job guides you to a full machine. The "Buy bricks" job guides you to a closed Marco. The compass leads to dead ends. | Leave out a job whose target can't act right now, or show "(opens 08:00)" / "(all machines full)".
B14 | Low | G:363-368 | Own the garage with lower heat and keep cans at the motel. | The pack and buy jobs only look at one stash. The pack job goes missing, and "Buy bricks" shows while you already own cans. | Check both stashes.
B15 | Low | G:276-282, G:251, G:315 | Press E at an empty bench with an empty bag. Press E at Dex with nothing to collect or give. | The bench plays "pop" and does nothing. Dex shows "[E] Collect $0, restock (0/10)" and does nothing. These are fake affordances. | No-op prompt with no [E], and no sound.
B16 | Low | G:335 | Reach rep 3, miss an order (rep 2), deliver (rep 3). | Tess sends "Dex might work for you" again, even after Dex is hired. | Use a one-shot flag.
B17 | Low | G:152-153, T:141 | Walk to v1 (51.7,85.7) or v2 (143.7,5.7). | The street lamp at the corner +5.3 m stands 0.57 m from the machine at +5.7 m, so the pole clips through it and the colliders overlap. | Move the machines to +6.5 m or move the lamps.
B18 | Low | G:156, G:335 | Follow Tess's tip "Dex, by the Snowcap depot". | Dex stands at x=132, which is the chapel block. The depot starts at x=142.5. | Move Dex or fix the text.
B19 | Low | G:215-231 | Stand behind a vending machine or bench, or look straight down. | LookTarget uses flat distance and yaw only, with no line-of-sight check. You can launder from behind the machine or through a wall. | Add a camera ray (or a pitch check) and a Linecast against `worldMask`.
B20 | Medium | G:219-220, G:383-388, H:92, H:97, H:268 | Any frame. | LookTarget allocates a list plus one Spot per order, and runs in Update and in every OnGUI event. `Jobs()` is rebuilt 3-5 times a frame. `ActiveTarget()` changes `activeJob` from inside OnGUI. That means GC churn and draw code with side effects (Performance rule: no allocation or polling in tick). | Compute the target and jobs once a frame in Update and cache them. The HUD only reads the cache.
B21 | Low | P:162, P:207-208 | Open the phone and hold F at a bench. Press Z/X anywhere. | Packing goes on behind the phone. The mix changes silently away from a bench, and the only place it shows is the bench prompt. | Gate packing on `!phoneOpen`. Show the mix on the pack hotbar slot.
B22 | Low | P:217-218 | Hold F with no cans. | The failure note repeats every 1.3 s. The soda failure has no sound. | Stop packing after the first failure until F is released.
B23 | Low | G:459, P:193 | Jump (Space) as the clock hits 22:00. | The next Space press skips the day summary before anyone reads it. | Enter only, or ignore input for 0.5 s on the summary.
B24 | Low | G:348 | Wait for 2-3 orders. | The same customer can order twice at once, so two Brendas stand in town. | Exclude customers who already have an order.
B25 | Low | H:177, G:208 | Have $1,000 dirty and $0 clean. | The hotbar shows "$1,000", but the garage, Dex and Pike need clean money. `Spend()` also quietly uses saved clean money for bricks once dirty runs out. | Show dirty and clean apart. Spend dirty only for street buys, unless the player confirms.

## Dead-end matrix (asked cases)

Case | Reachable? | Bug
---|---|---
No money, no product | Yes, after a search or blackout | B01
Cans but no money to pack | Yes | B02
Bag full, nowhere to go | No for cans (store at the bench). Yes for 0-packs | B07
Stash too big to clear before a raid | Yes, without the garage | B03
Marco closed, order due | Yes, with guaranteed rep loss | B09
Clean-only buy, dirty cash only | No: 3 machines give $1,080 clean a day. The HUD hides the split | B25

## M1 vs later
- M1 must fix: B01, B02, B03 (if stash raids are in M1), B07, B08, B10, B11, B12, B20, B21, B22.
- Later (garage, Pike, laundering, raids are stage 2-4): B04, B05, B06, B13, B14, B17, B25.

## Open questions
1. Should Dex's front (the vision's opening) also be the always-on recovery loan that fixes B01? Or should Marco give credit?
2. Should 0-special "clean" packs exist on purpose (as decoys for searches)? If so they need a sink.
3. For E at a bench, is one key per action (take / store / dump) or a small radial menu what we want for M1?

## Depends on
- gameplay-programmer: the interaction and input refactor (B03, B08, B20).
- game-designer / economy-designer: brick price, credit and front rules (B01, B02, B09).
- level-designer: prop placement (B17, B18).
- ui/ux roles: prompt states and the cash split (B10, B15, B25).
- qa-lead: test cases for every row of the dead-end matrix, which need a Unity test.
