# Milestone 1 build status

Phase: **M1 code complete; waiting on James's Unity playtest** (updated 2026-12-09 by producer). James said "go" 2026-12-08 21:50 UTC.
Brief: `docs/studio/BUILD_BRIEF.md`. Tasks: `docs/ROADMAP.md`. Who did what: `docs/studio/ROSTER_M1.md`.
End states: **done** (built, reviewed, fixes in) / **done [James]** (done in code; the done bar also needs a Unity check by James) / **cut** (moved out of M1, reason given).

Checks on `cd126a5` (from TD_SIGNOFF and M1-27): `tests/run.cmd` gave `Passed! - Failed: 0, Passed: 1636, Skipped: 5, Total: 1641` / `RUN: PASS`, and `tests/shadow-compile.cmd` gave `SHADOW COMPILE: PASS (Parity, Player, Editor, EditorScripts)`. James has the editor open, so no Unity batch run was possible.

## Wave 2: foundation

| Task | Owner | Reviewer / test owner | End state | Commits |
|---|---|---|---|---|
| W2-01 test harness, Sim asmdef, shadow compile | devops-engineer | technical-director | done | 79304cf, 36abdb4 (parity check) |
| W2-02 + W2-12 asmdefs, free packages, Bayview Games 0.1.0-dev | lead-programmer | technical-director | done [James] (packages-lock must resolve in the editor, TD J1) | e68d044, review 37325c4 |
| W2-03 Sim core | lead-programmer | engine-programmer | done | a2399be, a8513dc, review 8f57b0d |
| W2-04 economy + product port | lead-programmer | gameplay-programmer | done | 718d5c3, review 1c9293c |
| W2-05 customers port | lead-programmer | qa-tester | done | a97f849, review 010e1f3 |
| W2-06 raids port (raids off until M4) | lead-programmer | qa-lead | done | 6fec0bf, review 398f64c, fixes 16c1bf6 |
| W2-07 police port, LOS for instant wanted | lead-programmer | ai-programmer | done | 91e0c75, 10c1517, review 885e316 |
| W2-08 day flow + story port | lead-programmer | qa-tester | done (LegacyRun later deleted) | 0b27a68, review f85ee97, fixes d6bf2d0 |
| W2-09 split SnowGame into controllers | unity-specialist | lead-programmer | done [James] (conditional PASS, F1/F2/F4 fixed) | 556dcf1, 43d51cb, review 1af7fda |
| W2-10 Input System only | unity-specialist | lead-programmer | done [James] | 61b16c5, b31ab97 |
| W2-11 save skeleton | lead-programmer + engine-programmer | security-engineer | done (reviewed with M1-15) | 16c1bf6, c5cc925 |

## Wave 3: M1 features

| Task | Owner | Reviewer / test owner | End state | Commits |
|---|---|---|---|---|
| M1-01 data JSON | systems-designer | qa-lead | done | 299b414, review 96ce53d, fixes 5178ec4, f27a2f0 |
| M1-02 economy rules | gameplay-programmer | economy-designer | done (RF-1 fixed) | 6defdaf, ef2d20e, review 7324e33, fix 6384d06 |
| M1-03 Dex | gameplay-programmer | qa-tester | done | f3759c9, 73dfa5b, review dd36acd, fixes 6ad0037 |
| M1-04 opening, beats 0-17, stage-2 gate | gameplay-programmer | narrative-director | done (review FAIL, then fixes in) | 894c4b8, review bd8597f, fixes ed1a6cf |
| M1-05 strings + Loc + lint | writer, localization-lead | narrative-director | done, with one cut: `LiteralRatchet` is 42, not 0 (see Cuts) | 28cabce, adaece7, 23860d5, 0f046a0, reviews 6ff2270 / bd8597f; 865 ids at 44137a3 |
| M1-06 street deals | ai-programmer | systems-designer | done | 398f64c, review f8084e9, fixes b9429b8 |
| M1-07 regulars | gameplay-programmer | qa-tester | done | 6384d06, review 1449b95, fix 41c7139 |
| M1-08 police perception | ai-programmer | qa-lead | done | bde890c, review 1690bf2, fixes eba397f |
| M1-09 escape + Known | ai-programmer | qa-lead / systems-designer | done | fe7afa5, review eaf93bd |
| M1-10 cop brain + accuracy | ai-programmer (Sim), unity-specialist (Game port) | qa-lead | done [James] (no cop stuck > 3 s needs a Unity run) | c42dee2, c14cdbe, review eaf93bd, Game port 978a505 |
| M1-11 navigation | engine-programmer | ai-programmer / qa-lead | done [James] (cops reach the pier) | 6d66161, 3ae6e6d, review eaf93bd |
| M1-12 combat | gameplay-programmer | qa-tester | done [James] | 9e13da5, review 2d8fdd6, Game 963f1d1, f780b95 |
| M1-13 day flow + caught | gameplay-programmer | economy-designer | done | ca3e341, review 6ad0037 |
| M1-14 EscapeLab | prototyper | systems-designer | done (headless); the throwaway Unity scene is cut | a2ca68d, a86421a, review f8084e9 |
| M1-15 save/load | engine-programmer | security-engineer | done [James] (conditional PASS, fixes in) | 0ac5539, review 74bcd53, fixes 1aac32e, load/continue e491a93 |
| M1-16 UI models | ui-programmer | ux-designer | done (F5 read marks, S3, open) | 037a2ca, 9d78d08, review 5c941ac, fixes ad63d6f, 59a7aa4 |
| M1-17 UI Toolkit views | unity-ui-specialist | accessibility-specialist | done [James] (conditional PASS); IMGUI fallback HUD kept on F9 (see Cuts) | 26bd271, 0da900b, review 21208d7, fixes 2165402, 606d6d7, 07de411, 7d1c27a, PASS d13ed6f |
| M1-18 input + settings | unity-specialist | accessibility-specialist | done [James] (review FAIL for the empty settings screen; SettingsView built, N2/H21 fixed) | ed1a6cf, review fdaf768, fix e491a93 |
| M1-19 audio (parts 1 and 2) | sound-designer | audio-director | done [James]; the cut six call sites are now wired (see Cuts) | f948256, 974d133, 3450a94, 399bb57, reviews 2fe4c98 / 5906f5d, call sites 0bd079f |
| M1-20 art (parts 1 and 2) | technical-artist | art-director | done [James] | cd12053, dd08f63, 832060b, f3e1310, reviews dda9f6c / f662305 |
| M1-21 mood + night | unity-shader-specialist | technical-artist | done [James] (review FAIL, then fixes in) | 3c312f2, ec86e27, dfc9005, fixes 000168f |
| M1-22 street events | live-ops-designer | analytics-engineer | done | 03c5d40, review 43f23d3, fixes f6e4a96 |
| M1-23 dev panel | tools-programmer | qa-tester | done | c2e80f3, review 2d8fdd6, fix 0e22160 |
| M1 switch-on (M1Run, wiring, legacy removal) | gameplay-programmer (Sim), unity-specialist (Game) | lead-programmer | done [James] (wiring review C1, C2, H1 fixed) | ed1a6cf, 978a505, 2695982, 93421e8, 6f3b7f9, 3d89869, 670b063, review edc40ff, fixes 59a7aa4, 2670a69, e243ddd |
| M1-24 balance runs | economy-designer + analytics-engineer | producer | done: 0 soft locks in 16,000+ runs, gate median about 30-35 min; report is `docs/studio/wave3/M1-24-balance.md` (ROADMAP said `balance.md`) | fd2a939, 5e849d0, 78d6c6d, d840673, cd126a5 |
| M1-25 release | release-manager, devops-engineer | qa-lead | partly done: CHANGELOG, README, bundle 0.1.0 are in; `GameVersion.cs` and `tools/build.cmd` are cut (see Cuts) | db3edd5 |
| M1-26 performance | performance-analyst (report); fixes by technical-artist, engine-programmer | technical-director | report done; H1, H2 and H3 fixed | a48598b, H1 ae03ad3, H2 a945e33 + 0bd079f, H3 38239d5 |
| M1-27 sign-off | qa-lead | producer | code gate PASS (0 Critical/High open); the "3 clean runs, 30-45 min" bar waits on James. File is `M1-27-signoff.md` (ROADMAP said `QA_SIGNOFF.md`) | b38ac52, ac0d5d2 |
| TD sign-off + C4 | technical-director, lead-programmer | — | signed with conditions C1-C5; C4 (owners for 11 files) done | a003c5a, 1f1db45 |

