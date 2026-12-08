# W2-09 review: SnowGame split and Sim wiring

Reviewer: lead-programmer. Commit reviewed: `556dcf1` (unity-specialist). Later commits that touch the same files (`61b16c5` W2-10 input, `b31ab97` FP_Fists hands and footsteps by surface) were read too. They change nothing below.
Method: every new `Game/**` controller and `SnowGame.cs` was compared line by line with the deleted `SnowGame.cs`, `SnowGame.Play.cs`, `SnowGame.Feel.cs` and `SnowGame.Hud.cs` from `556dcf1^`, plus the Sim entry points they call (PoliceRules legacy path, LegacyRun, FixedTicker, JobBoard).

## Verdict: PASS (conditional)

The code side passes. Behaviour is preserved except for the changes W2-09.md already lists, and those match the brief. Nothing here blocks the merge. Two small allocation fixes are required before the M1 perf pass (F1, F2). Play is **not verified**: Unity has not imported these files yet (see "Needs James").

## Checklist

| Check | Result |
|---|---|
| `SnowGame.cs` < 300 lines | PASS: 245 lines at HEAD (240 at 556dcf1). |
| Only game `Update` | PASS with one ruled exception. `SnowGame.Update` is the only gameplay Update. `SfxDriver.Update` (audio) is the other one; ruling below. No LateUpdate/FixedUpdate anywhere. |
| Sim driven by a 20 Hz FixedTicker | PASS. `SimHost.Ticker` (20 Hz, integer µs accumulator). `PlayFrame` calls `Advance(dt)` and runs `FixedStep` once per tick while `Run.Playing`. `GoTo` pauses the ticker outside Play, and `NewGame` resets it. dt is clamped to 0.05 s in Update, so a frame runs at most 1 tick. The game slows below 20 fps, which matches the old clamp. |
| No per-frame allocations in hot paths | PASS with two minor findings (F1, F2). FixedStep, event drain (`_drain` reused), JobBoard (pooled), perception (`_opts` reused, struct inputs) and LookTarget (cached drop spots) do not allocate. That is better than before: the old code built `new List<Spot>` and `List<Job>` every frame. IMGUI strings in `OnGUI` still allocate, as before. That is accepted until the M1-16/17 HUD replaces it. |
| No UnityEngine in Sim | PASS. `grep UnityEngine Sim/**` finds nothing. No `System.Random`. |
| Null-safety on scene startup | PASS (LOW finding F4). Order in Awake is sound: View.Init (Town, Dynamic), then camera, Feel, Sfx, other controllers, ResetRun. `FixedStep` and `AnimatePeople` null-check the `dex` spot, and `OnGUI` and `OnApplicationFocus` guard `_x`. `Update` has no guard. |
| Legacy modes used everywhere | PASS. `EconomyRules.Legacy()`, `OrderRules.Legacy()`, `LegacyRules.Legacy()` and `RaidRules.Legacy()` (RaidsEnabled false) are used. `PoliceRules.LegacyRules` defaults to true, and SimHost never sets it false or calls `ForM1`. Run flow is `LegacyRun`. |

## Behaviour preserved (compared with the old code)

- **Movement** (`PlayerMotor`): input, crouch lerp, the sprint gate (aim/fire/buffer cancel), accel and friction, jump, gravity, CC height, side-collision velocity, bob and footstep edge, sprint FOV. All are identical. Order is kept: fire input runs before movement, so a buffered shot still cancels the sprint.
- **Look** (`PlayerLook`): recoil recovery, ADS sensitivity ratio, mouse-down eats aim punch, arrow keys, the clamps, the camera pose and orbit. All are identical.
- **Pistol/punch feel** (`CombatController`, `WeaponFeel`): fire buffer, rate (`Max(FireT,-dt)+rate`), reload cancel/grant, spread cone, recoil climb, ray-sphere/box hit test, springs, sway, hit markers, flash, shells, mag drop. All are identical. The spread roll uses the Sim Combat stream, and recoil yaw jitter uses FX RNG.
- **Cops** (`CopDirector`): patrol/search/raid/hostile movement, axis-split collision, hostile 16 m stand-and-shoot, cop fire chance formula, flinch, fall, 10 s despawn. All are identical. The cone test `|a|<=fov || d<=3` is the exact negation of the old early-out. A cop that stands down re-picks a patrol node, as before.
- **Interactions** (`InteractionSystem`): look-target scoring is identical. Prompts are identical text. E and F work as before: stash buy/store/take, Marco (closed after 20:00, bag full), Pike, vending, Dex hire/collect/restock, and the drop. Deals report to police through `ReportDeal`, which matches old `AnyCopSees`.
- **HUD** (`HudPresenter`): every old draw call is present (crosshair with spread gap, compass marks, hotbar, health, notes, the four phone apps, pause/summary/over/results/title). Layout numbers are the same.
- **Day flow**: the clock, the 22:00 end, the debt check, win after the last day, Enter for the next morning, the 06:00/08:00 reset through `LegacyRun`, and `CheckPhase` after the ticks. A stop freezes the clock and orders (FixedStep in a stop runs only the police tick), which matches old early-return.
- **Orders/texts/money**: Sim `OrderBoard`, `Inbox` (Loc ids), `Wallet` (long). Customer models follow `OrderAdded`/`OrderClosed` the same frame they are drained.

