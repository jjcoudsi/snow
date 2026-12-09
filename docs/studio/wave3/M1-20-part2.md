# M1-20 part 2 review — art-director

Commit `832060b` (technical-artist): `Person.cs`, `SnowArt.cs`, `Shapes.cs`, `Editor/SnowArtImport.cs`, plus 8 renders and `renders/m1_20_looks_render.py`. I compared it against `docs/art-bible.md` and the approved v1.1 extensions (`docs/studio/wave1/art-director.md` §1a-1e, GAME_PLAN D38). I looked at all 8 renders.

## Verdict: PASS (with fixes)

Nothing blocks merge. R1-R4 must be done before M1-20 closes. O1-O7 are optional or notes.

The renders are Blender/Cycles scenes built from the shipped FBX files using the numbers in the code. They are not Unity. **No game code calls `BuildMotelRoom7`, `BuildLeftyDoor`, `ProductColors` or `OutfitColors` yet** (that wiring belongs to M1-wiring), so the interiors, bands and outfits can't be seen in game until it lands.

Shadow compile, run now: `SHADOW COMPILE: PASS (Parity, Player, Editor, EditorScripts)` (0 warnings, 0 errors).

## Judgement by check

| Check | Result | Notes |
|---|---|---|
| Dex | Pass | Purple `#9b7bff`, dark pants, white cap, skin `#8a5a3a` and a backpack all match 1b. |
| Skater Jo | Pass | Yellow `#ffd34d`, denim `#4f6d8f`, blue beanie. Matches. |
| Brenda | Pass (O5) | Coral, bun with hair `#5a3a22`. Pants `#3a4256` are navy (see O5). |
| Old Walt | Pass | Khaki `#b7a58a` (a newly allowed shirt colour), brown pants, brown beanie `#8a4b2a`, grey hair. Reads as older and distinct. |
| Lefty (gun dealer) | Pass (R1) | White shirt, red beanie, skin `#5e3b26`, Big build: all match 1b. **The apron reads as a flat brown board or clipboard held to the chest**, not cloth (see R1). |
| Officer Pike | Pass (O2) | Navy on navy, gold badge, holster, Big build. `Looks.Canon` forces "never a drawn gun". In the cast render he is only slightly wider than a patrol cop. |
| Patrol cop | Pass | Shirt `#2d3e6b` (V 42%, inside D38's ≤45% rule), pants and cap `#1f2d50`, gold cap badge and chest badge, holster block 0.1 × 0.2 × 0.12 on the right hip, shoulders ×1.08. Fixes M17 / AD-01 / AD-02. |
| Cops vs civilians at distance | Pass | In `m1_20_cast_far.png` (40 m) the two cops are the only dark-on-dark figures, and the flared peaked cap with its gold dot reads by shape alone. The figures there are about 110 px tall, so this is not the bible's 64 px test. That test still needs Unity (James list, item 3). |
| 3 outfits | Pass (O6, O7) | Sleeve/cuff colours and the 3rd-person shirt/hat match 1d exactly. In `m1_20_outfits_fp.png` the three sleeves are clearly different and the glove stays separate by hue. `Recolor` also treats FP_Pistol's baked sleeve and cuff as slots, so the pistol changes with the outfit too. |
| Product band colours | Pass | `SnowArt.ProductBand` matches 1a for all 6 ids (`#c9b38a`, `#f4a259`, `#e2574c`, `#7fd1b9`, `#2f7fe0`, `#7a4fd6`). Unknown ids fall back to carrier blue `#1d559c`, which is no product cue. None of them is pink or in the police band. Part 2 has no band render; checked by reading the code. |
| Room 7 | Pass (R4) | `m1_20_room7_spawn.png` reads as a cheap motel room: pack bench with empty trays and a kraft supply box, nightstand lamp, coral bed, and a funeral card visible on the bed. Spawn faces into the room. Placement in the motel has a problem (R4). |
| Lefty's nook | Pass with ruling (R2, R3, O1) | See the ruling below. |
| Tri caps | Pass (O3) | `SnowArtImport` checks LOD0 and `_LOD1` against bible §6 plus my rulings: landmark 6,000/2,000, interiors 8,000, FP_Fists 9,000, wardrobe and counter 2,000/700. It logs an error on import and adds the menu **SNOW/Art/Check Tri Caps**. The caps are correct; only Unity can run the check. Runtime extras are cheap: the holster and apron are RBox with seg 4 (192 tris each). |
| Originality | Pass | Chunky, round-headed, googly-eyed toy figures. The uniform is a generic peaked cap and badge. No character, logo, layout or prop is taken from another game. |
| Product stays abstract | Pass | The only product art is cans in carriers and a kraft supply box with a blue peak stamp. No bags, bricks, powder or lab gear. The pegboard guns are covered or lit shapes, and the price is UI. |

## Ruling: Lefty's nook (deviation)

As built: the arcade's back wall is solid, so the nook is a 0.78 m deep box (`Room` squashed to z 0.3) whose threshold stands 1.5 m off the back wall. The counter sits in front of it, so the whole unit sticks out about 2.2 m from the wall face, roughly 1 m into the sidewalk.

**Ruling: ACCEPTED for M1 as a bump-out annex. D28 (doorway counter, no walk-in) holds, conditional on R2 and R3.** A small built-out staff hatch on a back wall is believable, and "a door in the back that opens onto a counter" survives. What doesn't work yet:
- It reads as a **free-standing grey kiosk or ticket booth**, not part of the arcade (`m1_20_lefty_side.png`). It also covers one of the arcade's back windows (`m1_20_lefty_door.png`).
- **The lit pistol, the shop's main visual cue, is hidden behind Lefty's head** in the open view. Only the two tarp lumps show.
- Sidewalk: the level-designer must confirm at least 2.0 m of clear walking width past the annex, and that ped/cop paths don't route through it.
- A full 7 × 5 m room (wave 1 §1e) stays deferred until a building with a real opening exists (M2+).

## Required fixes

| # | Asset / file | Fix | Owner | Required? |
|---|---|---|---|---|
| R1 | Lefty apron (`Person.AddExtras`) | Make it read as cloth, not a board. Use a narrower bib (≈0.6 of torso width) over the chest, a wider skirt from belt to mid-thigh that wraps slightly round the torso, and a neck strap (capsule r ≈0.025 over the shoulders/neck) plus waist ties at the sides. Keep `#6b4a33`, sink it into the shirt by at least 20% of its thickness, and keep it under 600 tris. | technical-artist | Yes |
| R2 | Lefty nook (`BuildLeftyDoor`) | Make the lit pistol visible from the alley at 3-5 m with Lefty standing there. Shift `LeftySpot` about 0.45 m sideways (his left), or move the lit pistol on the pegboard so it shows beside or above his shoulder. Re-render `m1_20_lefty_door.png`. | technical-artist | Yes |
| R3 | Lefty nook exterior | Make it read as part of the arcade, not a kiosk: clad the annex sides and top in the arcade's wall colour, with its trim colour and plinth (wall = trim hue rule). The grey steel stays only on the door and frame. Keep the annex ≥ 0.3 m clear of every arcade back window; slide it along the wall if needed, and check against Unity's mirrored x. | technical-artist | Yes |
| R4 | Room 7 / `Bld_motel` | The motel's wooden room-door slab at x = +7.8 (`Tools/Blender/buildings.py:204-206`, 1.6 × 0.25 × 2.2) is baked into the building mesh, and Room 7's door sits 0.12-0.32 m behind it. The carved colliders let the player through, but the slab still shows: **the player walks through a closed door, and the brass "7" plate can't be seen from the walkway.** Split that slab into its own child (e.g. `RoomDoor7`) and hide or swing it in `MotelRoom.SetDoorOpen`, or drop it and let Room 7's own door fill the opening. The player must be able to see a "7" from outside. | technical-artist | Yes |
| O1 | Lefty nook | The runtime z 0.3 squash also squashes bevels to 30% in depth (against §3). When `interiors.py` is next touched, author a real 0.8 m nook and drop the scale. | technical-artist | Optional |
| O2 | Pike | Big reads only slightly wider than the ×1.08 patrol cop. If the story needs Pike picked out at range, use the UI name tag. No body colour (navy and gold stay generic police). | game/UI design | Note |
| O3 | `SnowArtImport.Cap` | The `Char_Gear` comment says the 1,000-per-NPC cap is "checked in the table". It isn't. Add a per-piece check (Backpack/Badge/CopGun ≤ 1,000) or fix the comment. | technical-artist | Optional |
| O4 | `Looks.Cop` | Every patrol cop has skin `#f2c49b`. Pick from the allowed skin set by spawn seed, so the uniform does the reading and the faces vary. | technical-artist | Optional |
| O5 | Brenda / bible | Pants `#3a4256` (hue 222°, V 34%) are in the allowed §4 pants set but break §9 ("no navy on civilians"). She still reads as a civilian because of her shirt and bun. The bible owner should settle §4 vs §9. If §9 wins, use `#6b5a45` or `#2b2b30`. | bible owner | Note |
| O6 | Beach tee cuff (my own 1d spec) | Cuff `#2b8a6d` has the glove's value (V 54%), and sleeve `#3fae8c` is 14 points above it. Hue separates them in the render. If they merge under fight-mood saturation −20, lighten the cuff to `#34a382` (V 64%). | technical-artist | Optional |
| O7 | Night hoodie (my own 1d spec) | The 3rd-person shirt `#c79bff` is a light purple near Dex's `#9b7bff` ("purple = Dex"). It is clearly lighter in the render. Accepted. | — | Note |

## Needs James in Unity (visual list)

Items 5-8 need the M1-wiring calls first.

1. **SNOW/Art/Check Tri Caps**: run the menu and confirm "all within caps". Reimport `Resources/Art` and confirm no "over budget" errors in the Console.
2. **Cast in URP** (spawn Dex, Jo, Brenda, Walt, Lefty, Pike and a patrol cop side by side in daylight and in the fight mood): colours match the renders, and Pike looks visibly bigger than a patrol cop.
3. **Cops vs civilians at 40 m on the real street**: shrink the view until a figure is about 64 px tall and check the cop is still picked out by the cap alone. Check the holster sits beside the hanging right arm without clipping it.
4. **Lefty's apron** (after R1): reads as an apron from the counter distance, with no gap and no clipping through the shirt.
5. **Outfits**: change outfit at the wardrobe. FP_Fists and FP_Pistol sleeves and cuffs recolour (starter orange, beach teal, hoodie violet), and the beach cuff stays distinct from the glove in the fight mood (O6).
6. **Product bands**: a Street Cut six-pack (kraft carrier) and a Beach Powder one (orange band and tab) in hand, on the bench and in the vending machine. Contraband lids are hot pink in URP, not muted (TA-13).
7. **Room 7**: after sleeping you spawn inside, facing into the room. Check the wardrobe and funeral-card yaws are right (Blender→Unity mirror conversion), the room light is warm with no sun leaking through walls, there's no gap at the walls or ceiling, and the facade door (R4) and the "7" plate show from the walkway.
8. **Lefty's nook**: which side of the arcade it lands on, whether it covers a back window (R3), and the clear sidewalk width. The 0.3 m slot between the annex back and the wall must not let you wedge in or see inside. "STAFF ONLY" must read and not be mirrored. Lefty must disappear when the door is shut. The lit pistol must show (R2).
