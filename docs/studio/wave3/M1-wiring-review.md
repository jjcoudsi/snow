# M1 game wiring review (lead-programmer)

Scope: `feat/empire-m1` at `670b063`, Game code changed since `978a505`. Files: `Game/Core/SimHost.cs`, `M1Driver.cs`, `Game/World/M1Interactions.cs`, `TalkController.cs`, `StreetController.cs`, `InteractionSystem.cs`, `Game/Combat/CombatController.cs`, `Game/Save/Autosaver.cs`, `Game/UI/UiDriver.cs`. I traced the opening against `Sim/Story/M1Run.cs`, `Opening.cs`, `StageGate.cs` and `Dex.cs`, and followed `SnowGame.cs` and `WorldView.cs` where the call order mattered. Read only: I edited no code. Note that `SimHost.LoadM1` no longer exists. The load path is now `SimHost.Load` (`SimHost.cs:61`).

## Checks (run on a `git archive HEAD` copy, with `Library/ScriptAssemblies` and the nunit package copied in)

- `tests/shadow-compile.cmd`: `SHADOW COMPILE: PASS (Parity, Player, Editor, EditorScripts)`
- `tests/run.cmd`: `Passed!  - Failed: 0, Passed: 1631, Skipped: 5, Total: 1636` / `RUN: PASS`

Note on the copy: a bare archive fails the Parity step until `Library/PackageCache/com.unity.ext.nunit@*` is present. That failure comes from the environment, not from the code.

## Critical

**C1. The game throws a NullReferenceException at boot and never starts.** Location: `Game/World/WorldView.cs:120`, reading `SimHost.cs:109`, during `SnowGame.Awake` → `ResetRun` (`SnowGame.cs:114-115`).
`View.ResetRun()` runs before `Sim.NewGame()`. `MakeSpots` calls `LeftyDoor.SetOpen(_x.Sim.LeftyOpen)`, and `LeftyOpen => State.Dex.FirstFrontRepaid` is read while `State` is still null. `BuildLeftyDoor` returns non-null because `Resources/Art/Int_LeftyDoor.fbx` exists. Awake therefore aborts, `Sim.State` stays null, and `Update`/`OnGUI` return early forever, which leaves a blank screen. This was introduced in `93421e8`.
Fix (either one):
- `public bool LeftyOpen => State != null && State.Dex != null && State.Dex.FirstFrontRepaid;`
- or, better, move `_x.View.ResetRun()` after the `Sim.NewGame/Load` line in `SnowGame.ResetRun`. The door also re-syncs every frame at `WorldView.cs:223`.

**C2. Saving after beat 17 loses the stage-2 gate talk, so chapter one can never be finished.** Location: `Sim/Story/M1Run.cs:115, 293, 498, 503`.
- `_gateTalk` is a plain field and is not saved.
- `StageGate.Check` fires beat 17 once, at any hour, and raises an autosave (`Opening.cs:433`).
- The talk itself waits for 17:00.
- After any load in that window (the autosave written at beat 17, Continue, or a manual slot), `_gateTalk` is null. `TalkToDex` then returns null, `GateTalkPending` is false, `Check` never fires again, and `FinishGate` is unreachable.
`_paybackTalk` has the same flaw, but that one only loses flavour (see L1).
Fix (Sim owner): derive the talk from saved state. In `TalkToDex`, return `Conversation.Gate` when `Opening.Fired(Beat.StageGate) && Opening.State.GateChoice == 0 && Clock.MinuteOfDay >= GateTalkFromMinute`. Make `GateTalkPending => Opening.Fired(Beat.StageGate) && Opening.State.GateChoice == 0`, and drop `_gateTalk`. Add a test: fire the gate, run a SaveCodec round-trip, build a new M1Run, set the clock to 17:00, and expect `TalkToDex == Gate`.

## High

**H1. A caller still dialling when the player loads or starts a new game blocks every save for the rest of the session.** Location: `StreetController.cs:61`, `Sim/UI/UiRouter.cs` (`Reset` → `Sale.Close()`), `Sim/UI/SaleModel.cs` (`Close` keeps `Deal`).
- `Close()` only sets `Panel`, so `SaleModel.Deal` stays in `Dialing`.
- The new `M1Run.Deal` is null, so nothing ticks that deal any more, and `SaleModel.Tick` returns early because the panel is not open.
- `UiRouter.CallerDialing` stays true, so `SaveGateInput.CallerDialing` blocks autosaves and manual saves until the game restarts.
Fix: add `SaleModel.Reset()` that nulls `Deal` and clears `_closedBy` and `_hold`. Call it from `UiRouter.Reset` and from `StreetController.ResetRun` in place of `Close()`.

## Medium

**M1. A loaded run never calls `M1.Start`.** Location: `SimHost.cs:64, 89`.
A save whose `OpeningState.Started` is false never starts the opening: `Opening.Tick` returns early, so `OpeningTexts` never fires. That covers any pre-M1 save that migrates in, and any state missing the `Opening` block (it defaults to `new OpeningState()`). With no `OpeningTexts`, `TalkToDex` stays null, Dex never gives the front, and the opening soft-locks. `M1Run.Start` already does nothing on a started run.
Fix: call `M1.Start(Events)` in `Adopt` unconditionally.

**M2. Beat 4 (Sandals Steve) is not wired.** Nothing in Game handles the `spawn.steve` cue, and `M1Run.SellToSteve` has no caller. The opening still moves forward through a normal pedestrian sale (`Opening.cs:199`), but `hint.firstSale` sends the player toward a buyer who never appears, and the guaranteed first sale is missing.
Fix (unity-specialist): on a Note event with cue `Opening.CueSpawnSteve`, walk a pedestrian up to the player. E on him calls `M1Run.SellToSteve(zone, events)`.

