# M1-19 audio: call sites (for whoever owns SnowGame / Play.cs and the new Game/* modules)

Sfx.cs is the facade and stays backward compatible. Triggers come from `docs/studio/wave1/sound-designer.md`. Line numbers refer to Play.cs before the W2-09 split.

## Swaps of old ids
- `bad` -> `uiDeny` for "can't afford" or invalid; -> `alert` for wanted, seized or dealer arrested.
- Play.cs:341 -> `PlayAt("copHey", cop)`. Play.cs:655 -> `searchFound`.
- `win` at Play.cs:327 and :659 -> `starsCleared` and `searchClean`. Keep `win` for milestones only.
- Play.cs:254 -> `empty`. Play.cs:114 (phone open) -> `phoneOpen`; add `phoneClose` on close (both also drive the phone duck/LP).
- Play.cs:382 (siren/pulse beeps) -> delete; use `SetSirenAt` and `SetMusicState` (below).
- Play.cs:203 `step` -> `PlayFootstep(surface, sprint ? 3 : crouch ? -6 : 0, landedAfter0_4s)`.
- Play.cs:479 `punch` -> `fistWhoosh` on every swing; on a hit `PlayAt("punchHit", target)`, KO `punchKO`, wall `punchWall`.

## Required every-frame/state calls
| Call | When |
|---|---|
| `SetMusicState("roam")` | on entering gameplay. **Music is silent until a state is set** (menus stay quiet). `"silent"` on menus/pause if wanted. |
| `SetMusicState(...)` | from heat: `suspicion` (meter > 0), `search`, `star1/2/3`, `hiding` (stars grey), `known`, `raid` (raid warning), `lost` (stars cleared; lick then roam). Safe every frame. |
| `SetSuspicion(meter01)` | every frame while suspicion > 0 |
| `SetSirenAt(nearestHostileCopPos or null, stars >= 3)` | every frame; null below 2 stars |
| `SetAmbienceAt(listenerPos, hour)` | every frame (or 4x/s) in play. **Ambience is silent until called.** Or `SetAmbience(beach, north, centre, night)` with your own weights. |
| `StartLoop("hideLoop")` / `StopLoop("hideLoop")` | hide ring visible / gone (also caps World HF at 4 kHz) |
| `SetPhoneOpen(bool)` | if the phone opens without playing `phoneOpen`/`phoneClose` |

## New event ids -> trigger -> API
| id | Trigger | API |
|---|---|---|
| fistWhoosh / punchHit / punchKO / punchWall / playerPunched | swing / hit / takedown / wall within 1.2 m / robber hits you | `Play` / `PlayAt(id, target)` / `PlayAt` / `PlayAt` / `Play` |
| textDex / textOther / orderIn | text from Dex / other sender / trusted order | `Play` (instead of `buzz` in `Say`) |
| phoneOpen / phoneClose / uiNav / uiSelect / uiBack / uiDeny | phone and menu navigation | `Play` |
| talkBlip | each dialogue line or advance | `PlayTalk(speakerId)` (0 = Dex) |
| bagReceived / debtCleared | Dex fronts the first bag / debt paid | `Play` |
| saleOffer / haggleUp / haggleDown / saleAccept / saleRefuse / custCallsCops | offer / price step / deal / refusal / refuser dials | `Play`; haggle `Play(id, 1 + 0.04 * steps)`; refuse and dial `PlayAt(id, customer)` |
| trustUp / trustDown | regular's trust changes | `Play` |
| robStart / robGrab / robFlee / robRecovered | robbery starts / takes stuff / runs (per step) / recovered | `Play` / `PlayAt` / `PlayAt` / `Play` |
| copHey / copRecognize / copRadio | cop notices you / spots you while Known / backup spawns | `PlayAt(id, cop)` |
| searchStart / searchPat / searchClean / searchFound | stop-and-search start / at 0.3, 0.8, 1.2 s / let go / product found | `Play` |
| starGain1-3 / starLost3-1 / starsCleared | star up / star down / all stars gone | `PlayOnBeat` for gains (lands on the beat), `Play` for the rest |
| knownOn / knownFade | Known starts (`PlayAfter("knownOn", 0.9f)` after starsCleared) / Known ends | `PlayAfter` / `Play` |
| hideEnter / hideTick / hideBroken | hide ring appears / each 25% (`Play(id, 1.0, 1.06, 1.12, 1.19)`) / spotted mid-hide | `Play` |
| register / pistolBuy / shopDoorBell / shopDoorShut | any purchase / pistol bought / gun shop door | `Play` / `Play` / `PlayAt(id, door)` |
| equipPistol / equipFists | slot switch | `Play` |
| saveChime / loadChime / saveFail | save and load results | `Play` |

