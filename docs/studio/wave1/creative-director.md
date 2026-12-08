# creative-director — Wave 1

**Summary**
1. SNOW is a sunny crime comedy about a friendship, with soda as the cover story. It has 5 pillars: Sunny Side, Hidden in Plain Sight, People Not Numbers, Fair Heat, and New Verbs. Every department checks its work against them.
2. M1 goal: within 15 minutes James laughs, gets away with something, and trusts Dex. The first sale happens before minute 5 and the first escape before minute 15.
3. Five identity and tone risks need a decision. The biggest are real drug slang in product names ("Rock", "Fishscale"), a celebratory kill marker on cops, and a motel-room start that echoes Schedule I.

## 1. Pillars (all departments)

| # | Pillar | It means | Design test: "between X and Y we choose..." |
|---|---|---|---|
| P1 | **Sunny Side** | The joke is the contrast. Crime happens in a bright pastel postcard, and the town never turns grim. | Gritty realism vs. a specific absurd detail: **the absurd detail**. Art keeps the pastel palette even in fights (art bible section 8). Audio is surf-pop, not trap menace. Writing is deadpan, not edgy. |
| P2 | **Hidden in Plain Sight** | Snowcap Cola is the core verb. Everything you carry, store or launder has a soda alibi. | A new mechanic that ignores concealment vs. one that touches it: **the one that touches suspicion or cover**. Trunks hold six-packs, vending machines launder, and raids can find "nothing but soda". |
| P3 | **People, Not Numbers** | Every relationship in the economy has a name, a face and a memory. Dex is the heart. | A stat bar vs. a person reacting: **the person**. Trust shows in what a regular texts, not only in a meter. |
| P4 | **Fair Heat** | Police are dangerous but readable. The player always knows who sees them, why, and the way out. | Smarter cops vs. clearer cops: **clearer**. If a police reaction has no on-screen cue, cut it. |
| P5 | **New Verbs, Not Bigger Numbers** | Each stage of the climb adds a new thing to do. | A +20% upgrade vs. a new action: **the new action**. A stage that only adds bigger numbers doesn't ship. |

Anti-pillars: no grimdark, no gore, no sim spreadsheets, no grind walls, no real-world how-to, no online or real-money anything.

## 2. Tone rules

| Funny (do) | Off-limits (never) |
|---|---|
| Deadpan phone texts and petty customer quirks (Brenda only pays in coins) | Showing anyone using the product, overdosing or withdrawing, or joking about addiction as misery |
| Cops embarrassed by soda ("nothing but soda. Embarrassing for them.") | Real drug names, chemistry, quantities or prep steps, in game, code or docs |
| Pike's crooked paperwork ("Paperwork gets lost sometimes") | Minors as customers or dealers. Every customer must read as an adult (see R4) |
| Physical comedy: cartoon tumbles, chunky punches, a slapstick fall during a chase | Sexual content or violence, torture, slurs |
| Haggling banter, customer refusals and robbery attempts played as farce | Ethnic or national stereotypes for dealers, suppliers or rivals |
| Random street events: gulls, tourists, a soda-truck jam | Real police-brutality imagery (chokeholds, kneeling), or real brands and places |
| Getting busted stings (lost cash and time) and gets a wry text afterward | Rewarding violence on civilians or police with money or score |

Rule of thumb: **laugh at the characters' choices and vanities, never at suffering.** Danger stays real (P4), but the town stays sunny.

## 3. SNOW identity: do / don't

| Do | Don't |
|---|---|
| Use the Snowcap Cola cover, the hot-pink contraband cap and vending fronts as signature images | Build an ingredient-mixing effects system. That is Schedule I's signature, and our "special can" mix is about concealment, not chemistry |
| Name products after snow and weather, tied to the brand (see R1) | Use GTA-style five-pointed star HUD art, radio stations, or a satirical-ad voice |
| Make "Known" awareness (cops recognize you faster for a while) our wanted-system hook | Start in a motel after a disaster intro (too close to Schedule I, see R3) |
| Use Bayview landmarks: the boardwalk, the Snowcap depot, the docks, the pier | Copy any name, map layout, mission structure or phone UI layout from either game |
| Use chunky pastel cartoon characters, big hands, readable cops (art bible section 7) | Drift toward realistic proportions or a "gritty mode" |
| Tell the story through texts, short scenes and world events | Use long cutscenes or a cinematic heist structure |

Positioning: Schedule I is a business sim, GTA is chaos satire. SNOW is **a friendship comedy with a corner-store economy and fair cops**.

## 4. Emotional core: Dex

- **Promise:** Dex is the reason you're in, and the reason you care about staying alive.
- **Arc:**
  - S1: fronts the bag and teaches you to sell. You owe him money and gratitude.
  - S2: becomes your first crew member and hypes your wins by text.
  - S3-4: wants a bigger say. Vince starts courting him.
  - S5: **the late choice.** Dex is pinched, and Pike offers him a deal against you, or Vince offers Dex a corner of his own. The player chooses: bail him out at real cost, make him a partner, or cut him loose.
