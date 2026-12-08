# ai-programmer — Wave 1

**Summary**
- All three suspected police bugs are confirmed. Raid cops never shoot back. Killing the whole squad still seizes product and adds a strike. Cops slide on walls and get stuck for good on corners. I also logged 8 more AI bugs; the worst is that cops always know exactly where you are, so you can't really escape.
- M1 police design: a pure-C# `PoliceBrain` state machine (Patrol, Notice, StopAndSearch, Chase, Engage, SearchLKP, Return) fed by a per-cop awareness meter, hearing events and a "Known" recognition timer, with star 1-3 responses that follow fixed fairness rules.
- Pathfinding: use a NavMesh (Unity AI Navigation package, baked at runtime after `Town.Build`) for movement, and a Sim-side sidewalk graph built from `town.nodes` for choosing where to go. M1 civilians walk that graph.

## Bug audit (`Assets/SNOW/Scripts/SnowGame.Play.cs` unless noted)

ID | Severity | File:line | Steps | Impact | Suggested fix
---|---|---|---|---|---
AI-01 **confirmed** | Critical | 579, 573, 318, 598 | Shoot a raid cop | `GoHostile` skips `mode=="raid"`. `AnyCopSees` and `closeCop` skip them too. The raid branch at 598 only moves the cop and has no fire logic. Raid squads walk on while you shoot them and never shoot back. | Raid cops become Engage on damage or on sight. Drop the `!= "raid"` filters and keep raid as a goal, not a mode (see design).
AI-02 **confirmed** | Critical | 311-312, 662-673 | Kill all 3 squad cops before `raid.at` | `arrived` only checks cops with `mode=="raid"`, and downed cops are skipped, so it stays true. `ResolveRaid` seizes the product and adds a strike, which can end the game (673). This breaks "fend them off". | Return an outcome enum `Seized/Clean/Repelled`. If no squad cop is alive and arrived, the result is Repelled: no seizure, no strike, stars go to 3, and the site is burned (M4).
AI-03 **confirmed** | High | 612-618, 596, 546 | Make a cop chase you around a building corner | Movement checks x and z separately. The fallback step uses `speed*dt` instead of `step`, so the cop can move up to 2x speed in one frame. `Sign(dv+0.001)` biases sliding toward +x/+z. In a concave corner both axes are blocked, so the cop stops for good: there is no stuck check or repath. A patrol cop only picks a new node when it arrives (596). The fallback `Pick(town.nodes)` (546) can pick a node across a building block. | Move cops along a NavMesh path. Add a stuck watchdog: if the cop moves less than 0.2 m in 1.5 s, repath, then teleport it to a node that is out of the player's view.
AI-04 | High | 597, 608 | Break line of sight while in search or wanted | Search and hostile cops steer to the player's live `pos` every frame. There is no last-known position (LKP). Escaping only works when cops get stuck on walls (AI-03). This goes against the vision's escape rule. | Pursuers move to the LKP. They update it only while they perceive you, or for 0.5 s after (a "scent" grace period).
AI-05 | High | 602, 321 | Stand 30 m behind a hostile cop that faces away | `sees` ignores the vision cone inside 25 m. `lostT` resets for any hostile cop within 40 m with a clear line, even if it faces away. You can't lose stars in the open, and the player can't tell why. | One perception query per cop (cone + range + awareness). The "hidden" timer uses only that query.
AI-06 | Medium | 339-341 | Reach suspicion 100 with the nearest patrol cop 120 m away | The searcher is the nearest patrol cop anywhere in town, with no range or line-of-sight check. It then homes in on you (AI-04). | The searcher must be the cop whose meter filled. Only it may stop you.
AI-07 | Medium | 579, 456-457 | Punch a cop behind a building, or fire with a cop 25 m away behind a wall | Every cop within 60 m turns hostile instantly with no line of sight. Any shot fired with a cop within 30 m means wanted, even through walls. | Use hearing events with a radius, a wall penalty and a 0.3-0.6 s reaction delay. Cops who hear go to Investigate, not Engage.
AI-08 | Medium | 311, `SnowGame.cs:412` | A raid cop gets stuck (AI-03) | `arrived` never becomes true, so the raid stays open until the day ends and blocks new raids (293). | Fixed by the stuck watchdog and the outcome enum. Also add a 90 s timeout that resolves with whoever arrived.
AI-09 | Low | 363-364 | Get wanted in the open | Backup spawns 28-50 m away with no line-of-sight check, and the player can see that far, so cops pop in on screen. | Spawn only at nodes out of the camera's view and more than 30 m away, or at the police door.
AI-10 | Low | 280 | Dex sells while a cop walks past behind a wall | The arrest roll uses distance only, with no line of sight, and also counts raid and hostile cops. | Use the same perception query (needs a cheap off-screen version).
AI-11 | Low | `SnowGame.cs:412` | End the day before `raid.at` | `raid=null` cancels the raid. | Design call. Moot once the 7-day loop goes.
AI-12 | Low | 551, `SnowGame.cs:148` | n/a | Cop shirt is `#3b4f84`; the art bible says `#2d3e6b`. | Read the color from a palette constant.

