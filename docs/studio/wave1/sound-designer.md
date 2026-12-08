# sound-designer — Wave 1

**Summary**
- `Sfx.cs` is a solid base (synth at start-up, 3 pools, priority stealing, round-robin, HF rolloff, ducking). The gaps are in how it is used: 2 sounds (`bad`, `win`) carry about 15 different meanings, and many actions are silent.
- This file specifies 58 M1 event ids: 22 to keep or fix, 36 new. Every recipe uses the existing helpers (`Tones/T`, `Noise`, `Burst`, `Mode`, `Scrape`, `Tail`, `Master`), plus two small helpers that need adding: `Glide` (a pitch sweep) and looping voices.
- 11 bugs, none Critical. The top fixes are to split `bad`/`win`, make sirens 3D so cops stay fair, wire up `empty`, and raise UI voices from 2 to 4. Every value here needs a Unity listening test.

## Conventions
- **Ids** are camelCase, `area` + `Thing`, e.g. `copHey`. **Prio** is Unity's: 0 matters most, 256 least. **dB** is the `gainDb` passed to `Reg` (clips are normalised to -0.4 dBFS).
- **Vars** = number of clip variants (shuffled round-robin). **±p / ±dB** = `pMin/pMax` and `jitterDb`.
- **3D** sounds use `PlayAt` on the World bus: `min/max` metres, `hf` = cutoff at maxD. All others use `Play` on the Player or UI bus.
- **Waves in `T()`:** 0 square, 1 saw, 2 triangle, 3 sine. `T` decays exponentially to -60 dB over `dur` and has no attack, so prefer triangle or sine for soft onsets.
- **Mix ladder (dB):** gunshot -2 > cop shot -4 > punch hit -5 > star stingers -8 > cop bark -9 > sale/register -12 > texts -15 > UI clicks -22 > footsteps -24.

## Engine changes the spec needs (route to audio/gameplay programmer)
1. `Glide(d, t0, dur, f0, f1, wave, amp, tau)`: a sine or tri sweep. Used by whoosh, stingers and whistle.
2. **Loop voices:** `PlayLoop(id, pos)` and `StopLoop(handle)` on 2 dedicated 3D sources, used by siren and hide hum. Today everything is a one-shot.
3. **UI pool from 2 to 4 voices.** Add a per-id **cooldown** field (`click` 40 ms, `textOther` 1.0 s, `copHey` 2.5 s, `step*` 0.18 s).
4. `Surface(pos)` lookup from the Town grid: sand when z > RZ[3]+ROAD/2, road inside the RX/RZ ROAD bands, park inside `park`, wood on the pier, else sidewalk. No new colliders needed.
5. Save master volume and mute in the save file and add a settings slider. `master` is fixed at construction today.

## Existing events: keep or fix
| id | Trigger (file:line) | Bus | Prio | Verdict |
|---|---|---|---|---|
| shot, shells, reload, copShot, nearMiss, impactConcrete, impactMetal | Play.cs:430, 420, 638, 641; Feel.cs:88 | as is | as is | **Keep.** These are the reference quality bar. Pistol is M1 (after purchase). |
| hitmark, headshot, kill | Feel.cs:102-103 | UI | 40/36/32 | **Keep** for the pistol. Fists use `punchHit` instead (see below). |
| empty | registered, never played | Player | 60 | **Fix:** play it on dry fire (bug SND-01). |
| hurt | Play.cs:640 | Player | 30 | **Keep.** Add 2 variants (T 200 Hz and 240 Hz saw, 0.15 s). |
| step | Play.cs:203 | Player | 200 | **Replace** with the `step*` surface sets. |
| punch | Play.cs:479 | Player | 50 | **Rename** to `fistWhoosh` and rebuild it. |
| click / pop | phone, mix keys | UI | 140/120 | **Keep** as `uiNav` / `uiSelect`. |
| pack | Play.cs:223 | UI | 120 | **Keep.** |
| cash | income events | UI | 120 | **Keep** for money *in*. Purchases use `register`. |
| buzz | SnowGame.cs:195 (every `Say`) | UI | 110 | **Split** into `textDex` and `textOther`. |
| bad | 15 call sites | UI | 100 | **Split** into `uiDeny`, `copHey`, `searchFound`, `starGain*` and `raidHit` (raid is M4). |
| win | Play.cs:327, 659, 675; SnowGame.cs:402 | UI | 90 | **Split** into `starsCleared` and `searchClean`. Keep `win` for milestones only. |
| sirenA/B, pulse | Play.cs:382 | UI 2D | 150 | **Fix:** siren becomes 3D `sirenLoop` (SND-05). `pulse` becomes the suspicion heartbeat. |

