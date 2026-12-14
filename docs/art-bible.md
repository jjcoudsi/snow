> **Superseded (2026-12-14):** James chose Direction C. The new source of truth is `docs/studio/wave4/ART_BIBLE_C.md` (grounded semi-real). This v1 bible is kept for history and for v1 art not yet replaced.

# SNOW Art Bible (v1, 2026-12-08)

Source of truth for every Blender script (`Tools/Blender/*.py`) and primitive builder (`Town.cs`, `Person.cs`).
Units: metres. Every rule below is a number a script can check. If a rule and a render disagree, fix the script.

## 1. Shape language

| Rule | Value |
|---|---|
| Primitive mix per model | >= 60% of visible surface from rounded forms (blob, sphere, capsule, bevelled box with bevel >= 15% of smallest dim) |
| Sharp edges | None. Every box gets a bevel (see section 3); `bevel=0` only for parts fully inside another mesh or < 0.004 m |
| Organic parts | Bodies, hands, heads, hair, cloth: `blob()` only, never `box()` |
| Hard-surface parts | Guns, cars, props, buildings: bevelled boxes/cylinders, `segs >= 3` |
| Exaggeration | Gameplay-relevant features (sights, badges, cans, doors, muzzles) scaled 1.3-1.6x real size |
| Detail size floor | No feature smaller than 0.8% of the asset's longest dimension (FP gun: 0.002 m; character: 0.018 m; building: 0.15 m). Smaller = delete it |
| Repetition | Max 5 repeats of a small detail (serrations, buttons, stipples). Fewer, fatter beats many, thin |
| Floating parts | Every attached part must intersect its parent by >= 20% of its own thickness (no visible gaps or contact shadows) |
| Silhouette | Each asset must be identifiable as a flat black silhouette at 64 px tall |

## 2. Proportions

### Characters (Unity height to head top ~2.18 m; pivots fixed by `Person.cs`)
| Part | Value |
|---|---|
| Head | Skull surface radius 0.33; head height 30% of total (3.3 heads tall). Big variant: same head, body width x1.18 |
| Eyes | Eye radius >= 0.088, centres 0.24 apart (x +-0.12), eye centre at 55% of face height from chin; pupil radius = 50-55% of eye radius; glint radius = 30% of pupil |
| Brows | Capsule r 0.022-0.03, must touch skull (offset <= 0.005 from surface) |
| Mouth / nose | Must protrude >= 0.015 beyond the face surface; mouth width >= 0.17 |
| Neck | Visible neck length (collar top to jaw bottom) <= 0.04 |
| Hands | Palm surface radius >= 0.09 (hand length ~0.24 = 36% of head height). Hands always read larger than "realistic" |
| Feet | Shoe length 0.36-0.40, sole thickness 0.05 |
| Arms | Shoulder ball <= sleeve ball radius; arm hangs to 0.60 m (fingertips at mid-thigh) |

### First-person weapons (camera-space metres)
| Part | Value |
|---|---|
| Slide/receiver width : height : length | 1 : 1.05 : 3.6 (chunkier than real 1 : 1.1 : 5.5) |
| Pistol slide | 0.05 W x 0.052 H x 0.18 L |
| Sights | Height >= 0.014, front dot radius >= 0.0035 |
| Grip | Width >= 0.042, angle 14 deg |
| Trigger guard | Tube radius >= 0.008 |
| Gloved finger radius | 0.011-0.014 (fingers >= 25% of slide height) |

### Buildings and world
| Part | Value |
|---|---|
| Storey height | 3.0 m; first window row centre 2.4 m |
| Door | 2.1 W x 2.7 H (1.25x character height) |
| Window | 2.0 x 1.6, spacing 3.4 m, trim ledge 2.4 x 0.24 |
| Building height | 6-12 m (2-4 storeys); nothing taller than 14 m except billboards/water towers |
| Roof clutter | >= 2 items per roof (AC box, tank/dome, water tower if h >= 9) |
| Props | Scale 1.15x real (bins, benches, vending machines) to match chunky characters |

## 3. Bevel sizes by object scale

Bevel width = smallest dimension x ratio, clamped to [min, max]. `limit_method=ANGLE`, harden normals off.

| Object scale (longest dim) | Ratio | Min | Max | Segments |
|---|---|---|---|---|
| FP gun detail (< 0.03 m) | 0.25 | 0.0015 | 0.004 | 2 |
| FP gun body (0.03-0.25 m) | 0.15 | 0.004 | 0.012 | 3 |
| Character gear / handheld props (0.05-0.6 m) | 0.15 | 0.005 | 0.05 | 3 |
| Body-scale props (0.6-2.5 m) | 0.12 | 0.03 | 0.18 | 3-4 |
| Vehicles (2.5-5 m) | 0.2 of height | 0.2 | 0.45 | 4 |
| Buildings (> 5 m) | walls 0.6, trims 0.28-0.3, small trim 0.1-0.15 | 0.1 | 0.6 | 3 (in Unity RBox) |

## 4. Palette (hex, sRGB)

