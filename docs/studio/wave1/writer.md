# writer — Wave 1

**Summary**
- Voice guide for 7 speakers, plus the full M1 script: 230-odd lines, each with a stable id, a speaker and a trigger.
- The opening is 6 texts and a 5-beat talk with Dex. The player is selling inside 60 s of Start, and Vince's $8,000 debt becomes story instead of a timer.
- Product stays coded throughout ("snow", "the special cans", "Snowcap"). The script has no production steps, no real substances and no real quantities. Tuning numbers are `{placeholders}` for game-designer to fill.

Format rules: every line is 120 characters or fewer. Variables use `{named}` placeholders. Id pattern: `speaker.scene.nn`. Lines with ids ending `.a/.b/.c` are variants, and the game picks one at random. **M1** = build now; **L** = later milestone.

## 1. Voice guide

| Speaker | Voice rules | Sample lines |
|---|---|---|
| **Dex** (best friend, puts you on) | Warm and fast. Lots of "bro" and "listen". Over-confident, then a beat of real worry. Calls the player "Sunny". | "Sunny! You look broke. Great. I can fix broke." / "Rule one: never sell to a guy in a fishing vest. Undercover. Always." |
| **Tess** (cousin, logistics) | Dry and organised, writes in short lists. The only adult in the room. Signs off "—T". | "Three things. Eat. Sleep. Stop carrying everything in one bag. —T" / "I made you a spreadsheet. You will not read it." |
| **Marco** (docks supplier) | Slow and calm, talks like a fisherman. Everything is weather or tides. Never haggles. | "Tide's in, price is the price." / "Come back at eight. The boats don't care how you feel." |
| **Officer Pike** (crooked cop) | Polite, bored, bureaucratic. Bribes are "paperwork" and "filing fees". | "Paperwork gets lost sometimes." / "Your file is getting thick, citizen. Thick files are heavy. Heavy files fall behind cabinets." |
| **Vince** (loan shark, future rival) | Soft-spoken and smiling, which makes him scary. Calls debts "family business". Never swears. | "Ray was family. Now you're family. Family pays." / "No rush. I'm a patient man. My friends aren't." |
| **Street customers** | One trait each, said in under 8 words. Sunburned, jittery, cheap, posh, nosy. | "You the Snowcap guy?" / "Ten bucks and a compliment, final offer." |
| **Cops** | Cartoon procedure. Loud, sure of themselves, often wrong, never cruel. | "Hey! You! Stop right there!" / "Lost him. Again. I hate this beach." |

## 2. Opening (M1, under 60 s): phone texts, then Dex

The player wakes in the Sunrise Motel. The phone buzzes on its own, with no menu. Texts arrive 2 s apart and stay in the Messages app.

| id | From | Trigger | Text |
|---|---|---|---|
| `open.text.01` | Vince | t=1 s | Sorry about your uncle Ray. He owed me $8,000. Family debts stay in the family. |
| `open.text.02` | Vince | t=3 s | No deadline. I'm a patient man. Just don't make me remember you. |
| `open.text.03` | Dex | t=6 s | SUNNY. heard about Vince. don't panic. panic is for people without a Dex |
| `open.text.04` | Dex | t=8 s | come outside. parking lot. I got a thing |
| `open.text.05` | Tess | t=10 s | Cousin. Dex has "a thing". Wear shoes. Keep receipts. —T |
| `hud.hint.open` | HUD | t=10 s | Your compass points to Dex. WASD to move, E to talk. |

**Dex, first talk** (`dex.intro`, at the motel lot). Each beat is one press of E. Total under 25 s.

| id | Speaker | Text |
|---|---|---|
| `dex.intro.01` | Dex | Sunny! You look broke. Great. I can fix broke. |
| `dex.intro.02` | Dex | Vince scares everyone. So we don't hide. We get rich fast and pay him in a wheelbarrow. |
| `dex.intro.03` | Dex | Here. A bag of Street Cut, in Snowcap cans. I'm fronting you. You owe me {front_cost}. |
| `dex.intro.04` | Dex | Snowcap's on every corner, so nobody looks twice at a six-pack. Sell to people who look thirsty. |
| `dex.intro.05` | Dex | You got fists and $200. That's more than I started with. I started with one fist. Long story. |
| `dex.intro.choice.a` | Player | "I'm in." → `dex.intro.06a` |
| `dex.intro.choice.b` | Player | "Is this a good idea?" → `dex.intro.06b`, then `dex.intro.06a` |
| `dex.intro.06a` | Dex | That's my guy. Boardwalk's busy. Go make a friend. |
| `dex.intro.06b` | Dex | No! It's a great idea, which is better. Go. |
| `note.bag.get` | Note | +1 bag of Street Cut ({cans} special cans). Owe Dex {front_cost}. |

