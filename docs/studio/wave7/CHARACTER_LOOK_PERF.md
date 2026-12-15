# Mixamo characters: look and cost (wave 7)

**Author:** technical-artist · **Date:** 2026-12-15 · **Status:** code compiled (shadow compile and tests pass). It has not been reimported in the editor or profiled yet. **Update (same day):** LOD0 decimated in Blender to the tri caps; see §2a and §7.
**Inputs:** `wave4/ART_BIBLE_C.md` §3.1-3.3 and §5, `wave5/npc-budget.md`, the 17 bodies in `Assets/SNOW/ThirdParty/Mixamo/Characters/`.

## 1. What the importer produced (before this change)

- **Normal maps** were imported as `Default` with sRGB on (`textureType: 0`, `sRGBTexture: 1`), so they were not usable as normal maps.
- **Gloss and specular maps** were imported as sRGB colour textures. The Unity material uses the specular/gloss workflow, which gives the plastic look.
- **Size:** most maps are 4096² in the source (Adam and Remy are 2048 or less). The import cap was 2048 with normal-quality (DXT) compression for every map, including the four or five data maps per body that nothing should sample.
- **Texture layout:** Mixamo ships one **atlas per body** (`ChNN_1001`, holding skin and all clothes) plus one **hair/lash atlas** (`ChNN_1002`, RGBA, alpha = card cut-out). Leonard has 1001, 1002 (clothes) and 1003 (hair). SwatGuy has 1001 and 1002, both opaque, plus an emissive map. Remy uses the old style: per-part sets (`Remy_Body/Top/Bottom/Shoes/Hair`) and a separate `_Opacity` map.
- **Material names** are `ChNN_body` and `ChNN_hair` (`ChNN_body1` for a second clothes atlas; Jody's body material is misnamed `Ch38_body`). **No material is named shirt/top/pants**, so the `characters.json` tints only ever hit Remy (`Topmat`, `Bottommat`). The garments are separate *renderers* (`Ch01_Shirt`, `Ch01_Pants`...), which the tint fix in §3 uses.

## 2. Measured mesh cost (binary FBX parse, `PolygonVertexIndex` / skin clusters)

| Body | Role (characters.json) | Tris | FBX verts | Renderers | Materials | Max influences in FBX | Bones used |
|---|---|---|---|---|---|---|---|
| Adam | cast (lefty) | 41,532 | 20,912 | 1 | 1 | 7 | 52 |
| Alex | cast (dex) | 50,266 | 30,724 | 7 | 2 | 7 | 60 |
| Brian | cop_m, cast (pike) | 42,818 | 21,796 | 5 | 2 | 7 | 61 |
| Bryce | player | 50,187 | 29,192 | 6 | 2 | 7 | 64 |
| Elizabeth | cast (brenda) | 48,229 | 34,437 | 6 | 2 | 7 | 63 |
| Jody | cast (skater_jo) | 52,126 | 28,745 | 7 | 2 | 7 | 50 |
| Joe | civ_m1, cast (marco) | 54,938 | 31,611 | 9 | 2 | 6 | 58 |
| Josh | civ_m3 | 52,551 | 30,535 | 8 | 2 | 7 | 58 |
| Kate | civ_f3, cop_f | 59,192 | 33,977 | 6 | 2 | 7 | 60 |
| Leonard | civ_m4, cast (old_walt) | 56,258 | 34,063 | 7 | 3 | 7 | 59 |
| Louise | civ_f5 | 52,838 | 29,352 | 7 | 2 | 7 | 61 |
| Megan | civ_f2 | 54,961 | 31,440 | 6 | 2 | 7 | 61 |
| Remy | civ_m2 | 35,196 | 19,404 | 7 | 6 | 8 | 67 |
| Roth | civ_f4 | 49,796 | 29,038 | 6 | 2 | 7 | 62 |
| Shannon | civ_f1 | 48,146 | 27,963 | 7 | 2 | 7 | 61 |
| SwatGuy | unused | 46,301 | 24,850 | 1 | 2 | 7 | 65 |
| YBot | unused (reference) | 55,320 | 27,850 | 2 | 2 | 4 | 52 |

FBX vertex counts are control points. Unity splits vertices at UV seams, so the GPU vertex count will be somewhat higher. Check it in the mesh inspector.

**Against the budget (npc-budget §1, bible §3.3):**
- **LOD0 is 1.4-2.4x over the cap** (crowd ≤ 25k, cop/cast ≤ 30k). Every body is over it, and Kate (a cop and a civilian) is the worst at 59k.
- **Hair alone is ~10k tris** (9.5-12.4k) per body. That is a fifth of each body and more than the whole LOD1 budget.
- **Draw calls:** one per renderer per pass (most renderers have one submesh), so 5-9 per body for the forward pass plus the same again for shadows. That is **~10-18 per body at LOD0**, against the 8 the budget assumed.
- **Bones:** 50-67, inside the ≤ 65 estimate except Remy (67) and SwatGuy (65).
- **Skinned vertices:** ~20-34k per body. Thirty NPCs is **~0.9 M skinned vertices**, about 5x the budget's 170k estimate. This is the biggest risk (§5).

## 2a. LOD0 after Blender decimation (`Tools/Blender/decimate_mixamo.py`)

The 15 used bodies were decimated and replaced in place (same file name, so the `.meta` and GUID stay the same). Targets: **29k** for bodies that `characters.json` "sources" uses for a cop, a cast member or the player, and **24k** for crowd-only bodies. Both leave about 1k of headroom under the 30k / 25k caps. Two bodies are skipped and left as original: YBot (reference skeleton, never spawned) and SwatGuy (unused; see below). The counts below are re-parsed from the written FBX files.

| Body | Target | Before | After | Hair before → after | FBX verts after |
|---|---|---|---|---|---|
| Adam | 29k | 41,532 | 28,999 | single mesh | 14,626 |
| Alex | 29k | 50,266 | 28,995 | 10,860 → 3,783 | 18,808 |
| Brian | 29k | 42,818 | 28,994 | bald | 14,841 |
| Bryce | 29k | 50,187 | 28,992 | 10,640 → 3,691 | 17,014 |
| Elizabeth | 29k | 48,229 | 28,997 | 10,296 → 3,721 | 21,477 |
| Jody | 29k | 52,126 | 28,993 | 9,838 → 3,243 | 16,276 |
| Joe | 29k | 54,938 | 28,991 | 9,774 → 2,951 | 17,000 |
| Josh | 24k | 52,551 | 23,990 | 9,992 → 2,642 | 14,877 |
| Kate | 29k | 59,192 | 28,993 | 12,444 → 3,656 | 16,960 |
| Leonard | 29k | 56,258 | 28,990 | 9,776 → 3,091 (beard 4,352 → 1,376) | 18,128 |
| Louise | 24k | 52,838 | 23,993 | 10,054 → 2,624 | 13,778 |
| Megan | 24k | 54,961 | 23,992 | 10,405 → 2,688 | 14,218 |
| Remy | 24k | 35,196 | 23,992 | 4,666 → 1,824 | 13,329 |
| Roth | 24k | 49,796 | 23,993 | 10,756 → 3,102 | 14,367 |
| Shannon | 24k | 48,146 | 23,993 | 9,528 → 2,756 | 14,662 |
| SwatGuy | skipped (unused) | 46,301 | 46,301 | single mesh | 24,850 |
| YBot | skipped | 55,320 | 55,320 | n/a | 27,850 |

**How it decimates:** Collapse decimation per mesh, triangulated, with X symmetry (Mixamo meshes are mirrored in mesh space). Hair and beard cards get 0.55x the body's ratio. Eyelashes, eyes, teeth and any mesh of 1,500 tris or fewer are kept as they are. Vertices weighted to the Head, Neck and Hand/finger bones are protected through the modifier's vertex group (strength 4), so the face and fingers keep more detail than the clothes. Vertex groups (skin weights) are interpolated by the modifier. The armature is not touched. Custom split normals do not survive a collapse, so they are cleared and every face is shaded smooth.

**What the export keeps** (checked by re-parsing every written file against its original):
- **The node hierarchy is identical to the original:** the same node names, including the per-body `mixamorig7:`-style prefixes. The same parents, with `mixamorig:Hips` and the meshes directly under the scene root. Every node's world position and rotation matches within 0.01 cm. The `.meta` stores this hierarchy in its HumanDescription, which the Humanoid avatar is built from.
- cm units (`UnitScaleFactor` 1), Y-up, the same front axis, mesh names, material names, and the `map1` UV set.
- Differences:
  - **The `Armature` root node is stripped.** Blender always writes its armature object as an extra identity `Armature` node above `mixamorig:Hips`. The first install shipped with that node, and Unity failed avatar creation on every body ("Transform 'Armature' not found in HumanDescription"). The originals were restored at once.
    - The script now removes that node in a binary post-pass (`strip_armature_root`). It removes the node and its attribute, reparents its children to the root, and fixes the bind poses and definition counts. The FBX reader/writer is verified lossless: an untouched file round-trips byte for byte.
    - The node is only removed after checking it is an identity transform.
    - `--install` compares every written file's node names and parents against the original and refuses any file that differs.
  - **Textures are no longer embedded**, which is why the files are about 1.5 MB instead of 13-115 MB. Every body already has `<Name>/Textures/`, and `MixamoLookImport` reads from there.
  - **SwatGuy is skipped.** Its original node transforms sit 1.4 cm off its bind pose. The export writes the bind pose, so its HumanDescription would not match. It is unused, so it is left as the original.
- The skin clusters list every bone per mesh, some with no weights. Unity ignores the empty clusters.

**Look check** (Blender Workbench with albedo; the "after" row re-imports the written file): Kate (cop/civ), Megan (crowd), Brian (cop/cast, bald), Leonard (beard), Adam (single mesh), Remy (old-style per-part), and Shannon all read the same at face, three-quarter and hand distance. Hair cards are slightly chunkier at the hairline. Leonard's moustache edge is a little ragged. Neither shows at gameplay distance. The renders are in the session scratch folder and are not kept in the repo (Mixamo licence).

**Effect on the budget (npc-budget §1):** every body is now inside its LOD0 cap. Skinned vertices per body drop from ~20-34k to ~13-21k FBX verts, a 30-50% cut. Mesh LOD could not give this saving, because it never reduces the skinned vertex count (§3). At 30 NPCs it saves roughly 0.4 M skinned vertices. Unity Mesh LOD still builds its levels from the new LOD0: about 14.5k / 7k / 3.6k for a 29k body.

## 3. What changed

| File | Change |
|---|---|
| `Assets/SNOW/Scripts/Editor/MixamoLookImport.cs` (new) | `AssetPostprocessor`, order 100. **Textures** in `Characters/<Name>/Textures/`: `*_Normal*` → NormalMap (linear). `*_Diffuse*` → sRGB, alpha kept; hair sets also get alpha-is-transparency, which dilates colour under clipped texels. Gloss/Specular/Opacity/Emissive → linear, 512, normal-quality compression (unused). Colour maps use CompressedHQ (BC7 colour / BC5 normal), mipmaps on, aniso 2, not readable. **Max size** (bible §3.2): 2048 for bodies worn by a cop, cast member or the player, 1024 for crowd-only bodies and every hair atlas. **Materials** (`OnPostprocessMaterial` on the FBX's embedded materials): URP Lit, metallic workflow, metallic 0, constant smoothness **0.30 body / 0.32 hair**, no gloss/spec/occlusion/emission maps, white `_BaseColor`, albedo + normal from `<Name>/Textures`. Hair/lash/beard materials are **alpha-clipped** (cutoff 0.4), two-sided, AlphaTest queue, and never blended. Everything else is opaque, back-face culled, Geometry queue. |
| `Assets/SNOW/Scripts/Editor/CharacterAnimatorBuilder.cs` (`CharacterImport.OnPreprocessModel`) | Bodies only: **Unity 6 Mesh LOD on** (`generateMeshLods`, all levels). Explicit Standard 4-bone skin weights (the FBX has up to 8 per vertex), optimise polygons and vertices, mesh compression off. `optimizeGameObjects` is deliberately **left off**. |
| `Assets/SNOW/Scripts/Game/Characters/RiggedCharacters.cs` (`Tint`) | It still matches material names. It now **also matches the renderer name**: when `Ch01_Shirt` contains `shirt`, that renderer's non-hair slots get the tinted copy. The copy is made per (material, hex) and set only on that renderer, so skin on the same atlas stays untinted and SRP Batcher compatibility is unchanged. |

**Why constant smoothness rather than the gloss map:** in URP Lit's metallic workflow, smoothness has to come from the metallic map's alpha or the albedo's alpha. The grey Mixamo gloss map can't be used without channel packing, and those maps read as wet plastic in our 4 pm sun. The body atlas mixes skin (bible 0.35-0.45) and fabric (0.05-0.25), so one value in between is used. Per-region smoothness needs a packed mask map (bible §3.2) and is listed in §6.

**Why Mesh LOD and not Blender:** ART_BIBLE_C §3.3 picks Mesh LOD, and it needs no tools. Unity 6.6 supports it on Skinned Mesh Renderers, with these limits from the Unity manual:
- Skinning always deforms LOD0, so it saves raster and shadow tris, **not skinning work**.
- The generator ignores skin weights, so low levels can show deformation artifacts.
- Unity says combining it with a LOD Group "is not recommended".

## 4. Expected numbers after the reimport (estimates; check in the editor)

- **Textures per body** (BC7/BC5 with mips): cast body ~11 MB (2048 albedo + normal) + hair ~3 MB; crowd body ~3 MB + hair ~3 MB. That is roughly **140-170 MB for all 15 used bodies**, down from roughly 0.4-0.5 GB before. It is well inside the 1.5 GB texture budget.
- **Mesh LOD:** about half the tris per level, so LOD1 ≈ 25k, LOD2 ≈ 12k, LOD3 ≈ 6k, LOD4 ≈ 3k for a 50k body. The budget's LOD1 (8-10k) and LOD2 (2.5-3k) caps land at Mesh LOD levels 2-3 and 4.
- **30-NPC frame** (6 near, 12 mid, 12 far; written before the §2a decimation, which lowers it about 40%): about 0.5 M tris main pass + 0.4 M shadow ≈ **0.9 M**, inside the 2 M cap but above the budget's 0.53 M because LOD0 is 2x over. Draw calls: about **350-450**, inside 1,500.

## 5. Risks, in order

1. **Skinning cost (high).** About 0.9 M skinned vertices at 4 weights for 30 NPCs, and Mesh LOD does not reduce it. **GPU skinning is still off** (`ProjectSettings.asset`: `gpuSkinning: 0`, `meshDeformation: 0` = CPU). Proposal: Player Settings → GPU Skinning = **GPU (Batched)**. The engine-programmer owns this setting and the technical-director approves it (npc-budget §8). I didn't change it. Measure M2/M3 first. If CPU skinning stays, expect several ms of worker time at 30 NPCs.
2. **LOD0 over cap: fixed (§2a).** It was 35-59k against 25-30k; it is now 24k / 29k. The original options were:
   - Blender decimation of LOD0 (npc-budget §6; also takes the skin weights down to 2 bones at LOD1+ in data).
   - Raise Mesh LOD selection bias for crowd renderers so they drop to LOD1 sooner. This is one line in `RiggedCharacters.Setup`: `r.meshLodSelectionBias`.
   - Swap the hair: the ~10k-tri hair is the single biggest piece.
3. **Mesh LOD + LODGroup.** `RiggedCharacters.AddLods` still adds the single-level cull LODGroup, which we need because it stops bone updates for far NPCs. Unity calls the combination "not recommended". Check in the editor that Mesh LOD levels still change inside the cull distance: Rendering Debugger → Mesh LOD, or Scene view → Mesh LOD overlay. If they don't, replace the cull LODGroup with a distance check that disables the renderer and Animator.
4. **`ApplyLodCosts` (Bone2 / shadows off per LOD) is now a no-op.** Mesh LOD has one renderer per part, so per-level skin quality and shadow rules can't be set per level. A cheap follow-up is distance-based `smr.quality = Bone2` and shadows off beyond 40 m, in a crowd LOD tick (gameplay-programmer).
5. **Tint is a multiply over a coloured albedo.** Navy over a printed or dark shirt reads muddy or near-black. Bible §5.3 wants a luminance remap shader (`SNOW_CharacterTint`). Not built yet. Also, tint keys don't match these garment names: Suit (Joe = marco, Josh, Louise), Hoodie (Leonard = old_walt), Sweater (Alex = dex), Shorts (Bryce, Shannon). Add `suit`, `hoodie`, `sweater`, `shorts` keys to `characters.json` "tints" if those should be recoloured.
6. **Remy:** hair and lashes use a separate `_Opacity` map and the diffuse has no alpha, so the clip does nothing and the hair renders opaque. Fixes: pack opacity into the diffuse alpha (one-off script), or accept it, since the hair mesh is mostly solid. The eyelash material has no texture of its own and borrows `Remy_Hair_Diffuse`.
7. **Brian:** has no hair atlas (bald, lashes only). His lash material falls back to the body atlas, which carries alpha. Check the lashes in the editor.
8. **Single-atlas bodies** (Adam, SwatGuy) are one renderer with one or two materials, so the per-garment tint can't recolour them. Adam is cast (lefty), which needs a mask map or texture edit to recolour.
9. **`optimizeGameObjects`** (npc-budget §3) is not enabled: `FirstPersonArms` scales the leg bones and reads RightHand/Head through `GetBoneTransform`. Turning it on needs an exposed-transform list plus the M8 A/B.
10. **Texture size by role** reads `characters.json` once per editor session. If you change which body plays a cop, cast member or the player, reimport that body's `Textures` folder.

## 6. Next (not done here)

- M1-M8 from npc-budget §7 on the Windows PC (Profiler, Development Build, 1080p).
- `SNOW_CharacterTint` Shader Graph: luminance remap plus a packed mask map (metallic / AO / smoothness), so skin and fabric get separate smoothness.
- Engineering decision on GPU skinning (§5.1) and the Ultra LOD bias (npc-budget conflict 1).

## 7. Rerun or restore the decimation

- **The originals** are at `/Users/jamescoudsi/Dev/snow-mixamo-originals/<Name>.fbx`. This folder is outside the repo and untracked. Never move these files into a tracked path.
- **Rerun** (for example after changing targets or `HAIR_FACTOR`): `blender -b --python Tools/Blender/decimate_mixamo.py -- --install`. It always starts from the backup when there is one, so it never decimates twice. Options:
  - `--only Kate,Megan` limits it to those bodies.
  - `--crowd 24000 --cast 29000` sets the targets.
  - `--out DIR` writes to DIR only and leaves Assets alone.
  - `--render DIR` writes before/after previews.
- **Restore:** `blender -b --python Tools/Blender/decimate_mixamo.py -- --restore [--only ...]` copies the backups back in place, through a temp file. Then run the Unity menu below.
- **Unity, after a rerun or restore:** SNOW > Art > Reimport Mixamo Characters. It reimports the textures, then the FBX files (materials and Mesh LOD), then rebuilds the animator and the prefabs. The editor also picks up the replaced FBX files on focus, but the menu is what rebuilds the prefabs.
- **New body:** drop it in `Characters/<Name>/<Name>.fbx`, let Unity extract its Textures, then rerun with `--only <Name> --install`. Its target comes from `characters.json` "sources".