### Town
| Use | Hex |
|---|---|
| Sand | `#f0d9a4` |
| Sea / fountain water | `#3cc4d0` / `#5fd0e0` |
| Road / sidewalk / lane paint | `#4a4f5e` / `#e9e4d8` / `#ffe9a8` |
| Grass / palm leaves | `#88d66e` / `#4fbf4f`, `#3aa547` |
| Palm trunk | `#a3744b`, `#b8875a` |
| Glass | `#8fdcff` (smooth 0.85) |
| Door wood | `#6b4a33` |
| Building walls (pastel, value 78-95%, sat 15-35%) | `#ffb3a7` `#fff0a8` `#b9eedb` `#d4cfc8` `#cfe0ff` `#ffd0e6` `#ddc6ff` `#fff3d1` `#f7f1e6` `#eaf7ff` |
| Building trims (same hue, value 45-75%, sat 45-75%) | `#e2574c` `#e9a23b` `#3fae8c` `#8a8279` `#5b7fe0` `#d0609a` `#7a4fd6` `#d1a640` `#a8764e` `#2f7fe0` |
| Car paint | `#ff7b54` `#5ec2ff` `#ffd23f` `#9b7bff` `#5ee6a0` `#ff8fc7` |

Rule: wall = trim hue, +35-50% value, -30-45% saturation. Base plinth = wall shaded -40/255.
Exception (interiors only): a cream wall `#fff3d1` with coral trim `#e2574c` is allowed (motel rooms); exteriors keep the wall = trim hue rule.

### Characters (civilians)
| Slot | Allowed set |
|---|---|
| `SNX_skin` | `#ffe0c2` `#f2c49b` `#d9a074` `#b07850` `#8a5a3a` `#5e3b26` |
| `SNX_shirt` | `#ff7f6e` `#ffd34d` `#5ee6a0` `#5ec2ff` `#ff8fc7` `#9b7bff` `#ffffff` `#f4a259` `#7fd1b9` |
| `SNX_pants` | `#3a4256` `#6b5a45` `#c9b38a` `#4f6d8f` `#2b2b30` `#e8e1d0` |
| `SNX_hair` | `#2a1d14` `#5a3a22` `#a86b3c` `#e3c27a` `#d9d9d9` `#c0392b` |
| `SNX_hat` | any shirt colour, or `#e04848` `#3a7bd5` |
| Fixed | eye white `#ffffff`, pupil `#16161a`, lip `#8a3a3a`, belt `#3a2a1e`, buckle `#d9b44a`, shoe `#2b2b30`, sole `#f1ece0` |

Civilian ban: no shirt with hue 205-235 deg AND value < 50% (that band belongs to police).

### Police (reserved)
| Part | Hex |
|---|---|
| Shirt | `#2d3e6b` |
| Pants / cap / visor | `#1f2d50` |
| Cap band / visor | `#111114` |
| Badge, cap badge | `#ffd34d` (metal 0.8-0.85, smooth 0.6) |
| Accent stripe (pants side, cap) | `#ffd34d` |
| Station trim / sign | `#2d3e6b` on `#e3e8f2` |

### Snowcap Cola brand (fictional; never red+white script, never a contour bottle, never any real brand mark)
| Use | Hex |
|---|---|
| Can body / brand blue | `#2f7fe0` |
| Carrier, billboard frame, dark blue | `#1d559c`, `#1d4f99` |
| Logo white ("snowcap" = white mountain peak) | `#eaf7ff` |
| Normal can top | `#d6dde6` |
| Special (contraband) can top | `#ff6fa8` -- the only hot pink in the game; nothing else may use hue 325-340 deg at sat > 50% |
| Vending glow | `#4aa8ff` emissive |

### Guns
| Part | Hex | Metal | Smooth |
|---|---|---|---|
| Slide / steel | `#7a8494` | 0.75 | 0.55 |
| Frame / polymer | `#2a2d35` | 0.0 | 0.4 |
| Small dark parts | `#22252b` | 0.4 | 0.4 |
| Grip accent (wood) | `#9a5f37` | 0.0 | 0.3 |
| Brass | `#d9a441` | 0.9 | 0.6 |
| Sight dots | `#7dff6a` emissive |
| Bore | `#050505` | 0 | 0.35 |
| FP gloves | `#8a5a3c` (tan leather), knuckle `#6e4630` |
| FP sleeves | `#e0802b`, cuff `#b85f18` |

Value rule for first-person: glove, frame and slide must each differ by >= 15% value (HSV V) from each other and from the sky (`#9fc4e8`). No two adjacent FP parts both below 25% value.

## 5. Material rules (name: `SN_<hex>_m<metal>_s<smooth>`)

