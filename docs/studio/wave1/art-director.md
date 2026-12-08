# art-director — Wave 1

**Summary**
1. Proposes art-bible v1.1 extensions (not applied): 6 product looks, named-cast looks, stars/awareness HUD, outfits, gun-shop back room, phone UI. Pink stays the one contraband signal; product identity moves to the carrier handle band and pull tab.
2. Specs 22 M1 assets (name, purpose, size, tris, palette, builder) plus a later-milestone list. Everything stays inside existing bible budgets and builders.
3. Found 7 art bugs. The cop is off-palette twice (shirt `#3b4f84`, and pants never set), and the bible's own cop shirt breaks its own <=35% value rule.

---

## 1. Proposed bible extensions (for `docs/art-bible.md` v1.1, owner approval needed)

### 1a. Product looks (game-fictional, all sold as Snowcap cans)
**Rule:** the hot-pink top `#ff6fa8` means "contraband can", whatever the product. The existing 0-6 mix logic (`Town.SixPack(specials)`) stays valid and the player always counts pink. **The product is shown by the carrier handle band and the pull tab**, using a new material slot `SNX_product`. No product uses hue 325-340 at sat > 50%, and none uses the police band (hue 205-235, V < 50%).

| Product | Milestone | Handle band + tab | Can body | Extra cue | Read |
|---|---|---|---|---|---|
| Street Cut | **M1** | `#c9b38a` kraft | std `#2f7fe0` | carrier is kraft `#c9b38a`, not blue | cheap, cardboard |
| Beach Powder | **M1** | `#f4a259` sunset orange | std | none | the standard |
| Rock | M2 | `#e2574c` brick red | std | 4-pack carrier (smaller, fast) | hot, risky |
| Fishscale | M2 | `#7fd1b9` seafoam, metal 0.75 / smooth 0.6 | std | silver rim on the tab | premium |
| Glacier | M5 | `#2f7fe0` | **inverted: `#eaf7ff` body, blue peak logo** | white carrier `#eaf7ff` | your own brand |
| Blue Peak | M5/6 | `#7a4fd6` violet | `#9b7bff` | logo strip emissive `#4aa8ff` `_e` | party, rare |

- Quality and cut are **not shown on the model** (no textures, no decals). They show in the HUD as 1-3 pips.
- Raw stock is a **Snowcap supply box** (kraft box, tape, blue peak stamp). It is never a taped white brick or a bag of powder. Nothing in the game looks like real drug packaging.

### 1b. Named cast (Person builder; skin, shirt, pants and hat from the allowed sets)
New allowed values (needed so 15 named people stay distinct):
- `SNX_shirt`: add `#c79bff`, `#9bd36a`, `#b7a58a`, `#e8e1d0`. All are pastel and none is in the police band. Adding these keeps the existing looks with less churn.
- `SNX_hat`: add `#d9b56a` (straw) and `#8a4b2a` (brown).
- `PersonLook` needs a `hair` field. Today it is hard-coded in `Person.cs:96`.

| Who | M | Build | Shirt | Pants | Hat (colour) | Skin | Gear / tell |
|---|---|---|---|---|---|---|---|
| Dex | **M1** | Base | `#9b7bff` | `#2b2b30` | cap `#ffffff` | `#8a5a3a` | Backpack. Purple = Dex everywhere, including the phone |
| Tess | M1 (phone) / M2 (3D) | Base | `#7fd1b9` | `#e8e1d0` | bun, hair `#a86b3c` | `#f2c49b` | clipboard (M2) |
| Marco | M2 | Big | `#f4a259` | `#6b5a45` | wide `#d9b56a` | `#b07850` | |
| Officer Pike | **M1** | **Big** (the only big cop) | `#2d3e6b` | `#1f2d50` | police | `#ffe0c2` | badge, **no drawn gun**, stands still |
| Vince | M1 (phone) / M2 (3D) | Big | `#e8e1d0` | `#e8e1d0` | shades | `#d9a074` | white suit. Jacket gear later |
| Gun dealer | **M1** | Big | `#ffffff` | `#6b5a45` | beanie `#e04848` | `#5e3b26` | new Apron gear `#6b4a33` |
| Brenda* | **M1** | Base | `#ff7f6e` | `#3a4256` | bun | `#f2c49b` | |
| Skater Jo* | **M1** | Base | `#ffd34d` (was `#ffcf4a`) | `#4f6d8f` | beanie `#3a7bd5` | `#d9a074` | |
| Dr. Feld* | **M1** | Base | `#ffffff` | `#3a4256` | shades | `#ffe0c2` | |
| Lil Tony / Gus / Pham / Chad / Walt | M2 | as code | snap `#6ec6ff`→`#5ec2ff`, `#ff9fd0`→`#ff8fc7`. Keep `#9bd36a`, `#c79bff`, `#b7a58a` (newly allowed) | | Chad's cap `#222222`→`#ffffff`; Walt's beanie `#8a4b2a` | | |

