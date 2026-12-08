# Milestone 1 build status

Phase: **Wave 2 (foundation) + parallel art/audio/text/data**. James said "go" 2026-12-08 21:50 UTC.
Brief: `docs/studio/BUILD_BRIEF.md`. Tasks: `docs/ROADMAP.md`. States: waiting / working / review / done / blocked. Token counts as reported by the tool.

Checks available without opening Unity: `tests/run.cmd` (Sim unit tests) and `tests/shadow-compile.cmd` (compiles all scripts against the Unity 6.6 DLLs). James has the editor open, so Unity batch mode can't run on this project right now.

| Task | Owner | Reviewer / test owner | State | Commit |
|---|---|---|---|---|
| W2-01 test harness + Sim asmdef + shadow compile | devops-engineer | technical-director | working | |
| M1-05 strings en.json | writer | narrative-director | working | |
| M1-01 data JSON | systems-designer | qa-lead | working | |
| M1-20 Blender art (part 1) | technical-artist | art-director | working | |
| M1-19 Sfx.cs + code music (part 1) | sound-designer | audio-director | working | |
| W2-02 + W2-12 asmdefs, packages, company name | lead-programmer | technical-director | waiting (W2-01) | |
| W2-03..W2-08 Sim core and ports | lead-programmer | technical-director | waiting | |
| W2-09 split SnowGame into controllers | unity-specialist | lead-programmer | waiting | |
| W2-10 Input System only | unity-specialist | lead-programmer | waiting | |
| W2-11 save skeleton | lead-programmer + engine-programmer | security-engineer | waiting | |
| Wave 3 M1-02..M1-27 | per ROADMAP | per ROADMAP | waiting (Wave 2) | |
