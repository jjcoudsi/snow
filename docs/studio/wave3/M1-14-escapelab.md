<!-- PROTOTYPE - NOT FOR PRODUCTION -->
<!-- Question: how long does going from 1-3 stars to 0 take under GAME_PLAN 9.3, and which modifiers matter? -->
<!-- Date: 2026-12-08 -->
# M1-14 EscapeLab: headless escape simulator (prototyper)

**For:** systems-designer (police.json `escape`), ai-programmer (M1-09 Escape, M1-10 brains). **Status:** part 1 (headless) done. **Part 2, the throwaway Unity scene (`Assets/SNOW/Prototypes/EscapeLab/`), is deferred:** James has the editor open and this task writes no scenes. The fairness, readability and capture-rate questions need that scene and human testers.

## What was built
- `tests/Snow.Sim.Runner/EscapeLab.cs` (throwaway). `Program.cs` gets one line: `escapelab` runs it, no args still prints `runner ok`.
- Run it with: `dotnet run -c Release --project tests/Snow.Sim.Runner -- escapelab [--runs N] [--seed S] [--t 10,18,28] [--quick]`. 1,000 runs per cell take ~95 s. A copy of the tables goes to `%TEMP%/snow-escapelab/escapelab.md`.
- **Town:** a greybox of Bayview's grid (Town.RX/RZ road centres, buildings inset 6 m), with 3 alleys (2.5 m gaps) and 3 door-hide interiors. There are 110 sidewalk-graph nodes (mid-block nodes every 11.5 / 13.3 m). Line of sight is a 2D segment test against the building rectangles.
- **Sight:** the committed M1 test, `PoliceRules.ForM1(...).Awareness.UpdateSight` (20 m, ±55°, 3 m near radius, crouch ×0.7, Known ×(1+0.6K)). Stars drop through `WantedSystem.DropStar`. Nothing in Sim/ or the data was changed. All numbers are read from the live `police.json`.
- **Escape rules** are copied from GAME_PLAN 9.3 because M1-09 doesn't exist yet:
  - 0.5 s lost-sight grace (the LKP follows the player during it), then Searching with the ghost at the LKP;
  - search radius 15+10W;
  - `E += dt·clamp(Πm, 0.25, 3)`, and E only grows while Searching;
  - a re-sight (0.5 s, or instantly within 8 m) halves E and restarts the chase;
  - one star drops at a time, and extra responders are released.
- **Cops:** responders 2/4/6 plus 3 patrols. Hunters run (5.6 m/s) to the live LKP while they perceive you. In Searching they run to the LKP, look around for 2 s (four 90° turns), then sweep random nodes inside the radius at 4.5 m/s. A patrol cop who sees you joins the hunt. A tackle needs 1.6 s within 1.9 m. **Cops never shoot** (as in the Wave 1 spec).
- **Player bots** know where every cop is, which makes them optimistic. Each run starts seen by a cop 11-19 m away, and every bot sprints (7.8 m/s) to break line of sight. Once the cops are Searching, each bot does one thing:

| Bot | What it does |
|---|---|
| `open` | stands where it broke line of sight |
| `open_crouch` | the same, crouched |
| `run_far` | goes to a street node beyond radius+8 m, then stands |
| `alley_crouch` | crouches mid-alley |
| `indoors` | door-hides in the nearest interior |
| `keep_sprinting` | never stops running |

  While they move, bots walk, or sprint if a hunter is within 25 m.

## 1. T(W): seconds from the chase start to 0 stars (1,000 runs per row, plan values T = 10/18/28)
| policy | W | escaped | p10 | p25 | p50 | p75 | p90 | no-cop arithmetic | p50 from first search | re-sights/run |
|---|---|---|---|---|---|---|---|---|---|---|
| open | 1/2/3 | **0%** (100% timeout at 300 s) | - | - | - | - | - | 10 / 28 / 56 | - | ~66 |
| open_crouch | 1/2/3 | **0%** (100% timeout) | - | - | - | - | - | 8.3 / 23.3 / 46.7 | - | ~32 |
| run_far | 1 | 100% | 12.0 | 12.1 | 12.8 | 16.6 | 22.2 | 6.7 | 8.6 | 0.12 |
| run_far | 2 | 100% | 24.8 | 26.0 | 31.7 | 37.3 | 42.7 | 18.7 | 21.8 | 0.32 |
| run_far | 3 | 100% | 45.2 | 51.1 | 57.1 | 64.8 | 74.3 | 37.3 | 42.6 | 0.74 |
| alley_crouch | 1 | 100% | 11.9 | 12.1 | 14.3 | 17.2 | 24.3 | 6.4 | 8.6 | 0.25 |
| alley_crouch | 2 | 100% | 23.5 | 26.5 | 33.4 | 39.5 | 47.7 | 17.9 | 22.3 | 0.57 |
| alley_crouch | 3 | 100% | 42.4 | 48.0 | 55.2 | 68.7 | 84.7 | 35.9 | 45.4 | 1.04 |
| indoors | 1 | 100% | 12.0 | 12.3 | 14.3 | 17.1 | 24.7 | 6.3 | 8.6 | 0.24 |
| indoors | 2 | 100% | 23.5 | 25.5 | 30.8 | 36.9 | 43.7 | 17.5 | 21.4 | 0.38 |
| indoors | 3 | 100% | 40.4 | 45.6 | 51.1 | 58.8 | 71.7 | 35.0 | 39.6 | 0.60 |
| keep_sprinting | 1 | 100% | 14.1 | 14.2 | 15.2 | 18.7 | 24.1 | 9.5 | 10.7 | 0.13 |
| keep_sprinting | 2 | 100% | 31.8 | 32.6 | 36.6 | 42.9 | 47.0 | 26.7 | 28.4 | 0.27 |
| keep_sprinting | 3 | 100% | 59.7 | 63.1 | 69.9 | 73.7 | 79.0 | 53.3 | 56.2 | 0.34 |

