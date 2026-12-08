# lead-programmer — Wave 1

**Summary**
- `SnowGame` is one 1,880-line partial class (4 files) with about 120 fields shared by every system. Rules, Unity calls, UI text and sounds sit together in the same methods. Below is where each piece goes, split into 11 Sim modules and 9 Unity-side areas.
- The rules move into `Assets/SNOW/Scripts/Sim/`, an assembly with `noEngineReferences: true`, so the compiler blocks any UnityEngine code there. The Unity side keeps the physics, view models, IMGUI and spawning, and talks to Sim through 4 small interfaces plus an event queue.
- Wave 2 is 12 small extraction steps. After each one the build must compile, pass a 5-minute smoke test and have green EditMode tests. Behaviour changes on purpose only in step 8 (raid bug fixes) and in steps 2 and 5 (RNG streams). Nothing here has been compiled or run, so all of it needs a Unity test.

## 1. Where today's code belongs

| Module | Fields today | Methods today (file) |
|---|---|---|
| **Player** | `cc, pos, vel, yaw, pitch, crouch, bob, onGround, fov, worldMask` | `BuildPlayer, PlacePlayerAtMotel, UpdatePlay` (movement block, lines 160-204), `UpdateCamera, Blocked, LineBlocked` (Play) |
| **Combat** | `health, hurtT, slot, ammo, reloadT, fireT, flashT, punchT`, the whole Feel.cs state (`recoilP/Y, bloom, aim, springs, fireBuf, hitT, hitKind`), the view-model transforms | `Fire, Punch, HurtCop, StartReload, FireClick, RaySphere, RayBox, BlackOut, Tracer, Puff, UpdateEffects` (Play); everything in Feel.cs |
| **Economy** | `dirty, clean, vendUsed, stats` | `Spend, SpendClean, Money`, the `vend` case of `Interact` |
| **Product** | `invCans, invPacks, mix, packT` | `PackValue, ProductOnYou`, the packing block (Play 206-228), the `supplier` case |
| **Customers** | `orders, nextOrder, orderId, firstOrder, drops, CUSTOMERS` | `MakeOrder, RemoveOrder, MakeDrops`, the `drop` case, order expiry (Play 262-268) |
| **Police** | `susp, wanted, lostT, backupT, searchT, searchCop, cops, bribed` | `SpawnCop(s), NextNode, CopSees, AnyCopSees, GoHostile, UpdateCops, CopFire, ResolveSearch, Face`, suspicion and backup (Play 316-370), the `police` case |
| **Raids** | `raid`, `Stash.heat` | heat and raid block (Play 287-314), `ResolveRaid` |
| **Crew** | `dealer` | the `dealer` case, the dealer tick (Play 270-285) |
| **Property** | `stash` | `MakeStashSpot`, the `stash` case, `UpdateBenches` |
| **Story** | `texts, unread, activeJob, day, hour, t`, debt and strike state (`rep, strikes, debtPaid, endText, score`) | `Say, Jobs, ActiveTarget, EndDay, StartNextDay, DebtOn/DebtTotal/NextDebt, ResetRun` opening texts |
| **Save** | none | none |
| **UI** | `notes, phoneOpen/App/Sel/Raise, intensity, beat, damageFlash, style`, colours | all of Hud.cs, `AddNote`, phone input (Play 113-131), `GoTo, OrbitCamera, UpdateWorldVisuals` |

`SnowTypes.cs` mixes Sim data (`Stash, Order, Job, Dealer, Text, DayStats`) with Unity data (`Spot, Cop, Effect, Note` hold `Transform`, `Person`, `Color` or `GameObject`). The Sim data moves into Sim. The Unity data stays in `SnowTypes.cs`.

## 2. Proposed modules (M1 = Milestone 1, later = M2+)

**Assemblies.** `Scripts/Sim/Snow.Sim.asmdef` sets `noEngineReferences: true`. `Scripts/Snow.Game.asmdef` sits at the Scripts root and references Sim. `Scripts/Editor/Snow.Editor.asmdef` is Editor-only. `Assets/SNOW/Tests/EditMode/Snow.Sim.Tests.asmdef` holds the tests and needs the `com.unity.test-framework` package added to `Packages/manifest.json`, which is not there today.

