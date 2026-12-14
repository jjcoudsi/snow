# SNOW Art Bible C: "Grounded Semi-Real Bayview" (v2, 2026-12-14)

**Author:** art-director · **Status:** source of truth for all new art. Supersedes `docs/art-bible.md` (v1, the rounded pastel cartoon look). v1 stays in the repo for history and for any art not yet replaced.
**Decision:** James picked Direction C from `docs/studio/wave4/ART_DIRECTIONS.md`: Mixamo people, with the town re-arted to match.
**Hard limits:** free assets only · Unity 6 URP · 60 fps at 1080p on a GTX 1660 (6 GB VRAM).
**Companion docs:** `MIXAMO_DOWNLOADS.md` (characters and clips to download), §9 of this file (town re-art list).

---

## 0. The look in one paragraph

Bayview is a sun-bleached Southern California beach town, as if you were standing on the boardwalk at 4 pm in late summer. The **people are believable**: normal proportions, real hands, real clothes. The **town is real materials** (asphalt, stucco, brick, wood siding, painted metal), but the paint has faded in the sun into soft pastels, so the tone stays warm, bright and a little funny. It is a crime game, but **not grimy or grey**. Think of a sunny early-2010s open-world crime game, never a rainy noir one. The colour stays in the walls, the sky and the signs. The darkness stays in the uniforms and in what you're doing.

**Keep from v1 (SNOW identity):** pastel building palette (now faded and textured), navy-and-gold cops as the only dark-on-dark figures, Snowcap Cola blue, the one hot pink (special can), sunny roam vs tense fight mood, no real brands.
**Drop from v1:** rounded blob shapes, 3.3-head characters, 1.3-1.6x exaggerated features, "no textures", the 0.004 m bevel rules, oversized hands, 1.15x props.

---

## 1. Scale and proportions

| Rule | Value |
|---|---|
| Units | 1 Unity unit = 1 m, real scale everywhere |
| Characters | Mixamo stock height, about 1.65-1.85 m (7-7.5 heads). Never rescale a character by more than ±5% (it breaks retargeted clips and the crowd reads as wrong) |
| Props | Real size (1.0x). Existing v1 props were built at 1.15x for the old 2.18 m people, so scale them by **0.87** in the spawn table until they are replaced |
| Doors | Real doors: 0.9-1.0 W x 2.1-2.2 H (shop double doors 1.8 W). The v1 buildings' 2.1 x 2.7 doors are accepted for now (they read as commercial doors), and replacement buildings use real sizes |
| Storey | 3.0-3.4 m (unchanged) |
| Camera | First-person eye height 1.65 m (it was tuned for 2.18 m people: **engineering must lower it**), FOV 70-75 |

---

## 2. Palette (sRGB hex)

Real-world materials carry texture, so these are **albedo targets** for tint and the average colour of a texture, not flat colours. An albedo texture's average must sit within ±8% value of the target. Albedo must stay between 30 and 240 sRGB (no pure black or white albedo: PBR breaks).

### 2.1 Town walls: "sun-faded pastel"
The v1 pastels, pulled down in saturation and value so they look like old paint on stucco instead of candy. Rule: **saturation 12-28%, value 72-90%**. Trims are the same hue, **saturation 30-50%, value 40-65%**.

| Building | Wall (stucco/paint tint) | Trim | Was (v1 wall) |
|---|---|---|---|
| Motel | `#e8b4a6` faded coral | `#b5554a` | `#ffb3a7` |
| Diner | `#ecdca0` sun yellow | `#c08a3a` | `#fff0a8` |
| Apts | `#b4d8c8` sea-foam | `#3f8a72` | `#b9eedb` |
| Garage | `#c9c4bc` concrete grey | `#77706a` | `#d4cfc8` |
| Laundro | `#bccbe0` powder blue | `#4f68ad` | `#cfe0ff` |
| Police | `#d9dde6` cool white | `#2d3e6b` (navy, reserved) | `#e3e8f2` |
| Apts2 | `#e6bfd0` dusty pink | `#a65580` | `#ffd0e6` |
| Arcade | `#c9bde0` lavender | `#5e449e` | `#ddc6ff` |
| Shops | `#eee2c4` cream | `#a8873e` | `#fff3d1` |
| Church | `#ebe4d6` limewash white | `#8a6446` | `#f7f1e6` |
| Depot | `#d6e3ea` pale blue-grey | `#2f6db8` (Snowcap blue) | `#eaf7ff` |