At ★3 the median time before the first Searching is 9-11 s, and 4 s at ★1. Arrests were 0% everywhere once the bot keeps moving while it flees: an unarmed cop at 5.6 m/s cannot catch a 7.8 m/s sprinter that has no stamina limit.

### Other experiments at ★3 (p50 in seconds, all escaped unless noted)
| change | run_far | alley_crouch | indoors | keep_sprinting |
|---|---|---|---|---|
| plan | 57.1 | 55.2 | 51.1 | 69.9 |
| beyond radius ×1 | **73.8** | 64.7 | 59.0 | **94.3** |
| door-hide ×1 | 57.1 | 55.2 | **59.5** | 69.9 |
| alley ×1 | 57.2 | 59.5 | 51.1 | 70.2 |
| crouched-still ×1 | 57.1 | 57.5 | 51.1 | 69.9 |
| sprinting ×1 (no penalty) | 56.5 | 54.6 | 50.7 | **53.9** |
| unseeing cop near ×1 | 57.1 | 55.2 | 51.1 | 69.9 |
| radius 15+5W | 55.8 | 52.8 | 48.9 | 68.8 |
| re-sight resets E to 0 | 57.5 | 56.3 | 51.3 | 70.0 |
| re-sight only pauses E | 56.2 | 53.6 | 51.0 | 69.3 (open: 218 s, 99.9%) |
| re-sight needs 1.0 s | 57.0 | 54.1 | 50.6 | 69.5 |
| **K = 0.9** (sight 31 m) | **128.9** (93.8%) | **89.4** | **75.4** | 76.8 |
| responders 2/3/4 | 54.1 | 52.0 | 47.4 | 65.4 |
| T 8/14/22 | 48.3 | 48.2 | 45.1 | 58.5 |
| T 7/12/20 | 44.6 | 44.9 | 42.3 | 53.7 |
| T 8/14/22 + door ×2.0 | 48.3 | 48.2 | 42.7 | 58.5 |
| T 12/20/35 | 65.4 | 61.9 | 56.7 | 80.4 |

## Findings
1. **Plan T 10/18/28 lands inside the Wave 1 pass band.** The median ★3→0 is 51-70 s for every habit that works (band: 30-90 s). The no-cop arithmetic is a floor: the real time adds 9-11 s of chase, plus travel, plus sweeps passing nearby.
2. **GAME_PLAN's "~23 s hidden indoors" is not reachable as written.** It assumes indoors *and* more than 45 m from the LKP (×2.4) and counts no chase. In practice the nearest door is usually inside the radius. Indoors measures 51 s from the chase start, or 40 s from the first search. "~56 s in the open" only holds *beyond the radius* (run_far: 57 s).
3. **Standing where you broke line of sight never escapes** (100% timeout, about 65 re-sights). Every cop goes to the LKP, and the instant 8 m re-sight halves E again and again. This is fair (the ghost shows the LKP), but the HUD/tutorial must say "get away from the ghost". The re-sight rule only matters for this habit; for the habits that work it changes ±1 s.
4. **Modifiers that matter:**
   - beyond-radius: +8 to +24 s if removed. It is the main lever.
   - sprinting ×0.7: +16 s for keep_sprinting. It does its job of rewarding hiding over running.
   - door-hide: +8 s if removed.
5. **Weak or inert modifiers:**
   - alley ×1.3 and crouch-still ×1.2 are worth 2-4 s each.
   - unseeing-cop-within-10 m ×0.5 did nothing: a cop that close almost always re-sights you first.
   - search radius per star and sweep speed: under 3 s.
6. **Known is the biggest single factor:** at K 0.9, run_far time more than doubles and 6% of runs time out.

## Recommended values (systems-designer)
- Keep `hideSec` 10/18/28 and the re-sight halving (`progressMul` 0.5, `seenSec` 0.5, `instantWithinM` 8). Fall back to **8/14/22** if playtests call ★3 slow (about −9 s at every percentile).
- Raise `in_alley` to **1.5** and `crouched_still` to **1.3**, so alleys are a real choice (still under the ×3 cap).
- Keep `door_hide_unseen` at 1.6 and `sprinting` at 0.7.
- Cut `unseeing_cop_near`, or keep it only for feel: it has no measurable effect.
- Rewrite the GAME_PLAN 9.3 example to "★3 indoors ≈ 50 s, beyond the radius ≈ 57 s, from the chase start". Set the M1-09 acceptance targets to these sim medians ±15%.
- Check that the Known multipliers apply during an active escape (K 0.9 doubles the time). If not intended, apply the sight ×(1+0.6K) only while W = 0.

## Limits
- No shooting, no stamina, no civilians, no backup spawns. Cops move on the graph with no NavMesh, and the bots know where every cop is.
- Capture rates and the "fair 4/5" target need the Unity scene and human testers (part 2, deferred).
- The bots are not players: these are relative times, not first-try escape rates.
