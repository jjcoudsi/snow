# W2-09 wiring notes (collected from the Wave 2 port reports)

All Sim modules run in legacy mode for W2-09: play must feel unchanged. M1 modes get switched on in Wave 3.

## State and clock
- One `GameState` (Sim/GameState.cs) owns everything: Wallet/Inventory/Stashes, `Customers`, `Police`, `Raids`, `Dealer`, `Story` (being added), `Saturation`, `PlayerState.PackProduct`.
- `state.Clock = rules.NewClock()` then `run.NewGame(q)` (Sim/Story/LegacyRun). A `FixedTicker` at 20 Hz drives the Sim; every fixed tick call `run.Tick(ticker.TickDt, q)`. This replaces the float `hour` code and `OrderBoard.Tick`.
- Legacy day logic must advance `GameClock`, never a float hour. Night and blackout are forward skips only.

## Economy / product (W2-04, M1-02)
- `EconomyRules.Legacy()` for now; copy SnowConfig values in (whole dollars, rates in basis points). `Wallet.Launder(id, clock.Day)`; legacy machine ids v1-v3. SnowGame keeps DayStats from result structs.

## Customers (W2-05)
- `new OrderBoard(s.Customers, OrderRules.Legacy(), s.Rng.Street, s.World)` (LegacyRun owns it). `NotifyPacked()` when a pack is made; `StartDay(now)` in the morning (after skipping the clock to 08:00). Delivery goes through `run.Deliver(...)`. Drive drop models from OrderAdded/OrderClosed events. Phone and drop lists use `FindLive`.

## Police (W2-07, M1-08)
- `PoliceRules` legacy mode. The Unity side fills `CopRecord.Sees`/`ClearLine` every frame (LOS raycasts). Call `ReportCrime`, `ReportDeal` (handing packs to the dealer, dropping an order), `CopDowned`, `ResolveStop`, `NewDay`. One star level in legacy: Stars = 1 while wanted.
- Police RNG stream goes into the save.

## Raids / dealer (W2-06; raids OFF)
- Each tick `AddStoredHeat` then `Tick`. On a SpawnSquad event call `SpawnSquad(door, stashPos)`; destroy models listed in `Despawned`. Dealer ported as today (texts `dealer.hired`, `dealer.jailed`).

## Story (W2-08)
- Strikes `run.AddStrike`, blackout `run.Blackout`, summary screen Enter `run.ContinueToNextDay`. Compass and phone use `run.Jobs(inputs)` / `run.ActiveTarget()`; `JobInputs` carries raid, dealer and nearest-machine data. Text events carry the message id in `Value`; args via `Inbox.FillArgs`; render with `Loc` (Sim/Text).

## Audio (M1-19)
- See docs/studio/wave3/M1-19-callsites.md. Sfx.cs is the facade; Game/Audio/* is sound-designer's.

## Art (M1-20)
- `SnowArt.DefaultSlot` add `sleeve` #e0802b, `cuff` #b85f18, `product`. `Town.SixPack` spawns `Prop_SixPack_<Product>` variants. FP_Fists at camera-local (0, -0.2, 0.4); punch by moving `HandR`; `KnuckleR` is the hit point. Interior child names are listed at the top of Tools/Blender/interiors.py.

## From the W2-08 review
- Stop calling un.Tick during a stop-and-search (today's clock froze then).
- Pass game.Story into LegacyRun so story state is saved.