Reload (SND-10): if `reloadSecs` differs from 1.4, play `reload` with `Play("reload", Mathf.Clamp(1.4f / reloadSecs, 0.8f, 1.25f))`.

## Settings (M1-15 persists these)
`Volume`, `MusicVolume`, `SfxVolume`, `UiVolume`, `VoiceVolume`, `AmbienceVolume` (0..1), or `SetBusVolume(SfxBus, v)`. `muted` stops everything.

## Project settings
Real voices are now 64 (done by the coordinator). Silent stems and beds drop to priority 255.

---

# Part 2 (W2-09 split): what the bridge now owns, and what only a Game controller can do

Line numbers are as of 2026-12-08 on `feat/empire-m1` (files are being edited in parallel: match on the quoted code).

## The one SnowGame line (lead-programmer W2-09 review F3)
In `SnowGame.Update`, immediately **before** `DrainEvents();` (SnowGame.cs:206):
```csharp
      _x.Sfx.Tick(_x);   // audio: Sim-event bridge (reads this frame's events), music/siren/ambience, mixer, limiter
```
It must stay before `DrainEvents()`: `SfxBridge` reads `Sim.Events` by index and never drains. `Sfx.Tick` runs once per frame (a second call is a no-op). `SfxDriver` now only ticks from `LateUpdate` on frames where nobody called `Tick`, so audio works before the line lands and when `Update` returns early.

