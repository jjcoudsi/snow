# M1-20 art (Blender half) — technical-artist

Built with `C:/Dev/snow-bvenv/Scripts/python.exe` (bpy 5.3.0). FBX files are in `Assets/SNOW/Resources/Art/`. Previews are in `Tools/Blender/previews/`. Tris are counted with `snowkit.tris()` after modifiers. Every asset below passed the new export check (art bible 6 tri budget, 5 material cap/ranges, no mirrored transforms). Previews are Cycles/AgX renders, so they are not a colour reference: pink lids look muted (TA-13). **None of this has been looked at in Unity yet.**

## Pipeline (TA-01, TA-03)
- `snowkit.py`: `SNOW_OUT=<dir>` redirects FBX and .meta output. `SNOW_ONLY=A,B` exports only the named assets. Every other `export()` prints `skip` and writes nothing.
- `export(name, budget=, lod1_budget=, cls=)` takes the budget from `BUDGETS` (bible 6) or from the asset name. It raises `BudgetError` and writes nothing when LOD0 or LOD1 is over budget, when there are more than 8 materials (12 for FP), when metal is in 0.05–0.25, when smooth is outside 0.1–0.9, or when a transform is mirrored. Tested both cases: a 3,968-tri "small" prop and a metal 0.2 material were refused, and no file was written.
- `write_meta()` only creates a .meta when none exists, so Unity's import settings in existing .meta files are kept. The guid is stable wherever `SNOW_OUT` points.
- New helpers: `tube()`/`lathe()` (round parts with their chamfers built into the profile, so they need no bevel modifier) and `chip()` (a 20-tri Snowcap peak).

## Review

| Asset | Tris LOD0 / LOD1 (cap) | Mats | Result | Notes | Preview |
|---|---|---|---|---|---|
| FP_Fists | 8,616 / – (9,000, AD spec) | 3 | Pass | Gloved fists `#8a5a3c` in a guard pose, knuckles tipped up 30° so the camera sees the back of each fist. Knuckle bumps read. Sleeve `SNX_sleeve` and cuff `SNX_cuff`. The sleeves run past the elbow, so a 0.25 m punch never shows a sleeve end. The fist "tunnel" (curled index) is visible from the top; it reads as a fist. | `fp_fists_fp.png`, `fp_fists_punch.png`, `fp_fists_side.png` |
| Prop_SixPack | 1,336 / 384 (1,500/500), was ~4,000 | 6 | Pass | Lathed 16-side cans. Lid `SN_d6dde6` only on the lid face; the rim is now `SN_cfd8e0_m7_s6`, so the pink swap no longer catches it (fixes TA-06 with no code change). Band and tabs are `SNX_product` (grey `#cccccc` in game until code passes a colour). | `prop_sixpack.png` (left) |
| Prop_SixPack_StreetCut | 1,336 / 384 | 5 | Pass | Kraft `#c9b38a` carrier, band and tabs (AD 1a). The band matches the carrier by spec, so the carrier colour itself is the cue. | `prop_sixpack.png` (middle) |
| Prop_SixPack_BeachPowder | 1,336 / 384 | 6 | Pass | Blue carrier, `#f4a259` band and tabs. Pink tops still read as the contraband count. | `prop_sixpack.png` (right), `prop_vending_sixpack.png` |
| Prop_Car | 8,944 / 2,676 (9,000/3,500), was 15k cap | 6 | Pass | Lower source resolution; no visible decimation. Same silhouette, pivots and `SNX_shirt` paint slot. | `prop_car.png` |
| Prop_Palm | 2,426 / 726 (2,500/900), was 8k cap | 5 | Pass (note) | Trunk is one 20-side swept tube with stepped rings, so not decimated. Fronds are 150 tris each, and their leaflet edges are a bit jagged up close; the silhouette is fine. The trunk uses 20 sides where the bible asks for 24; tradeoff for the 2,500 cap. Crown pivot unchanged (wind sway). | `prop_palm.png`, `prop_group.png` |
| Prop_VendingMachine | 2,964 / 888 (3,000/1,000), was 6k cap | 7 | Pass | Display cans are lathed (24 sides). Logos are chips. 3 fat buttons instead of 4. Nothing decimated, so the cans keep their shape. | `prop_vending_sixpack.png` |
| Prop_Trash | 1,314 / 394 (1,500/500), was 3k | 3 | Pass | Body, foot and rim are one lathe, plus a lathed dome lid (no hidden half sphere). Flap moved off the lid so the seam is gone. | `prop_trash_hydrant.png` |
| Prop_Hydrant | 1,170 / 351 (1,500/500), was 3k | 2 | Pass | One lathe for the main body; the nozzles are chamfered tubes. | `prop_trash_hydrant.png` |
| Int_MotelRoom | 6,452 (8,000, AD) | 8 | Pass | 5×4×3 m. Cream walls `#fff3d1`, coral `#e2574c` baseboard and rail, teal carpet `#3fae8c`, window with mustard blob curtains. Children: Shell, Door (hinged, brass "7" plate), Light (emissive dome). Empties mark the spawn and the prop spots. | `int_motel_room.png`, `int_motel_room2.png` |
| Prop_MotelBed | 2,712 / 812 (3,000/1,000) | 4 | Pass | 2.0×2.6 m, sized for 2.2 m characters. Blob blanket (coral `#ff7f6e`) and pillows. `CardSpot` empty. An earlier version had mattress poke-through, now fixed. | `int_motel_props.png` |
| Prop_Nightstand | 1,868 / 559 | 6 | Pass | Lathed lamp with an emissive bulb. | `int_motel_props.png` |
| Prop_FuneralCard | 640 (1,500) | 3 | Pass | Tent card at 1.4× real size, dark band, gold seal. No text; the text is UI. | `int_funeral_card.png` |
| Prop_PackBench | 1,524 / 456 | 5 | Pass | `Stash` child: a kraft Snowcap supply box on the lower shelf. Empty blue trays sit on top. | `int_motel_props.png` |
| Prop_Wardrobe | 1,572 / 468 (2,000/700, AD) | 3 | Pass | Hinged `DoorL`/`DoorR`. | `int_motel_props.png` |
| Int_LeftyDoor | 6,168 (8,000) | 8 | Pass | Steel staff door in a chunky frame, a blank sign plate (`SignText` empty for code), a buzzer, and a caged wall lamp. Behind it is a dim 3.2×2.6 m nook: pegboard with the lit pistol and 2 tarp lumps, a hanging lamp, and an ammo crate (AD 1e palette). | `int_lefty_closed.png`, `int_lefty_open.png` |
| Prop_LeftyCounter | 1,362 / 408 (2,000/700) | 4 | Pass | 1.7 m wide so the inward-opening door clears it. Bell and cash tray on top. | `int_lefty_open.png` |

