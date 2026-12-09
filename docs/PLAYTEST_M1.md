# SNOW M1 playtest (for James)

Branch `feat/empire-m1`, version 0.1.0. Allow about 30-45 minutes for Part B, plus 20-30 minutes for the focused checks in Part C.

**How to use this list:**
- Tick a box only when the expected result happened.
- If a box fails, write what you saw next to it, take a screenshot (Win+Shift+S), and copy any red Console line.
- Every failure goes back to QA, which reopens the matching bug (the id is in brackets).

**Timing:** one game day is 15 real minutes, so 1 real second is about 1 game minute. The day starts at 08:00.

Keys (rebindable): WASD move, Shift sprint, C crouch, E interact, hold F pack, Z/X mix down/up, Q walk away, Tab phone, 1-4 hotbar, R reload, Esc back/menu, P pause, F1 dev panel, F9 fallback HUD.

---

## Part A: Open the project (about 10 min)

### Step 1. Open in Unity 6000.6.12f1 and check the Console
- [ ] Open the `snow` folder in Unity Hub with **6000.6.12f1**. If it asks to restart for the Input System, click **Yes**.
  - Expected: the import finishes and `Assets/Scenes/SNOW.unity` opens.
- [ ] Open **Window > General > Console** and clear it. Turn on the red (error) filter only.
  - Expected: **0 red errors.** Yellow warnings are fine. Known ones: `Unity.AI.Navigation` resolving on first focus, and `FindObjectsSortMode` is obsolete (`Sfx.cs:858`).
- **If you see red errors:**
  1. Click the first one. Copy the full text (right-click > Copy), including the file and line.
  2. Do **not** edit code and do **not** press Play. Send QA the text and a screenshot of the Console.
  3. If the error is `The type or namespace 'AI' / 'NavMeshSurface' could not be found`: open **Window > Package Manager**, check that *AI Navigation 2.0.17* is installed, wait for the recompile, then clear the Console and check again.
  4. If the error mentions the Input System: go to **Edit > Project Settings > Player > Active Input Handling** and set it to *Input System Package (New)*, then restart Unity.
  5. If the Inspector shows "Post-processing data missing" on `SnowURP_Renderer`: tick Post-processing once.
- [ ] Optional: **Window > General > Test Runner > EditMode > Run All**.
  - Expected: all green (SimAssemblyLoads, SimSmokeTests).

### Step 2. Commit anything Unity generated
- [ ] In GitHub Desktop (or `git status`), look for new or changed `.meta` files, `Packages/packages-lock.json`, `ProjectSettings/*`, or `Assets/Scenes/*`.
  - Expected: either nothing changed, or only files of those kinds changed.
- [ ] Commit them as **"chore: Unity-generated meta and settings"** and push.
  - Do not commit `Library/`, `Temp/`, `Logs/` or `UserSettings/`. These are git-ignored, so they should not show up at all.

---

## Part B: Guided M1 play-through (30-45 min)

Press **Play**, click the Game view to lock the cursor, and choose **New Game**. Keep the Console visible.

**Timing goal:** this run should reach the stage-2 gate within 30-45 minutes without the dev panel. Note your real time at each section.

### B1. Wake in the motel (Day 1, 08:00)
- [ ] You start in Room 7, facing into the room.
  - Expected: warm room light, no sun leaking through the walls, and the brass "7" readable on the door.
- [ ] Look at the HUD.
  - Expected: dark panels with snow-coloured text, $200 dirty, the clock at 08:00, and a job "Meet Dex".
  - If text is black or panels are white, the UI tokens did not resolve (M1-17).
- [ ] Opening texts arrive on the phone.
  - Expected: a text sound plays and the badge count rises. Tab opens the phone; arrows and Enter read the texts; Tab or Esc closes it. Q and the arrows don't move anything in the world while the phone is up.
- [ ] Try the wardrobe in Room 7 (E).
  - Expected: your outfit changes. The FP fists' sleeve colour changes: starter orange, then beach teal, then hoodie violet.
- [ ] Try the bed (E) before 20:00.
  - Expected: a "too early" prompt, and no sleep.

