# ux-designer — Wave 1

**Summary**
1. M1 teaches by doing: a 10-minute opening run by Dex's texts and world prompts. The longest on-screen text is one line. No controls wall and no tutorial screens.
2. Police readability uses three layers. An eye icon over each cop shows who sees you. A short reason chip says why. Stars with a "hide" ring show how to escape. A "Known" badge covers the lingering awareness after you lose them.
3. The phone becomes a 5-app home screen (Texts, Map, Contacts, Stash, Settings/Save). The street sale becomes an in-world haggle panel: the clock keeps running and cops can still see you. The pause menu gains Save and Load.

All of this is M1 unless marked **[Later]**. Everything here needs a Unity test.

---

## 1. First 10 minutes (teach by doing)

The rule is one new verb per beat. Each verb is prompted by a person or object in the world, never by a menu. The prompt shows once with a key glyph, then fades after the player does the action twice.

| Time | Beat | The player does | Taught by | What's on screen |
|---|---|---|---|---|
| 0:00 | Press Start → motel room, morning. No intro screen | Looks around | Mouse movement | Only "Move [WASD]" at the bottom; it fades after 3 m of walking |
| 0:15 | Phone buzzes (sound and a small badge) | Opens the phone | Dex: "u up? come outside" | "[Tab] Phone", shown once |
| 0:40 | Dex waits outside, marked on the compass | Walks there, talks | Gold compass marker | "[E] Talk" |
| 1:00 | Dex fronts the first bag (a few Street Cut six-packs) and says you owe him | Takes the bag | 2 lines of dialogue, skippable | Debt chip "Owe Dex $X" in the Stash app |
| 1:30 | Dex points at a customer: "that one, go" | First sale with fixed price, no haggle | Customer has a "?" bubble | Sale panel, Offer only |
| 2:30 | 2nd customer: Dex texts "don't take the first number" | First haggle | Customer counters | Sale panel with price adjust |
| 4:00 | A cop walks past while you hold a pack in hand | Learns the eye icon and the hotbar hide | Eye fills yellow, chip says "Product in hand" | Hint: "Put it away [1-5]", shown once |
| 5:00 | 3rd customer at a spot near a cop (scripted fairness: the cop faces away, then turns) | Chooses to sell or wait | The eye icon is the lesson | Nothing new; tension only |
| 6:00 | Customer #4 is a nervous one (rob tell) | Reads the tell, declines, or gets robbed and punches | Rob tell plus "[LMB] Punch" | Fists are already equipped; no slot hunting |
| 7:00 | If the player punched or got seen: 1 star. Otherwise Dex sets up a guaranteed sighting | Runs, breaks line of sight, hides | "Hide" ring fills | Stars, last-known ghost marker |
| 8:30 | Stars drop, "Known" badge appears | Notices a cop clocking them faster | Eye fills visibly faster | "Known" badge with fade bar |
| 9:30 | Pay Dex back at his corner | Closes the loop | Dex: "you're a natural. Brenda wants a regular" | Contacts app gets its first trusted customer; autosave toast |

Failure states never stop the flow. A robbed or busted player loses the bag, and Dex fronts a smaller one with a sarcastic text.

**Remove** the title-screen controls list (`SnowGame.Hud.cs:340-346`). It is the wall of text the vision bans. The controls move to Settings > Controls.

## 2. HUD layout (M1)

```
+------------------------------------------------------------------------+
| [***]  KNOWN ▮▮▮▯ 2:10      [ W . . N . . E  ◆Dex 42 m ]               |
| reason chip: "Seen dealing"   job line under compass        notes  ▸  |
|                                                              notes  ▸  |
|  ◀ off-screen                                                          |
|    watcher arc                      +                                  |
|                                  [E] Talk                              |
|                                                                        |
|                                                                        |
| ♥▬▬▬▬▬▬▬▬▬▬     [1 Fists][2 Bag][3 Pack][4 --][5 Cash]   [📱 2]  $214  |
+------------------------------------------------------------------------+
```

| Element | Always / contextual | Rule |
|---|---|---|
| Crosshair dot | Always (hidden while the phone is up) | Keep the current spread-gap logic |
| Compass + active job | Always | Keep it; add cop markers only for cops who **see or search** you |
| Health bar | Contextual: shows when hurt, or for 4 s after a change | Today it is always on; fade it out at full health |
| Hotbar | Always, dims to 40% after 5 s idle | Slot 1 = fists; the pistol joins later |
| Cash | Always, bottom right | One number only. M1 has dirty cash only; clean cash is **[Later]** with laundering |
| Phone badge | When anything is unread | Keep |
| Stars | Only when ≥ 1 star | Top left, 3 slots in M1 (5 in M2) |
| Known badge | Only while you are known | Under the stars |
| Reason chip | Only while a cop's eye is filling | Short phrase, 3 s linger |
| Interact prompt | Contextual | Keep |
| Notes feed | Contextual, max 3 on screen | Keep |

