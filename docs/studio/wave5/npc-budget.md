# NPC budget: 30+ rigged Mixamo characters on screen (GTX 1660, 1080p, 60 fps)

**Author:** performance-analyst · **Date:** 2026-12-14 · **Status:** proposal, nothing profiled yet. The technical-director approves budgets.
**Sources:** `ART_BIBLE_C.md` §3.3 and §5.2, `MIXAMO_DOWNLOADS.md`, `RiggedCharacters.cs`, `wave1/performance-analyst.md`, `SnowURP.asset`, `QualitySettings.asset`, `ProjectSettings.asset`.
No Mixamo file is in the repo yet, so **every Mixamo number below is an estimate** unless it is marked *known*.

## 1. Headline budget

| Tier | Screen height (authored at LOD bias 1) | Distance at bias 1 / at Ultra (bias 2) | Crowd tris | Cop / cast tris | Skin weights | Shadows |
|---|---|---|---|---|---|---|
| LOD0 | ≥ 0.074 | < 15 m / < 30 m | ≤ 25k | ≤ 30k | 4 bones (Auto) | on |
| LOD1 | ≥ 0.028 | 15-40 m / 30-80 m | ≤ 8k | ≤ 10k | **2 bones** (in code) | on |
| LOD2 | ≥ 0.015 | 40-74 m / 80-148 m | ≤ 2.5k | ≤ 3k | **2 bones** (in code) | **off** (in code) |
| Culled | < 0.015 (`characters.json` `cullScreenHeight`) | > 74 m / > 148 m | 0 | 0 | -- | -- |

- Tri targets are the art bible §3.3 numbers, unchanged. Bones: **≤ 65 per character** (the Mixamo skeleton with fingers, estimated). Every body shares the one Humanoid rig, so the bone count is the same at every LOD; the skin weights per vertex are what LOD lowers.
- Screen heights assume a 1.8 m person and the game's vertical FOV of 78° (`SnowConfig.fov`): relative height ≈ 1.11 / distance × LOD bias.
- **The 30-NPC frame (estimate):** 6 at LOD0, 12 at LOD1, 12 at LOD2 → ~0.28 M tris main pass + ~0.25 M shadow ≈ **0.53 M tris**, **~190-250 draw calls**, ~170k skinned vertices. That is about 25% of the bible's 2 M tri and 15% of its 1,500 draw budget.
- **Worst case:** all 30 at LOD0 = 0.75 M + 0.75 M shadow = 1.5 M tris. That is why LODs are mandatory, not optional.
- **Proposed time budget for the crowd** (technical-director to approve): Animator + skinning ≤ 2.5 ms CPU (main + worker threads), ≤ 1.5 ms GPU at 30 NPCs.

**Conflicts to flag:**
1. **LOD bias.** Ultra (the default quality, `m_CurrentQuality: 5`) has `lodBias: 2`, which doubles every LOD distance: LOD1 starts at 30 m, not 15 m. Either author the thresholds for bias 2 (LOD1 0.148, LOD2 0.056) or set Ultra's bias to 1. That is a quality-settings change, so the technical-director decides.
2. **Half-rate animation.** Bible §3.3 says NPCs beyond 25 m animate at half rate via "Cull Update Transforms". That mode only stops bone updates **off screen**. Half rate on screen needs script-driven `Animator.Update` round-robin (gameplay-programmer). Measure first (§6): it may not be needed with GPU skinning.
3. **Tri cap.** Wave 1 used 1.5 M visible tris and bible C says 2 M. This doc uses 2 M (the newer number).
4. **Mesh LOD vs Blender** (§5).

## 2. Typical Mixamo body tri counts

| Body | Tris | Known / estimated |
|---|---|---|
| "Character (Type Male Police)", LokitoBlu (Sketchfab, set aside) | 23.5k | known (listing, `MIXAMO_DOWNLOADS.md` §5) |
| "Police Man from the U.S.A.", ustoopia (Sketchfab, set aside) | 28.4k | known (listing) |
| Mixamo townspeople (Kaya, Bryce, Remy, Megan, Shae, Jody, AJ) | 15-30k | estimated |
| Mixamo older / heavy-set (Big Vegas, Sporty Granny, Leonard) | 15-35k | estimated |
| Swat (C1, tactical) | 25-45k (gear adds tris) | estimated: likely over the 30k cop cap |
| Y Bot (reference skeleton only, never spawned) | ~15-20k | estimated |

Materials: most Mixamo humans ship 1-5 material slots (Body / Top / Bottoms / Shoes / Hair). The bible cap is ≤ 4 (crowd) and ≤ 5 (cop/cast). Any body over its LOD0 tri cap gets an LOD0 decimation pass too (§5).

