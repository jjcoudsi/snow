# technical-artist — Wave 1

**Summary**
- The Blender pipeline is in good shape and works end to end: bpy 5.3.0 imports from `C:/Dev/snow-bvenv`, FBX land in `Resources/Art`, and `SnowArt.cs` handles axis, materials and LODs. But no script can build one model alone, and none can export anywhere except the repo.
- Six of the ten prop tri caps in `props.py` are over art bible 6 (car 15k vs 9k, palm 8k vs 2.5k). No asset has an LOD2. SNX slots always import at metal 0. Eight character looks in code use colours outside the bible's palette.
- M1's most visible art is placeholder: **fists are two skin spheres**, the phone is a black box, and there are no interiors. The M1 build list below adds 2 new scripts and extends 3 existing ones, about 14 assets.

## 1. Build and render a model end to end (as the code works today)

Runner: the venv's Python with the `bpy` module (5.3.0, checked). There is no standalone Blender install, and `python3`, the name in the `snowkit.py` header, is not the venv.

```powershell
# PowerShell, from C:\Dev\snow
$py = "C:\Dev\snow-bvenv\Scripts\python.exe"
& $py Tools\Blender\props.py                       # exports all 10 Prop_*.fbx + deterministic .meta
$env:SNOW_RENDER = "1"; & $py Tools\Blender\props.py   # same, then previews -> Tools\Blender\previews\prop_*.png
& $py Tools\Blender\characters.py                  # Char_Base/Big, 7 Hat_*, Char_Gear (renders first if SNOW_RENDER)
& $py Tools\Blender\buildings.py                   # 11 Bld_*.fbx (+ meta)
& $py Tools\Blender\fp_pistol.py                   # FP_Pistol.fbx (renders first if SNOW_RENDER)
Remove-Item Env:SNOW_RENDER
```
Then Unity reimports `Assets/SNOW/Resources/Art/*.fbx`. `SnowArtImport.cs` forces static, unanimated meshes with the hierarchy kept. At runtime, `SnowArt.Spawn(name, …)` fixes orientation from the `_fwd/_up/_rt` markers, rebuilds URP Lit materials from the `SN_<hex>_m_s_e` names, swaps the `SNX_<role>` slots, and builds a 2-level LODGroup from the `_LOD1` siblings.

To add a new model: write a `build_x()` with `snowkit` helpers, give it a root `empty("Prop_X")` with named mesh children, call `fit()`/`budget()`, then `lod1()`, then `export("Prop_X")`, then `write_meta()`. Load it in C# with `SnowArt.Spawn("Prop_X", …)` and keep a primitive fallback for when `Has()` is false. Whether a new model looks right in game needs a Unity test.

## 2. Where the pipeline breaks or violates the bible

