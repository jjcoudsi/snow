# narrative-director — Wave 1

**Summary**
1. Three acts across the 6 stages: *Put On* (1-2), *Business* (3-4), *Kingpin* (5-6). Dex is the spine: patron, then peer, then employee, then a choice with 3 endings for the friendship.
2. Vince's $8,000 (Uncle Ray's tab, already in code) stays as a relationship, never a timer. Paying it, or not, changes how and when he turns into the rival boss.
3. M1 opening: player in control at 3 s, holding Dex's fronted bag by about 40 s, first sale by about 90 s. Stage 1 runs about 35-45 min across 11 beats. All of it is texts, conversations of 4 lines or fewer, and world events.

## Delivery rules (all stages)
- **Texts:** the existing `Say()` feed, restyled as a Messages app. Toasts never pause play. In M1, at most 1 story text per 2 min, so that systems texts still read.
- **Conversations:** 4 lines max with no camera lock. The player can walk away (the NPC finishes with a bark). Max 2 reply choices. Short replies change tone. Some also nudge Dex's hidden **Bond** value.
- **World events:** NPC barks, graffiti, the newspaper box headline (changes per stage), the police scanner, Vince's goons standing at a spot.
- **Tone:** sunny cartoon crime comedy. Product stays "snow", "cans" and "packs", using the game's own product names. No production talk anywhere. Factory beats show stations and machines only.

## Act structure
| Act | Stages | Question | Turn that ends it |
|---|---|---|---|
| I *Put On* | 1 Crook, 2 Corner | Can you make it on the street? | Dex joins you as your first crew member (end of stage 2) |
| II *Business* | 3 Crew, 4 Warehouse | Can you run people without losing them? | Vince's offer to Dex, plus the first burned property (end of stage 4) |
| III *Kingpin* | 5 Factory, 6 Kingpin | What does it cost to own Bayview? | The Dex choice (late stage 5), then the casino takeover (stage 6) |

## Dex: full arc
Dex is your oldest friend. He is purple, wears a cap and a backpack, and is already in code at the Snowcap depot corner. He is fast-talking, generous, bad with money, and loyal until he feels used.

| Stage | Dex is | Beat | Tension |
|---|---|---|---|
| 1 | Patron | Fronts the first bag and teaches selling. You owe him $150 | You owe him |
| 2 | Peer | Shares his corner. Introduces Marco and wants 10% as the middleman | **Choice:** keep his cut, or go direct to Marco behind his back (Bond −) |
| 3 | First crew member | Your first dealer hire (promoted from the existing `dealer`). He calls you "boss", half as a joke | You are his boss now. He flashes cash, and his corner's heat rises |
| 4 | Employee | Cash goes missing at the warehouse. Tess suspects him. The truth is comic: he bought a terrible boat named after you | **Choice:** dock his pay, or laugh it off (Bond ±) |
| 5 | At risk | Vince offers him his own territory. Pike gets a warrant on him the same week | **The late choice** (below) |
| 6 | Outcome | Ally, opponent, or gone | Finale role |

**Bond** is hidden, 0-10, and fed by gameplay rather than dialogue: wages paid on time, bailing him out when he's jailed (the existing jail mechanic), not overloading his corner with heat, plus the stage 2 and 4 choices.

**Late choice: "Someone takes the fall"** (late stage 5). Pike has Dex in a cell, holding a big shipment. Pike needs a name.
- **A. Cover for Dex.** You pay a huge bribe and lose one site. *Ride or Die:* Dex stands beside you in the casino finale and refuses Vince on screen.
- **B. Let him take it.** You keep the empire. *Ice Cold:* Dex does a short stretch, comes out, and takes Vince's offer. He is Vince's lieutenant in the finale. He is beaten, not killed, and leaves on the ferry.
- **C. Bond 8+ only. Dex says no for you.** He takes the fall willingly, asks for his cut and opens a taco truck on the pier. *Clean Break:* bittersweet, with epilogue texts from him.

## Supporting cast
| Who | Role | Arc | First appears |
|---|---|---|---|
| **Tess** (cousin) | Logistics. Teaches the systems by text | Disapproving ("Dex? ugh") → runs your stashes, laundering, the Suds laundromat and vending fronts → wants to go legit. In the finale she pushes for a clean casino stake. If B happened, she is the one who tells you Dex flipped | M1, stage 1 (text) |
| **Marco** (docks) | Supplier. Obsessed with fishing | Neutral businessman who also sells to Vince. When you launch Glacier (stage 5) you become his competitor: cut him into distribution and he's your ally, freeze him out and he supplies Vince | Teased at the end of stage 1. Met in stage 2 through Dex |
| **Officer Pike** | Crooked cop. Bribes clear the "known" status. Sends raid warnings (existing) | Price rises with your size. In stage 5 a new task force squeezes him. In stage 6 he is your inside man if you've paid well, or he leads the final raid on you if you haven't | M1, after the first chase |
| **Vince** | Loan shark → rival boss | Stage 1: "Ray's tab is yours. No rush. I'm patient." Stages 2-3: his goons lean on your regulars (events, not a fail state). End of stage 3: offers you a job working for him. Refuse, or clear the debt, and he becomes a rival. Stages 5-6: owns the casino and courts Dex. Finale: you take his casino stake. **Debt paid** means a business takeover and he leaves town insulted. **Debt unpaid** means open war and the debt becomes his rallying cry | M1, text plus a diner cameo |