\*These are my suggested M1 trusted three: three different silhouettes (bun / beanie / shades) and three different hues. Game-design picks the final three.
**Trusted-customer tell:** a world-space name tag plus 0-5 trust pips (UI, not mesh). Never a body colour.

### 1c. Stars and awareness HUD
| Element | Spec |
|---|---|
| Star row | Top-right. 5 rounded 5-point stars, 40 px at 1080p, 6 px gap |
| Empty slot | outline `#eaf7ff` at 35% alpha, 2 px |
| Filled, cops have sight of you | `#ffd34d` (cop gold = police attention), pulses to `#ffffff` at 2 Hz |
| Filled, cops searching (no sight) | `#ffd34d` at 45% alpha, slow 1 Hz blink. Fill drains left-to-right while you stay hidden |
| "Known" awareness | Eye icon under the stars, 28 px, `#8fb4ff`, with a ring that empties as awareness fades. Crossed out when the current outfit differs from the remembered one |
| Who sees you (fairness) | Chevron over each cop's head, 0.3 m, billboard. Fills white → `#ffb347` (noticing) → `#ff4d6d` (spotted). Plus an off-screen edge arrow in the same colours |
| Mood shift | Stars 1: none. Stars ≥2 or any shot: bible §8 fight mood |
| Never | Hue 325-340 (pink is reserved), a full-screen red tint, police navy as a UI fill behind the stars |

### 1d. Outfits (clothes change)
In first person the player sees only sleeves. **The outfit shows as FP sleeve + cuff colour, plus an HUD outfit chip.** This needs an `SNX_sleeve`/`SNX_cuff` slot in `fp_pistol.py:15` and the new fists rig. All sleeve values are 15% or more from the glove (`#8a5a3c`, V 54%).

| Outfit | M | Sleeve / cuff | 3rd-person shirt (cop memory, shadow) | Hat |
|---|---|---|---|---|
| Starter jacket | **M1** | `#e0802b` / `#b85f18` | `#f4a259` | none |
| Beach tee | **M1** | `#3fae8c` / `#2b8a6d` | `#5ee6a0` | cap `#ffffff` |
| Night hoodie | **M1** | `#7a4fd6` / `#5a36a8` | `#c79bff` | beanie `#e04848` |
| + suit, tracksuit, disguise kits | M2+ | trim-family colours | shirt set | any civilian hat |

### 1e. Back-room gun shop (M1, pistol purchase)
- Place it behind **Pixel Arcade**: a side-alley door with "STAFF" on the sign and a buzzer. The arcade's neon outside contrasts with a plain inside.
- Room: 7 W x 5 D x 3 H m. Walls `#d4cfc8`, trim `#8a8279`, floor `#4a4f5e`. One warm hanging lamp `#fff2d6`, no sun.
- Counter, pegboard (`#a8764e`) with 3 gun silhouettes: the M1 pistol is lit, and 2 shapes covered by a tarp (`#6b5a45`) for later. 1 ammo crate. The price tag is UI.
- Tension cue: the room is dim. Exposure is -0.3 EV against the street, without the fight vignette.

### 1f. Phone UI
- Frame 360 x 640 px at 1080p. Bezel `#14161d`, radius 32.
- **Screen fill moves off navy to neutral `#101318`**, with cards `#1e222b`. Navy stays police-only, also in the UI.
- Accent and selection: Snowcap `#2f7fe0`. Text `#e6ebf5`, secondary `#a9b5cf`, meta `#7f8aa6` (kept from today).
- Body text at least 14 px (today 11-13 px is too small at 1080p). One rounded bold sans with an OFL licence, picked by the UI team.
- Contacts get an avatar dot in their shirt colour: Dex `#9b7bff`, Tess `#7fd1b9`, Vince `#e8e1d0` with name `#ff9a8a`, Pike `#2d3e6b` with a gold ring `#ffd34d`. Each customer uses their own shirt colour.
- Unread badge `#ff4d6d` (hue 349, outside the pink band). Product icons reuse the §1a band colours.

