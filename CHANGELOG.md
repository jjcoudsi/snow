# Changelog

All notable changes to SNOW (Bayview Games). Versions follow `MAJOR.MINOR.PATCH`;
`0.x` builds are pre-release.

## [0.1.0] - Milestone 1: Fists and $200

The first milestone build on `feat/empire-m1`. The game now runs on new rules held in a
plain C# simulation (`Assets/SNOW/Scripts/Sim`) ticked at 20 Hz, with a real save system,
a new HUD, and a dev panel. The old prototype rules are gone.

### Gameplay
- New story opening (beats 0-17): Dex gives you a front, you pay him back by a deadline, with
  interest, a once-a-day mercy front and a bond. A stage-2 gate ends the milestone.
- Day flow: 900-second days, a 06:00 reset, sleeping in your bed at Room 7, passing out, and
  "Lights Out". Getting caught or busted has its own outcomes.
- Street deals: buyer types with tells, haggling, walking away, and callers who phone in.
- Three regulars (Jo, Brenda, Walt) with trust levels; they can snitch or be won back, and
  catch up on evenings you skipped.
- Street event director with five events, so the town is rarely quiet for long.
- Combat on the new rules: fists, a pistol and ammo sold by Lefty at the arcade back door.
  Pedestrians and robbers can be hit; robbers drop packs when knocked out.
- Talks and interactions with Dex, Pike and Lefty, the shop, the gate and the bed; Room 7 is
  in the world.
- The town has a baked NavMesh and a sidewalk graph (with a pier lane) for walkers and cops.

### Police
- Perception: awareness, hearing, stop-and-search, wanted stars capped at 3, and callers who
  send a cop to look. Instant wanted needs a clear line of sight.
- Cop brain with 13 states, responders, backup and a stuck watchdog. Cops take a full 0.7 s
  to aim before firing, and knocked-out cops still count toward the cap.
- Escape: last known position, hiding progress, re-sight penalties, and a "Known" level that
  Pike can clear for a fee.
- Raids, stash heat and the dealer were moved to the new rules with their known bugs fixed;
  raids are switched off for this milestone.

### Economy
- New economy: Products A-D, a mix level from 1 to 6, pack pricing, street saturation, and a
  cap on how much dirty money can be laundered per day.
- Wallet, inventory, stash and packing station rebuilt; Dex is paid from dirty money only.
- Orders have ids, expire when late, and each customer has one order at a time.

### UI
- New HUD, phone, sale panel and menus built in UI Toolkit from code (F9 switches to the old
  fallback HUD).
- One caption lane with direction marks; danger captions raise matching edge pips, each kind
  with its own shape.
- Settings screen with key rebinding; outlines, contrast and opacity improved after an
  accessibility review.
- All player-facing text moved to string ids (865 ids) with plurals and a pseudo-locale.

### Audio
- Rewritten sound: code-made music states, ducking, footsteps by surface, 92 sound ids.
- Code mixer with 8 buses, a master limiter, ambience beds and volume settings.
- Game events drive sounds, music, sirens and captions.

### Art and look
- First-person fists, product six-packs with colour bands, motel Room 7, Lefty's door,
  counter and nook, cast looks and outfits.
- Mood director owns the lighting: code-built post-processing profiles, golden hour fade,
  pooled siren light. Camera shake follows the shake setting.
- Assets exported from Blender through a budget check (triangle and landmark limits).

### Save
- Save format v1: slots, rolling autosaves taken only at calm moments, a `.bak` fallback,
  repair of bad values, a money cap, and refusal of saves from newer versions.
- Load and continue from the menu.

### Tools and tests
- Plain C# test project for the simulation (`tests/run.cmd`) and a shadow compile against
  the installed Unity DLLs (`tests/shadow-compile.cmd`), including an asmdef parity check.
- F1 dev panel (editor and development builds only) with text commands; every story beat
  can be reached from it.
- EscapeLab: a headless escape simulator (6 bot habits x 1,000 runs) and a bot that plays
  the opening to the stage-2 gate.
- Text lint that checks ids, placeholders and hardcoded strings.
- Input System only; all controls come from `Snow.inputactions`.
- Project set up with assembly definitions, free packages only, company Bayview Games.

### Removed
- The old prototype rules: strikes, the Vince game over, the old run loop and its 26 unused
  strings. Milestone 1's debt and day rules replace them.
