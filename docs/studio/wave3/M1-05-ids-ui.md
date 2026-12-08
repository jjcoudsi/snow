# M1-05 ids: ui-programmer (Game/UI/HudPresenter.cs)

The legacy IMGUI HUD's 49 literals now go through Loc. The ids below are not in en.json yet. They are listed in `LocLintTests.KnownMissing` until the writer adds them.
`ui.legacy.*` text is the old screen's English as it was. It is deleted with the IMGUI HUD at M1-17 sign-off, so it needs no polish.
`ui.stash.garage` and `ui.stash.motel` are shared with unity-ui-specialist's `Game/UI/Views/ViewKit.cs`.

Reused existing ids: `ui.pause.title`, `cop.search.hud`, `ui.title.name`, `ui.title.tag`, `hud.compass.n/e/s/w`, `hud.reloading`, `hud.ammo`, `name.dex`.

Also requested, from M1-16 (borrowed ids until added): `ui.slot.autoLoadOnly` "Autosaves can only be loaded.", `ui.save.blocked.raid` "Can't save during a raid.", `ui.save.blocked.busy` "Can't save right now."

Paste-ready for en.json:

```json
  "ui.legacy.app.messages": "Messages",
  "ui.legacy.app.jobs": "Jobs",
  "ui.legacy.app.bank": "Bank",
  "ui.legacy.app.heat": "Heat",
  "ui.legacy.note.text": "{name}: new message",
  "ui.legacy.note.jobSet": "Job set: {job}",
  "ui.stash.garage": "Garage",
  "ui.stash.motel": "Motel",
  "ui.legacy.pause.resume": "P to resume",
  "ui.legacy.over.day": "You made it to day {day:int}. R to restart",
  "ui.legacy.won.cash": "Cash left over {amount:money}. Enter to play again",
  "ui.legacy.wanted": "WANTED",
  "ui.legacy.clickToLook": "Click to look around with the mouse",
  "ui.legacy.phone.key": "Tab",
  "ui.legacy.phone.day": "Day {day:int}",
  "ui.legacy.job.active": "ACTIVE",
  "ui.legacy.jobs.help": "Up / Down, Enter or click: set the job the compass follows",
  "ui.legacy.bank.dirty": "Dirty cash",
  "ui.legacy.bank.clean": "Clean cash",
  "ui.legacy.bank.debt": "Debt left",
  "ui.legacy.bank.next": "Next payment",
  "ui.legacy.bank.nextValue": "{amount:money} · day {day:int}",
  "ui.legacy.bank.bag": "Bag",
  "ui.legacy.bank.bagValue": "{cans:int} cans · {packs:int}/{max:int} packs",
  "ui.legacy.bank.rep": "Reputation",
  "ui.legacy.bank.dexJailed": "in jail",
  "ui.legacy.bank.dexValue": "{count:int} packs · {amount:money}",
  "ui.legacy.heat.suspicion": "Street suspicion",
  "ui.legacy.heat.percent": "{n:int}%",
  "ui.legacy.heat.motel": "Motel stash heat",
  "ui.legacy.heat.garage": "Garage stash heat",
  "ui.legacy.heat.stock": "{cans:int} cans · {packs:int} packs",
  "ui.legacy.heat.strikes": "Strikes {count:int} / {max:int}",
  "ui.legacy.heat.raid": "Raid on the {stash} at {time:clock}",
  "ui.legacy.heat.pike": "Officer Pike takes {amount:money} clean to lose files",
  "ui.legacy.phone.help": "Q / E: apps   Tab: put away",
  "ui.legacy.title.controls1": "Mouse: look (click to lock)   WASD: move   Shift: sprint   Space: jump   C: crouch",
  "ui.legacy.title.controls2": "Left click: shoot / punch   R: reload   1-6: inventory   E: interact   Hold F: pack at a bench",
  "ui.legacy.title.controls3": "Tab: pull out your phone (Q / E: apps, Up / Down + Enter: set the job)",
  "ui.legacy.title.controls4": "P: pause   M: mute",
  "ui.legacy.title.goal": "Pay Vince {amount:money} in {days:int} days. Don't get busted.",
  "ui.legacy.title.start": "Press Enter to start",
  "ui.legacy.summary.title": "End of day {day:int}",
  "ui.legacy.summary.sold": "Packs sold",
  "ui.legacy.summary.soldDex": "{count:int} ({dex:int} by Dex)",
  "ui.legacy.summary.earned": "Earned (dirty)",
  "ui.legacy.summary.laundered": "Laundered",
  "ui.legacy.summary.spent": "Spent",
  "ui.legacy.summary.seized": "Packs seized",
  "ui.legacy.summary.paid": "Paid to Vince",
  "ui.legacy.summary.nothingDue": "nothing due",
  "ui.legacy.summary.cash": "Cash now",
  "ui.legacy.summary.cashValue": "{dirty:money} dirty, {clean:money} clean",
  "ui.legacy.summary.next": "Next: {amount:money} due on day {day:int}",
  "ui.legacy.summary.noMore": "No more payments",
  "ui.legacy.summary.continue": "Stash heat cools overnight. Enter for the next day.",
```

## for unity-specialist

None. ui-programmer edited no file outside `Game/UI/*Presenter.cs` and `Sim/UI/`.