## 3. SkinnedMeshRenderer / Animator settings

| Setting | Value | Where it is set |
|---|---|---|
| `updateWhenOffscreen` | false | **code** (`RiggedCharacters.Setup`) |
| `skinnedMotionVectors` | false | **code** (§4) |
| `quality` (skin weights) | Auto at LOD0; `Bone2` for renderers first used at LOD1+ | **code** (`ApplyLodCosts`) |
| `shadowCastingMode` | On; Off for renderers first used at LOD2+ | **code** (`Setup` + `ApplyLodCosts`) |
| LODGroup | the model's own, if it has one; else one cull level at 0.015 | **code** (`AddLods`) |
| `Animator.cullingMode` | CullUpdateTransforms | **code** |
| `applyRootMotion` | false | **code** |
| Player Settings → **GPU Skinning** | **currently CPU (`gpuSkinning: 0`)**. Proposed: GPU (Batched) | project setting: engine-programmer, technical-director approves |
| FBX import → **Optimize Game Objects** | ON, with `mixamorig:RightHand` and `mixamorig:Head` exposed for attach points | import setting: technical-artist |
| FBX import → Skin Weights | Standard (4 bones) | import setting |
| Animation clips | Anim. Compression Optimal; Keyframe Reduction none on download (`MIXAMO_DOWNLOADS.md` §1b) is fine, Unity compresses on import | import setting |

Note: `ApplyLodCosts` is a no-op until a model ships a real multi-level LODGroup (§5). CPU skinning is the biggest open risk: ~170k vertices at 4 weights is an estimated 1-3 ms of worker time, versus < 0.3 ms GPU when skinning runs on the GPU.

## 4. Skinned motion vectors (now off) and when to turn them back on

- **What they cost:** with motion vectors on, each skinned mesh keeps a second, previous-frame skinned vertex buffer, and URP draws it in a motion-vector pass when anything requests one. At ~170k skinned vertices that is a few MB of GPU memory plus the skinning bandwidth (estimated).
- **Why they are off:** nothing in SNOW reads them. The URP setup has no anti-aliasing (MoodDirector AA None, `m_MSAA: 1`), no TAA, no motion blur in MoodProfiles, and no depth texture (`m_RequireDepthTexture: 0`).
- **Turn them back on (set `smr.skinnedMotionVectors = true` in `RiggedCharacters.Setup`) if any of these is added:** TAA, STP or another temporal upscaler (DLSS, FSR 2/3, XeSS), the URP Motion Blur override with Camera or Object mode, or any custom effect that samples `_MotionVectorTexture`. Symptom if it is missed: walking NPCs smear or ghost under TAA/upscaling, and moving limbs don't blur.

## 5. Draw calls per body; tinting vs the SRP Batcher

- **Per body:** one draw per material slot per pass. The passes are forward + 1 shadow cascade (`m_ShadowCascadeCount: 1`, shadow distance 50 m). There is no depth prepass and no MSAA. So a 4-slot body costs **8 draws at LOD0/LOD1 and 4 at LOD2**, plus 1-2 per accessory (cap, badge, phone), plus shadows for accessories at LOD0-1.
- **SRP Batcher:** it batches by **shader variant**, not by material, and skinned meshes are compatible. `RiggedCharacters.Tint` makes one shared material copy per (source material, hex), which keeps every tinted body SRP-Batcher compatible. Many copies are fine; a `MaterialPropertyBlock` would break that (the code already avoids it). The SRP Batcher cuts SetPass/setup cost, **not** the draw count.
- **Not available to skinned meshes:** static batching, GPU instancing, and the GPU Resident Drawer. That is why material slots per body are the draw-call lever. LOD2 can merge its meshes into 1-2 slots (§6 step 5).

## 6. Decimation plan (free, existing Blender bpy pipeline)

**The bible conflict:** `ART_BIBLE_C.md` §3.3 says "Unity 6 Mesh LOD auto-generation on import, no Blender". Mesh LOD keeps **one** renderer, so the per-LOD Bone2 and shadow-off rules in `ApplyLodCosts` cannot apply. Also verify that the installed Unity 6 version supports Mesh LOD on SkinnedMeshRenderer. The plan below produces `_LOD0/_LOD1/_LOD2` meshes on one armature, which Unity turns into a LODGroup on import. **art-director and technical-artist pick between the two routes.** Mesh LOD is zero-tool; Blender gives the per-LOD cost rules.