### B2. Dex intro and the front [N1]
- [ ] Walk to Dex in the motel lot. Press E.
  - Expected: a talk opens, Dex speaks, and you get two reply choices. **No "hire Dex" prompt.**
- [ ] Walk away in the middle of the talk, then come back and press E again.
  - Expected: the intro is offered again [M1-04 F1].
- [ ] Finish the talk with either reply.
  - Expected: Dex fronts the bag: 4 packs at mix 3, $150 owed, due Day 2 22:00. The job changes to sell and pay Dex. An autosave note appears.
- [ ] Press E on Dex again straight away.
  - Expected: he won't take payment before Day 2 13:00 and says so. He offers Street Cut bags from his shop.

### B3. First sale and Steve
- [ ] Walk to a street (the boardwalk is busiest). Wait for Sandals Steve, or any buyer, to walk up.
  - Expected: a hint points you to a buyer, and a buyer actually comes [wiring M2].
- [ ] On the sale panel, pick an ask and offer it.
  - Expected: the panel reads the buyer, then Sold, Countered or Walked. A sale adds dirty cash and a "sale" note.
  - Expected: you are free to move once the panel closes.
- [ ] Open another sale and press **Q**.
  - Expected: the panel closes and you can move [M1-16 F1].
- [ ] If a caller rolls ("calls the cops"), let it dial, then walk away.
  - Expected: the panel closes and you can move. Saving is blocked only while the call is still running.
- [ ] Pack more: at the motel bench, hold **F**, and use Z/X to set the mix.
  - Expected: packs are added. Mix can't go below 1. With no cans you get a deny sound.

### B4. Robbers and fists [H18, H16]
- [ ] When a robber grabs a pack, chase and punch them until they drop.
  - Expected: the hits land, and the KO'd robber drops your packs as loot. Pick it up with E.
- [ ] Punch a pedestrian.
  - Expected: they react or take the hit. If a cop sees it, you get stars.
- [ ] Click to lock the cursor while facing a cop.
  - Expected: that click does **not** punch [H16].
- [ ] Punch through a wall or fence.
  - Expected: no hit.

### B5. Regulars and orders
- [ ] Keep selling on the boardwalk. After about 6 minutes, Skater Jo unlocks (guaranteed by the 3rd sale).
  - Expected: you get a text from Jo, and orders start arriving on the phone.
- [ ] Deliver one order on time to the drop marker (E).
  - Expected: money comes in, trust goes up, and the order leaves the list.
- [ ] Let one order expire.
  - Expected: one miss penalty only. The order does not stay forever.

### B6. Cops, escape and getting caught
- [ ] Walk past a patrol cop holding product in hand.
  - Expected: an eye icon fills over his head. He calls "Hold it". If you sprint within about half a second, you still get a moment before the star [M1-08 F2].
- [ ] Get 1-2 stars, then break line of sight (round a corner, go indoors).
  - Expected: the stars go grey, cops sweep the last known spot, and you escape in roughly 30-90 s.
  - Expected: the mood fades darker and back over about 1.2 s, with no pop.
- [ ] While wanted, change outfit at the Room 7 wardrobe unseen.
  - Expected: escape gets faster **once** per episode. Changing again does not drop the stars instantly [M1-09 F1].
- [ ] Watch the cops chase.
  - Expected: they follow the sidewalks and corners and don't stick on buildings. A stuck cop recovers within about 3 s [H1].
  - Expected: cops and the player stand on the kerbs, not in them [H19].
- [ ] With 2+ stars, look at the siren glow.
  - Expected: red/blue alternates about twice a second, not a strobe [H22].
- [ ] Let a cop catch you, once.
  - Expected: a caught/busted outcome. You wake at the police station or the motel with the loss applied. There is no game over.
- [ ] Optional: pay Pike at the police station (E).
  - Expected: Pike takes the fee, or says "not known" at 0 Known and charges nothing.

### B7. Night and sleep (Day 1, after 20:00)
- [ ] Optional: launder at a Snowcap machine (E).
  - Expected: the prompt shows dirty in and clean out at about 85%. There is a cap per machine per day.
- [ ] Sleep in the Room 7 bed after 20:00.
  - Expected: the screen skips to Day 2 08:00, you wake in Room 7, and an autosave note appears.
  - Expected: no visible snap in sky or sun colour.
