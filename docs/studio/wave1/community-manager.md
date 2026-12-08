# community-manager — Wave 1

**Summary**
1. A reusable "What's new" note for James after each milestone: 5 short sections, written in player terms, with no file names or code words. Claims are limited to what has been played or tested.
2. A one-screen draft of "What's coming in Milestone 1" that walks through the first 30-45 minutes. James can check it against the plan as a player would.
3. The plans disagree on 7 player-visible facts (how much Dex fronts, which three regulars, the pistol's price and where you buy it, and others). There are also 6 spots that would confuse a player or read as Schedule I or GTA. Both lists are in section 3.

---

## 1. Template: "What's new in Milestone N"

Rules for whoever fills it in:
- One screen, about 250-400 words. Write "you", in the present tense, and describe what happens on screen.
- No file names, function names, ticket IDs or engine words. Write "cops lose you faster in alleys", not "loseSecs x1.5".
- Only list what someone has actually played or QA has confirmed. Anything that wasn't checked in Unity goes under Known issues as "not yet tested" or is left out. It never gets a softer, vaguer line in "What you can do now".
- Use numbers when they help ("the pistol costs $400"). Leave out formulas.

```markdown
# What's new: Milestone N, "<name>"
<one line: the feeling of this milestone, e.g. "You're not a crook any more, you're a corner.">

## What you can do now
- <new action, as a verb> — <one line on why it's fun or tense>
- (3-6 bullets, the biggest first)

## What changed
- <old behaviour> → <new behaviour> (give before/after numbers if it's a balance change)
- Removed: <anything taken out, and why in one clause>

## Try this first
1. <a 5-minute path that shows off the best new thing>
2. <a second thing to poke at>
3. <one thing to deliberately break: "get 2 stars, then hide in the laundromat">

## Known issues
- <what you'll see> — <workaround, if any> — <fixed in: next patch / Milestone N+1 / not planned>
- Not yet tested: <features built but not checked in a real play session>

## What's next
- Milestone N+1, "<name>": <2-3 bullets, in player terms, with no dates unless the producer approved them>

<Save note: "Your Milestone N-1 save does / does not carry over.">
```

---

## 2. Draft: "What's coming in Milestone 1: Fists and $200"

*A plan, not a build. Nothing here has been played yet. Items marked [?] are still undecided between teams (see section 3).*

**You start with your fists, $200 and a best friend with a bad idea.**

**The first minute.** Press New Game and you're already standing in your motel room. No intro, no controls screen. Your phone buzzes. It's Dex: come outside. He's leaning on the Snowcap machine with a six-pack. The bottom of every can isn't soda. He fronts you the bag; you owe him [$150 or $300 ?].

**Minutes 1-5: your first sales.** Dex points out a buyer and you make your first sale. A short panel pops up while the world keeps moving: pick the product, set a price, make the offer. The next buyer haggles. Start high, because you can't go up.

**Minutes 5-15: the street bites back.** Not every stranger is a buyer. Watch for the tells. A guy counting coins will haggle hard. Someone with hands in their pockets and a nervous look might grab a pack and run (chase him, punch him). Someone with their phone already out might call it in. Then a cop walks by. An eye appears over his head and starts filling, with a short reason underneath ("Product in hand"). Put it away and he loses interest.

**Your first chase.** Get seen dealing and you're wanted: 1 star. Break line of sight, duck into an alley or the laundromat, and watch the "hide" ring fill. The cops search the last place they saw you. Stay out of sight and the star drops. Then the twist: for a few minutes you're **Known**. Cops recognize you faster and from farther away. Wait it out, or pay Officer Pike to make your file disappear.

**Minutes 15-30: regulars.** Pay Dex back. Dex then gives you a contact, and your first regular texts a real order: what they want, how good it has to be, and when. Deliver on time and they trust you more, so you get bigger orders and referrals. Let them down and they drift off, or worse. By now you have three regulars, [Brenda, Skater Jo, plus one of Dr. Feld / Old Walt ?], and a second, pricier product, **Beach Powder**, for pickier buyers.

**Minutes 30-40: a gun, and a squeeze.** Dex says it's time you carried something. There's a back room [behind Pixel Arcade ?] where a pistol costs [$400 or $600 ?]. Having one makes buyers less likely to rob you. Pulling it near a cop jumps you to 3 stars and armed police. Meanwhile two regulars want deliveries at overlapping times, so you have to choose.

**Around minute 38: the Corner.** Dex: "You've got more orders than you can carry." Autosave. Stage 2 starts in Milestone 2.

**Getting caught** costs the product and some of the cash you're carrying, plus a few hours of game time. It never costs your save, your stash or your banked money. There is no game over.

**Saving:** Save from the phone or the pause menu whenever you have no stars. The game also autosaves when you pay Dex, buy the pistol, sleep, and finish an order.

**James's checklist (the vision's done-test):** new game → meet Dex → sell the first bag → build trust with a regular → get chased → hide → lose the stars → get recognized faster → buy the pistol → save, quit, reload, continue.

