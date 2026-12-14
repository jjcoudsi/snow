# FP_Gun: gun-only first-person pistol (technical-artist, wave 5)

**What:** `Tools/Blender/fp_gun.py` builds `Assets/SNOW/Resources/Art/FP_Gun.fbx` (+ `.meta`), the gun-only view model that `characters.json` `firstPerson.gun` names (`CharacterRig.FpGun`, default `FP_Gun`). `WeaponFeel.BuildArtPistol` spawns it on the rigged right hand (`FirstPersonArms.Grip`) at `firstPerson.gunScale` (default 1).
**Licence:** our own geometry, built from snowkit primitives in the script. Nothing downloaded or traced. A generic polymer-frame, steel-slide compact pistol with no real make or markings.
**Run:** `python3.11 Tools/Blender/fp_gun.py` with `pip install bpy` (it was run here with bpy 5.0.1 on Python 3.11 in a uv venv). `SNOW_RENDER=1` also writes `Tools/Blender/previews/fp_gun_{side,fp,ads}.png`.

## Result
- **2,244 tris** (budget set in the script: 5,000; the FP class cap of 18,000 is for hands and sleeves too). No LOD, as with the other FP models.
- **4 materials** (art bible C 2.5; metal is 0 or 1 per 3.1): `SN_3c3f44_m10_s5` steel slide/barrel/mag tube, `SN_26282c` polymer frame/sights/baseplate/port walls, `SN_e8e8e8_s4` white dots (not emissive), `SN_c9a24a_m10_s6` brass top round. The cap is 6 for the arms and pistol together, so this leaves 2 for the Mixamo arms.
- Draw calls: Body 2 + Slide 3 + Mag 3 = 8.

## Parts (the names WeaponFeel finds)
| Node | Type | Notes |
|---|---|---|
| `Body` | mesh | frame, grip (18 deg rake), square trigger guard, trigger, mag release / slide stop (left), takedown |
| `Slide` | mesh | port recess (boolean, right side), serrations, three-dot sights, barrel crown, bore. Pivot on the slide centre, so `_slideRest` + recoil along -forward works |
| `Mag` | mesh | tube + baseplate + brass top round. Pivot at its centre (the dropped-mag pool clones it) |
| `Muzzle` | empty | bore face |
| `Sight` | empty | top-centre of the rear notch = ADS eye line; front post top is level with it |
| `Eject` | empty | 4 mm outside the ejection port, model's right |

## Conventions and differences from FP_Pistol
- **Real scale (1.0x)**, per art bible C section 1: slide 0.180 L x 0.026 W x 0.029 H, overall height about 0.13. FP_Pistol is v1 chunky (0.05 wide slide) and shown at 1.25x; don't copy its `ART_PISTOL_SCALE` to `gunScale`.
- **Origin = the grip's centre** (half-way down the grip, on its axis): the palm. `firstPerson.gripPos` / `gripEuler` (still guesses) then mean "hand bone to palm". The bore axis is about 0.075 above and 0.03 forward of the origin.
- Axes as every snowkit model: front -Y, up +Z, and the `_fwd/_up/_rt` markers that `export()` adds. The model's right (port) side is built on Blender -X directly, so there's no `mirror_x_all()`.
- snowkit `cyl(axis="Y")` actually lies along Blender **X** (the axis names the rotation). fp_gun.py uses `axis="X"` for barrel-axis cylinders. FP_Pistol's barrel, bore and dots use `"Y"`, so they may be sideways in that model. It's worth a look, but out of scope here.

## Open, for others
- **art-director:** slide `#3c3f44` and frame `#26282c` (both from bible 2.5) are close in value, so check the "12% value" readability rule in Play mode. The bible's edge-wear mask needs a texture, which this flat-colour pipeline doesn't have (deferred). Brass is `s6` because material names hold tenths and the bible says 0.65.
- **gameplay/feel:** tune `firstPerson.gripPos/gripEuler` in Play mode with FP_Gun loaded. Check the shell ejection spot and the slide travel (WeaponFeel moves it 0.03 m, which is about right at real scale).
- Not yet checked in Unity: needs an import on the Mac, then a retained screenshot in `production/qa/evidence/` (Visual story gate).