## New M1 events
Recipes give layers in order. Lengths are clip lengths.

### Fists
| id | Trigger | 2D/3D | Prio | Vars | Len | Character and recipe | dB |
|---|---|---|---|---|---|---|---|
| fistWhoosh | every swing | 2D Player | 60 | 3, ±p .9-1.1 | 0.16 s | Fast air cut. `Burst` BP 900 Hz q1.2 amp1 tau .05, with filter freq gliding 600 to 1800 Hz (via `Glide`-style re-`Set` every 32 samples, like `BuildNearMiss`). Plus `Noise(.16,.3,0,0)`. | -12 |
| punchHit | fist connects (Play.cs:485) | 3D at target, min 1 max 20 hf 2500 | 45 | 4, ±p .92-1.08, ±2 dB | 0.18 s | Meaty and cartoon-chunky. `Mode` 95 Hz amp .9 tau .04 (thump), `Burst` LP 1400 q.7 amp1.2 tau .012 (slap), `Burst` BP 3000 q2 amp .4 tau .003 (skin snap). `Master` 1.6. | -5 |
| punchKO | punch takes someone down | 3D | 35 | 2 | 0.5 s | punchHit, then `Mode` 70 Hz tau .12 at 0.06 s (body hits ground), then `Scrape` 600 Hz .15 s. | -4 |
| punchWall | swing hits world geometry within 1.2 m | 3D | 70 | 3 | 0.12 s | Knuckle on stucco. `impactConcrete` recipe at half length, no debris. Followed by `hurt` at -18 dB. | -10 |
| playerPunched | NPC (robber) hits you | 2D Player | 30 | 3 | 0.2 s | punchHit recipe pitched 0.8, plus 40 ms LP sweep on the bus (screen-shake partner). | -4 |

### Dex, phone and talk
| id | Trigger | 2D/3D | Prio | Vars | Len | Recipe | dB |
|---|---|---|---|---|---|---|---|
| textDex | text from Dex | 2D UI | 105 | 1 | 0.35 s | Friendly signature. Tones tri 784 (.12), 988 at +.1 (.12), 1175 at +.2 (.15). | -14 |
| textOther | any other sender | 2D UI | 110 | 1 | 0.36 s | The current `buzz` (2× square 180 Hz). Cooldown 1 s. | -17 |
| phoneOpen / phoneClose | Tab | 2D UI | 130 | 1 each | 0.09 s | Glide sine 600 to 1200 Hz (open) or 1200 to 600 Hz (close), with `Burst` HP 4k tau .002 click. Close is currently silent (Play.cs:114). | -18 |
| uiNav | app/row change | 2D UI | 140 | 1, ±p .97-1.03 | 0.03 s | The existing `click`. | -22 |
| uiSelect | confirm a phone item | 2D UI | 120 | 1 | 0.05 s | The existing `pop`. | -14 |
| uiBack | back or cancel | 2D UI | 140 | 1 | 0.05 s | T tri 420 (.05). | -18 |
| uiDeny | can't afford / invalid | 2D UI | 100 | 1 | 0.2 s | Soft "nope". T square 220 (.08), then T square 196 at +.09 (.1). Quieter than `bad`, so it does not read as a cop threat. | -18 |
| talkBlip | each dialogue line or advance | 2D UI | 130 | 3 per speaker, ±p | 0.04 s | Tiny voice tick. T tri at a per-speaker base (Dex 330, customer 260-520 by seed). | -20 |
| bagReceived | Dex fronts the first bag | 2D Player | 60 | 1 | 0.4 s | Paper rustle, `Scrape` 2500 Hz q.8 .25 s, then `Mode` 140 Hz thud at .28 s, then `textDex` motif at -6 dB. | -10 |
| debtCleared | Dex paid back | 2D UI | 60 | 1 | 0.9 s | Rising tri arpeggio C5 E5 G5 C6 (the `win` recipe), plus `Mode` 2093 Hz tau .3 sparkle. | -10 |