### 2.2 Ground, nature, sky
| Use | Hex (albedo avg) |
|---|---|
| Asphalt (aged, sun-bleached, not black) | `#4f4f52` |
| Fresh asphalt patch | `#3a3a3d` |
| Sidewalk concrete | `#b8b3a8` |
| Curb | `#a9a59c`, red curb paint `#9e3a33` |
| Lane paint white / yellow | `#d8d6cf` / `#d9b445` (worn, never pure) |
| Beach sand | `#d9c49a` |
| Grass (dry Californian, not lawn green) | `#7f9450` |
| Palm fronds / trunk | `#5f7d3c` / `#8a6f52` |
| Sea | `#2f8fa0` shallow → `#1f5f7a` deep |
| Sky zenith / horizon (roam) | `#6fa6d8` / `#d6e4ee` |

### 2.3 Civilians (clothing tints)
Clothes keep v1's cheerful range, but at **real-fabric saturation (25-60%)**. Shirt value ≥ 50%. Colours are applied as a **tint multiply** over the Mixamo albedo (see §5.3), so the folds and fabric detail stay.

| Slot | Allowed tints |
|---|---|
| Tops | `#d9776a` coral · `#e0bf5a` mustard · `#6fbf95` mint · `#6aa9d6` sky · `#d98fb3` rose · `#8f80c9` lilac · `#f2f0ea` white · `#d9955a` orange · `#7fb8a8` teal · `#bfb39a` khaki |
| Bottoms | `#4a5266` denim · `#6b5a45` brown · `#c2ae88` khaki · `#5a7591` light denim · `#2e2e33` charcoal · `#ddd5c2` stone |
| Skin | Never tinted. Use the Mixamo character's own skin texture. Cast diversity comes from picking different characters |

**Civilian ban (kept from v1):** no top or jacket with hue 205-235° **and** value < 50% (navy belongs to police). No gold-coloured metal larger than a belt buckle or watch. No hot pink (hue 325-340°, sat > 50%).

### 2.4 Reserved colours
| Use | Hex | Only on |
|---|---|---|
| Police navy (shirt) | `#2d3e6b` | Cops, police station trim and sign |
| Police navy dark (trousers, cap) | `#1f2d50` | Cops |
| Police gold (badge, cap badge, stripe, patch) | `#d9b24a` albedo, metallic 1.0, smooth 0.6 | Cops |
| Snowcap blue | `#2f7fe0` (can), `#1d559c` (dark) | Snowcap cans, carrier, vending, depot, billboards |
| Special-can pink | `#ff6fa8` | The special Snowcap can top only |
| Vending glow | `#4aa8ff` emissive | Snowcap machines |

### 2.5 Guns (semi-real)
| Part | Albedo | Metal | Smooth |
|---|---|---|---|
| Slide (blued or parkerized steel) | `#3c3f44` | 1.0 | 0.45-0.55 |
| Frame (polymer) | `#26282c` | 0 | 0.35 |
| Wear on edges (mask) | `#8a8d92` | 1.0 | 0.6 |
| Brass | `#c9a24a` | 1.0 | 0.65 |
| Sights | white dots `#e8e8e8` (not emissive; emissive only for a night-sight upgrade) | 0 | 0.4 |

**First-person readability rule (kept, retuned):** slide, frame and sleeve/glove must differ by ≥ 12% value from each other, so the gun never melts into the arm.

---

## 3. Materials and PBR rules (URP Lit, metallic workflow)

### 3.1 Value ranges
| Class | Metallic | Smoothness | Notes |
|---|---|---|---|
| Fabric (cotton, denim, uniform) | 0 | 0.05-0.25 | Normal map required on hero cast and cops |
| Leather (belt, holster, shoes) | 0 | 0.30-0.50 | |
| Skin | 0 | 0.35-0.45 | No subsurface shader (cost). Mixamo textures as shipped |
| Hair | 0 | 0.25-0.40 | Alpha-clip, never alpha-blend (sorting and cost) |
| Stucco / plaster / paint | 0 | 0.05-0.20 | |
| Brick, concrete, asphalt | 0 | 0.05-0.25 (wet patch decal up to 0.6) | |
| Wood (painted siding / raw) | 0 | 0.15-0.35 / 0.10-0.25 | |
| Painted metal (signs, lamp posts, vending) | 0 | 0.35-0.55 | Painted metal is **not** metallic |
| Bare metal (steel, chrome, brass, badge) | 1.0 | 0.50-0.85 | |
| Car paint | 0 (clear-coat look via smoothness) | 0.75-0.85 | Body only. Trim chrome is bare metal |
| Glass | 0 | 0.90-0.95 | See §3.4 |
| Emissive (neon, screens, vending) | -- | -- | HDR intensity 2-6. Bloom catches it, so no extra glow cards |

