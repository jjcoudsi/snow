# qa-lead — Wave 1

**Summary**
- M1 is done only when James can play the whole VISION "done when" sentence in one session, save, quit, reload and finish it, with 0 Critical and 0 High bugs open and the section 3 polish bar checked line by line.
- Rules and math move into `Assets/SNOW/Scripts/Sim/` (plain C#), so they get unit tests plus a seeded 1,000-run headless simulation. Feel, visuals, frame rate and the HUD still need James in Unity with a 15-minute checklist (`docs/PLAYTEST_M1.md`).
- Wave 2 splits `SnowGame` into modules. The 24 regression rules below list what must still work afterwards. Nothing in this plan has been run yet: every Unity item still needs a Unity test.

## 1. Severity definitions

| Severity | Meaning | Gate | SNOW examples |
|---|---|---|---|
| **Critical** | Crash, red Console error in Play, save lost or corrupted, progress blocked, or the core loop can't be finished | Blocks any hand-off to James | Load restores $0 and an empty bag. The player is broke with no product and no way to get any (softlock). Dex never hands over the first bag. Stars stay at 1+ forever after an escape. Null-ref spam when the phone opens. |
| **High** | A major M1 feature is broken but the game still plays | Blocks M1 sign-off | The pistol can be bought before it unlocks, or never. A trusted customer's trust never rises. A raid squad never shoots back (VISION confirmed-bug list). Killing the whole raid squad still seizes the product. "Known" awareness never fades. Cops get stuck on corners and can't chase. |
| **Medium** | Degraded, but there's a workaround | Fix when there's capacity. More than 5 open blocks M1. | The compass points at a finished job. A haggle price shows wrong for one frame. Cops can see you through a thin prop. The cop shirt is `#3b4f84` when it should be `#2d3e6b`. |
| **Low** | Cosmetic, a typo, no effect on gameplay | Advisory | The README still says Unity 6.3. A text wraps badly. A sign is mirrored. |

Bug format: `ID | Severity | File:line | Steps | Impact | Suggested fix`.

## 2. M1 pass/fail gate

M1 **passes** only if every row below is PASS. One FAIL means M1 is not done.

**A. The "done when" path.** James plays one fresh run in Unity:

| # | Step | Pass means |
|---|---|---|
| A1 | Start a new game | Can move within 60 s of pressing Start. Fists only, $200, motel room. |
| A2 | Meet Dex | Dex talks (text or short conversation) and fronts the first bag. |
| A3 | Sell the first bag | At least 1 street sale (offer or haggle), cash goes up, the Dex debt shows. |
| A4 | Two products | Both M1 products can be bought or held and sold, each with its own price. |
| A5 | Build trust with a regular | One of the 3 trusted customers gains trust from an on-time, as-asked delivery, and the HUD shows it. |
| A6 | Get chased | A suspicious act gives 1 star. A punch gives 2. Pulling the pistol on police gives 3. Each star level has a visible, audible cause. |
| A7 | Hide and lose the stars | Breaking line of sight leads cops to the last-known position. Stars drop after hiding. |
| A8 | Recognized faster | While "known", cops notice from farther away and sooner (measured in the sim and checked by eye). It fades over time. |
| A9 | Buy a pistol | Only after the unlock condition is met. Fists stay available. |
| A10 | Save, quit, reload, continue | Quit to desktop (not just stop Play). On reload, cash, both products, trust, Dex debt, pistol, stars and awareness, time and position all match. |

**B. Section 3 polish bar:**

| Bar | M1 measure | How it's checked |
|---|---|---|
| Something every 2 min | In the sim, the longest gap between "events" (text, order, haggle, cop contact, chase) is 120 s or less in at least 95% of runs. James never feels idle in a 15-minute session. | Sim + playtest |
| Feedback for every action | Every M1 verb (buy, sell, haggle, punch, shoot, reload, hide, save, buy pistol) has a sound, an animation and a visual. Checklist tick per verb. | Playtest |
| 60 fps at 1080p on a GTX 1660 | Profiler during the A6 chase with all cops active: average 60+ fps, 1% low 45+ fps. Triangle counts within the art bible budgets. | Unity Profiler |
| No wall of text | Each mechanic is taught in 2 lines or less. James learns haggle, stars and hiding without reading docs. | Playtest |
| Save/load everywhere | Round-trip equality test for every save field. In-game, save during a chase and during a sale. | Sim + playtest |
| One game | Art bible colors, no primitive placeholders in the new HUD. | Screenshot review |

**C. Counts:** 0 Critical, 0 High, at most 5 Medium open. Console has 0 red errors after 15 minutes of play.

## 3. Automated (no Unity) vs needs James

| Area | Automated: `Sim/` unit tests (NUnit, run with `dotnet test`) | Needs James in Unity |
|---|---|---|
| Economy | Spending and earning never go below $0. Dex front/debt math. Price × product × haggle bounds. | Prices feel fair |
| Products (2) | Each has its own price, demand and heat. Unknown product id is rejected. | Product looks different in hand and in the HUD |
| Customers | Street: accept, refuse, haggle range. Trusted: trust goes up on time and as asked, down when late, clamped 0-100. | Customer reads clearly |
| Stars 1-3 | Trigger table: seen dealing gives 1, punch gives 2, gun on police gives 3. Stars never drop while seen. Escape timer and last-known position. Max 3 in M1. | Cops are fair: who sees you, and why |
| Awareness | "Known" multiplies detection range and speed. It decays to 0 within the set time. Bribe or new look clears it. | Feels noticeable |
| Pistol unlock | Can't buy before the condition, can buy after. Fists always available. | Feel matches the current pistol |
| Save | Serialize, then deserialize, gives equal state for every field. Version field present. Corrupt file falls back without a crash. | Save file on disk, quit and reload |
| Softlock | From any state, money can still be earned. | — |

**1,000-run simulation** (seeded, headless, scripted bot that buys, sells, gets chased and saves at random). Every run must hold:
- No exception.
- Cash ≥ 0.
- Stars in 0..3.
- Trust in 0..100.
- Save round-trip equal at 3 random points.
- No softlock.

The run reports aggregates: median time to first sale (target under 3 min), time to pistol unlock (target 30-45 min, to match the stage 1 to 2 pacing), event-gap 95th percentile, and how often a chase ends in escape vs caught. Fail the build if any invariant breaks in any run.

**Shift-left:** no M1 Logic story is Done without its `Sim/` test. Integration, UI and Feel stories need James's checklist tick and a screenshot in `docs/studio/evidence/`.

## 4. Regression rules for the Wave 2 refactor

Each refactor PR must keep these working. A break is High unless the behavior is replaced on purpose by M1 (marked **→M1**).

| # | Current behavior | Where it lives now |
|---|---|---|
| R1 | Pressing Play in any scene spawns SNOW (`AutoStart`) | SnowGame.cs:54 |
| R2 | Title → Enter/Space → Play. Time scale is 0 outside Play. | SnowGame.cs:84, 420-427 |
| R3 | P/Esc pause and resume. M mutes. | SnowGame.cs:440-455 |
| R4 | The click that locks the cursor or refocuses the window never fires or punches | SnowGame.cs:432-450, Play.cs:424 |
| R5 | Momentum movement, sprint/crouch/jump, sprint FOV, head bob, footsteps | Play.cs:160-204 |
| R6 | Pistol: semi-auto with buffer, spread/bloom, ADS FOV with sensitivity scaling, recoil recovery, reload cancel/grant at 70% | Play.cs:133-258 |
| R7 | Headshot is 2× damage. Hit and kill markers. Cop flinch and tumble ragdoll. | Play.cs:441-454, Feel.cs:110-127 |
| R8 | Fists: punch reach 2 m, the cone check works, punching makes you wanted | Play.cs:477-487 |
| R9 | Phone: Tab, Q/E apps, Up/Down/Enter sets the job, compass and marker follow it | Play.cs:114-126, SnowGame.cs:383 |
| R10 | Interaction prompt picks the nearest spot in view within reach | SnowGame.cs:215-231 |
| R11 | Cops only see within range, FOV and line of sight | Play.cs:564-571 |
| R12 | Suspicion builds near cops with product, leads to stop-and-search, search can find or miss | Play.cs:330-355, 644-660 |
| R13 | Shooting near cops makes you hostile. Backup spawns 28-50 m away. | Play.cs:456, 357-368 |
| R14 | Out of sight for `loseSecs` means you lost them (**→M1**: becomes star decay plus awareness) | Play.cs:319-329 |
| R15 | Blackout loses some cash and the bag, wakes you at the motel, doesn't end the run | Play.cs:678-687 |
| R16 | Same seed gives the same run (`System.Random(C.seed)`) | SnowGame.cs:115 |
| R17 | Art loads from `Resources/Art` and falls back to primitives if missing. Sign text is depth-tested. | SnowArt.cs:38, Shapes.cs:207 |
| R18 | Stopping Play on script reload | commit 557ae66 |
| R19 | Dex, Marco, Pike, Tess and the 8 customers keep their looks | SnowGame.cs:46-51, 142-158 |
| R20 | `Spend` uses dirty cash first, then clean. `SpendClean` uses clean cash only. Both stay until the economy owner replaces them. | SnowGame.cs:208-209 |
| R21 | Notes queue (3 max) and texts (20 max) with the unread count | SnowGame.cs:189-197 |
| R22 | 0 compile warnings, 0 red Console errors on first import | build |
| R23 | Every tuning value stays in config (no magic numbers moved into modules) | SnowConfig.cs |
| R24 | `.meta` files for every new script and asset are committed | git |

Planned removals (not regressions): the 7-day debt timer, the 3-strike game over, starting with the pistol and $400.

**Known bugs to confirm** (from VISION, not yet reproduced):

| ID | Severity | File:line | Steps | Impact | Suggested fix |
|---|---|---|---|---|---|
| QA-1 | High (M4) | Play.cs:579 | Shoot a raid cop | `GoHostile` skips `raid` mode, so the squad never returns fire | Include raid cops |
| QA-2 | High (M4) | Play.cs:311-312 | Kill all 3 raid cops | `arrived` stays true, the product is still seized and a strike is added | Resolve as "fended off" when the squad is all down |
| QA-3 | High (M1) | Play.cs:612-619 | Get chased around a building corner | Cops slide along axes with no pathfinding, so they get stuck and the chase dies | NavMesh (gameplay-programmer) |

## 5. Outline of `docs/PLAYTEST_M1.md` (15-minute checklist)

1. **Open in Unity, Play once, check the Console for red errors.** Any red means stop and report it (Critical).
2. New game: time from Start to control. Fists, $200. (A1)
3. Meet Dex, get the first bag. (A2)
4. Sell to 2 street customers, haggle once, get refused once. (A3, A4)
5. Do one trusted-customer delivery on time, and check that trust rises. (A5)
6. Deal near a cop to get 1 star. Punch someone to get 2. (A6)
7. Break line of sight, hide, watch the stars drop. (A7)
8. Walk past a cop while "known": are you noticed sooner? (A8)
9. Buy the pistol, fire 12 shots, reload, ADS. Does it feel the same as now? (A9, R6)
10. Pull the gun on police to get 3 stars, then escape. (A6)
11. Save, **quit Unity fully**, reopen, load, continue. Compare against a note of cash, trust, debt and stars. (A10)
12. Every verb had a sound, an animation and a visual (tick list).
13. Stats overlay: fps during the 3-star chase.
14. Write 3 bugs or annoyances in the ID/Severity format. Rate the fun from 1 to 5.
15. **Commit, including all new `.meta` files** (`git status` shows no stray `.meta`). Never commit a script without its `.meta`.

## Open questions
1. Does James have a GTX 1660-class PC for the fps gate, or should a stated proxy (for example 90+ fps on his dev PC) count?
2. What exactly unlocks the pistol (cash, Dex debt paid, or a trust level)? The A9 test needs a fixed rule.
3. Which 3 of the 8 customers are trusted in M1? Tests need fixed ids.

## Depends on
- **lead-programmer / technical-director:** the `Sim/` boundary and a test assembly (`dotnet test` or Unity Test Framework EditMode).
- **game-designer / economy-designer:** star triggers, awareness numbers, the 2 products, the pistol unlock, and the event-gap definition.
- **gameplay-programmer:** NavMesh (QA-3) and the save schema.
- **ui-programmer / ux:** the new HUD, for screenshot evidence.
- **producer:** where playtest evidence lives.
