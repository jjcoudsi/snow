# ue-gas-specialist — Wave 1

**Summary**
- Weapons, damage and health read cleanly but hold 15 bugs. Three matter most for M1: fists ignore the lock-click guard, nothing but cops can be hit (bullets and fists pass through customers, Dex, Marco and Pike), and killing a raid squad still loses the raid.
- The headshot sphere sits inside the body box and is checked with "did the ray touch it at all". That makes headshots too generous, and if you stand inside a cop every shot is a headshot.
- Fists-only plus a bought pistol touches about 12 hard-coded `slot == 0` and `C.pistol*` sites. A small data-driven weapon definition and a generic "hittable" list should come first (Wave 2 Combat module). Everything below needs a Unity test; nothing here was run.

## Numbers as tuned today (SnowConfig.cs)
| Thing | Value | Result |
|---|---|---|
| Pistol | 34 dmg, x2 head, 0.15 s, 12-round mag, 1.4 s reload (ammo granted at 70%) | Cop (100 hp) dies to 3 body shots (0.30 s) or 2 head shots |
| Fist | 18 dmg, 0.45 s, 2 m reach, 53° cone | Cop needs 6 punches (2.25 s) |
| Cop gun | 11 dmg, 55% hit chance close, 1.1 s ±30% | About 5.5 dps per cop when you stand still; 3 cops down you in about 6 s |
| Player | 100 hp, regen 12/s after 5 s | Full heal 13 s after the last hit |
| Reserve ammo | none | The magazine refills forever |

## Bugs
| ID | Severity | File:line | Steps | Impact | Suggested fix |
|---|---|---|---|---|---|
| W-01 | High | SnowGame.Play.cs:259; SnowGame.cs:450 | Slot 2 (fists), unlock the cursor (alt-tab), then click into the window | The click that captures the cursor throws a punch, and holding the button keeps punching. `FireHeld()` skips the `lockClick` guard that `FireClick()` has. If a cop is near, you go WANTED. The same thing happens at line 170 for the sprint cancel | Gate the held-fire path with `!lockClick` |
| W-02 | High | SnowGame.Play.cs:444, 481; Person.cs (no colliders); SnowArt.cs:70 (removes colliders) | Shoot or punch a customer, Dex, Marco or Officer Pike | Bullets and fists pass straight through everyone except patrol cops. Nobody reacts and there is no heat. The tracer goes through Pike's body. M1 street selling, robbery and street fights need people you can hit | Add a generic `Hittable` registry (Person + hp + faction) and have Fire and Punch query it. Hitting a civilian raises stars |
| W-03 | High | SnowGame.Play.cs:311-312, 666 | A raid squad arrives. Kill all 3 | `arrived` only checks cops still in `"raid"` mode, so a dead squad counts as arrived. `ResolveRaid` takes the product and adds a strike (confirms the VISION.md suspicion) | Require at least one living raid cop, and treat "all down" as raid repelled |
| W-04 | High | SnowGame.Play.cs:573, 579 | Shoot a raid cop | `GoHostile` and `AnyCopSees` skip `"raid"` cops. Raid cops never see you, never turn hostile and never shoot back, even after you hit them (confirms VISION.md) | `HurtCop` sets the cop it hits to hostile. Raid cops count as seers |
| W-05 | Medium | SnowGame.Play.cs:447-450 | Crouch next to a cop and aim up through the chest so the ray leaves through the head. Or shoot from above | `head = th2 < ∞` is true if the head sphere is touched anywhere along the ray, even after the body box. The sphere (1.76-2.44 m) also sits inside the box (0-2.3 m). Result: headshots that should be body shots | Count a headshot only if the sphere's entry point is within about 0.1 m of the nearest hit. Better: use a capsule for the body and a sphere for the head, and take the nearest |
| W-06 | Medium | SnowGame.Play.cs:465-468, 474 + 597/608 | Walk into a cop. People have no collision, and cops ignore the player layer when they check for obstacles. Fire in any direction | Both RaySphere and `Bounds.IntersectRay` return 0 when the ray starts inside the shape, so every shot hits that cop and counts as a headshot. Players and cops also clip through each other | Skip shapes that contain the ray's start (or push them apart), and give cops and the player a soft separation |
| W-07 | Medium | SnowGame.Play.cs:91-94, 602, 637-640 | Crouch behind the stash bench (1.1 m) or a low prop while cops shoot at you | Line of sight is tested at 1.5 m on both ends, so low cover never blocks it. Crouching only lowers the cops' hit chance by 0.1 | Run the LOS check from the cop's eye to the player's eye height after crouching (`Lerp(eyeHeight, crouchHeight, crouch)`) |
| W-08 | Medium | SnowGame.Play.cs:639-640 | Get shot at | The tracer's end point is random and has nothing to do with the hit roll. Tracers that visibly hit you can do no damage, and tracers that visibly miss can still hurt you. That breaks the vision's rule that cops must be fair. There is also no hit-direction indicator | Roll the hit first, then aim the tracer at the camera on a hit or away from it on a miss, and add a direction arc on the HUD |
| W-09 | Medium | SnowGame.Play.cs:456-457, 579 | Fire 31 m from every cop, or 25 m behind a building | Gunshots more than 30 m away with no cop watching have no effect at all. Any shot within 30 m makes every cop within 60 m hostile, even through walls | Give gunfire a noise radius. Hearing a shot moves cops to "investigate" and adds stars by the vision's star table |
| W-10 | Medium | SnowGame.Play.cs:357-368, 683 | Get into a gunfight, then black out or lose them | Backup cops go back to patrol and stay all day. The town fills up to `copMax` (9) patrols | Tag spawned backup cops and despawn them out of sight when the stars drop |
| W-11 | Low | SnowGame.Play.cs:238-239; SnowGame.Feel.cs:280-283 | Press R, let the mag drop (30%), then click before the new mag seats (70%) | The reload cancels, the dropped mag stays on the floor, a full-looking mag reappears, and you keep the old rounds. The reload sound keeps playing | Don't allow cancelling once the mag has dropped, or set ammo to 0 when the mag drops |
| W-12 | Low | SnowGame.Play.cs:440; SnowGame.cs:451-452 | Sprint sideways and fire | The shot starts from last frame's camera position, up to 0.13 m behind at 60 fps. The camera's visual kick and shake also move the screen centre away from the real aim by about 0.5° | Work out the eye position from `pos` this frame, and draw the crosshair along the aim direction |
| W-13 | Low | SnowGame.Play.cs:485 | Punch with two cops in front of you | Punch hits the first cop in the list rather than the nearest, and doesn't check line of sight (it works through thin walls) | Pick the nearest target that passes a LOS check |
| W-14 | Low | SnowGame.Play.cs:334 | Hold the pistol (slot 1), open the phone near a cop | "Gun seen" suspicion keeps rising while the phone hides the gun | Use the model actually shown (`shownModel == 0`) |
| W-15 | Low | SnowGame.Play.cs:681; SnowGame.Hud.cs:177 | Black out with plain packs; reload past 70% | Packs with 0 specials count as seized. The HUD shows "reload" until the animation ends, even though ammo is already full | Count only packs with specials as seized, and show the ammo count once the mag is in |

