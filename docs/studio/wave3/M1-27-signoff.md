# M1-27 QA sign-off (qa-lead, 2026-12-09)

**Build:** `feat/empire-m1` cd126a5. Legacy mode is removed, so M1 is the only rule set.

**Verdict: PASS for the code gate.** No Critical or High bug is open. The M1-27 done bar ("3 clean runs, 30-45 min [James]") is **not yet met**: it needs James to play in Unity using `docs/PLAYTEST_M1.md`. If any playtest step fails, the matching bug reopens at its original severity, and this sign-off is withdrawn until it is fixed.

## Evidence
- `tests/run.cmd`: `Passed! - Failed: 0, Passed: 1636, Skipped: 5, Total: 1641` / `RUN: PASS`.
- `tests/shadow-compile.cmd`: `SHADOW COMPILE: PASS (Parity, Player, Editor, EditorScripts)`.
- `docs/BUGS.md`: all 4 Critical and 24 High bugs are Fixed or Moot, and the N1-N5 and wiring-review C1/C2/H1 items are Fixed. Each has a file:line or test (see `BUG_TRIAGE.md`).
- Wave 3 reviews: every S1/S2/High/Critical/Blocker finding is recorded as fixed and was checked in code.
- Balance (M1-24): 0 soft locks in 16,000+ headless runs. The scripted bot reaches the stage-2 gate (`M1RunTests.ScriptedBot_NoSoftLock_MostSeedsReachStageTwoGateInside45Minutes`), with a gate median of about 30-35 min.
- Save: golden round-trip tests, M1-15 security tests, and a gate/payback talk that survives a load.

## Gate checklist
| Gate | Result |
|---|---|
| 0 open Critical/High | PASS |
| Logic stories have unit tests (Sim) | PASS (1636 tests) |
| Runtime compiles against Unity 6.6 DLLs | PASS (shadow compile) |
| Compiles and runs inside the Unity editor, Console clean | **[James]** |
| New player reaches the stage-2 gate in 30-45 min, 3 clean runs | **[James]** |
| 60 fps at 1080p on the GTX 1660 | **[James]** (M1-26 estimates only) |
| UI, Visual/Feel screenshots retained | **[James]** (playtest asks for screenshots) |

## Only verifiable in Unity
- **Boot:** no red Console errors. Wiring-review C1 (crash at boot) is fixed, but nobody has run it in the editor since.
- **Runtime M1 path:** the Dex talk/front/pay/shop/mercy, the bed, Pike, laundering, Steve and the gate talk (N1, C3). The headless bot drives M1Run directly, not `M1Interactions`/`TalkController`.
- **Settings screen:** rows, rebinding, conflict swap, Esc cancel, rebinds surviving a restart, and each setting taking effect live (N2, H21, N4, H22).
- **HUD:** captions and pips (N3, N5), and UI Toolkit tokens, text outline and scaling (M1-17 list).
- **Combat:** hitting peds and robbers, robber loot (H18), and the punch LOS and capture click (H16).
- **Police:** cop pathing, stuck recovery and kerbs (H1, H19). Escape feel, and caught/busted wake-ups.
- **Look:** art in URP, outfits, Room 7, Lefty's nook, mood and sirens (M1-20, M1-21), and reduce flashing.
- **Audio:** music states, captions timing, limiter and ambience (M1-19).
- **Performance:** GC per frame, draw calls, backup-spawn hitch, and 60 fps on the 1660 (H10, M1-26 H1-H3).
- **Save/load:** in the editor, and across a restart.

## Not blocking, recorded
- **M1-26 perf H3** (cops are not pooled) is S3 pending the Profiler. It becomes High if a spike over 16 ms is measured.
- **M1-16 F5:** read marks are not saved (S3).
- **Wiring review L1-L9:** S4.
- **Doc mismatches for the producer:**
  - ROADMAP names this file `QA_SIGNOFF.md`; the orchestrator asked for `M1-27-signoff.md`.
  - ROADMAP M1-25 lists `Sim/GameVersion.cs` and `tools/build.cmd`, and neither exists. The version lives in `SaveData.CurrentGameVersion` (`"0.1.0-dev"`) and `bundleVersion: 0.1.0`.
