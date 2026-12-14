# Wave 5 notes: technical-artist

## town_materials.json: interiors, church roof, garage doors (2026-12-14)

**Status:** drafted and checked, **not yet applied**. `Assets/SNOW/Resources/Data/town_materials.json` is existing
config, so the change waits for James's OK. The draft keeps every existing entry byte-identical and only adds the
slots below (same `slot/part/v1/surface/tint` shape). No plain-C# test under `tests/` reads this file.

Slot sources: `Tools/Blender/interiors.py` (`motel_mats`, `lefty_mats`) and `Tools/Blender/buildings.py` (`build`, `rolldoor`).
Matching is `TownMaterials.For`: part prefix first (whole renderer), then the `SN_<hex>` of the material, model slots
before `commonSlots`.

| Model | Slot (v1 / part) | Surface | Tint | Source |
|---|---|---|---|---|
| `Int_MotelRoom` (gate `M_Stucco_Paint`) | part `Door` | *(empty: keep v1)* | -- | Door swings; world-space triplanar swims on moving parts (shader header) |
| | `fff3d1` walls, ceiling, mullion | `M_Stucco_Paint` | `#eee2c4` | Bible 9.4 walls; 2.1 maps v1 `#fff3d1` to `#eee2c4` |
| | `3fae8c` carpet | `M_Carpet` | surface (`#ffffff`) | Bible 9.4 (Carpet016); no carpet tint in the bible |
| | `e2574c` trims | `M_Trim_PaintedWood` | `#b5554a` | Bible 2.1 motel trim |
| | `8fdcff` window | `M_Glass_Window` | `#2b3640` | Bible 3.4 |
| | curtain `e9a23b`, brass `d9b44a`, light `fff2d6` | unmapped (keep v1) | | No fabric/brass surface; emissive stays |
| `Int_LeftyDoor` (gate `M_Stucco_Paint`) | `d4cfc8` back-room walls | `M_Stucco_Paint` | `#c9c4bc` | Bible 9.4; 2.1 maps v1 `#d4cfc8` to `#c9c4bc` |
| | `4a4f5e` floor (+ alley step) | `M_Wood_Boardwalk` | surface | Bible 9.4 interiors floor option |
| | `8a8279` steel frame/door, `2a2d35` dark hardware, `e9e4d8` STAFF plate | `M_Metal_Painted` | v1 colour | Painted steel, keeps art-director R3 "door and frame stay grey" |
| | `a8764e` pegboard, crate | `M_Wood_Door` | surface | |
| | tarp `6b5a45`, bulb `fff2d6` | unmapped (keep v1) | | |
| `Bld_garage` | `c9ccd6` (roller door slabs) | `M_Metal_Corrugated` | v1 `#c9ccd6` | Bible 9.4 roller doors. Overrides common `grey` for this model only |
| `Bld_church` | part `Roof` | `M_Roof_ClayTile` | surface | Bible 9.4. **Inert today**, see below |

New convention: a slot with an empty `surface` keeps the v1 material (added to `_doc`).

## Known gaps

- **Church roof has no slot of its own.** In `buildings.py` every roof piece (rim slab and spire = `trim` `a8764e`,
  deck = `plinth` `cfc9be`) is joined into `Body` and shares its colour with window arches, door frames and the base
  plinth. A hex mapping would put clay tile on those too. The `Roof` part slot starts working once the Blender
  script emits the roof pieces as a separate `Roof` child (`Roof_LOD1` matches the same prefix). Cost: +1 renderer
  per church. Bible 9.4 marks the church "first to replace" anyway.
- **Garage `c9ccd6` also covers** the roof AC boxes, vent stack, downpipe and the main door knob (all `grey`). The
  roller-door slats are garage `plinth` `aca7a0`, already on `M_Curb`. Splitting them needs a `RollDoor` part in
  `buildings.py`. Until `M_Metal_Corrugated` is baked these stay flat v1 (they do not fall back to `M_Metal_Painted`).
- `Bld_depot` has the same roller door (`grey`); not mapped (not in scope).
- Lefty's annex cladding (`SnowArt.Clad`) is built with `Shapes` in flat arcade colours, not through `TownMaterials`.
- Art-director to confirm: carpet tint (v1 was teal `#3fae8c`, now the untinted texture), the Lefty floor/step choice.
- A real fix for moving parts is an object-space variant of `SNOW/Triplanar Lit` (motel door, wardrobe doors).

Draw calls: unchanged (one material per existing submesh). New tinted instances: about 6, all SNOW/Triplanar Lit or
URP Lit, so SRP Batcher compatible.

## buildings.py: church `Roof`, garage/depot `RollDoor` parts (2026-12-14)

**Status:** applied, FBXs rebuilt (bpy 5.0.1 on Python 3.11 venv), not committed. Closes the first two "Known gaps" above.

- `Tools/Blender/buildings.py`: `bx`/`cy` take `into=` ("Roof" / "RollDoor"); those pieces are joined into their own
  child instead of `Body`. Church `Roof` = roof rim slab (`trim`), roof deck (`plinth`), spire (`trim`); tower cornice,
  bell-tower walls and louvres stay in `Body`. Garage (2 doors) and depot (1 door) `RollDoor` = the `grey` slab + the
  four `plinth` slats; the `trim` jambs and header stay in `Body`. `lod1()` adds `Roof_LOD1` / `RollDoor_LOD1`, which
  `TownMaterials.Match` (ordinal `StartsWith` on the renderer name) and `SnowArt.BuildLods` (`_LOD1` suffix) both pick up.
  Body is now decimated to `TRI_BUDGET - <extra part tris>`, so the whole building stays under the bible 6 cap.
- Rebuilt with `SNOW_ONLY=Bld_church,Bld_garage,Bld_depot` (other buildings not re-exported). Export check:
  church LOD0 19,332 / 20,000, LOD1 5,798 / 6,000 (tightest; 7 mats); garage 13,912 / 4,172 (8 mats);
  depot 17,728 / 5,318 (7 mats). The script rewrote the three `.fbx.meta` files; they were restored with git checkout.
- `town_materials.json`: garage `rolldoor` slot is now `part: "RollDoor"` (the `v1: c9ccd6` hex slot is gone, so AC boxes,
  vent stack, downpipe and door knob fall back to common `grey` -> `M_Metal_Painted` again); depot gets the same
  `RollDoor` slot. Tint empty = v1 colour, so slab keeps `#c9ccd6` and slats `#aca7a0` / `#c2cfd7` on the corrugated texture.
  Church `Roof` -> `M_Roof_ClayTile` unchanged and now live once `M_Stucco_Paint` is baked.
- Draw calls: +1 renderer per church, garage and depot (2 materials each on RollDoor, 2 on Roof): about +6 submeshes
  across the town at LOD0. All static, so `BatchStatic` combines them like Body.
- Roller doors and the church roof are static, so world-space triplanar is fine on them.
- Mac check: church roof, garage/depot doors read right with textures baked; retained screenshot in `production/qa/evidence/`.
  `tests/run.sh` not run: no plain-C# test reads these files.
