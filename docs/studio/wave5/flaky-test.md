# Flaky plain-C# test hunt (wave 5, cloud)

**Story type:** Logic (test infrastructure) · **Evidence:** automated runs below · **Gate:** BLOCKING (the `tests/run.sh` gate)
**Question (HANDOFF.md):** one test in `tests/Snow.Sim.Tests` failed once in a Mac `run.sh` run and passed on rerun. Which one?

## Answer

The failing test **cannot be named from the evidence we have**. The Mac console output wasn't saved, and the name isn't in any doc, log or TRX in the repo. Nothing in the test or Sim code fails on its own:

- Static review found no unseeded randomness, no wall-clock dependence near a threshold, no shared mutable statics, no parallel execution and no culture leak.
- 10 full runs passed under every condition I tried (table below).

The most likely cause is the same one behind the three earlier single-run failures in waves 2 and 3: **a `run.sh` started while other agents were editing the shared working tree** (or rebuilding `tests/bin`). I reproduced that mechanism on purpose (see "Torn-write experiment"). With that cause, the failing test is whichever test was reading the file being edited, not a fixed test. No code change was made: there is no defect in a test or in Sim to fix, and skipping or disabling a test was ruled out.

## Static review (tests/Snow.Sim.Tests and Assets/SNOW/Scripts/Sim)

| Source of nondeterminism | Finding |
|---|---|
| `System.Random` without a seed | None. Sim has none (PurityTests enforces this). Tests use `new Random(115)` and `new Random(seed*7919)`, both seeded. No NUnit `[Random]`. `[Range]` is fixed. |
| String hash randomisation | Sim uses FNV-1a (`SimRandom.cs:303`) for anything stable. `PackItem.GetHashCode` uses `string.GetHashCode`, but only as a hash; `HashSet` and `Dictionary` iteration order in .NET does not depend on hash values. |
| Wall clock / Stopwatch | Three thresholds: `FarFutureTimeIsBoundedAndFast` (< 5000 ms, measured 2 ms), `AMaxSizeFileOfTinyNodesParsesInBoundedTimeAndMemory` x4 (< 5 s, measured 70-330 ms), `ThousandsOfExtraRngStreamsLoadInBoundedTime` (< 5 s, measured 80-210 ms). Even on a CPU-starved box that is 15x to 2000x headroom. Unlikely. |
| Allocation assertions | `JobBoardTests.BuildingJobsEveryFrameAllocatesNothing` asserts exactly 0 bytes. It passed with tiering off, with a 60 s tier-up delay and with MinOpts, so it does not depend on when tier-0 code is replaced by tier-1. |
| Shared static state | Sim: only `Loc._table` (presentation only; `LocTableTests` restores it in `finally`) and a locked, immutable `StateJson.FieldCache`. Tests: `_defs ??=` caches in 6 fixtures; no test writes to them. |
| Parallelism | No `[Parallelizable]` or `LevelOfParallelism`: NUnit runs the suite serially in a deterministic order. |
| Culture | Every culture test saves and restores `CurrentCulture`. The JSON and Loc paths are invariant. |
| Temp files | Every test that writes to disk uses a `Guid` directory. The fixed names (`snow-sec-root`, `snowdata`, `SnowCase`) are only used to build path strings and are never created. |
| File locks / timestamps | `SaveStore.TryWrite` probes with a `FileShare.None` lock (flock on Unix). All streams are disposed, so no lock lasts until a finalizer runs. `LastWriteTicks` feeds `Autosaver`, which is not compiled into the test project. |
| **Live repo files** | **41 of 63 test files read the working tree at run time.** That covers `Assets/SNOW/Resources/Data/*.json` (via `TuningTests.ReadData` / `DefsLoader`), `strings/en.json`, every `Assets/SNOW/Scripts/**/*.cs` (`HardcodedStringRatchetTests`, `LocLintTests`, `DevPanelStrippingTests`, `DevCommandsReviewTests`, `PurityTests`), and `link.xml` and `Snow.inputactions`. These are the files other agents edit during a wave. |

## Repeat runs (live tree, one Release build, `dotnet test tests/Snow.Sim.Tests -c Release --no-build`)

| Run | Conditions | Result |
|---|---|---|
| 1, 5, 6 | `LANG=C.UTF-8` | 1696 pass / 6 skipped / 0 fail |
| 2 | `de_DE.UTF-8` (output was in German, so ICU really switched) | 0 fail |
| 3 | `tr_TR.UTF-8` (Turkish-I) | 0 fail |
| 4 | `fr_FR.UTF-8`, `TZ=Pacific/Auckland` | 0 fail |
| 7 | `DOTNET_TieredCompilation=0` | 0 fail |
| 8 | `DOTNET_GCgen0size=0x10000` (GC stress, 4 m 11 s) | 0 fail |
| 9, 10 | 8 busy-loop processes on 4 cores (3 m 29 s each); run 10 also with `DOTNET_TieredPGO=0` | 0 fail |

The 6 "skipped" results are the expected advisory `Assert.Warn` / `Assert.Ignore` cases (for example, `ReadOnlyOrLockedMainFailsTheWriteAndKeepsTheOldSave` warns when it runs as root).

