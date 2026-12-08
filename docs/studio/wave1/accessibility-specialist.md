# accessibility-specialist — Wave 1

**Summary**
1. M1 needs 11 must-have features: rebinding, sensitivity/invert Y, hold-or-toggle, UI scale, shape-plus-colour on every state, captions with direction, motion toggles, flash reduction, split volumes, pause and a contrast floor. Most are cheap if they are built into the new HUD and input layer now, and expensive to retrofit later.
2. Today's code has 22 violations. The worst: hardcoded keys, no invert Y, every action is hold-only, the siren flashes red/blue at 3 Hz, the sirens are non-spatial, damage has no direction, and white HUD text over pastel walls goes as low as 1.07:1.
3. The ux-designer's planned eye/!/? states pass colour-blind checks only if yellow "!" and red "!" use different shapes, and every world icon carries a dark outline. The details are below. Everything here needs a Unity test.

Target: WCAG 2.1 AA for UI text, plus the Game Accessibility Guidelines "basic" tier. Platform: PC, keyboard and mouse. Controller is **[Later]**, but the action map is built for it now.

---

## 1. Requirements (M1-must vs later)

| # | Requirement | M1 spec | Later |
|---|---|---|---|
| A1 | **Remapping** | Move `SnowInput` to an Input System `.inputactions` asset. Keep the `K` facade so call sites don't change (agrees with unity-specialist U-01). Use `PerformInteractiveRebinding` for every action, mouse buttons included. Show conflict warnings, save to the save/settings file, and add "Reset to default". Prompts and phone hints read the bound key (`GetBindingDisplayString`) and never hardcode "E"/"Tab" | Gamepad map, one-handed preset |
| A2 | **Mouse** | Sensitivity slider at 0.25x-4x of the default, in 0.05 steps, plus a separate ADS multiplier at 0.5x-1.5x. Separate **Invert Y** toggle. Arrow-key look speed slider (`keyTurn` exists, so expose it) | Acceleration off/on, X/Y split |
| A3 | **Hold vs toggle** | Per-action setting for Sprint, Crouch, Aim, and the hold-to-pack/long interactions (hold duration 0.3-1.5 s, or toggle). Toggle sprint cancels on stop. Toggle crouch shows a small crouch glyph | Auto-sprint |
| A4 | **Text / UI scale** | UI scale 0.8-1.5x (ux proposes 0.8-1.4; I ask for 1.5). Floor on the 1280x720 virtual canvas: **14 px body, 12 px secondary, nothing below 12**. Separate subtitle size with 3 sizes (S 16 / M 20 / L 26 virtual px) | 200% scale, dyslexia font |
| A5 | **Colour-blind safe states** | Every state is shape **and** colour (§2). Test with protan/deutan/tritan simulation on each HUD screen before sign-off | Palette-swap modes |
| A6 | **Captions** | Toggle (default ON), speaker name, size per A4, and a background box at 70% opacity. Cover Dex/customer/cop barks plus key sounds: `[Siren]`, `[Gunshot]`, `[Whistle]`, `[Phone buzz]`, `[Footsteps running]`. Directional sounds get an arrow pip at the screen edge (§3) | Full closed captions for ambience, speaker colours |
| A7 | **Motion** | Separate toggles/sliders: camera shake 0-100%, FOV kick on/off (shot punch + sprint FOV), head-bob 0-100% (also kills the camera roll), weapon bob 0-100%, strafe tilt on/off. **FOV slider 70-100** (default 78). A "Reduce motion" preset sets them all | Motion-blur toggle if we add blur |
| A8 | **Flashing** | "Reduce flashing" ON makes the siren vignette a steady tint, with no red/blue alternation and no damage full-edge flash. Even with it OFF, cap the alternation at 2 Hz | – |
| A9 | **Pause** | Pause works **everywhere, combat included**. SNOW is single player and stopping the clock costs nothing. Only **saving** is gated by stars (ux §4). The pause menu gets Resume, Settings, Controls and Quit | – |
| A10 | **Contrast** | HUD text ≥ 4.5:1 and icons ≥ 3:1 against the **worst** pastel background (`#eaf7ff`/`#fff0a8`). In practice: panel alpha ≥ 0.75, or a 2 px dark outline (`#16161a`) on all free-floating text and world icons | High-contrast HUD toggle |
| A11 | **Audio** | Sliders for Master, Music, SFX, Voice/Barks and UI, plus a mute toggle on a rebindable key | Mono audio, dynamic range "night mode" |

