# M1-05 Loc lint: literal player-facing strings and id report

Owner: localization-lead. Test: `tests/Snow.Sim.Tests/Text/LocLintTests.cs`. Snapshot 2026-12-08, `feat/empire-m1` working tree, with other agents mid-edit (counts moved 117 to 129 during the run).

Scope: `Assets/SNOW/Scripts/**/*.cs` except `Sim/Text/` (Loc itself), `Editor/`, `Game/Debug/` and `Sim/Dev/` (dev tools), log calls, exceptions and parse errors. A literal counts if it has two real words, or is a capitalised word passed to a UI call (`Label`, `Button`, `Note`, `Say`, `Sign`, `Text`, ...) or a `name =`/`title =`/`text =` field. Mark a deliberate non-player literal with a trailing `// loc-ok: <reason>`.

**Ratchet: `LiteralRatchet = 129`** (M1 exit: 0). Lower the constant in the test whenever a fix lands; the test prints the new count. Interpolated holes show as a space, and a phrase split by `+` shows as several entries on one line.

Owners per ARCHITECTURE §9. To fix: the writer adds the id to `Resources/Data/strings/en.json`, then the file owner swaps the literal for `Loc.T("id", args)` (Game side) or passes the id up from Sim.

## 1. Literals by owner (129)

### ai-programmer (1)

Search-found note: swap for a `note.*` id (the writer may need to add one with `{strikes:int}`; `cop.search.found.*` are the barks).

- `Game/Police/CopDirector.cs:196` "They found the special cans. Seized. Strike "

### engine-programmer (20)

`Town.cs`: shop signs. `place.*` covers most names (motel, palmApts, arcade, stripMall, chapel, seaview, depot); taglines need new `sign.*` ids. If world signs stay English by design, mark each `// loc-ok: world sign art` and note it in ROADMAP. `Sim/Save/SaveFlow.cs` and `SettingsFile.cs` entries look like diagnostic `detail` text, not player text: mark `// loc-ok: diagnostic` (quick -8) or move to ids if any reach the screen.

- `Sim/Save/SaveFlow.cs:68` "unknown slot"
- `Sim/Save/SaveFlow.cs:69` "manual save to "
- `Sim/Save/SaveFlow.cs:70` "autosave to "
- `Sim/Save/SaveFlow.cs:73` "not calm"
- `Sim/Save/SettingsFile.cs:94` "too big"
- `Sim/Save/SettingsFile.cs:96` "root is not an object"
- `Sim/Save/SettingsFile.cs:99` "settings missing"
- `Sim/Save/SettingsFile.cs:105` " values clamped"
- `Town.cs:37` "SUNRISE MOTEL"
- `Town.cs:38` "pie all day"
- `Town.cs:39` "PALM APTS"
- `Town.cs:40` "for sale"
- `Town.cs:43` "SEAVIEW FLATS"
- `Town.cs:44` "PIXEL ARCADE"
- `Town.cs:45` "STRIP MALL"
- `Town.cs:45` "deals deals deals"
- `Town.cs:46` "BAYVIEW CHAPEL"
- `Town.cs:47` "bottling depot"
- `Town.cs:320` "SNOWCAP COLA"
- `Town.cs:320` "it hits different"

### gameplay-programmer (54)

`InteractionSystem.cs` prompts and notes map to `prompt.*`, `note.*`, `marco.closed`, `pike.*`, `dex.shop.*`. `WorldView.cs` name tags map to `name.*`, `customer.*`, `place.*`; Lil Tony, Gus, Dr. Feld, Mrs. Pham and Chad have no ids (legacy pedestrians: delete them or ask the writer for `customer.*`).