| Material class | Metal | Smooth |
|---|---|---|
| Fabric (shirts, pants, jacket, glove) | 0 | 0.10-0.25 |
| Skin | 0 | 0.30-0.35 |
| Hair | 0 | 0.20-0.35 |
| Wood | 0 | 0.25-0.35 |
| Painted wall / plaster | 0 | 0.20-0.35 |
| Plastic / polymer / rubber | 0 | 0.35-0.55 |
| Car paint | 0.5-0.6 | 0.20-0.30 (Town.cs uses Mat(color, 0.6, 0.2)) |
| Bare metal (steel, brass, gold) | 0.70-0.90 | 0.50-0.65 |
| Painted metal (lamp posts, gun dark parts) | 0.30-0.50 | 0.35-0.50 |
| Eyes, glass | 0 | 0.80-0.90 |
| Emissive | name suffix `_e`, strength 3 | -- |

Forbidden: metal in (0.05, 0.25); smooth > 0.9; smooth < 0.1. Max 8 materials per asset (12 for FP weapon+hands). Every recolourable part uses an `SNX_` slot, never a baked colour.

## 6. Triangle budgets (PC, ~30 NPCs on screen, 60 fps on GTX 1660-class)

Measure with `snowkit.tris()` after modifiers; export fails review if over.

| Asset class | LOD0 | LOD1 (> 15 m) | LOD2 (> 40 m) |
|---|---|---|---|
| NPC body (`Char_Base`/`Char_Big`) | 7,000 | 3,000 | 900 |
| NPC hat / hair | 1,200 | 500 | 150 |
| NPC gear (backpack, holster gun, badge) | 1,000 total | 400 | 0 (cull) |
| Total per NPC | 9,000 | 3,900 | 1,050 |
| FP weapon + hands + sleeves | 18,000 | -- | -- |
| Third-person / world gun | 1,200 | 400 | -- |
| Small prop (six-pack, can, bin) | 1,500 | 500 | 120 |
| Body-scale prop (vending machine, bench) | 3,000 | 1,000 | 300 |
| Car | 9,000 | 3,500 | 1,000 |
| Building (shell + trims + windows + sign) | 20,000 | 6,000 | 1,500 |
| Palm tree | 2,500 | 900 | 250 |
| Landmark prop (fountain, beach hut; ~8 on screen max) | 6,000 | 2,000 | 600 |

Frame target: <= 1.5 M tris visible. Metaball `blob()` output must be decimated (`keep` 0.15-0.25) to hit budget; spheres default `segs=24, rings=14` only for parts >= 0.05 m radius, `segs=12, rings=8` below that, `segs=8, rings=5` below 0.01 m.

## 7. Readability: cops vs civilians

| Rule | Value |
|---|---|
| Cop value | Shirt + pants + cap all <= 35% value; civilians' shirt >= 55% value. Cops are the only dark-on-dark figures in town |
| Cop silhouette | Peaked cap (crown flares r 0.36 -> 0.40, visor 0.38 wide) -- no civilian hat may have a flared crown or a forward visor wider than 0.3 |
| Cop shoulders | Body width x1.08 (between Base and Big) |
| Cop gear | Holster block on right hip (0.1 x 0.12 x 0.2) + gold badge on left chest, badge radius >= 0.06 |
| Gold accents | `#ffd34d` badge + cap badge + optional pants stripe: gold on navy is the cop signature; civilians get gold only as a belt buckle <= 0.1 wide |
| Test | At 40 m, in a 64 px tall silhouette, cop must be identifiable by cap shape alone |

## 8. Fight mood shift (visual targets for technical-artist; implementation is theirs)

Roaming is the baseline (sunny, saturated). On combat start, blend in over 1.2 s; blend out over 4 s after 8 s with no shots.

| Parameter | Roam | Fight |
|---|---|---|
| Sun colour | `#fff2d6` | `#ffb98a` |
| Sun intensity | 1.0 | 0.75 |
| Ambient / sky tint | `#9fc4e8` | `#7a8fb0` |
| Post exposure | 0 EV | -0.4 EV |
| Saturation | +10 | -20 |
| Contrast | +5 | +20 |
| Vignette intensity | 0 | 0.32 (colour `#1a0f14`) |
| Shadows tint (split toning) | none | `#2a2550` at 30% |

Never: pure black-and-white, red full-screen tint, blood colour other than stylised `#b8323a` splats. The town stays recognisably pastel in fights (wall colours must still be distinguishable from each other).

## 9. Do / Don't

**Do**
- Bevel every edge using section 3.
- Overlap attached parts by >= 20% of their thickness.
- Make features 1.3-1.6x real size; delete anything under the detail floor.
- Keep FP gloves, frame and slide >= 15% apart in value.
- Use `SNX_` slots for anything an NPC look recolours.
- Re-render previews after every change (`SNOW_RENDER=1`) and check silhouettes at 64 px.

**Don't**
- Don't use textures, decals or normal maps (until the bible changes).
- Don't use real brand names, logos, red-and-white script, or contour bottles.
- Don't use realistic proportions for guns (no slide longer than 3.6x its width).
- Don't add more than 5 repeats of a tiny detail.
- Don't use navy/dark-blue clothing on civilians, or hot pink anywhere except the special Snowcap cap.
- Don't build low poly: no visibly faceted curves (cylinders >= 24 verts above 0.05 m radius, 12 verts minimum). Exception: the palm trunk may use 20 sides, because its stepped rings break the outline.
