# SNOW — Architecture

Owner: producer, from technical-director (authority on tech), lead-programmer, engine-programmer, unity-specialist, devops-engineer, ui-programmer, unity-ui-specialist, security-engineer, network-programmer and tools-programmer reports. Nothing here has been compiled; every Unity-side claim **needs a Unity test**.

## 1. Platform
- Unity **6000.6.12f1**, URP 17.6.0, Input System 1.20.1, Windows desktop, single player.
- M1 settings: **Input System only** (W2-10); Gamma colour space in M1, **Linear at M2 start**; post-processing on (M1-21).
- Packages to add (needs James, Q1): `com.unity.ai.navigation` 2.0.17, `com.unity.test-framework`, an IDE package. Nothing else in M1: **no Newtonsoft, no Addressables, no DOTS, no Cinemachine**.
- Company/product name (Q2) must be set before the first save ships; `persistentDataPath` depends on it.

## 2. Layers

```
Assets/SNOW/Scripts/
  Sim/        asmdef Snow.Sim        noEngineReferences: true   — rules, numbers, state. Pure C# 9, netstandard2.1.
  (root), Game/  asmdef Snow.Runtime refs Snow.Sim, Unity.InputSystem, URP (+ Unity.AI.Navigation)
  Editor/     asmdef Snow.Editor     Editor only, refs Snow.Runtime, Snow.Sim
tests/        dotnet solution outside Assets (NUnit): Snow.Sim (links Sim/**/*.cs), Snow.Sim.Tests, Snow.Sim.Runner
```