New script `Tools/Blender/mixamo_lods.py` (technical-artist writes it). It reuses `snowkit.tris()` and the Decimate pattern from `snowkit._reduce`, but **not** `snowkit.export()`: that one enforces the stylised 7k `npc` budget, writes to `Resources/Art`, and uses `bake_space_transform=True`, which is unsafe with armatures.

1. **Run it on the Windows PC.** The Mixamo files exist only there (gitignored, `MIXAMO_DOWNLOADS.md` §6): `blender -b -P Tools/Blender/mixamo_lods.py -- <in.fbx> <out.fbx> [crowd|cop]`.
2. **Import:** `bpy.ops.import_scene.fbx(filepath=..., automatic_bone_orientation=False, ignore_leaf_bones=False)`. Leave the armature untouched so the Humanoid avatar mapping is unchanged.
3. **LOD0:** rename each skinned mesh `<Part>_LOD0`. If the body's total is over the LOD0 cap (25k crowd / 30k cop), apply Decimate COLLAPSE at ratio = cap / total.
4. **LOD1 / LOD2:** duplicate each LOD0 mesh to `<Part>_LOD1` / `_LOD2` and apply Decimate COLLAPSE at ratio = 8k (10k) / total and 2.5k (3k) / total. Collapse keeps UVs and interpolates vertex groups. Use `use_symmetry=True, symmetry_axis='X'` (Mixamo meshes are mirrored). Then bake the runtime rule into the data: `vertex_group_limit_total(limit=2)` → `vertex_group_clean(limit=0.01)` → `vertex_group_normalize_all(lock_active=False)`.
5. **LOD2 slots (optional):** join the `_LOD2` parts into one object. If the slots can share a texture, merge the material slots to ≤ 2.
6. **Export:** `bpy.ops.export_scene.fbx(filepath=out, object_types={'ARMATURE','MESH'}, add_leaf_bones=False, bake_anim=False, axis_forward='-Z', axis_up='Y', path_mode='COPY', embed_textures=True)`. Write to `Assets/SNOW/ThirdParty/Mixamo/Characters/<Name>/<Name>_LODs.fbx`. **Decimated meshes are still Mixamo data**: same no-redistribution rule, never commit them to the public repo.
7. **Print a report** per LOD (tris, vertices, slots, max influences) with `snowkit.tris()`, and paste the numbers into §2.
8. **Unity import:** Rig Humanoid (Create From This Model). Unity builds the LODGroup from the `_LODn` suffixes. Set the thresholds from §1 in the prefab and check that height is 1.7-1.9 m at scale 1. `RiggedCharacters` keeps the LODGroup and `ApplyLodCosts` applies Bone2 and shadows off.

## 7. Must be measured on the Windows PC (Development Build, 1080p, VSync off, Profiler attached)

| # | What | How | Pass |
|---|---|---|---|
| M1 | Real tri / vertex / slot / bone count per body and LOD | Blender report (§6.7) or the Unity mesh inspector | §1 caps |
| M2 | **CPU vs GPU (Batched) skinning** | Same 30-NPC scene, both settings. Profiler: `MeshSkinning.Update`, skinning jobs, GPU ms | pick the cheaper one; record both |
| M3 | Crowd cost at 30 and 45 NPCs | Stress scene with a mixed-distance crowd. Profiler: `PreLateUpdate.DirectorUpdateAnimationBegin/End`, main and render thread ms, GPU ms; Stats: batches, SetPass, tris, shadow casters | ≤ 2.5 ms CPU, ≤ 1.5 ms GPU for the crowd; frame ≤ 16.6 ms |
| M4 | LOD switch distances | Walk away from an NPC on High (bias 1) and Ultra (bias 2); LODGroup gizmo | switches near 15 / 40 m at the chosen bias |
| M5 | Motion vectors are really unused | Frame Debugger: no MotionVectors pass with NPCs on screen | none |
| M6 | Memory per body | Memory Profiler: mesh + skinned buffers + textures (1024 crowd / 2048 cast) | inside the 1.5 GB texture budget |
| M7 | Spawn hitch | Profiler frame on a backup-cop spawn (`Instantiate` + `Tint` + `ApplyLodCosts`) | < 2 ms, or pre-pool cops |
| M8 | Optimize Game Objects A/B | M3 scene with it off and on | record the delta |

If James's card isn't a 1660, scale GPU ms by the cards' benchmark ratio, and treat the result as a rough guide.

## 8. Owners

engine-programmer: GPU skinning setting (M2), half-rate animator if M3 fails. technical-artist: `mixamo_lods.py`, import settings, LOD thresholds. art-director + technical-artist: Mesh LOD vs Blender route. technical-director: approve §1 time budgets and the Ultra LOD bias. gameplay-programmer: cop pre-pool if M7 fails.
