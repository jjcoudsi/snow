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
