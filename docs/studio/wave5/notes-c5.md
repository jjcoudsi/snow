# C5 notes (localization) — wave 5

TD C5 (docs/studio/wave2/TD_SIGNOFF.md), status at 2026-12-14. Nothing committed.

| Item | Before | After |
|---|---|---|
| `LocLintTests.LiteralRatchet` | 42 | **0** (the lint finds 0) |
| `loc-baseline.txt` (HardcodedStringRatchetTests) | 173 | **7** (target was 49 or lower) |
| Ids missing from en.json | 0 | 0 |
| `bash tests/run.sh` | — | RUN: PASS (1696 passed, 6 skipped) |

- Literals moved to `strings/en.json` through the existing `Loc.Get`/`Loc.Format` pattern in HudView, PhoneView, SaleView,
  SettingsView, EventDirector, SaveFlow, SettingsFile and Town (Town sign ids). Literals that players never see are marked
  `// loc-ok: <reason>`. Town.cs ground-material helper code is unchanged. en.json parses.
- The 7 hardcoded hits that remain: MoodDirector.cs (4), TownNavMesh.cs (2), EventDefs.cs (1). They are the next ones to look at.
- **CS0618 at `Sfx.cs:858` is not fixed.** The call is `FindObjectsByType<AudioListener>(FindObjectsSortMode.None)`. This
  machine has no Unity 6000.6 reference assemblies, and no copy of the full warning text was found, so the replacement
  overload could not be confirmed. Next step: read the full CS0618 message from `tests/shadow-compile.cmd` on a machine
  with Unity installed. It names the replacement. Apply that and re-run shadow-compile.
- The lint's "extra args" lines for PhoneView.cs:269 are false positives. The heuristic mixes up the two `Loc.Format`
  calls on one line, and each call's args match its own key.

## Lead follow-up
- Fixed a compile break the agent left in `Town.cs` (`BuildingDef`'s field line had been swallowed by a trailing comment).
- CS0618 at `Sfx.cs:858`: switched to the no-argument `FindObjectsByType<AudioListener>()`, the overload `SnowGame.cs` already uses for Camera/Light in 6000.6. Confirm the warning is gone with `tests/shadow-compile.sh` on the Mac.