## Cuts and carry-overs (with reasons)

| Item | Why | Goes to |
|---|---|---|
| M1-25 `Sim/GameVersion.cs`, `tools/build.cmd`, Windows build | A build needs Unity batch mode, which can't run while James has the editor open. The version lives in `SaveData.CurrentGameVersion` ("0.1.0-dev") and `bundleVersion: 0.1.0` for now (TD C4 doc note in 1f1db45). | James builds once from the editor; build script at M2 start |
| M1-05 `LiteralRatchet` 42 → 0 | 30 of the 42 are not player-facing (need `// loc-ok:` markers); 13 Town sign texts need string ids. Not a playtest risk. | M2 entry (TD C5) |
| Analyzer / warnings-as-errors ratchet, `loc-baseline.txt` 173 → 49, CS0618 at `Sfx.cs:858` | Code-health items, not M1 features. | M2 entry (TD C5) |
| M1-19 part 2: six sounds not wired | **Wired 2026-12-15 (sound-designer, uncommitted, awaiting review).** Punch-a-wall: `punchWall` when a swing finds no one and hits geometry within 1.2 m (CombatController). Shop door: `shopDoorBell` (+ `cap.shopDoor`) stepping into Lefty's open doorway, `shopDoorShut` stepping out (WorldView). Haggle / offer: `UiRouter` now returns a `UiCue`; `saleOffer` per offer, `haggleUp`/`haggleDown` per ask step at +4% pitch a step, `uiDeny` at the floor (UiDriver.PlayCue, also the F9 sale path). Pat-down: `Search` emits `searchPat` at 0.3 / 0.8 / 1.2 s of the search. Hide ring: `Escape` emits `hideEnter`, `hideTick` per quarter (pitch 1.0-1.19), `hideBroken` on a re-sight; SfxBridge runs `hideLoop` while the stars are grey. Menus: `uiNav` / `uiSelect` / `uiBack` / `uiDeny`, pause open / close (router and legacy pause, title start). Tests: PoliceSoundCueTests, UiCueTests. | Closed once reviewed (audio-director) |
| IMGUI fallback HUD (F9) | Kept as a safety net until James signs off the UI Toolkit HUD (TD J2). Delete it and the 37 `ui.legacy.*` strings after that (TD C3). | After J2 |
| TD C3 leftovers | Bench calls and the player-health write bypass M1Run; dead `RunEnd`/`SummaryDue` fields; `SnowConfig.strikes`. Some of this is in the working tree, uncommitted, as of this update. | M1 close or first M2 task |
| M1-14 throwaway Unity scene | The headless EscapeLab answered the tuning question; a scene needs the editor. | Dropped |
| M1-16 F5 read marks not saved | S3, not blocking. | M2 |