## 3. First-bag tutorial (M1)

Each line shows once, and only when its condition first becomes true.

| id | Speaker | Condition | Text |
|---|---|---|---|
| `tut.01` | Dex (text) | Bag received | Walk up to anyone strolling. If they slow down and look at you, they're curious. |
| `tut.02` | HUD | First curious NPC in range | [E] Offer a six-pack |
| `tut.03` | Dex (text) | First offer screen | Start high. They'll talk you down. Never start low, Sunny, you can't go up. |
| `tut.04` | Dex (text) | First sale | LOOK AT YOU. Do that like {n} more times and I'm proud. |
| `tut.05` | Dex (text) | First cop in view while carrying | Blue shirt. Don't run, don't deal in front of him. Just be a guy with soda. |
| `tut.06` | Dex (text) | First star | Okay, now run. Break line of sight. Alleys. Go go go. |
| `tut.07` | Dex (text) | Stars lost | Told you. Lay low a bit, they'll remember your face for a while. |
| `tut.08` | Dex (text) | Cash ≥ front_cost | You got my money? Come by the motel lot. |
| `dex.payback.01` | Dex | Repays front | Paid in full! Nobody pays me back. I'm emotional. |
| `dex.payback.02` | Dex | Same talk | Next bag's Beach Powder. Better stuff, pickier people. Price is {beach_cost}, no front this time. |
| `dex.payback.03` | Dex | Same talk | Oh, and some folks want regulars. I'm sending you numbers. Be nice to them. |
| `tess.after.01` | Tess (text) | 2 min after payback | Two things. Clean money buys real stuff, so use the Snowcap machines. And eat something. —T |

## 4. Street sales (M1)

| id | Situation | Text (variants a/b/c) |
|---|---|---|
| `st.approach.a/b/c` | NPC curious | "You the Snowcap guy?" / "Psst. Is that the *special* Snowcap?" / "My cousin said you'd be thirsty-looking." |
| `st.ignore.a/b` | NPC uninterested | "No thanks, I'm hydrated." / "I only drink coconut water. Ugh, kidding. No." |
| `ui.offer` | Offer screen | Offer a six-pack · {product} · Ask: {price} |
| `st.offer.ok.a/b` | Accepts first ask | "Deal. Don't tell my mom." / "Sold. You're a public service." |
| `st.haggle.down.a/b/c` | Counter-offers lower | "{counter}. I'm on a budget." / "Come on, {counter}. Sunburn tax." / "{counter} and I'll say nice things about you." |
| `st.haggle.up.a/b` | Player asks more, buyer accepts | "Ugh. Fine. You're lucky it's sunny." / "Okay, okay. Premium soda, premium price." |
| `st.haggle.tooHigh.a/b` | Ask too high | "For a soda? I'm not a tourist." / "Ha. No. Bye." |
| `st.refuse.a/b` | Walks off | "Nah, changed my mind." / "My horoscope said no." |
| `st.rob.01.a/b` | Robbery starts | "Actually, I'll just take it. Thanks!" / "Give me the bag, cola boy." |
| `st.rob.fightBack` | Player punches robber | "Ow! Okay! Keep your soda!" |
| `st.rob.lost` | Robber escapes | Note: "They ran off with {count} packs." |
| `st.snitch.01.a/b` | Calls cops | "Uh huh. I'm calling the cops." / "Hello, police? There's a man selling... *spicy* soda." |
| `st.snitch.note` | HUD | Someone called it in. A cop is heading here. |
| `note.sale` | Note | +{price}  Sold {product} |

## 5. Trusted customers (M1: Brenda, Skater Jo, Dr. Feld)

I picked them because their personalities are clearly different (gossipy, chaotic, posh). The traits and trust numbers are game-designer's call; the "Wants" column is a suggestion.

| Customer | Wants (suggested) | Voice |
|---|---|---|
| Brenda | Street Cut, cheap, mornings | Diner waitress. Gossips nonstop and calls everyone "hon". |
| Skater Jo | Anything, fast, afternoons | Breathless. Every sentence has "dude" or a trick name. Always late, but needs you on time. |
| Dr. Feld | Beach Powder, high quality, evenings | Posh and fussy. Uses medical words about soda. Pays well, complains a lot. |

