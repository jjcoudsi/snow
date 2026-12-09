# M1 legacy removal (gameplay-programmer: Sim side done; unity-specialist: Game side to do)

M1 is the only rule set now. In Sim, the 7-day debt run is gone: LegacyRun, LegacyText, LegacyRules, strikes, the Vince game over (debt short), the legacy blackout, the 08:00-22:00 day, and the legacy job list. The `LegacyRules` flags on EconomyRules, OrderRules and PoliceRules are gone too, with every branch they guarded.

So that HEAD keeps building, `Sim/Story/LegacyShim.cs` keeps the type names Game/* still uses:
- `LegacyRun`: reduced to Inbox, Board, `Record*`, FocusRaid and ActiveTarget. Every run entry point is now a no-op.
- `LegacyRules` and `LegacyText.Vince`: data stubs only.

Three Sim members are also marked SHIM: `EconomyRules.Legacy()`, `OrderRules.Legacy()` and `StoryState.Strikes`/`StrikeCause`. Delete the shim (step 7) once the edits below land.

## What changed in Sim (for reviewers)

| File | Change |
|---|---|
| `Sim/Story/LegacyRun.cs`, `LegacyText.cs`, `LegacyRules.cs` | deleted (replaced by `LegacyShim.cs`) |
| `Sim/Story/DayFlow.cs` | legacy constructor, `IsDayOver`, `Tick`, `NextMorning`, `BlackoutSkip` and `IsM1` removed |
| `Sim/Story/JobBoard.cs` | legacy `Build(...)` removed (M1 uses `BuildM1`); the HireDex/VisitDex fallback in `ActiveTarget` removed. `JobInputs` stays until Game stops passing it. |
| `Sim/Story/StoryBeats.cs` | `FlagId` uses a prebuilt table, so `BuildM1` allocates nothing per frame (it allocated 144 B before; the ported test caught it) |
| `Sim/Economy/EconomyRules.cs`, `Prices.cs`, `Wallet.cs`, `Product/Stash.cs`, `Product/Inventory.cs`, `Customers/Regulars.cs` | flag removed. Street spending is dirty only; prices, bag costs and valid cans all come from the product list. `Legacy()` is a SHIM returning `FromDefs(null)`. |
| `Sim/Customers/OrderRules.cs`, `OrderBoard.cs` | flag removed. `OrderBoard.M1` is now `Regulars != null`. `Legacy()` is a SHIM. |
| `Sim/Police/PoliceRules.cs` (+ comments in `PoliceState.cs`, `PoliceTypes.cs`) | flag and the whole W2-07 suspicion / wanted / stop path removed: `Tick`, `ResolveStop`, `ReportCrime`, `ReportSound` and `CallerInvestigate` always run M1 rules. The one-argument `ReportDeal(PoliceState)` and `GoHostile` are removed. |
| `Sim/Dev/DevCommands.cs` | falls back to `EconomyRules.FromDefs(null)` |

Tests:
- **Deleted:** `Story/LegacyRunTests.cs`, `Story/ReviewTests.cs` (W2-08), `Police/PoliceRulesTests.cs` and `Police/ReviewTests.cs` (W2-07). Also the legacy-parity cases in `Economy/ProductTests`, `WalletTests` and `ReviewTests` (W2-04), plus `Legacy*` cases in the M1, perception, regulars and day-flow suites. M1EconomyTests and the Perception* suites cover the same behaviour under M1 rules.
- **Rewritten on BuildM1:** `Story/JobBoardTests.cs`.
- **Moved:** the inbox test, to `Story/InboxTests.cs`.
- **Ported to data economics:** the OrderBoard delivery, Customers review, Dealer sale and Save `BusyState` tests. The save golden was regenerated: the values changed, the shape did not.

## Game edits for unity-specialist (exact)

1. **`Game/Core/SimHost.cs`**
   - Delete `enum SimMode`, `NextMode` and `Mode`.
   - Delete the fields `Legacy` and `Run`.
   - Delete the legacy half of `BuildRules`:
     - the `Econ`, `OrderRules` and `Legacy` blocks, and `Law = new PoliceRules(pt)`;
     - keep `RaidRules` (raids stay off until M4);
     - keep `CombatRules` only if something outside M1Run still reads it.
   - `NewGame`: always call `NewGameM1`; delete the legacy branch.
   - `NewGameM1`: delete `Run = new LegacyRun(...)`. The inbox is `M1.Inbox` and the day stats are `State.Story.Stats`.
   - `Playing`: `true`, or remove it.
   - `Board`: `M1.Jobs`.
   - `Bribe`, `VisitDealer`, `TickDealer`, `TickRaids`: replace each `Run.Record*` with a direct `State.Story.Stats` update, or drop it.
   - `TickRaids` and `ResolveStop`: delete `Run.AddStrike(...)`. In M1 a stop runs inside `M1Run.Tick` (RunStop → Caught.Busted), so `SimHost.ResolveStop` can go.
   - `Blackout()`: delete it (M1: KnockedOut through M1Run).
   - `NextDay()`: delete `Run.ContinueToNextDay` (M1 has no summary screen).
   - `Forward()`: `Run.Inbox.Send` becomes `M1.Inbox.Send`.
2. **`SnowGame.cs:279`**: delete the legacy tick (`sim.Run.Tick` / `sim.Run.Playing`). Line 275 becomes the only path.
3. **`Game/Debug/DevPanel.cs:82-83, 246`**: delete the rules toggle and `ToggleMode`. `Editor/SnowDevMenu.cs`: delete any legacy-mode menu item.
4. **`Game/UI/HudPresenter.cs`**
   - Lines 195-196: delete the legacy jobs (`Sim.Run.Jobs`, `Sim.Run.ActiveTarget`); keep the M1 branch at line 180.
   - Line 230: `Sim.Run.Inbox.MarkRead()` becomes `Sim.M1.Inbox.MarkRead()`, or remove it.
   - Line 321: delete the end-screen text (`Sim.Run.EndTextId`) and its scene.
   - Line 555: `LegacyText.Vince` becomes the literal sender id `"vince"` (or a Story constant).
   - Lines 581-610: delete the legacy bank card (debt row via `legacy.NextDebt`, strikes row `ui.legacy.heat.strikes`).
   - Line 646: delete the legacy title goal (`ui.legacy.title.goal`).
   - Lines 653-670: delete the legacy day-summary screen (`ui.legacy.summary.*`).
5. **`Game/World/InteractionSystem.cs`**
   - Lines 217-218: delete `Run.RecordSpent(PackCost)` and `Run.NotifyPacked()` (packing is free in M1; orders come from regulars).
   - Line 238: delete the garage purchase (`legacy.garage.bought`); the garage is M2.
   - Lines 252, 269: delete `Run.RecordSpent` / `RecordLaundered`, or write to `State.Story.Stats` directly.
   - Line 304: always `Sim.M1.Deliver`.
   - Line 307: delete `!m1 && _x.Cops.ReportDeal()`.
   - Line 274 (`legacy.dex.handed`, the hired dealer): delete together with the W2-06 dealer hand-over if design agrees (raids/dealer are M4).
6. **Remove the other `!IsM1` / `m1 ?` branches** once `IsM1` is always true:
   - `Game/Combat/CombatController.cs:103, 224`
   - `Game/Save/Autosaver.cs:42, 45`
   - `Game/UI/ArrestRing.cs:19`
   - `Game/World/StreetController.cs:52, 92`
   - `Game/World/WorldView.cs:96, 113`
   - `Game/Police/CopDirector.cs:60, 162`
   - `SnowGame.cs:116, 275`
7. **Then (gameplay-programmer):**
   - Delete `Sim/Story/LegacyShim.cs`, `EconomyRules.Legacy()`, `OrderRules.Legacy()` and `JobInputs`.
   - Delete `StoryState.Strikes`, `StrikeCause`, `RunEnd.DebtShort/BustedSearch/BustedRaid`, `DebtPaid`, `SummaryDue`, then regenerate the save golden (schema note in SaveCodecTests).
   - Delete the legacy-only EconomyRules fields that Game stops writing (`PackCost` soda, `GaragePrice`, `BlackoutDirtyLossBp`, `DealerCutBp`) and `PoliceTuning`'s legacy numbers.

## Strings (writer owns en.json)

**No code references these 26 ids now.** I checked them against every `.cs` file and every data json; none is built from a prefix. They are safe to delete:

`legacy.vince.inherit`, `legacy.tess.intro`, `legacy.vince.dueTonight`, `legacy.vince.next`, `legacy.tess.dex`, `legacy.tess.garage`, `legacy.tess.blackout`, `legacy.end.debtShort`, `legacy.end.bustedSearch`, `legacy.end.bustedRaid`, `legacy.end.won`, `legacy.job.raid`, `legacy.job.raid.sub`, `legacy.job.buy`, `legacy.job.buy.sub`, `legacy.job.pack`, `legacy.job.pack.sub`, `legacy.job.dex`, `legacy.job.dex.sub`, `legacy.job.hireDex`, `legacy.job.hireDex.sub`, `legacy.job.launder`, `legacy.job.launder.sub`, `legacy.job.debtToday`, `legacy.job.debtLater`, `legacy.job.debt.sub`.

**The other 80 `legacy.*` / `ui.legacy.*` ids** are still referenced by HudPresenter and InteractionSystem. They become unused after Game steps 4-5; rerun the check then.
