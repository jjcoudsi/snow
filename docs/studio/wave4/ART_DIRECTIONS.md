# SNOW: 3 look directions for people and hands (wave 4)

**Author:** art-director · **Date:** 2026-12-14 · **For:** James to pick one
**Why this exists:** At playtest James said the characters look funky, the first-person hands look stupid, and "nothing here is good". Today every person and the hands come from our own Blender scripts (`Tools/Blender/characters.py`, `fp_fists.py`). They have big round heads, googly eyes and blocky mitten hands. Blender isn't installed on this Mac, so we can't keep fixing them by hand anyway.
**Proposal:** stop making people ourselves. Use a free, professionally made pack. Below are 3 looks. Each one is built only from free packs that allow commercial use.

---

## At a glance

| | A. Clean Low-Poly | B. Toy Town | C. Grounded Semi-Real |
|---|---|---|---|
| Vibe | Low-poly people with normal proportions, as in a mobile GTA or *Totally Accurate*-era indie | Cute chunky toy figures, Kenney style | Realistic-ish people from Mixamo, like an early-2010s open-world game |
| Heads | Normal size | **Big** (on purpose, chibi) | Normal size |
| Hands | Real 5-finger hands, faceted | Mittens | Realistic hands |
| Licence | CC0 (public domain) | CC0 (public domain) | Mixamo (royalty-free in a game) + CC BY 4.0 for the cop (credit needed) |
| Ready-made cop | No: recolour a suit/worker model and use our police cap | **Yes**, in the pack | Third-party, CC BY, credit needed |
| Fits our pastel town | Very well (flat colours, no textures) | Very well | Poorly (photo textures clash with pastel walls) |
| Effort to swap in | **M** (about 1-2 weeks) | **S-M** (about 1 week) | **L** (2-3+ weeks) |
| GTX 1660 risk | Low | Very low | Medium |
| My pick | **Recommended** | Runner-up | No |

---

## Something true for all 3: what has to change in code

Today's people are **not rigged**. `Person.cs` glues spheres and capsules together and wobbles them to fake a walk. `SnowArt.cs:67` even **deletes every Animator** on imported art. Every option below is a proper rigged character driven by animation clips. Whichever we pick, an engineer has to:
1. Add a skinned-character path next to `Person.Make`: Animator, a small controller (idle / walk / run / talk / hands-up / hit / die / aim), and walk speed from the NavMesh agent.
2. Stop `SnowArt` from destroying Animators on these new prefabs.
3. Rebuild "who is who" (cops vs civilians, named cast) as **material colour swaps** on the new models, instead of our hat/body builder.
4. Replace the first-person fists/pistol rig with the new arms and keep `WeaponFeel` (recoil, sway).

The good news: Unity's **Humanoid** retargeting lets any humanoid animation play on any humanoid character. Animations from Mixamo, Quaternius or anyone else work on all three looks, so animation is never the blocker. No option needs Blender: FBX/GLB files import straight into Unity. GLB needs Unity's free glTFast package; FBX needs nothing.

---

## Direction A: "Clean Low-Poly Bayview" (RECOMMENDED)

**Vibe:** People with real adult proportions in a faceted, flat-colour low-poly style, set in our sunny pastel town. It reads as stylised but not a cartoon.

**See it:**
- Men: https://quaternius.com/assets/images/fullres/modularcharacters.jpg (shows a suit guy, a worker in a hi-vis vest, a punk, a casual t-shirt guy, a backpacker and a farmer)
- Women: https://quaternius.com/assets/images/fullres/modularwomen.jpg (shows a casual tee, a dress, a hi-vis worker, an office suit, a punk, and one holding a pistol)
- Pistol: https://quaternius.com/assets/images/fullres/animatedguns.jpg

| Need | Pack | Licence | Link |
|---|---|---|---|
| (a) Townspeople / customers | Quaternius **Ultimate Modular Men Pack** (11 characters, each split into 4 swappable parts) + **Ultimate Modular Women Pack** (10 characters) | **CC0**: free, commercial OK, no credit needed | https://quaternius.com/packs/ultimatemodularcharacters.html · https://quaternius.com/packs/ultimatemodularwomen.html |
| (b) Cop | No police model in the pack. Take the **suit** man and woman (dark jacket and trousers), recolour them to our navy `#2d3e6b` / `#1f2d50`, and add our own `Hat_police` cap and gold badge. Because the parts are modular, we can also mix the suit top with worker trousers for variety | CC0 | as above |
| (c) First-person arms | **The player's own body.** Spawn one modular character as the player, hide the head and legs (scale those bones to 0), and attach it to the camera. You get real 5-finger hands in the same style as everyone else, and the sleeve colour = the player's outfit for free (fits the wave-1 outfit plan). Pistol: Quaternius **Animated Guns Pack (FPS)**, CC0, with pistol and revolver | CC0 | https://quaternius.com/packs/animatedguns.html |
| (d) Animations | 24 clips come with each modular pack (the preview shows a pistol aim pose). Add the free half of Quaternius **Universal Animation Library** 1 and 2 (locomotion in 8 directions, sitting, death, gun and combat, emotes). Fill gaps from **Mixamo** (free with an Adobe ID) | CC0 / Mixamo royalty-free | https://quaternius.com/packs/universalanimationlibrary.html · https://quaternius.com/packs/universalanimationlibrary2.html · https://www.mixamo.com |

