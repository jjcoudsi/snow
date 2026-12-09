# M1-05 text review (narrative-director)

File reviewed: `Assets/SNOW/Resources/Data/strings/en.json` (806 ids). It is identical from `c205621` to `74bcd53`.
Checked against: GAME_PLAN 1.2 (tone), 1.3 (identity), 4 / 4.1-4.3 (cast and beats), 7.4, 8.2 (regular personalities), BUILD_BRIEF hard rules.
Test: `OpeningReviewTests.EveryOpeningIdHasText` passes. It covers every id the opening emits, all three conversations with their choices and replies, the funeral-card prop, Vince's cameo and the M1 jobs. `RegularRefusalTextsNeedNoArgs` is `[Ignore]`d as T1 and fails without the Ignore.

## Verdict: PASS with fixes (5 required, 5 advisory)

What holds:
- **Every beat 0-17 has text**, and it matches the plan's quoted lines. Beat 0 has `prop.funeralCard.01` and beat 14 has `vince.diner.look`.
- **Tone is sunny.** The jokes come from deadpan texts, petty customers and embarrassed cops. Nothing shows use, overdose or withdrawal, and there are no minors, slurs or real brands. Cops get a cartoon KO.
- **The player stays neutral.** Dex calls the player "Sunny", Walt says "sunshine", Brenda says "hon" and Jo says "dude". Steve and Jo use "Snowcap person", not "guy". The one exception is T2.
- **Voices are consistent.** Dex writes lowercase deadpan texts and speaks warmly in sentence case, says "Sunny", and is never cruel. Tess signs every text "—T" (9 of 9) and stays dry and organised. Vince is polite and patient, with a quiet menace. Pike talks about "paperwork", calls the player "citizen" and takes clean cash only. Lefty is deadpan and says the arcade is "closed forever". Jo is breathless, writes "u", and mentions the board and the skate shop. Brenda says "hon" in 14 of 15 lines and runs on diner gossip. Walt is proud and punctual, pays in coupons, is snitchy, and keeps "a list". Steve is the friendly first buyer. The voices match GAME_PLAN 8.2.
- **No production steps.** Packing and mix lines are about concealment and value ("more special cans per pack = more money, bigger losses"), not ingredients.
- **No names or lines I recognise from other games.** "Vince", "Lefty" and "Pike" are generic. This is my judgement, not an exhaustive search.

## Required text fixes (writer; I did not edit en.json)

| id | key | Problem | Proposed wording |
|---|---|---|---|
| T1 | `walt.wrong` | `Regulars` sends `.wrong` with **no args**, for short, wrong-product and under-mix refusals alike, so the player sees "Mix {mix:int}? I asked for {min:int}." | `That is not my order. I may be old, but I can count cans.` |
| T2 | `brenda.happy.b` | "You'd make a good waitress" puts a gender on the player. | `Right on time. You'd be a natural at the diner, hon. Terrible tips, though.` |
| T3 | `dex.gate.01` | The gate fires whenever its conditions hold, at any hour and place (M1-04 F4c). "Look at this sunset" can play at 08:00. Keep the line only if F4c holds the talk until evening at the lot. | `Look at this town. Look at you.` |
| T4 | `product.rock`, `product.fishscale` | "Rock" and "Fishscale" are real street slang for drug forms (GAME_PLAN 1.2 bans real drug names). They sit in the M1 string table, although D13 says they don't appear in M1. | Neutral placeholders until James renames them: `"product.rock": "Product C"`, `"product.fishscale": "Product D"`. Also confirm that no M1 list or shop shows them. |
| T5 | `walt.meet.01`, `walt.missed`, `tess.passout` | The spelling mixes British and US forms. Bayview is US-styled, and the file already uses "favorite" (`jo.happy.a`). | civilised → `civilized`, sympathised → `sympathized`, organised → `organized` |

## Advisory

| id | key | Note | Proposed wording |
|---|---|---|---|
| T6 | `dex.intro.05` | It shares `{amount}` with `.03` but needs a different number (cash $200, not owed $150). It goes with M1-04 F5. | `You got fists and {cash:money}. I started with one fist. Long story.` |
| T7 | `hint.copEye` | Cops include Sgt. Rhonda Okafor, so "he" is wrong for some of them. | `An eye over a cop means they see you. Yellow means they're getting curious.` |
| T8 | `tess.passout` | "You passed out" can read as intoxication. | `You fell asleep on your feet. Lost {amount:money}. I'm not mad, I'm organized. —T` |
| T9 | `event.frisk.title`, `event.stop_and_frisk_corner` | This is the name of a real, contested policing practice. The plan names the event, so renaming it is a creative-director or James call. | `Pocket Check Corner` |
| T10 | `event.narc_buyer` (M2) | "Narc" comes from "narcotics". | `Undercover Buyer` |

Note: "Street Cut" and "Beach Powder" are plan-sanctioned VISION names (D13). Even so, "cut" is trade jargon, so keep it in mind when the products are renamed.
