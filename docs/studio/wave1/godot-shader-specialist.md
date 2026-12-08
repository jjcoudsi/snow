# godot-shader-specialist — Wave 1

**Summary**
1. Materials work, but the look drifts from `docs/art-bible.md`: cops are the wrong blue, the fight shift goes cold grey where the bible asks for a warm, dimmed tint, and none of the post-processing in bible section 8 can run (the URP renderer has no post data).
2. There are real visual glitches: the shift between the normal and fight looks pops in one frame, pier posts z-fight the deck, NPCs float or sink (by 0.19-0.25 m), bullet holes hang in mid-air at the invisible sea wall, the muzzle-flash cones are mostly culled in ADS, the gun clips through walls, and tracers are under a pixel wide past about 10 m.
3. Nothing here is a crash. Fix order for M1: cop colours, then the fight-look blend times, then post stack setup. Fists are the first thing every player sees in M1, and they are currently two bare skin balls.

Engine note: SNOW is Unity 6 URP (Gamma colour space, `ProjectSettings.asset:50`), not Godot. I reviewed it as URP. Every finding below comes from reading the code and needs a Unity test.

## Bugs

| ID | Sev | File:line | Steps | Impact | Suggested fix |
|---|---|---|---|---|---|
| SH-01 | High | SnowGame.Play.cs:551, SnowGame.cs:148, Person.cs:10 | Spawn any cop or Pike | Shirt `#3b4f84` (V 52%) instead of `#2d3e6b`. Pants fall back to the civilian default `#3a4256` instead of `#1f2d50`. Breaks bible §7 (cop value <= 35%), and the Blender previews (characters.py:165) don't match the game | Add a single `PoliceLook` constant with shirt `#2d3e6b`, pants `#1f2d50`, hat `#1f2d50` |
| SH-02 | High | SnowGame.Play.cs:380, SnowGame.cs:494-502 | Fire near a cop | `intensity` jumps 0→1 in one frame. When wanted ends (Play.cs:325) it snaps 1→0.24. Bible §8 asks for a 1.2 s blend in and 4 s out after 8 s quiet | Keep a smoothed `moodT` that moves toward the target with `MoveTowards` (rate 1/1.2 going up, 1/4 coming down, after an 8 s quiet hold). Map M1 stars 1-3 onto it |
| SH-03 | Medium | SnowGame.cs:495-502 | Get wanted | Sun goes to cool `#bfc7e6` at 0.7 and the sky and fog go to grey `#595e6b` (70%), so distant pastel walls fog to grey. Bible: sun `#ffb98a` at 0.75, ambient `#7a8fb0`, town stays pastel. Roam sun is 1.25 (bible 1.0) and roam ambient is `#cfe9ff` (bible `#9fc4e8`). Ambient ground is never lerped | Use the bible values. Lerp all three ambient colours. Don't drive fog colour to grey |
| SH-04 | Medium | SnowURP_Renderer.asset:30, SnowGame.cs:73-76 | Get wanted | `postProcessData` is null and the code-built camera never sets `renderPostProcessing`, so exposure, saturation, contrast, vignette and split toning (bible §8) can't render at all | Assign PostProcessData, set the camera's `UniversalAdditionalCameraData.renderPostProcessing = true`, and add a global Volume whose weight follows SH-02's `moodT` |
| SH-05 | Medium | Town.cs:125,128 | Walk onto the pier (Marco) | Post tops at y = -0.4 + 1 = 0.6 are exactly level with the deck top (0.2 + 0.4 = 0.6), so six brown discs flicker on the deck | Post height 1.9, or start them at -0.5 |
| SH-06 | Medium | SnowGame.cs:143-144, Town.cs:126 | Look at Marco or the crates | Placed at y 0.4, but the deck top is 0.6, so they sink 0.2 m. The pier collider top is 0.4, so the player also walks 0.2 m inside the deck | Set the deck at 0.4 tall, base 0, or move everything to 0.6 |
| SH-07 | Medium | SnowGame.Play.cs:624 | Watch a cop cross a road | Cops always sit at y 0.25 (sidewalk height), so they float 0.19 m over the road (top 0.06) and sink 0.1 m in the park (0.35). Their shadows show the gap | Raycast down for ground height, or use one height table |
| SH-08 | Low | SnowGame.cs:149, 164, 184+352 | Look at Pike, the stash benches, the beach customer | Pike and the benches use door.y = 0, so they sink 0.25 into the sidewalk. The beach customer stands at 0 + 0.25 on sand (y 0), so they float 0.25 | Same ground-height helper as SH-07 |
| SH-09 | Medium | SnowGame.Feel.cs:87-94, Town.cs:91-96 | Stand on the beach and shoot at the sea | The ray hits the invisible sea wall (front face at Shore+2). A black hole and a dust puff hang in the air over the water. The same happens at the town edges, and around Blender cars and buildings, whose box colliders don't follow the rounded mesh | Put invisible walls on a `NoDecal` layer and skip decals on it. Only place a decal when the collider belongs to a renderer whose bounds contain the hit point |
| SH-10 | Medium | Shapes.cs:142-166, SnowGame.Feel.cs:163-166 | ADS and fire | The flash cones point away from the camera and have no base, and their outward normals lean toward the tip. Back-face culling hides the ±11° petals and most of the ±33° ones, so mostly only the core sphere shows | Use camera-facing crossed quads or a double-sided unlit material (`_Cull` 0), or add a base cap |
| SH-11 | Medium | SnowGame.Play.cs:39-73, :27; Feel.cs:269 | Walk face-first into a wall with the pistol out | The view model sits about 0.66 m in front of the eye but the player radius is 0.38, so the gun pokes about 0.28 m through walls, cops and props. It also stretches with the sprint FOV (+8°) | Add a URP Render Objects pass or an overlay camera for a `ViewModel` layer, with its own fixed FOV |
| SH-12 | Medium | SnowGame.Play.cs:58-59 | Start a run (M1 begins fists-only) | Fists are two `#f2c49b` skin spheres with no arms. The pistol art has tan gloves `#8a5a3c` and orange sleeves (bible §4), so hand colour changes when you switch weapons | Make FP hands with gloves, sleeves and cuffs from the bible. This needs a Blender FP_Fists asset |
| SH-13 | Medium | SnowGame.Play.cs:501 | Shoot at a wall 20 m away (1080p, 78° FOV) | Tracer width is 0.008-0.022 m, and one pixel at 20 m is about 0.028 m. MSAA is off (SnowURP.asset:28), so the tracer shows as a broken sub-pixel line for about 3 frames | Keep the tracer a constant 1.5-2 px wide on screen (scale the width with distance), or turn on MSAA x4 |
| SH-14 | Low | SnowGame.Play.cs:60 | Switch to slot 4 holding a 6/0 pack | The hand six-pack is built once with 3 pink tops, so it shows the wrong mix. Pink means contraband, so the player reads the wrong thing | Rebuild or recolour it when the held pack changes |
| SH-15 | Low | SnowGame.cs:94,105; SnowURP.asset:57-58,66 | Title screen | `QualitySettings.shadowDistance = 80` does nothing in URP (the asset says 50 with 1 cascade). `LightShadows.Soft` is ignored because soft shadows aren't supported. The title orbit camera is about 79 m from the town centre, so the town shows no shadows | In the URP asset: 2 cascades, 80 m, soft shadows on. Drop the dead line |
| SH-16 | Low | Town.cs:327, 238, 89; Feel.cs:184 | — | `Mat(hex, smooth, metal)` arguments are swapped on the primitive car (smooth 0.6, metal 0.2). Windows use metal 0.2 and water 0.1, both inside the forbidden (0.05-0.25) band. Shells are smooth 0.8 vs brass 0.6 | Car `Mat(c, 0.25f, 0.55f)`. Glass and water metal 0. Brass `#d9a441`, 0.6/0.9 |
| SH-17 | Low | Town.cs:325, SnowArt.cs:126 | Look at Blender cars | Paint goes through the `SNX_shirt` slot, so it comes out as fabric (metal 0, smooth 0.2) instead of car paint (metal 0.5-0.6). It also shares a cached material with shirts of the same colour | Add an `SNX_paint` role that uses 0.25/0.55 |
| SH-18 | Low | SnowArt.cs:133-144 | Import a Blender material named `SN_7a8494_m8_s6.001` | `int.TryParse("6.001")` fails, so smooth silently becomes 0.35. Emissive strength is 2.5 but Blender and the bible use 3 | Strip `.NNN` before splitting. Use 3 |
| SH-19 | Low | Shapes.cs:30 | Typo a hex | `Hex` fails silently and returns (0,0,0,0): black material, invisible sign text | Log a warning and return magenta, like `SnowArt.Valid` |
| SH-20 | Low | SnowGame.cs:46-51,142,155 | — | Civilian colours aren't in the bible sets (`#6ec6ff #9bd36a #ffcf4a #c79bff #ff9fd0 #b7a58a #e8a23c #7b4fd6`). Caps `#111111`/`#222222` are dark-on-dark heads, which bible §7 reserves for cops. Dex's backpack `#3d5a80` sits on the edge of the navy band (hue 214°, V 50.2%) | Snap colours to the bible sets. Hats use shirt colours or `#e04848`/`#3a7bd5` |
| SH-21 | Low | Town.cs:353, 228, 43 | Look at a primitive vending machine | A `#ff6fa8` contraband top is shown on the public machine. Flowers `#ff6f9a` (342°) and the arcade sign `#ff6fe0` (313°) sit just outside the reserved pink band but read as the same pink | Vending top `#d6dde6`. Flowers `#ffd34d`/white. Arcade sign `#9b7bff` |
| SH-22 | Low | SnowGame.Play.cs:491; Hud.cs:82 | Hit a cop, take damage | Hit puff is `#ff5d5d` and the damage edges are pure `#ff0000`. Bible: stylised `#b8323a` only, no red tint | Use `#b8323a` for both |
| SH-23 | Low | SnowSignText.shader:47-52 | Wanted at 21:00 | Sign text is unlit, so it stays full bright while the board darkens and glows in the fight look | Multiply by `_MainLightColor` × a mood factor, or set `_Color` from script |
| SH-24 | Low | Scenes/SNOW.unity:29 | Look at a window or the sea (smooth 0.85) | The default procedural skybox drives reflections, so you see a grey-brown horizon that doesn't match the solid-colour sky | Use a flat-colour reflection cubemap or a custom reflection matching `#9fc4e8` |
| SH-25 | Low | SnowArt.cs:110 | Quality Medium (lodBias 0.7) | LOD1 at 25% screen height switches on at about 15 m on Ultra but about 5 m on Medium, so mid-range NPCs visibly pop | Set the threshold per class (characters about 0.12) |
| SH-26 | Low | SnowGame.cs:480 | Still wanted at 22:00 | The Summary orbit keeps the last fight look (grey) | Reset the mood in `EndDay` |
| SH-27 | Low | Town.cs:41 | — | Police sign is white on `#2d3e6b`. Bible: `#2d3e6b` on `#e3e8f2` | Swap them |

**Gamma risk (not a bug yet):** URP's newer features (HDR output, the post stack you'd need for SH-04) assume Linear. If you switch to Linear, material, light, fog and ambient colours convert themselves. TextMesh vertex colours (sign text) and the emission multipliers do not and need re-tuning. That needs Unity test.

Checked and found clean: Unlit and Emission shaders survive builds (`SnowBaseUnlit.mat` and `SnowBaseLitEmissive.mat` in Resources keep them). The road crossings and park path overlaps are coplanar but use the same material, so they don't flicker. The six-pack `Can0-5` numbering matches `Town.SixPack`. `SixPack` swaps materials per renderer and never mutates a shared one.

## Open questions
1. Should the fight look move from "cool grey" (current) to the bible's warm and dim (§8)? I recommend the bible.
2. Can the view model get its own layer and overlay camera (SH-11)? That touches the camera setup the gameplay-programmer owns.
3. Should we switch to Linear colour space now, before the post stack goes in?

## Depends on
- technical-artist: the post Volume and mood blend (SH-02/03/04)
- art-director: civilian palette snap (SH-20/21)
- gameplay-programmer: ground-height helper (SH-06/07/08), decal layer (SH-09)
- 3d-artist/Blender: FP fists asset (SH-12)