## What `Game/Audio/SfxBridge.cs` plays from Sim events (no controller call needed)
| Sim event | Sound / music | Caption |
|---|---|---|
| Text from `dex` / `dealer` | `textDex` | `cap.phone.text` (arg = sender id) |
| Text from anyone else | `textOther`; `.trustUp` +`trustUp`; `.trustDown`/`.cold`/`.leave` +`trustDown`; `.snitch` +`custCallsCops`; Dex debt late/vig/cut +`uiDeny`; Pike raid warning +`alert` | `cap.phone.text`, `cap.caller` |
| Text `*.order.*`, `OrderAdded` | `orderIn` | `cap.order` |
| Text `dealer.jailed` | `alert` | `cap.dealer.jailed` |
| `OrderClosed` delivered / missed / refused / left / snitch | `saleAccept` / `trustDown` / `saleRefuse` / `trustDown` / `custCallsCops` | `cap.caller` (snitch) |
| `ItemBought` (Dex bag) | `register` | - |
| Note `note.dex.front` / `note.dex.paid` | `bagReceived` / `debtCleared` | - |
| Note `note.pistol.bought` (Lefty) | `pistolBuy` | - |
| Note `note.wanted` + `StarsChanged` up | `starGain1-3` **on the beat** (`PlayOnBeat`) | `cap.wanted`, `cap.stars.up` |
| `StarsChanged` down (>0) | `starLost3-1` | `cap.stars.down` |
| Note `note.lost` or stars -> 0 | `starsCleared`, music `lost` lick (next downbeat), `knownOn` 0.9 s later if Known | `cap.stars.cleared`, `cap.known` |
| Note `cop.stop.a` | `copHey` at the stopping cop, `searchStart` 0.4 s later | `cop.stop.a` |
| Note `cop.search.clean` | `searchClean` | `cop.search.clean` |
| Note `cop.resight.a` | `copRecognize` | `cop.resight.a` |
| Note `cop.investigate.a` / `cop.lkp.a` / `cop.flee.a` / `cop.heard.shot` | - | the same id |
| Note `note.called`, `note.snitch` | `custCallsCops` (+`copRadio`) | `cap.caller` |
| Note `note.backupClosing` / `note.officerDown`, `Dispatch`, `SearchArea` | `copRadio` (max 1 per 1.5 s) | `cap.backup` / `cap.officerDown` / `cap.dispatch` |
| Note `raid.squadMoving` | `alert`, `copRadio` | `cap.raid` |
| Sound cue `cop.*` (CopBrain barks) | notice/stop/suspect/dropIt: `copHey` (`copRecognize` while Known) at the cop; backup: `copRadio` | the bark id itself |
| Sound cue `event.start.*` (street events) | `pop` | - |
| Sound cue `bad` / `win` with nothing more specific that frame | `alert` / `win` | `cap.alert` |
| Sound cue that is a registered Sfx id | played (at Pos if given) | - |
| `CaughtOutcome` arrest / busted / ko / warning | `alert` / `searchFound` / `playerPunched` / `searchClean` | `cap.arrest` / `cap.search.found` |
| `Saved` | `saveChime` | - |
| every play frame (state) | music state (`star1-3`, `hiding` while stars are grey, `search`, `raid`, `lost`, `suspicion`, `known`, `roam`), `SetSuspicion`, siren at the nearest Hostile/Raid cop from 2 stars (yelp at 3), `knownFade` when Known ends, `SetAmbienceAt(camera, hour)`. Not while the Sim ticker is paused (menus keep `silent`). | `cap.siren` / `cap.siren.yelp` |

De-dup: every id the bridge plays (or decides is its own for that event) is claimed for the rest of the frame (`Sfx.Claim`), so the controller copies below are swallowed until they are deleted. They should still be deleted.

## Delete (now duplicated by the bridge) — unity-specialist
| File:line | Code | Why |
|---|---|---|
| HudPresenter.cs:89 | `sfx.Play(e.From == RaidText.FromDealer ? "textDex" : "textOther");` | bridge plays texts (and uses `dex` as Dex, which this line misses) |
| HudPresenter.cs:92-94 | the whole `case SimEventKind.Sound:` sound passthrough (and `_skipSound`) | bridge maps cues, barks and `bad`/`win` |
| HudPresenter.cs:106 | `_x.Sfx.Play("starsCleared");` (keep `_x.View.OnStarsCleared()` only if WorldView keeps its timer; see below) | bridge |
| HudPresenter.cs:108 | `_x.Sfx.Play("alert");` | bridge (stinger on the beat instead) |
| HudPresenter.cs:113 | `copHey`/`alert` on `PoliceText.Stop` | bridge (at the stopping cop) |
| WorldView.cs:233-239 | `_lostMusicT`, `SetMusicState`, `SetSuspicion`, `SetSirenAt(null)`, `SetAmbienceAt` in `TickMood` (keep `Intensity`) | bridge owns music, siren, ambience; `OnStarsCleared` can go too |
| SnowGame.cs:255 | `if (dealer.Arrested) _x.Sfx.Play("alert");` | bridge plays `alert` on the `dealer.jailed` text |

