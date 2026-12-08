# audio-director — Wave 1

**Summary**
1. Bayview sounds like a sunny surf-pop postcard: one 120 BPM grid in E, a "Snowcap jingle" leitmotif, and vertical stems that pile up from beach-radio calm to a surf-guitar police chase without ever turning into trap menace (pillar P1, Sunny Side).
2. M1 stays 100% synthesized in code. The music is rendered at startup into looping stem clips that play in sync, so self-made `.ogg` stems can replace them later with no system change. No paid assets. CC0 files are a fallback only, and each one is logged.
3. `Sfx.cs` is solid for weapons, but it has no music, no ambience, no barks, a 2-voice UI pool that drops alerts, 2D "sirens" that don't show where the cops are, and one `bad` sting used for 10+ different events. These fixes are in the M1 list below.

## 1. Sound identity
| Element | Rule |
|---|---|
| Palette | Twangy spring-reverb guitar (Karplus-Strong pluck + tremolo), round bass, shaker and rim drums, bright organ, ukulele-ish plucks. Synthetic but warm. No 808s, no distorted trap bass. |
| Key / tempo | E major at 120 BPM in 4/4, 8-bar loops (16 s). Roam uses I-bVII-IV-I. Chase uses the minor (Em-C-D-B). Everything stays on one grid so every layer is beat-locked. |
| Leitmotif | **Snowcap jingle**: 4 notes (B-E-G#-B), used for the cash sound, the phone ringtone, the depot radio ad and the boardwalk radio. In minor, played fast on tremolo guitar, it becomes the chase motif, so the town's soda jingle turns into the cop music. It must be original: no quotes of real surf standards and nothing from other games. |
| Cops | Comic but readable: whistle, a "woop" siren sweep, radio squelch. Downed cops get a cartoon **KO** (dizzy "boing" plus tweet), never the red `kill` sting (creative-director R2). |
| Space | Bright and dry outdoors with a short slap echo off buildings. Interiors are muffled. Alleys have a close, tight reverb. |

## 2. Music states and stems
There are eight stems, all playing all the time, sample-locked (`PlayScheduled` on one DSP clock). Each state only sets their gains.

| Stem | Content |
|---|---|
| S1 Bed | Organ/pluck chords (major). Swaps to a minor voicing when **Known** |
| S2 Bass | Walking bass. A driving 8ths variant plays from 1 star |
| S3 Kit-lite | Shaker, rim, soft kick |
| S4 Lead | Surf guitar melody (jingle-based). In roam it plays every other loop |
| S5 Tension | Muted palm-chug on 8ths plus a low pulse (replaces the `pulse` beep) |
| S6 Kit-full | Snare, toms, double-time hats |
| S7 Chase lead | Tremolo-picked minor jingle plus organ stabs |
| S8 Heavy | Fuzz guitar, gang-shout hits, timpani-like booms (4-5 stars) |

| State | S1 | S2 | S3 | S4 | S5 | S6 | S7 | S8 | Notes | Scope |
|---|---|---|---|---|---|---|---|---|---|---|
| Roam, day | 0 | 0 | -3 | -6 | off | off | off | off | Night: S3 off, S1 -3, +2 dB crickets bed | **M1** |
| Suspicion (meter 1-99) | 0 | 0 | -6 | -12 → off | 0 → -6 by meter | off | off | off | Low-pass on music 8k → 2k as the meter fills, plus the per-cop rising tick SFX (UX) | **M1** |
| Search ("Stop!") | -6 | 0 | off | off | 0 | off | off | off | Whistle stinger, rim-only bar | **M1** |
| 1 star | -6 | 0 (driving) | off | off | -3 | -3 | off | off | Stinger on the next beat | **M1** |
| 2 stars | -9 | 0 | off | off | -6 | 0 | -3 | off | Cars add 3D siren loops | **M1** |
| 3 stars | -12 | 0 | off | off | -6 | 0 | 0 | -9 | Armed response: 3-hit brass stinger | **M1** |
| 4-5 stars | off | 0 | off | off | -6 | 0 | 0 | 0 (5★ +2 dB, S1 shouts) | Full war | M2 |
| Hiding (stars grey, ring filling) | off | -6 | off | off | -9 | off | off | off | Music LP 800 Hz, sirens pass by in the world, heartbeat pulse speeds up as cops near the ghost marker | **M1** |
| Lost them | — | — | — | — | — | — | — | — | Replace the `win` arpeggio with a 1-bar resolve lick on the next downbeat, then roam | **M1** |
| Known | 0 (minor) | 0 | -6 | off | -15 | off | off | off | 2-note "they remember you" motif when a cop sees you while Known | **M1** |
| Raid warning | -6 | 0 | off | off | -3 | off | off | off | Scanner squelch, ticking clock percussion | M1 (only the warning exists) |
| Raid fight / burned move-out | — | — | — | — | — | — | — | — | Fight = 3★ mix. Move-out = S5 + accelerating clock (+10% hat rate per 25% of the timer) | M4 |

**Transitions**
- **Up:** on the next beat (max 0.5 s), 0.25 s fade in, with a 1-beat stinger. Escalation must be heard immediately (fairness).
- **Down:** on the next bar (max 2 s), 2-bar (4 s) fade out. Hysteresis: a state must hold for 6 s before music drops a level, so it doesn't flap at the edge of a cop's sight cone.
- Driven by one `MusicState` enum set from gameplay (stars, meter, hiding, Known). Audio never reads `intensity` floats directly.

## 3. Mix, buses and ducking
Priority when voices or loudness compete:
1. Threat cues (whistle, "Stop", siren onset, near-miss, incoming fire, hurt)
2. Player weapon / fists
3. Dialogue barks
4. Phone and UI
5. World SFX
6. Ambience
7. Music

| Bus | Ref level | Voices |
|---|---|---|
| Music | -20 LUFS-S | 8 stems + 1 stinger |
| Ambience | -26 LUFS-S | 3 beds + 6 point emitters |
| World 3D | peaks -6 dBFS | 16 (keep) |
| Player | shot peak -1 dBTP | 4 → 6 |
| UI | -18 LUFS-S | 2 → 6 |
| Alerts (new) | -14 LUFS-S | 2, never stolen by UI |
| Dialogue/barks | -16 LUFS-S | 2 |

Session target: about -16 LUFS integrated, true peak -1 dBTP.

| Trigger | Ducks | Depth | Attack / hold / release |
|---|---|---|---|
| Player shot | Music, Amb | -6 dB | 0 / 80 ms / 350 ms (existing values) |
| Cop shot within 40 m | Music | -2.5 dB | same |
| Dialogue bark | Music -8, Amb -4, World -3 | — | 50 ms / bark length / 400 ms |
| Phone buzz | Music | -3 dB | 0.6 s |
| Phone open | Music -6, World and Amb LP 2.5 kHz | — | 150 ms in/out |
| Stinger | Other music stems | -4 dB | stinger length |
| Player hurt | World LP 1.5 kHz | — | 300 ms |

During 2+ stars, text pings are queued and only the buzz plays. Barks are never ducked by music.

Implementation: add one **AudioMixer asset** (Music/Amb/World/Player/UI/Alerts/Dialogue groups, exposed volumes for the Settings sliders, ducking via exposed params). It's free and standard. Decision needed from technical-director.

## 4. Ambient beds per district
| District (`Town.cs`) | Bed | Point emitters | Scope |
|---|---|---|---|
| Beach and pier (z > RZ[3]) | Surf wash (LP noise, 8-12 s swell LFO), light wind | Gull chirps, wood creak on the pier, a boardwalk radio playing a lo-fi S1+S4 mix (diegetic tie-in) | **M1** bed + radio. Gulls: synth, CC0 fallback |
| North strip (motel, diner, apts, garage) | Road hum, distant traffic | Motel neon buzz, diner clatter at the door, AC units | **M1** bed + neon |
| Center (park, police, Suds) | Birds, park air | Fountain, police radio squelch near the station, dryer thrum | **M1** bed + fountain + police radio |
| Arcade row (arcade, mall, chapel, depot) | Street walla | Arcade bleeps (low-passed so they never mask UI tones), depot conveyor hum, chapel bell on the hour (time cue) | **M1** depot hum. Rest is M2 |
| Docks (Marco) | Water lapping | Rope creak, a foghorn every 60-120 s | M2 |
| Night (all) | Crickets replace birds; neon gets louder | — | **M1** |
| Interiors / alleys | Room tone, exterior LP 600 Hz / close reverb | — | M2 (alley reverb M1 if hiding spots ship) |

The beach blend is `smoothstep(RZ[3]-10, Shore, z)`. The other districts use nearest-block weights over 3 s crossfades.

## 5. Synthesized vs files
| Option | Pros | Cons |
|---|---|---|
| **A. All code (recommended for M1)** | No license risk, no files, matches the current pipeline | Music quality ceiling; startup cost |
| B. Self-made stems (DAW, James/contributor) as `.ogg` | Best quality, still original | Needs a musician; M2+ |
| C. CC0 library audio | Fast for gulls, crowds, waves | Licence logging, uneven style |

For M1, render the 8 stems × 16 s at startup: about 5.6 M samples, roughly 22 MB as float, mono. Run the pure-math synthesis on a worker thread and do `AudioClip.Create` on the main thread. Startup time needs a Unity test (budget: under 1 s). The stem player doesn't care where the clips came from, so B can swap in later. File naming follows `mus_chase_s7_lead_loop.ogg`, Vorbis q6, 44.1 kHz. CC0 only, logged in `docs/audio-licences.md`. No paid assets without James's approval.

**New M1 sounds** (sound-designer owns the detail): 3-4 punch whooshes plus a separate flesh impact on hit, footsteps on sand/road/wood, whistle, 3D siren loop, KO, phone buzz/ringtone (jingle), text ping, haggle accept/refuse, deal handoff (can rattle), bag/pack, pistol purchase, save chime, star-up/star-down stingers, a "Known" motif, Dex/customer/cop barks (synth "mumble" voices, 3-5 per character type).

## 6. Bugs and mix issues
| ID | Severity | File:line | Steps | Impact | Suggested fix |
|---|---|---|---|---|---|
| AU-01 | Medium | `SnowGame.Play.cs:254`, `Sfx.cs:97` | Empty the mag, then fire | Plays the phone UI `click`. The registered `empty` sound is never used | Play `empty` |
| AU-02 | Medium | `Sfx.cs:63, 151` | Fire | `DuckGain` is never read (no music or ambience exists). Cop-shot ducking ignores distance (fires at 120 m) | Wire to Music/Amb buses; gate cop duck to ≤40 m |
| AU-03 | Medium | `Sfx.cs:70, 84-85, 196` | Headshot-kill, then go WANTED within 0.45 s | The UI pool has 2 voices. `headshot`(36) + `kill`(32) hold both, so `bad`(100) at `Play.cs:577` is **dropped**. Sirens (150) drop during clicks | 6 UI voices plus a separate Alerts pool |
| AU-04 | Medium | `SnowGame.Play.cs:382`, `Sfx.cs:79-81` | Get wanted | Sirens are 2D square beeps at a fixed level, with no direction or distance, so they don't tell the player where the cops are (fairness). `(int)(t*2)%2` sampled every 0.5 s + dt aliases, so the same tone repeats | 3D looping siren per chasing cop/car; the beat moves into the music |
| AU-05 | Medium | `bad` at ~12 call sites (e.g. `SnowGame.cs:288`, `Play.cs:341, 577, 655`) | Be short on cash vs be spotted | The same sting plays for "not enough cash" and "police alert", so the player can't tell threat from denial by ear | Split into `deny` (UI, soft) and `alert` (threat bus) |
| AU-06 | Medium | `SnowGame.Play.cs:479`, `Sfx.cs:98` | Punch air vs punch a cop | One 80 ms noise clip plays on swing, hit or miss. A hit only adds a UI tick. Fists are the M1 weapon | Whoosh on swing (3-4 variants), body thump + slap on hit, whiff on miss |
| AU-07 | Low | `Sfx.cs:129, 138` | Press M mid-gunfight | Mute blocks new sounds, but playing and delayed voices (shells) continue. There are no per-bus volumes | Mixer groups; `AudioListener.pause`/volume |
| AU-08 | Low | `Sfx.cs:380-393` | Any UI tone | Square/saw tones start at full amplitude, so there's a click at onset | 3 ms attack ramp |
| AU-09 | Low | `Sfx.cs:172-179` | — | The distance low-pass is set once at fire time. That's fine for one-shots but wrong for the loops M1 adds | Update loop emitters per frame |
| AU-10 | Low | `Sfx.cs:100` | Walk on sand, road, pier | One step clip for all surfaces | Per-surface sets, 4 variants each |
| AU-11 | Low | `Sfx.cs:81` | Raid warning | The 55 Hz `pulse` is nearly inaudible on laptop speakers | Replace with S5 in the music; add a 110 Hz+ harmonic if it's kept |

All of these need a Unity test to confirm.

## Open questions
1. Is James happy with code-synthesized music for M1, with self-made stems as an M2+ upgrade? Or is there a musician available now?
2. Can we add an AudioMixer asset (technical-director)?
3. Should there be an in-world radio station (Snowcap ads, Pike's scanner) as a later feature, or only the boardwalk radio?

## Depends on
game-designer (star/Known/hiding state definitions), ux-designer (per-cop meter tick, phone states), ai-programmer (cop states for sirens and barks, hearing gunshots), narrative-director (bark lines and the Dex voice), sound-designer (M1 event specs), technical-director/lead-programmer (mixer, `Sim/` split, startup budget), level-designer (district bounds, hiding spots).
