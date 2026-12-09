# M2 recommendation: "The Corner" (producer, 2026-12-09)

**What M2 is.** ROADMAP M2 (version 0.2.0) builds out stage 2 of GAME_PLAN §2: the player stops being a lone hustler and becomes a dealer with a book of regulars. The new verb is **keep appointments** (orders, schedules, standards), and the pressure is having more orders than you can carry. Exit test: the stage 2 → 3 gate is reached. Scope from ROADMAP: all 8 regulars, referrals by name, favours and side jobs, snitch stings; Marco at the docks; the two new products; the stretch station and Snowcap Gold foil (GAME_PLAN §5.4); the garage stash and rent; Dex's stage-2 choice (keep his cut or go direct) and the first Bond read; ★4-5 with flanking units and the helicopter; living-town rules; more street events; Linear colour; gamepad. Production stays abstract: stations, timers and upgrades only.

**Recommendation:** cut M2 into two halves. M2a is the corner itself (regulars, referrals, Marco, new products, garage, Dex's choice). M2b is the pressure (★4-5, helicopter, living-town rules, gamepad). The exit test needs M2a. M2b carries most of the risk and needs James in Unity most.

## Entry conditions (all before M2 work starts)
1. **James's M1 playtest passes:** `docs/PLAYTEST_M1.md`, TD checks J1-J4, and 3 clean runs to the stage-2 gate in 30-45 min. Any Critical/High it finds is fixed first.
2. **Product rename decision:** James decides the names for Rock and Fishscale (GAME_PLAN §13 Q3; recommended: rename those two). Writer, data and art all wait on it.
3. **TD C5 closed:** `LiteralRatchet` to 0 (loc-ok markers plus Town sign ids), `loc-baseline.txt` to 49, CS0618 at `Sfx.cs:858` fixed, and a decision on an analyzer or warnings-as-errors ratchet. Also close TD C3 (Bench and health writes through M1Run, dead legacy fields, IMGUI HUD removal after J2).
4. **Profiler results in hand:** James's M1-26 scenes A-C on the GTX 1660 at 1080p. These confirm the H3 cop pool works and decide whether Forward+ / GPU Resident Drawer is worth it, and how much headroom ★4-5 has.
5. **A Windows build exists** (the M1-25 cut): one build from the editor, then `tools/build.cmd` as the first devops task.

## Top risks
- **★4-5 performance and fairness.** More cops, flanks and a helicopter on top of an unmeasured frame budget. Mitigation: no ★4-5 work until the Profiler numbers are in, and keep the 7 fairness rules (GAME_PLAN §9.5) as review gates.
- **Linear colour switch.** It retunes every material, light and mood volume, and only James can judge the look. Do it first and on its own, not mid-feature.
- **Regular count x save shape.** Going from 3 to 8 regulars, plus referrals and Bond, grows the save. Every field change needs a migration test against the v1 fixture.
- **Scope creep from stage 3.** Hiring dealers belongs to M3. The stage 2 → 3 gate should only point at it.
- **Editor-bound checks.** Agents can't verify feel, look or fps. Batch each [James] check into one playtest list per wave, not one-offs.

## Suggested first wave (M2 Wave 1)
| Task | Owner | Reviewer |
|---|---|---|
| Close TD C3 + C5; build script | lead-programmer, localization-lead, devops-engineer | technical-director |
| Wire the 6 missing M1-19 sounds | unity-specialist, sound-designer | performance-analyst, audio-director |
| Linear colour switch + retune | technical-artist, unity-shader-specialist | art-director **[James]** |
| M2 data: regulars 4-8, new products (renamed), stretch and foil numbers, garage | systems-designer, economy-designer | qa-lead |
| M2 text: new regulars, Marco, Dex's choice | writer | narrative-director |
| Stage 2 → 3 gate design and the balance runner extended to M2 | game-designer, analytics-engineer | economy-designer |
