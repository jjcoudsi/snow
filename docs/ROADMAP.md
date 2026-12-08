# SNOW — Roadmap

Owner: producer. Numbers and rules live in `docs/GAME_PLAN.md`; code structure and file owners in `docs/ARCHITECTURE.md`; bugs in `docs/BUGS.md`.
Milestones follow VISION §7. Nothing here has been compiled or run. **[James]** = needs James to test in Unity (agents cannot open the editor; every item with feel, look, performance or a scene change carries it).

| M | Name | Version | Player can… | Exit test |
|---|---|---|---|---|
| **M1** | Fists and $200 | 0.1.0 | start with fists and $200, get fronted by Dex, sell on the street with haggling, keep 3 regulars, dodge fair cops, buy a pistol, save and load | a new player reaches the Stage 2 gate in 30-45 min with no softlock; all M1 bugs in `BUGS.md` closed |
| M2 | The Corner | 0.2.0 | all 8 regulars, referrals, Marco at the docks, Rock + Fishscale, stretch station, garage stash, ★4-5, Linear colour | Stage 2 → 3 gate reached |
| M3 | Crew | 0.3.0 | hire dealers, assign corners, resupply, crew loyalty, cars + roadblocks | 3 dealers running with arrests/poaching |
| M4 | Warehouse | 0.4.0 | buy a warehouse, packers + guards, raids return, relocate, laundromat/car wash fronts | survive and repel raids, relocate once |
| M5 | Factory | 0.5.0 | Glacier production (abstract stations/timers/minigames), drivers, Polar Pop rival, casino floor, Dex late choice | ship a contract, casino visit |
| M6 | Kingpin | 0.6.0 → 1.0 | several sites, casino stake, penthouse, politics, endings | all three Dex endings reachable |

---

## M1 — Fists and $200

### Wave 2 — Foundation (behaviour-preserving refactor; no new gameplay)
Team: **lead-programmer** (runs the wave), **technical-director** (reviews every step), **unity-specialist**, **devops-engineer**. Rule: after every step the game plays exactly as before — smoke run by James **[James]** at steps 2, 9 and 12, and `dotnet test` green at every step. The only behaviour changes allowed in Wave 2 are the bug fixes named in the step.

