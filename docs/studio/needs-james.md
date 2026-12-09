# Needs James in Unity (collected during M1; feeds docs/PLAYTEST_M1.md)

- W2-02: after Unity imports, Console shows 0 red errors; Window > General > Test Runner > EditMode: SimAssemblyLoads / SimSmokeTests pass.
- W2-02: commit the generated .meta files and Packages/packages-lock.json.
- M1-19: listen to music states and new SFX; consider Max Real Voices 64.
- M1-19: listen for limiter clicks on heavy fights (no look-ahead); check ambience loudness.
- Design FYI: at high Known (0.9) a 3-star chase can take about 132 s (target band 30-90 s); kept on purpose.
- Input (W2-10): Active Input Handling is now Input System only. Unity will ask to restart the editor; say yes. If Unity rewrote ProjectSettings.asset back to 'Both' while open, set Edit > Project Settings > Player > Active Input Handling = Input System Package (New).
- Render: SnowURP_Renderer now points at URP's default PostProcessData. If the Inspector shows Post-processing data missing, tick Post-processing on the renderer once.
- Pistol (M1-12): M1 data starts the 48-round reserve at 0 and ammo is bought with dirty cash; today's game refilled the magazine free. Pistol will feel scarcer; this follows GAME_PLAN 10.2.
- Design FYI (M1-22): to keep a street beat at least every 120 s, a forced event may repeat inside GAME_PLAN's 8-minute no-repeat window once its own cooldown passes (hard rule only reached 91%). Rolled events still obey 8 minutes.
- Save/load (M1-15): saves don't store the player's position; loading puts you at the motel (saves only happen when calm).