| ID | Severity | File:line | Steps | Impact | Suggested fix |
|---|---|---|---|---|---|
| TA-01 | High | Tools/Blender/snowkit.py:12, 192 | Run any script to preview one asset | Every run overwrites every FBX that script makes, in the repo. There is no output dir and no single-asset option | `OUT = os.environ.get("SNOW_OUT", …)` plus an `SNOW_ONLY=<name>` filter in each `__main__` |
| TA-02 | High | Tools/Blender/props.py:312-315 | Read the caps | Car 15000 (bible 9000), Palm 8000 (2500), Vending 6000 (3000), SixPack 4000 (1500), Trash 3000 (1500), Fountain/Hut 6000 (3000) | Set the caps to bible 6, or have the art-director raise the bible. At ~30 six-packs in stashes, the gap is 75k tris |
| TA-03 | High | snowkit.py:192-211 | Export something over budget | Only prints the tri count. The bible says "export fails review if over", but nothing enforces it | `export(name, budget=…)` raises if LOD0 is over the cap, and also checks the 8-material cap and the forbidden metal (0.05-0.25) and smooth ranges |
| TA-04 | Medium | SnowArt.cs:110 | Walk away from an NPC | LOD1 starts at 25% screen height (about 7-8 m for a 2.2 m person; needs Unity test), not the bible's 15 m. There is no LOD2 anywhere, and the bible budgets one | Per-class thresholds (NPC 0.12, building 0.25). Add `lod2()` in snowkit (`_LOD2` suffix) and a third LOD in `BuildLods` |
| TA-05 | Medium | SnowArt.cs:126 | Spawn a car | Every `SNX_` slot gets metal 0 and smooth 0.2, but bible 5 wants car paint at metal 0.5-0.6 | Add a slot-role table (paint → 0.55/0.25, hair → 0.3). Rename the car's `SNX_shirt` slot to `SNX_paint` |
| TA-06 | Medium | Town.cs:378 | Six-pack with specials, art loaded | The `Near(color, lid)` match also catches the rim and pull-tab material (`#d6dde6`, metal 0.7), so they turn pink too. The bible reserves hot pink for the cap only (needs Unity test) | Name the lid part (`Can<n>_Lid`) or give the lid its own `SNX_lid` slot |
| TA-07 | Medium | SnowGame.cs:47-50,142-155; SnowGame.Play.cs:551 | Read the PersonLook data | Shirts `#6ec6ff #9bd36a #ffcf4a #c79bff #ff9fd0 #b7a58a #7b4fd6 #e8a23c`, skins `#8d5a3b #c98e62` and hats `#111111 #222222 #8a4b2a` are not in the bible's sets. The cop shirt is `#3b4f84`, not `#2d3e6b` | Snap them to the bible's sets, or have the art-director add these colours |
| TA-08 | Medium | Person.cs:96,106 | Give Dex a new hairstyle | Hair colour is hard-coded and the hat kinds are a whitelist, so a new `Hat_*` needs a code edit | Add `PersonLook.hair`, and load `Hat_<kind>` whenever `SnowArt.Has()` finds it |
| TA-09 | Medium | characters.py:148 | Civilian with a backpack | The strap `#26384f` (hue 213°, value 31%) is in the police-only navy band. The pack `#3d5a80` is borderline (value 50%) | Use a pants-set colour for the pack and straps |
| TA-10 | Medium | characters.py gear(); bible 7 | Look at a cop at 40 m | There is no hip holster block (bible: 0.1×0.12×0.2). `CopGun` is only ever in the hand | Add a `Holster` part to Char_Gear (≤150 tris) |
| TA-11 | Low | props.py:274 | Vending machine cans | r=0.07 with 16 verts; the bible wants ≥24 verts above 0.05 m | verts=24, or accept, since they are behind glass |
| TA-12 | Low | characters.py laces | | Laces are 0.012 thick, under the 0.018 m character detail floor. The bible's 0.015 glint also conflicts with its own floor | Delete the laces. Art-director to settle the glint rule |
| TA-13 | Low | SnowArt.cs:144; snowkit.py:213 | | Emission strength is 2.5 here and 3 in the bible. Previews use AgX Punchy with a gamma-2.2 background, so the pink lids render muted. Previews are not a colour reference for Unity | Match the strength to 3. Note in the bible that colour sign-off happens in Unity |
| TA-14 | Low | snowkit `mat()` | | `round()` banker's rounding: smooth 0.85 becomes `_s8`, metal 0.75 becomes `_m8` | Encode two digits, e.g. `_s85` |

Not audited deeply: the fight mood shift (bible 8). The code has a mood `intensity` (Play.cs:377), but I found no post-processing volume driving it.

## 3. M1 build list

Budgets are LOD0 / LOD1 from art bible 6. "Code" names the owner side that wires the asset in.

