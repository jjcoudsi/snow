# C3 note (lead-programmer)

Status: the code part of C3 was already done on feat/empire-m1; this pass verified it.

Verified (grep + `bash tests/run.sh` RUN: PASS, 1696 passed, 6 skipped):
- Bench Mix/Cancel: `InteractionSystem` calls `Sim.M1.MixUp/MixDown/CancelPack` (M1Run). Only a read of `Sim.Bench.Progress` is left.
- Player health: `CombatController` no longer writes `PlayerState.Health`; `M1Run.Mirror` is the only writer (`TickHealth` is flash fade only).
- `RunEnd`, `SummaryDue`, `End`, `EndAmount`, `Strikes` removed from `StoryState`; `SnowConfig.strikes` gone.
- Save compat: SaveCodecTests lists the removed fields as legacy; frozen `tests/fixtures/save_v1.json` still has `SummaryDue` and loads (unknown field ignored). Golden unchanged, no migration needed.

Changed this pass: stale comments only (`M1Driver.cs` header line, `OrderRules.cs` header).

Left:
- IMGUI fallback HUD (HudPresenter draw path, F9 HudOwner, MirrorLegacy) and the 37 `ui.legacy.*` strings in en.json: wait for James's J2 check; en.json is also off limits now.
- `SimHost.cs:36` `RaidRules.Legacy()` is only a name; kept (raids off until M4).
- `Sim.Bench` read access in SimHost stays for the progress readout.