NUnit 3.14 has no random-order option. Order is fixed (alphabetical), so an order dependency could not produce a fail-then-pass between two identical runs anyway.

## Torn-write experiment (an isolated copy in /tmp, not the live tree)

I copied `Assets/SNOW/Scripts`, `Assets/SNOW/Resources/Data` and `tests/` to /tmp and built the copy. I then ran the suite while a background loop did a non-atomic rewrite of `tuning.json` and `strings/en.json` every 205 ms: truncate, wait 5 ms, write the same bytes back. That is how a shell redirect, many scripts and some editors save a file. Result: **2 extra failures in one run**, both of which pass with the file at rest:

- `SaveCodecTests.GoldenMatchesCurrentShape`: "save shape changed ... Expected string length 11631 but was 11167". With an empty `tuning.json`, the defs fall back to code defaults **silently**, so the save is shaped differently.
- `EventDirectorTests.EveryTextKeyInEventsJsonExistsInEnJson`: "line 1, col 1: unexpected end of text" (it read an empty en.json).

(The other 2 failures in that run came from the partial copy: no `link.xml`, no `Input/Snow.inputactions`. They are not part of the result.)

This shows the mechanism: any edit that lands during the ~95 s test window can fail one test, and a rerun after the edit settles passes. It matches the earlier cases:

- `docs/studio/wave2/W2-04.md` and `W2-07.md`: packing tests failed while `Sim/Product` was being edited.
- `docs/studio/wave3/M1-06.md`: 4 failures in the in-progress `Save/` folder, and the DLL was locked by another agent's testhost.

Wave 4 on the Mac had agents editing `characters.json`, `town_materials.json`, `Town.cs` and the phone scripts while `run.sh` gates were running.

## Fix

No code change: none of the tests has a defect, and I was told not to skip or disable a test. Proposed follow-ups, not applied because they change the existing gate scripts and need approval:

1. **Keep the evidence next time (`tests/run.sh`, `tests/run.cmd`).** Write a TRX file per run to `tests/TestResults/` (already git-ignored by `/tests/**/TestResults/`) and keep it only on failure. Then the next flake has a name:
   ```sh
   TRX="run-$(date +%Y%m%d-%H%M%S)-$$.trx"
   dotnet test "$SLN" -c Release --no-build --nologo -v q \
     --logger "trx;LogFileName=$TRX" --results-directory "$HERE/TestResults" \
     && rm -f "$HERE/TestResults/$TRX" || { echo "kept: tests/TestResults/$TRX"; fail test; }
   ```
2. **Serialise gate runs between agents** (wave 2 recommendation A6, still open). Use a `mkdir`-based lock in `run.sh`, because macOS has no `flock` CLI. Alternatively, reviewers run the gate on a `git worktree` or `git archive HEAD` snapshot, not the live tree.
3. **Optional hardening (qa-lead / lead-programmer call):** a torn or empty `tuning.json` currently makes `DefsLoader` fall back to defaults with no error. It could assert non-empty reads in `TuningTests.ReadData` so a torn read fails loudly with the file name, not as a misleading "save shape changed".

## If it happens again

Note the test name from the `Failed <TestName>` line in the console, or from the TRX once item 1 lands, and check whether any agent was editing a file under `Assets/SNOW/` or rebuilding `tests/` at that moment. If the same test fails with nothing being edited, rerun it alone 50 times:

`dotnet test tests/Snow.Sim.Tests -c Release --no-build --filter "FullyQualifiedName~<Name>"`

## Follow-ups applied (wave 5, devops; lead-approved gate change)

1. **TRX per run.** `tests/run.sh` and `tests/run.cmd` pass `--logger trx` with `--results-directory tests/TestResults/` (already git-ignored). The TRX is deleted when the run passes. On a failure it is kept, the failing test names are printed (`RUN: failing tests:`) and its path is printed. Verified on a passing run (no TRX left behind); the failure branch was checked only by exercising the name-extraction pipeline on a synthetic TRX.
2. **Gate lock.** Both scripts take a `mkdir` lock at `tests/.run.lock` (added to `.gitignore`). The lock holds an `info` file with pid and start time. A second run prints who holds it and waits up to `SNOW_LOCK_WAIT_SEC` (default 600 s), then fails with `RUN: FAIL (step: lock)` and leaves the holder's lock alone. A lock older than `SNOW_LOCK_STALE_SEC` (default 1800 s) is removed as stale. `run.sh` releases the lock in an EXIT trap (also on INT/TERM). `run.cmd` has the same 600 s / 30 min limits and releases on pass or fail; it could not be run here (Linux), so it is untested. If a `run.cmd` is killed with Ctrl+C, the lock stays until it goes stale, or delete `tests\.run.lock`.
   Verified: with one run in progress, a second `SNOW_LOCK_WAIT_SEC=10 tests/run.sh` waited, then refused with exit 1, and the first run finished with `RUN: PASS` (1696 pass / 6 skipped).
3. **Loud data reads.** `TuningTests.ReadData` now throws `InvalidDataException` naming the file when a data file is empty/whitespace, or does not parse as JSON (truncated). A missing file still returns null as before. `DataIntegrity` also reads `strings/en.json` through it. No test was weakened or skipped.
