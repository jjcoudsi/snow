# M1 bug triage: Critical / High (qa-lead; re-run 2026-12-09)

**HEAD:** `feat/empire-m1` cd126a5. Legacy mode is removed, so M1 is the only rule set.

**Checks run on HEAD:**
- `tests/run.cmd`: `Passed! - Failed: 0, Passed: 1636, Skipped: 5, Total: 1641` / `RUN: PASS`. The 5 skips are advisories, plus M1-16 F5 (Medium).
- `tests/shadow-compile.cmd`: `SHADOW COMPILE: PASS (Parity, Player, Editor, EditorScripts)`. There are two warnings:
  - `Unity.AI.Navigation.dll` is not in `Library/ScriptAssemblies` yet. The editor resolves it on next focus.
  - `Sfx.cs:858` uses the obsolete `FindObjectsSortMode`. This is Low.

**James's rule ("no known Critical or High at M1 hand-over"): MET in code.** Every Critical/High bug in `docs/BUGS.md` is either Fixed or Moot, with a file:line or test cited. Some fixes live in Unity-side code that no headless test covers. Those are marked [James] and are listed in `docs/PLAYTEST_M1.md`. If a playtest step fails, the matching bug reopens at its original severity.

## The 8 items open on 2026-12-08, re-checked

| # | Was | Now | Evidence |
|---|---|---|---|
| N1 | Critical: the game didn't call the M1 Dex/opening API | Fixed [James] | `M1Interactions.cs:88-173` (TalkToDex → `TalkController` → FinishIntro/FinishGate; mercy, PayDex, BuyBag, wardrobe, Sleep, BribePike, Launder). Routed from `InteractionSystem.cs:116, 141, 189` |
| C3 | Critical: broke softlock (unreachable) | Fixed [James] | Mercy front offered at Dex (`M1Interactions.cs:97`). M1-24: 0 soft locks in 16,000+ runs |
| N2 | Critical: Settings screen empty | Fixed [James] | `Game/UI/Views/SettingsView.cs` (rows, values, bindings page, conflict Swap/Cancel, reset). Input first via `UiDriver.cs:66` |
| H21 | High: no rebinding UI | Fixed [James] | Same as N2. Backend covered by `tests/Snow.Sim.Tests/Settings/*` |
| H18 | High: peds/robbers unhittable | Fixed [James] | `StreetController.cs:66, 109` register them. `CombatController.cs:158, 192` test them. A KO'd robber drops the packs as loot |
| N3 | High: captions never shown | Fixed [James] | `HudView.cs:389` reads `Sfx.Captions`. Settings applied at `HudOwner.cs:214-215` |
| N4 | High: shake at 0% still shakes | Fixed [James] | `WeaponFeel.cs:233` scales the camera kick by the shake setting |
| N5 | High: pips by colour only | Not a bug (QA error) | Distinct shapes since 606d6d7 (`HudView.cs:446-447`). I relied on the older M1-17 re-check text |

## New findings since 12-08, all fixed
- **Wiring review C1:** null-reference crash at boot. Fixed in `SimHost.cs:110` and `SnowGame.cs:114-115`.
- **Wiring review C2:** the gate talk was lost on load. Fixed in `M1Run.cs:520, 526`, tested by `GateAndPaybackTalks_SurviveSaveAndLoad`.
- **Wiring review H1:** a dialling caller blocked saves. Fixed in `SaleModel.cs:163-166`.
- **Wiring review M1-M4:** fixed by e243ddd: `M1.Start` runs on load (`SimHost.cs:90`), Steve is wired, sales go through `M1Run.SettleSale`, and the day-start autosave fires (`M1Driver.cs:61`).
- **M1-24 balance "Major" items:** tuned by d840673. Payback opens on Day 2 at 13:00, and the gate median is about 30-35 min.

## Still open, below High (not blocking)
| Item | Sev | Owner | Note |
|---|---|---|---|
| M1-26 perf H3: cops are not pooled | S3 pending Profiler | ai-programmer (`CopDirector`), technical-artist | Estimated 1-3 ms hitch per backup spawn. **Raise to High** if the Profiler shows a spike over 16 ms in playtest scene B |
| M1-26 perf H1: draw calls | S3 pending Profiler | technical-artist | Mitigated in ae03ad3. Raise to High if the 1660 at 1080p misses 60 fps in scene A or B |
| M1-16 F5: phone read marks not saved | S3 | engine-programmer | `[Ignore]`d test `ReadMarksAreSaved` |
| Wiring review L1-L9 | S4 | as listed in that review | — |

## Routing note
`Game/Core/SimHost.cs`, `M1Driver.cs`, `Game/World/M1Interactions.cs`, `TalkController.cs`, `Game/UI/UiDriver.cs` and `Views/SettingsView.cs` are not in ARCHITECTURE §9. lead-programmer should add owners.
