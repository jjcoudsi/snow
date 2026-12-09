# M1 wiring notes (switching the game from legacy to M1 rules after W2-09)

- Regulars (M1-07): pass a `Regulars` object to OrderBoard with LegacyRules off. Story calls `UnlockByRule("dex_repaid")` and sets `SupplyAvailable`. StreetDeal calls `OnStreetSale(zone, playSec, now)` so Jo can unlock. Police reads the snitch event (Known = max(K, 0.6)).
- Street deals (M1-06): `StreetDeal.Settle` books cash, saturation and `ReportDeal`; caller completes into `PoliceRules.CallerInvestigate`.
- Police (M1-08): `PoliceRules.ForM1(defs, policeRng)`; in M1 mode `CopRecord.Sees` is an output.
- Economy (M1-02): `EconomyRules.FromDefs`; bench packs `PlayerState.PackProduct`.
- dex.winback event puts the regular's id in Cue (HUD needs it).
- RegularsState must be saved (CustomersState.Regulars).
- Day flow (M1-13): every skip calls ITimeSkipListener.OnTimeSkipped; Police applies KnownAfter/StarsAfter from Caught, Known x0.5 on sleep, SuspicionMulBp. PlayerState needs pistol/ammo fields (M1-12).
- Dex (M1-03): delete LegacyRun/LegacyText/strikes/Vince game over when switching to M1; SimHost, HudPresenter, InteractionSystem use them now.
- Nav (M1-11): SnowGame/WorldView Start: new TownNavMesh().Bake(_x.WorldMask) then VerifyGraph; SimHost builds SidewalkGraph.BuildTown() once; CopDirector uses PatrolStep/NodesWithin/TryPath (FindPath fallback); retire Town.nodes. Player stands 0.25 m higher on sidewalks (James feel check).
- UI (M1-16): SnowGame/M1-17 drives UiRouter each frame; Sale.Open/SaleOpened/StopStarted/TalkStarted; StreetDeal.Settle when ReadyToSettle. Save PhoneReadMarks; retire StoryState.Unread and Inbox.MarkRead.
- Events (M1-22): build StreetContext and call EventDirector.Tick with Rng.Events each tick; pass drained events to Observe; NoteBeat on street sales; OnChaseEnded when stars clear. Lead: add SimEventKind.Director.
- Data keys (systems-designer): CopBrain already reads `police.force.walkSpeedMps` (1.8) and `police.awareness.noticeMeter` (30). CopAccuracy must add reads for `police.accuracy.missMinDeg` / `missMaxDeg` (4 / 12) into MissMinDeg/MissMaxDeg. OpeningRules.FromDefs must read `tuning.story.uncleRayDebt` (8000) into UncleRayDebt.
- UI views: set HudOwner.RouterDriven = true once UiRouter.Handle is driven; callers for HudOwner.Pip(kind, source) on damage/gunfire/whistle; captions via HudOwner.Captions (sound-designer's Captions feed).
- Captions: bridge sound-designer Captions feed into HudOwner.Captions (Caption(id, speaker)); pip kinds need shape not just colour (ui).
- Settings (M1-18): GameContext.Settings; SnowGame after _x.Sfx = new Sfx(...): _x.Settings = SettingsController.Boot(_x); SnowInput.ClearToggles() in GoTo for non-Play scenes; MenuView/MenuModel rows from SettingsRules.Tabs. Writer: ui.settings.degrees + 31 input.action.<Name>. SettingsData lacks AmbienceVolume.
- Art (M1-20 p2): SnowArt.BuildMotelRoom7 + spawn there after sleep; BuildLeftyDoor/SetOpen at Lefty's spot; outfit colours on FP_Fists/FP_Pistol; product id to Town.SixPack.