- `Game/World/InteractionSystem.cs:96` "[E] Buy the garage: second stash ("
- `Game/World/InteractionSystem.cs:99` "[F] hold to pack ("
- `Game/World/InteractionSystem.cs:99` "store all"
- `Game/World/InteractionSystem.cs:99` "take stock"
- `Game/World/InteractionSystem.cs:99` "stash is empty"
- `Game/World/InteractionSystem.cs:101` "Marco: "Closed. Come back at eight.""
- `Game/World/InteractionSystem.cs:102` "Pike: "We're square for today.""
- `Game/World/InteractionSystem.cs:102` "[E] Bribe Pike  "
- `Game/World/InteractionSystem.cs:103` " left today)"
- `Game/World/InteractionSystem.cs:107` "Dex is in a cell until tomorrow"
- `Game/World/InteractionSystem.cs:108` "Dex: "Get a name first."  (rep "
- `Game/World/InteractionSystem.cs:108` "[E] Hire Dex  "
- `Game/World/InteractionSystem.cs:139` "Only "
- `Game/World/InteractionSystem.cs:139` " special cans left: lower the mix (Z)."
- `Game/World/InteractionSystem.cs:139` "No special cans: buy a brick from Marco."
- `Game/World/InteractionSystem.cs:142` "Not even enough for soda."
- `Game/World/InteractionSystem.cs:146` "Packed a six-pack ("
- `Game/World/InteractionSystem.cs:164` "Garage bought: a second stash."
- `Game/World/InteractionSystem.cs:165` "The garage needs clean cash: launder first."
- `Game/World/InteractionSystem.cs:166` "Stored. Stock in a stash builds heat there."
- `Game/World/InteractionSystem.cs:174` "Your bag is full: pack or stash first."
- `Game/World/InteractionSystem.cs:175` "Not enough cash for a brick."
- `Game/World/InteractionSystem.cs:179` " special cans)"
- `Game/World/InteractionSystem.cs:186` "Pike only takes clean money."
- `Game/World/InteractionSystem.cs:187` "Pike: "Paperwork gets lost sometimes.""
- `Game/World/InteractionSystem.cs:193` "This machine is full today."
- `Game/World/InteractionSystem.cs:194` "No dirty cash to launder."
- `Game/World/InteractionSystem.cs:202` "Dex wants clean cash up front."
- `Game/World/InteractionSystem.cs:204` " from Dex"
- `Game/World/InteractionSystem.cs:205` "Handed Dex "
- `Game/World/InteractionSystem.cs:216` "A cop saw that deal!"
- `Game/World/WorldView.cs:30` "Brenda"
- `Game/World/WorldView.cs:30` "Lil Tony"
- `Game/World/WorldView.cs:31` "Gus"
- `Game/World/WorldView.cs:31` "Dr. Feld"
- `Game/World/WorldView.cs:32` "Skater Jo"
- `Game/World/WorldView.cs:32` "Mrs. Pham"
- `Game/World/WorldView.cs:33` "Chad"
- `Game/World/WorldView.cs:33` "Old Walt"
- `Game/World/WorldView.cs:90` "Marco"
- `Game/World/WorldView.cs:94` "Marco"
- `Game/World/WorldView.cs:96` "Pike"
- `Game/World/WorldView.cs:98` "Officer Pike"
- `Game/World/WorldView.cs:103` "Dex"
- `Game/World/WorldView.cs:106` "Dex"
- `Game/World/WorldView.cs:117` "Motel bench"
- `Game/World/WorldView.cs:117` "Garage bench"
- `Game/World/WorldView.cs:123` "Snowcap machine"
- `Game/World/WorldView.cs:130` "Palm Apartments"
- `Game/World/WorldView.cs:130` "Seaview Flats"
- `Game/World/WorldView.cs:130` "Pixel Arcade"
- `Game/World/WorldView.cs:130` "Strip Mall"
- `Game/World/WorldView.cs:132` "Park fountain"
- `Game/World/WorldView.cs:133` "Beach huts"

### live-ops-designer (5)

`EventDirector.cs` reason strings look dev-only (LastReason, shown in the dev panel). If players never see them, mark `// loc-ok: dev reason`.

- `Sim/Events/EventDirector.cs:148` "quiet roll"
- `Sim/Events/EventDirector.cs:149` "quiet limit"
- `Sim/Events/EventDirector.cs:151` "quiet limit, repeat allowed"
- `Sim/Events/EventDirector.cs:152` "quiet limit, nothing eligible"
- `Sim/Events/EventDirector.cs:153` "roll hit, nothing eligible"

### ui-programmer (49)

