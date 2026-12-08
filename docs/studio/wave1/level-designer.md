# level-designer — Wave 1

**Summary**
1. Bayview today is a closed 4x3 grid (blocks 37 x 31 m, roads 9 m, walkable x -12..196, z -12..138) where every block is ringed by road: there are no alleys, no interiors and no crowds, so M1 escape needs about 6 small geometry adds, not a new map.
2. The M1 loop fits the north-west quarter: wake at the motel, Dex at the motel bench, first sale at the park (busy) or the depot yard (risky), 3 regulars within 15 / 46 / 80 m, gun dealer behind the arcade.
3. The slide-only cop mover pins on the far side of any wide collider (all 11 buildings, the billboards, the fountain, cars), and cops cannot get onto the pier. Escape design must not lean on those exploits; NavMesh (or waypoint fallback) is a prerequisite for fair chases.

## 1. The grid as it stands (from `Town.cs`)

Roads at `RX = {0,46,92,138,184}`, `RZ = {0,40,80,120}`. Building footprint is 27.6 x 18.6 m inset 4.7 m from the block edge, so every building has a **4.7 m strip on its back and sides** and a **7.7 m front apron**. Row j=0 and j=2 face +z (south); row j=1 faces -z (north), so each pair across road z=40 faces each other.

```
 z\x   0         46        92        138       184
  0  ==+=========+=========+=========+=========+==  north road (town edge z=-12)
       | motel   | diner   | apts    | garage  |   doors at z=30.4, face south
 40  ==+=========+=========+=========+=========+==
       | laundro | PARK    | police  | apts2   |   doors at z=49.6, face north
 80  ==+=========+=========+=========+=========+==
       | arcade  | shops   | church  | depot   |   doors at z=110.4, face south
120  ==+=========+=========+=========+=========+==
       beach: huts x28,60,160 (z131), billboard (104,126.5), pier x116-124 z134-150
136  ~~~~~~~~~~~~~~~~~~~~~ sea (invisible wall z>=138) ~~~~~~~~~~~~~~~~~~
```
Door x = 23 / 69 / 115 / 161 by column. Existing LOS blockers (Linecast at 1.5 m): buildings (6-12 m), billboards (22,45.5) and (104,126.5) 6.6 m wide, fountain (69,60) 4.4 m, 6 parked cars (top 1.6 m, so a car hides a standing player), huts 3.2 m. Palms, lamps, hydrants (0.4-0.8 m) do not hide you.

## 2. M1 placements

| Beat | Where | Coordinates / id | Geometry |
|---|---|---|---|
| Wake up | Motel room door, Sunrise Motel | `motel` door (23,30.4); spawn (23,33.4) already | Reuse. Add a door-hide trigger "Room 4" (fade, no modelled interior in M1) |
| Dex meets you | Motel front apron, beside the stash bench | bench (27,29.2); Dex at (30,33), facing spawn. Move him from (132,86) | Reuse. Under 10 s from Start |
| First bag hand-off and lesson | Same spot, then walk 25 m with Dex to corner (39.9,33.9) | node at RX1/RZ1 corner | Reuse |
| Busy zone A: Park west | x 50.5-69, z 44.5-75.5 | `park` west half, fountain (69,60) | Reuse; needs pedestrians (new) |
| Busy zone B: Boardwalk / Strip Mall | z 108-136, x 50-104 | `shops` door (69,110.4), hut (60,131), billboard (104,126.5) | Reuse; needs pedestrians |
| Risky zone C: Depot yard | x 138-196, z 80-120 | `depot` (161,110.4), vend v3 (178.3,74.3) | New: crates/pallets in back strip z 84.5-89.2 |
| Risky zone D: North road at night | z -12..9, x 46-138 | behind `diner`, `apts` | Reuse; darker lamps at night |
| No-sell zone | 25 m radius of police door | `police` (115,49.6), Pike (112,50.1): covers park east (x>87), `apts` front | Reuse. Mark with patrol density, not a wall |

Zone tuning (for systems-designer to own): A and B = 2-3x customer rate, more foot patrols, low rob risk; C and D = 0.5x customers, +30-50% price, highest rob and snitch risk, fewer cops. The player sees the choice from the motel: park is 35 m east, depot is 140 m away.

**Trusted customers (3, picked to pull the player across the map)**

| Regular | Hangout (day) | Hangout (evening) | Distance from motel |
|---|---|---|---|
| Old Walt | Laundromat door (19,49.6) | Beach hut (28,131) bench | 15 m: the first easy delivery |
| Brenda | Mel's Diner (65,30.4) | Park fountain drop (73,64) | 46 m |
| Skater Jo | Arcade front (19,110.4) | Boardwalk by billboard (104,126.5) | 80 m; pulls you past the gun dealer |

All six points already exist as `drops` in `SnowGame.MakeDrops()`; reuse them. Final choice of the 3 is narrative-director's.

**Gun dealer (back room):** rear of Pixel Arcade, new back door on its north face at (30,87.5), opening onto road z=80. 100 m from the police door, out of every patrol node's straight line from the station. Geometry: door, a 1-light awning, a 6 x 5 m room or a door-trigger shop. Keep `garage` free for M4 property.

**Hiding spots**