## 3. Who sees me, why, how to escape

Recommendation: **eye icons, reason chips and edge arcs**. No world vision cones.

Vision cones in first person are hard to read. Cones drawn on the ground get clutter and occlusion problems, and they make the cops feel like a stealth game. Eye icons sit on the threat itself, which follows Fitts's Law and spatial mapping.

| State | Icon over the cop's head (world-space, scales with distance, min 18 px) | Screen | Audio |
|---|---|---|---|
| Patrol, doesn't see you | None (shown only in a "show all" accessibility toggle) | – | – |
| Sees you, not suspicious | Faint white open eye | – | – |
| Noticing (suspicion building) | Eye **fills** yellow bottom-up = that cop's meter | Reason chip; edge arc if off-screen | Rising tick |
| Search (wants to stop you) | Yellow "!" | "Stop right there" note | Whistle |
| Chasing (stars) | Red "!" with a pulse; shape differs from the yellow one | Stars flash | Siren beat (keep) |
| Lost you, searching | Grey "?" over the cop and a **ghost marker** at your last known position | Stars grey with a "Hide" ring filling | Siren slows |

- **Per-cop meters** replace the hidden global `susp` (`SnowGame.Play.cs:335`), so the player knows *which* cop to avoid. The global value can stay underneath for the sim; the HUD shows the highest cop's fill. Needs game-designer and ai-programmer sign-off.
- **Reason chips** use the vision's list: "Product in hand", "Gun out", "Running", "Seen dealing", "Trespassing". Several causes show as several chips, at most 2.
- **Escape is shown, not told.** Breaking line of sight turns the stars grey and starts the ring (`loseSecs`). Seen again → the ring resets, with a visible snap back. Hiding spots (alleys, interiors) speed up the ring by 1.5x. A small "Hidden" glyph confirms you are in one.
- **Known (lingering awareness)** is an eye-with-clock badge plus a bar showing the time left. While Known, cop eyes fill visibly faster, and they notice you from farther away (the icon appears sooner). The phone Stash/Status page lists ways to clear it: wait, **[Later]** change clothes, bribe Pike.
- None of this relies on colour alone: each state is a different shape (eye, filled eye, "!", pulsing "!", "?").

## 4. Phone

`Tab` toggles it and `Esc` closes it. The world keeps running. Walking speed drops to 60% and you cannot sprint, which is the cost of looking at the phone. A slightly bigger phone frame is fine at 1280x720.

```
 ┌───────────────┐    Home: 2x3 icon grid, arrows/WASD + E, or mouse.
 │ 9:40   ▮▮  ★0 │    Back = Q or Backspace.
 │ [Texts•2][Map]│    Open the phone with an unread badge → it opens
 │ [Contacts][Stash]  straight on that thread.
 │ [Settings]     │
 └───────────────┘
```

| App | M1 content | Later |
|---|---|---|
| Texts | Threads per person (Dex, Brenda…); tap a thread to see history. Jobs that come from texts have a "Set waypoint" button | Group chats, photos |
| Map | Top-down town, your position, waypoints, Dex's corner, known stash, the gun dealer once unlocked; the active job list (replaces the old Jobs tab) | Territory, heat overlay |
| Contacts | 3 trusted customers: name, portrait, favourite product, trust bar (5 pips), "Usual: Tue/Thu evenings", Call/Text to take an order | Crew, suppliers, referrals |
| Stash | What you carry vs the motel stash, debt to Dex, stars/Known status and how to clear Known | Properties, heat per site |
| Settings/Save | Save (disabled with the reason "Can't save while wanted" when stars > 0), Load, audio, controls, accessibility | Cloud slots |

## 5. Street sale

A customer with a "?" bubble walks up, or you press `[E]` on one. A compact panel slides up in the lower third, and the world stays visible so you can watch cops during the deal.

```
 ┌ Skater kid ─ mood ●●○ ─ patience ▮▮▮▯ ────────────┐
 │ Tells: 👟 cheap shoes (budget low)  👀 jittery      │
 │ Product  ◀ Street Cut ▶   Qty ◀ 1 ▶                 │
 │ Price    ◀ $40 ▶   ( usual $30-45 )                 │
 │ [E] Offer   [Q] Walk away          ⚠ cop eye if any │
 └─────────────────────────────────────────────────────┘
```