**Out of M1:** screen reader, controller, difficulty/assist (aim assist, slower cop eye fill). I flag the last one as a strong M2 item, because cop awareness speed is the main source of difficulty.

## 2. Colour-blind check of the planned states

The planned palette comes from ux-designer §3 and ai-programmer AI line 65: yellow eye fill, yellow "!", red pulsing "!", grey "?", stars and the Known badge.

| State | Colour | Shape rule (required) | Risk |
|---|---|---|---|
| Sees you | white | open eye outline | ok |
| Noticing | yellow fill | eye **filling bottom-up** | Yellow on `#fff0a8`/`#f0d9a4` walls is **1.03-1.25:1**. It needs a dark outline and a dark disc behind it |
| Search | yellow "!" | "!" in a **rounded square** | Under protanopia, red and yellow both read as ochre and the luminance gap shrinks. It must not rely on hue |
| Chase | red "!" | "!" in a **triangle**, pulsing, with 1-3 star pips under it | Same as above. Red `#ff4d4d` on sky `#9fc4e8` is 1.8:1, so it needs the outline |
| Lost you | grey "?" | "?" in a circle | ok |
| Stars | gold filled vs empty outline | count by **filled/hollow** shape; when hiding, stars go dashed/grey and the hide ring fills | ok if hollow ≠ grey-filled |
| Known | eye + clock | badge plus bar, with text "KNOWN 2:10" | ok |
| Order/job markers | pink `(1,.44,.66)` | already flagged UX-01 (contraband hue) | Pink and cop red are the same diamond and blend under deuteranopia. Give each its own shape |
| Health low | red vs green | the bar length already carries it. Add a pulsing heart icon below 35% | minor |
| Hit markers | white/yellow/red | headshot should differ by **shape** (thicker or extra ticks), not yellow alone | minor (combat is M1, but rare) |

## 3. Captions and direction indicators

- Barks today are notes (`"Hey! You! Stop right there!"`). Move them into a caption line at the bottom centre with the speaker ("Cop:"). Keep notes for game events.
- **Direction pips**: a 24 px arc segment at the screen edge, pointing to the source, shown for 1.5 s. Use it for: cop gunshots, near-misses, the siren (the nearest hostile cop or car), the whistle (search start), and damage taken (replace the uniform red edge flash with a directional arc).
- Sirens must become **spatial** (World bus, positioned on the chasing cop). Today they are a 2D UI tone, so even hearing players get no direction.

## 4. Current violations