## Behaviour risks

| # | Risk | Severity | Note |
|---|---|---|---|
| R1 | Gunfire with no line of sight no longer makes you wanted. Old code went hostile if any cop was within 30 m, seen or not. | MED (intended) | BUGS H6, by design. Expect playtest comments that "shooting near cops is safe now". |
| R2 | The clock, pack timer, dealer and police step at 20 Hz. The pack bar moves in 0.05 s steps. | LOW (intended) | Listed in W2-09.md. |
| R3 | Sim Combat RNG is consumed per render frame. Cop hit rolls (`CopFire`) and the player spread roll depend on frame rate, so saved RNG state is not replay-deterministic. | LOW now / MED for M1-10 | Combat is Runtime-side in M1. Move cop fire onto the fixed tick when M1-10 brings it into the Sim. |
| R4 | A strike that busts you on a search plays `searchFound` and also `alert` (LegacyRun.Finish pushes a "bad" cue). | LOW | Two stings at once. Audio can drop one. |
| R5 | `_skipSound` swallows the next Sound event after Wanted/Lost/Stop notes. It is safe today because PoliceRules always pushes Note then Sound back to back. If that order changes, an unrelated sound gets eaten. | LOW | Brittle coupling. Match on cue + note instead when M1 police lands. |
| R6 | During a stop, damage flash and health regen pause (TickHealth is skipped), while bloom and hit-marker timers keep running. The old code paused all of them. | LOW | Not noticeable. |
| R7 | Raid cops count as witnesses (BUGS C1). The old code excluded them. | LOW | Raids are off in M1. |
| R8 | Search and stop dialogue, punch and dry-fire sounds, phone open/close and music changed (W2-09 §7). The old siren/pulse beeps are gone. | LOW (intended) | Audio swaps from the wiring doc. |
| R9 | Patrol routes, cop flank and fire timers use FX RNG. Patrol layouts therefore do not repeat from the run seed. | LOW | Cosmetic. |

## Required fixes

| # | File (owner) | Fix | Severity | Blocking? |
|---|---|---|---|---|
| F1 | `Game/World/WorldView.cs` BenchKey (unity-specialist) | `Sim.Stashes` is an `IEnumerable<Stash>`, so the boxed enumerator allocates every frame. Iterate `Sim.State.World.Stashes` (a List) with `for`. | LOW | No (do before the M1 perf pass) |
| F2 | `Game/World/InteractionSystem.cs` LookTarget, `SimHost.OrderAt`, `HudPresenter.DrawCompass` (unity-specialist) | `foreach` over `IReadOnlyList<Order> Orders.Open` boxes an enumerator every frame. Use an index `for`. | LOW | No (same) |
| F3 | `Sfx.cs` (audio owner) | Remove `host.AddComponent<SfxDriver>()` and call `_x.Sfx.Tick()` at the end of `SnowGame.Update` (Tick is `internal`, same assembly), then delete `SfxDriver.cs`. | LOW | No (see ruling) |
| F4 | `SnowGame.cs` (unity-specialist) | First line of `Update`: `if (_x == null \|\| _x.Sim.State == null) return;`, and the same guard in `OnGUI`. Today, if Awake throws (missing art, a bad Town key), every frame throws an NRE and the real error is buried. | LOW | No |

**SfxDriver ruling:** accepted as a temporary exception. It is audio-only and holds no game state. It must tick while `timeScale` is 0 (title music and ambience), which an unscaled SnowGame.Update can do too. Running in either order costs at most one frame of music-state latency. Fold it in (F3) the next time `Sfx.cs` is touched. Do not add any other MonoBehaviour Update.