**Fit with the art bible:** good. The **colour palette** stays as it is. These packs use one flat colour per material, not textures, so our `SNX_shirt` / `SNX_pants` / `SNX_skin` palette rules map straight onto material slots, and the cop-is-navy-on-navy readability rule still works. **Changes needed:** §1-2 (rounded blobs, 3.3-heads-tall characters, oversized hands, "no low poly") must be rewritten for characters. New rule: "Characters are faceted low-poly with real proportions (about 7 heads tall). Buildings and props keep the rounded bevelled style." The mix of faceted people and rounded buildings is a known indie look, but we should check it in a screenshot before committing.

**GTX 1660 budget:** the triangle counts aren't published. Measure them on import; packs this style usually sit at a few thousand tris per character, well under our 9,000/NPC budget. The real cost is **draw calls**: modular parts × one material per colour can mean about 8-15 draw calls per NPC. With 30 NPCs that's about 300-450. SRP Batcher handles this on a 1660, but we should **merge each NPC's parts and colours into 1 mesh + 1 palette texture at spawn** (a Unity script, no Blender) to get down to 1-2 draw calls per NPC.

**Effort: M.** About 3-5 days for the skinned NPC path, recolours and cop, 2-3 days for first-person arms + pistol, and 1-2 days for the bible rewrite and a screenshot review.

**Risks:**
- The faceted people may clash with our smooth, bevelled buildings. Check this in the first screenshot.
- There are only 21 base characters. Recolouring is how we get the crowd and the named cast, so the same faces will repeat.
- Hiding the head on the first-person body can show neck/shoulder geometry at the edges of the screen. This is solvable with a near-plane tweak or by hiding the bones.
- These packs are older (around 2021) and their rig isn't the Universal Animation Library rig. Humanoid retargeting covers this, but some clips (fingers) may need tweaking.

---

## Direction B: "Toy Town" (Kenney Mini Characters)

**Vibe:** Chunky, cute vinyl-toy people, clean and professional. This keeps the big-head cartoon idea we started with, done properly by a pro.

**See it:** https://kenney.nl/media/pages/assets/mini-characters/357d1a9452-1794046878/preview.png (about 20 figures, including a **police officer in a blue cap with a badge**, a builder, a doctor, an office worker, plus wheelchairs)

| Need | Pack | Licence | Link |
|---|---|---|---|
| (a) Townspeople / customers | Kenney **Mini Characters** (v2.0, updated Nov 2026), animated | **CC0** | https://kenney.nl/assets/mini-characters |
| (b) Cop | **Included** in the pack | CC0 | same |
| (c) First-person arms | No first-person pack exists in this style. Same trick as A: use the player's own Mini Character arms on the camera. **Hands are rounded mittens/cubes**, very close to what James already called stupid. Pistol: Quaternius Animated Guns (CC0), scaled up and chunky | CC0 | https://quaternius.com/packs/animatedguns.html |
| (d) Animations | Built into the pack (the older Mini Characters 1 had 32 clips each, including wheelchair). Mixamo clips will **not** retarget well on these proportions (short limbs, big head) | CC0 | same |

**Fit with the art bible:** best fit. Rounded forms, oversized features and the pastel palette all survive. Proportion numbers in §2 change to match the pack. Very little rewrite.

**GTX 1660 budget:** very light. These are tiny meshes, likely 1-2k tris each, with one shared colour atlas, so about 1 draw call per NPC. 100+ NPCs would still be fine.

**Effort: S-M.** About 4-6 days. The cop comes free, colours are an atlas swap, and there's no bible rewrite.

**Risks:**
- **James's complaint was big heads and blocky hands. This keeps both.** It would look much better made, but it's the same idea. I'd only pick this if what bothered James was *how badly* ours are made, not *the style*.
- Toy-like people make the crime theme (selling, cops, shooting) read as a kids' game. That may or may not be wanted.
- There's no proper first-person hand in this style.
- Animation choice is limited to what Kenney ships.

---

## Direction C: "Grounded Semi-Real" (Mixamo)

**Vibe:** Believable people with real faces and clothing textures. It's closer to a classic open-world crime game and less cartoon.

**See it:** https://www.mixamo.com/#/?page=1&type=Character (free Adobe sign-in needed to browse) · cop: https://sketchfab.com/3d-models/character-type-male-police-f918c22225b0458095b833872e7c12ba · https://sketchfab.com/3d-models/character-type-female-police-9709ca23f44c41688cd29ea911ba37c9

