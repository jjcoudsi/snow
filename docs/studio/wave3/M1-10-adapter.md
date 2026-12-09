# M1-10 adapter spec: porting CopDirector onto CopBrain (for unity-specialist)

Author: ai-programmer (I own Sim/Police; I don't edit Game/*). Target: `Assets/SNOW/Scripts/Game/Police/CopDirector.cs`, plus small wiring in `Game/Core/SimHost.cs`.
Sim APIs used: `Sim/Police/CopBrain.cs` (ICopNav, ICopView, CopIntent, BrainInput, BrainResult, BrainTuning, CopBrain), `PoliceRules.ForM1`, `Sim/Nav/SidewalkGraph.cs` (`SimHost.Graph`), `Sim/Story/Caught.cs`.

## 0. The split

| | Sim (decides) | CopDirector (does) |
|---|---|---|
| Perception | `Sees`, meters, CopMode, stars, LKP, escape | Pos, Facing, ClearLine, WallsToPlayer (raycasts) |
| Brain | BrainState, one `CopIntent` per cop, backup timing, arrest, hit rolls | Movement along the intent, models, anims, tracers, sfx, bark playback, icons |
| Spawning | where a backup spawns (`BrainResult.SpawnPos`) | creates the model, then calls `CopBrain.AddBackup` |

CopDirector stops deciding anything: `NextNode`, the Hostile flank/aim switch, `FireStep`, `CopFire`, `CopSees`, `SpawnBackup`'s node pick and its accuracy formula all go.

## 1. SimHost wiring

Not present in Game/* today, so it has to be added: a `GameDefs` on SimHost, a `DayFlow` instance for `Caught`, `Motor.Teleport`, and a player-in-cover test. The names below are placeholders.

```csharp
// SimHost fields
public CopBrain Brain;
public Caught CaughtRules;          // Sim/Story/Caught.cs (not wired anywhere today)

// BuildRules / NewGame: M1 police rules instead of the legacy PoliceRules(pt)
GameDefs defs = /* the loaded data defs SimHost already uses for other Sim systems */;
Law = PoliceRules.ForM1(defs, State.Rng.Police);       // LegacyRules = false
var bt = BrainTuning.FromDefs(defs);
bt.PoliceDoor = PoliceDoorSim;                         // section 6
Brain = new CopBrain(Law.M1Tuning, bt, new GraphCopNav(Graph));
CaughtRules = new Caught(Snow.Sim.Story.CaughtRules.FromDefs(defs), /* the DayFlow instance */);
```

After a load, keep using `State.Rng.Police` (`Law.Rng = State.Rng.Police`), as `NewGame` already does.

## 2. ICopNav over SidewalkGraph (Runtime class, e.g. Game/Police/GraphCopNav.cs)

`SidewalkGraph` already has `Nearest`, `NodesWithin` and `PatrolStep` with the same meaning. It names node positions `Pos`, not `NodePos`, and has no intersection query (review A5). Intersections are the road crossings `(TownLayout.RoadX(i), TownLayout.RoadZ(j))`. Hold each one at its nearest graph node, which is a corner on the walk line, so the point is walkable.

```csharp
using System.Collections.Generic;
using Snow.Sim; using Snow.Sim.Nav; using Snow.Sim.Police;

public sealed class GraphCopNav : ICopNav
{
  readonly SidewalkGraph _g;
  readonly List<V2> _cross = new List<V2>(TownLayout.RoadXCount * TownLayout.RoadZCount);
  readonly List<int> _order = new List<int>(32);
  public GraphCopNav(SidewalkGraph g)
  {
    _g = g;
    for (int j = 0; j < TownLayout.RoadZCount; j++)
      for (int i = 0; i < TownLayout.RoadXCount; i++)
        _cross.Add(_g.Pos(_g.Nearest(new V2(TownLayout.RoadX(i), TownLayout.RoadZ(j)))));
  }
  public int Nearest(V2 p) => _g.Nearest(p);
  public V2 NodePos(int node) => _g.Pos(node);
  public int PatrolStep(int node, int cameFrom, IRandom rng) => _g.PatrolStep(node, cameFrom, rng);
  public int NodesWithin(V2 c, float r, List<int> into) => _g.NodesWithin(c, r, into);
  public int NearestIntersections(V2 p, int count, List<V2> into)
  {
    into.Clear(); _order.Clear();
    for (int k = 0; k < _cross.Count; k++) _order.Add(k);
    _order.Sort((a, b) => V2.Distance(_cross[a], p).CompareTo(V2.Distance(_cross[b], p)));   // 20 items; no alloc after warm-up
    for (int k = 0; k < count && k < _order.Count; k++) into.Add(_cross[_order[k]]);
    return into.Count;
  }
}
```

`PatrolStep` must get the police RNG (`BrainInput.Rng`), never `_x.Rng()`, so that saves and replays stay deterministic.

## 3. ICopView

The view test is "could the player's camera see this ground point". Spawns and despawns hide from it (fairness rule 5).

```csharp
sealed class CameraCopView : ICopView
{
  public Camera Cam; public System.Func<Vector3, Vector3, bool> LineBlocked;   // _x.LineBlocked
  public bool InView(V2 p)
  {
    var w = new Vector3(p.X, 1.0f, p.Z);
    var v = Cam.WorldToViewportPoint(w);
    if (v.z <= 0f || v.x < -0.05f || v.x > 1.05f || v.y < -0.05f || v.y > 1.05f) return false; // behind or off-screen (5% margin)
    if (v.z > 120f) return false;                                                               // beyond draw distance
    return !LineBlocked(Cam.transform.position, w);                                             // occluded = hidden
  }
}
```

Test at head height (1.0-1.6 m), not the feet. A cop whose head pops over a wall counts as seen.

## 4. The fixed tick (20 Hz), in this order

```csharp
readonly List<CopIntent> _intents = new List<CopIntent>(16);

public void FixedTick(float dt)
{
  Sim.Hits.Tick(dt);
  FillPerception();                                   // Pos, Facing, ClearLine, WallsToPlayer. NOT Sees (Sim output in M1)
  var p = PlayerInput();                              // + M1 fields, below
  var r = Sim.Law.Tick(Sim.Police, dt, p, Sim.Events);   // perception, stars, search, escape, Known
  if (r.StopDue) ResolveStop();
  var w = new BrainInput { Day = Sim.Clock.Day, PlayerSpeedMps = _x.Motor.Speed, PlayerInCover = PlayerInCover(), /* new: true behind a cover volume; false until one exists */
                           View = _view, Rng = Sim.State.Rng.Police };
  var b = Sim.Brain.Tick(Sim.Police, dt, p, w, Sim.Events, _intents);
  foreach (var it in _intents) Apply(it);             // section 5
  if (b.SpawnBackup) SpawnBackupAt(b.SpawnPos);       // section 7
  if (b.Arrested) OnArrested(b.ArrestCopId);          // section 8
}
```

`FillPerception` in M1:
- Keep `Rec.Pos`, `Rec.ClearLine = !LineBlocked(eye, playerChest)` and `Rec.Facing = (sin yaw, cos yaw)`.
- Add `Rec.WallsToPlayer`: the number of wall hits on the cop-to-player ray, capped at 2, or -1 if unknown.
- Delete the `Rec.Sees = ...` line. `Awareness.UpdateSight` writes Sees from the range, cone, Known and ClearLine.
- Down cops: `ClearLine = false`.

Add these to `PlayerInput()`:
- `Crouched`
- `Trespassing`
- `LightsOut`
- `Aiming` and `AimDir`
- `InAlley`: inside an alley volume
- `DoorHideUnseen`: inside a door-hide interior that no cop saw the player enter. Latch it when you enter: true if no cop `Sees` on that frame.
- `Still`: `_x.Motor.Speed < 0.1f`

## 5. Intent handling: one `CopIntent` per cop per fixed tick

Look up the agent by `it.CopId`. Cache the intent on the agent; per-frame `Tick(dt)` interpolates movement between fixed ticks.

| Field | Runtime action |
|---|---|
| `Despawn` | The record is already removed by the brain. Destroy the model, `Sim.Hits.Remove(id)`, `Agents.RemoveAt`. Skip the rest. |
| `Teleport` | `c.Pos = ToUnity(TeleportTo)`, warp the model and NavMeshAgent, drop the cached path. The record is already moved. |
| `Repath` | Drop the cached path and request a new one to `MoveTo` this tick. |
| `Move` | Path to `MoveTo` (`TownNavMesh.TryPath`; the straight-line steering of today is the fallback), at `Speed` m/s. Stop when within `StopAt` of `MoveTo`; that is player separation, so don't push into him. Re-request the path when `MoveTo` moves more than 1 m. If `Move` is false, stand. |
| `Face` | Yaw toward `FaceAt`. This overrides the movement heading, so a cop can strafe while facing. |
| `Aiming` | `m.aiming = true` (the telegraph pose; it must render on that same tick). |
| `Fire` | `Sfx.PlayAt("copShot", muzzle)`. Tracer from the muzzle along `TracerDir` (ground plane, from cop to player, already bent 4-12 deg on a miss), with length = distance + 4 m. On a miss, 60% chance of `nearMiss` near the camera, as today. On a hit, the tracer ends at the player's chest. |
| `Damage` | If `> 0`: `_x.Combat.TakeHit(it.Damage, HitMath.PipAngleDeg(playerPos, camFwd, copPos))`. Do this per intent, for the pip direction. Don't also apply `BrainResult.Damage`: that is the same total. |
| `Melee` | The baton swing anim and sfx; the damage is in `Damage` above. |
| `Arrest01` | The cuff progress ring over the player (0..1). Show the max over all cops. |
| `Bark` | `Sfx/Voice.PlayAt(Loc id it.Bark, cop head)`. The brain also pushes a `SimEvent.Sound` with the same id, so play only one of them. |
| `Icon` | The head icon (`CopIcon` → sprite). HUD A4: derive "sees you, white eye" from `Rec.Sees` when `Icon == None`. |
| `State` | Read-only, for the anim set (run in Chase/Hold/SearchLkp, walk otherwise) and the debug overlay. |

Cops in `Down` and `Raid` keep today's code paths: fall, cart-off after 10 s, and the raid walk to `RaidTo`. The brain returns `State = Down/Raid` with no Move for them.

## 6. BrainTuning.PoliceDoor value

Use the same spot the raid squads spawn at, just outside the station door:

```csharp
var pd = _x.Town.buildings["police"];
V3 PoliceDoorSim = GameContext.ToSim(pd.door + new Vector3(0, 0, pd.outward));   // y = 0
```

Set it once in `BuildRules` / `NewGame`, before the first `Brain.Tick`. It is the fallback for the backup spawn, the stuck reposition and the despawn walk. With the default (0,0,0), cops would go to the map origin.

## 7. AddBackup

```csharp
void SpawnBackupAt(V3 at)
{
  int id = Sim.State.World.AllocateId();
  var rec = Sim.Brain.AddBackup(Sim.Police, id, at);  // Hostile, IsBackup, Brain = Chase
  Spawn(GameContext.ToUnity(at), CopMode.Hostile, id); // existing overload: record exists, just the model + Hits
}
```

The brain does all of this: the cop cap (9, counting KO'd bodies), the responder count, the ≥ 30 m and out-of-view rule, and the period (12 s at ★2, 8 s at ★3). Don't add any distance check of your own. Remove `SpawnBackup()` and the legacy `r.SpawnBackup` branch.

Baseline patrols: `SpawnPatrols()` should use `Sim.Brain.Tuning.Baseline(day)` (3 on days 1-2, 4 from day 3) instead of `copsStart + copsPerDay`. It should spawn them on graph nodes (`Graph.Pos(node)`), out of view if possible.

## 8. Arrest → Caught outcome (GAME_PLAN 7.5)

`BrainResult.Arrested` fires once, after a 1.6 s tackle within 1.9 m by a cop that sees the player, at ★1-2. At ★3, cops shoot instead; there, Caught comes from HP 0 → `CaughtKind.KnockedOut` on the combat side.

```csharp
void OnArrested(int copId)
{
  var res = Sim.CaughtRules.Apply(CaughtKind.Arrest, Sim.Wallet, Sim.Bag, Sim.Clock, Sim.Police.Known,
                                  /* time-skip listeners, as sleep uses */ null, Sim.Events);
  Sim.Law.Clear(Sim.Police, Sim.Events);   // stars 0, stand down (res.StarsAfter == 0)
  Sim.Police.Known = res.KnownAfter;       // ≥ 0.7
  ClearHostiles();                         // backup cops despawn out of view on the next ticks (stars 0)
  _x.Motor.Teleport(SpawnPoint(res.WakeAt));   // "police_station" (arrest) / "motel_room_7" (KO)
  _x.Ui.ShowCaught(res);                   // fade + summary card; the CaughtOutcome event carries the cue
}
```

The `TimeSkip` is already applied by `Caught.Apply` through `DayFlow`. Don't advance the clock again. Clean cash, stashes and the pistol are untouched by design.

## 9. Lint literal (CopDirector.cs:196) for unity-specialist

Line 196 is the only player-facing literal left in my area:

```csharp
_x.Hud.Note("They found the special cans. Seized. Strike " + Sim.Story.Strikes + "/" + Sim.Legacy.Strikes + ".", Palette.Alert);
```

- Suggested new id `note.search.found` = `"They found the special cans. Seized. Strike {strikes}/{max}."`, for the writer to add to en.json. Then the call becomes `_x.Hud.Note(Loc.Format("note.search.found", _args.Clear().Set("strikes", Sim.Story.Strikes).Set("max", Sim.Legacy.Strikes)), Palette.Alert);`.
- The better option in M1: strikes are gone (GAME_PLAN 7.5: "No strikes"). A found search at 0★ is `Caught.Busted`, so route `ResolveStop`'s found branch to `Sim.CaughtRules.Busted(...)` and use the existing `cop.search.found.a` / `.b` bark plus the Caught summary. Then no new id is needed.
- Either way, lower `LiteralRatchet` in `tests/Snow.Sim.Tests/Text/LocLintTests.cs` by 1 in the same commit.
- I did not add a `PoliceText` const for it: a Sim reference to an id that en.json lacks would fail `ReferencedIdsExistInEnJson`.

Related: `cop.dropIt.a` and `cop.patrol.a` (CopBrain barks) are in `KnownMissing`. The writer should either add them or tell me to switch to `cop.3.dropIt.a` and drop the patrol bark.

## 10. Done checks for the port
- The CopBrainReviewTests run unchanged. In play, the HUD debug overlay shows BrainState and Icon for every cop.
- No `UnityEngine.Random` or `_x.Rng()` in any cop decision. Cosmetic jitter (tracer spread, near-miss sfx) may use the FX RNG.
- Bot soak with the real NavMesh: no cop with `Move` makes less than 0.2 m of progress for 3 s (the brain repaths at 1.5 s and repositions at 2.75 s).