| # | Asset | How | Script | Tris | M1? |
|---|---|---|---|---|---|
| 1 | **FP_Fists**: gloveless cartoon hands plus sleeves, with `HandL`/`HandR` children and a `Knuckle` empty | New FBX, reusing the `blob` hand from fp_pistol | `fp_hands.py` (new) | 8,000 (fp class 18k) | **M1, top**. Fists are the start weapon and are two spheres today (Play.cs:58-59) |
| 2 | Sleeve slot on FP_Pistol and FP_Fists (`SNX_sleeve`) so outfit changes show in first person | Edit, no new mesh | fp_pistol.py:15, fp_hands.py | 0 | M1 (needed for the clothes change) |
| 3 | Dex: unique hair `Hat_hood` (hood up) plus a `Chain` gear part | Person.cs look plus new hat kind | characters.py `hat()`/`gear()` | 1,200/500; chain 150 | M1 |
| 4 | Tess: `Hat_ponytail` | New hat kind | characters.py | 1,200/500 | M1 (first appears by phone; model may slip) |
| 5 | 3 trusted customers | Reuse the existing 8 looks, colours fixed (TA-07); no new FBX | SnowGame.cs data | 0 | M1 |
| 6 | Player outfits (2-3 looks, swapped at the booth) | Colour sets only, shown on FP sleeves (row 2) and in the booth mirror | data | 0 | M1 |
| 7 | Six-pack, 2 product variants | One mesh. The product shows by colour on a carrier band / lid dot (`SNX_lid`, `SNX_band`); the art-director picks the two colours outside the pink and police bands | props.py `build_sixpack` | ≤1,500 / 500 (from 4,000 today) | M1 |
| 8 | Clothes-change booth (motel-side changing stall, curtain, mirror) | New prop | props.py `build_booth` | 3,000/1,000 | M1 |
| 9 | Phone (held, FP) | New prop: rounded slab with screen quad (`SN_…_e`) | props.py `build_phone` | 1,500 | M1 (replaces Play.cs:61 box) |
| 10 | Cop awareness markers: head icon (?, !, "known" eye) and vision cone | Runtime meshes, unlit, with `Shapes.Cone`/quad. **Not FBX** | engine/UI code | <200 each; cone = 1 draw call per cop | M1 |
| 11 | Cash stack, product bag | Props | props.py | 800 each | M1 (replace Play.cs:62-63 boxes) |
| 12 | Back-room gun shop interior (counter, wall rack, door) | New interior kit, 1 room, origin at door | `interiors.py` (new) | room ≤20,000; rack prop 3,000 | M1 (the pistol purchase needs a place) |
| 13 | Motel room interior (bed, stash spot, door) | Same kit | interiors.py | ≤20,000 | M1 (the opening starts here) |
| 14 | Holster part (TA-10) | gear | characters.py | 150 | M1 (cop readability) |
| — | World pistol (third person, in shop rack) | | fp_pistol.py variant | 1,200/400 | M1 nice-to-have |
| — | SMG/shotgun/rifle, cars v2, warehouse, casino | | later scripts | per bible | M2+ |

Order: TA-01 and TA-03 first (safe iteration), then rows 1, 7, 9, 12 and 13, then the rest. Every new asset needs a preview render and a check of the 64 px silhouette.

## Open questions
1. Should the art-director raise the bible's prop budgets (car, palm, six-pack) to today's caps, or should the scripts be cut down to the bible?
2. Is the gun shop a real interior you walk into, or a door that leads to a menu? The answer changes row 12 from about 20k tris of art to one door prop.
3. Does "changing clothes" also change the player's third-person look (mirror, cutscenes), or only the FP sleeves and the cops' recognition?

## Depends on
- **art-director**: the two product colours, a palette ruling on TA-07, the budget ruling, and the looks for Dex and Tess.
- **gameplay-programmer / engine-programmer**: Person.cs `hair` and the hat whitelist (TA-08), the LOD thresholds (TA-04), slot roles (TA-05), and wiring fists, the phone and the markers.
- **level-designer**: interior footprints and door positions for the motel room and gun shop.
- **ui-designer**: the icon set for cop awareness.