| Path under `Scripts/Sim/` | Class / interface | M1? |
|---|---|---|
| `Core/V2.cs, SimRandom.cs, EventQueue.cs, GameClock.cs, Tuning.cs` | `struct V2` (ground plane x,z), `IRandom`, `EventQueue`, `GameClock`, plain tuning records | M1 |
| `GameState.cs` | `GameState` (root: one field per module state) | M1 |
| `Economy/Wallet.cs, Laundering.cs` | `Wallet : IWallet`, `LaunderService` | M1 |
| `Product/ProductDef.cs, Inventory.cs, PackingStation.cs` | `ProductDef`, `ProductCatalog`, `Inventory`, `PackItem {ProductId, Quality}` | M1 (2 products) |
| `Customers/CustomerDef.cs, OrderBoard.cs, StreetDeal.cs, Trust.cs` | `ICustomerService` | M1 (3 trusted customers + street) |
| `Police/Suspicion.cs, WantedSystem.cs, CopBrain.cs, Awareness.cs` | `IWantedSystem`, `CopBrain` (pure state machine) | M1 for stars 1-3, later for 4-5 |
| `Combat/Health.cs, WeaponDef.cs, Loadout.cs, SpreadModel.cs, CopAccuracy.cs` | `Loadout` (fists from the start, pistol bought later) | M1 |
| `Property/Property.cs` | `PropertyState {Id, Owned, Stock, Heat}` (replaces `Stash`) | M1 for the motel; garage later |
| `Raids/RaidSystem.cs` | `RaidOutcome {Seized, Clean, FendedOff}` | later (M4); fixed in Wave 2 but turned off in M1 |
| `Crew/CrewMember.cs, DealerRoute.cs` | today's `Dealer`, generalised | later (M2) |
| `Story/StoryBeats.cs, Inbox.cs, JobBoard.cs, DexOpening.cs` | `IStory` | M1 |
| `Save/SaveData.cs, SaveMigrator.cs` | `SaveData` DTO, `int Version` | M1 |
| `Vehicles/`, `Casino/` | none yet | later (M3, M5) |

The core interfaces, kept to the minimum:

```csharp
namespace Snow.Sim {
  public interface IRandom { float Next01(); int Range(int minIncl, int maxExcl); }
  public interface IWorldQuery {            // implemented on the Unity side (physics, NavMesh)
    bool LineOfSight(V2 from, V2 to);
    V2 PlayerPos { get; }
  }
  public enum SimEventKind { Note, Text, Sound, StarsChanged, OrderAdded, OrderClosed, ItemBought }
  public readonly struct SimEvent { public readonly SimEventKind Kind; public readonly string From, Text, Cue; public readonly int Value; }
  public sealed class EventQueue { public void Push(SimEvent e); public int Drain(List<SimEvent> into); }

  public interface IWallet {
    int Dirty { get; } int Clean { get; }
    bool TrySpend(int amount, bool cleanOnly = false);
    void Earn(int dirtyAmount);
    int Launder(string machineId, int maxAmount);      // returns clean amount gained
    void NewDay();
  }
  public interface IInventory {
    int Capacity { get; } IReadOnlyList<PackItem> Items { get; }
    bool TryAdd(PackItem item); bool TryTake(Predicate<PackItem> match, int count, List<PackItem> taken);
    bool CarryingProduct { get; }
  }
  public interface ICustomerService {
    IReadOnlyList<Order> Open { get; }
    void Tick(float dt, GameClock clock);               // spawns and expires orders
    DealResult Deliver(int orderId, IInventory bag, IWallet wallet);
    int TrustOf(string customerId);
  }
  public interface IWantedSystem {
    int Stars { get; } float Suspicion01 { get; } float Known01 { get; } V2 LastKnownPos { get; }
    void ReportCrime(CrimeKind kind, V2 where, bool witnessed);
    void Tick(float dt, in PerceptionSnapshot seen);    // seen: per-cop sight flags, filled on the Unity side
    void Bribe(int stars);
  }
  public interface IStory { void Tick(float dt, GameState s); void OnEvent(in SimEvent e, GameState s); IReadOnlyList<Job> Jobs(GameState s); }
  public interface ISaveCodec { SaveData Capture(GameState s); GameState Restore(SaveData d, ProductCatalog cat); }
}
```