| id | Trigger | Text |
|---|---|---|
| `brenda.meet.01` | Referral text | Hon, Dex gave me your number. I need my Snowcap before the breakfast rush or I'll murder a trucker. |
| `brenda.order.a` | Order | {packs} pack, Street Cut, at {drop} by {time}. Don't be late, hon, I've got a short fuse and a long shift. |
| `brenda.happy` | On-time delivery | You're an angel, hon. I told everyone. Well, not everyone. Some people. |
| `brenda.late` | Late | Hon. The rush came and went. So did my patience. |
| `brenda.trustUp` | Trust tier up | My sister Linda wants some. She's worse than me. You'll love her. |
| `jo.meet.01` | Referral text | dude!! dex said ur the guy. can u meet at the beach huts?? |
| `jo.order.a` | Order | {packs} pack at {drop} by {time} dude, I'm landing a kickflip for this |
| `jo.happy` | On-time delivery | DUDE. Okay, you're my favorite person. Second. After my board. |
| `jo.late` | Late | bro I waited so long I learned a new trick. not cool tho |
| `jo.trustUp` | Trust tier up | the whole skate park wants in. like, the whole one. |
| `feld.meet.01` | Referral text | Good evening. A mutual acquaintance says you're discreet. I require Beach Powder. Clinical grade. |
| `feld.order.a` | Order | {packs} pack, Beach Powder, quality {min}+, at {drop} by {time}. Precision, please. |
| `feld.happy` | Delivered | Acceptable. More than acceptable. I'll recommend you to colleagues. |
| `feld.lowQuality` | Below standard | This is beneath me. Medically, spiritually, and legally. |
| `feld.late` | Late | You are late. I've cancelled. I have a tee time. |
| `cust.leave` | Trust gone, any | (name): Forget it. Found someone else. *(kept from code)* |
| `cust.snitch` | Trust gone, snitches (L) | Note: {name} talked. Cops know your face better now. |

## 6. Cops by star (M1: stars 1-3)

| id | Stars | Moment | Text (variants) |
|---|---|---|---|
| `cop.notice.a/b/c` | 0 | Suspicion rising | "Hm." / "Is that guy... carrying a lot of soda?" / "Sir? Sir. Thirsty day?" |
| `cop.stop.a` | 0→search | Stop | "Hey! You! Stop right there!" *(kept)* |
| `cop.search.hud` | search | HUD | Hands where I can see them. Searching... *(kept)* |
| `cop.search.clean` | search | Nothing found | "Just Snowcap, officer." They let you go. *(kept)* |
| `cop.search.found` | search | Product found | "Well, well. That's not cola." Seized: {count} packs, {cash}. |
| `cop.1.chase.a/b` | 1 | Chase | "Runner! Foot pursuit!" / "Stop! I just ate!" |
| `cop.2.chase.a/b` | 2 | Chase | "Backup to the boardwalk!" / "He punched a guy! He punches!" |
| `cop.3.chase.a/b` | 3 | Chase | "Armed suspect! Everybody down!" / "Block the bridge! Block everything!" |
| `cop.search.lkp.a/b` | 1-3 | Lost sight, searching | "He was right here." / "Check the alley. No, the OTHER alley." |
| `cop.lost.a/b` | any | Stars drop | "Lost him. Again. I hate this beach." / "Call it. He's gone." |
| `note.lost` | HUD | Stars drop | You lost them. *(kept)* |
| `cop.known.a/b/c` | known | Recognises you faster | "Hey, don't I know you?" / "Wait. Fishing-vest guy said watch for you." / "You again." |
| `hud.known` | HUD | Known status | Known: cops spot you faster ({time} left). Change clothes or see Pike. |
| `cop.arrest` | caught | Busted screen | Busted. Lost {packs} packs and {cash}. Tess bailed you out. |
| `tess.bail` | Tess (text) | After bust | Bail was {cost}. I'm adding it to your spreadsheet. —T |

## 7. Gun dealer (M1: pistol only)

The back-room dealer needs a name. As a placeholder I've used **"Lefty"**, who works behind the Pixel Arcade.

| id | Trigger | Text |
|---|---|---|
| `lefty.locked` | Before unlock | "Arcade's closed for repairs. Forever. Unless Dex sent you." |
| `dex.gunHint` | Dex text, after first trust tier | There's a guy behind the arcade. Lefty. Don't make jokes about his name. |
| `lefty.greet.01` | First visit | "Dex's friend. You have the face of a man who's been robbed." |
| `lefty.offer` | Shop | [E] Pistol · {price} · "Small, honest, loud." |
| `lefty.buy` | Purchase | "Point the hole away from your face. That's the whole lesson." |
| `lefty.broke` | Can't afford | "Come back with money. Or come back with more money." |
| `lefty.ammo` | Ammo | [E] Ammo · {price} · "Bullets. Very popular with guns." |
| `lefty.later` | Next tiers locked (L) | "Bigger stuff when you're bigger stuff." |