| Id | Step | Owner | Depends | Done when |
|---|---|---|---|---|
| W2-01 | `Snow.Sim` asmdef (`noEngineReferences: true`) with an empty `Sim/` folder; `tests/` dotnet solution (Snow.Sim links `Assets/SNOW/Scripts/Sim/**/*.cs`, Snow.Sim.Tests NUnit, Snow.Sim.Runner); `tests/run.cmd`; `.gitignore` rules for `tests/` bin/obj/TestResults/out; ShadowCompile test that fails if any Sim file mentions `UnityEngine` | devops-engineer | — | `tests/run.cmd` builds and runs 1 passing test; Sim folder compiles in Unity **[James]** |
| W2-02 | `Snow.Runtime` asmdef (refs Sim, Unity.InputSystem, URP; AI.Navigation if approved) over `Scripts/`; `Snow.Editor` (Editor only) over `Scripts/Editor/`; `Snow.Sim.Tests.Unity` EditMode asmdef if Test Framework is approved | lead-programmer | W2-01 | project compiles with 3 asmdefs, play mode unchanged **[James]** |
| W2-03 | Sim core: `V2`, `SimRandom` (PCG32, named streams world/street/events/combat/police/story + saveable state), `EventQueue`/`SimEvent`, `GameClock` (absolute sim-seconds + sub-tick remainder, JSON save form), `FixedTicker` (20 Hz accumulator), `Json` reader/writer, `Tuning` loader, `GameState` skeleton with `PlayerState[1]` | lead-programmer | W2-01 | unit tests: RNG determinism + save/restore of state, clock maths, JSON round-trip, tick accumulator |
| W2-04 | Port economy + product: `Wallet` (long dollars, NaN/negative guards), laundering caps day-stamped, `Inventory`, `PackingStation` (still today's rules behind `LegacyRules` flag) | lead-programmer | W2-03 | tests match today's numbers; SnowGame calls Sim for money |
| W2-05 | Port customers: `OrderBoard` with order ids (no object refs), today's spawn rules; orders expire after 2 game hours late (fixes OJ-01) | lead-programmer | W2-04 | tests; no duplicate orders per customer (G-08) |
| W2-06 | Port stash heat, property, dealer and **raids** into `Sim/Raids` with all raid bugs fixed: squad turns hostile when hit, wiped squad → Repelled, 90 s timeout, `raid.at` clamped before 22:00/day end, squad despawns after. Feature flag `raidsEnabled = false` | lead-programmer | W2-05 | RaidTests cover TD-01, TD-02, AI-08, G-04, G-05 (all pass) |
| W2-07 | Port police rules (suspicion, wanted, search) to `Sim/Police` unchanged except LOS required for instant wanted | lead-programmer | W2-03 | tests; cops still play the same **[James]** |
| W2-08 | Port day flow + story (orders, jobs, texts) into `Sim/Story`; today's 7-day run isolated in `LegacyRun.cs` (deleted in Wave 3 by M1-03) | lead-programmer | W2-05 | tests; `Jobs` no longer allocates per frame |
| W2-09 | Split `SnowGame` partials into plain controllers (`PlayerMotor`, `PlayerLook`, `CombatController`, `WeaponFeel`, `CopDirector`, `WorldView`, `InteractionSystem`, `HudPresenter` over today's IMGUI); `SnowGame.cs` < 300 lines, only `Update` in the game | unity-specialist | W2-07, W2-08 | play mode unchanged **[James]** |
| W2-10 | Input: `Snow.inputactions` asset; `SnowInput`/`K` facade reads it; Active Input Handling → **Input System only** (ProjectSettings) | unity-specialist (asset, code); lead-programmer (ProjectSettings edit) | W2-09 | no `ENABLE_LEGACY_INPUT_MANAGER` branch; all keys work **[James]** |
| W2-11 | Save v1 skeleton: `SaveData` envelope, `SaveCodec`, `SaveMigrator`, `SaveStore` atomic write (tmp → flush → replace + .bak), fixture `tests/fixtures/save_v1.json`. Git tag `pre-m1` (James makes the tag) | lead-programmer + engine-programmer (SaveStore) | W2-09 | save → load round trip test; corrupt file test returns a clean error |
| W2-12 | Package + settings pass (only if James approved Q1): AI Navigation 2.0.17, Test Framework, IDE package in `Packages/manifest.json`; company/product name (Q2) | lead-programmer | James | packages resolve; editor opens clean **[James]** |

TD review gate after W2-12: TD signs `docs/studio/wave2/TD_SIGNOFF.md` (written by TD in Wave 2) before Wave 3 starts.

### Wave 3 — M1 features
Every task: the builder writes code + tests; the **test owner** (never the builder) reviews and runs tests/sim and writes the result into `docs/studio/wave3/<id>.md`. File ownership is exclusive (ARCHITECTURE §9); a task needing a file it doesn't own asks that file's owner. Strings go through `strings/en.json` keys only.

| Id | Task | Owner | Files owned (main) | Depends | Done when | Test owner |
|---|---|---|---|---|---|---|
| M1-01 | Data files + defs + validation: products, customers, police, weapons, tuning, events, dex | systems-designer (values) with economy-designer (money values) | `Resources/Data/*.json` (except `strings/`) | W2-03 | every GAME_PLAN number lives in one JSON key; `DefsValidationTests` green | qa-lead |
| M1-02 | Economy rules: mix 1-6, pack price formula, saturation, free packing, carry limits, laundering, prices | gameplay-programmer | `Sim/Economy/*`, `Sim/Product/*` | W2-04, M1-01 | GAME_PLAN §5, §7.1-7.2 tests; mix 0 impossible; no float money | economy-designer |
| M1-03 | Dex: front, payback, deadline/vig/lost supply, mercy front, Bond; delete LegacyRun, strikes, Vince game over | gameplay-programmer | `Sim/Story/Dex.cs`, `Sim/Story/StoryBeats.cs`, `Sim/Story/LegacyRun.cs` (delete) | M1-02 | softlock test: broke + no product → front always offered; owed cap 450 | qa-tester |
| M1-04 | Opening + beats 0-17, inbox/texts, objectives/jobs, stage-2 gate | gameplay-programmer | `Sim/Story/Opening.cs`, `Sim/Story/Inbox.cs`, `Sim/Story/JobBoard.cs`, `Sim/Story/StageGate.cs` | M1-03, M1-05 | scripted run reaches every beat in order; first sale ≤ 90 s in the runner | narrative-director |
| M1-05 | All M1 text: Dex, Tess, Vince, Pike, Lefty, Jo, Brenda, **Old Walt (new lines)**, street barks, cop barks, UI strings; `Loc` + pseudo-locale + lint | writer (strings), localization-lead (`Loc`, lint) | `Resources/Data/strings/en.json` (writer); `Sim/Text/*`, `tests/.../LocLintTests.cs` (localization-lead) | W2-03 | no literal player-facing strings in code (lint ratchet = 0); all beats have text | narrative-director |
| M1-06 | Street deals: buyer types with tells, first-3-safe, haggle logistic, counters, patience, robber, caller | ai-programmer | `Sim/Customers/StreetDeal.cs`, `Sim/Customers/Pedestrians.cs` | M1-02 | HaggleBench hits 92/76/47/20 ±3%; type shares ±2% over 10k rolls | systems-designer |
| M1-07 | Regulars: Jo, Brenda, Walt; orders, windows, trust 0-100, tiers, snitch, win-back | gameplay-programmer | `Sim/Customers/Regulars.cs`, `Sim/Customers/OrderBoard.cs`, `Sim/Customers/Trust.cs` | M1-02, M1-01 | one order per customer, max 3; win-back test; trust table tests | qa-tester |
| M1-08 | Police perception: per-cop awareness, act rates, hearing, stop-and-search, stars floors cap 3, caller investigate | ai-programmer | `Sim/Police/Awareness.cs`, `Sim/Police/WantedSystem.cs`, `Sim/Police/Search.cs` | W2-07, M1-01 | LOS required for every star; rate tests; search find chance table | qa-lead |
| M1-09 | Escape + Known: LKP, ghost, hide progress, modifiers, re-sight halving, K model, Pike bribe, outfit change | ai-programmer | `Sim/Police/Escape.cs`, `Sim/Police/Known.cs` | M1-08, M1-14 | EscapeLab targets met in sim at ★3, median from chase start ±15%: door-hide ≈51 s, alley crouched ≈52 s, beyond radius ≈57 s, keep sprinting ≈70 s; standing at the LKP never escapes (M1-14.md) | systems-designer |
| M1-10 | Cop brains + agents: PoliceBrain states, backup/despawn, ★3 accuracy + aim telegraph, max 2 shooters, spawns out of view, stuck watchdog | ai-programmer | `Sim/Police/CopBrain.cs`, `Sim/Police/CopAccuracy.cs`, `Game/Police/*` | M1-08, M1-11 | no cop stuck > 3 s in a 30-min bot run **[James]**; fairness rules 1-7 visible | qa-lead |
| M1-11 | Navigation: Sim `SidewalkGraph` (corner + mid-block nodes, pier), runtime NavMesh bake (or graph steering fallback), sidewalk colliders, pier reachable | engine-programmer | `Sim/Nav/SidewalkGraph.cs`, `Game/World/TownNavMesh.cs`, `Town.cs` | W2-09 | graph tests (every node reachable); cops reach the pier **[James]** | ai-programmer |
| M1-12 | Combat: fists (combo, KO, LOS), one hit registry for everyone, pistol falloff, cop damage, damage direction pips, no kill markers, hotbar 1-4 with locked slots | gameplay-programmer | `Sim/Combat/*`, `Game/Combat/*` | W2-09 | NaN-free hit maths tests; feel unchanged for pistol **[James]** | qa-tester |
| M1-13 | Day flow: 24 h clock 900 s/day, 06:00 reset, sleep, pass out, Lights Out, caught/busted outcomes (GAME_PLAN 7.5), time skips never rewind | gameplay-programmer | `Sim/Story/DayFlow.cs`, `Sim/Story/Caught.cs` | M1-03 | caught test: floor $50, pistol kept, clean untouched; clock monotonic | economy-designer |
| M1-14 | EscapeLab prototype: headless escape sim + a throwaway scene to feel ★1-3 hiding | prototyper | `tests/Snow.Sim.Runner/EscapeLab.cs`, `Assets/SNOW/Prototypes/EscapeLab/*` | M1-08 | report with tuned T(W) and modifiers handed to systems-designer **[James]** | systems-designer |
| M1-15 | Save/load: calm gate, 3 slots + 2 autosaves, autosave triggers, RNG state, settings.json, corrupt/backup recovery, size and path rules | engine-programmer | `Sim/Save/*`, `Game/Save/SaveStore.cs` | W2-11, M1-13 | fuzz/corrupt tests; migration fixture; mid-chase save refused | security-engineer |
| M1-16 | UI models: Phone, Sale panel, Menus, FocusStack, CursorPolicy, SaveGate, HudSnapshot | ui-programmer | `Sim/UI/*`, `Game/UI/*Presenter.cs` | W2-09 | state-machine tests (Esc closes phone before pause; unread derived) | ux-designer |
| M1-17 | UI Toolkit views: HUD, cop eyes, stars/Known, phone 5 apps, sale panel, menus, settings, captions; PanelSettings, USS tokens, fonts, Painter2D icons; HudOwner toggle (F9) | unity-ui-specialist | `Assets/SNOW/UI/**`, `Resources/UI/*`, `Game/UI/Views/*`, `SnowGame.Hud.cs` (shrinks to dev panel hand-off) | M1-16 | 0 B GC per frame, HUD < 1 ms; 1080p/1440p/4K layouts **[James]** | accessibility-specialist |
| M1-18 | Input + settings: rebinding UI data, invert Y, hold/toggle, sensitivity, FOV, shake/bob, reduce flashing | unity-specialist | `Assets/SNOW/Input/Snow.inputactions`, `SnowInput.cs`, `Game/Settings/*` | W2-10, M1-16 | rebinding survives restart; every action rebindable **[James]** | accessibility-specialist |
| M1-19 | Audio: code-synth music stems + state machine, code mixer (8 buses, limiter; replaces the AudioMixer asset) + ducking, 58 SFX events, 3D siren, ambience beds | sound-designer | `Sfx.cs`, `Game/Audio/*`, `Assets/SNOW/Audio/SnowMixer.mixer` | W2-09 | every SFX id plays; music transitions on beat **[James]** | audio-director |
| M1-20 | Art: product bands/tabs, FP_Fists, motel Room 7 interior, Lefty's door/counter, Dex/Jo/Brenda/Walt/Lefty/Pike looks, cop look fix, 3 outfits, prop tri caps | technical-artist (code), art-director (review) | `Person.cs`, `SnowArt.cs`, `Shapes.cs`, `Editor/SnowArtImport.cs`, `Assets/SNOW/Art/**` | W2-09 | looks match art bible v1.1; tri caps pass the import check **[James]** | art-director |
| M1-21 | Mood + night: post volumes by stars, enable post-processing data, warm dim, siren materials + pooled light, night readability | unity-shader-specialist | `Game/Fx/MoodDirector.cs`, `Assets/SNOW/Rendering/**`, URP/quality assets (via lead) | W2-09 | no snaps; reduce-flashing works **[James]** | technical-artist |
| M1-22 | Street event director + 5 M1 events | live-ops-designer | `Sim/Events/*` | M1-06, M1-08 | runner: no 120 s gap without a beat in 95% of minutes | analytics-engineer |
| M1-23 | Dev panel + DevCommands (F1): stars, cash, skipto beats, spawn buyer type, toggle raids | tools-programmer | `Sim/Dev/*`, `Game/Debug/*`, `Editor/SnowDevMenu.cs`, `Editor/SnowSetup.cs` | W2-09 | every M1 beat reachable by command; panel stripped from release builds | qa-tester |
| M1-24 | Balance runner + logs: 1,000-run greedy/cautious bots, gates G1-G13 (GAME_PLAN 7.3), JSONL logs | analytics-engineer | `tests/Snow.Sim.Runner/*` (except EscapeLab), `Sim/Dev/BalanceLog.cs` | M1-02..M1-13 | all gates green, report in `docs/studio/wave3/balance.md` | economy-designer |
| M1-25 | Release: `GameVersion.cs` 0.1.0, CHANGELOG, build script, Windows build | release-manager (version, changelog), devops-engineer (build script) | `Sim/GameVersion.cs`, `CHANGELOG.md`; `tools/build.cmd` | all | build produced **[James]** | qa-lead |
| M1-26 | Performance pass: GC per frame, HUD time, draw calls, cop count 9 + 16 peds | performance-analyst | none (reports only) | M1-10, M1-17 | report; fixes routed to owners **[James]** | technical-director |
| M1-27 | Full playthrough sign-off: new player to Stage 2 gate, every M1 bug closed | qa-lead | `docs/studio/wave3/QA_SIGNOFF.md` | all | 3 clean runs, 30-45 min **[James]** | producer |

**Critical path:** W2-01 → W2-03 → W2-04 → W2-05/07 → W2-09 → M1-02 → M1-03 → M1-04 → M1-24 → M1-27. Police (M1-08 → M1-09 → M1-10) runs in parallel and is the biggest risk; EscapeLab (M1-14) must land before M1-09 is tuned.

**Must not slip into M1:** raids on, Marco in 3D, Rock/Fishscale, stretch station, garage, ★4-5, cars, crew, Linear colour, gamepad, extra live-ops events.

---

## M2 — The Corner (short list)
- Linear colour switch + retune (technical-artist, art-director) **[James]**
- Marco at the pier, Rock + Fishscale (names per James), Snowcap Gold foil, stretch station (gameplay-programmer)
- 5 more regulars, referrals by name, favours, side jobs, snitch stings (gameplay-programmer, writer)
- Dex's S2 choice (keep his cut vs go direct) + Bond read (narrative-director, writer)
- Garage stash + rent; Vince's office scene (level-designer, world-builder)
- ★4-5, BTU flanks, helicopter (ai-programmer) **[James]**
- Living-town rules: shift change, pie break, soda trucks, gossip (systems-designer)
- More street events (live-ops-designer); gamepad (unity-specialist) **[James]**

## M3 — Crew
- Hire/assign dealers, resupply, cut %, loyalty, arrests and poaching (gameplay, ai)
- Cars: drive, car swap escape, roadblocks (gameplay, ai) **[James]**
- Low Tide Club rivals; Dex as first crew member (narrative, writer)

## M4 — Warehouse
- Warehouse property, packers + guards, payroll (gameplay)
- **Raids back on** (already ported/fixed in Sim), relocation (ai) **[James]**
- Laundromat and car wash fronts; Dex boat beat (economy, writer)

## M5 — Factory
- Glacier production lines with abstract stations, timers and upgrade minigames only (gameplay, game-designer)
- Drivers and shipments; Polar Pop syndicate (ai, world-builder)
- Casino floor (in-game cash, shown odds) (gameplay, economy)
- Dex late choice and endings (narrative; tone per James) **[James]**
- Full night/neon look (technical-artist) **[James]**

## M6 — Kingpin
- Multiple sites, casino stake, penthouse, politics (gameplay, economy)
- Endings, credits, 1.0 release (release-manager, qa-lead) **[James]**