## M1 police design

### Architecture (Wave 2 `Sim/`, no UnityEngine)
```
Sim/Police/PoliceBrain.cs   Step(CopState s, in CopSenses senses, in WorldFacts w, float dt) -> CopIntent
Sim/Police/Awareness.cs     per-cop meter 0..1, fill/decay math
Sim/Police/Wanted.cs        stars 0-3, hidden timer, Known timer, LKP; Report(Crime), Tick(seenByAny, dt)
Sim/Police/Dispatch.cs      who responds and how many shoot (attack tokens); spawn requests
Sim/Nav/SidewalkGraph.cs    nodes+edges from town.nodes; patrol routes, search rings (pure A*)
```
The Unity adapter (`Police` module) runs raycasts and NavMesh queries, fills `CopSenses` (`canSee, dist, inFocalCone, heard[]`) and runs the returned `CopIntent` (`MoveTo(pos, speed)`, `Face`, `Aim`, `Fire`, `Bark(id)`, `Arrest`). Every number lives in a `PoliceTuning` data object. The brain can be unit-tested with fake senses.

### States
State | Enter when | Does | Leaves to
---|---|---|---|
Patrol | spawn / Return done | walks a sidewalk-graph loop at 1.8 m/s and looks around every 6-10 s | Notice (meter > 0.3), Investigate (heard)
Notice | meter 0.3-1 | stops, turns to face you, shows `?` over its head, bark "Hey…" | StopAndSearch (meter 1, 0 stars), Chase (crime seen), Patrol (meter drains)
Investigate | heard a sound | walks to the sound's position, looks around for 5 s | Notice / Chase / Return
StopAndSearch | meter full, 0 stars | walks up, says "Hold it", search starts within 2 m | the old `ResolveSearch`. Walk away more than 6 m or sprint off = **fleeing → 1 star**
Chase | 1-2 stars, perceives you | runs to the LKP, tackles you within 1.5 m (arrest) | SearchLKP (lost sight > 0.5 s)
Engage | 3 stars, perceives you | needs an attack token: aims 0.7 s (telegraph), then fires | Chase/SearchLKP
SearchLKP | lost you | goes to the LKP, then checks 3 nearby graph nodes and corners. Other cops take ring nodes 15-30 m out | Chase (sees you), Return (stars clear)
Return | stars 0 | walks to the nearest patrol node | Patrol
Down | hp ≤ 0 | — | —

### Senses (starting values, all tunable)
- **Sight:** focal cone ±35°, 24 m. Peripheral cone ±70°, 10 m. Anything within 2.5 m counts as seen. The eye ray goes from 1.6 m to the player's chest. Crouching cuts range by 30%.
- **Awareness meter** (per cop): fills at `base × suspicion × distanceFalloff`, where peripheral sight counts ×0.4. Suspicion weights: product visible 1.0, gun in hand 1.5, sprinting near the cop 0.3, dealing in view = instant full + crime. It drains at 0.25/s when you're unseen. Witnessing a crime (punch, shot, a deal) skips the meter.
- **Hearing:** gunshot 40 m, punch or fight 12 m, sprinting 5 m. Each wall in the line halves the radius. The cop reacts after 0.3-0.6 s.
- **Recognition ("Known"):** after you lose your stars, `Known` = 240 s, ticking only while you're in the open. While Known: sight range ×1.4, the meter fills ×2.5, and a cop in its focal cone within 12 m recognizes you instantly and gives 1 star. It clears with time, a new outfit (M2), or a bribe to Pike. The HUD shows it as a fading eye icon.