| ID | Severity | File:line | Steps | Impact | Suggested fix |
|---|---|---|---|---|---|
| A11Y-01 | High | SnowInput.cs:11-29, 41-54 | Try to change any key | Every key is hardcoded. Players on AZERTY, one-handed players and left-handed mouse users are blocked | A1: action asset + rebinding |
| A11Y-02 | High | SnowInput.cs:5,15 (+ ProjectSettings `activeInputHandler: 2`) | Play | The legacy branch compiles, so rebinding APIs aren't available | Switch to Input System only (U-01) |
| A11Y-03 | High | SnowGame.Play.cs:141-144 | Look up/down | No invert Y; sensitivity is only `C.mouseSens` in the config asset (SnowConfig.cs:28), not a player setting | A2 |
| A11Y-04 | High | SnowGame.Play.cs:166, 168; SnowGame.Feel.cs:245; SnowGame.Play.cs:162 | Sprint, crouch, aim, pack | All hold-only. RSI/motor-impaired players must hold keys for minutes during chases | A3 |
| A11Y-05 | High | SnowGame.Hud.cs:85-89 | Get wanted | Full-height red/blue bands alternate every 0.33 s (3 transitions/s) with saturated red: a photosensitivity risk | A8 |
| A11Y-06 | High | Sfx.cs:79-80; SnowGame.Play.cs:382 | Get chased | The siren is a 2D UI tone with no position. There's no way to locate the chase by ear or by eye | Spatial siren + edge pip (§3) |
| A11Y-07 | High | SnowGame.Play.cs:640; SnowGame.Hud.cs:80-84 | Get shot | Damage flashes all four edges evenly, so the shooter's direction is unknown. Deaf players have zero cue | Directional damage arc |
| A11Y-08 | Medium | SnowGame.Hud.cs:102 | Get wanted | "WANTED" is shown only as red text (UX-03) | Stars (§2) |
| A11Y-09 | Medium | SnowGame.Hud.cs:159-161 | Open orders while chased | Orders, cops and the job all use the same diamond, told apart only by colour and 1-6 px of size | Distinct shapes per marker type |
| A11Y-10 | Medium | SnowGame.Hud.cs:274 | Phone > Jobs | A "hot" job is marked only by `ALERT` colour | Add a flame/"!" glyph |
| A11Y-11 | Medium | SnowGame.Hud.cs:130 | Headshot | Head vs body is shown by colour only (yellow vs white) | Shape difference |
| A11Y-12 | Medium | SnowGame.Hud.cs:104 | Unlock cursor | 13 px white at 75% alpha with no panel: **1.07-1.58:1** on the pastel world | Panel or outline |
| A11Y-13 | Medium | SnowGame.Hud.cs:143, 157, 163 | Face a yellow/white wall | The compass panel is 45% alpha. White on it is 3.3:1 and gold is **2.6:1** over `#eaf7ff` | Panel ≥ 0.75 alpha |
| A11Y-14 | Medium | SnowGame.Hud.cs:226-227 | Get an alert note near sand/yellow walls | `ALERT` on a 60% panel is **2.35-2.76:1** | Panel ≥ 0.8 alpha or a brighter text tint |
| A11Y-15 | Medium | SnowGame.Hud.cs:185, 191, 261, 279, 310; :98 (15 px) | Read slot numbers or phone hints | 11 px text on the 720 canvas (16.5 px at 1080p), below the floor; the slot numbers are also 70% alpha | A4 floor: 12 px min, 14 px body |
| A11Y-16 | Medium | SnowGame.Feel.cs:259-261, :79; SnowGame.Play.cs:204, 389-393 | Sprint, shoot, strafe | Shake, FOV punch, sprint FOV, head bob **with camera roll** and strafe tilt all run at once with no toggles: a motion-sickness trigger | A7 |
| A11Y-17 | Medium | SnowConfig.cs:26 | – | FOV is fixed at 78 with no player slider | A7 FOV slider |
| A11Y-18 | Medium | SnowConfig.cs:12; Sfx.cs:60 | Turn the music down | There is one master volume and one mute | A11 |
| A11Y-19 | Low | SnowGame.cs:440 | Press M while typing/rebinding | Mute is hardcoded to M | Rebindable action |
| A11Y-20 | Low | SnowGame.Hud.cs:26; SnowGame.cs:448-455 | Pause | Pause works anywhere (good), but it only says "P to resume", with no settings, so options can't be reached mid-game | A9 menu |
| A11Y-21 | Low | SnowGame.Play.cs:341 and other `AddNote` barks | A cop shouts | Barks show as a 3.2 s right-side note with no speaker or subtitle settings; it's easy to miss | A6 caption line |
| A11Y-22 | Low | SnowInput.cs:63 | Use the legacy input path | Mouse delta is "approximate" (`*10`), so sensitivity differs per backend | Fixed by A11Y-02 |

## Open questions
1. Is pausing in combat OK? I recommend yes; only saving is blocked by stars. The task said "outside combat", and I'd like James to confirm.
2. Will the M1 HUD stay IMGUI? A4/A10 (scale and outline text) are much easier in UI Toolkit.
3. Should M1 include an "assist" slider for cop eye-fill speed, or leave it for M2?

## Depends on
- ux-designer: icon shapes for §2 and settings screen layout.
- ui-programmer / unity-specialist: the Input System migration and rebinding UI, plus the HUD tech choice.
- audio-director: spatial siren, separate buses and the caption list.
- art-director: an icon set with outlines; checks of the eye/!/? states in a colour-blind simulator.
- save/load engineer: where settings live (separate from save slots).