### Street sale
| id | Trigger | 2D/3D | Prio | Vars | Len | Recipe | dB |
|---|---|---|---|---|---|---|---|
| saleOffer | player offers a pack | 2D Player | 80 | 3 | 0.3 s | Can six-pack handled. `Scrape` 1800 Hz .2 s, plus 2× `Mode` 3200 Hz tau .02 (cans tick). | -13 |
| haggleUp / haggleDown | price nudged | 2D UI | 130 | 1 each | 0.06 s | Tick T tri 900 (up) or 700 (down). Pitch +4% per step from the start price, so the price is audible. | -19 |
| saleAccept | deal done | 2D UI | 90 | 2 | 0.45 s | Cash hand-off: `Scrape` 3000 Hz .08 s (bills), then `cash` motif at +.1. | -12 |
| saleRefuse | customer says no | 3D at customer, max 15 | 100 | 2 | 0.3 s | Dull "nah". T saw 233 (.12), then 196 at +.12 (.15), LP via `Master` 1.1. | -13 |
| custCallsCops | refuser dials (warning) | 3D, max 18 | 60 | 1 | 0.5 s | 3 keypad beeps T sine 1336/1209/1477, 0.08 s each, 0.12 s apart. It must be audible before the star lands: a fairness cue. | -11 |
| trustUp / trustDown | trusted customer trust changes | 2D UI | 90 | 1 each | 0.4 s | Up: tri 659, 784, 988 rising. Down: tri 494, 415 falling. | -13 |
| orderIn | trusted customer order text | 2D UI | 105 | 1 | 0.3 s | `textOther` plus T sine 1320 at +.2. | -15 |

### Robbery
| id | Trigger | 2D/3D | Prio | Vars | Len | Recipe | dB |
|---|---|---|---|---|---|---|---|
| robStart | street customer turns on you | 2D UI | 25 | 1 | 0.5 s | Dissonant stab. T saw 185 + 196 (both .4), `Burst` HP 3k tau .004 hit, `Master` 1.8. | -8 |
| robGrab | they take product or cash | 3D at robber | 50 | 2 | 0.3 s | `Scrape` 1500 Hz .15 s, then `Mode` 160 Hz thud. | -10 |
| robFlee | robber running | 3D | 150 | uses `stepRoad`/`stepSand` at +3 dB, ±p 1.1 | — | — | -18 |
| robRecovered | you knock them down and get it back | 2D UI | 80 | 1 | 0.35 s | The `cash` motif pitched 0.9. | -12 |

