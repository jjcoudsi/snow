# Milestone 1 build status

Phase: **Wave 3 (M1 features), game still on legacy rules until the M1 switch-on**. James said "go" 2026-12-08 21:50 UTC.
Brief: `docs/studio/BUILD_BRIEF.md`. Tasks: `docs/ROADMAP.md`. States: waiting / working / review / done / blocked. Token counts as reported by the tool.

Checks available without opening Unity: `tests/run.cmd` (Sim unit tests) and `tests/shadow-compile.cmd` (compiles all scripts against the Unity 6.6 DLLs). James has the editor open, so Unity batch mode can't run on this project right now.

| Task | Owner | Reviewer / test owner | State | Commit |
|---|---|---|---|---|
| W2-01 test harness + Sim asmdef + shadow compile | devops-engineer | technical-director | done (138,302 tokens) | 79304cf |
| M1-05 strings en.json | writer | narrative-director | review fixes in; Loc in | adaece7 |
| M1-01 data JSON | systems-designer | qa-lead | review fixes in (data half) | 5178ec4 |
| M1-20 Blender art (part 1) | technical-artist | art-director | part 1 done (art-director PASS, fixes in); part 2 after W2-09 | dd08f63 |
| M1-19 Sfx.cs + code music (part 1) | sound-designer | audio-director | done (audio-director PASS); call sites wired after W2-09 | 974d133 |
| W2-02 + W2-12 asmdefs, packages, company name | lead-programmer | technical-director | done (TD PASS; R1 parity check -> devops) | e68d044 |
| W2-03 Sim core (W2-04..08 ports follow) | lead-programmer | technical-director | done (engine-programmer PASS, R1 fixed) | a8513dc |
| W2-04 economy + product port | lead-programmer | gameplay-programmer | done (gameplay-programmer PASS) | 718d5c3 |
| W2-07 police port (LOS for instant wanted) | lead-programmer (2nd) | ai-programmer | done (ai-programmer review fixes in) | 10c1517 |
| W2-05/06/08 customers, raids, day flow ports | lead-programmer | qa-tester / gameplay-programmer | W2-05, W2-06, W2-08 done (reviews passed after fixes) | |
| M1-08 police perception | ai-programmer | qa-lead | done (fixes in) | eba397f |
| M1-02 economy rules (M1) | gameplay-programmer | economy-designer | done (RF-1 fixed) | 6384d06 |
| M1-06 street deals | ai-programmer | systems-designer | done (systems-designer PASS after fixes) | b9429b8 |
| M1-07 regulars | gameplay-programmer | qa-tester | done (qa-tester PASS) | 6384d06 |
| M1-14 EscapeLab (headless) | prototyper | systems-designer | done (systems-designer PASS; Unity scene deferred) | a2ca68d |
| M1-03 Dex | gameplay-programmer (2nd) | qa-tester | done (qa-tester fixes in; legacy delete at M1 wiring) | f3759c9 |
| M1-13 day flow + caught | gameplay-programmer (2nd) | economy-designer | done (economy-designer PASS; A1/A2 working) | ca3e341 |
| M1-09 escape + Known | ai-programmer | qa-lead | done (qa-lead PASS) | fe7afa5 |
| W2-09 split SnowGame into controllers | unity-specialist | lead-programmer | done (conditional PASS, F1/F2/F4 fixed) | 556dcf1 |
| W2-10 Input System only | unity-specialist | lead-programmer | done (activeInputHandler 1; asset in Resources) | 61b16c5 |
| W2-11 save skeleton | lead-programmer + engine-programmer | security-engineer | review (security-engineer + engine-programmer) | 16c1bf6 |
| Wave 3 M1-02..M1-27 | per ROADMAP | per ROADMAP | waiting (Wave 2) | |