## SnowTypes.cs cleanup (lead-programmer, done)

Grep across `Assets/**`, `tests/**` and `tools/**` (outside `Sim/`) showed no use of `Snow.Stash`, `Snow.Order`, `Snow.Job`, `Snow.Cop`, `Snow.Raid`, `Snow.Dealer`, `Snow.Text` or `Snow.DayStats`. Every hit resolves to the Sim types: each `Game/**` file has `using Snow.Sim…` inside its namespace, and that lookup wins over the outer `Snow` namespace. The editor asmdef has no hits.

Deleted those 8 types, plus the dead `Spot.order` field (typed `Order`, never read). `Spot`, `Drop`, `Note` and `Effect` stay. This also removes the name shadowing between `Snow.X` and `Snow.Sim.X`.

## Test results (run live, after the SnowTypes edit)

- `tests\shadow-compile.cmd`: `SHADOW COMPILE: PASS (Parity, Player, Editor, EditorScripts)`, with 0 errors. The output DLLs are timestamped after the edit.
- `tests\run.cmd`: `RUN: FAIL (step: build)`. The cause is `Assets\SNOW\Scripts\Sim\UI\PhoneModel.cs(252,16): error CS0111: Type 'PhoneModel' already defines a member called 'Clamp'`. That file is untracked work in progress from another agent (`Sim/UI/`), not part of W2-09 or this review. SnowTypes.cs is Runtime-only and is not compiled by the Sim test project. Re-run once the PhoneModel owner fixes the duplicate `Clamp`.

## Needs James in Unity

The editor has **not imported** any of this work yet. `Assets/SNOW/Scripts/Game/` has no `.meta` files (no `Game.meta` and no `*.cs.meta`), and `Library/ScriptAssemblies` has no `Snow.Runtime.dll`.

1. [ ] Focus Unity and let it import and compile. The Console should show 0 errors. Commit the new `.meta` files it generates (`Game.meta`, every `Game/**/*.cs.meta`, `Snow.Runtime.asmdef.meta` if new).
2. [ ] Press Play in any scene. A `SNOW` object appears, the title camera orbits, music is silent, and Enter starts.
3. [ ] Movement: walk, sprint, crouch and jump feel unchanged. Head bob is there, and footsteps change by surface.
4. [ ] Pistol: fire rate, spread (crosshair gap), recoil climb and recovery, reload (mag drops part way, can be cancelled by sprinting before it seats), "empty" on a dry fire, tracers, shells, hit markers (white, yellow on a head shot, red on a kill).
5. [ ] Fists: punch range about 2 m in front, a cop flinches, 1-2 slot sounds.
6. [ ] Hold F at the motel bench. The pack bar fills in visible small steps (20 Hz; this is expected), Z/X change the mix, and packs show on the bench.
7. [ ] Pressing E on Marco after 20:00 does nothing. A full bag shows a note.
8. [ ] First order after the first pack: buzz, a customer at the drop, and the compass and marker follow it. Deliver: cash note, the customer disappears.
9. [ ] Phone: Tab, Q/E switches apps, Up/Down + Enter sets a job, Messages show Loc texts, unread badge clears.
10. [ ] Vending launder, Pike bribe (once a day), buy the garage, hire and restock Dex. Dex disappears when arrested.
11. [ ] Carry product near a cop: suspicion rises (Heat app). At 100, a cop says "hey", walks over, and you and the clock freeze. Then a found or clean note.
12. [ ] Shoot in view of a cop: WANTED, cops close in to about 16 m and shoot, the screen darkens and flashes, the music changes. Shooting **out of sight** of every cop must **not** make you wanted (H6). Break line of sight long enough and you hear starsCleared and see the "lost" note.
13. [ ] Down a cop: "Officer down" note, backup within about 1.5 s, the body falls and is gone after 10 s.
14. [ ] Health to 0: back at the motel, part of the dirty cash and the whole bag gone, clock about +2 h, Tess texts.
15. [ ] 22:00: summary. Enter: next morning with patrols respawned. Day 2 short of the debt: Over screen. Survive to day 7: Results.
16. [ ] P/Esc pauses (the clock stops), M mutes.
17. [ ] Profiler, 30 s of play: GC Alloc in `SnowGame.Update` should be near 0 B (F1/F2 leave about 100 B per frame). Most allocation should be in OnGUI.