### Police, stars and hiding
| id | Trigger | 2D/3D | Prio | Vars | Len | Recipe | dB |
|---|---|---|---|---|---|---|---|
| suspicionPulse | susp > 55 and rising (existing `pulse`) | 2D UI | 150 | 1 | 0.25 s | Sine 55 Hz. Rate 0.8 s, then 0.5 s above 85. | -14 |
| copHey | cop notices you (Play.cs:341) | **3D at cop**, max 40 hf 3000 | 20 | 3 | 0.6 s | Whistle plus "Hey!" text bark. Glide sine 2800 to 3100 Hz, with 25 Hz vibrato faked as T alternating 2850/3050 every 0.02 s, 2 blasts (.2 s, gap .08). No synth voice; recorded VO is later. | -9 |
| copRecognize | a cop clocks you while **known** | 3D at cop | 25 | 1 | 0.4 s | `copHey` plus a leading T sine 1760 "glint" 0.05 s, so known-ness is audible. | -9 |
| searchStart | stop-and-search begins (searchT) | 2D Player | 30 | 1 | 0.6 s | Radio squelch: `Burst` BP 1800 q3 tau .05, then `Noise(.25,.4,…)` hiss, cut by `Burst` HP click. | -11 |
| searchPat | during the 1.6 s search | 2D Player | 90 | 3 | 0.15 s ×3 | Cloth `Scrape` 1200 Hz q.9 at 0.3/0.8/1.2 s. | -15 |
| searchClean | cop lets you go (Play.cs:659) | 2D UI | 70 | 1 | 0.5 s | Relief. Tri 523, then 659 at +.15, soft. | -12 |
| searchFound | product found (Play.cs:655) | 2D UI | 20 | 1 | 0.8 s | Low sting T saw 110 + 117 (.6), then cuff click `Mode` 2600 tau .01 and `Mode` 4100 tau .008 at .35 s. | -8 |
| starGain1 | 0 to 1 star | 2D UI | 15 | 1 | 0.5 s | One hit: `Mode` 98 Hz tau .1, T square 392 (.15), `Master` 1.6. | -9 |
| starGain2 | 1 to 2 | 2D UI | 15 | 1 | 0.6 s | Two hits, 392 then 466 at +.12. | -8 |
| starGain3 | 2 to 3 | 2D UI | 15 | 1 | 0.75 s | Three hits 392/466/554 plus `Burst` LP 200 tau .1 boom. Ducks music -4 dB. | -7 |
| starLost3/2/1 | stars drop a level | 2D UI | 40 | 1 each | 0.4 s | Descending soft tri pair, one per level: 554 to 466, 466 to 392, 392 to 330. | -13 |
| starsCleared | last star gone (Play.cs:327) | 2D UI | 40 | 1 | 0.8 s | Exhale and resolve. Tri chord 523+659+784 (.6), plus `Noise(.5,.2,…)` LP air. | -11 |
| sirenLoop | stars ≥ 2, on the nearest hostile cop | 3D loop, max 70 hf 2000 | 50 | 1 loop | 1.0 s loop | Wail: tri `Glide` 650 to 900 to 650 Hz. At 3 stars the loop period is 0.6 s (yelp). At 1 star: none (whistles only). | -12 |
| copRadio | backup called / spawns (Play.cs:366) | 3D at new cop | 80 | 3 | 0.5 s | Squelch `Burst` BP 1800, plus 3 short `Burst` BP 1k-2k "chatter" taps. | -14 |
| hideEnter | out of sight while wanted; hide ring appears | 2D UI | 60 | 1 | 0.3 s | Muffle in: Glide sine 400 to 200 Hz, `Noise` LP. Also lowers world bus HF to 4 kHz while hiding. | -15 |
| hideTick | ring fills (every 25%) | 2D UI | 110 | 1, pitch rises 1.0/1.06/1.12/1.19 | 0.1 s | T sine 660 (.1). | -18 |
| hideBroken | a cop sees you mid-hide | 2D UI | 30 | 1 | 0.25 s | T square 330 then 220, sharp. | -11 |
| knownOn | stars cleared and "known" starts | 2D UI | 50 | 1 | 0.6 s | Minor two-tone, tri 622 then 523, with `Tail` short. Plays 0.9 s after `starsCleared`. | -13 |
| knownFade | known expires (time, new look, Pike bribe) | 2D UI | 60 | 1 | 0.5 s | Tri 523 then 784, airy, plus `Mode` 1568 tau .2. | -13 |

### Shops, save and movement
| id | Trigger | 2D/3D | Prio | Vars | Len | Recipe | dB |
|---|---|---|---|---|---|---|---|
| register | any purchase | 2D UI | 70 | 2 | 0.6 s | Cha-ching. `Burst` BP 2500 tau .004 (key), `Mode` 180 Hz tau .05 at .08 (drawer), bell `Mode` 2093/3136/4186 tau .25/.18/.1 at .1. | -11 |
| shopDoorBell | gun shop door opens | 3D at door, max 15 | 90 | 1 | 0.8 s | `Scrape` 300 Hz q2 .2 s creak, then bell `Mode` 1568/2350/3136 tau .4. | -12 |
| shopDoorShut | door closes | 3D | 120 | 2 | 0.25 s | `Mode` 110 Hz tau .05, plus `Burst` LP 800 tau .01. | -14 |
| pistolBuy | pistol purchased | 2D Player | 40 | 1 | 1.0 s | `register`, then at .5 s the reload "slide pull + release" segment (BuildReload 1.05-1.2 s). It must feel like a level-up. | -8 |
| equipPistol / equipFists | slot switch | 2D Player | 90 | 1 each | 0.2 s | Pistol: `Burst` BP 2000 tau .004 plus `Mode` 1200 tau .02 (holster draw). Fists: 2× `Burst` BP 3500 tau .002, 40 ms apart (knuckle crack). | -15 |
| saveChime | save done | 2D UI | 60 | 1 | 0.5 s | Tri 784, then 1046 at +.12, plus `Mode` 2093 tau .2. | -13 |
| loadChime | load done | 2D UI | 60 | 1 | 0.6 s | Reverse of save: 1046 then 784, then 1046 again at +.24. | -13 |
| saveFail | save error | 2D UI | 30 | 1 | 0.3 s | `uiDeny` at +4 dB. | -14 |
| stepRoad | footfall on road or sidewalk | 2D Player | 200 | 4, ±p .9-1.1, ±2 dB | 0.07 s | `Burst` LP 2500 tau .008 heel, then `Mode` 140 Hz tau .015. Sidewalk: same recipe at +5% pitch. | -24 |
| stepSand | sand | 2D Player | 200 | 4 | 0.12 s | Soft crunch. `Noise(.12,.5,…)` then `Burst` BP 1100 q.7 tau .03. No thump. | -25 |
| stepGrass / stepWood | park / pier | 2D Player | 200 | 4 each | 0.1 s | Grass: `Scrape` 2200 Hz .08 s. Wood: `Mode` 190 Hz tau .03 plus `Burst` LP 1200 tau .006. | -25 |
| stepMods | — | — | — | — | — | Sprint +3 dB, crouch -6 dB. `land` = step recipe ×1.5 amp plus `Mode` 80 Hz, on landing after > 0.4 s airborne. | — |

