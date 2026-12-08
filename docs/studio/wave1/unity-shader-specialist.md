# unity-shader-specialist — Wave 1

**Summary**
- Replace the hand-rolled sun/sky lerp in `SnowGame.UpdateWorldVisuals` (SnowGame.cs:490-502) with three runtime-created global URP Volumes (Roam, Fight, FightPlus) whose `weight` is driven by stars. The Volume framework does the blending, so it is one float per frame.
- **Blocker:** post-processing very likely does nothing today. The renderer asset has `postProcessData: {fileID: 0}` and the code-made camera never turns on `renderPostProcessing` (SNOW-VFX-01/02).
- Siren = 2 shared emissive materials + 1 pooled point light. Night and neon come later and share one Bloom budget that is zero cost in daytime. Total post cost on a GTX 1660 at 1080p: about 0.4 ms in M1 and 1.0-1.5 ms at night with neon (all estimates, **needs Unity test**).

Engine: Unity 6.6 (6000.6.12f1), URP 17.6.0, Forward, HDR on, LDR grading, LUT 32, MSAA off, intermediate texture "Always". The studio reference pin is 6.3, so the APIs below (`Volume`, `VolumeProfile.Add<T>`, `ColorAdjustments`, `Vignette`, `SplitToning`, `Tonemapping`, `Bloom`, `GetUniversalAdditionalCameraData`) are long-standing URP APIs but are **unverified on 6.6**.

## 1. Fight mood shift (M1)

### Pipeline prerequisites (one-time)
1. Assign the default PostProcessData to `Assets/SNOW/Settings/SnowURP_Renderer.asset`: tick Post-processing on the renderer in the Inspector and commit the asset. `SnowSetup.SetupPipeline` makes the renderer with `ScriptableObject.CreateInstance`, which skips the default that the Create menu assigns. Better still, also fix SnowSetup so fresh clones get it.
2. In `SnowGame.Awake` after line 76, add `cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;` (requires `using UnityEngine.Rendering.Universal;`). Camera AA: leave it off, because fine pastel edges hold up and the 1660 budget is better spent elsewhere.
3. Keep **LDR grading**. URP applies Tonemapping only in HDR grading mode, so with LDR grading the Tonemapping override does nothing. Even so, add it explicitly with `mode = None` so URP's default volume profile can never slip ACES in. ACES or Neutral would mute the pastels and shift the wall hues, which goes against art-bible §8 ("town stays recognisably pastel").

### Volume stack (all built in code in `SetupLighting`, no assets)
| Volume | Priority | Weight | Overrides set |
|---|---|---|---|
| `Mood_Roam` | 0 | 1 | ColorAdjustments(exp 0, sat +10, contrast +5), Vignette(0), Tonemapping(None), SplitToning(neutral) |
| `Mood_Fight` | 1 | `w` (0..1) | ColorAdjustments(exp -0.4, sat -20, contrast +20), Vignette(0.32, `#1a0f14`, smooth 0.45), SplitToning(shadows below, balance -20) |
| `Mood_FightPlus` (M2) | 2 | `w2` (0..1) | ColorAdjustments(exp -0.55, sat -28, contrast +24), Vignette(0.40) |