`HudPresenter.cs` legacy HUD (apps bar, pause, title, recap, controls help, phone stats). Most already have ids: `ui.title.*`, `ui.pause.*`, `ui.recap.*`, `hud.*`, `ui.phone.*`, `action.*`. The rest need writer ids.

- `Game/UI/HudPresenter.cs:30` "Messages"
- `Game/UI/HudPresenter.cs:30` "Jobs"
- `Game/UI/HudPresenter.cs:30` "Bank"
- `Game/UI/HudPresenter.cs:30` "Heat"
- `Game/UI/HudPresenter.cs:80` ": new message"
- `Game/UI/HudPresenter.cs:215` "Job set: "
- `Game/UI/HudPresenter.cs:241` "Paused"
- `Game/UI/HudPresenter.cs:241` "P to resume"
- `Game/UI/HudPresenter.cs:246` "You made it to day "
- `Game/UI/HudPresenter.cs:246` ". R to restart"
- `Game/UI/HudPresenter.cs:251` "Cash left over "
- `Game/UI/HudPresenter.cs:251` ". Enter to play again"
- `Game/UI/HudPresenter.cs:317` "WANTED"
- `Game/UI/HudPresenter.cs:318` "Hands where I can see them. Searching..."
- `Game/UI/HudPresenter.cs:319` "Click to look around with the mouse"
- `Game/UI/HudPresenter.cs:422` "Tab"
- `Game/UI/HudPresenter.cs:474` "Day "
- `Game/UI/HudPresenter.cs:511` "ACTIVE"
- `Game/UI/HudPresenter.cs:514` "Up / Down, Enter or click: set the job the compass follows"
- `Game/UI/HudPresenter.cs:519` "Dirty cash"
- `Game/UI/HudPresenter.cs:520` "Clean cash"
- `Game/UI/HudPresenter.cs:521` "Debt left"
- `Game/UI/HudPresenter.cs:522` "Next payment"
- `Game/UI/HudPresenter.cs:530` "Street suspicion"
- `Game/UI/HudPresenter.cs:534` " stash heat"
- `Game/UI/HudPresenter.cs:536` "Strikes "
- `Game/UI/HudPresenter.cs:538` "Raid on the "
- `Game/UI/HudPresenter.cs:539` "Officer Pike takes "
- `Game/UI/HudPresenter.cs:539` " clean to lose files"
- `Game/UI/HudPresenter.cs:541` "Q / E: apps   Tab: put away"
- `Game/UI/HudPresenter.cs:573` "Mouse: look (click to lock)   WASD: move   Shift: sprint   Space: jump   C: crouch"
- `Game/UI/HudPresenter.cs:574` "Left click: shoot / punch   R: reload   1-6: inventory   E: interact   Hold F: pack at a bench"
- `Game/UI/HudPresenter.cs:575` "Tab: pull out your phone (Q / E: apps, Up / Down + Enter: set the job)"
- `Game/UI/HudPresenter.cs:582` "SNOW"
- `Game/UI/HudPresenter.cs:583` "Every six-pack has a secret."
- `Game/UI/HudPresenter.cs:586` "Pay Vince "
- `Game/UI/HudPresenter.cs:586` " days. Don't get busted."
- `Game/UI/HudPresenter.cs:587` "Press Enter to start"
- `Game/UI/HudPresenter.cs:594` "End of day "
- `Game/UI/HudPresenter.cs:596` "Packs sold"
- `Game/UI/HudPresenter.cs:597` "Packs seized"
- `Game/UI/HudPresenter.cs:598` "Paid to Vince"
- `Game/UI/HudPresenter.cs:598` "nothing due"
- `Game/UI/HudPresenter.cs:598` "Cash now"
- `Game/UI/HudPresenter.cs:599` "Debt left"
- `Game/UI/HudPresenter.cs:606` "Next: "
- `Game/UI/HudPresenter.cs:606` " due on day "
- `Game/UI/HudPresenter.cs:606` "No more payments"
- `Game/UI/HudPresenter.cs:607` "Stash heat cools overnight. Enter for the next day."

## 2. Ids referenced in code but missing from en.json (11, all in `KnownMissing`)

The test fails on any new missing id. When the writer adds one, delete it from `KnownMissing` (the test prints which are stale).