## Remaining direct call sites only a Game controller can make
Existing and correct (keep): CombatController.cs:70 `uiDeny`, :113 `empty`, :126-127 `reload`, :134 `shot`, :172 `fistWhoosh`, :207/:213 `hurt`; WeaponFeel.cs:218 `impactMetal`/`impactConcrete`, :233 `punchKO`/`punchHit`, :236 `headshot`/`hitmark`, :237 `kill`; PlayerMotor.cs:94 `PlayFootstep`; CopDirector.cs:224 `searchFound`, :229 `searchClean` (legacy `ResolveStop` passes no event queue), :336/:399 `copShot`, :340/:404 `nearMiss`, :406 `punchHit`; HudPresenter.cs:226 `phoneOpen`/`phoneClose`, :253 `equipPistol`/`equipFists`; InteractionSystem.cs `cash`/`pop`/`pack`/`uiDeny` (192-298); M1Driver.cs:44-45 `pack`/`uiDeny`; SnowGame.cs:151 `SetMusicState("silent")`, :174 mute.

To add (no Sim event exists for these):
| File:line | Id | Call |
|---|---|---|
| WeaponFeel.cs:233 (punch path) | `punchWall` | `PlayAt("punchWall", hit.point)` when the swing hits a wall within 1.2 m and no target |
| CombatController.cs:207 / CopDirector.cs:406 (robber or cop melee hits you) | `playerPunched` | `Play("playerPunched")` instead of `hurt` for melee |
| HudPresenter.cs:238-243 | `uiNav` | replace `click` with `uiNav` (same clip, its own name) |
| HudPresenter.cs:245 | `uiSelect` | replace `pop` |
| HudPresenter.cs phone back/close key | `uiBack` | `Play("uiBack")` |
| InteractionSystem.cs:231/246/254/263/281/286/298 | `register` | `cash` is fine for income; use `register` for purchases (246 bag, 231 garage, 281/286 Lefty; 281 can stay silent: the bridge plays `pistolBuy` on `note.pistol.bought`) |
| InteractionSystem.cs:277-288 (Lefty door) | `shopDoorBell` / `shopDoorShut` | `PlayAt(id, doorPos)` on entering / leaving Lefty's |
| sale view (SaleModel/InteractionSystem) | `saleOffer`, `haggleUp`/`haggleDown` | `Play`; haggle `Play(id, 1 + 0.04f * steps)` |
| robbery (CopDirector/WorldView NPC) | `robStart` / `robGrab` / `robFlee` / `robRecovered` | `Play` / `PlayAt(robber)` / `PlayAt(robber)` per step / `Play` |
| CopDirector stop timer (0.3, 0.8, 1.2 s) | `searchPat` | `Play("searchPat")` |
| CopDirector backup spawn | `copRadio` | `PlayAt("copRadio", cop)` (bridge already covers `Dispatch`; skip if both fire) |
| hide ring (HudPresenter/WorldView) | `hideEnter`, `hideTick` (pitch 1.0/1.06/1.12/1.19), `hideBroken`, `StartLoop`/`StopLoop("hideLoop")` | as in part 1 |
| dialogue view | `talkBlip` | `PlayTalk(speakerId)` per line |
| Autosaver / load | `saveChime` / `loadChime` / `saveFail` | `Play` (bridge covers `Saved` events only) |
| menus (MenuModel views) | `uiNav` / `uiSelect` / `uiBack` / `uiDeny` | `Play` |

Captions for controller sounds (Captions API in `Game/Audio/Captions.cs`, reached as `_x.Sfx.Captions`):
| File:line | Call |
|---|---|
| CopDirector.cs:336, :399 (`copShot`) | `_x.Sfx.Captions.PushAt("cap.gunshot", pos, true)` |
| CombatController.cs:134 (`shot`) | `_x.Sfx.Captions.Push("cap.gunshot.you")` (optional; most players know they fired) |
| CopDirector.cs:340, :404 (`nearMiss`) | `_x.Sfx.Captions.PushAt("cap.nearMiss", pos, true)` |
| wherever the legacy whistle plays | `_x.Sfx.Captions.PushAt("cap.whistle", copPos, true)` |
| robbery start / shop door | `cap.robbery` / `cap.shopDoor` |
