# Bigger Bayview (wave 6, level-designer)

James, after a playtest: "the map is so small and stupid". This doc measures the M1 town, sets a target, lays out the new districts, and records what the first pass (in code now) does and what is left.

**Summary**
1. M1 Bayview had about **208 x 148 m** of walkable town (about 0.03 km²), **12 blocks**, **11 buildings**, and took **45 s to walk across** (27 s sprinting). Every escape route was 60-110 m long.
2. First pass (in code, not committed): the grid grew around the untouched core to **346 x 268 m** (about 0.093 km², **3.0x** the area), with **42 blocks** and about **60 structures**. It now takes **75 s to walk across** (44 s sprinting) and 133 s to walk corner to corner. There are three new districts: **Palm Strip** (west), **Old Side** (north) and **Gull Point** (east docks).
3. Every M1 beat stays where it was: motel and Room 7, Dex, Pike, Lefty, Marco, vending machines, drops. The new districts are covered by the NavMesh, the sidewalk graph (cops, pedestrians, searches) and the cop patrol nodes, because they are all built from the same grid.
4. Next: give each district its own building variants from `buildings.py` (list in section 6), give the districts their own demand zones, fix the footstep surfaces, then do a 4x pass (Saltworks north or a longer Boardwalk).

## 1. Measurements: M1 Bayview (before)

| | M1 (before) | Wave 6 first pass |
|---|---|---|
| Road grid | 5 x 4 roads, x 0..184, z 0..120 | 8 x 7 roads, x -46..276, z -120..120 |
| Walkable rectangle (inside the walls) | x -12..196, z -12..136 (shore) = 208 x 148 m | x -58..288, z -132..136 = 346 x 268 m |
| Area | 30,800 m² | 92,700 m² (**3.0x**) |
| Blocks (46 x 40 m pitch, 37 x 31 m kerb) | 12 (11 buildings + park) | 42 (2 parks, 3 container yards, 1 gas station) |
| Buildings | 11 | 11 core + 12 reused models + 5 warehouses + 1 gas kiosk + 21 houses |
| Walk / sprint across (4.6 / 7.8 m/s), W-E | 45 s / 27 s | 75 s / 44 s |
| Walk across, N-S | 32 s | 58 s |
| Corner to corner along streets | 356 m, 77 s | 614 m, 133 s |
| Sidewalk graph corners | 80 | 224 (plus mid-block nodes) |
| Cop patrol nodes (`Town.nodes`) | 80 | 224 |
| Street lamps | 20 | 56 |

## 2. Target

- **This pass: 3x area**, as fog-limited content (fog ends at 240 m, so the far districts read as "more town over there").
- **Next pass: 4x**: either a fourth row north (Saltworks edge, road z -160) or a Boardwalk that runs the full 346 m with a second pier at Gull Point. Decide after James plays the 3x town.
- Keep GAME_PLAN 3's rule: grow the grid, never rebuild it. Blocks stay 46 x 40 m so every Blender building fits its block exactly.

## 3. Layout

```
 z\x  -46      0       46      92      138     184     230     276
-120 ==+=======+=======+=======+=======+=======+=======+=======+==   bluffs past the north wall
       |DRIFTWD|house x3|house x3|PUB WRK|house x3| WH bay1| yard  |
 -80 ==+=======+=======+=======+=======+=======+=======+=======+==        PALM STRIP = col -46..0
       | GAS   |house x3|GULLPARK|PALM CT|house x3| yard  | WH bay2|       OLD SIDE   = rows z<0, x 0..184
 -40 ==+=======+=======+=======+=======+=======+=======+=======+==        GULL POINT = cols 184..276
       |PLAZA  |house x3|KWIK   |house x3|HRBRVW |HRB AUTO| WH bay3|  q
   0 ==+=======+=======+=======+=======+=======+=======+=======+==   u
       |TACOS  | motel | diner | apts  |garage | WH bay4|COLD STR|  a
  40 ==+=======+=======+=======+=======+=======+=======+=======+==   y  east sea
       |PAWN   |laundro| PARK  |police | apts2 | yard  | WH bay5|
  80 ==+=======+=======+=======+=======+=======+=======+=======+==
       |BOWL   |arcade | shops |church | depot | CRAB  | yard  |
 120 ==+=======+=======+=======+=======+=======+=======+=======+==
        palms   beach, huts, billboard   pier x120  | quay, containers, bollards
 136 ~~~~~~~~~~~~~~~~~~~~~~~~~~~~ sea ~~~~~~~~~~~~~~~~~~~~~~~~~~~~~
```
Block indices are full-grid `(i, j)`: i 0..6 west to east, j 0..5 north to south. The M1 core is i 1..4, j 3..5, so core block `(ci, cj)` is `(ci+1, cj+3)` (`TownLayout.CoreI0/CoreJ0`).