- `event.lunch.spotted` at `Sim/Events/StreetEventRules.cs:19` (live-ops-designer)
- `event.lunch.coffee` at `Sim/Events/StreetEventRules.cs:20` (live-ops-designer)
- `event.jackpot.tip` at `Sim/Events/StreetEventRules.cs:21` (live-ops-designer)
- `event.jackpot.grab` at `Sim/Events/StreetEventRules.cs:22` (live-ops-designer)
- `event.frisk.nod` at `Sim/Events/StreetEventRules.cs:23` (live-ops-designer)
- `cop.patrol.a` at `Sim/Police/CopBrain.cs:218` (ai-programmer)
- `cop.dropIt.a` at `Sim/Police/CopBrain.cs:224` (ai-programmer)
- `cop.dropIt.a` at `Sim/Police/CopBrain.cs:234` (ai-programmer)
- `note.pikeFiled` at `Sim/Police/Known.cs:88` (ai-programmer)
- `dex.intro` at `Sim/Story/Opening.cs:26` (gameplay-programmer)
- `dex.payback` at `Sim/Story/Opening.cs:33` (gameplay-programmer)
- `dex.gate` at `Sim/Story/Opening.cs:39` (gameplay-programmer)

Notes: `cop.dropIt.a` probably means `cop.3.dropIt.a`, which exists. `cop.patrol.a` has no line yet. `dex.intro`, `dex.payback` and `dex.gate` are Opening beats (M1-04) still waiting for writer text. `Sim/UI/UiIds.cs` now borrows existing ids until the writer adds `ui.slot.autoLoadOnly`, `ui.save.blocked.raid` and `ui.save.blocked.busy` (requested in M1-16.md).

## 3. Placeholders

20 references state their args: inline `LocArgs.Set` chains in the same statement, `Loc.Get` with a literal id, or a `/// <summary>` that quotes the template above an id constant. There are 0 mismatches. Two cases cannot be checked statically yet: ids sent through `SimEvent` with a `value:` (the HUD renders notes with `Loc.Get` and no args; see M1-wiring), and `JobBoard.FillArgs` (args chosen by job kind).

## 4. en.json ids nothing references (report only)

en.json has 707 ids; 419 are not referenced by any literal in code or in `Resources/Data/*.json` (dynamic prefixes: customer. event.end. event.start. name. product. ui.save.blocked.). These count as used: `fmt.*` and `key.*`, Pick variants of a referenced base id, ids under a literal prefix (`"customer." + id`), and regular-customer texts built from `PrefixOf(id)` plus a literal tail. Most of the rest are M1 lines written ahead of their wiring (M1-04/06/07/08/16), so read this list as a wiring checklist, not dead text.