- [ ] Before sleeping, look at the street at night.
  - Expected: it reads as dark and warm, not grey, and cops can still be picked out at about 40 m.

### B8. Day 2 payback after 13:00
- [ ] Before 13:00, press E on Dex.
  - Expected: he refuses payment (his "too early" line). The shop still works.
- [ ] After 13:00, press E on Dex and pay the $150 (part payments are allowed).
  - Expected: you pay from dirty cash only. On payoff you get the payback talk and an autosave. Brenda, Old Walt, Beach Powder and Lefty unlock (texts arrive).

### B9. Lefty's pistol
- [ ] Go to Lefty's nook at the arcade back door.
  - Expected: you can see the lit pistol from the alley at 3-5 m, "STAFF ONLY" reads correctly, and you can't wedge yourself behind the annex.
- [ ] Press E. Buy the pistol ($400 dirty), then ammo ($15 for 12 rounds).
  - Expected: hotbar slot 2 unlocks. Before you buy it, 2 and the mouse wheel skip that slot [H17].
- [ ] Fire at a wall.
  - Expected: a tracer, a puff and a recoil kick. R reloads.
- [ ] Fire near a cop.
  - Expected: stars, and a gunfire pip pointing at the source.

### B10. Stage-2 gate
To open the gate you need: Dex repaid, one regular at trust 40 or more, and Day 2 or later.

- [ ] Deliver to a regular until they reach the Regular tier.
  - Expected: beat 17 fires once (a story text).
- [ ] After 17:00, go to Dex's lot and press E.
  - Expected: the sunset gate talk, then a choice, then **"Chapter one done"**.
- [ ] Before talking: save, quit to the menu, Continue, then talk to Dex.
  - Expected: the gate talk is still offered [wiring C2].
- [ ] Record your total real time to the gate: ______ min.
  - Target: 30-45. If it is under 20 or over 60, tell QA.

**Repeat Part B 3 times** (the M1-27 done bar), with different play styles: careful, greedy, fighty.
- Run 1: ____ min
- Run 2: ____ min
- Run 3: ____ min

---

## Part C: Focused checks

### C1. Settings and rebinding [N2, H21, M1-18]
- [ ] Esc > Settings.
  - Expected: tabs (Controls, Audio, Video, Accessibility), rows with values, Up/Down to move, Left/Right to change values.
- [ ] Bindings page: rebind Interact (E) to G.
  - Expected: "Press a key, Esc to cancel" appears. Interact then works on G, and prompts show "G".
- [ ] Stop Play, press Play again.
  - Expected: G still works. `settings.json` in `persistentDataPath` holds the override.