**Checked and fine:** the spread sample is uniform over the disc and corrected by `/cos(pitch)`. The crosshair gap uses the true cone projection. `fireT` stacking stays stable whatever the frame rate. The buffered click (0.12 s) outlasts the sprint block (0.081 s from full sprint to 0.35). Watch out: tuning `fireBuffer` below 0.08 s would eat clicks during sprint. Downed cops are skipped by Fire and Punch, and corpses are on IgnoreRaycast, so no damage reaches the dead. Health death is only checked once per frame (line 375), after regen, so it can't be skipped.

## Fists-only start and a bought pistol (M1)
| Change | Where |
|---|---|
| Start with `slot = 1`, `hasPistol = false`, `startCash = 200` | SnowGame.cs:119, 126; SnowConfig.cs:35 |
| Number keys and the scroll wheel skip weapons you don't own | SnowGame.Play.cs:129-130 |
| Change every `slot == 0` (ADS, fire, reload, suspicion, crosshair, hotbar) to `Equipped == Pistol && owned` | Play.cs:170, 238, 248-258, 334, 419; Feel.cs:245; Hud.cs:114, 177, 180 |
| Move `C.pistol*`, `reload*`, `recoil`, `bloom*` into a `WeaponDef` (dmg, headMul, rate, mag, reserve, reloadSecs, grantAt, spread, recoil, range). Later guns (M2) then become data only | SnowConfig.cs:37-53 → Sim/Combat |
| Add reserve ammo that the back-room dealer sells, plus what the save file must store: owned weapons, mag, reserve | new |
| Fists hit every `Hittable` and knock non-cops down without killing them (KO, then they get up or call the cops). Hitting a person = 2 stars | W-02 |
| Stars decide how cops fight back: at 1-2 stars they chase and arrest with melee, and they draw guns only at 3 or more. Today any punch makes the cops shoot to kill | Play.cs:579, 599-609 |
| Fix W-01 before playtests: fists are the first weapon players use | — |

Suggested Sim shape, in plain C# like GAS but without the GAS machinery. An `Attributes` struct holds Health, MaxHealth, RegenDelay and RegenRate. A `DamageEvent` carries source, target, amount, isHead, kind (Bullet/Fist) and noise. `Combat.Apply(DamageEvent)` returns the result (Hurt/Down/KO), and the Police module listens to raise stars. That gives EditMode tests for TTK, headshots and when stars go up, with no Unity needed.

## Open questions
1. Are civilians killable or only knockable in M1? Shooting a customer should cost trust and add stars, but can they die?
2. Should the player have reserve ammo in M1, or does the bought pistol come with unlimited mags until the M2 gun dealer?
3. Should BlackOut stay as "Tess drags you home", or become an arrest when cops are near (vision: "sting, not delete")?

## Depends on
- **gameplay/police systems**: the stars table and how each star level fights back (W-04, W-09, W-10, the melee arrest).
- **ai-programmer**: cop LOS and eye height, separation and NavMesh (W-06, W-07).
- **save/systems architect**: the Combat module in Sim/ and what the save file stores for weapons.
- **ui/hud**: hit-direction indicator, ammo and reserve display, locked weapon slots.