## 2. M1 asset specs
Sizes are metres unless px. "Tris" is LOD0 / LOD1. Palette is from the bible plus §1.

| # | Asset | Purpose | Size | Tris | Palette | Builder |
|---|---|---|---|---|---|---|
| 1 | `FP_Fists` (new) | Starting weapon, punch | camera space, hands as in FP_Pistol | 9,000 | glove `#8a5a3c`, `SNX_sleeve`/`SNX_cuff` | new `fp_fists.py` (reuses the hand code in fp_pistol) |
| 2 | `FP_Pistol` (edit) | Bought pistol | as is | 18,000 | add sleeve slots | `fp_pistol.py` |
| 3 | `FP_HeldSixPack` | Offer to customer in FP | 0.37 x 0.25 x 0.28 | 1,500 | carrier + `SNX_product` | reuse `Prop_SixPack` on the camera |
| 4 | `Prop_SixPack` (edit) | Product unit, 0-6 pink | 0.37 x 0.25 x 0.28 | 1,500 / 500 (cap is 4,000 today) | `SNX_product` on handle + tabs | `props.py` |
| 5 | `Prop_Can` | Loose can, pickups, HUD render | r 0.05 x 0.15 | 300 / 120 | as six-pack | `props.py` (`can()`) |
| 6 | `Prop_SupplyBox` | Dex's first bag / raw stock | 0.5 x 0.35 x 0.3 | 600 / 200 | kraft `#c9b38a`, tape `#e9e4d8`, peak `#2f7fe0` | `props.py` |
| 7 | `Prop_CoolerBag` | The "bag" the player carries; held in Dex's hand at the opening | 0.5 x 0.3 x 0.35 | 1,200 / 400 | `#2f7fe0`, strap `#1d559c`, logo `#eaf7ff` | `props.py` |
| 8 | `Prop_PackBench` | Motel packing bench (replaces the primitive at `SnowGame.cs:163`) | 1.6 x 0.8 x 0.95 | 3,000 / 1,000 | wood `#a8764e`, top `#e9e4d8` | `props.py` |
| 9 | `Prop_Wardrobe` | Motel clothes change | 1.2 x 0.6 x 2.1 | 2,000 / 700 | `#a8764e`, door `#6b4a33` | `props.py` |
| 10 | `Int_MotelRoom` | Opening room (start in 60 s) | 5 x 4 x 3 | 8,000 | motel `#ffb3a7` / `#e2574c` family | `buildings.py` (new interior fn) |
| 11 | `Int_GunShop` | Back room (§1e) | 7 x 5 x 3 | 8,000 | §1e | `buildings.py` |
| 12 | `Prop_GunCounter` | Shop counter | 2.4 x 0.7 x 1.05 | 2,000 / 700 | `#8a8279`, top `#4a4f5e` | `props.py` |
| 13 | `Prop_Pegboard` | Gun display + tarp shapes | 2.4 x 0.1 x 1.6 | 3,000 (includes 3 world guns of 400) | `#a8764e`, guns per bible | `props.py` |
| 14 | `Prop_HangLamp` | Warm interior key light | r 0.25 | 400 | `#2a2d35`, bulb `#fff2d6_e` | `props.py` |
| 15 | `World_Pistol` | Pistol on the shelf, cop holster | 0.2 long | 400 (bible 1,200) | gun palette | reuse `Char_Gear/CopGun` |
| 16 | `Char_Gear/Apron` (add) | Gun dealer | 0.5 x 0.7 | 300 / 120 | `#6b4a33` | `characters.py` `gear()` |
| 17 | Cast looks | Dex, Pike, dealer, 3 trusted, cops | — | 9,000 per NPC | §1b | `Person.cs` `PersonLook` (data only, plus a `hair` field) |
| 18 | `UI_Stars` + eye + chevron | §1c | 40 / 28 px; chevron 0.3 m | — | §1c | procedural IMGUI/uGUI shapes, no PNGs needed |
| 19 | `UI_ProductIcons` x2 (x6 later) | Inventory, phone | 30 x 18 px | — | §1a | procedural, extends `Hud.cs:203` |
| 20 | `UI_OutfitChip` x3 | Current look | 32 px | — | §1d | procedural |
| 21 | Phone reskin | §1f | 360 x 640 | — | §1f | `SnowGame.Hud.cs` |
| 22 | Cop look fix | Readability | — | — | `#2d3e6b` / `#1f2d50` | data change at the bug sites below |