**Rules**
1. `Sim` never references `UnityEngine`; a ShadowCompile test enforces it. Sim uses its own `V2`, `SimRandom`, `GameClock`.
2. **SnowGame is the composition root** and the only `MonoBehaviour.Update` in gameplay (target < 300 lines). Controllers are plain classes with `Init(...)` and `Tick(dt)`.
3. **Runtime → Sim:** commands (`sim.Economy.TryBuy(...)`, `sim.Deal.Offer(...)`) and one per-tick `PerceptionSnapshot` (what each cop can see/hear; built by Runtime raycasts).
4. **Sim → Runtime:** read-only `GameState` plus a `SimEvent` queue drained once per frame (texts, notes, cues, stars changed, orders, dispatch, search area, item bought, saved).
5. **Fixed 20 Hz Sim tick** with an accumulator; rendering interpolates. Frame `dt` is clamped to 0.25 s; pause and focus loss stop the accumulator.
6. **Ids, never object references** in state (`orderId`, `customerId`, `copId`, `spotId`); **enums, never mode strings**.
7. All randomness through named `SimRandom` streams (`world`, `street`, `events`, `combat`, `police`, `story`; more can be added by name), saved with the game. Cosmetic randomness (`fxRng`) is separate and never saved.
8. Money is `long` whole dollars. Spending rejects zero and negative amounts (no NaN is possible with integers); every wallet call returns a result.
9. Co-op readiness (network-programmer's six rules): `PlayerState[]` (length 1), commands carry a player index, no statics in Sim, deterministic tick, events not callbacks, state serialisable. No networking code.
10. No per-frame allocations in Tick/HUD paths (jobs, look target, bench key, OnGUI strings): pooled lists, compare-before-set.

**Dependency order inside Sim:** Core ← Defs ← Economy ← Product ← {Customers, Police, Combat, Player} ← {Raids, Story, Events} ← UI models ← Save ← Dev.

## 3. Modules

| Sim module | Contents | M |
|---|---|---|
| `Sim/Core` | `V2`, `SimRandom` (PCG32 streams), `EventQueue`, `SimEvent`, `GameClock`, `FixedTicker`, `Json` (reader/writer), `Tuning` | M1 |
| `Sim/GameState.cs` | the whole saveable state; `PlayerState[]` | M1 |
| `Sim/Defs` | `ProductDef`, `CustomerDef`, `WeaponDef`, `PoliceDef`, `EventDef`, `ProductCatalog`, `DefsLoader` | M1 |
| `Sim/Economy` | `Wallet`, `Laundering`, `Prices` (pack price, saturation) | M1 |
| `Sim/Product` | `Inventory`, `PackItem`, `PackingStation`, `Stash` | M1 |
| `Sim/Customers` | `StreetDeal`, `Pedestrians` (pool + types), `Regulars`, `OrderBoard`, `Trust` | M1 |
| `Sim/Police` | `Awareness`, `WantedSystem`, `Search`, `Escape`, `Known`, `CopBrain`, `CopAccuracy` | M1 |
| `Sim/Combat` | `Health`, `HitRegistry`, `Loadout`, `SpreadModel` | M1 |
| `Sim/Nav` | `SidewalkGraph` (nodes, edges, A*) | M1 |
| `Sim/Story` | `Dex`, `StoryBeats`, `Opening`, `Inbox`, `JobBoard`, `StageGate`, `DayFlow`, `Caught` | M1 |
| `Sim/Raids` | `RaidSystem` (ported, fixed, flag off) | M1 port / M4 on |
| `Sim/Events` | `EventDirector`, M1 events | M1 |
| `Sim/UI` | `PhoneModel`, `SaleModel`, `MenuModel`, `FocusStack`, `CursorPolicy`, `SaveGate`, `HudSnapshot` | M1 |
| `Sim/Text` | `Loc`, pseudo-locale | M1 |
| `Sim/Save` | `SaveData`, `SaveCodec`, `SaveMigrator`, `SaveValidator` | M1 |
| `Sim/Dev` | `DevCommands`, `BalanceLog` | M1 |
| `Sim/Save/SaveData.cs` (version constants) | `CurrentGameVersion = "0.1.0-dev"`, `CurrentSchema = 1` (there is no `Sim/GameVersion.cs`) | M1 |
| `Sim/Crew`, `Sim/Property`, `Sim/Vehicles`, `Sim/Casino`, `Sim/Production` | — | M2-M5 |

**Police port deviations (W2-07, accepted):** besides "instant wanted needs line of sight" (BUGS H6), raid cops count as crime witnesses and turn hostile within 60 m like any cop (police half of BUGS C1; W2-06 turns the whole squad); stand-downs also zero each cop's `Lost` timer.

| Runtime (`Scripts/` root + `Game/`) | Contents |
|---|---|
| `SnowGame.cs` | composition root, Update, accumulator, scene state |
| `Game/Player` | `PlayerMotor`, `PlayerLook` |
| `Game/Combat` | `HitscanWeapon`, `Melee`, `WeaponFeel`, `ViewModelRig`, `Hittable` |
| `Game/Police` | `CopAgent` (NavMesh or graph steering, stuck watchdog), `CopDirector` (spawn out of view, despawn), `PerceptionProbe` (raycasts → snapshot) |
| `Game/World` | `Interactable`, `InteractionSystem`, `TownNavMesh`, `WorldView` |
| `Game/Save` | `SaveStore` (files), `SettingsStore` |
| `Game/UI` | `*Presenter.cs`, `Views/*` (UI Toolkit) |
| `Game/Fx` | `EffectPool`, `MoodDirector` |
| `Game/Audio` | `MusicSynth`, `MusicDirector`, `AudioBus` |
| `Game/Settings` | `Settings`, rebinding persistence |
| `Game/Debug` | `DevPanel` (IMGUI, dev builds only), `UnityDevWorld` |
| root (kept) | `SnowConfig.cs` (feel/visual tuning only), `SnowTypes.cs` (Unity-side view types), `Town.cs`, `Person.cs`, `Shapes.cs`, `SnowArt.cs`, `Sfx.cs`, `SnowInput.cs` |

## 4. Interfaces (lead-programmer; signatures are the Wave 2 contract)

```csharp
namespace Snow.Sim {
  public interface IRandom { float Next01(); int Range(int minIncl, int maxExcl); }
  public interface IWorldQuery { bool LineOfSight(V2 from, V2 to); V2 PlayerPos { get; } }

  public enum SimEventKind { Note, Text, Sound, StarsChanged, OrderAdded, OrderClosed, ItemBought,
                             Dispatch, SearchArea, CaughtOutcome, Saved, BeatFired }
  public readonly struct SimEvent { public readonly SimEventKind Kind; public readonly int Player; /* -1 = all */
                                    public readonly string From, Text, Cue; public readonly int Value; public readonly V2 Pos; }
  public sealed class EventQueue { public void Push(SimEvent e); public int Drain(List<SimEvent> into); }

  public interface IWallet {
    long Dirty { get; } long Clean { get; }
    bool TrySpend(long amount, bool cleanOnly = false);   // false on <= 0 or insufficient
    void Earn(long dirtyAmount);
    long Launder(string machineId, long maxAmount);        // capped per machine per game day
    void NewDay(int day);
  }
  public interface IInventory {
    int Capacity { get; } IReadOnlyList<PackItem> Items { get; }
    bool TryAdd(PackItem item); bool TryTake(Predicate<PackItem> match, int count, List<PackItem> taken);
    bool CarryingProduct { get; }
  }
  public interface ICustomerService {
    IReadOnlyList<Order> Open { get; }
    void Tick(float dt, GameClock clock);
    DealResult Deliver(int orderId, IInventory bag, IWallet wallet);
    int TrustOf(string customerId);
  }
  public interface IWantedSystem {
    int Stars { get; } float Known01 { get; } V2 LastKnownPos { get; } float HideProgress01 { get; }
    void ReportCrime(CrimeKind kind, V2 where, int witnessCopId);   // -1 = unwitnessed → investigate only
    void Tick(float dt, in PerceptionSnapshot seen);
    bool Bribe(IWallet wallet);                                     // Pike: 0 stars, once per day, $150 clean
  }
  public interface IStory { void Tick(float dt, GameState s); void OnEvent(in SimEvent e, GameState s); IReadOnlyList<Job> Jobs(GameState s); }
  public interface ISaveCodec { SaveData Capture(GameState s); GameState Restore(SaveData d, ProductCatalog cat); }
}
```
(Changes from lead's draft: money `int` → `long` (D34); `Suspicion01` replaced by per-cop awareness in the snapshot (D22); `Bribe` takes the wallet; extra event kinds.)

`PerceptionSnapshot` (built by Runtime each tick): per cop `{ copId, pos, facing, seesPlayer, distance, hears: SoundKind }`, player `{ pos, eyeHeight, crouched, sprinting, heldSlot, inAlley, inInterior, inTrespass }`.

## 5. Data formats
- Content JSON in `Assets/SNOW/Resources/Data/` (loaded via `Resources.Load<TextAsset>` in Runtime, by path in dotnet tests): `products.json`, `customers.json`, `police.json`, `weapons.json`, `events.json`, `dex.json`, `tuning.json`, `strings/en.json`.
- Ids are `snake_case`, never renamed once shipped (renames = new id + migration). `DefsValidationTests` checks references, ranges and that every string key exists.
- Example:
```json
{ "id": "street_cut", "nameKey": "product.street_cut", "bagCost": 130, "cansPerBag": 12,
  "pricePerCan": 22, "quality": 2, "streetDemand": 0.70, "heatMul": 1.0,
  "bandColor": "#c9b38a", "stage": 1 }
```
- **Single source:** rules numbers live in JSON; `SnowConfig` keeps only feel/visual values (FOV, bob, recoil, colours). Duplicate fields in `SnowConfig` are removed in Wave 3 as each system moves.
- Strings: `en.json` flat map `"dex.open.01": "SUNNY. come outside."`; `Loc.T(key, args)`; pseudo-locale `xx` swaps letters for accented ones, pads text by about 35% and brackets it, for layout tests.

## 6. Save format
- Folder `Application.persistentDataPath/saves/`: `slot1.json`..`slot3.json`, `auto_a.json`, `auto_b.json`, each with `.bak`; `settings.json` beside the folder.
- Envelope:
```json
{ "schemaVersion": 1, "gameVersion": "0.1.0-dev", "savedUtc": "2026-12-08T20:14:03Z",
  "playSeconds": 1834, "label": "Day 2 · 21:40 · $612",
  "rng": { "seed": "hex16", "streams": { "<name>": "state16:inc16", … } },  "state": { … GameState … }, "crc32": "9a1c33f0" }
```
- Writer: hand-written JSON (`Sim/Core/Json`), invariant culture, stable key order. **No BinaryFormatter, no type-name handling, no reflection-based polymorphism.**
  - **Accepted deviation (W2-11):** the envelope is hand-written, but `state` is written by a field walker (`Sim/Save/StateJson.cs`) over the public fields of the declared, concrete `[Serializable]` types, in declaration order. No type names, no polymorphism, no dictionaries. Missing keys keep `NewGame` defaults; unknown keys are ignored. `Assets/SNOW/link.xml` preserves `Snow.Sim` so IL2CPP stripping cannot remove the fields. `GameStateShapeTests` guards the shape.
  - Tests: the frozen `tests/fixtures/save_v1.json` must load, keep every value it had, and give an idempotent load→save→load→save. `tests/fixtures/save_golden.json` is the exact bytes of today's shape. Regenerate it on purpose after a field change with `set SNOW_UPDATE_GOLDEN=1 && dotnet test tests/Snow.sln -c Release --filter Name=GoldenMatchesCurrentShape` (PowerShell: `$env:SNOW_UPDATE_GOLDEN=1`).
- Atomic write: write `slotN.json.tmp` → `Flush(true)` → `File.Replace(tmp, slotN.json, slotN.json.bak)`.
- Load: size cap 2 MB; parse; CRC check; `SaveMigrator` chains v1→vN; `SaveValidator` clamps/repairs (money ≥ 0, stars 0-3, ids exist, clock monotonic); on failure try `.bak`; never throws to the game — returns `LoadResult { ok, reasonKey }`.
- Saved: wallet, inventory, stashes, orders, trust, Dex state/Bond/owed, story flags, clock (absolute sim seconds + sub-tick remainder, with ticksPerDay; the remainder is rescaled if `clock.daySec` changes; `GameClock.ToJson` → `{"totalSeconds","subTick","ticksPerDay"}`), Known, RNG states, outfit, settings-free. **Not** saved: cop/pedestrian positions (respawned at 0 stars; save only allowed when calm).
- Fixtures: `tests/fixtures/save_v1.json`; each schema bump adds a fixture and a migration test.

## 7. UI
- UI Toolkit: `Resources/UI/SnowPanel.asset` (PanelSettings, ScaleWithScreenSize 1920×1080, match height), `SnowUiCatalog.asset`; UXML/USS in `Assets/SNOW/UI/`. Three UIDocuments: Hud (sort 0), Overlay (10), Menus (20).
- Presenter pattern: `HudPresenter` builds `HudSnapshot` from `GameState` + world facts, views compare-before-set. `FocusStack` decides which layer gets input; `CursorPolicy` locks/unlocks.
- IMGUI only in `Game/Debug/DevPanel` (dev builds). `HudOwner` flag (F9) switches old/new HUD until M1-17 sign-off, then the IMGUI HUD is deleted.

## 8. Tests and tooling
- `tests/run.cmd` → `dotnet test tests/Snow.Sim.Tests` (NUnit) and `dotnet run --project tests/Snow.Sim.Runner -- --runs 1000` (balance gates). dotnet SDK 8 is installed.
- Unity EditMode/PlayMode smoke tests only if the Test Framework package is approved.
- Dev commands (dev builds only): `stars N`, `cash dirty N`, `skipto <beat>`, `spawn buyer|haggler|robber|caller`, `known 0.9`, `raids on`.

## 9. Wave 3 file ownership (one owner per file)
Anything not listed: ask lead-programmer, who assigns it before anyone edits. Shared files are **lead-programmer only**; others request changes.

| Path | Owner |
|---|---|
| `Scripts/SnowConfig.cs`, `Scripts/SnowTypes.cs` | lead-programmer |
| `Assets/Scenes/**`, `ProjectSettings/**`, `Packages/**`, all `*.asmdef` | lead-programmer |
| `Sim/Core/**`, `Sim/GameState.cs`, `Sim/Defs/**` | lead-programmer |
| `Scripts/SnowGame.cs`, `SnowGame.Play.cs`, `SnowGame.Feel.cs` (until deleted by W2-09) | unity-specialist |
| `Scripts/SnowInput.cs`, `Assets/SNOW/Resources/Input/**`, `Game/Settings/**` | unity-specialist |
| `Resources/Data/*.json` (not strings) | systems-designer (economy-designer edits money keys via systems-designer) |
| `Resources/Data/strings/en.json` | writer |
| `Sim/Text/**`, Loc lint tests | localization-lead |
| `Sim/Economy/**`, `Sim/Product/**` | gameplay-programmer |
| `Sim/Customers/Regulars.cs`, `OrderBoard.cs`, `OrderRules.cs`, `Trust.cs` | gameplay-programmer |
| `Game/Core/SimHost.cs`, `Game/Core/M1Driver.cs`, `Game/Core/GameContext.cs` | unity-specialist |
| `Game/World/M1Interactions.cs`, `Game/World/StreetController.cs`, `Game/World/TalkController.cs` | unity-specialist |
| `Game/UI/UiDriver.cs`, `Game/UI/ArrestRing.cs` | unity-specialist |
| `Sim/Customers/StreetDeal.cs`, `Pedestrians.cs` | ai-programmer |
| `Sim/Combat/**`, `Game/Combat/**`, `Game/Player/**`, `Game/World/Interactable.cs`, `Game/World/InteractionSystem.cs`, `Game/World/WorldView.cs` | gameplay-programmer |
| `Sim/Story/**` | gameplay-programmer |
| `Sim/Police/**`, `Sim/Raids/**`, `Game/Police/**` | ai-programmer |
| `Sim/Nav/**`, `Game/World/TownNavMesh.cs`, `Scripts/Town.cs`, `Game/Fx/EffectPool.cs` | engine-programmer |
| `Sim/Save/**`, `Game/Save/**` | engine-programmer |
| `Sim/UI/**`, `Game/UI/*Presenter.cs` | ui-programmer |
| `Game/UI/Views/**`, `Assets/SNOW/UI/**`, `Resources/UI/**`, `Scripts/SnowGame.Hud.cs` | unity-ui-specialist |
| `Scripts/Person.cs`, `Scripts/SnowArt.cs`, `Scripts/Shapes.cs`, `Editor/SnowArtImport.cs`, `Assets/SNOW/Art/**` | technical-artist |
| `Game/Fx/MoodDirector.cs`, `Game/Fx/MoodProfiles.cs`, `Game/Fx/SirenRig.cs`, `Assets/SNOW/Rendering/**` | unity-shader-specialist |
| `Scripts/Sfx.cs`, `Game/Audio/**`, `Assets/SNOW/Audio/**` | sound-designer |
| `Sim/Events/**` | live-ops-designer |
| `Sim/Dev/DevCommands.cs`, `Game/Debug/**`, `Editor/SnowDevMenu.cs`, `Editor/SnowSetup.cs` | tools-programmer |
| `Sim/Dev/BalanceLog.cs`, `tests/Snow.Sim.Runner/**` (not EscapeLab) | analytics-engineer |
| `tests/Snow.Sim.Runner/EscapeLab.cs`, `Assets/SNOW/Prototypes/**` | prototyper |
| `tests/*.sln`, `tests/*/**.csproj`, `tests/run.cmd`, `.gitignore`, `tools/build.cmd` | devops-engineer |
| `tests/Snow.Sim.Tests/**` | the owner of the module under test (test files mirror module folders) |
| `SaveData.CurrentGameVersion` (the version string in `Sim/Save/SaveData.cs`; the rest of the file is engine-programmer's), `CHANGELOG.md` | release-manager |
| `docs/GAME_PLAN.md`, `docs/ROADMAP.md`, `docs/ARCHITECTURE.md`, `docs/BUGS.md` | producer |
| `docs/studio/wave3/<task>.md` | that task's test owner |

- Save limits (M1-15 security review): each wallet field is clamped to 10^12 on load; a save naming more than 64 RNG streams is refused; newer-version saves are refused without touching .bak.
