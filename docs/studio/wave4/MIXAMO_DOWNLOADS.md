# Mixamo shopping list for James (Direction C)

**Author:** art-director · **Date:** 2026-12-14 · **For:** James, signed in at https://www.mixamo.com (free Adobe ID). The studio can't sign in, so you do the clicking.
**Time:** about 60-90 minutes for everything in sections 2-4.
**Read §6 first:** the repo is **public** on GitHub, and that matters for where these files go.

---

## 0. Before you start (2 minutes)

1. **Decide §6 first** (make the repo private, or keep the files out of git). Until then, **don't** run `git add -A` / `git add .` after dropping files in.
2. Create these folders in the Unity project (Finder is fine):
   ```
   Assets/SNOW/ThirdParty/Mixamo/Characters/
   Assets/SNOW/ThirdParty/Mixamo/Anims/Locomotion/
   Assets/SNOW/ThirdParty/Mixamo/Anims/Social/
   Assets/SNOW/ThirdParty/Mixamo/Anims/Reactions/
   Assets/SNOW/ThirdParty/Mixamo/Anims/Pistol/
   Assets/SNOW/ThirdParty/Mixamo/Anims/StreetLife/
   Assets/SNOW/ThirdParty/Mixamo/Anims/Fists/
   ```
3. Character names on Mixamo change over time (Adobe has removed some, for example the old police officer and "Malcolm"). I could not browse the catalogue without signing in, so **every character below has a primary and a fallback**. If neither exists, use the "look for" description and pick the closest. Tell the art-director which one you took, so the tint table can be updated.

---

## 1. Download settings (use these exactly)

### 1a. Characters (bodies)
Select the character in the **Characters** tab → **Download** (top right):

| Setting | Value |
|---|---|
| Format | **FBX for Unity (.fbx)** |
| Pose | **T-pose** |