### Stars 1-3 (M1)
Stars | Trigger | Response | Hidden time to clear
---|---|---|---
1 | seen dealing, fleeing a search, caught with product | 2 nearest cops chase and tackle. No guns | 10 s
2 | punching anyone, hitting a cop | up to 4 cops, backup arrives on foot out of your view | 18 s
3 | gun drawn on or fired at police, officer down | armed Engage, 6 cops, 2 attack tokens, the nearest 2 intersections get held | 30 s
"Hidden" means no cop perceives you. The timer pauses (it does not reset) while a cop is within 8 m of you. When stars clear, Known starts and stars stop showing. **Arrest** (tackled at 1-2 stars, or downed): you lose carried product and 25% of dirty cash, wake 3 game-hours later, and Known is doubled. Never a game over (systems-designer sets the exact costs).

### Fairness and readability rules (non-negotiable)
1. Every cop that is building awareness shows a head icon: hollow `?` fills yellow, then turns to a red `!`, with a direction pip at the screen edge when it's off-screen.
2. Every change of state has a bark ("Stop!", "Lost him", "Check the alley").
3. No cop ever steers to a position it doesn't perceive. Search goes to the LKP only.
4. Before shooting a cop aims for 0.7 s, so warn the player with the voice line and a visible aim pose. The first shot after you are re-acquired always misses. At most 2 cops shoot at once.
5. No spawns in view. Backup comes from beyond 30 m out of view, or from the police door.
6. The HUD stars blink while you are seen and are steady while you are hidden. The player can always tell if they are winning the escape.

### Pathfinding recommendation
Option | Pros | Cons
---|---|---
NavMesh (`com.unity.ai.navigation`, `NavMeshSurface.BuildNavMesh()` at runtime after `Town.Build`) | handles props, cars, alleys and future interiors and warehouses. Built-in avoidance. Carving obstacles for cars in M3 | adds a package. Bake time on the procedural town needs a Unity test. Not testable in Sim
Waypoint graph on `town.nodes` (80 corner nodes, 5×4 grid) | Sim-testable, tiny, fine for straight sidewalks | no off-graph chasing, props block lines (AI-03 again), does not scale to M4 interiors

**Recommend both, split by job.** NavMesh owns movement: agent radius 0.35, height 2.0, step 0.3, with the agent driven by `NavMeshAgent` or by `CalculatePath` plus our own mover. The Sim `SidewalkGraph` (nodes plus axis-aligned edges between neighboring corners, with mid-block nodes added every ~12 m) owns *decisions*: patrol loops, search rings, civilian routes. These are testable and need no engine. `com.unity.modules.ai` is already in `Packages/manifest.json`, but the AI Navigation package is not. The tools-programmer adds it and the bake step.

### Civilians and street customers (M1 minimum)
- 14-20 pooled walkers on the SidewalkGraph at 1.3-1.6 m/s. They choose random edges, stop at shops, and despawn and respawn out of view 60 m+ away. Only walkers within 50 m get full animation. Budget: all AI under 2 ms/frame.
- Street customers are walkers with a `wants` flag. They show a can icon at 15 m, slow down, and can be approached. They walk away if a cop is within 12 m.
- Hearing a gunshot makes nearby walkers flee from the sound at 4 m/s for 8 s.
- **Witness (stretch for M1):** a walker who sees a deal or punch has a 25% chance to call it in after 4 s, shown as a phone icon over their head. The call sends 1 cop to Investigate the LKP. It does not add stars directly.

## Open questions
1. Do 1-2 star cops arrest by tackle (no guns until 3 stars)? I assume yes.
2. Does Known tick in real time or game time, and does sleeping clear it?
3. Do M1 raids exist at all (property is M4), or should we only patch AI-01/02/08?

## Depends on
game-designer and systems-designer (star triggers, arrest costs, Known duration), tools-programmer (AI Navigation package plus runtime bake), lead-programmer (the `Sim/` module split), ui-programmer (awareness icons, star blink, Known eye), audio (barks, gunshot events), level-designer (mid-block nodes, alleys to hide in).