**M3. `StreetController.Settle` re-implements `M1Run.Settle`.** Location: `StreetController.cs:340-355` vs `M1Run.cs:638-651`.
It does the bag take, `Street.Settle`, the note, `Opening.OnSale`, `Director.NoteBeat` and `Regulars.OnStreetSale` itself. This mutates Sim state directly instead of going through M1Run, and the two copies will drift apart.
Fix (Sim owner, then Game): add a public `M1Run.SettleSale(StreetDealState d, in PolicePlayerInput pin, EventQueue ev)` that returns whether a cop saw the sale. StreetController then calls only that.

**M4. The day-start autosave never fires.** Location: `Autosaver.cs:34`.
`OnDayStart` has no caller anywhere.
Fix: report `DayTick.Resets > 0` in `M1TickResult` (for example `DayStarted`), and have `M1Driver.FixedStep` call `_x.Save.OnDayStart()`. Alternatively, M1Run can set `_autosave` on a reset.

**M5. Heal rules are bypassed.**
- `M1Driver.cs:59` heals after every Wake, but `M1Run.AfterCaught` deliberately does not heal on Busted (`M1Run.cs:451`).
- `M1Interactions.cs:123` heals after any sleep, ignoring `SleepResult.HealFull`.
Fix: drop `_x.Combat.ResetHealth()` in both places. `PlayerCombat` belongs to the Sim, which has already applied the rule; the HUD reads `Fighter.Health`.

## Low

- **L1.** `_paybackTalk` is lost on load, and lost if the player walks away (`TalkToDex` consumes it at `M1Run.cs:496`). The player then never sees the next product's price line. Derive it from state the same way as C2, or accept the loss.
- **L2.** `Autosaver.cs:30`: the no-views fallback passes `inTalk: false`. Pass `_x.Talk.Active`.
- **L3.** `StreetController.cs:173-177`: if `Sale` is null (no HudOwner), `OpenDeal` has already set `M1Run.Deal` and no panel opens. `CanDeal` then stays false, so selling is dead. Check `Sale != null` before `Approach`/`OpenDeal`.
- **L4 (per-frame allocations).**
  - `TalkController.Draw` (lines 100-114) builds `"name." + Speaker` and calls `Loc.Format` on every repaint. Cache the strings when `_line`, `_choice` or `_replying` change.
  - Sim side: `Dex.HoldsProduct` is called every tick (`M1Run.cs:282`), and both it and `MercyNetWorth` `foreach` over an `IReadOnlyList<StashState>`, which boxes the enumerator. Use an index loop.
- **L5 (direct Sim calls from Game).**
  - `InteractionSystem.cs:176-178` calls `Bench.MixDown`, `MixUp` and `Cancel`. `M1Run.MixUp`/`MixDown` exist; M1Run already cancels the bench.
  - `InteractionSystem.cs:193` calls `Stash.Interact` directly.
  - `StreetController.cs:303` calls `Hits.Hit` directly.
  - `CombatController.cs:231` writes `Player.Health` every frame; `M1Run.Mirror` already does this.
  - `CopDirector.cs:331` draws from `Rng.Police` in the Runtime, which breaks the Sim stream's determinism.
  - Route all of these through M1Run commands.
- **L6.** `M1Interactions.PromptKey` (lines 36-45) leaves bag and stash contents out of the cache key. The Dex prompt can therefore show stale mercy state for up to 5 game minutes. Add `Bag.PackCount` and the loose-can count.
- **L7.** `M1Interactions.cs:155` ignores the `FinishIntro` result. A `BagFull` or `NotYet` result fails silently. The talk is offered again, so the opening does not lock, but show a note.
- **L8.** `StreetController.cs:174`: a robber roll whose `OpenDeal` returned null for another reason (deal already open) becomes a robber with nothing stolen. Harmless.
- **L9.** Dropped robber loot (`StreetController.Loot`) is not saved. Saving while it is on the ground loses those packs. Either gate saves on `Loot.Count > 0` or accept the loss.

## Verified OK

- **Opening path.** The intro talk is offered again after a drop or a load (`Opening.cs:249-256`). The front works: a new game's bag is empty and gives 4 packs. Selling works through pedestrians; `M1Run.Deal` clears on Closed at the next tick, so `CanDeal` comes back. Repayment works in part or in full, using dirty cash only. The mercy front prevents a broke soft-lock. Beat 12 fires on both routes, by payment and through the take cut. Lefty opens. Dex's hours (07:00-23:00) cover the 17:00 gate window. Outside C2, the path from new game to the stage-2 gate has no lock.
- **Talk input.** `Cancel` always calls `Router.TalkEnded`. Walking off or pressing Q cancels the talk; `Finish` ends it before the callback runs. `ResetRun` cancels the talk (`InteractionSystem.cs:30`). The router ignores E and Q on the Talk layer, so they are not handled twice. Esc pauses during a talk and resumes correctly. Nothing gets stuck.
- **Autosave gating.** Autosave is held during a talk, a sale, a dialling caller, stars, a search or a stop (`SaveGate.From`, `UiRouter.BuildGateInput`). The beat-3 autosave is written after the talk closes.
- **Load path.** RNG streams come back from the save (`SaveCodec.cs:109`). The controllers reset after `Sim.Load`. `SpawnPatrols` clears the saved cop records, so cops are not added twice. The policy and the transient `AutosaveDue` reset, so loading does not trigger an immediate re-save.
- **Money.** No sign errors in prompts or notes: launder clean out, Pike's fee, partial payback, sale net of Dex's cut, order pay.