- **Read:** 2 visible tells per customer, drawn from outfit (budget tier), body language (jittery = rob risk, glances at the phone = snitch risk), and greeting line (picky = quality). Tells show as icon plus short label, and the panel names them so players learn them.
- **Offer:** A/D changes price in $5 steps, W/S changes product, and E makes the offer. The "usual" range shows after your 3rd sale of that product (you learn the market).
- **Haggle:** the customer accepts, counters (a speech bubble with a number), or walks. Each counter costs one patience pip, and there are 3 pips. Push past the top and they walk; their mood face shows the risk before you press.
- **Outcomes** each get a distinct sound and animation: cash pop (accept), shrug (walk), shove + "[LMB] Punch / run" (rob), phone-to-ear + reason chip "Called it in" (snitch → cop eye spawns at the nearest patrol).
- A cop eye filling during the sale shows a ⚠ in the panel. Finishing the deal while seen still adds "Seen dealing".

## 6. Menus

| Main menu | Pause (Esc / P) |
|---|---|
| **Continue** (latest save, with a thumbnail and play-time line) | Resume |
| New Game → into the motel in < 5 s, which meets the 60 s rule | Save (same rule as the phone) |
| Load (3 manual slots + 1 autosave) | Load |
| Settings | Settings |
| Quit | Quit to menu (warns: "Last save 4 min ago") / Quit to desktop |

Autosave runs on: paying Dex, sleeping at the motel, finishing a trusted order, and buying the pistol, but never while wanted. A small "Saved" disc icon shows in the corner for 2 s.

## 7. Current IMGUI HUD (`SnowGame.Hud.cs`): keep / change / cut

| Keep | Change | Cut |
|---|---|---|
| Spread-aware crosshair and hit markers (111-138): good feel | Compass: show cops only when they see you (160 already filters hostile/search; add "noticing") | Day counter, debt, strikes, 7-day summary screen (285-308, 350-368) |
| Compass with job distance line (140-164) | Health: fade out at full health (210-218) | Title control list and Vince deadline line (340-346) |
| Hotbar with numbers and counts (174-193) | Phone: tab row → home grid; 4 apps → 5 | "WANTED" text (102) → stars |
| Notes feed (220-230), capped at 3 | Search banner (103): move it off centre, above the hotbar, so it doesn't block the view | Bribe line in the Heat tab (308) moves to Pike's contact card |
| Phone raise animation and hand (232-241) | Prompts: use key glyphs, not "[E]" text | Clean/dirty split on the HUD (M1 has dirty only) |
| Intensity vignette and siren beat (85-91): good tension | Pause: a real menu (26) | |
| 1280x720 virtual canvas scaling (20-21): fine while it stays IMGUI | | |

**Issues found**

| ID | Severity | File:line | Steps | Impact | Suggested fix |
|---|---|---|---|---|---|
| UX-01 | Medium | SnowGame.Hud.cs:159 | Look at the compass with orders open | Order markers are `(1,0.44,0.66)`, a hue of about 330°, which is reserved for contraband by art bible line 114 | Use gold or white for markers |
| UX-02 | Medium | SnowGame.Play.cs:120 / :229 | Open the phone, press E | E means both "next app" and "interact", which breaks the mental model | Phone: E = select, Q = back; arrows/scroll change the app |
| UX-03 | Medium | SnowGame.Hud.cs:102 | Get wanted | The only cue is red text, which depends on colour | Stars with shape states (§3) |
| UX-04 | Low | SnowGame.Hud.cs:342 | Title screen | It says "1-6: inventory", but the hotbar has 5 slots | Remove; Settings > Controls |
| UX-05 | Low | SnowGame.Hud.cs:300 | Phone Heat tab | Suspicion is global, so you can't tell which cop is the threat | Per-cop eye meters |

## 8. Accessibility (M1 minimum)
Every phone and menu action works with the keyboard only. Controller support is **[Later]**, but the layout is designed for it (grid plus back). Text is at least 14 px at 720p. There is a UI scale option (0.8-1.4x). The siren vignette flash gets a "reduce flashing" toggle. Every state has both a shape and a colour. Dialogue lines always appear as text.

## Open questions
1. May the player save anywhere at 0 stars, or only at the motel? I recommend anywhere at 0 stars, with an autosave on top.
2. Does M1 include "change clothes" to clear Known, or only time and Pike?
3. Are suspicion meters per cop (my recommendation), or does one global meter stay?

## Depends on
- game-designer: sale math, tells, patience, star triggers, Known duration.
- ai-programmer: per-cop perception state and last-known position.
- ui-programmer: whether M1 stays IMGUI or moves to UI Toolkit.
- art-director: icon set (eye states, stars, tells) and phone skin.
- narrative: Dex's text lines for the opening.
- save/load engineer: slot model and autosave hooks.