(Textures come embedded in the FBX. That's fine.)

Save as `Assets/SNOW/ThirdParty/Mixamo/Characters/<Name>/<Name>.fbx`, for example `Characters/Kaya/Kaya.fbx`. One folder per character, because Unity extracts the textures next to it.

### 1b. Animations
**First** select **Y Bot** in the Characters tab (a neutral mannequin; it makes clips cleaner to preview), then go to **Animations** and search for each clip. Adjust the sliders only where the table says so, then **Download**:

| Setting | Value |
|---|---|
| Format | **FBX for Unity (.fbx)** |
| Skin | **Without Skin** (we only need the motion; each clip is then about 0.3-1 MB) |
| Frames per Second | **30** |
| Keyframe Reduction | **none** |
| **In Place** checkbox (appears on walks, runs and some others) | **ON** for every walk, run, jog and strafe. The game moves the character, not the clip |

Save as `Assets/SNOW/ThirdParty/Mixamo/Anims/<Category>/<Exact Clip Name>.fbx`. Rename the file to the name in the "Save as" column below, so engineering can find it.

**Plus one extra:** download **Y Bot** itself once **With Skin**, T-pose, into `Characters/YBot/YBot.fbx`. Engineering uses it as the reference skeleton.

---

## 2. Characters: townspeople and customers (10)

Pick a mix of ages, builds and genders. Named cast assignments are suggestions and can change.

| # | Mixamo name (primary) | Fallback | Look for | Use in SNOW |
|---|---|---|---|---|
| 1 | **Kaya** | Shannon | Young woman, casual top and jeans | Crowd; **Tess** (cousin) |
| 2 | **Bryce** | Josh | Young man, casual tee/hoodie | Crowd; **Dex** (best friend) |
| 3 | **Remy** | Ty | Young man, blazer or smart-casual | Crowd; **Chad** (customer) |
| 4 | **Megan** | Michelle | Woman in office/smart clothes | Crowd; **Dr. Feld** (customer) |
| 5 | **Big Vegas** (save the folder as `BigVegas`) | Any heavy-set man, ideally in a **plain** (unprinted) shirt | Heavy-set man | **Officer Pike** (M1). Recoloured to the cop uniform, plus cap, badge and sunglasses. Not crowd, not Vince or Gus (they get bodies in the M2 pass) |
| 6 | **Sporty Granny** | Any older woman | Older woman in a tracksuit | **Mrs. Pham** (customer) |
| 7 | **Leonard** | Any older man | Older man, beard or flat cap | **Old Walt** (customer) |
| 8 | **Jody** | Sophie | Young woman, sporty/street | **Skater Jo** (customer) |
| 9 | **AJ** (or "Aj") | Any young man in a hoodie | Young man, hoodie, street look | Crowd; **Lil Tony** (customer) |
| 10 | **Shae** | Louise / Claire | Woman, any casual outfit | Crowd; **Brenda** (customer) |

### 2b. Two dedicated cast bodies (added wave 5, 2026-12-14)
Each named character needs one body that the crowd never uses (`ART_BIBLE_C.md` §5.2), and skin is never tinted (§2.3), so these two can't be borrowed from the list above. Pick on sight: save the one you choose under the **role** folder name below (any `.fbx` name inside it works), then tell the art-director which Mixamo character it was.

| # | Save folder as | Look for | Use in SNOW | When |
|---|---|---|---|---|
| 11 | `Characters/Lefty/` | Heavy-set man, **darker skin**, 35-55, plain light T-shirt or work shirt (no print, no logo), plain trousers. Free Mixamo character only, no costume | **Lefty** (gun dealer, seen at 3-5 m over his counter) | **M1: get it now** |
| 12 | `Characters/Marco/` | Broad, middle-aged man, **tan / olive skin**, work jacket or plain overshirt and work trousers (a fisherman or dock-worker look). Free Mixamo character only | **Marco** (docks supplier) | M2: can wait |

If nothing in the catalogue fits row 11, take the closest heavy-set man in a plain shirt and say so; the apron and red beanie carry most of Lefty's read. Otherwise don't download more bodies yet: VRAM and variety are better spent on tint sets.

**Avoid:** fantasy/sci-fi (Paladin, Vanguard, Exo Gray, Mutant, zombies), kids (Timmy), mannequins as townspeople, and anyone in a costume.

---

## 3. Player body (first-person arms) and the cop body

| # | Mixamo name (primary) | Fallback | Look for | Use |
|---|---|---|---|---|
| P | **Ty** | Josh / Bryce (if not used as Dex) | Man in a **plain T-shirt** with bare forearms and clean hands. A plain tee makes the sleeve easy to tint to the outfit colour, and the hands are the most-seen asset in the game | Player body. Camera sits at the head; the head mesh renders "shadows only". The same body gives you full-body shadows and legs when you look down |
| C1 | **Swat** | Any tactical/soldier body in modern dress | Modern tactical gear | **Tactical squad** (stars 3-5). Recolour navy + gold `POLICE` text per `ART_BIBLE_C.md` §6 |
| C2 | Search "**shirt**" / "**uniform**" / "**worker**"; take the man whose top is a **plain collared or button shirt** and plain trousers. Try **Brian**, then **Josh**, then **Remy** | A second body for a female officer: any woman in a plain shirt and trousers (try **Michelle**) | A clean shirt-and-trousers silhouette | **Patrol cops**. Recoloured with the luminance remap to navy `#2d3e6b` / `#1f2d50` and given cap, badge and duty belt (see §5) |

---

## 4. Animations (download each as in §1b)

"Search" is what to type into Mixamo's animation search. Pick the result whose name matches (or is closest). "Save as" is the filename. The ✓ column marks M1-critical clips: get those first.

### 4a. Locomotion → `Anims/Locomotion/` (In Place: ON)
| ✓ | Search | Save as | Notes |
|---|---|---|---|
| ✓ | Breathing Idle | `Idle_Breathing.fbx` | Default stand |
| ✓ | Happy Idle | `Idle_Happy.fbx` | Variety |
| ✓ | Standing Idle (or "Bored") | `Idle_Bored.fbx` | Variety; look-around |
| ✓ | Walking | `Walk.fbx` | Male base walk |
| ✓ | Female Walk | `Walk_Female.fbx` | |
|   | Old Man Walk (or "Old Man Idle" if no walk) | `Walk_Old.fbx` | Old Walt, Mrs. Pham |
| ✓ | Jog Forward (or "Jogging") | `Jog.fbx` | Customers leaving, cops patrolling fast |
| ✓ | Running (or "Fast Run") | `Run.fbx` | Fleeing, cop chase |
|   | Running Backward | `Run_Back.fbx` | |
|   | Left Strafe Walking / Right Strafe Walking | `Strafe_Walk_L.fbx` / `Strafe_Walk_R.fbx` | Cops searching |
|   | Crouched Walking | `Crouch_Walk.fbx` | Sneaking (later) |
|   | Crouch Idle | `Crouch_Idle.fbx` | |
|   | Turn Left / Turn Right (in place, 90°) | `Turn_L.fbx` / `Turn_R.fbx` | |

### 4b. Social / dealing → `Anims/Social/`
| ✓ | Search | Save as | Notes |
|---|---|---|---|
| ✓ | Talking | `Talk_1.fbx` | Haggling |
| ✓ | Talking (pick a 2nd, different variant) | `Talk_2.fbx` | |
| ✓ | Standing Arguing (or "Arguing") | `Argue.fbx` | Refusal, angry customer |
| ✓ | Waving | `Wave.fbx` | Regulars greeting |
| ✓ | Pointing (or "Pointing Forward") | `Point.fbx` | Cops / snitch calls |
|   | Head Nod Yes / Shaking Head No | `Nod_Yes.fbx` / `Shake_No.fbx` | Offer accepted / refused |
| ✓ | Talking On Phone (or "Talking On A Cell Phone") | `Phone_Talk.fbx` | Snitch calls cops; NPC life |
|   | Texting While Standing | `Phone_Text.fbx` | Street life |
|   | Handing (or "Giving Item" / "Pick Up Item") | `HandOver.fbx` | The deal itself |
|   | Thankful (or "Clapping"/"Cheering" as a stand-in) | `Happy_React.fbx` | Good deal |

### 4c. Reactions → `Anims/Reactions/`
| ✓ | Search | Save as | Notes |
|---|---|---|---|
| ✓ | Surrender (or "Standing To Surrender") | `HandsUp.fbx` | Searched / arrested. Also take "Surrender" kneel variant if offered → `HandsUp_Kneel.fbx` |
| ✓ | Hit Reaction | `Hit_Front.fbx` | |
| ✓ | Head Hit (or "Big Head Hit") | `Hit_Head.fbx` | Punched |
|   | Stomach Hit (or "Taking Punch") | `Hit_Body.fbx` | |
| ✓ | Dying (or "Death From The Front") | `Death_Front.fbx` | |
|   | Death From The Back (or "Falling Back Death") | `Death_Back.fbx` | |
| ✓ | Terrified (or "Scared") | `Scared.fbx` | Civilians at gunfire |
|   | Running Away (or "Frightened Run") — In Place ON | `Flee.fbx` | Panic |
|   | Getting Up (or "Stand Up") | `GetUp.fbx` | After a knockdown |
|   | Knocked Down (or "Knocked Out") | `KnockDown.fbx` | Fists KO |

### 4d. Pistol → `Anims/Pistol/` (cops, armed customers and the player's third-person body)
| ✓ | Search | Save as | Notes |
|---|---|---|---|
| ✓ | Pistol Idle | `Pistol_Idle.fbx` | |
| ✓ | Pistol Walk — In Place ON | `Pistol_Walk.fbx` | |
| ✓ | Pistol Run — In Place ON | `Pistol_Run.fbx` | |
| ✓ | Pistol Aim (or "Pistol Standing Aim") | `Pistol_Aim.fbx` | Upper-body layer |
| ✓ | Shooting (pistol version, or "Pistol Shoot") | `Pistol_Shoot.fbx` | Single shot. If only a loop exists, take it |
| ✓ | Reloading (pistol variant) | `Pistol_Reload.fbx` | |
|   | Pistol Strafe (left and right) — In Place ON | `Pistol_Strafe_L.fbx` / `_R.fbx` | Cops in a gunfight |
|   | Pistol Kneeling Idle (or "Kneeling Pistol Idle") | `Pistol_Kneel.fbx` | Cover |
|   | Drawing / Holstering (or "Draw Pistol" / "Unequip") | `Pistol_Draw.fbx` / `Pistol_Holster.fbx` | Cop pulls gun at 3 stars |

### 4e. Fists → `Anims/Fists/`
| ✓ | Search | Save as |
|---|---|---|
| ✓ | Boxing Idle (or "Fight Idle") | `Fists_Idle.fbx` |
| ✓ | Punching (or "Cross Punch") | `Punch_Cross.fbx` |
| ✓ | Hook Punch (or "Lead Jab") | `Punch_Jab.fbx` |

### 4f. Street life → `Anims/StreetLife/`
| ✓ | Search | Save as | Notes |
|---|---|---|---|
| ✓ | Sitting Idle | `Sit_Idle.fbx` | Benches |
|   | Sitting Talking | `Sit_Talk.fbx` | |
|   | Sitting (Stand To Sit) / Sit To Stand | `Sit_Down.fbx` / `Sit_Up.fbx` | |
| ✓ | Leaning (search "Lean" / "Wall Lean"; take a standing shoulder-on-wall pose) | `Lean_Wall.fbx` | Dealers on corners, loiterers |
|   | Standing Idle with hands in pockets (search "Idle", look for pockets) | `Idle_Pockets.fbx` | |
|   | Drinking (or "Drinking From Cup") | `Drink.fbx` | Snowcap cans! |
|   | Looking Around | `LookAround.fbx` | Cop on patrol; nervous customer |
|   | Dancing (one casual variant, e.g. "Hip Hop Dancing") | `Dance.fbx` | Arcade, party later |
|   | Sweeping (or "Sweeping Floor") | `Sweep.fbx` | Shopkeepers |
|   | Yelling (or "Angry") | `Yell.fbx` | |

**Don't download:** smoking clips (keep tobacco off-screen), anything with a weapon other than a pistol for now, Mixamo's "Gangnam"/meme dances.

**Totals:** about 12 bodies (~20-40 MB each with embedded textures) + ~60 clips (~0.3-1 MB each) ≈ **300-450 MB**.

---

## 5. The cop: how we get one (licence-clean)

### Pick: **Mixamo recolour** (C1 Swat for tactical, C2 shirt-and-trousers body for patrol)
- **Licence:** Mixamo's terms: free, royalty-free inside a commercial game; no credit needed; you may not redistribute the raw files (see §6). This is the same licence we already accept for every other person in the town, so it adds **no new risk**.
- **How it meets the uniform rule:** the shared character shader's luminance remap (`ART_BIBLE_C.md` §5.3) turns the shirt into navy `#2d3e6b` and the trousers into `#1f2d50` while keeping fabric folds. Gold badge, shoulder patches and a duty belt go on as small attached meshes/decals. A **peaked cap** is required (`ART_BIBLE_C.md` §5.4).
- **Cap, short-term:** re-use our own `Hat_police.fbx` re-materialled navy + gold and scaled to the Mixamo head (it's our own asset, so no licence issue). It's rounder than a real cap, but readable at distance.
- **Cap and badge, long-term:** a semi-real peaked cap + shield badge are small hard-surface items (< 2k tris). Either the technical-artist builds them in Unity ProBuilder, or they're modelled in Blender on James's Windows PC. Don't use the Sketchfab "Police Hat" by Dreadler: its description credits a Steam Workshop source, so its provenance isn't clean.

### Considered and set aside (each with URL and licence)
| Model | Licence | Why not (yet) |
|---|---|---|
| "Character (Type Male Police)" and "(Type Female Police)" by LokitoBlu (martinezequielgorno), 23.5k tris, already navy + gold with a peaked cap · https://sketchfab.com/3d-models/character-type-male-police-f918c22225b0458095b833872e7c12ba · https://sketchfab.com/3d-models/character-type-female-police-9709ca23f44c41688cd29ea911ba37c9 | CC BY 4.0 | The description says it's "only for MIXAMO", an "only for X" clause our rule rejects. **Best visual fit of anything free.** If James messages the author on Sketchfab and gets a written answer that the clause just means "rig it with Mixamo" and that commercial use with credit is fine, this pair becomes the **upgrade** for patrol cops. Suggested message: *"Hi! I'd like to use your male and female police models in a commercial indie game, with credit under CC BY 4.0. Does 'only for MIXAMO' just mean they're prepared for Mixamo auto-rigging, or does it restrict use? Thanks!"* |
| "Police Man from the U.S.A. (T-pose rig mixamo)" by ustoopia, 28.4k tris, heavy-set older cop in navy and gold with a peaked cap · https://sketchfab.com/3d-models/police-man-from-the-usa-t-pose-rig-mixamo-c6d330c59f6c41eea41c71e00e39334b | CC BY 4.0, no extra clause | Would be a perfect **Officer Pike**. But the page doesn't say where the mesh came from, and its game-asset look suggests it may be a conversion of someone else's model. Ask the author for the origin before use |
| "Female Police Officer fully rigged" by AnnonymousCreator · https://sketchfab.com/3d-models/female-police-officer-fully-rigged-3d-character-e4f9e18ac0e34312a2e26cb1fd180fe4 | CC BY 4.0 | A commenter reports it can't be downloaded; origin unstated |
| "Security Guard – Rigged 3D Model" by qsardor57913 · https://sketchfab.com/3d-models/security-guard-rigged-3d-model-1e3307732bbf4453b30f021bfec5bcaf | CC BY 4.0 (claimed) | Says "originally found on rigmodels.com", a re-upload of someone else's model. **Don't use** |
| Paid CGTrader / Fab / RenderHub police models | Royalty-free, paid | Not free |

I found **no CC0 police model** that is realistic and rigged (searched Sketchfab's CC0 filter for police / policeman / police officer / security guard / cop on 2026-12-14; the only CC0 hit was a PS1-style horror pack, wrong style). CC BY assets *can* be committed to a public repo (redistribution is allowed with credit), which is the one advantage the LokitoBlu pair would have over Mixamo.

---

## 6. The public repo problem (read before dropping files in)

**Fact:** `git remote -v` → `https://github.com/jjcoudsi/snow`. GitHub's API reports this repo as **`"visibility": "public"`** (checked 2026-12-14).

**Mixamo terms (Adobe):** use in games is royalty-free, but you **may not distribute the raw character or animation files** to customers or non-team members. Adobe's own community FAQ says team members on a project may share the files. Asset packages that redistribute the raw files are prohibited. Source: https://helpx.adobe.com/creative-cloud/faq/mixamo-faq.html and Adobe's staff FAQ post https://community.adobe.com/t5/mixamo-discussions/mixamo-faq-licensing-royalties-ownership-eula-and-tos/td-p/13234775

**Verdict:** committing the downloaded `.fbx` files (or textures or `.anim` clips extracted from them) to this **public** GitHub repo would let anyone download the raw files. **That breaches Mixamo's no-redistribution term.** Shipping them inside a built game is fine.

**What to do: pick one (I recommend A):**

**A. Make the repo private (simplest, recommended).**
GitHub → repo → Settings → General → Danger Zone → *Change repository visibility* → Private. Then the files are shared only with the team, which Adobe allows, and Mixamo files can be committed normally (no LFS needed: 300-450 MB total, no single file over GitHub's 100 MB limit). Downside: the repo is no longer public. This is James's call, because it changes an account setting.

**B. Keep the repo public, and keep Mixamo files out of it.**
1. Add to `.gitignore` (engineering does this; it's a config change, so I didn't make it):
   ```
   # Mixamo raw files: licence forbids redistribution (docs/studio/wave4/MIXAMO_DOWNLOADS.md §6)
   /Assets/SNOW/ThirdParty/Mixamo/
   /Assets/SNOW/ThirdParty/Mixamo.meta
   ```
2. Store the whole `Mixamo/` folder **including its `.meta` files** in a **private** place: best is a private GitHub repo (`snow-mixamo-private`) added as a **git submodule** at `Assets/SNOW/ThirdParty/Mixamo`; second-best is a zip on James's private cloud drive. Keeping the `.meta` files is essential: they hold the GUIDs that prefabs and Animator controllers point to. Without them, the Mac and the Windows PC get different GUIDs and every reference breaks.
3. Add a setup note to the README: "After cloning, run `git submodule update --init` (or unzip `SNOW_Mixamo.zip` into `Assets/SNOW/ThirdParty/Mixamo/`), or characters will be missing."
4. Prefabs, Animator controllers, materials we author and our tint shader **can** stay in the public repo: they only reference the FBX by GUID and contain none of Mixamo's mesh or animation data. **Don't** commit extracted textures, extracted `.anim` copies or `.asset` meshes baked from Mixamo FBX files into the public repo.
5. Check before every commit: `git status` must show nothing under `ThirdParty/Mixamo`.

Either way: **nothing Mixamo has been committed yet** (the folder doesn't exist today), so there is no history to clean.

---

## 7. After downloading (for engineering / technical-artist; no action for James)

- Import settings for every Mixamo FBX: Rig → **Humanoid**, Avatar → *Create From This Model* for bodies; for clips, *Copy From Other Avatar* → `YBot`. Loop Time ON for idles/walks/runs; Root Transform rotation/position "Bake Into Pose" for in-place clips.
- Bodies: Mesh LOD generation ON; texture Max Size 1024 (crowd) / 2048 (cast, cops, player) per `ART_BIBLE_C.md` §3.2.
- `SnowArt.Spawn` currently destroys every Animator on spawned art (`Assets/SNOW/Scripts/SnowArt.cs`, the `Destroy(Animator)` line). Mixamo characters need a separate path that keeps it. This is already listed in `ART_DIRECTIONS.md`.
- Credits: none required for Mixamo. Add any CC BY cop (if adopted) to `CREDITS.md`.
- Open item for the technical-artist: a semi-real **first-person pistol** (free, clean licence). Our `FP_Pistol` is v1 cartoon style and needs replacing or re-modelling.
