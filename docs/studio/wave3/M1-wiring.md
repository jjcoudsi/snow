# M1 wiring notes (switching the game from legacy to M1 rules after W2-09)

- Regulars (M1-07): pass a `Regulars` object to OrderBoard with LegacyRules off. Story calls `UnlockByRule("dex_repaid")` and sets `SupplyAvailable`. StreetDeal calls `OnStreetSale(zone, playSec, now)` so Jo can unlock. Police reads the snitch event (Known = max(K, 0.6)).
- Street deals (M1-06): `StreetDeal.Settle` books cash, saturation and `ReportDeal`; caller completes into `PoliceRules.CallerInvestigate`.
- Police (M1-08): `PoliceRules.ForM1(defs, policeRng)`; in M1 mode `CopRecord.Sees` is an output.
- Economy (M1-02): `EconomyRules.FromDefs`; bench packs `PlayerState.PackProduct`.
- dex.winback event puts the regular's id in Cue (HUD needs it).
- RegularsState must be saved (CustomersState.Regulars).
- Day flow (M1-13): every skip calls ITimeSkipListener.OnTimeSkipped; Police applies KnownAfter/StarsAfter from Caught, Known x0.5 on sleep, SuspicionMulBp. PlayerState needs pistol/ammo fields (M1-12).
- Dex (M1-03): delete LegacyRun/LegacyText/strikes/Vince game over when switching to M1; SimHost, HudPresenter, InteractionSystem use them now.
