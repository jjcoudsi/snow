# prototyper — Wave 1

**Summary**
1. Ten risky ideas, ranked by (chance it isn't fun or fair) × (how soon a milestone needs it). The top 4 are all M1. The biggest are **star escape feeling fair** and **street haggling staying quick**.
2. Each prototype is throwaway. Console sims go in `C:/Dev/snow/Tests/Prototypes/<Name>/` (outside `Assets`, net8). Unity sandboxes go in `Assets/SNOW/Prototypes/<Name>/` with their own asmdef and a scene left out of Build Settings. No prototype imports production code, and the code is deleted once its REPORT.md is written.
3. Two specs are ready for Wave 3: **EscapeLab** (2.5 days) and **HaggleBench** (1.5 days). Nothing here has run yet. Every result needs a Unity test or a human playtest.

## Ground rules for every prototype
- First line of every file: `// PROTOTYPE - NOT FOR PRODUCTION`, then `// Question:` and `// Date:`.
- Unity sandboxes get `Assets/SNOW/Prototypes/Snow.Prototypes.asmdef`, which references only the Input System. They copy values out of `SnowConfig.cs` and never reference `SnowGame`.
- Results go in `REPORT.md` next to the code (hypothesis, result, PROCEED/PIVOT/KILL). It is copied to `docs/studio/prototypes/<name>.md` before the code folder is deleted.
- Testers: James plus at least 2 people who haven't seen the design docs. Watch them in silence. Confusion counts as data.
- Facts from the code: player sprint 7.8 m/s, cop run 5.6 m/s, so you always outrun cops on foot. Cop sight is 20 m in a 110° cone (`CopSees`, Play.cs:564). There are no civilians, no interiors and no NavMesh today. `com.unity.ai.navigation` is not in `Packages/manifest.json`, so the sandbox has to use the built-in `NavMeshBuilder` (needs Unity test).

## Ranked risk list

| # | Idea | Question to answer | Prototype (type, where) | Time box | Success criteria | Needs answer by |
|---|---|---|---|---|---|---|
| 1 | **Star escape feels fair** | Can a new player break line of sight (LOS), hide and drop from 3★ to 0 in a way that feels earned and never cheap? | **EscapeLab**: Unity sandbox `Assets/SNOW/Prototypes/EscapeLab/`, plus a 3 h console pass `Tests/Prototypes/EscapeMath/` | 2.5 d | See spec A | **M1**, before ai-programmer locks `CopBrain` |
| 2 | **Street haggling is fun, not tedious** | Do players keep haggling on the 20th street deal, read buyer types from their tells, and finish a deal in under 15 s? | **HaggleBench**: console game plus bots, `Tests/Prototypes/HaggleBench/` | 1.5 d | See spec B | **M1**, before the haggle UI is built |
| 3 | **Per-cop awareness is readable** | With 3-6 cops around, can players tell which cop is filling suspicion, and why, from the pip and toast alone? | A variant scene inside EscapeLab (day 3), using the same cops | +1 d | 80% of testers name the right cop and the right cause in 10 staged stops. "Known" eye noticed by 4 of 5 testers without being told | **M1** (UX HUD spec) |
| 4 | **Fists-only start is fun** | Is a fistfight with a robber (60 hp, fist 40 DPS, 3-hit combo) satisfying, and does it end in under 6 s? | Unity sandbox `Assets/SNOW/Prototypes/FistLab/`: a flat yard, 1 robber capsule that grabs and runs, copied punch feel | 1 d | Median fight 3-6 s. Testers rate punch feel ≥ 4/5. Fewer than 1 in 5 fights end with the robber escaping a player who chases | **M1** |
| 5 | **Cops path in the code-built town** | Can a runtime NavMesh bake over `Town.cs` geometry let cops reach the last known position without sticking on corners? | Spike, Unity sandbox `Assets/SNOW/Prototypes/NavSpike/`. Copies `Town.cs` into the prototype namespace | 4 h | Bake under 2 s at load. 200 random cop trips with 0 stuck for more than 3 s. Needs Unity test | **M1** (escape depends on it) |
| 6 | **Stage 1→2 pacing (30-45 min)** | Do the M1 prices, trust and haggle odds get a sensible player to the Corner in 30-45 min, with no faster exploit? | Console sim `Tests/Prototypes/PaceSim/`: scripted day loop with 3 player policies | 1 d | Median 30-45 min. The greedy policy is at most 25% faster. 0 soft-locks (cash < next bag, with no way back) in 1,000 runs | **M1** |
| 7 | **Crowds to hide in** | Do 25-40 chunky civilians make crowd hiding readable, and does it hold 60 fps on a 1660? | Unity sandbox `Assets/SNOW/Prototypes/CrowdLab/`: a boardwalk strip, civilians from `Person.Make` copies, the 1.25× hide modifier | 1.5 d | Testers use crowds unprompted in 1 of 3 escapes. 60 fps at 1080p with 40 civilians and 6 cops (needs a 1660 test) | **M2** |
| 8 | **Driving feel in a code-built town** | Does a WheelCollider or arcade car feel good on Bayview's 46×40 m blocks and narrow roads, and is a chase on foot vs car fair? | Unity sandbox `Assets/SNOW/Prototypes/DriveLab/`: copied town grid, 1 car, 2 cop cars | 2 d | Clean 90° turns at 15 m/s on the first try in 8 of 10 attempts. Testers rate handling ≥ 4/5 | **M3** |
| 9 | **Raid defense + burn-and-relocate** | Is a 3:00 loading window under pressure tense rather than a chore, and is "fight then flee" worth more than "clear out early"? | First a paper/console pass `Tests/Prototypes/RaidPaper/` (rules.md plus a sim of crates against vehicle capacity), then a Unity greybox in M4 | 0.5 d paper + 2 d Unity | Players save 50-80% of stock on average. The best choice changes with the heat level, so no option always wins | **M4** |
| 10 | **Casino doesn't break the economy** | Can capped tables keep the casino fun without letting players launder or print money? | Console Monte Carlo `Tests/Prototypes/CasinoSim/` | 0.5 d | Expected value ≤ -2% per game. 1M rounds at the table cap never beat the factory's hourly income | **M5** |

Not prototyped: Dex's opening (narrative scripting, low design risk), save/load (engineering, covered by tests), and "see the empire" (art scope, M4+).

---

## Spec A — EscapeLab (M1, rank 1, plus rank 3 on day 3)

**Hypothesis.** If a player with 1-3★ breaks LOS and hides, they will say the escape felt fair, and they will explain every re-sighting correctly. Measured by a mean fairness rating of 4/5 or higher, and 80% or more of re-sightings explained correctly.

**Riskiest assumption.** Players can see the search: where the cops think they are, and how close they are to losing them. If not, every capture feels random.

### Part 1: EscapeMath console pass (3 h, `Tests/Prototypes/EscapeMath/`)
- net8 console app. Copies the hide-progress formula from systems-designer §3: `E += dt·min(3, Πm)`, `T(W)` per star.
- Runs bot policies 1,000 times each on an abstract grid where a cop re-sights you with probability p per second by distance: *stand in open*, *run far*, *hide indoors*, *alley crouch*.
- **Variant A** (systems-designer): T = 10/18/28 s, re-sight resets to 0, stars step down one at a time.
- **Variant B** (game-designer): T = 12/20/35 s, re-sight resets to 50%.
- **Pass:** from 3★, *hide indoors* reaches 0 in 20-40 s and *stand in open* takes 50-120 s. No policy is stuck longer than 4·T. Bring the table of time-to-0 by policy for both variants.

### Part 2: Unity sandbox (2 d build, 0.5 d test)
**Scene `EscapeLab.unity`** (not in Build Settings):
- A greybox of 3×3 blocks at Bayview's real size (46×40 m centres, from `Town.RX/RZ`) with roads and sidewalks.
- 2 alley volumes (2.5 m wide), 1 interior with a door (laundromat stand-in), 1 wardrobe box (clothes change).
- Spawn: 1 police door at a corner.

**Player:** CharacterController FPS with walk 4.6, sprint 7.8, crouch 2.4 m/s (copied values). No weapons.

**Cops:** 2/4/6 capsules for 1/2/3★, on NavMeshAgents (runtime bake). Each cop has:
- a sight cone: 20 m, ±55°, raycast LOS against the world layer only;
- a floating pip (empty → ? → !);
- a state machine: Patrol, Chase, GoToLKP, Sweep (random nodes within `15+10·W` m), Arrest (1.6 s within 1.9 m).
- Cops never shoot in this sandbox. Capture means arrest.

**HUD (IMGUI is fine):**
- stars;
- a toast with the reason for each star;
- a ghost marker at the last known position (LKP);
- a hide-progress ring around the stars (toggle **R**: shown/hidden);
- the "known" eye with a draining ring;
- a minimap toggle **M** (off by default, used to test whether players *need* one).

**Debug keys:**
- F1/F2/F3 start a chase at 1/2/3★ from the nearest cop at 15 m.
- F5 switches variant A/B.
- F6 switches re-sight reset 0/50%.
- F9 shows all cones (dev view, never shown to testers).

**Telemetry:** one CSV row per run to `Application.persistentDataPath/escapelab.csv` with:
- variant, start W, outcome (escaped/arrested);
- time to 0, number of re-sightings;
- for each re-sighting: cop id, distance, and whether you were in its cone or within 8 m;
- the hide spot used, distance from LKP at escape, and whether the clothes change was used.

**Day 3, rank-3 variant (readability):** 10 staged stops. Debug keys put visible product, running near cops and "dealing in view" on the player, while 3-6 cops patrol and suspicion fills per cop. After each stop the tester says which cop noticed and why. Then turn K up to 0.9 and check whether the tester notices being recognised from farther away.

**Protocol:** 3 testers. Each does 12 runs: 2 variants × 3 star levels × 2. After each run ask two questions:
- "Fair? 1-5"
- "Why did they find you?" (only if they were re-sighted). Score the answer against the CSV.

**Success (PROCEED):**
- First-try escape rates: 1★ at least 85%, 2★ 60-80%, 3★ 40-65%.
- Median time from 3★ to 0 is 30-90 s.
- Mean fairness 4.0 or higher.
- At least 80% of re-sightings explained correctly.
- 0 sightings through walls in the logs.
- Testers use the interior or an alley without a hint in more than half of runs.

**PIVOT** if fairness is below 3.5, or explanations are right less than 60% of the time. Try the hide ring always shown, wider ghost markers, or slower re-sight (1 s).
**KILL** the "hide timer" approach if both variants fail, and test pure "out of LOS for N s" instead.

**Out of scope:** shooting, civilians, cars, save, art, sound beyond 2 placeholder cues (spotted, star dropped).
**Feeds:** ai-programmer (`CopBrain` states), systems-designer (T(W), modifiers), ux-designer (pip, ring, ghost marker), level-designer (hide spot spacing).

---

## Spec B — HaggleBench (M1, rank 2)

**Hypothesis.** If a street deal is read tell → pitch → at most 3 rounds, players will still choose to haggle (rather than auto-accept) on deal 20+. Measured by at least 60% of deals 15-25 including at least 1 counter, median deal length 3 inputs or fewer, and players naming a buyer type from its tell with at least 70% accuracy.

**Riskiest assumption.** The haggle has a real decision. If one ask ratio (for example "always 1.1×") is clearly best, players will optimise it away and the haggle turns into a click tax.

### Build (1 d, `Tests/Prototypes/HaggleBench/`, net8 console)
- **Buyers** are generated from game-designer's table: Buyer 60%, Haggler 20%, Robber 10%, Caller 10%. Each type has a 1-line text tell from a pool of 3 per type, so players can't memorise one line. 25% of tells are "noisy": they come from the wrong type's pool.
- **Odds:** systems-designer §6. `p_accept = 1/(1+exp(8·(r − r50)))`, r50 = 1.15. Counter at `P0·(0.85+0.2u)`. 2 counters max (variant 3), then the buyer walks. `p_rob` is rolled on approach, `p_call` on refuse. Street Cut P0 = $20 and Beach Powder P0 = $45 as placeholders (economy-designer replaces them).
- **Loop:** 30 deals per session. Each deal shows:
  - the tell;
  - the player's options: *ask 0.9× / 1.0× / 1.2× / 1.4× / custom*, *refuse buyer*, *talk down* (Caller only, $10);
  - the outcome;
  - a one-line running total (cash, packs, "calls" as a stand-in for ★).
- Time each input with a stopwatch. Real-time pressure is simulated with a 5 s countdown per input (variants 5 s, 8 s, off).
- **Variants** (startup flag): rounds 2 or 3; tells clean or noisy; counter shown as a number, or only as words ("Too rich for me").
- **Bots (the same binary with `--bots`):** 10,000 deals each for *always 1.0×*, *always 1.2×*, *read tell then 1.3× and accept counter*, and *oracle* (knows the true type). Output: expected $ per deal, calls per 100 deals, and robberies per 100 deals.

### Test (0.5 d)
5 testers, one 30-deal session each, plus 1 replay of the best variant. Log every input to `haggle_<tester>.csv`. Afterwards ask 3 questions:
- "Which deal was most fun?"
- "When did it feel like a chore?"
- "How did you spot robbers?"

### Success (PROCEED)
- **Bots:** the best fixed-ask policy earns at least 10% less per deal than *read tell* (so reading pays). The oracle earns at most 35% more than *read tell* (so tells are readable but not perfect). Calls stay under 8 per 100 deals for *read tell*.
- **Humans:** median 3 inputs or fewer and 12 s or less per deal. At least 60% of deals 15-25 include a counter. Tell → type accuracy at least 70% clean, at least 55% noisy. At least 3 of 5 testers name a "most fun" deal, and no more than 1 calls the haggle a chore before deal 20.

**PIVOT** if humans auto-accept after deal 10. Options: haggle only for Hagglers, and give Buyers a quick "price check" glance instead. Or add a reason to push, such as a mood meter.
**KILL** multi-round haggling if even 2 rounds feels like a chore. Fall back to a single read-and-price choice.

**Out of scope:** 3D, walk-up approach, animations. The Unity haggle UI is ux-designer's job, built after this verdict.
**Feeds:** systems-designer (r50, counters), economy-designer (P0), ux-designer (haggle UI rounds and words vs numbers), narrative/writer (tell lines).

---

## Open questions
1. Who are the two or more outside playtesters for Wave 3, or does James play alone? With one tester, the success thresholds above become guidance, not proof.
2. Should EscapeLab test variant A, variant B, or both? Testing both adds about 0.5 d, and systems-designer and game-designer disagree on T(W) and the re-sight reset.
3. Is adding `com.unity.ai.navigation` acceptable? Without it, the NavMesh spike and EscapeLab rely on the built-in runtime `NavMeshBuilder`, which needs a Unity test.

## Depends on
- **systems-designer** and **game-designer**: an agreed escape formula and haggle odds, or approval to test both.
- **economy-designer**: P0 for the 2 M1 products.
- **ux-designer**: rough pip, ring and ghost-marker mock-ups.
- **level-designer**: the hide-spot list.
- **lead-programmer / technical-director**: sign-off on the `Tests/Prototypes/` and `Assets/SNOW/Prototypes/` locations and the prototype asmdef.
- **ai-programmer**: owns turning the EscapeLab verdict into `CopBrain`.