**Forbidden:** metallic between 0.05 and 0.95 (real things are metal or they're not; the only exception is a dirt/rust mask texture), smoothness > 0.95, albedo outside 30-240 sRGB, baked lighting or AO inside albedo on new textures (CC0 sources already ship AO as a separate map, so use that).

### 3.2 Texture sizes and format (GTX 1660 budget)
| Asset | Albedo / Normal / Mask size | Notes |
|---|---|---|
| Crowd NPC (generic townsperson) | 1024 | Mixamo ships 2K. Set the **Max Size 1024** import override |
| Named cast, cops, player body | 2048 | |
| First-person arms + pistol | 2048 | Seen full-screen; it's worth it |
| Tiling building materials (stucco, brick, siding) | 1024 | Tile at 2-3 m real size. Use a detail/variation mask to break tiling |
| Ground (asphalt, sidewalk, sand) | 2048 | Biggest screen area |
| Props (bins, benches, vending) | 512-1024 | Use a trim sheet or atlas where possible |
| Signs / decals (graffiti, posters, stains) | 512-1024 atlas | One decal atlas for the town |

- Formats: BC7 for albedo (sRGB) and mask, BC5 for normal, mipmaps on, aniso 4x for ground, 2x elsewhere.
- **Channel-pack** metallic (R), AO (G), detail mask (B), smoothness (A) into one URP "mask map" style texture per material, so each material uses 3 textures (Albedo, Normal, Mask).
- **VRAM budget for textures in the town scene: ≤ 1.5 GB.** Check it with the Memory Profiler before each art merge.

### 3.3 Triangle and draw-call budgets (replaces v1 §6)
| Asset | LOD0 | LOD1 (>15 m) | LOD2 (>40 m) | Materials |
|---|---|---|---|---|
| Crowd NPC | ≤ 25k (Mixamo stock) | 8k | 2.5k | ≤ 4 |
| Cop / named cast | ≤ 30k | 10k | 3k | ≤ 5 |
| FP arms + pistol | ≤ 30k | -- | -- | ≤ 6 |
| Building (shell + windows + sign) | ≤ 20k | 6k | 1.5k | ≤ 7 |
| Car | ≤ 15k | 5k | 1.2k | ≤ 5 |
| Body-scale prop | ≤ 3k | 1k | 300 | ≤ 2 |

LODs: use Unity 6 **Mesh LOD** auto-generation on import for Mixamo characters (no Blender). Frame budget: ≤ 2 M tris visible, ≤ 1,500 draw calls (SRP Batcher on), ≤ 30 skinned NPCs within 40 m, with the rest culled or switched to LOD2. Skinned NPCs beyond 25 m update animation at half rate (Animator culling mode "Cull Update Transforms").

### 3.4 Glass and windows
- Storefront and building windows: **opaque** URP Lit, smoothness 0.92, albedo `#2b3640`, plus a reflection probe per block. No transparency on exterior windows (sorting and overdraw).
- Optional upgrade for shopfronts: a cheap "fake interior" texture (a photo-style interior card set 0.5 m behind the glass). Not for M1.
- Real transparency only for the vending machine front, car windows and interior doors, and only when the player can see through them.

---

## 4. Lighting and post (keeps the SNOW mood)

Owned by the technical-artist. These are the targets.

### 4.1 Roam (default, sunny)
| Parameter | Value |
|---|---|
| Sun colour / intensity | `#fff0d8` / 2.0-2.5 lux-ish (URP intensity), elevation 38-45°, azimuth so building fronts on the main street get light |
| Shadows | Soft, 2 cascades, max distance 80 m, resolution 2048 |
| Ambient | Gradient sky `#8fb6dc` / equator `#d8d2c4` / ground `#8a7a60` (warm sand bounce), or the HDRI below |
| Sky | Procedural sky or a CC0 HDRI from Poly Haven, for example `kloofendal_48d_partly_cloudy_puresky` (https://polyhaven.com/a/kloofendal_48d_partly_cloudy_puresky). 2K HDRI is enough |
| Reflection probes | 1 baked probe per street block, box projection on shopfronts |
| Tonemapping | **ACES** |
| Post exposure | +0.2 EV |
| Colour adjustments | Saturation +8, contrast +8, a slight warm white balance (temperature +6) |
| Split toning | Highlights `#ffe8c8`, shadows `#4a5a78`, balance +20 (warm sun, cool shade: the "beach town at 4 pm" look) |
| Bloom | Threshold 1.1, intensity 0.4, scatter 0.6 (neon and sun glints only) |
| SSAO | On (URP Renderer Feature), intensity 0.6, radius 0.3, half-res |
| Vignette | 0.12 |
| Fog | Linear, `#d6e2ea`, start 60 m, end 220 m (sea haze; it also hides the draw distance) |
| Film grain, chromatic aberration, motion blur | Off (motion blur optional in settings) |

### 4.2 Fight (blend in 1.2 s, out 4 s after 8 s without shots; the timings and triggers are unchanged from v1 §8)
| Parameter | Roam → Fight |
|---|---|
| Sun colour / intensity | `#fff0d8` → `#ffc49a`, ×0.8 |
| Post exposure | +0.2 → −0.2 EV |
| Saturation | +8 → −18 |
| Contrast | +8 → +22 |
| Split toning shadows | `#4a5a78` → `#2a2550` |
| Vignette | 0.12 → 0.32, colour `#1a0f14` |

**Never:** black-and-white, full-screen red tint, or gore. Blood is a small dark-red decal (`#6e1a1e`, smoothness 0.6), never a splatter. The walls must still read as different colours during a fight.

### 4.3 Night (later milestone)
Sodium streetlights `#ffb36b`, neon signs as the main colour, moon fill `#6f86b8`. Not in M1.

---

## 5. Characters

### 5.1 Source
- **Mixamo only** for bodies and clips (see `MIXAMO_DOWNLOADS.md`). One rig family (Mixamo skeleton) → Unity **Humanoid** avatar. Every clip plays on every body.
- Don't mix in characters from other styles (no low-poly, no toon). If a role has no Mixamo body, recolour the closest one (§5.3) before bringing in an outside model.

### 5.2 Rules
| Rule | Value |
|---|---|
| Proportions | As shipped. No big heads, no scaled hands |
| Faces | As shipped. Never two copies of the same character within 15 m of each other on screen (crowd spawner rule) |
| Variety | Each body has 2-4 approved tint sets (§2.3), so 8 bodies give 25+ looks |
| Named cast | Each named character (Dex, Tess, Marco, Pike, Vince and the 8 regulars) gets **one fixed body + one fixed tint set** and is never reused for crowd variety in the same scene |
| Accessories | Optional attach points (hand R, head) for phone, cup, cigarette-free props (we don't show smoking), shopping bag, skateboard (Skater Jo) |
| Shadows | Characters cast shadows at LOD0-1 only |

### 5.3 Recolour method (no texture editing needed)
Mixamo characters come with full-colour albedo textures. To recolour clothing without Photoshop or Blender:
- Use one shared character Shader Graph (`SNOW_CharacterTint`): albedo × tint, where the tint is applied through a **mask** chosen per material slot (Mixamo bodies usually split into Body / Top / Bottoms / Shoes / Hair materials, so the material slot *is* the mask). If the top is a separate material, tint it directly.
- To tint a light garment to a dark one (needed for the cop), use a **luminance remap**: `out = lerp(tintDark, tintLight, luminance(albedo))`. Folds and seams survive and the colour becomes exactly the target. This is how a white or light-blue Mixamo shirt becomes police navy.
- Skin and hair materials are never tinted.

### 5.4 Readability: cops vs civilians (updated v1 §7)
| Rule | Value |
|---|---|
| Value | Cop shirt + trousers + cap all ≤ 30% value. Civilians' top ≥ 50% value. Cops remain the only dark-on-dark figures in town |
| Silhouette | **Peaked cap** with a visor on every patrol cop, plus a duty belt (dark band at the waist with a holster on the right hip). No civilian wears a peaked cap |
| Gold | Badge on the left chest (shield, ≥ 7 cm tall in real scale, metallic gold), cap badge, optional shoulder patch. Gold on navy = cop |
| Test | At 40 m, in a 64 px-tall silhouette, a cop must be identifiable by cap + dark value alone. At 15 m the badge glint must be visible in sunlight |

---

## 6. The cop uniform rule (Bayview PD)

Every police character, whatever body it starts from, must end up as:

| Part | Colour / material |
|---|---|
| Short- or long-sleeve uniform shirt | `#2d3e6b` navy, fabric (metal 0, smooth 0.15) |
| Trousers | `#1f2d50` dark navy, optional 2 cm gold stripe down the outside seam |
| Peaked cap | `#1f2d50` crown, black visor `#151517` (smooth 0.7), gold cap badge |
| Badge (left chest) | Gold shield `#d9b24a`, metallic 1.0, smooth 0.6 |
| Shoulder patch (both arms) | Navy with a gold border; the text reads "BAYVIEW PD" (fictional, no real department) |
| Duty belt | Black leather `#1b1b1d`, holster right hip, radio left hip |
| Shoes | Black leather |
| Tactical squad (stars 3-5) | Same navy, plus a dark vest with gold "POLICE" text in a block font, a helmet or no cap; it keeps gold accents |
| Officer Pike (named) | Same uniform, unique body (heavier or older build), sunglasses. Must still pass the cop readability test, because being crooked doesn't change the uniform |

**Never:** real police insignia, a real city name, a real department's badge design, the word "LAPD"/"NYPD"/etc., or the colour combination of a real force's patrol car. Bayview PD only.

---

## 7. Signage and branding

| Rule | Value |
|---|---|
| Brands | Fictional only. Snowcap Cola is the hero brand. Store names come from `Town.cs` labels |
| Sign construction | A real sign material: painted metal or backlit plastic (emissive 1.5-3 on the letters for the motel, arcade and diner neon). Text is rendered with **TextMeshPro** on the sign board, never baked into a texture, so the text stays editable and localisable |
| Fonts (free, OFL licence, from Google Fonts) | **Oswald** (police, depot, utilities: condensed sans), **Pacifico** (diner, motel script neon), **Bebas Neue** (shops, arcade headings), **Roboto Condensed** (small print, posters). Check each font's licence file is OFL before import, and ship the OFL text with the game |
| Sign wear | Every sign gets an edge-wear or dirt mask. No perfectly clean signs except Snowcap billboards (corporate = pristine, on purpose) |
| Snowcap logo | A white mountain peak on blue `#2f7fe0`, wordmark in a rounded bold sans. Never red-and-white, never a script logo, never a contour bottle |
| Street furniture | Street-name signs: green `#2e6b4a` with white text (US style), stop signs allowed (generic), no real road names |
| Graffiti / posters | Decal atlas, fictional tags only, nothing readable as a real gang, brand or person |

---

## 8. Do / Don't

**Do**
- Use real-scale, real-material PBR with the §3 ranges, and check albedo values in the URP Rendering Debugger (Material → Albedo validation).
- Keep the town colourful through faded pastel paint, sky and signs.
- Use tint masks and luminance remaps to recolour Mixamo characters.
- Keep cops navy-and-gold and the only dark figures.
- Use Mesh LOD and import-time Max Size overrides on every character.
- Credit every CC BY asset in `CREDITS.md` and in the in-game credits.

**Don't**
- Don't commit raw Mixamo files to a public repo (see `MIXAMO_DOWNLOADS.md` §6).
- Don't use assets with "only for X", "non-commercial", "editorial" or "no redistribution in source form" clauses that we can't meet, or models from unknown sources (game rips) even if they're labelled CC BY.
- Don't go grimy: no heavy grunge, no rain, no grey-brown palette in the roam state.
- Don't use real brands, real police insignia or real place names.
- Don't use alpha-blended hair, or transparent exterior windows.
- Don't mix in low-poly or toon assets beside the semi-real ones.

---

## 9. Town re-art (summary; the details are in §9.1-9.4)

### 9.1 Free CC0 PBR texture sources
| Source | Licence | URL | Use for |
|---|---|---|---|
| **ambientCG** | CC0 (no credit needed) | https://ambientcg.com · licence: https://docs.ambientcg.com/license/ | Most town materials. Download the **1K-JPG** or **2K-JPG** zip (Color, NormalGL, Roughness, AO; convert roughness → smoothness = 1 − roughness when channel-packing) |
| **Poly Haven** | CC0 | https://polyhaven.com/textures · licence: https://polyhaven.com/license | Hero ground (asphalt, sand), HDRI sky, some walls |
| Poly Haven HDRIs | CC0 | https://polyhaven.com/hdris | Sky and reflections |
| Kenney / Quaternius | CC0 | https://kenney.nl · https://quaternius.com | Not for this look (stylised), except Kenney UI icons |

Normal maps: ambientCG ships **NormalGL**, and Unity wants the **OpenGL (+Y)** convention, so use NormalGL, not NormalDX. Poly Haven: download "nor_gl".

### 9.2 Material list for Bayview
Names follow `M_<Surface>_<Variant>`. Each row lists a primary and a backup texture. Tint = the albedo multiply (§2.1).

| SNOW material | Primary (CC0) | Backup (CC0) | Size | Tint / notes |
|---|---|---|---|---|
| `M_Asphalt_Street` | Poly Haven `asphalt_02` https://polyhaven.com/a/asphalt_02 | ambientCG `Asphalt025A` https://ambientcg.com/view?id=Asphalt025A | 2K | Avg `#4f4f52`. Lane lines are **decals** (white/yellow), not in the texture |
| `M_Asphalt_Lane` (with markings, for long straight roads) | ambientCG `Road007` (dashed centre line) https://ambientcg.com/view?id=Road007 | ambientCG `Road012A` https://ambientcg.com/view?id=Road012A | 2K | UV along the road strip |
| `M_Asphalt_Lot` (parking lots, depot yard) | ambientCG `Asphalt031` (lighter grey) https://ambientcg.com/view?id=Asphalt031 | Poly Haven `asphalt_floor` https://polyhaven.com/a/asphalt_floor | 1K | Painted bay lines as decals |
| `M_Sidewalk_Concrete` | Poly Haven `concrete_pavement` https://polyhaven.com/a/concrete_pavement | ambientCG `Concrete047A` https://ambientcg.com/view?id=Concrete047A | 2K | Avg `#b8b3a8`. Expansion joints every 1.5 m |
| `M_Sidewalk_Pavers` (plaza, fountain, pier entry) | Poly Haven `concrete_pavers` https://polyhaven.com/a/concrete_pavers | ambientCG `PavingStones130` https://ambientcg.com/view?id=PavingStones130 | 1K | |
| `M_Curb` | ambientCG `Concrete034` (smooth light) https://ambientcg.com/view?id=Concrete034 | Poly Haven `concrete_wall_004` https://polyhaven.com/a/concrete_wall_004 | 1K | Red-curb variant: tint `#9e3a33` |
| `M_Stucco_Paint` (main wall for most buildings; one material, tinted per building) | ambientCG `Plaster001` (clean stucco) https://ambientcg.com/view?id=Plaster001 | Poly Haven `painted_plaster_wall` https://polyhaven.com/a/painted_plaster_wall | 1K | **Greyscale-ish base × per-building tint (§2.1)**, so one texture set covers 9 buildings |
| `M_Stucco_Weathered` (back walls, alleys) | ambientCG `PaintedPlaster017` https://ambientcg.com/view?id=PaintedPlaster017 | Poly Haven `plastered_wall_02` https://polyhaven.com/a/plastered_wall_02 | 1K | Same tint, plus a dirt mask near the ground |
| `M_Brick_Red` (garage, depot, alleys) | ambientCG `Bricks059` https://ambientcg.com/view?id=Bricks059 | Poly Haven `brick_wall_02` https://polyhaven.com/a/brick_wall_02 | 1K | No tint. A painted variant uses `painted_brick` (Poly Haven) + tint |
| `M_Brick_Beige` (church, shops plinth) | ambientCG `Bricks075A` https://ambientcg.com/view?id=Bricks075A | Poly Haven `factory_brick` https://polyhaven.com/a/factory_brick | 1K | |
| `M_WoodSiding_Paint` (beach huts, motel upper floor, pier buildings) | ambientCG `WoodSiding009` (clean house siding) https://ambientcg.com/view?id=WoodSiding009 | Poly Haven `blue_painted_planks` https://polyhaven.com/a/blue_painted_planks | 1K | Tint to the wall colour. **Avoid** `WoodSiding001/005/008` (mossy grunge, too dark) |
| `M_Wood_Boardwalk` (pier, deck, benches) | Poly Haven `brown_planks_05` https://polyhaven.com/a/brown_planks_05 | ambientCG `Planks037A` https://ambientcg.com/view?id=Planks037A | 2K (pier) / 1K | |
| `M_Wood_Door` | ambientCG `Wood080` https://ambientcg.com/view?id=Wood080 | Poly Haven `dark_planks` https://polyhaven.com/a/dark_planks | 512 | |
| `M_Trim_PaintedWood` (window frames, cornices, trims) | Flat URP Lit, trim tint (§2.1), smoothness 0.3, plus the shared `SurfaceImperfections` detail normal | -- | -- | Trims are thin, so flat colour + a detail normal is enough |
| `M_Metal_Painted` (sign frames, lamp posts, railings, vending body) | ambientCG `PaintedMetal009` https://ambientcg.com/view?id=PaintedMetal009 (desaturate and tint) | Poly Haven `painted_metal_shutter` https://polyhaven.com/a/painted_metal_shutter | 1K | Metal 0 (painted) |
| `M_Metal_Corrugated` (garage doors, depot, shacks) | ambientCG `CorrugatedSteel007A` https://ambientcg.com/view?id=CorrugatedSteel007A | Poly Haven `corrugated_iron_02` https://polyhaven.com/a/corrugated_iron_02 | 1K | |
| `M_Roof_Flat` (tar/gravel roofs) | ambientCG `Concrete042A` https://ambientcg.com/view?id=Concrete042A | Poly Haven `concrete_floor_painted` https://polyhaven.com/a/concrete_floor_painted | 1K | Seen from rooftops and high cams only |
| `M_Roof_ClayTile` (church, motel office if pitched) | ambientCG `RoofingTiles013A` https://ambientcg.com/view?id=RoofingTiles013A | Poly Haven `clay_roof_tiles_02` https://polyhaven.com/a/clay_roof_tiles_02 | 1K | |
| `M_Glass_Window` | No texture: opaque URP Lit `#2b3640`, smoothness 0.92, plus a reflection probe (§3.4) | -- | -- | |
| `M_Glass_Storefront` | Same, plus an optional interior card (later) | -- | -- | |
| `M_Sign_Board` | `M_Metal_Painted` in the sign background colour, TextMeshPro letters, emissive letters on neon signs | -- | -- | §7 |
| `M_Sand_Beach` | Poly Haven `coast_sand_01` https://polyhaven.com/a/coast_sand_01 | ambientCG `Ground054` https://ambientcg.com/view?id=Ground054 | 2K | Avg `#d9c49a` |
| `M_Grass_Dry` (park, verges) | ambientCG `Grass004` (tinted toward `#7f9450`) https://ambientcg.com/view?id=Grass004 | ambientCG `Grass001` https://ambientcg.com/view?id=Grass001 | 1K | |
| `M_Tile_Interior` (diner, laundromat floors) | Poly Haven `checkered_pavement_tiles` https://polyhaven.com/a/checkered_pavement_tiles | ambientCG `Tiles107` https://ambientcg.com/view?id=Tiles107 | 1K | |
| Shared detail normal / grime | ambientCG `SurfaceImperfections017` https://ambientcg.com/view?id=SurfaceImperfections017 | -- | 512 | Breaks tiling on all walls |

**Count:** about 22 materials, about 60 textures. At 1K BC7 that's ~1.3 MB per texture with mips, so ~120-180 MB total. Well inside the VRAM budget.

### 9.3 Mapping method: no UVs needed on the old buildings
The v1 building FBXs were built from Blender primitives with **no reliable UVs**. Don't unwrap them. Use a **world-space triplanar** URP Shader Graph (`SNOW_TriplanarLit`: albedo × tint, normal, mask; a world-space scale parameter, for example 2.5 m per tile for stucco). Cost: 3 samples per map, which is fine for 11 buildings on a 1660. The existing `SnowArt.Remap()` hook already swaps materials by name at spawn, so the swap is: v1 material `SN_<hex>...` (wall / plinth / trim / glass / wood / white / grey slots, see `Tools/Blender/buildings.py:38-40`) → the C material for that building. **Engineering task, owned by the technical-artist; no code in this doc.**

### 9.4 Which existing models keep their meshes (in `Assets/SNOW/Resources/Art`)
Reviewed against `Tools/Blender/previews/bld_*.png`. The v1 shells are simple boxes with trims, so they hold up with real materials at street distance. Their weak points are the very round 0.6 m wall bevels and the slight taper, which read "toy" up close.

| Model | Verdict | Material slots → C materials | Notes |
|---|---|---|---|
| `Bld_motel` | **Keep mesh** | wall → `M_Stucco_Paint` (coral), plinth → `M_Brick_Red`, trim → `M_Trim_PaintedWood`, wood → `M_Wood_Door`, glass → `M_Glass_Window`, white/grey → `M_Metal_Painted` | The balcony walkway reads fine. Room 7 door work in `SnowArt.cs` stays valid |
| `Bld_diner` | **Keep mesh** | wall → `M_Stucco_Paint` (sun yellow), plinth → `M_Tile_Interior` exterior variant or `M_Brick_Beige` | Gets the Pacifico neon sign |
| `Bld_apts` | **Keep mesh** | wall → `M_Stucco_Paint` (sea-foam), balconies → `M_Metal_Painted` | Water tower → `M_WoodSiding_Paint` |
| `Bld_apts2` | **Keep mesh** | wall → `M_Stucco_Paint` (dusty pink) | |
| `Bld_garage` | **Keep mesh** | wall → `M_Brick_Red`, roller doors → `M_Metal_Corrugated` | Best fit of all |
| `Bld_laundro` | **Keep mesh** | wall → `M_Stucco_Paint` (powder blue), plinth → `M_Brick_Beige` | |
| `Bld_police` | **Keep mesh** | wall → `M_Stucco_Paint` (cool white), trim → navy `M_Trim_PaintedWood` | Sign in Oswald: "BAYVIEW POLICE" |
| `Bld_shops` | **Keep mesh** | wall → `M_Stucco_Paint` (cream), plinth → `M_Brick_Beige` | Storefront glass → `M_Glass_Storefront` |
| `Bld_depot` | **Keep mesh** | wall → `M_Metal_Corrugated` (tinted pale blue-grey) + `M_Brick_Red` plinth | Snowcap blue trims |
| `Bld_arcade` | **Keep mesh, first to replace** | wall → `M_Stucco_Paint` (lavender) | Its look is all neon; it needs a real arcade frontage later |
| `Bld_church` | **Keep mesh, first to replace** | wall → `M_Stucco_Paint` (limewash), roof → `M_Roof_ClayTile` | Mission-style stucco church would suit the beach town much better than the current box |
| `Int_MotelRoom`, `Int_LeftyDoor` | **Keep meshes** | Walls → `M_Stucco_Paint` interior, floor → carpet (ambientCG `Carpet016` https://ambientcg.com/view?id=Carpet016) or `M_Wood_Boardwalk` | Interiors are seen close, so they're the first ones to need proper UVs later |
| `Prop_Bench`, `Prop_Trash`, `Prop_Hydrant`, `Prop_Lamp`, `Prop_VendingMachine`, `Prop_Hut` | **Keep for now** (scale 0.87, re-material) | `M_Metal_Painted`, `M_Wood_Boardwalk` | Rounded bevels look toy-like up close. Replace over time with CC0 Poly Haven models: `painted_wooden_bench`, `modular_street_seating`, `metal_trash_can`, `trashbag`, `fire_hydrant`, `street_lamp_01`/`street_lamp_02`, `concrete_road_barrier` (https://polyhaven.com/models). Check each one's triangle count against §3.3 |
| `Prop_Car` | **Replace** | -- | The cartoon car will clash badly beside Mixamo people. M3 (Wheels) needs real cars anyway |
| `Prop_Palm`, `Prop_Fountain` | **Keep for now, re-material** | Trunk → bark texture (ambientCG `Bark014` https://ambientcg.com/view?id=Bark014), fronds → alpha-clip leaf card later | The palm is a priority swap: it's everywhere |
| `Prop_SixPack*`, `Prop_FuneralCard`, `Prop_LeftyCounter`, `Prop_MotelBed`, `Prop_Nightstand`, `Prop_Wardrobe`, `Prop_PackBench` | **Keep mesh, re-material** | | Handheld and close-up items need proper textures in a later pass |
| `Char_Base`, `Char_Big`, `Char_Gear`, `Hat_*`, `FP_Fists`, `FP_Pistol` | **Retire** (replaced by Mixamo + new FP rig) | | Exception: `Hat_police` may be kept as a **temporary** peaked cap (re-materialled navy + gold) until a proper cap exists (see the cop section in `MIXAMO_DOWNLOADS.md`) |

### 9.5 Suggested order (half-day slices)
1. `SNOW_TriplanarLit` + `M_Stucco_Paint` + `M_Asphalt_Street` + `M_Sidewalk_Concrete` on one block, plus the §4 post profile. **Screenshot it with one Mixamo townsperson and one cop beside it.** That's the go/no-go.
2. All 11 buildings re-materialled.
3. Ground, beach, pier.
4. Props re-material; plan replacements (car, palm, church, arcade).

---

## 10. Credits rule
- CC0 (ambientCG, Poly Haven): no credit required. List them in the credits anyway ("Textures: ambientCG.com, Poly Haven").
- CC BY 4.0: credit **author, title, link, licence** in `CREDITS.md` and the in-game credits. Required.
- Mixamo: no credit required. Don't name Adobe or Mixamo as endorsing the game.
- Fonts (OFL): ship the licence text.
