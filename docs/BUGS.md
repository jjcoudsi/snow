# SNOW — Bug list (Wave 1, deduplicated)

Owner: producer. Built from all 48 Wave 1 reports. Reporter ids are the ids each report used (e.g. TD-01 = technical-director, AI- = ai-programmer, G- = gameplay-programmer, QA-/QT- = qa-lead/qa-tester, SEC- = security-engineer, B = unreal-specialist, B0x = ue-blueprint, W- = ue-gas, REP- = ue-replication, U = ue-umg, U- = unity-specialist, UI- = ui-programmer / unity-ui-specialist (noted), CS- = godot-csharp, DF- = godot-gdscript, PHY- = godot-specialist, E = engine-programmer, E- = economy-designer, OJ- = godot-gdextension, NB- = network-programmer, LD- = level-designer, A11Y- = accessibility, AD- = art-director, TA- = technical-artist, SH- = godot-shader, SNOW-VFX- = unity-shader, AU-/SND- = audio-director/sound-designer, PERF- = performance-analyst, LP- = lead-programmer, SD- = systems-designer, LO- = live-ops). This prefix map is approximate; the report files in `docs/studio/wave1/` are the authority on who raised what.

Line numbers are from the current branch (`feat/empire-m1`, 2bf15e6); they move once Wave 2 starts. Fixes are **not verified**: each needs a test, and those marked **[James]** need a Unity test.

**"M1"** column: **Fix** = M1 code must fix it · **Moot** = M1 changes remove the cause (say how) · **Later** = not in M1 code paths.
**Rule met:** every Critical and High bug that touches M1 code is Fix or Moot below.

**QA triage 2026-12-08** (qa-lead, against `feat/empire-m1` 978a505 → fdaf768; working tree mid legacy-removal). The Status column replaces the M1 column as the record. Open Critical/High with owners and fixes: `docs/studio/wave3/BUG_TRIAGE.md`. James's rule (no known Critical/High at M1 hand-over) is **not met**: C3, H18, H21 and N1-N5 are open.

## Critical

| # | Bug | Where | Impact | Fix | Owner (task) | M1 | Reporters | Status (QA triage 2026-12-08) |
|---|---|---|---|---|---|---|---|---|
| C1 | Raid squad never fights back: `GoHostile` and `AnyCopSees` skip `mode == "raid"`, so shooting the squad is free | `SnowGame.Play.cs:573, 579, 318` | raid becomes a free win; breaks police fairness | port raids to `Sim/Raids` where a hit or witness turns the whole squad hostile | lead-programmer (W2-06) | **Moot + Fix**: raids off in M1; port fixes it. Police half done in W2-07 (accepted deviation): raid cops witness crimes and turn hostile in `Sim/Police`; W2-06 still turns the whole squad | TD-01, LP-01, AI-01, G-03, QA-1, SEC-06, B1, B05, W-04, CS-02 | **Fixed** (Sim) + Moot in M1: `RaidSystem.cs:117-121, 196-203` turn the whole squad hostile; `RaidTests`. Raids off (`RaidSystem.cs:152`); legacy raid code deleted with `SnowGame.Play.cs` |
| C2 | Squad wiped out still "arrives", seizes the stash and gives a strike | `SnowGame.Play.cs:309-312, 662-673` | punished for winning; can end the game | wiped squad → `Repelled` outcome, no seizure | lead-programmer (W2-06) | **Moot + Fix**: raids off; strikes deleted (M1-03); port fixes it | TD-02, LP-02, AI-02, G-02, QA-2, SEC-06, B2, B05, W-03, REP-10, CS-02 | **Fixed**: `RaidSystem.cs:134-135` wiped squad → `Repelled`, no seizure; `RaidTests`. Strikes gone (H5) |
| C3 | Softlock: broke with no product (packing costs soda money, a bag costs $130) and no way to earn | `SnowGame.Play.cs:218`, `SnowGame.cs:288` | run is dead with no game over | free packing; Dex mercy front whenever net worth < $130 and no product | gameplay-programmer (M1-02, M1-03) | **Fix** | QT-03, B01, B02 | **Fixed in Sim, OPEN in play**: `Dex.TakeMercyFront` (`Dex.cs:359`), `DexTests`/`DexReviewTests`, M1-03 broke-cycle runs. The Runtime never calls it (see **N1**), so a broke player still has no way out |
| C4 | One shared `System.Random` with a fixed seed, never saved; `Sfx` has its own fixed seed | `SnowGame.cs:115`, `Sfx.cs:58` | every run identical; saves can't restore randomness; save-scumming | `SimRandom` PCG32 named streams saved in the envelope; cosmetic `fxRng` separate | lead-programmer (W2-03) | **Fix** | REP-01, LP-03, G-12, E1, SEC-09, LO-01, NB-04, REP-02, CS-09, DF-12 | **Fixed**: `Sim/Core/SimRandom.cs` named streams saved in the envelope (`SimRandomTests`, save golden). `Sfx.cs:113` keeps `System.Random(1234)` for cosmetic audio variation only (accepted, Low) |