| Type | Spot | Coordinates | New geometry |
|---|---|---|---|
| Interior (door-hide) | Motel Room 4, Laundromat, Arcade, Diner | doors (23,30.4) (23,49.6) (23,110.4) (69,30.4) | Trigger volume + fade + exit pos. Rule: works only if no cop saw you enter |
| Clothes change | SUDS Laundromat dryers | (23,49.6) | Interaction; ends "known" status. Second spot: motel room wardrobe |
| Alley 1: Motel back lot | strip x 4.5-41.5, z 4.5-9.2 | behind `motel` | Fence along z=4.6 with one 3 m gap at x 40, 2 dumpsters |
| Alley 2: Laundry/park cut | strip x 36.8-41.5, z 52-75 | `laundro` east side | Hedge/fence along x=41.4, entry at both ends |
| Alley 3: Depot loading yard | z 84.5-89.2 and x 174.8-179.5 | `depot` back/east | Pallet stacks of Snowcap crates (1.8 m tall) |
| Crowd | Boardwalk, park | z 124-134; park | New: 8-15 wandering NPCs; standing still in 4+ NPCs slows cop recognition |
| Cover | Parked cars, huts, fountain, billboards | see section 1 | Reuse |

## 3. Chase / escape routes (player sprint 7.8 m/s vs cop run 5.6, search 4.5; sight 20 m, lose after 6 s and >12 m)

| # | Route | Path | LOS breaks | Ends at |
|---|---|---|---|---|
| R1 Motel Loop (tutorial) | Park west (55,50) | west over road x=46, behind billboard (22,45.5), around `laundro` west side x 4.5-9.2, into its back strip z 71-75 | billboard at 25 m, laundromat corner at 35 m | Laundromat door-hide or clothes change |
| R2 Boardwalk Dash | Strip Mall (69,112) | south to beach, west past huts (60,131) and (28,131), north up `arcade` west strip x 4.5-9.2 | hut (60,131), hut (28,131), arcade corner | Gun-dealer back door (30,87.5) |
| R3 Depot Cut | Seaview Flats (161,49.6) | east over road x=184 to sand strip x 188.5-196, south, west into depot yard | apts2 corner (174.8,52), pallets | Alley 3 |
| R4 Back Road | Diner (69,30.4) | north around `diner` to road z=0, west along it, into motel back lot gap (40,5) | diner corner, Alley 1 fence | Motel Room 4 |

Each route is 60-110 m, which at a 2.2 m/s lead gives 9-14 s of chase: right for 1-2 stars. Every turn is at a building corner, so the player always knows the break point. Do not route over the pier (see LD-02).

## 4. Cop stuck spots (no NavMesh)

| ID | Severity | File:line | Steps | Impact | Suggested fix |
|---|---|---|---|---|---|
| LD-01 | High | SnowGame.Play.cs:612-619 | Get 1 star, run behind any building so the cop is on the opposite face (e.g. you at (23,7), cop at (23,32)) | Axis-slide fallback steps toward the player's x/z, so the cop stops at the projection on the near face and jitters forever. Same on billboards (6.6 m), fountain, cars, huts, Alley fences | NavMesh (bake at load after `Town.Build`) or a corner-waypoint graph from the 80 `nodes`; until then, "lost" timeout should fire |
| LD-02 | High | Town.cs:125-126 | Run onto the pier (x 116-124, z 134-150) | Collider top y 0.4 vs cop capsule bottom y 0.3: `Blocked()` true, cops cannot step on; player is unreachable but still shootable | Ramp collider, or raise cop step tolerance |
| LD-03 | Medium | SnowGame.Play.cs:363-364 | Wanted, backup spawns at a node 28-50 m away | Node may be behind a building, cop pins per LD-01 | Pick nodes with a clear straight line or reachable on the graph |
| LD-04 | Medium | Town.cs:132-133 | Billboard (22,45.5) sits on R1 | Wide thin collider, a guaranteed pin spot | Keep as LOS break but fix with LD-01 |
| LD-05 | Low | SnowGame.Play.cs:91-94 | Crouch behind a car | LOS ray is from feet +1.5 m, crouch ignored; hiding only works if cover is over 1.5 m | Use eye height so crouching behind 1.2 m cover counts |

New alley fences and pallets will add more pin spots until LD-01 is fixed. All needs Unity test.

## 5. Later (M2+)

- **Districts:** Motel Row (block col 0, rows 0-1; starter), Downtown (park, police, apts; busy, policed), Boardwalk (row 2 + beach; tourists, later casino), Depot Side (col 3; industry, risky).
- **Expansion:** grow the grid instead of rebuilding: add `RZ = -40, -80` north (Old Side) and `RX = 230, 276` east (Port). Move the edge walls out.
- **Warehouse candidates (M4):** `garage` (161,30.4) first, already "for sale"; then 2-3 new sheds in the Port at x 196-276, z 0-80. Each needs 2+ exits for the burn-and-move.
- **Factory (M5):** Port, x 230-276, z 80-120, next to `depot` and Marco's pier: trucks leaving are visible from the beach.
- **Casino (M5):** extend the pier to a pier-head casino at x 110-130, z 150-175 (fix LD-02 first), or a new block east of the beach.
- **Penthouse (M6):** Old Side bluff north-west, one 12-14 m tower (art-bible cap 14 m) overlooking the town.
- **Driving (M3):** current roads are 2-lane, 9 m; 46 x 40 m blocks are short for cars. Add a ring road outside the grid (z -20, x 200, beach road z 120 already), widen RZ=120 into a 12 m boulevard, add 2-3 drivable lanes to the Port. Cars need roadblock spots at the 5 x 4 crossings.

## Open questions
1. OK to move Dex from (132,86) to the motel for the opening, or should the opening walk to his corner?
2. Door-hide (fade, no interior) for M1, or one modelled interior (motel room)?
3. Gun dealer behind the arcade, or keep him in the `garage` and push property to M4?

## Depends on
ai-programmer (NavMesh / waypoint fix for LD-01..03), gameplay-programmer (door-hide, clothes-change triggers), systems-designer (zone rates), narrative-director (which 3 regulars, Dex scene), environment/3D artists (fences, pallets, back door, pedestrians).