## Bugs
| ID | Severity | File:line | Steps | Impact | Suggested fix |
|---|---|---|---|---|---|
| SND-01 | Medium | SnowGame.Play.cs:254 | Empty the mag, click fire | The UI `click` plays; `empty` is registered but never used | `sfx.Play("empty")` |
| SND-02 | Medium | SnowGame.Play.cs:341, 577, 655; SnowGame.cs:217, 268, 288… | Get noticed by a cop vs. try to buy without cash | The cop threat and "can't afford" use the same `bad` tone, so the player can't read danger | Split as in the tables (`copHey`, `uiDeny`, `searchFound`…) |
| SND-03 | Medium | SnowGame.Play.cs:327, 659, 675; SnowGame.cs:402 | Lose cops; pass a search | Escape, an empty raid and a game win all use `win` | `starsCleared`, `searchClean`; `win` for milestones only |
| SND-04 | Medium | Sfx.cs:69 | Text arrives during a star gain and phone scrolling | 2 UI voices: stingers get stolen or dropped | 4 UI voices plus per-id cooldown |
| SND-05 | Medium | SnowGame.Play.cs:382 | Get wanted | Siren is 2D UI beeps with no direction: breaks "cops must be fair" | 3D `sirenLoop` on the nearest hostile cop |
| SND-06 | Low | SnowGame.Play.cs:479-485 | Punch air vs. punch a cop | Same sound for both; a hit only adds the UI hitmark | `fistWhoosh` always; `punchHit` 3D on a hit; `punchWall` |
| SND-07 | Low | SnowGame.Play.cs:203 | Walk on sand, then road | One step clip, no surface, no sprint, crouch or landing | `Surface(pos)` plus `step*` sets |
| SND-08 | Low | SnowGame.Play.cs:114, 351, 307, 366 | Close phone; slip a searcher; raid moving; backup | Silent actions (VISION §3) | `phoneClose`, `starLost1`/`searchClean`, `copRadio` |
| SND-09 | Low | SnowGame.cs:440; Sfx.cs:57 | Press M mid-sound; reload a save | Mute doesn't stop voices already playing; volume and mute aren't saved | Stop all on mute; persist volume |
| SND-10 | Low | Sfx.cs:96 / SnowConfig.cs:41 | Tune `reloadSecs` ≠ 1.4 | The reload clip has a fixed 1.4 s timeline and desyncs | Set pitch = 1.4/reloadSecs (clamped .8-1.25), or rebuild the clip from config |
| SND-11 | Low | Sfx.cs:63 | — | `DuckGain` is unused (no music or ambience yet) | Wire it when ambience lands (M1 nice-to-have: sea and gulls bed) |

## Later (not M1)
SMG, shotgun and rifle; car engines, doors and horns (M3); raid breach and door rams (M4); factory station loops (M5); casino chips, slots and roulette (M5); recorded VO for cop barks and Dex; music stems driven by `intensity`.

## Open questions
1. Cop "Hey!" in M1: is a synthesised whistle plus on-screen bark enough, or do we budget recorded VO now?
2. Should `textDex` be a signature motif that recurs in music later (audio-director call)?
3. Ambience bed (surf, gulls, distant traffic) in M1? It is the cheapest way to make Bayview feel alive, and it needs the loop-voice change.

## Depends on
audio-director (palette and mix sign-off), gameplay-programmer (Sfx changes 1-5, call sites), game-designer and systems-designer (final sale, haggle, robbery, search, hide and known flows and their timings), ui-designer (HUD moments to sync stingers with), level-designer (gun shop door and pier/sand bounds for `Surface`).