- **Rules:**
  - No surprise "best friend betrays you" twist. Any break comes from the player's choices.
  - Dex never dies for shock value.
  - He reacts to what you do: your first sale, your first bust, your first pistol.
  - At least one Dex beat every stage.
- **M1 Dex:** he is on screen in under 60 seconds. He gets 3+ texts that react to your play, and paying back the front is the first goal.

## 5. M1 experience goals: the first 15 minutes

| Minute | Moment | James should feel |
|---|---|---|
| 0-1 | Dex at the motel door with a six-pack: "Got you something." | Warmth, curiosity |
| 1-4 | Dex walks you through the first street sale (read, offer, haggle) | "I get it" with no wall of text |
| 4-7 | First solo sales. One buyer refuses and one tries to rob you (fists) | Funny and a little tense |
| 7-10 | A named regular texts a specific order and you deliver on time. Trust ticks up and they text a joke | "These people are mine" |
| 10-13 | A cop spots you dealing: 1 star, a chase, an alley | Pulse up. It's fair, you saw it coming |
| 13-15 | You hide, lose the star, and become "Known". Dex texts "you good??" You pay part of the front back | Relief, pride, loyalty |

Targets: something new, tense or funny every 2 minutes or less. First sale by 4:00, first chase by 13:00, zero menus needed before the first sale. The pistol purchase comes after this window, as the reward for paying Dex back.

## 6. "Feature passes the bar" checklist (from VISION section 3, plus pillars)

A feature ships only if every box is ticked. Otherwise it moves to a later milestone, and we say so.

- [ ] **Every 2 minutes:** in a playtest, it causes or supports a new, tense or funny moment within 2 minutes of use.
- [ ] **Feedback:** every action has a sound, an animation and a visual cue. None of the three is missing.
- [ ] **Performance:** 60 fps at 1080p on a GTX 1660-class PC, within the art-bible triangle budgets (needs Unity test).
- [ ] **No wall of text:** a new player uses it correctly from a prompt of 10 words or fewer, or from a demonstration.
- [ ] **Save-safe:** save and reload mid-feature restores it exactly, and nothing can block progress.
- [ ] **One game:** it follows `docs/art-bible.md` (palette, bevels, silhouettes, reserved colors).
- [ ] **Pillars:** it serves at least one pillar and breaks none. P4 is checked for anything involving police.
- [ ] **Tone:** it breaks nothing in the off-limits column. Production stays abstract.
- [ ] **Identity:** it copies no name, UI, mission or system signature from Schedule I or GTA.
- [ ] **Finished:** better finished and small than half-built and big.

## 7. Risks and recommendations

| ID | Risk | Recommendation |
|---|---|---|
| R1 | "Rock" and "Fishscale" are real drug slang, and "Rock" carries heavy real-world harm associations. That breaks P1 and the abstraction rule. | **Rename the whole line on the snow theme:** Street Cut → *Slush*, Beach Powder → *Powder Day*, Rock → *Hailstone*, Fishscale → *Fresh Pow*, Glacier and Blue Peak stay. The roles are unchanged. Also never say "coke" or "cocaine" in game: it's "snow" or "product". |
| R2 | Cops get the red pop-scale kill marker plus the "kill" sound (`SnowGame.Hud.cs:108-130`, `SnowGame.Feel.cs:103`). Celebrating cop kills breaks P1. | Keep the danger and the consequences (stars 3-5). Make downed cops a cartoon **KO** (dizzy stars, no red pop, no reward), and give the red "kill" treatment to nothing. Decide with game-designer and audio-director. |
| R3 | The vision's "motel room" first home echoes Schedule I's opening. | Keep the motel but make it SNOW's own: the *Seashell Inn*, above the Snowcap depot, with Dex crashing on your floor. Or swap it for a room behind a surf shop. Either way, no disaster intro. |
| R4 | "Skater Jo" can read as a teen, and Old Walt and Mrs. Pham risk "addicted grandparent" jokes. | Art and writing make Jo a clear adult (job, age cues, adult proportions). Elderly regulars are funny for their quirks (Walt haggles in coupons), never for decline. |
| R5 | The 5-star system and its icon read as GTA. | Use **snowflake or siren pips**, not stars, and lead with the "Known" mechanic as our twist. Keep the 1-5 levels. |

Smaller items, all already noted in the vision: the cop shirt color `#3b4f84` in `SnowGame.cs:148` doesn't match the bible's `#2d3e6b`. The opening lines from Vince ("uncle Ray owed us $8,000", `SnowGame.cs:131`) and the Tess tutorial must be replaced by Dex's opening.

## Open questions
1. Do we approve the R1 product renames? This affects the economy data, UI and story text.
2. Should downed cops be KO'd (my recommendation) or killed with consequences (R2)?
3. Should the first home stay a motel, and does Dex live with you?

## Depends on
narrative-director (Dex arc and texts), game-designer (opening flow and the 15-minute timing), art-director (adult reads, snowflake pips), audio-director (KO sound, surf-pop palette), ux-designer (no-wall-of-text onboarding), qa-lead (running the checklist in playtests).
