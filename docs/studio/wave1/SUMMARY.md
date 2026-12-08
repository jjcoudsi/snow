# Wave 1 summary (producer, saved by the orchestrator)

**The plan.** SNOW becomes a friendship comedy with fair cops, built in six milestones. M1 "Fists and $200" (v0.1.0) is a 30-45 minute climb: Dex fronts you a bag of Street Cut, you hustle strangers with haggling, keep three regulars, dodge cops you can always read, buy a pistol from Lefty, and save/load anywhere calm. Wave 2 first moves the rules out of `SnowGame` into a Unity-free `Sim/` layer with dotnet tests, ports raids with their bugs fixed, and keeps the game playing the same. Wave 3 then builds M1 in 27 owned tasks, each checked by someone else. Detail: `docs/GAME_PLAN.md`, `docs/ROADMAP.md`, `docs/ARCHITECTURE.md`, `docs/BUGS.md`. Nothing has been compiled; feel and look items need a Unity test by James.

## Biggest decisions
1. No game over. Strikes and Vince's deadline are deleted. Getting caught costs the product you carry, 30% of dirty cash (never below $50) and 6 game hours. You keep the pistol and clean cash. When you're broke, Dex always fronts again.
2. Dex front: 1 Street Cut bag (4 packs), $150 owed by Day 2 22:00. Paying late costs interest and lost supply, never a game over.
3. Fair police: each cop has his own awareness meter shown as an eye icon; stars come only from what a cop saw, max 3 in M1; cops search your last known position; hiding takes 10/18/28 s; "Known" clears with an outfit change or Pike's $150 fee.
4. Regulars: Skater Jo (adult), Brenda, Old Walt. Trust 0-100, shown as 5 pips.
5. 24h clock at 15 real minutes per day, sleep at the motel, Lights Out from midnight.
6. Tech: Unity-free Sim, 20 Hz fixed tick, saved seeded RNG, money as whole dollars, hand-written JSON saves with atomic writes, UI Toolkit HUD, Input System only, key rebinding in M1.
7. Raids are ported and fixed but off until M4. Linear colour waits for M2. Product names and stars stay as James wrote them.

## Top 10 bugs (all fixed or made moot in M1)
1. C1 raid cops never fight back
2. C2 a wiped raid squad still seizes the stash and gives a strike
3. C3 softlock when broke
4. C4 fixed-seed, unsaved RNG
5. H1 cops stuck on corners
6. H5 strikes / game over
7. H6 instant wanted without line of sight
8. H10 per-frame garbage
9. H11 frame-rate-dependent timers
10. H12 float money and negative spend

## In M1
Dex opening and front; street selling with 4 buyer types and haggling; Street Cut and Beach Powder, mix 1-6, free packing; 3 regulars with orders and trust; police with per-cop suspicion, 1-3 stars, escape, Known, Pike bribe; fists and a $400 pistol, knockouts, everyone hittable; 24h clock, sleep, pass out, getting caught; save anywhere calm with 3 slots + 2 autosaves; UI Toolkit HUD, 5-app phone, menus, settings with rebinding and accessibility options; code-synth music and 58 SFX; motel interior, outfits, cop look fix, mood post-processing; 5 street events; dev panel, balance runner, v0.1.0 build.

Not in M1: raids, Marco in person, Rock/Fishscale, the garage, 4-5 stars, cars, crew, Linear colour, gamepad.

## Questions for James
1. Add the free Unity packages AI Navigation 2.0.17, Test Framework and an IDE package? Recommended: yes.
2. Company and product name for the save folder? Recommended: product "SNOW", company = your studio name. It is permanent once saves ship.
3. Rock and Fishscale are real slang: keep or rename before M2? Recommended: rename only those two.
4. Which GPU/PC do you test on? Recommended: tell us; otherwise we budget for a GTX 1660-class card at 1080p/60.
5. Is code-made music OK for M1? Recommended: yes; recorded stems can replace it from M2.