**Unity side** (`Scripts/Game/`): `SnowGame.cs` (composition root and scene flow, target under 300 lines) · `Player/PlayerMotor.cs, PlayerLook.cs` · `Combat/HitscanWeapon.cs, Melee.cs, WeaponFeel.cs` (today's Feel.cs) · `Combat/ViewModelRig.cs` · `Police/CopAgent.cs` (NavMeshAgent and model), `CopDirector.cs` (spawning, `UnityWorldQuery`) · `World/Interactable.cs, InteractionSystem.cs` (replace `Spot.kind` strings) · `World/TownNavMesh.cs` (runtime bake; needs the `com.unity.ai.navigation` package) · `Save/SaveStore.cs` (JsonUtility, `persistentDataPath`, atomic write) · `UI/HudPresenter.cs, PhonePresenter.cs, HudView*` · `Fx/EffectPool.cs`. `Town, Person, Shapes, SnowArt, Sfx, SnowInput` stay as they are.

## 3. File ownership (Wave 3)

| Owner | Files |
|---|---|
| lead-programmer | `SnowConfig.cs, SnowTypes.cs, Sim/GameState.cs, Sim/Core/*`, every `*.asmdef`, `Assets/Scenes/*`, `ProjectSettings/`, `Packages/` |
| gameplay-programmer | `Sim/Economy, Product, Customers` (except `StreetDeal`), `Combat, Property, Story` · `Game/Player/*, Combat/*, World/Interact*` |
| ai-programmer | `Sim/Police/*`, `Sim/Customers/StreetDeal.cs`, `Sim/Raids/*` (later) · `Game/Police/*`, street NPC brains |
| engine-programmer | `Sim/Save/*` · `Game/Save/SaveStore.cs, World/TownNavMesh.cs, Fx/EffectPool.cs`, `Town.cs, Person.cs, Shapes.cs, SnowArt.cs, Sfx.cs, SnowInput.cs` |
| ui-programmer | `Game/UI/*Presenter.cs`, `SnowGame.Hud.cs` (the IMGUI fallback until it is deleted) |
| unity-ui-specialist | `Game/UI/Views/*`, `Assets/SNOW/UI/*` (UXML/USS or prefabs, fonts, icons) |
| tools-programmer | `Assets/SNOW/Tests/**`, `Scripts/Editor/*`, `Game/Debug/DevPanel.cs` (cheats: give cash or stars, skip time), `Tools/SimRunner/` (headless balance runs) |
| unity-specialist | `Game/SnowGame.cs` (bootstrap, timeScale, cursor), URP and quality assets, profiling passes |

Rule: you edit only files you own. If you need a change in someone else's file, ask the owner, who makes it in their next commit. A change to `GameState`, `SnowConfig` or `SnowTypes` goes through lead-programmer as one PR per wave, batched.

## 4. Wave 2 extraction plan (lead-programmer, one commit per step)

Gate after every step: Unity compiles with 0 new warnings, the EditMode tests are green, and the **smoke run** passes: start the game, buy a bag, pack, deliver 1 order, get searched, shoot or punch a cop, lose the chase, launder, and play to 22:00.

| # | Step | Moves | Behaviour change |
|---|---|---|---|
| 0 | Baseline | Tag `pre-split`, write the smoke checklist, add the test framework package | none |
| 1 | Assemblies | Add the 4 asmdefs. Keep every `.meta` with its file: Unity finds scripts by GUID, so the scene's `SnowGame` reference survives | none |
| 2 | Core | `V2, IRandom, EventQueue, GameClock`. Split the RNG into `simRng` and `fxRng` | different random sequence (that is intended) |
| 3 | Events | Rule code calls `events.Push` instead of `Say`, `AddNote` and `sfx.Play`. `SnowGame` drains the queue into notes, texts and sfx each frame | none |
| 4 | Economy | `Wallet` holds whole dollars as `int` and replaces `dirty/clean/Spend/SpendClean/vendUsed` | rounding only |
| 5 | Product | `Inventory` and `PropertyState` replace `invCans/invPacks/Stash`. One product, and quality is today's `mix` | none |
| 6 | Customers | `OrderBoard` plus `CustomerDef` data for today's 8. The look stays on the Unity side, keyed by id | none |
| 7 | Police rules | `Suspicion` and `WantedSystem`, with `wanted == Stars > 0` for now. Pure cone math from `CopSees` and `CopAccuracy` | none |
| 8 | Raids | `RaidSystem` fixes LP-01 and LP-02 and gets tests | fend-off now works |
| 9 | Combat rules | `Health, Loadout, SpreadModel`. A config flag `startWithPistol=true` keeps today's loadout | none |
| 10 | Story and jobs | `JobBoard` becomes pure. Debt, strikes and the 7-day run are isolated in `Story/LegacyRun.cs` so Wave 3 can delete them in one commit | none |
| 11 | Save | `SaveData` round-trips `GameState` (tests only, no UI yet) | none |
| 12 | Unity split | Move the partials into `PlayerMotor, WeaponFeel, InteractionSystem, CopDirector, HudPresenter` | none |

Each extracted module comes with at least 3 tests (normal case, edge case, regression case), written before its call sites are switched over.

## 5. Code-review rules

1. No `using UnityEngine` in `Sim/`. The asmdef enforces it, and reviewers reject `#if` workarounds.
2. Sim never reads input, time or physics directly. `dt`, `IWorldQuery` and `PerceptionSnapshot` come in from the Unity side.
3. No new string modes. Use `enum CopState`, `enum InteractKind` and so on, replacing `mode == "raid"` and `kind == "stash"`.
4. Money is `int`. Save DTOs use `List<>` and public fields, never `Dictionary`, because JsonUtility can't serialise it. Every save field is versioned.
5. Every tuning value comes from `SnowConfig` or a data asset. No new magic numbers in rule code.
6. No allocation in per-frame paths: no `new List` in `Update` or `OnGUI`, and cache `Jobs()` and `LookTarget()` once per frame.
7. Methods stay at 40 lines or fewer, with cyclomatic complexity of 10 or less. Public API gets `///` docs.
8. UI only reads state, through presenters, and changes things only through commands such as `ICustomerService.Deliver`.
9. Each PR stays inside one owner's files. It must state the smoke run done and the tests added, and must not claim it runs without a Unity test.
10. All product content stays abstract: products have ids, prices, heat and quality only.

## 6. Bugs found while mapping (all need a Unity test to confirm)

| ID | Sev | File:line | Steps | Impact | Suggested fix |
|---|---|---|---|---|---|
| LP-01 | High | SnowGame.Play.cs:579 (also 318, 573) | Shoot the raid squad | Raid cops are skipped by `GoHostile`, `AnyCopSees` and the notice check, so they never fight back | Let raid cops turn hostile when attacked |
| LP-02 | High | SnowGame.Play.cs:311-312 | Kill all 3 raid cops | `arrived` only checks cops whose mode is `"raid"`, so dead cops count as arrived: product is seized and a strike is added | No living squad → `FendedOff` |
| LP-03 | Medium | SnowGame.cs:108, Feel.cs:76-78 | Fire shots, then compare orders | One `System.Random` drives both the rules and the visual feel, so every shot changes later order and customer rolls. The game can't be replayed or tested the same way twice | Split into `simRng` and `fxRng` |
| LP-04 | Medium | SnowGame.Hud.cs:92,97; SnowGame.cs:483; Play.cs:161 | Normal play | `Jobs()` and `LookTarget()` build new lists 3 or more times a frame, and OnGUI runs at least twice a frame. That means GC spikes | Cache once per frame |
| LP-05 | Low | SnowGame.cs:505 | Normal play | The bench key string is rebuilt every frame | Rebuild only when stock changes (dirty flag) |
| LP-06 | Low | SnowGame.Play.cs:485 | Punch a cop at distance 0 | `d / dist` gives NaN, so the punch misses | Guard `dist < 0.01` |
| LP-07 | Low | SnowGame.Play.cs:551, SnowGame.cs:148 | Look at a cop | Shirt is `#3b4f84`, but the art bible says `#2d3e6b` | Use one palette constant |

## Open questions
1. With no debt deadline, what happens at 22:00 in M1: sleep at the motel (which would also be the save point), or a clock that never stops?
2. Raids in M1: turned off until M4 (my proposal), or kept for the motel stash?
3. Saving: autosave plus saving at the motel bed only, or save anywhere? Saving while wanted is the hard case.

## Depends on
technical-director (sign-off on the asmdef split and the Sim boundary) · game-designer (M1 numbers for products, trust, stars and awareness) · qa-lead (the smoke checklist and test plan) · ux-designer (HUD spec for ui-programmer and unity-ui-specialist) · devops-engineer (running EditMode tests in CI) · level-designer (NavMesh areas and hiding spots)