- **action** (22): action.moveForward, action.moveBack, action.moveLeft, action.moveRight, action.jump, action.sprint, action.crouch, action.interact, action.attack, action.aim, action.reload, action.slot1, action.slot2, action.slot3, action.slot4, action.phone, action.back, action.pause, action.pack, action.mixUp, action.mixDown, action.cycleProduct
- **chip** (7): chip.productInHand, chip.carrying, chip.pistol, chip.sprinting, chip.trespass, chip.known, chip.lightsOut
- **cop** (34): cop.notice.b, cop.notice.c, cop.suspect.b, cop.search.hud, cop.search.found.a, cop.search.found.b, cop.flee.b, cop.1.chase.a, cop.1.chase.b, cop.1.chase.c, cop.1.tackle, cop.2.chase.a, cop.2.chase.b, cop.2.chase.c, cop.2.baton, cop.3.chase.a, cop.3.chase.b, cop.3.chase.c, cop.3.dropIt.a, cop.3.dropIt.b, cop.lkp.b, cop.lkp.c, cop.sweep.b, cop.resight.b, cop.investigate.b, cop.lost.c, cop.known.a, cop.known.b, cop.known.c, cop.ko.b, cop.lightsOut, cop.lunch.a, cop.lunch.b, cop.frisk.b
- **dex** (14): dex.payback.ready, dex.payback.prompt, dex.payback.partial, dex.away, dex.phone.comeBy, dex.idle.a, dex.idle.b, dex.idle.c, dex.shop.prompt, dex.shop.locked, dex.shop.broke, dex.shop.full, dex.firstBust, dex.firstRobbed
- **event** (30): event.hotTip.title, event.hotTip.text, event.hotTip.end, event.lunch.title, event.lunch.body, event.lunch.end, event.jackpot.title, event.jackpot.body, event.jackpot.bark.a, event.jackpot.bark.b, event.jackpot.end, event.frisk.title, event.frisk.body, event.frisk.end, event.gull.title, event.gull.body, event.gull.bark, event.dex_hot_tip, event.cop_lunch_break, event.snowcap_jackpot, event.stop_and_frisk_corner, event.seagull_heist, event.lost_tourist, event.busker_crowd, event.narc_buyer, event.rival_tag, event.skater_pickpocket, event.ice_cream_truck, event.wrong_number_text, event.bayview_today
- **gear** (2): gear.armor, gear.armor_plate
- **hint** (10): hint.open.talk, hint.benchOnly, hint.phone, hint.haggle, hint.usualPrice, hint.launder, hint.save, hint.wardrobe, hint.searchComply, hint.lightsOut
- **hud** (18): hud.cash, hud.clean, hud.owe, hud.known, hud.clock, hud.ammo, hud.reloading, hud.noAmmo, hud.carry, hud.looseWarn, hud.hiding, hud.saved, hud.phone.badge, hud.compass.n, hud.compass.e, hud.compass.s, hud.compass.w, hud.compass.dist
- **jo** (1): jo.credit
- **lefty** (12): lefty.locked, lefty.greet.01, lefty.greet.02, lefty.prompt.pistol, lefty.pistol.pitch, lefty.buy, lefty.broke, lefty.prompt.ammo, lefty.ammo.pitch, lefty.ammo.full, lefty.wanted, lefty.later
- **marco** (1): marco.closed
- **note** (40): note.sale, note.sale.dexCut, note.robbed, note.recovered, note.order.new, note.order.done, note.order.late, note.order.refused.short, note.order.refused.wrong, note.order.refused.mix, note.order.missed, note.order.missedSkip, note.order.cap, note.trust.up, note.trust.down, note.trust.tier, note.trust.regular, note.trust.cold, note.regular.left, note.regular.back, note.order.copSaw, note.known.start, note.known.cleared, note.busted.loose, note.newDay, note.lightsOut, note.lightsOut.end, note.packed, note.packed.none, note.bagFull, note.stashed, note.taken, note.outfit.changed, note.outfit.seen, note.laundered, note.cantAfford, note.bought, note.ammo.bought, note.autosave, note.firstSaleUsual
- **outfit** (3): outfit.starter, outfit.beach, outfit.night
- **pike** (9): pike.prompt, pike.bribe.ok, pike.bribe.done, pike.dirty, pike.dirty.b, pike.wanted, pike.notKnown, pike.busted, pike.card
- **place** (25): place.zone.sunriseRow, place.zone.fountainSquare, place.zone.boardwalk, place.zone.depotFlats, place.zone.pier, place.motel, place.room7, place.motelLot, place.diner, place.dinerBack, place.laundromat, place.fountain, place.fountainBench, place.station, place.palmApts, place.chapel, place.arcade, place.arcadeBack, place.arcadeFront, place.billboard, place.stripMall, place.beachHuts, place.depot, place.seaview, place.pier
- **prompt** (15): prompt.deal, prompt.talkDown, prompt.handover, prompt.sleep, prompt.sleep.tooEarly, prompt.pack, prompt.mixProduct, prompt.stash, prompt.wardrobe, prompt.lookAt, prompt.launder, prompt.launder.full, prompt.launder.min, prompt.talk, prompt.doorHide
- **prop** (2): prop.funeralCard.01, prop.funeralCard.02
- **scanner** (1): scanner.raid.empty
- **st** (47): st.ignore.a, st.ignore.b, st.ignore.c, st.tooHigh.a, st.tooHigh.b, st.highAccept.a, st.highAccept.b, st.buyer.approach.a, st.buyer.approach.b, st.buyer.approach.c, st.buyer.accept.a, st.buyer.accept.b, st.buyer.accept.c, st.buyer.refuse.a, st.buyer.refuse.b, st.buyer.leave.a, st.buyer.leave.b, st.buyer.walk.a, st.buyer.walk.b, st.haggler.approach.a, st.haggler.approach.b, st.haggler.counter.a, st.haggler.counter.b, st.haggler.counter.c, st.haggler.accept.a, st.haggler.accept.b, st.haggler.refuse.a, st.haggler.refuse.b, st.haggler.walk.a, st.haggler.walk.b, st.robber.approach.a, st.robber.approach.b, st.robber.rob.a, st.robber.rob.b, st.robber.fightBack, st.robber.recovered, st.robber.empty, st.robber.ko, st.caller.approach.a, st.caller.approach.b, st.caller.refuse.a, st.caller.refuse.b, st.caller.dial.a, st.caller.dial.b, st.caller.called, st.caller.talkDown.a, st.caller.talkDown.b
- **steve** (1): steve.leave.01
- **tell** (8): tell.relaxed, tell.friendly_nod, tell.counting_coins, tell.sighs_at_price, tell.hands_in_pockets, tell.nervous_glance, tell.phone_out, tell.asks_your_name
- **tess** (3): tess.bail.02, tess.sleep, tess.launder
- **tier** (5): tier.cold, tier.customer, tier.regular, tier.trusted, tier.loyal
- **ui** (100): ui.sale.title, ui.sale.product, ui.sale.ask, ui.sale.up, ui.sale.down, ui.sale.offer, ui.sale.take, ui.sale.walk, ui.sale.usual, ui.sale.patience, ui.sale.counter, ui.sale.talkDown, ui.caught.arrest.title, ui.caught.arrest.body, ui.caught.ko.title, ui.caught.ko.body, ui.caught.time, ui.caught.saveSafe, ui.caught.continue, ui.recap.title, ui.recap.earned, ui.recap.sold, ui.recap.orders, ui.recap.owed, ui.recap.known, ui.recap.continue, ui.passout.title, ui.passout.body, ui.phone.back, ui.phone.close, ui.phone.texts.empty, ui.phone.texts.new, ui.phone.texts.waypoint, ui.phone.map.you, ui.phone.map.jobs, ui.phone.map.noJobs, ui.phone.map.track, ui.phone.map.clear, ui.phone.contacts.favourite, ui.phone.contacts.trust, ui.phone.contacts.usual, ui.phone.contacts.wants, ui.phone.contacts.where, ui.phone.contacts.left, ui.phone.stash.carried, ui.phone.stash.motel, ui.phone.stash.packs, ui.phone.stash.loose, ui.phone.stash.debt, ui.phone.stash.due, ui.phone.stash.noDebt, ui.phone.stash.known, ui.phone.stash.notKnown, ui.phone.stash.knownHow, ui.phone.stash.cash, ui.title.name, ui.title.tag, ui.title.goal, ui.pause.title, ui.slot.info, ui.save.saving, ui.save.done, ui.save.fail, ui.load.fail, ui.load.newer, ui.confirm.ok, ui.confirm.cancel, ui.settings.title, ui.settings.sensitivity, ui.settings.adsMult, ui.settings.invertY, ui.settings.fov, ui.settings.sprintMode, ui.settings.crouchMode, ui.settings.aimMode, ui.settings.hold, ui.settings.toggle, ui.settings.on, ui.settings.off, ui.settings.uiScale, ui.settings.vol.master, ui.settings.vol.music, ui.settings.vol.sfx, ui.settings.vol.ui, ui.settings.vol.voice, ui.settings.reduceFlash, ui.settings.shake, ui.settings.headBob, ui.settings.captions, ui.settings.captionSize, ui.settings.size.small, ui.settings.size.medium, ui.settings.size.large, ui.settings.percent, ui.settings.bindings, ui.settings.rebind.press, ui.settings.rebind.taken, ui.settings.reset, ui.settings.reset.confirm, ui.settings.apply
- **vince** (1): vince.diner.look
- **walt** (1): walt.coupon
- **weapon** (7): weapon.fists, weapon.pistol, weapon.smg, weapon.shotgun, weapon.rifle, weapon.cop_baton, weapon.cop_pistol
