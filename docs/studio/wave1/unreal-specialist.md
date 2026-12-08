# unreal-specialist — Wave 1

**Summary**
- Both suspected raid bugs are **confirmed** from the code: raid squads never fight back (B1), and wiping out the whole squad still seizes product and adds a strike (B2).
- I found 10 more police and raid logic bugs. The worst are a raid that can never resolve because the squad gets stuck (B3), and patrol cops who keep you wanted forever without ever chasing you (B4).
- Role note: SNOW is Unity (C#), not Unreal. I worked as an engine-neutral, fresh-eyes logic reviewer. All findings come from reading the code only. Each one needs a Unity test.

## Confirmations

| Claim | Verdict | Evidence |
|---|---|---|
| `GoHostile` skips raid-mode cops, so raid squads never shoot | **Confirmed** | `SnowGame.Play.cs:579` filters `c.mode != "raid"`. Only `hostile` cops call `CopFire` (`:599-607`). `HurtCop` (`:491`) calls `GoHostile`, so shooting a raid cop makes you WANTED, but the cop you shot keeps walking to the bench. `AnyCopSees` (`:573`) and `closeCop` (`:318`) also ignore raid cops, so the squad is blind as well as passive. |
| Killing the whole squad still triggers `ResolveRaid` with a seizure and a strike | **Confirmed** | The `arrived` check (`:311`) only looks at cops whose `mode == "raid"`. Downed cops are skipped, so with 0 raid-mode cops alive, `arrived` stays `true` and `ResolveRaid()` (`:312`) runs at `raid.at`. `ResolveRaid` (`:662-674`) never checks whether anyone survived. It seizes the product, adds `strikes++`, and can end the game (`:673`). `raid.squad` keeps the dead `Cop` objects after `UpdateCops` removes them (`:591`), so `squad.Count` stays at 3 and the squad is never respawned. |

## Bugs

Line numbers are in `Assets/SNOW/Scripts/SnowGame.Play.cs` unless another file is named.

| ID | Severity | File:line | Steps | Impact | Suggested fix |
|---|---|---|---|---|---|
| B1 | High | :579 (also :573, :318) | 1. Get stash heat to 100 so a raid is announced. 2. At `raid.at`−0.5h, the squad leaves the station. 3. Shoot one squad cop. | WANTED turns on and backup spawns. The 3 raid cops never aim, fire or react, even while being shot, so a raid is a free shooting gallery. | When a raid cop is hurt, or `GoHostile` fires within range, switch raid cops to `hostile` too. Keep a `wasRaid` flag so the raid can still be resolved. |
| B2 | High | :309-312, :662-674 | Same as B1, then kill all 3 squad cops before or after `raid.at`. Wait until `hour >= raid.at`. | The text says "product seized", heat is set to 30 and you get a strike. Strike 3 ends the game. Fighting off a raid is punished the same as losing one. | Count squad cops that are not `down`. If there are 0, show a "raid repelled" outcome: no seizure, add stars or heat, and clear `raid`. Only seize if at least one living squad cop reached `raidTo`. |
| B3 | Medium | :311, :598, :612-619; `SnowGame.cs:163` | Start a raid on a stash whose straight line from the police door crosses buildings. | The squad walks in a straight line (no navigation, slides along walls) and has to reach within 1.5 m of `raidTo`. `raidTo` is set as bench +2 m on world Z, whatever way the building faces, so it may be inside a wall. If any cop gets stuck, `ResolveRaid` never runs. `raid` stays set for the rest of the day, which blocks every other raid (`:293` needs `raid == null`), and the HUD keeps showing an overdue "Raid at X". Needs Unity test. | Add a timeout: resolve the raid after `raid.at + N` minutes even if the squad hasn't arrived. Build `raidTo` from `b.outward`. Path the squad along `town.nodes`. |
| B4 | Medium | :317, :321-322, :579 | 1. Get WANTED. 2. Run more than 60 m away so `GoHostile` misses some patrols. 3. Stand where a patrol cop can see you. | `seen` resets `lostT` every frame, so you can never lose the chase, but that patrol cop never turns hostile. You stay WANTED until 22:00 for no visible reason. This breaks the vision rule "player can always tell who sees them". | While wanted, any non-raid cop that can see you joins as `hostile`. Or only count hostile cops when resetting `lostT`. |
| B5 | Medium | :673 | Collect 2 strikes, then lose a raid. | Game over ("raid was the last straw"). VISION §Raids says losing a raid "never ends the game". | Make raids cost product, cash or crew only, never a strike. This is a design call. |
| B6 | Low | :685 | Black out at 21:40. | `hour = Min(21.5, hour+2)` moves the clock **back** to 21:30, so the player gains time by dying. | `hour = Mathf.Max(hour, Mathf.Min(21.5f, hour + 2))`, or end the day. |
| B7 | Low | :295; `SnowGame.cs:412` | Let heat cross 100 after 20:00. | `raid.at` is 22:00 or later, which never comes. `StartNextDay` sets `raid = null` and heat decays overnight. Late-evening stockpiling is risk-free. | Clamp `raid.at` to 21:30 at the latest, or carry the raid over to the next morning. |
| B8 | Low | :306, :361, :666 | Survive one raid. | 3 extra cops join the patrol and go past `copMax` for the rest of the day. They count as `alive`, so backup is blocked in later chases, and the extra patrols raise search odds. | Despawn the squad after the raid, or send them back to the station. |
| B9 | Low | :670 | Raid a stash that holds 0-special (plain soda) packs. | `stats.seized += sh.packs.Count` counts plain packs, but only `s > 0` packs are removed, so the stat is inflated. | Count only `s > 0` packs (the same way as `:652`). |
| B10 | Low | :656 | Get caught in a search before buying the garage. | The +15 heat goes to **all** stashes, including the unowned garage. A freshly bought garage can start part-way to a raid. | Add heat only to stashes where `sh.owned` is true. |
| B11 | Low | :337-341 | Raise suspicion to 100 when no cop is in `patrol` mode (all are down or raiding). | `susp` sits at 100 with no search and no consequence. The HUD shows full suspicion indefinitely. | Fall back to a search or chase, or let `susp` decay. |
| B12 | Low | :359-361, :492 | End a chase with `backupT ≤ 0`, then get WANTED again. | Backup spawns on the first frame of the new chase. `backupT` is never reset in `GoHostile`, `BlackOut` or `StartNextDay`. | Set `backupT = C.backupSecs` when WANTED begins. |

## Notes for the M1 stars rewrite
- Police state lives in mode strings (`"patrol"`, `"raid"`, etc.). B1, B2 and B8 all come from raid cops being a special case that each check filters by hand. The Police module should use an enum state machine, with "raid" as an assignment on top of an ordinary state, not as its own state.
- `ResolveSearch` and `ResolveRaid` mix rules with Unity calls. Moving them into `Sim/` as plain C# (VISION §7) would let B2, B5 and B6 be unit-tested.
- Lingering awareness: today that is just `susp = 40` after you escape (`:325`). It needs a proper decaying "known" timer.

## Open questions
1. Should a repelled raid (squad killed) raise the stars, raise the property's heat, or trigger a bigger follow-up raid?
2. Under the new star system, can losing a raid ever end the game? VISION §Raids says no.
3. Should raid squads use the same hostile combat AI as street cops, or have their own breach behaviour?

## Depends on
- **gameplay-programmer / lead-programmer**: the Police and Raids module split and the fix work.
- **game-designer**: the outcomes for B2 and B5, and the star rules.
- **qa-lead**: Unity repro of B3 (stuck squad) and B4.