LOD2 for small props: 120 tris, per the bible. Every new prop gets `snowkit.tris()` in the export report and a 64 px silhouette check.

## 3. Later milestones (names and budgets only)
| M | Assets | Budget |
|---|---|---|
| M2 | Rock 4-pack carrier, Fishscale tab, `FP_SMG`/`FP_Shotgun`/`FP_Rifle`, body armor gear, Marco/Tess/Vince in 3D, Vince's Jacket gear, rest of the 8 customers, hired-dealer looks | FP 18,000 each; gear 1,000 per NPC |
| M3 | `Car_Compact`, `Car_Sedan`, `Car_Van`, `Car_Police` (navy `#2d3e6b` + gold stripe, the only dark car), trunk-open state, repaint uses the bible car paints | 9,000 / 3,500 / 1,000 |
| M4 | `Int_Warehouse` (shell 20,000), shelving, crates, packer stations, doors and cameras for raid defence, `Prop_Truck` | building 20,000; props 3,000 |
| M5 | `Int_Factory` (abstract stations and conveyor, no lab gear), Glacier cans, `Bld_Casino` (14 m height cap, gaudy pastel, a billboard is allowed), card table, slots, roulette | buildings 20,000; tables 3,000 |
| M6 | `Bld_Penthouse` (roof suite on an existing tower, so the 14 m cap holds), Blue Peak, party crowd looks | 20,000 |

## 4. Bugs
| ID | Severity | File:line | Steps | Impact | Suggested fix |
|---|---|---|---|---|---|
| AD-01 | Medium | `SnowGame.Play.cs:551`, `SnowGame.cs:148` | Spawn a cop or Pike | Shirt `#3b4f84` (V 52%) is not the bible's `#2d3e6b`. Cops read lighter and closer to civilians | Use `#2d3e6b`, ideally from a single `Looks.Cop` constant |
| AD-02 | Medium | same lines; `Person.cs:10` | Spawn a cop | `pants` is never set, so cops wear the civilian default `#3a4256`, not `#1f2d50` | Set `pants = "#1f2d50"` in the cop look |
| AD-03 | Low | `art-bible.md:100` vs `:174` | Read §4 vs §7 | Bible shirt `#2d3e6b` is V 42%, but §7 requires ≤35% | Either darken it to `#243356` (V 34%) or change §7 to "shirt ≤45%". I recommend the second (less churn, still well below civilians at ≥55%) |
| AD-04 | Medium | `Tools/Blender/props.py:312-315` | Read the PROPS caps | Caps go past bible §6: Car 15,000 (9,000), Palm 8,000 (2,500), Vending 6,000 (3,000), SixPack 4,000 (1,500), Trash/Hydrant 3,000 (1,500). This risks the 1.5 M frame budget | Set the caps to §6, or have the owner approve new numbers. Real counts need a Blender export report |
| AD-05 | Low | `SnowGame.cs:47-50,142,155` | Read the looks | Off-palette: Dex shirt `#7b4fd6` (a trim colour), Dex/Chad hats `#111111`/`#222222`, skins `#8d5a3b`/`#c98e62`, Marco `#e8a23c`, others | Apply §1b |
| AD-06 | Low | `Person.cs:96` | Give any NPC grey hair | Hair colour is fixed to 2 values | Add `PersonLook.hair` |
| AD-07 | Low | `Tools/Blender/fp_pistol.py:15` | Change outfit | Sleeves are baked `#e0802b`, so an outfit can't change them | Add `SNX_sleeve` and `SNX_cuff` slots |

## Open questions
1. Is pink-for-all-contraband plus a band colour for the product OK? The alternative is one top colour per product, which breaks the pink rule and the 0-6 mix read.
2. Can the gun shop sit behind Pixel Arcade, or should it be another building?
3. Should the bible's cop value rule loosen to ≤45% for the shirt (AD-03)?

## Depends on
- game-designer and narrative: the final 3 trusted customers, the gun dealer's name, and the product order.
- ux-designer and ui-programmer: HUD layout and font choice.
- technical-artist: `SNX_product` and `SNX_sleeve` slots, interior lighting, the chevron billboard, and the prop cap fix.
- level-designer: where the gun shop door and the motel room go.
- producer: approval to amend the bible.