## 8. Officer Pike (M1)

| id | Trigger | Text |
|---|---|---|
| `pike.prompt` | Interact | [E] Pay Pike's "filing fee" · {price} clean · clears Known status |
| `pike.bribe.ok` | Paid | "Paperwork gets lost sometimes." *(kept)* |
| `pike.bribe.done` | Already paid | "We're square for today." *(kept)* |
| `pike.dirty` | Only dirty cash | "Pike only takes clean money." *(kept)* / "This smells like the beach. Clean it first." |
| `pike.wanted` | Talk while starred | "Not while you're on the scanner, genius. Come back when you're boring." |
| `pike.first` | First meeting | "I don't know you. Let's keep it that way, at {price} a week." |

## 9. Marco (M1: sells bags/bricks)

| id | Text |
|---|---|
| `marco.prompt` | [E] Buy {product} · {price} |
| `marco.closed` | Marco: "Closed. Come back at eight." *(kept)* |
| `marco.greet.a/b` | "Tide's in, price is the price." / "Dex's friend. You've got his nervous hands." |
| `marco.full` | Your bag is full: pack or stash first. *(kept)* |

## 10. Save/load and HUD labels (M1)

| id | Text |
|---|---|
| `ui.title.tag` | Every six-pack has a secret. *(kept)* |
| `ui.title.new` / `ui.title.continue` | New Game / Continue |
| `ui.title.goal` | Start with your fists and $200. Climb. |
| `ui.save.slot` | Day {day} · {time} · {cash} · {stars}★ |
| `ui.save.saving` / `ui.save.done` | Saving... / Saved. |
| `ui.save.blocked` | Can't save while the cops are after you. |
| `ui.save.sleep` | [E] Sleep and save |
| `ui.load.fail` | That save looks broken. Loading the backup from {time}. |
| `ui.newGame.confirm` | Start over? Your current save stays in slot {slot}. |
| `hud.cash.dirty` / `hud.cash.clean` | Dirty / Clean *(kept)* |
| `hud.owe` | Owe Dex: {amount} |
| `hud.stars` | Wanted ★{n} |
| `hud.known` | Known |
| `hud.carry` | Bag {used}/{max} |
| `hud.suspicion` | Suspicion *(was "Street suspicion")* |
| `ui.pause` | Paused · P to resume *(kept)* |
| `ui.phone.apps` | Messages · Jobs · Regulars · Stats |
| `ui.phone.jobs.hint` | Up / Down, Enter or click: set the job the compass follows *(kept)* |

## 11. Products (6)

| Product | M1? | Blurb (inventory and tooltip, under 80 characters) |
|---|---|---|
| **Street Cut** | M1 | Cheap, easy, everywhere. Sells to anyone who's thirsty and not picky. |
| **Beach Powder** | M1 | Bayview's house special. Smooth, popular, a little fancy. |
| **Rock** | L | Fast little sales at a low price. Cops love it. You won't. |
| **Fishscale** | L | Sparkly top shelf for picky people with boats. |
| **Glacier** | L | Your own brand. Cold, clean, and it has your name on it. |
| **Blue Peak** | L | Rare party stuff for casino whales and penthouse nights. |

Packaging line: `ui.can.hint`: "Every can looks like Snowcap. Only you know which ones aren't."

## Kept from the code
"Paperwork gets lost sometimes." · "Hey! You! Stop right there!" · "Hands where I can see them. Searching..." · "Just Snowcap, officer." · "You lost them." · "Forget it. Found someone else." · "Closed. Come back at eight." · "Every six-pack has a secret." · "Raid at the {stash}: nothing but soda. Embarrassing for them." (L). Lines dropped: the 7-day debt texts from Vince and the "strike X/3" notes, because the M1 vision removes both systems.

## Open questions
1. Is "Sunny" OK as Dex's nickname for the unnamed player, or does the player get a name?
2. Is "Lefty" OK as the gun dealer, or should the job go to an existing character?
3. Does M1 trust have tiers? Lines `*.trustUp` assume at least one.

## Depends on
game-designer (prices, front cost, trust tiers, Known duration, haggle rules) · narrative-director (Dex arc canon, nickname) · ui-ux (character limits for the HUD and phone) · gameplay programmer (string table and id lookup).
