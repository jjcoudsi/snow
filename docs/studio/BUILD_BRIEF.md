# Build brief (Wave 2 and Wave 3) — read this first

James said "go" on 2026-12-08. His answers: free Unity packages are fine (no paid anything); company name is ours to pick (**company "Bayview Games", product "SNOW"**); plan for a GTX 1660 at 1080p, 60 fps is the goal; code-made music is fine (free CC0 music also fine, log the source). Rock/Fishscale get renamed before M2 (not M1 work).

## Setup
1. Read your role file `C:/Dev/game-studios/.claude/agents/<role>.md` and adopt its expertise. Its "ask before every write" rule is replaced: you may create/edit **only the files your task names** (see the ownership table in `docs/ARCHITECTURE.md` §9). Your report goes to the orchestrator, not to James.
2. Plan of record: `docs/GAME_PLAN.md` (numbers and rules), `docs/ARCHITECTURE.md` (modules, interfaces, data/save formats, ownership), `docs/ROADMAP.md` (your task id), `docs/BUGS.md`. `docs/studio/wave1/<role>.md` reports have detail. If plan docs disagree, GAME_PLAN wins for numbers, ARCHITECTURE for code; flag it in your report.
3. Repo: `C:/Dev/snow`, branch `feat/empire-m1`. Unity 6000.6.12f1, URP. **James has the Unity editor open on this project**, so every file you save may be imported live. Never write half-finished C# into `Assets/` that would leave the project uncompilable for long: write complete files.

## Hard rules
- Only edit files you own. Need a change elsewhere? Say exactly what in your report; the orchestrator routes it.
- **No git commands that change anything** (no add/commit/checkout/stash/reset/branch). The orchestrator commits.
- `Assets/SNOW/Scripts/Sim/**` is plain C# 9 / netstandard2.1: no `using UnityEngine`, no Unity types, no `System.Random` (use `SimRandom`), no floats for money, no statics holding game state.
- Keep production abstract and fictional (stations, timers, upgrades). No real chemicals, recipes, quantities or drug-making steps anywhere.
- Original content only; never copy names, UI, maps or art from other games.
- Player-facing text goes through string ids (`Resources/Data/strings/en.json`), not literals, once `Loc` exists.
- Never claim something compiles in Unity, runs, looks right or hits 60 fps unless you ran it. Two checks exist without opening the editor: `tests/run.cmd` (dotnet unit tests on Sim/) and the shadow compile (`tests/shadow-compile.cmd`, compiles all of `Assets/SNOW/Scripts` against the installed Unity 6.6 DLLs). Run both before you report, when they exist, and paste the result line.
- Nobody reviews their own work.

## Report
Under 200 words: what you changed (file list), test/compile results, anything blocking, change requests for files you don't own.
