# Studio status

Branch: `feat/empire-m1` (from `unity-6.6`, Unity 6000.6.12f1). Phase: **M1 code complete; waiting on James's Unity playtest** (2026-12-09).

- James said "go" on 2026-12-08. Waves 2 and 3 are done in code: task-by-task end states are in `docs/studio/STATUS_M1.md`, and what each of the 49 agents delivered is in `docs/studio/ROSTER_M1.md`.
- Code gates passed on `cd126a5`: `tests/run.cmd` (1636 passed, 0 failed) and `tests/shadow-compile.cmd` (PASS). QA code-gate sign-off: `docs/studio/wave3/M1-27-signoff.md`. Technical sign-off, with conditions: `docs/studio/wave2/TD_SIGNOFF.md`.
- What M1 still needs: James plays it in Unity with `docs/PLAYTEST_M1.md` (TD checks J1-J4: packages resolve with a clean Console, boot to beat 17 on the new HUD, Profiler on the GTX 1660, EditMode tests). Next milestone proposal: `docs/studio/M2_RECOMMENDATION.md`.

The table below is the Wave 1 record (design and audit docs).
Agents run as general-purpose subagents that adopt `C:/Dev/game-studios/.claude/agents/<role>.md`. Shared brief: `docs/studio/wave1/BRIEF.md`. Output: `docs/studio/wave1/<role>.md`.
States: waiting / working / done / blocked. Token counts are listed only where the tool reports them.

| # | Agent | Wave 1 task | State |
|---|---|---|---|
| 1 | creative-director | Vision guard: pillars, tone rules, identity do/don't, M1 experience goals | done (102,660 tokens) |
| 2 | technical-director | Architecture direction, risk register, Sim/ vs Unity split, file boundaries | done (132,159 tokens) |
| 3 | game-designer | Core loop per stage, star system, raid-and-relocate loop, M1 minute-by-minute | done (102,727 tokens) |
| 4 | systems-designer | Formulas: stars, awareness, trust, loyalty, heat, combat, with M1 numbers | done (113,058 tokens) |
| 5 | economy-designer | Prices, wages, laundering, casino odds, money in/out per stage, M1 balance | done (107,288 tokens) |
| 6 | level-designer | Bayview layout use, hiding spots, chase routes, M1 locations, later sites | done (123,550 tokens) |
| 7 | narrative-director | Dex arc, main story, acts, M1 opening beats | done (96,046 tokens) |
| 8 | world-builder | Factions, rivals, districts, Bayview PD | done (131,623 tokens) |
| 9 | writer | M1 texts, dialogue, barks, item names | done (98,670 tokens) |
| 10 | live-ops-designer | Random street events and replay variety (no monetization) | done (98,193 tokens) |
| 11 | ux-designer | First 10 minutes, phone flow, star and awareness readability | done (110,713 tokens) |
| 12 | art-director | Art-bible extensions and M1 asset specs | done (132,943 tokens) |
| 13 | technical-artist | Blender pipeline audit, M1 model build list with budgets | done (148,969 tokens) |
| 14 | unity-shader-specialist | Fight mood shift, siren lights, night, casino glow plan | done (119,485 tokens) |
| 15 | audio-director | Music and sound plan, calm to 5 stars | done (124,636 tokens) |
| 16 | sound-designer | Spec for every M1 sound event | done (119,284 tokens) |
| 17 | lead-programmer | Module interfaces, file ownership map, integration plan | done (159,444 tokens) |
| 18 | gameplay-programmer | Selling, customers, product, fists/guns: design + code plan | done (137,372 tokens) |
| 19 | ai-programmer | Police senses, search, stars, raids, civilians: plan + audit | done (111,056 tokens) |
| 20 | engine-programmer | Save/load, day cycle, loading, physics/cars plan | done (137,041 tokens) |
| 21 | ui-programmer | HUD, phone, menu logic plan | done (149,476 tokens) |
| 22 | unity-ui-specialist | UI Toolkit replacement plan for IMGUI HUD | done (136,822 tokens) |
| 23 | unity-specialist | Unity 6.6 audit: NavMesh, input, settings | done (131,425 tokens) |
| 24 | tools-programmer | Debug menu design | done (119,376 tokens) |
| 25 | prototyper | Risky-idea list and throwaway test plans (driving, raid defense, stars) | done (111,163 tokens) |
| 26 | devops-engineer | Test runner without Unity, CI checks, csproj gitignore exception | done (83,407 tokens) |
| 27 | unity-dots-specialist | Crowd/traffic cost; is plain C# enough | done (142,697 tokens) |
| 28 | unity-addressables-specialist | Asset loading and memory plan beyond Resources/ | done (111,672 tokens) |
| 29 | network-programmer | Co-op-ready state rules (no networking built) | done (128,640 tokens) |
| 30 | qa-lead | Test plan, severity rules, M1 pass/fail | done (131,113 tokens) |
| 31 | qa-tester | Test cases and edge cases for M1, audit current bugs | done (176,211 tokens) |
| 32 | performance-analyst | Per-frame allocations, NPC cost, triangle budget audit | done (163,143 tokens) |
| 33 | security-engineer | Save corruption, money and dupe exploit audit + plan | done (122,926 tokens) |
| 34 | accessibility-specialist | Remapping, text size, colorblind stars, subtitles | done (126,048 tokens) |
| 35 | analytics-engineer | Local balance logs and 1,000-run sim design | done (109,830 tokens) |
| 36 | release-manager | Build checklist and versioning | done (96,271 tokens) |
| 37 | community-manager | Plain-English "what's new" template and M1 pitch | done (114,302 tokens) |
| 38 | localization-lead | Text-out-of-code plan and string audit | done (121,718 tokens) |
| 39 | godot-specialist | Bug hunt: game state and day flow | done (152,111 tokens) |
| 40 | godot-csharp-specialist | Bug hunt: C# errors, nulls, lifetimes | done (227,420 tokens) |
| 41 | godot-gdscript-specialist | Bug hunt: orders, customers, jobs | done (125,337 tokens) |
| 42 | godot-gdextension-specialist | Bug hunt: physics, collision, movement | done (205,561 tokens) |
| 43 | godot-shader-specialist | Bug hunt: materials, lighting, visual glitches | done (194,672 tokens) |
| 44 | unreal-specialist | Bug hunt: police and raid logic | done (117,923 tokens) |
| 45 | ue-blueprint-specialist | Bug hunt: interactions and dead ends | done (162,690 tokens) |
| 46 | ue-gas-specialist | Bug hunt: weapons, damage, health | done (148,249 tokens) |
| 47 | ue-replication-specialist | Bug hunt: state that breaks saves or co-op | done (148,820 tokens) |
| 48 | ue-umg-specialist | Bug hunt: HUD, phone, menus | done (148,874 tokens) |
| 49 | producer | Merge all into GAME_PLAN, ROADMAP, ARCHITECTURE, BUGS | done (145,888 tokens) |