| Need | Pack | Licence | Link |
|---|---|---|---|
| (a) Townspeople / customers | **Mixamo** character library (casual men and women, workers, etc.) | Royalty-free for use inside a game. You may not resell or redistribute the raw files ([Adobe FAQ](https://helpx.adobe.com/creative-cloud/faq/mixamo-faq.html)) | https://www.mixamo.com |
| (b) Cop | Mixamo **removed its police officer** (Adobe forum). Use LokitoBlu's free male and female police models on Sketchfab, made for Mixamo, about 23.5k tris each | **CC BY 4.0**: free and commercial OK, **credit required**. The page also says the mesh is "only for MIXAMO", which is ambiguous, so ask the author before shipping | links above |
| (c) First-person arms | The player's own Mixamo body on the camera (same trick as A), with realistic hands. Pistol: Quaternius pistol (CC0, low-poly, will look off) or our existing `FP_Pistol` retextured | Mixamo / CC0 | |
| (d) Animations | **Mixamo**: the biggest free library, with pistol idle/aim/shoot, talking, hands-up, death and more | Mixamo royalty-free | https://www.mixamo.com |

**Fit with the art bible:** bad fit. The bible bans textures and is built around a pastel cartoon town. Realistic textured people in a candy-coloured town look pasted in. To do this properly we would also have to **re-art the town** (textures, materials, lighting), so in practice it's a whole new bible.

**GTX 1660 budget:** about 15-30k tris per character, 2-5 materials and 2K textures each. With 30 NPCs that's about 0.5-0.9 M tris (OK) but heavy on texture memory, and we need LODs. Unity 6's Mesh LOD import option can generate them without Blender. Draw calls are about 3-5 per NPC.

**Effort: L.** Characters are about 1.5 weeks. Then the town no longer matches and needs a restyle (weeks more).

**Risks:**
- Style clash with everything else we've built.
- Mixamo is free but unsupported. Login and downloads broke for a while in mid-2025 (Adobe forum), so download everything we need once and keep it in the repo.
- The cop licence is unclear ("only for Mixamo" + CC BY).
- Mixamo faces are recognisable from hundreds of other indie games.

---

## Packs I checked and rejected

- **Quaternius Universal Base Characters** (CC0, 2025, beautiful smooth stylised people, about 13k tris): they ship **in underwear only**, and the only free outfits are fantasy. Hold for later; their bare arms could make nice first-person hands for a beach-tee outfit.
- **Synty POLYGON Starter Pack:** free, but I couldn't confirm which characters it has (store pages rate-limited), it has no cop, and police come only in paid packs ($25+).
- **"First Person Hands with Gloves" (itch.io):** commercial use requires buying it. **Custom USP Handgun:** CC0 but $2 minimum. **FPS Hands (Unity):** $15, from 2015. All are out because of the free-only rule.
- **Infima Low Poly Shooter Pack, Free Sample** (Unity Asset Store, free, standard EULA): it has animated FP arms with 2 weapons, but I couldn't confirm one is a pistol, and its art style is a third look. It's a backup for first-person arms if the "own-body" trick fails in A. https://assetstore.unity.com/packages/templates/systems/low-poly-shooter-pack-free-sample-144839

---

## My recommendation: **A, Clean Low-Poly Bayview**

1. **It fixes exactly what James complained about.** Normal heads, real 5-finger hands, and the first-person hands are the same quality as everyone else's because they *are* the same model.
2. **It keeps everything else we built.** The palette, the cop-is-navy-and-gold rule, the outfit sleeve colours and the pastel town all carry over. Only the character shape rules in the bible change.
3. **CC0 with no strings.** No credits, no "only for X" clauses, and no account that can break.
4. **The GTX 1660 is comfortable** once we merge each NPC to 1 mesh at spawn.

**If James prefers the cute look**, B is the fastest and safest. But it keeps the big heads and mitten hands, so I'd show him the Kenney preview first and ask "is it the *style* or the *quality* you hate?".

**Suggested first step, before committing (half a day):** drop 1 Quaternius man, 1 Quaternius woman (recoloured as a cop) and the first-person arms + pistol into the town, take 3 screenshots (street, cop at 40 m, first-person view), and show James.

---

### Licence notes (plain English)
- **CC0** = public domain. Use it, change it and sell the game. No credit needed (a thank-you in the credits is still nice).
- **Mixamo** = free with an Adobe login, OK inside a commercial game. You may not give away or sell the raw model/animation files on their own.
- **CC BY 4.0** = free and commercial OK, but you **must** credit the author in the game credits.

### Sources
- Quaternius packs: https://quaternius.com/ (pack pages above state CC0)
- Kenney Mini Characters: https://kenney.nl/assets/mini-characters (CC0, v2.0 Nov 2026)
- Mixamo FAQ: https://helpx.adobe.com/creative-cloud/faq/mixamo-faq.html
- Mixamo police removed: https://community.adobe.com/t5/mixamo-discussions/mixamo-police-character/m-p/14540088
- Mixamo 2025 outage thread: https://community.adobe.com/t5/mixamo-discussions/mixamo-is-not-end-of-life-it-s-broken-and-fixable/m-p/15379311
- Synty Starter Pack: https://syntystore.com/products/polygon-starter-pack · https://assetstore.unity.com/packages/3d/props/polygon-starter-pack-156819