## High

| # | Bug | Where | Impact | Fix | Owner (task) | M1 | Reporters | Status (QA triage 2026-12-08) |
|---|---|---|---|---|---|---|---|---|
| H1 | Cops steer in straight lines and stick on building corners; no pathing | `SnowGame.Play.cs:~590-610` (cop movement) | chases break; cops pile up | sidewalk graph + NavMesh, stuck watchdog, separation | engine-programmer (M1-11), ai-programmer (M1-10) | **Fix [James]** | AI-03, LD-01, LD-03, LD-04, U-04, QA-3, PHY-01, PHY-11 | **Fixed in code, needs [James]**: stuck watchdog + separation `CopBrain.cs:15-16, 114-117`; `Sim/Nav/SidewalkGraph.cs`, `Game/World/TownNavMesh.cs` |
| H2 | Raid waits for every squad cop to arrive; a stuck cop hangs the raid all day | `SnowGame.Play.cs:309-312` | stuck state | 90 s timeout in `RaidSystem` | lead-programmer (W2-06) | **Moot + Fix** (raids off) | AI-08, B3, DF-02, CS-01, PHY-19 | **Fixed**: `RaidSystem.cs:140-142` 90 s timeout; `RaidTests` |
| H3 | Raid scheduled after 22:00 never fires (day ends at 22) | `SnowGame.Play.cs:295, 111` | heat never resolves | clamp `raid.at` to before day end | lead-programmer (W2-06) | **Moot + Fix** (raids off; 24 h clock) | G-04, E5, SEC-07, B7, B06, DF-01, CS-16, REP-07, AI-11 | **Fixed**: raid time clamped to 21:30 (`RaidSystem.cs:7`); `RaidTests` |
| H4 | Raid squad becomes extra patrols forever; backup never despawns | `SnowGame.Play.cs:666, 356-365` | cop count only rises | despawn squad/backup out of view when stars clear | lead-programmer (W2-06), ai-programmer (M1-10) | **Fix** | G-05, B8, DF-13, QT-04, W-10 | **Fixed**: raid leftovers despawn (`RaidSystem.cs:99, 260`); backup despawn intent (`CopBrain.cs:11`) applied by `CopDirector.Despawn` (`CopDirector.cs:118-121`) |
| H5 | Strikes and game over (3 strikes, Vince collects) | `SnowGame.Play.cs:654-657, 671-673`, `SnowGame.cs:399-400`, `SnowGame.Hud.cs:306` | contradicts VISION (no game over) | delete strikes and Vince deadline; caught outcomes per GAME_PLAN 7.5 | gameplay-programmer (M1-03, M1-13) | **Moot** (systems deleted) | E-02, E2, B5, E6, DF-07, CS-11 | **Moot**: M1 is the default (2695982); `LegacyRun`/`LegacyRules` (strikes, Vince) are being deleted; caught outcomes in `Sim/Story/Caught.cs` |
| H6 | Instant wanted with no line of sight: shots/punches make every cop within 60 m hostile | `SnowGame.Play.cs:457, 576-579` | unfair heat (P4) | stars only from a witnessing cop; unwitnessed → investigate | ai-programmer (M1-08) | **Fix** | SD-1, AI-07, W-09 | **Fixed**: every star gain needs a witness (`WantedSystem.cs:2-4, 47-58`); `PerceptionReviewTests` |
| H7 | Cop vision cone ignored within 25 m (`d < 25 && !LineBlocked`) | `SnowGame.Play.cs:602` | cops "see" behind them | one cone 20 m ±55° + 3 m awareness | ai-programmer (M1-08) | **Fix** | AI-05, B4 | **Fixed**: one cone 20 m ±55° + 3 m, LOS always (`Awareness.cs:1-4`); `PerceptionReviewTests` |
| H8 | Searching cop is picked from anywhere in town | `SnowGame.Play.cs:~340-350` | cop walks across the map to search you | only a cop whose own meter filled stops you | ai-programmer (M1-08) | **Fix** | AI-06 | **Fixed**: only the cop whose own meter filled stops you (`Search.cs:55`) |
| H9 | No last-known-position: cops track the player's true position while searching | `SnowGame.Play.cs:~595-610` | escape impossible to read | LKP + ghost marker, sweep around LKP | ai-programmer (M1-09) | **Fix** | AI-04 | **Fixed**: LKP + sweep (`CopBrain.cs:10, 244`) |
| H10 | Per-frame allocations: `Jobs()` new list, `LookTarget()`, `benchKey` strings, IMGUI strings | `SnowGame.cs:362, 215, 506`, `SnowGame.Hud.cs:17, 97, 268` | GC spikes, hitches | pooled job list, cached look target, int keys, UI Toolkit compare-before-set | lead-programmer (W2-08), unity-ui-specialist (M1-17) | **Fix [James]** | TD-03, LP-04, LP-05, G-01, UI-03, UI-01 (unity-ui), PERF-01, B20, U11, CS-05, CS-06, CS-07 | **Fixed in code, needs [James] profiler**: IMGUI `SnowGame.Hud.cs`/`Play.cs` deleted; UI Toolkit views compare-before-set (M1-17 re-check: no per-frame GC added) |
| H11 | Frame `dt` clamped to 0.05 s and used for all rules; timers depend on frame rate; no pause on focus loss | `SnowGame.cs:437` | slow-motion at low fps; exploits | 20 Hz fixed Sim tick + accumulator; pause on focus loss | lead-programmer (W2-03) | **Fix** | E10, NB-05, REP-08, PHY-08, DF-11, E7, QT-02 | **Fixed**: 20 Hz `Sim/Core/FixedTicker.cs`, monotonic `GameClock`; `runInBackground: 0` (`ProjectSettings.asset:89`) stops the player when unfocused (no pause menu on focus loss: Low) |
| H12 | Money is `float`; `Spend` accepts negatives/NaN; silently spends clean cash | `SnowGame.cs:30, 208` | wrong totals, exploits | `long` dollars `Wallet`, guards, dirty-only street spends | lead-programmer (W2-04) | **Fix** | SEC-02, REP-09, SEC-01, E-01, B25 | **Fixed**: `long` dollars, all changes checked (`Wallet.cs:5`); economy tests |
| H13 | Orders and spots hold object references in state | `SnowTypes.cs`, `SnowGame.cs:353, 358` | can't save/load | ids in `GameState` | lead-programmer (W2-05) | **Fix** | E8, REP-03, REP-04, REP-05, REP-06 | **Fixed** (W2-05): ids in `GameState`; save golden round-trip |
| H14 | Mix 0 makes packs with no product that still sell/search | packing code (`SnowGame.cs` bench) | free money; nonsense | mix 1-6 only | gameplay-programmer (M1-02) | **Fix** | SEC-05, B07 | **Fixed**: M1 mix floor 1 (`EconomyRules.cs:127`); P0 ≤ 0 never sells or counters (`StreetDeal.cs:100`) |
| H15 | Blackout/time skip moves the clock backwards (`Min(21.5, hour+2)`) | `SnowGame.Play.cs:685` | orders/timers break | absolute clock, skips only forward | gameplay-programmer (M1-13) | **Fix** | B6, DF-04, CS-15 | **Moot**: `GameClock` has no backwards API (`GameClock.cs:12`); legacy `Blackout` deleted |
| H16 | Fists: the click that captures the mouse also punches; punching needs no line of sight | `SnowGame.Play.cs:259, 477` | stray punches → stars | ignore capture click; LOS check | gameplay-programmer (M1-12) | **Fix** | QT-01, W-01 | **Fixed**: capture click ignored (`CombatController.cs:87`); M1 punch needs LOS (`CombatRules.cs:23`, `HitMath.cs:53`). Legacy rules set it false (`SimHost.cs:114`), legacy only |
| H17 | Pistol slot selectable before owning it / wheel lands on it; pistol shown raises suspicion | `SnowGame.Play.cs:129-130`, `SnowGame.cs:126` | heat for nothing | locked slots skip; fists default | gameplay-programmer (M1-12) | **Fix** | B11 | **Fixed**: locked/empty slots can't be selected (`PlayerCombat.cs:105-106`, `CombatController.cs:41, 60`) |
| H18 | Pedestrians can't be hit (only cops are hittable) | `SnowGame.Play.cs:~430-470` | robbers can't be fought; inconsistent world | one `HitRegistry` for everyone | gameplay-programmer (M1-12) | **Fix** | W-02 | **OPEN**: `HitRegistry` supports pedestrians/robbers (`HitRegistry.cs:10`) but only cops are registered (`CopDirector.cs:83`) and `CombatController.Punch`/`Fire` loop over `_x.Cops.Agents` only. See BUG_TRIAGE |
| H19 | Sidewalks have no colliders (player/cops float or clip at kerbs) | `Town.cs` | movement and LOS errors | colliders on kerbs/sidewalks | engine-programmer (M1-11) | **Fix [James]** | PHY-02 | **Fixed in code, needs [James]**: kerb/sidewalk colliders (`Town.cs:105`) |
| H20 | Legacy input branch still compiles ("Both" handling) | `SnowInput.cs:5, 15`, ProjectSettings | two input paths, no rebinding | Input System only + action asset | unity-specialist (W2-10) | **Fix [James]** | U-01, A11Y-02 | **Fixed**: `activeInputHandler: 1` (Input System only, `ProjectSettings.asset:686`); no `UnityEngine.Input` calls left |
| H21 | Keys hard-coded; no rebinding | `SnowInput.cs` | accessibility blocker | rebinding in Settings | unity-specialist (M1-18) | **Fix** | A11Y-01 | **OPEN**: rebinding backend done and tested (`SettingsController`, `SettingsReviewTests`), but the Settings screen has no rows, values or bindings page (M1-18 review fixes 1-2). See **N2** |
| H22 | Siren/flash effects at a hazardous rate, no reduce-flashing option | siren lights in `SnowGame.Feel.cs`, HUD flashes | photosensitivity risk | 2 Hz max, "reduce flashing" | unity-shader-specialist (M1-21), unity-ui-specialist (M1-17) | **Fix [James]** | A11Y-05, SNOW-VFX-04, UI-04 (unity-ui) | **Fixed**: sirens alternate at 2 Hz (`Game/Fx/SirenRig.cs:3`); reduce flashing reaches sirens (`SettingsController.cs:146`) and HUD (M1-17 #4). The toggle is reachable only once N2 lands. Needs [James] look |
| H23 | Art import pipeline overwrites hand edits | `Editor/SnowArtImport.cs` | lost art work | import only into generated folders; skip edited assets | technical-artist (M1-20) | **Fix** | TA-01 | **Fixed**: the postprocessor only sets importer settings under `Resources/Art/` and writes no assets (`SnowArtImport.cs:17-31`) |
| H24 | No triangle/texture budget enforcement; some props over the art-bible caps | `Editor/SnowArtImport.cs`, Blender props | perf | import check + cut props to caps | technical-artist (M1-20) | **Fix [James]** | TA-03, AD-04, TA-02, PERF-02 | **Fixed, needs [James]**: tri-cap check logs errors on import (`SnowArtImport.cs:35-37`); props cut to caps (M1-20-art) |

## New Critical / High (QA triage 2026-12-08; from code and Wave 3 reviews)

| # | Sev | Bug | Where | Owner | Status | Source |
|---|---|---|---|---|---|---|
| N1 | Critical | M1 Runtime never calls the M1Run Dex/opening API: `TalkToDex`, `FinishIntro`, `PayDex`, `BuyBag`, `MercyFront`, `FinishGate`, `Sleep`, `BribePike`, `Launder` have 0 callers outside Sim. Dex's spot still runs the legacy hire-dealer (`InteractionSystem.cs` "dealer"), vend uses the legacy launder, Pike the legacy bribe. The opening stops at "Meet Dex"; no front, no payback, no stage-2 gate; C3 returns | `Game/World/InteractionSystem.cs`, `Game/Core/SimHost.cs`, `Game/UI/HudPresenter.cs` | gameplay-programmer (+ ui-programmer, lead-programmer for SimHost) | **OPEN** | QA code trace; M1-04 F4 wiring |
| N2 | Critical | Settings screen is an empty frame: no row focus, values, editing or bindings page | `Sim/UI/MenuModel.cs`, `Game/UI/Views/MenuView.cs`, `Sim/UI/UiRouter.cs` | unity-ui-specialist (+ ui-programmer for Sim/UI) | **OPEN** | M1-18 fixes 1-2 (Blocker) |
| N3 | High | Captions never shown: `SfxBridge` fills `Sfx.Captions`, but nothing reads it; `HudOwner.Caption`, `CaptionSettings`, `SetUiScale` have no callers | `Game/UI/HudPresenter.cs`, `Game/Settings/SettingsController.cs` | ui-programmer + unity-specialist | **OPEN** | M1-17 #2, M1-18 #3 |
| N4 | High | Camera shake 0% still shakes (punch trauma, recoil camera kick) | `Game/Combat/WeaponFeel.cs:212` | gameplay-programmer | **OPEN** | M1-18 #4 |
| N5 | High | Direction pips differ by colour only (same chevron for damage/gunfire/whistle/siren) | `Game/UI/Views/HudView.cs`, `UiIcons.cs` | unity-ui-specialist | **OPEN** | M1-17 #3 |

Wave 3 review findings at S1/S2/High/Critical now **fixed** (checked in code; matching `[Ignore]` removed and tests pass): M1-01 R1-R4 (`5178ec4`), M1-02 RF-1 (`Saturation.BucketOf`), M1-04 F1/F3/F4 in Sim (`M1Run.cs:287-293`; runtime half is N1), M1-06 F1/F2 (`StreetDeal.cs:100`), M1-08 F1/F2 (`WantedSystem.cs:78`, `Search.cs:97`), M1-09 F1 (`c42dee2`), M1-15 S2-a/S2-b (`1aac32e`), M1-16 F1/F2 (`SaleModel.cs:134`), M1-19 S1/S2, M1-21 R1.

## Medium

| # | Bug | Where | Fix | Owner (task) | M1 | Reporters |
|---|---|---|---|---|---|---|
| M1 | Late orders never expire | order code `SnowGame.cs:~340-360` | expire 2 game h late, single miss penalty | lead-programmer (W2-05) | Fix | OJ-01, DF-03 |
| M2 | Same customer gets several open orders | `SnowGame.cs:353` | one per customer, max 3 | lead-programmer (W2-05), gameplay-programmer (M1-07) | Fix | G-08, OJ-02, B24 |
| M3 | Phone selection index drifts when the job list changes | `SnowGame.Play.cs:122-125`, `SnowGame.Hud.cs:268` | select by id in `PhoneModel` | ui-programmer (M1-16) | Fix | U4, OJ-06 |
| M4 | Unread count reset on open/digit, not per thread | `SnowGame.cs:193`, `SnowGame.Play.cs:114, 129` | unread derived from text log | ui-programmer (M1-16) | Fix | UI-05, U6 |
| M5 | Messages can't scroll | `SnowGame.Hud.cs` phone | scroll view | unity-ui-specialist (M1-17) | Fix | UI-06, U7 |
| M6 | Packing works while the phone is open | bench code | `FocusStack` blocks world input | ui-programmer (M1-16) | Fix | G-06, B21, U12, CS-20 |
| M7 | OnGUI writes game state (phone/selection) | `SnowGame.Hud.cs:268` | presenters read only | ui-programmer (M1-16) | Fix | UI-01, UI-02, OJ-05 |
| M8 | Space/R input bleeds through end screens | `SnowGame.cs:461` | end screen removed; menus consume input | ui-programmer (M1-16) | Moot | B23, U5, DF-05 |
| M9 | LOS ray from a fixed 1.5 m to 1.5 m (crouch ignored) | `SnowGame.Play.cs:564` | eye 1.6 m → player eye + chest | ai-programmer (M1-08) | Fix | LD-05, W-07, PHY-03 |
| M10 | Camera inside a cop's collider → every shot hits | `SnowGame.Play.cs:443` | separation 1.2 m; ray start offset | gameplay-programmer (M1-12) | Fix | W-06, PHY-07 |
| M11 | Punch direction can be NaN (zero vector normalise) | `SnowGame.Play.cs:477-492` | guard zero length | gameplay-programmer (M1-12) | Fix | LP-06, CS-14 |
| M12 | Damage has no direction cue | HUD | edge pips | unity-ui-specialist (M1-17) | Fix | A11Y-07, W-08 |
| M13 | Siren is a 2D sound | `Sfx.cs` | 3D siren | sound-designer (M1-19) | Fix | A11Y-06, AU-04, SND-05 |
| M14 | No invert Y; sprint/crouch/aim hold-only | `SnowInput.cs`, `SnowGame.Feel.cs` | settings | unity-specialist (M1-18) | Fix | A11Y-03, A11Y-04 |
| M15 | Post-processing never runs (null `postProcessData`, camera flag off) | URP asset, camera | enable + volumes | unity-shader-specialist (M1-21) | Fix [James] | SNOW-VFX-01, SNOW-VFX-02, SH-04 |
| M16 | Mood changes snap | `SnowGame.cs:493-` | blend 1.2 s / hold / fade | unity-shader-specialist (M1-21) | Fix | SNOW-VFX-03, SH-02 |
| M17 | Cops read as civilians (shirt `#3b4f84` too close to Dex/peds) | `SnowGame.Play.cs:551`, `SnowGame.cs:148`, `Person.cs:95` | `#2d3e6b` shirt, `#1f2d50` hat, badge emissive | technical-artist (M1-20) | Fix | TD-04, LP-07, AD-01, AD-02, AI-12, SH-01 |
| M18 | IMGUI HUD letterboxes/blurs at non-1080p | `SnowGame.Hud.cs` | UI Toolkit scale mode | unity-ui-specialist (M1-17) | Moot | U1, U2, U3, UI-02 (unity-ui), CS-03 |
| M19 | Pier unreachable for cops/peds | `Town.cs` | graph + NavMesh link | engine-programmer (M1-11) | Fix | LD-02, PHY-04 |
| M20 | Dex stands at x=132 (wrong corner, off the walk) | `SnowGame.cs` Dex spawn | motel lot | gameplay-programmer (M1-04) | Fix | B18 |
| M21 | Laundering caps not day-stamped / lost on reload | `SnowGame.cs:38` `vendUsed` | day-stamped, saved | lead-programmer (W2-04) | Fix | SEC-03 |
| M22 | Company/product name still `DefaultCompany/snow` | ProjectSettings | set before first save (James Q2) | lead-programmer (W2-12) | Fix (James) | U-05 |
| M23 | Colour space Gamma | ProjectSettings | Linear + retune | technical-artist | Later (M2) | U-02 |

## Low and remaining Medium (triage list)
Each report's remaining items are assigned to the owner of the file (ARCHITECTURE §9). The owner triages them at the start of their Wave 3 task, fixes any in a file they are already rewriting, and moves the rest to M2. None of these block M1.

| Group (reporters) | Owner | M1 |
|---|---|---|
| Audio polish: AU-*, SND-* (mix levels, missing variations, `bad`/`win` reuse) | sound-designer | Fix the `bad`/`win` split and 58 M1 events; rest Later |
| UI polish: UX-01..05, UI-07..14, U-* (layout, contrast, font sizes) | unity-ui-specialist / ui-programmer | Fix (rewritten in M1-16/17) |
| Accessibility remaining A11Y-* | owners per item | Fix captions, UI scale, shake/bob sliders; rest Later |
| Unreal/Blueprint/GAS/replication extras: B03, B04, B08-B19, W-*, REP-* | lead-programmer to route | Fix those in ported code; rest Later |
| Godot reviewers: CS-*, DF-*, PHY-*, OJ-*, SH-* remaining | lead-programmer to route | as above |
| Performance PERF-* remaining, DOTS-* (advice, no DOTS) | performance-analyst | report in M1-26 |
| Tech-art TA-* remaining, AD-* remaining | technical-artist | Fix in M1-20 where cheap |
| Security SEC-* remaining (save size caps, path handling) | engine-programmer | Fix in M1-15 |
| Text/loc L1-L6, LO-01 | localization-lead | Fix in M1-05 |
| Tests/tools T-01, T-02, E-03, E-04, QT-05, SD-2, SD-3, NB-*, ADR-* | tools-programmer / systems-designer | Fix in their tasks |