- [ ] Rebind E to F (Pack's key).
  - Expected: a conflict prompt. Swap gives E→F and Pack→E. Cancel changes nothing.
- [ ] Start a rebind and press Esc.
  - Expected: nothing changes, and the keys work again.
- [ ] Rebind Fire to the middle mouse button.
  - Expected: firing works on it. Then use **Reset all keys**.
- [ ] Turn on Invert Y and change sensitivity.
  - Expected: both apply live.
- [ ] Set FOV to 100.
  - Expected: the view is wider.
- [ ] Set head-bob to 0.
  - Expected: no bob.
- [ ] Set camera shake to 0%, then punch and fire.
  - Expected: **no** camera shake or kick [N4].
- [ ] Turn on Reduce flashing.
  - Expected: sirens hold steady purple, and the HUD damage edges fade instead of flashing.
- [ ] Move each volume slider.
  - Expected: each changes only its own sound (master, music, SFX, UI, voice).
- [ ] Set UI scale to 0.8, then 1.5.
  - Expected: the HUD resizes and nothing is clipped.

### C2. Captions and pips [N3, N5]
- [ ] Turn captions on and set the size to large.
  - Expected: whistle, siren, gunshot and "called the cops" sounds show a caption line, up to 3 lines, with a direction mark.
- [ ] Turn captions off.
  - Expected: the lane is empty.
- [ ] Take fire from your left.
  - Expected: a damage chevron points left, and the gunfire pip is a different shape (burst). The whistle and siren pips have their own shapes too.
- [ ] Look at the crosshair against snow or white walls.
  - Expected: it is visible (it has an ink outline).
- [ ] Press F9 twice.
  - Expected: it switches to the fallback HUD and back, and the phone works in both.

### C3. Save and load [M1-15, wiring H1]
- [ ] Esc > Save to slot 1 while calm.
  - Expected: the slot shows "Day N · HH:MM · $X".
- [ ] Try to save with stars, or during a sale or call.
  - Expected: Save is greyed out, with a reason.
- [ ] Load slot 1.
  - Expected: the same money, bag, day, time, trust and outfit. You load in at the motel (position is not saved, by design). Health is kept.
- [ ] Quit Play, press Play again, and choose Continue.
  - Expected: the newest save or autosave loads.
- [ ] Load while a caller was dialling, then try to save.
  - Expected: saving works [wiring H1].
- [ ] Optional: copy a save, damage a few bytes in a text editor, then load it.
  - Expected: the game refuses the save or falls back to the `.bak`, with no crash.

### C4. Art and look in URP [M1-20, M1-21]
- [ ] Run **SNOW > Art > Check Tri Caps**.
  - Expected: "all within caps", and no "over budget" errors after reimporting `Resources/Art`.
- [ ] Visit Dex, Jo, Brenda, Walt, Lefty, Pike and a patrol cop. Dev `tp <spot>` gets you there fast: `tp dex`, `tp pike`, `tp arcade`.
  - Expected: colours match the renders, Pike is bigger than a patrol cop, and the cop can be picked out by his cap at 40 m.
- [ ] Look at the product.
  - Expected: Street Cut has a kraft carrier, Beach Powder has an orange band. Contraband lids are hot pink in hand, on the bench and in the machine.
- [ ] Look at Lefty.
  - Expected: his apron reads as cloth, with no clipping.
- [ ] Optional night check: use dev `time 22:00` and `stars 3`.
  - Expected: you can still read the street, doors and cops, and the vignette shows no banding.

### C5. Audio [M1-19]
- [ ] Walk through the music states: roam, suspicion, search, 1-3 stars, hiding, lost.
  - Expected: the music goes up on the beat, comes down after about 6 s, and stays in sync after 10+ minutes.
- [ ] Listen for the siren.
  - Expected: it sounds like it comes from its source, and fades with distance.
- [ ] Open the phone.
  - Expected: the music ducks and the world sounds muffled.
- [ ] Walk from the beach to the town centre.
  - Expected: the ambience blends smoothly.
- [ ] Hold a heavy firefight with 3 cops.
  - Expected: no clicks or dropouts.

### C6. Performance on the GTX 1660 at 1080p [H10, M1-26]
- [ ] Make a development build (Build Profiles > Windows, with Development Build and Autoconnect Profiler on). Turn VSync off and run at 1920x1080 fullscreen on Ultra.
- [ ] Scene A: a quiet walk at noon (motel, Fountain Square, pier, motel) for 60 s.
  - Expected: main thread median under 16.6 ms, and GC Alloc for `HudOwner.LateUpdate` at 0 B.
- [ ] Scene B: dev `stars 3`, then sprint from the police station to the pier while firing 3 mags so backup spawns.
  - Expected: 60 fps median.
  - Click the tallest spike in the Profiler and note what is under it, and its ms: ______. (`Person.Make` or `Instantiate` means M1-26 H3; `GC.Collect` means H2.) **A spike over 16 ms reopens perf H3 as High.**
- [ ] Rendering module in scene B.
  - Note batches, SetPass calls and shadow casters: ______.
- [ ] Scene C: pack 8 packs, then do a full Dex talk.
  - Note the GC KB per frame: ______.
- [ ] Scene D: from launching the exe to being able to move.
  - Note: ______ s.

### C7. Dev panel smoke (F1)
- [ ] Try `help`, `cash 500`, `stars 2`, `time 17:00`, `skipto 16`, `give pistol`, `tp dex`.
  - Expected: each one works. After `give pistol`, the pistol can fire.

---

**Report back:** this file with the boxes ticked, the times, the Profiler numbers, and any screenshots and Console text. QA then closes the M1-27 sign-off or reopens bugs.