### 3.1 Districts

| District | Where | Character | Police (proposed) | Sells into (until it has its own zone) |
|---|---|---|---|---|
| Sunrise Row, Fountain Square, Boardwalk, Depot Flats, Pier | M1 core, unchanged | as GAME_PLAN 3 | as GAME_PLAN 3 | themselves |
| **Palm Strip** | west column, road x -46 | Faded commercial strip: Driftwood Inn, Gas-N-Go, Palm Plaza, Taco Loco, Lucky Pawn, Bowl-O-Rama. Neon, cars, late-night | medium | `boardwalk` (busy, commercial) |
| **Old Side** | three rows north of road z 0 | Small pastel houses with backyards, Gull Park with the can monument, Kwik Stop, Palm Court and Harbor View apartments, Public Works yard | low (residential) | `sunrise_row` |
| **Gull Point** | two columns east of road x 184, two waterfronts | The docks: Gull Point Freight warehouses (bays 1-5), container yards, Harbor Auto, Gull Point Cold Storage, Crab Shack, concrete quay with bollards | low by day, rising at night (M4: raids) | `depot_flats` |

Canon fit (world-builder wave 1): Gull Point was the off-map east warehouse district (M4), and now it is walkable early, empty of story. The Bluffs stay off-map to the west (the new grassy ridges past the west wall are their foot). Saltworks stays north, past the Old Side.