Silhouette check: at 64 px every asset reads by its outline (fists, bed and door included). That was judged by eye from the previews, not with a scripted 64 px test.

## Open
- Fountain and Hut keep a 6,000 cap: they have no bible class (landmark). The art-director should rule.
- No LOD2 yet (TA-04).
- Prop_Lamp and Prop_Bench are decimated at export (raw 3.4k/3.8k → 3k). They were not rebuilt; not in this task.

## Review fixes (art-director, `M1-20.md`)
| Fix | Asset | Change | Tris | Preview |
|---|---|---|---|---|
| F1 | FP_Fists | The thumb's last joint now wraps over the index tip, and a filler closes the curled-index hole (no dark socket from the camera). Knuckle bumps are 1.4× the finger radius (they were 1.08×). | 8,616 / 9,000 | `fp_fists_fp.png`, `fp_fists_side.png`, `fp_fists_punch.png` |
| F2 | Int_MotelRoom | The "7" plate is 1.5× bigger (0.45×0.54). A second plate is now on the inside of the door, mirrored so it reads from inside. The outside 7 was mirrored before; that is fixed. Door casing tops now end inside the head trim, which removes the black corner artifacts. New view from the bed (~3 m): the 7 reads. | 6,776 / 8,000 | `int_motel_door.png` |
| F3 | Prop_Hydrant | The dome now has 28 sides and 8 profile rings: smooth, no facets. | 1,490 / 1,500 | `prop_trash_hydrant.png` |
| F4 | Int_MotelRoom | The curtains have 4 spaced, rounded vertical folds instead of flat boards. | (above) | `int_motel_door.png` |
| F5 | Prop_FuneralCard | The band is charcoal `#2a2d35` (it was `#3a4256`, in the police band). | 640 | `int_funeral_card.png` |
| F6 | Prop_Palm | Not done (optional). The palm has 74 tris of headroom; it needs a later pass. | – | – |

`snowkit.BUDGETS` now has `"landmark": (6000, 2000)` (LOD2 is 600 once TA-04 lands). Prop_Fountain and Prop_Hut use this class in `props.py`; I did not re-export them. Re-exported: FP_Fists, Int_MotelRoom, Prop_FuneralCard, Prop_Hydrant. Their existing .meta files are kept.