Sketch (`isGlobal = true`, `profile = ScriptableObject.CreateInstance<VolumeProfile>()`, `profile.Add<ColorAdjustments>(true)` with every parameter's overrideState set to true). Each frame does just `fightVol.weight = w;`. Never write `.value` per frame, because that dirties the LUT rebuild path for no reason.

Split toning "#2a2550 at 30%": URP's neutral split-tone colour is mid-grey, so use `Color.Lerp(grey 0.5, #2a2550, 0.30)` ≈ `#433f5a` for shadows, with highlights left at neutral grey. **Needs Unity test:** a side-by-side check that the 10 wall pastels stay distinguishable at w=1.

### Lights and ambient (the parts post can't do), lerped by the same `w`
| Parameter | Roam (w=0) | Fight (w=1) | Note |
|---|---|---|---|
| Sun colour | `#fff2d6` | `#ffb98a` | then the existing dusk warm-shift multiplies on top |
| Sun intensity | 1.25 × dusk factor | ×0.75 | the code base is 1.25, not the bible's 1.0, so keep the **ratio** |
| Ambient sky / camera bg / fog | current sky | `#7a8fb0` | replaces lerp-to-grey `(0.35,0.37,0.42)` at 0.7, which is near-grey |
| Ambient equator | `#e8dcc4` | `#a9a2a8` | |
| Vignette, exposure etc. | via Volume | via Volume | |

### Stars → target weight
| State | Target `w` | `w2` | Milestone |
|---|---|---|---|
| 0 stars, calm | 0 | 0 | M1 |
| 0 stars, suspicion pip filling / being searched | `0.25 × pip` (max 0.25) | 0 | M1 |
| Raid due within 1 h | 0.35 | 0 | M1 |
| 1 star | 0.40 | 0 | M1 |
| 2 stars | 0.70 | 0 | M1 |
| 3 stars, or any shot fired in the last 8 s | 1.00 | 0 | M1 |
| 4 stars | 1.00 | 0.5 | M2 |
| 5 stars | 1.00 | 1.0 | M2 |

Blending follows art-bible §8. Rising: `MoveTowards` at 1/1.2 per second (a full blend in 1.2 s). Falling: hold while `sinceLastShot < 8 s` (shots by the player **or** cops), then fall at 1/4 per second. This needs `int stars` and a `lastShotAnyone` time from gameplay. Today there is only `bool wanted` and the player-only `sinceShot`.

**Cost (GTX 1660, 1080p):** URP volume CPU update ~0.03-0.05 ms; LUT bake 32³ ~0.02 ms (only rebuilt when the blended values change); uber pass with grading and vignette ~0.15-0.25 ms; the final blit is already paid for (intermediate texture "Always"). **About 0.3-0.4 ms total. Needs Unity test** (Frame Debugger + GPU profiler).

## 2. Police siren flashes (M1 station and foot cops; cars in M3)
- **Emissive:** 2 shared materials, `SN_ff3b3b_m0_s0.4_e` and `SN_3b6bff_m0_s0.4_e`, built once outside the `Shapes.Mat` cache. Every 0.25 s, swap `_EmissionColor` between strength 3 and 0.2 on the shared material, so all light bars flash in sync. That costs 2 `SetColor` calls a frame, stays SRP-Batcher friendly, and needs no MaterialPropertyBlocks, which would break batching. Put them on a station roof beacon (M1), a shoulder radio pip on hostile cops (M1, 0.04 m, inside the gear budget) and car light bars (M3).
- **One shared point light:** a pooled `Light` with no shadows, range 10, intensity 3, alternating `#ff3b3b`/`#3b6bff` at 2 Hz, in phase with `sirenA/sirenB` (Play.cs:382). Each frame it parents to the nearest hostile cop or car within 30 m of the player and is otherwise disabled. Never one light per cop: `copMax = 9` with per-pixel additional lights would put 9 lights against a per-object limit of 4.
- **Cost:** ~0.1-0.25 ms depending on screen coverage; emissive swap ~0. **Needs Unity test.**
- These colours are reserved for police (red #ff3b3b sits outside the hot-pink band 325-340°, so it is OK).

## 3. Night look (later; the day currently ends at 22:00 with only a dusk dim)
Trigger it with a `Mood_Night` global volume (priority 0.5) whose weight is `night = clamp01((hour-19)/2)`. The fight volumes still layer on top.

| Parameter | Night (weight 1) |
|---|---|
| Sun → moon | `#8fa6d8`, intensity 0.25, soft shadows kept |
| Ambient trilight | sky `#2b3a66`, equator `#3a3550`, ground `#1e1a24` |
| Fog / bg | `#1d2540`, linear 40-160 m |
| ColorAdjustments | exposure +0.2, sat 0, contrast +10 |
| SplitToning | shadows `#23306b`, highlights `#ffcf8a` (warm lamps) |
| Bloom | see §4 |

- **Street lamps:** 20 lamps (5×4 intersections). Use an emissive head on every lamp plus an unlit additive ground-pool quad (no real light), and a pool of **6 real point lights** (no shadows, range 9) moved to the lamps nearest the player. Cost ~0.4-0.8 ms. **Needs Unity test.**
- **Readability risk:** navy cops on a dark night break art-bible §7 ("only dark-on-dark figures"). Give cops at night an emissive cap badge and radio pip (`#ffd34d` at strength 1.5) so they still read at 40 m.

## 4. Casino neon (M5) and the Bloom budget
- Bloom lives **only** in `Mood_Night` (and a local casino Volume with a 15 m blend distance). URP skips the bloom pass entirely when intensity is 0, so daytime costs nothing.
- Settings: threshold 1.2, intensity 0.6, scatter 0.6, downscale Half, max iterations 5, high-quality filtering off, tint `#ffe6f2`.
- Why not daytime bloom: with HDR on and a sun intensity of 1.25, sunlit white walls (`#f7f1e6`) can exceed 1.0, so a low threshold would bloom the whole town. **Needs Unity test.**
- Neon materials: emissive strength 3-5 (`_e` suffix). The palette must avoid hue 325-340° at saturation >50%, because hot pink is reserved for the contraband can top. Use cyan `#5fd0e0`, violet `#9b7bff` and yellow `#ffe9a8` neon.
- **Cost:** bloom ~0.35-0.6 ms; total post at night ~1.0-1.5 ms, which fits the 1-2 ms post budget. **Needs Unity test.**

## Bugs
| ID | Severity | File:line | Steps | Impact | Suggested fix |
|---|---|---|---|---|---|
| SNOW-VFX-01 | High | Assets/SNOW/Settings/SnowURP_Renderer.asset (`postProcessData: {fileID: 0}`); Editor/SnowSetup.cs:76-77 | Fresh clone → setup creates the renderer via CreateInstance | Any Volume post effect is likely silently skipped (needs Unity test) | Assign the default PostProcessData (Inspector tick, commit); make SnowSetup do the same |
| SNOW-VFX-02 | High | Scripts/SnowGame.cs:74-76 | Camera created in code | `renderPostProcessing` defaults to false, so no post | Set it true via `GetUniversalAdditionalCameraData()` |
| SNOW-VFX-03 | Medium | Scripts/SnowGame.Play.cs:380, SnowGame.cs:494-502 | Become wanted | The mood snaps 0→1 in one frame, with no 1.2 s in / 4 s out | Smooth `w` as in §1 |
| SNOW-VFX-04 | Medium | Scripts/SnowGame.Hud.cs:85-90 | Wanted (intensity >0.5) | Red/blue full-height edge strobes plus a full-screen dark fill; the bible says "never red full-screen tint"; this double-darkens once the vignette exists | Drop the full-screen fill; edge strobe alpha ≤0.10 (ux-designer owns it) |
| SNOW-VFX-05 | Low | Scripts/SnowGame.cs:496-502 | Any fight | Sun goes blue-grey `(0.75,0.78,0.9)` and the sky goes grey, against the bible's warm `#ffb98a` and `#7a8fb0` | Use the §1 table |
| SNOW-VFX-06 | Low | Scripts/SnowGame.cs:105 vs SnowURP.asset `m_ShadowDistance: 50` | Play | `QualitySettings.shadowDistance = 80` has no effect under URP; shadows stop at 50 m | Set it on the URP asset, or drop the line |

## Open questions
1. Should cop gunfire (not just the player's) keep the fight mood held? I assume yes.
2. Will the day run past 22:00 later? That decides whether Night is a real state or only the 20-22 tail.
3. May a technical-artist commit the renderer asset change (VFX-01) in Wave 2, or must SnowSetup produce it from code only?

## Depends on
- **gameplay-programmer**: `int stars`, `lastShotAnyone`, a hostile-cop query for the siren light.
- **art-director / technical-artist**: sign-off on the split-tone value and the night palette.
- **ux-designer**: HUD strobe rework (VFX-04).
- **performance-analyst**: 1660 captures for every "needs Unity test" number.
- **unity-specialist**: the module split (where `MoodController` lives).