### 3.2 Street grid
- One uniform grid, 9 m roads, 3.5 m sidewalks, kerb slabs on every block: the same rules the Sim graph and NavMesh were built and tested on.
- **Main streets:** road z -40 (Old Side's main street: houses face it from both sides, and Gull Park sits on it), road x -46 (the strip), road x 230 (the docks spine), and the beach road z 120, now 346 m long.
- The town ends in land, not a sand void: grass bluffs past the north and west walls, sea past the east quay and the south beach.

### 3.3 Landmarks (orientation from anywhere)
| Landmark | Where | Seen from |
|---|---|---|
| Fountain with the giant can (M1) | core park | core |
| Gull Park can monument (3.4 m blue can on a plinth) | (69, -60) | down road z -40 and x 46/92 |
| Gull Point Cold Storage (reused depot model) | block (6,3) | the beach road, the quay |
| Gas-N-Go canopy (red fascia) | block (0,1) | the strip |
| Container stacks on the quay | x 205 / 228 / 262, z 132 | the beach, the pier |
| Palm Court and Harbor View (12 m and 11 m apartment blocks) | Old Side | over the motel row roofs |

### 3.4 Chase routes (new)
| # | Route | Path | Sight-line breaks | Ends at |
|---|---|---|---|---|
| R5 Backyards | Motel front (23, 33) | north over road z 0, between two Old Side houses (1.8 m gap), along the backyard, out the hedge gate | house corners, 1.7 m hedge | Gull Park crowd, or the next block's backyards |
| R6 Container Maze | Depot (161, 110) | east over road x 184 into the Crab Shack apron, north into yard (5,4), through the empty slots | 2.6-5.2 m container stacks, 3.5 m aisles | far side of yard (5,4), then the warehouse bay 4 apron |
| R7 Quay Run | Pier foot (118, 128) | east along the beach, onto the quay, behind the quay containers, north up the east quay | quay containers, Cold Storage corner | east quay (out of patrol density) |
| R8 Strip Loop | Taco Loco (-23, 30) | north up the strip, around the gas kiosk, through the canopy | kiosk, pumps (1.7 m), parked cars | Palm Plaza, back into Sunrise Row from the west |

All routes run 80-160 m: longer than M1's 60-110 m. That is right for 2-3 stars. One star should still end inside one district.

### 3.5 Hiding spots (new)
- **Backyards** (7 house blocks x 1 each): enclosed by houses on the street side and a 1.7 m hedge at the back, with 3 entrances each (two house gaps and the hedge gate). Every wall is above the 1.5 m sight line.
- **Container yards** (3 blocks): rows of 1-2 high stacks with seeded empty slots. A "lose them in the maze" space, and the best fit for the alley modifier when gameplay adds alley volumes here.
- **Warehouse aprons** behind pallet stacks (small cover, no hiding modifier yet).
- Not yet: door-hide interiors in the new districts (Taco Loco and Lucky Pawn are the first candidates).

### 3.6 Sight lines
- Long axial views on purpose: road z -40 runs from the strip to the docks (322 m, fog-limited); road x 92 runs from the Old Side north road to the pier. A cop at a crossing sees far down a street, but the blocks are solid. Chases are still about corners, now with more corners.
- The police station sight cone (no-sell zone) is unchanged. The Old Side is the low-heat place to sell, 1-2 blocks from the motel.

### 3.7 M1 beats
Untouched: motel and Room 7 (its exit self-check sees only the motel and its own block), Dex at the motel lot, Pike at the station, Lefty behind the arcade, Marco on the pier, vending machines v1-v3, every drop. No story point is placed in the new districts in this pass. M1 balance does not depend on them: pedestrians spawn within 45 m of the player wherever they are.

## 4. Coverage of the systems (what the first pass changed)

| System | Data it reads | Covers the new districts? |
|---|---|---|
| NavMesh (`TownNavMesh.TownBounds`) | `TownLayout` road extents | yes, automatically (the bounds follow the grid) |
| Sidewalk graph (`TownGraph`, cops' patrol, search sweeps, pedestrians' walk) | `TownLayout` | yes: 224 corners, every block ringed |
| Cop patrol nodes (`Town.nodes`, `CopDirector.NextNode`) | `Town.GX/GZ` | yes |
| Pedestrian spawns (`StreetController.NearNode`) | graph nodes within 45 m of the player | yes |
| Street events (`events.json` places) | zone labels only | yes (new districts report their M1 zone) |
| Demand saturation zones (`StreetController.ZoneAt`) | `TownLayout.DistrictAt` and `ZoneOf` | yes, mapped onto the 4 M1 zones |
| Footstep surface (`PlayerMotor.SurfaceAt`) | `Town.RX/RZ` (core only) | **no**: new roads and kerbs sound like sand. One-line fix for gameplay-programmer: use `Town.GX/GZ` |
| Ambience (`Sfx` zone mix) | core road z values | partly: beach by z works everywhere, but the north and park beds are core-only |

## 5. Performance plan (GTX 1660 @ 1080p60)

- **No streaming.** Everything in the town is static and goes into the one `SnowArt.BatchStatic` pass, as before. Cars, palm crowns, doors and people stay out of the batch, as before.
- **Visible budget** (ART_BIBLE_C 3.3: 2 M tris, 1,500 draw calls). Fog ends at 240 m and shadows at 80 m, so from any street you see 1-2 districts. Estimates for the worst view (the beach road looking along x):
  - Buildings: 23 Blender models x ≤ 20 k LOD0 tris, with LOD1 past the LOD distance. That is about 250 k tris visible worst case.
  - Houses, warehouses, containers: low-poly rounded boxes (`seg` 3). That is about 150 k tris for all 30 new blocks.
  - Draw calls: static batches split by material. The town uses about 25 triplanar materials plus flat colours, so expect 300-500 batched draws plus about 30 cars x 3-5 and 23 TextMesh signs. That is inside 1,500.
- **Colliders:** about 600 box colliders, all static. Physics cost is negligible.
- **NavMesh bake** is synchronous at load, from the physics colliders. M1 baked in well under a second. At 3x the area, expect about 3x the time (watch the `[TownNavMesh] baked in N ms` log line). If it passes about 1.5 s, switch to `NavMeshBuilder.UpdateNavMeshDataAsync` behind the loading fade, or bake per district tile.
- **Startup:** the town is built in code at load (no scene). Building 30 more blocks adds about 1,500 GameObjects before batching. Watch the frame-0 hitch.

## 6. Reuse vs new building variants

**Reused now** (core model + new sign; the town materials map by model, so a reused model looks like its original):

| Model | Reused as |
|---|---|
| `Bld_motel` | Driftwood Inn |
| `Bld_shops` | Palm Plaza, Kwik Stop |
| `Bld_diner` | Taco Loco, Crab Shack |
| `Bld_laundro` | Lucky Pawn |
| `Bld_arcade` | Bowl-O-Rama |
| `Bld_garage` | Public Works, Harbor Auto |
| `Bld_apts` | Palm Court |
| `Bld_apts2` | Harbor View |
| `Bld_depot` | Gull Point Cold Storage |
| primitives + triplanar library | 21 houses (`M_WoodSiding_Paint`, `M_Roof_ClayTile`), 5 warehouses (`M_Metal_Corrugated`, `M_Roof_Flat`), containers, gas kiosk (`M_Stucco_Paint`), quay (`M_Sidewalk_Concrete`), hedges, lots (`M_Asphalt_Lot`) |

**New variants to generate with `Tools/Blender/buildings.py`.** Add rows to `DEFS`, keep the 27.6 x 18.6 m footprint so they drop into any block, and run the script:
1. `Bld_house_a`, `Bld_house_b`, `Bld_house_c`: 8 x 9 m one- and two-storey bungalows with hip and gable roofs and porches (to replace the primitive houses; 3 per block).
2. `Bld_warehouse`: corrugated shed with roll doors (`RollDoor` part, already mapped for garage/depot), a dock plinth, high windows.
3. `Bld_container`: 6.1 m shipping container (`SNX_` paint slot for colour variety), and `Bld_container_open` (a door ajar as a hiding interior later).
4. `Bld_gas`: canopy and kiosk as one model (the primitive canopy has 2 draw calls per piece today).
5. `Bld_strip_a`, `Bld_strip_b`: 2-3 storefront strip malls with different rooflines, so Palm Strip stops repeating the core's models.
6. `Bld_motel_b`: a two-storey L-shaped motel with exterior walkways (Driftwood Inn, and later a second safehouse).
7. Facade variants of the existing 11 (different sign boards, awning, roof props) through a `variant` seed in `build()`. That is the cheapest way to break repetition.
Each new model also needs a `models` entry in `town_materials.json` (gate surface plus slots), or it keeps its flat v1 colours.

**Done (2026-12-15, environment-artist):** items 1-5 are in `buildings.py` (`VARIANTS`, grounded art-C style, previews `Tools/Blender/previews/dist_*.png`) with `town_materials.json` entries, and `TownDistricts.cs` uses them: houses pick `Bld_house_a/b/c` by seed (wall and roof colours per house through `SNX_wall` / `SNX_roof`), warehouses `Bld_warehouse` (tint per lot, loading docks with colliders), every container (yards and quay) `Bld_container` (`SNX_paint`), the gas station `Bld_gas` (`SNX_brand` = sign colour, price pylon), Palm Plaza `Bld_strip_a`, Lucky Pawn and Kwik Stop `Bld_strip_b`. Each falls back to the old primitives (or the old core model, `LotDef.alt`) when the model is missing. Still open: `Bld_container_open`.

**Done (2026-12-15, environment-artist):** items 6 and 7. `Bld_motel_b` (`build_motel_b`: two-storey L, back wing + side wing with the office on the street, forecourt parking, galleries on posts with railings, two exterior stairs, clay-tile mansard, roof sign on legs, vacancy pylon) is Driftwood Inn (`alt` `Bld_motel`); `TownDistricts.MotelBColliders` swaps the full-footprint box for the two wings, the stairs and the pylon so the forecourt is walkable. Facade variants (`FACADE` in `buildings.py`, `build(d, var=...)`; the core models build unchanged): `Bld_diner_v1` Taco Loco (stepped parapet, canvas awnings, roof taco), `Bld_diner_v2` Crab Shack (wide fascia sign, steel hoods, roof crab, pilings), `Bld_garage_v1` Public Works (one bay, office windows, parapet, skylights, duct, flag, barrels), `Bld_garage_v2` Harbor Auto (roof sign, deep bay, shop counter, tyres, water tank), `Bld_apts_v1` Palm Court (wide sign, shutters, railed balconies), `Bld_apts_v2` Harbor View (five wide bays, balconies on all, roof sign; `alt` `Bld_apts2`), `Bld_shops_v1/_v2` (the strip malls' fallbacks for Palm Plaza / Kwik Stop). A missing `_vN` falls back to its core model (`Reuse`). Previews: `Tools/Blender/previews/dist_motel_b_*.png`, `dist_facade_<core>_*.png`.

## 7. First pass: what is in code

- `Sim/Nav/TownLayout.cs`: the full grid (8 x 7 roads), core offsets (`CoreI0 = 1`, `CoreJ0 = 3`), core road arrays for `Town.RX/RZ` (unchanged values), walkable bounds, parks, district ids, `DistrictAt` and `ZoneOf`.
- `Sim/Nav/TownGraph.cs`: comments only. It was already generic, and now builds 224 corners.
- `Town.cs`: now `partial`. `GX/GZ` hold the full grid, with `GBlockRect`. Kerbs, roads, lane dashes, lamps and patrol nodes cover the full grid. The edge walls moved out. Palms line the Palm Strip beach. `BuildingDef` gained `model / face / full`, so district lots reuse `MakeBuilding`.
- `TownDistricts.cs` (new): the `LOTS` table (one row per new block) and builders for houses, warehouses, container yards, Gull Park, the gas station, the Gull Point quay and east sea, bluffs, parked cars and hydrants.
- `Game/World/StreetController.cs`: `ZoneAt` now calls `TownLayout` (core behaviour identical, tested).
- `strings/en.json`: the new sign texts and three `place.zone.*` names.
- Tests: `SidewalkGraphTests` corner count 80 → 224. New `TownLayoutTests`: core roads, shore and pier unchanged; 3x area; core zones identical to the old rules; new districts map onto M1 zones; parks.

## 8. Open questions for James
1. Is 3x the right feel, or go straight to 4x (Saltworks row north, or extend the Boardwalk)?
2. Should the new districts get their own demand zones (rates, police density) now, or after M1 ships?
3. Should Gull Point get its first story use early (Marco's crates stored in warehouse bay 4), or stay empty until M4?
