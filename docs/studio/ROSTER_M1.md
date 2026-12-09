# M1 roster: all 49 agents (producer, 2026-12-09)

One row per role file in `C:/Dev/game-studios/.claude/agents/`. **Wave 1** = the design and audit pass; every role except producer wrote `docs/studio/wave1/<role>.md`, and producer merged them into GAME_PLAN, ROADMAP, ARCHITECTURE and BUGS in `41ea562`. **Waves 2-3** = the M1 build on `feat/empire-m1` (task states in `STATUS_M1.md`). Commits are from `git log main..HEAD`.

"Not used in M1 build" means the role did Wave 1 only. The 10 Godot / Unreal roles were run as bug hunters on today's code in Wave 1, because SNOW is a Unity project; their findings live on as bug ids in `docs/BUGS.md`.

| # | Role | Wave 1 | Waves 2-3 delivered |
|---|---|---|---|
| 1 | accessibility-specialist | remapping, text size, colorblind stars, subtitles | Reviewed M1-17 views (`wave3/M1-17.md`, 21208d7, PASS d13ed6f) and M1-18 input + settings (`wave3/M1-18.md`, FAIL fdaf768, led to SettingsView) |
| 2 | ai-programmer | police senses, search, stars, raids, civilians | Built M1-06 street deals (398f64c, b9429b8), M1-08 perception (bde890c, eba397f), M1-09 escape + Known (fe7afa5), M1-10 cop brain (c42dee2, c14cdbe), adapter spec `wave3/M1-10-adapter.md`. Reviewed W2-07 (885e316) and M1-11 |
| 3 | analytics-engineer | local balance logs, 1,000-run sim design | Reviewed M1-22 street events (`wave3/M1-22.md`, 43f23d3); co-owned the M1-24 balance runner (fd2a939) |
| 4 | art-director | art-bible extensions, M1 asset specs | Reviewed M1-20 part 1 (`wave3/M1-20.md`, dda9f6c) and part 2 (`wave3/M1-20-part2.md`, f662305) |
| 5 | audio-director | music and sound plan | Reviewed M1-19 part 1 (`wave3/M1-19.md`, 2fe4c98) and part 2 (5906f5d) |
| 6 | community-manager | "what's new" template, M1 pitch | Not used in M1 build: nothing public ships at M1; release notes were release-manager's task |
| 7 | creative-director | vision guard, pillars, tone (`wave1/VISION.md`) | Not used in M1 build: pillars and tone rules in GAME_PLAN §1 were the bar reviewers checked against; no new vision call was needed |
| 8 | devops-engineer | test runner without Unity, CI checks | Built W2-01 test harness + shadow compile (79304cf) and the asmdef parity check (36abdb4). M1-25 build script cut (needs Unity batch) |
| 9 | economy-designer | prices, wages, laundering, M1 balance | Reviewed M1-02 (7324e33) and M1-13 (`wave3/M1-13.md`). Owned M1-24: 16,000 runs, trust and payback tuning (5e849d0, 78d6c6d, d840673, cd126a5; `wave3/M1-24-balance.md`) |
| 10 | engine-programmer | save/load, day cycle, physics plan | Reviewed W2-03 (8f57b0d). Built W2-11 SaveStore (16c1bf6), M1-11 navigation (6d66161, 3ae6e6d), M1-15 save/load (0ac5539, 1aac32e, e491a93), M1-26 H2 effect pool (a945e33, `wave3/M1-26-pool-callsites.md`) |
| 11 | game-designer | core loop per stage, M1 minute-by-minute | Not used in M1 build: the loop was settled in GAME_PLAN; tuning went to systems- and economy-designer |
| 12 | gameplay-programmer | selling, customers, fists/guns plan | Built M1-02 (6defdaf), M1-03 Dex (f3759c9), M1-04 opening (894c4b8), M1-07 regulars (6384d06), M1-12 combat (9e13da5), M1-13 day flow (ca3e341), M1Run (ed1a6cf), Sim legacy removal (6f3b7f9, 670b063), wiring fixes (2670a69, 56a37ea). Reviewed W2-04 (1c9293c) |
| 13 | godot-csharp-specialist | bug hunt: C# errors, nulls, lifetimes | Not used in M1 build: Godot role, Unity project; bugs fed `BUGS.md` |
| 14 | godot-gdextension-specialist | bug hunt: physics, collision, movement | Not used in M1 build: Godot role; bugs fed `BUGS.md` |
| 15 | godot-gdscript-specialist | bug hunt: orders, customers, jobs | Not used in M1 build: Godot role; bugs fed `BUGS.md` |
| 16 | godot-shader-specialist | bug hunt: materials, lighting | Not used in M1 build: Godot role; bugs fed `BUGS.md` |
| 17 | godot-specialist | bug hunt: game state, day flow | Not used in M1 build: Godot role; bugs fed `BUGS.md` |
| 18 | lead-programmer | module interfaces, ownership map | Built W2-02/W2-12 (e68d044), W2-03 Sim core (a2399be, a8513dc), ports W2-04..08 (718d5c3, a97f849, 6fec0bf, 91e0c75, 0b27a68), W2-11 save skeleton (16c1bf6). Reviewed W2-09 (1af7fda) and the M1 wiring (edc40ff). TD C4 owners (1f1db45) |
| 19 | level-designer | Bayview layout, hiding spots, chase routes | Not used in M1 build: M1 uses the existing town; its hiding-spot and zone notes fed M1-01 data and M1-20 Room 7 |
| 20 | live-ops-designer | random street events | Built M1-22 street event director + 5 events (03c5d40, f6e4a96) |
| 21 | localization-lead | text-out-of-code plan | Built M1-05 Loc (adaece7) and Loc lint with ratchets (23860d5, `wave3/M1-05-lint.md`) |
| 22 | narrative-director | Dex arc, acts, opening beats | Reviewed M1-05 strings (6ff2270, `wave3/M1-05.md`), M1-04 opening and M1 text (bd8597f, `wave3/M1-04.md`, `wave3/M1-05-review.md`) |
| 23 | network-programmer | co-op-ready state rules | Not used in M1 build: no networking planned; its state rules (ids not refs, no statics) are in ARCHITECTURE and were checked by TD |
| 24 | performance-analyst | allocations, NPC cost, tri budget audit | Wrote M1-26 perf report (a48598b, `wave3/M1-26-perf.md`): Sim measured, H1-H3 routed |
| 25 | producer | merged Wave 1 into plan docs (41ea562) | Status tables (c205621, 25eb871), M1-24 and M1-27 reviewer, this roster, `STATUS_M1.md` end states, `M2_RECOMMENDATION.md` |
| 26 | prototyper | risky-idea list, throwaway tests | Built M1-14 EscapeLab headless (a2ca68d, a86421a, `wave3/M1-14-escapelab.md`); Unity scene cut |
| 27 | qa-lead | test plan, severity rules | Reviewed M1-01 (96ce53d), W2-06 (398f64c), M1-08 (1690bf2), M1-09/M1-10/M1-11 (eaf93bd). Bug triage (b38ac52), M1-27 code-gate sign-off + `docs/PLAYTEST_M1.md` (ac0d5d2) |
| 28 | qa-tester | M1 test cases, bug audit | Reviewed W2-05 (010e1f3), W2-08 (f85ee97), M1-07 (1449b95), M1-03 (dd36acd), M1-12 and M1-23 (2d8fdd6) |
| 29 | release-manager | build checklist, versioning | Built M1-25 CHANGELOG, README, bundle 0.1.0 (db3edd5); `GameVersion.cs` cut |
| 30 | security-engineer | save corruption and dupe audit | Reviewed W2-11 + M1-15 save/load (74bcd53, `wave3/M1-15.md`; conditional PASS, fixes in 1aac32e) |
| 31 | sound-designer | spec for every M1 sound | Built M1-19 Sfx + code music (f948256), code mixer (974d133, 3450a94), Sim event bridge + captions (399bb57); call-site notes `wave3/M1-19-callsites.md`, `M1-19-captions.md`. Six call sites left unwired |
| 32 | systems-designer | formulas: stars, awareness, trust, heat | Built M1-01 data (299b414, `wave3/data-schema.md`). Reviewed M1-06 and M1-14 (f8084e9), data rulings (f27a2f0) |
| 33 | technical-artist | Blender pipeline audit, M1 model list | Built M1-20 parts 1-2 (cd12053, dd08f63, 832060b, f3e1310), M1-26 H1 batching (ae03ad3). Reviewed M1-21 (`wave3/M1-21.md`) |
| 34 | technical-director | architecture, risk register | Reviewed W2-01/W2-02 (37325c4). M1 technical sign-off with conditions (a003c5a, `wave2/TD_SIGNOFF.md`) |
| 35 | tools-programmer | debug menu design | Built M1-23 F1 dev panel + dev commands (c2e80f3, 0e22160) |
| 36 | ue-blueprint-specialist | bug hunt: interactions, dead ends | Not used in M1 build: Unreal role; bugs fed `BUGS.md` |
| 37 | ue-gas-specialist | bug hunt: weapons, damage, health | Not used in M1 build: Unreal role; bugs fed `BUGS.md` |
| 38 | ue-replication-specialist | bug hunt: save/co-op state | Not used in M1 build: Unreal role; bugs fed `BUGS.md` |
| 39 | ue-umg-specialist | bug hunt: HUD, phone, menus | Not used in M1 build: Unreal role; bugs fed `BUGS.md` |
| 40 | ui-programmer | HUD, phone, menu logic | Built M1-16 UI models (037a2ca, 9d78d08, ad63d6f, 59a7aa4); HUD literals to ids (`wave3/M1-05-ids-ui.md`) |
| 41 | unity-addressables-specialist | asset loading beyond Resources/ | Not used in M1 build: M1 assets fit in `Resources/`; revisit when content grows (M3+) |
| 42 | unity-dots-specialist | crowd/traffic cost | Not used in M1 build: its answer was plain C# is enough at M1 counts (9 cops, 16 peds); M1-26 confirmed the Sim costs ~0.005 ms per frame |
| 43 | unity-shader-specialist | fight mood, sirens, night plan | Built M1-21 mood director, volumes, pooled siren light (3c312f2, ec86e27, dfc9005, 000168f) |
| 44 | unity-specialist | Unity 6.6 audit: NavMesh, input | Built W2-09 SnowGame split (556dcf1, 43d51cb), W2-10 Input System (61b16c5, b31ab97), M1-18 settings (ed1a6cf), Game-side M1 wiring and legacy removal (978a505, 2695982, 93421e8, 3d89869, e243ddd, f780b95, 0bd079f) |
| 45 | unity-ui-specialist | UI Toolkit replacement plan | Built M1-17 UI Toolkit views (26bd271, 0da900b, 2165402, 606d6d7, 07de411, 7d1c27a) and SettingsView (e491a93) |
| 46 | unreal-specialist | bug hunt: police and raid logic | Not used in M1 build: Unreal role; bugs fed `BUGS.md` |
| 47 | ux-designer | first 10 minutes, phone flow | Reviewed M1-16 UI models (5c941ac, `wave3/M1-16.md`) |
| 48 | world-builder | factions, rivals, districts | Not used in M1 build: M1 has one district and no rivals; its work is M2-M3 setting |
| 49 | writer | M1 texts, dialogue, barks | Built M1-05 en.json (28cabce, 73c57a5, 777e130, 5652e0f, cadbf74, a0df829, f487f8a, f69c086, fa7aea6, 2abe057, 0f046a0, 44137a3, 540b79a) and legacy string cleanup (79faacc, bc7d70e); `wave3/strings-index.md` |

**Count:** 31 roles built or reviewed in Waves 2-3; 18 did Wave 1 only (10 Godot/Unreal bug hunters, plus community-manager, creative-director, game-designer, level-designer, network-programmer, unity-addressables-specialist, unity-dots-specialist, world-builder). Attribution comes from the task tables and review docs; commits carry no author role, so a few wiring commits shared by two roles may be listed under one.