---

## 3. Flags for James

### A. The plans disagree on things a player will see (decide one each)

| # | Topic | game-designer | narrative-director / writer | economy-designer | ux-designer |
|---|---|---|---|---|---|
| 1 | Dex's front | 6 packs, owe **$300** | owe **$150** | 1 bag, owe **$150**, due day 2 | "$X" |
| 2 | 3 regulars | Jo, Brenda, **Old Walt** | Brenda, Jo, **Dr. Feld** | Lil Tony, Brenda, **Gus** | Brenda first |
| 3 | What Brenda buys | Beach Powder | Street Cut, lunch rush (narr.) | Beach Powder, evenings | — |
| 4 | Pistol | **$600**, behind the **pawn shop**, ~min 30 | behind **Pixel Arcade** ("Lefty") | **$400**, after repaying Dex and 8 sales | — |
| 5 | When you pay Dex back | min 18 | min 12 | min 12 | min 9:30 |
| 6 | Who sells Beach Powder | Marco, at min 18 | Dex (Marco not met until stage 2) | open question | — |
| 7 | Player's name | — | silent, "Ace" | "Sunny" (writer) | — |

Also: getting caught means waking up 8 hours later (game-designer) or about 3 hours in holding (economy-designer). And the clean/dirty money split shows up in the economy plan but is hidden from the M1 HUD (UX). A player in M1 should never have to think about two kinds of money.

### B. Will confuse a player
- **Two kinds of "cut".** "Street Cut" is a product name, and "cut level" is also a quality setting. "A Street Cut at cut 2" is going to confuse people. Rename one of them.
- **Three overlapping meters.** Every cop's eye, your stars, and the Known badge all show at once. That's fine if each looks clearly different, but needs a playtest.
- **Two dials on one pack.** "Mix" (how many real cans) and "cut" (quality) both change price and risk. That's too much for the first 30 minutes. Suggest only mix in M1, or show cut only when a picky regular asks for it.
- **Trust scale:** 0-5 pips (game-designer, UX) vs 0-100 (economy, systems). Show pips to the player whatever the math uses underneath.

### C. Reads as a copy of another game
- **Five-pointed wanted stars**, the HUD label "Wanted ★" (writer) and 5-point star art (art-director) all read as GTA. The creative director recommends snowflake or siren pips. Pick one before the HUD art is made.
- **Waking in a motel room** echoes Schedule I's opening. The creative director suggests the Seashell Inn above the depot, or a room behind a surf shop.
- **Mixing ingredients to make a better product** is Schedule I's signature. Keep "mix" about hiding product among real cans, never about combining effects.
- **Product names "Rock" and "Fishscale"** (M2) are real slang. They're not in M1, but the renames (Slush, Powder Day...) would change every M1 text too. Decide now.

## Open questions
1. Which version of each row in table A wins? The M1 note can't be final until that's settled.
2. Should the "What's new" note also go into the repo as a player-facing changelog, or stay for James only?
3. Stars or pips?

## Depends on
game-designer, narrative-director, economy-designer (table A), creative-director (renames, pips, motel), ux-designer (meter clarity), qa-lead (what's actually confirmed before each "What's new" goes out).