Retire the old 7-day intro text: `SnowGame.cs:131-132` (debt due day 2, Tess sending you to Marco), `SnowGame.cs:416` (nightly Vince deadline), `SnowGame.cs:400` (Vince game over), `SnowGame.Hud.cs:346`.

## M1 opening, beat by beat
The numbers are placeholders for the game-designer to set.

| Time | Beat | Delivery |
|---|---|---|
| 0-3 s | Fade in, already in control. Room 7 of the Sunrise Motel, morning sun. HUD shows $200 and fists. A funeral card from "Uncle Ray" sits on the bed (look-at prop) | World |
| 3 s | Phone buzzes. **Dex:** "yo you up?? come outside. got something for you". A marker appears on the motel lot | Text |
| 5-25 s | Walk out. Dex leans on the Snowcap vending machine and waves | World |
| ~25 s | **Dex** (4 lines): sorry about Ray → "you can't live on $200" → hands over a Snowcap six-pack, "bottom of every can ain't soda" → "pay me $150 when it's gone. Deal?" Reply: *"I'm in"* / *"What's the catch?"* (both accept; the second gets "the catch is cops, genius") | Conversation |
| ~40 s | 6 packs of **Street Cut** go in the inventory. Objective: *Sell 6 packs, pay Dex $150* | HUD |
| 40-60 s | A scripted friendly customer ("Sandals Steve") walks up. Dex: "Watch me… actually no, you do it." Offer prompt with a forced-easy haggle | World plus prompt |
| ~90 s | First sale, cash sound. Dex: "Easy. Now don't do that in front of a cop." He points to the beach, then walks back to his depot corner | Bark |

## M1 stage 1 beats (to the end of stage 1)
| # | ~Min | Beat | Teaches |
|---|---|---|---|
| 1 | 2 | Free street selling. The first refusal and first haggle come from normal customers | Street sales |
| 2 | 4 | **Tess:** "heard you're back. and with Dex. ugh. if a cop looks at you, stop selling." | Suspicion |
| 3 | 8 | A patrol cop passes. **Dex:** "COP. pockets." The first stop-and-search goes clean if you're not dealing | Searches |
| 4 | 12 | Pay Dex back at his corner (event). He fronts a second, bigger bag and gives you a taste of **Beach Powder**: "better stuff, pickier people." Product 2 unlocks | Product 2 |
| 5 | 14 | Dex gives you **Brenda's** number (diner waitress, Street Cut, lunch rush only). First trusted order | Trusted customers |
| 6 | 16 | **Vince:** "Ray's tab is yours now. $8,000. No rush. Patient men collect interest." Next time you pass Mel's Diner he sits in the window booth and raises a fork | Story hook (no timer) |
| 7 | 20 | First chase. A street customer calls the cops, or you're seen dealing: ★1. **Dex:** "alley behind Suds, GO." You hide and the stars drop | Stars, escape |
| 8 | 22 | Cops spot you faster now. **Pike:** "your face is on our board, kid. lay low, or come say hi." Bribe him or wait it out | Lingering awareness, bribe |
| 9 | 25 | Brenda refers **Skater Jo** (Street Cut, cheap, flaky timing). **Dr. Feld** appears as a picky Beach Powder buyer once you're stocked | 3 regulars |
| 10 | 28-35 | **Dex:** "you can't just run forever." He points you to the back room of Pixel Arcade. You buy the pistol. Optional: ★2-3 now possible with a gun | Pistol, higher stars |
| 11 | 35-45 | **Stage end** when Dex is paid, 2+ regulars have reached a trust level, and you hit a cash goal. At sunset in the motel lot, Dex says: "You've got more orders than you can carry. Split my corner. And I know a guy at the docks." Autosave. Stage 2 *The Corner* | Transition, Marco tease |

The M1 test path (Dex, sale, trust, chase, hide, known, pistol, save, reload) is fully covered by beats 0-11.

**M1 vs later:** M1 covers the opening, beats 1-11, Bond tracking (even if nothing reads it yet), and the Vince text plus cameo. Everything from stage 2 on, all choices except the opening reply, and every ending come later.

## Open questions
1. Is the player named or silent? I recommend silent, with Dex calling you "Ace".
2. Is the back-room arms seller a new minor character (needs producer approval) or an unnamed role?
3. Is Ending B (Dex as Vince's lieutenant) acceptable in tone, given he survives and leaves on the ferry?

## Depends on
game-designer (front amount, stage-end triggers, trust thresholds, Bond inputs) · writer (final lines) · ui/ux (Messages app, conversation prompt) · lead-programmer/save (story flags and Bond saved) · level-designer (motel lot, Suds alley, arcade back room, diner booth).
