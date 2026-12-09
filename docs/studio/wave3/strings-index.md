# Strings index (M1-05, writer)

File: `Assets/SNOW/Resources/Data/strings/en.json`, a flat `{ "id": "text" }` map (ARCHITECTURE §5), UTF-8 without BOM, 865 ids. Beat numbers are GAME_PLAN §4.3.

## Placeholders
- `{name}`, `{name2}`, `{product}`, `{place}`, `{tier}`, `{action}`: plain text the caller passes in, usually from a `name.*`, `product.<snake_id>`, `place.*`, `tier.*` or `action.*` id.
- `{amount:money}`, `{owed:money}`, `{cut:money}`, `{clean:money}`, `{low:money}`, `{high:money}`: whole dollars, formatted by `Loc` (`fmt.money` = `${n}`).
- `{time:clock}`, `{from:clock}`, `{to:clock}`: in-game clock, 24h (`22:00`).
- `{count:int}`, `{day:int}`, `{mix:int}`, `{min:int}`, `{hours:int}`, `{max:int}`, `{loose:int}`, `{maxLoose:int}`, `{reserve:int}`: whole numbers.
- `{interact:key}`, `{back:key}`, `{phone:key}`, `{pack:key}`, `{mixUp:key}`, `{mixDown:key}`, `{cycleProduct:key}`, `{slot1:key}`: the key glyph from the live binding (fixes L6). Rule: the placeholder name is the `action.*` id. Prompts carry no hardcoded `[E]`.
- `{count, plural, one {# pack} other {# packs}}`: ICU-subset plural (fixes L4). Same pattern for bags, cans, orders.
- `{left}`: the Known countdown, already formatted as `m:ss` by the caller (the clock type is for game time, not real seconds).

## Id prefixes

| Prefix | Used by | Beat / system |
|---|---|---|
| `fmt.*` | `Loc` | money/number/clock format settings (flat stand-in for `_meta.fmt`) |
| `name.*` | text threads, speaker labels, contacts | speaker ids, never colour by display name (L2) |
| `place.*`, `place.zone.*` | order texts, map, compass, events | world places and the 4 M1 zones + Pier |
| `product.<snake_id>.blurb`, `product.unit.*`, `product.mix`, `product.can.hint`, `product.pink_peak` | Dex shop, sale panel, stash, tooltips | blurbs for street_cut and beach_powder (names are the data keys `product.<snake_id>`, one style: snake_case like the data); plurals; Pink Peak flavour |
| `prop.funeralCard.*` | look-at prop in Room 7 | beat 0 |
| `vince.open.*` | inbox | beat 1 (Vince's 2 texts) |
| `vince.diner.look` | caption/look-at | beat 14 cameo (no talk) |
| `dex.open.*`, `tess.open.*`, `hint.open.*` | inbox, hints | beat 1 |
| `dex.intro.*` | conversation (5 beats, 2 replies) | beats 2-3 |
| `note.dex.front`, `job.meetDex.*`, `job.sellPayDex.*` | toast, job board/compass | beat 3 |
| `steve.*` | scripted friendly buyer "Sandals Steve" | beat 4 |
| `dex.firstSale.*`, `dex.tut.*`, `dex.firstCop` | Dex texts on first-time triggers | beats 5-7 |
| `tess.tip.*` | Tess text ~4:00 | beat 6 |
| `dex.sleep.*` | Dex text at 20:00 | beat 9 |
| `jo.convert.*`, `note.regular.new` | boardwalk street conversion | beat 10 |
| `dex.firstStar`, `dex.lostStars`, `pike.known.01`, `tess.known.01` | first chase, Known starts | beat 11 |
| `dex.payback.*`, `note.dex.paid`, `note.contacts.added`, `tess.payback.*` | pay Dex conversation + follow-ups | beat 12 |
| `dex.debt.*` | front reminders (50%/90%), late, vig, 50% cut, square | GAME_PLAN §7.4 |
| `dex.mercy.*` | mercy front (`.01` first, `.02/.03` repeats, `.cap` past $450) | §7.4 |
| `dex.shop.*`, `dex.away`, `dex.phone.comeBy`, `dex.idle.*` | Dex at the motel lot (07:00-23:00) | bag shop, barks |
| `dex.firstBust`, `dex.firstRobbed`, `dex.pistol`, `dex.winback` | Dex reacts to first bust, first robbery, pistol, regular win-back | §4.2, beat 16, §8.2 |
| `brenda.meet.*`, `walt.meet.*` | referral texts at payback | beat 13 |
| `lefty.*`, `note.pistol.bought` | Lefty's doorway counter behind Pixel Arcade | beat 16 |
| `dex.gate.*`, `note.stage.complete` | stage-2 gate conversation (2 replies) | beat 17 |
| `tess.bail.*`, `tess.sleep`, `tess.passout`, `tess.launder` | Tess texts after caught, late night, pass out, laundering | §6.1, §7.5 |
| `pike.*` | Pike at the station: prompt, paid, already paid, dirty cash, starred, not Known, search-bust text, contact card | §9.4, §7.5 |
| `prompt.deal`, `ui.sale.*` (incl. `closed.tooHigh`), `note.sale*`, `st.buyer.walk.*` | sale panel; buyer walks after 2 refusals | §8.1 |
| `st.ignore.*`, `st.tooHigh.*`, `st.highAccept.*` | any street buyer | §8.1 haggle |
| `st.buyer.*` | Buyer type (approach = greeting tell, accept, refuse, leave) | §8.1 |
| `st.haggler.*` | Haggler (approach tell, counter, accept, refuse, walk after 2 refusals) | §8.1 |
| `st.robber.*`, `note.robbed`, `note.recovered`, `hint.robber` | Robber (tell, grab, punched, KO) | §8.1 |
| `tell.*` | visible tells in the deal panel / over a buyer (`tell.<id>` from `customers.json` tells, read by `Pedestrians.cs`) | §8.1 |
| `st.caller.*`, `prompt.talkDown`, `ui.sale.talkDown`, `note.called`, `hint.caller` | Caller (tell, refuse, 3 s dial, $10 talk-down, call completes) | §8.1 |
| `tier.*` | contacts, trust toasts | Cold/Customer/Regular/Trusted/Loyal |
| `note.order.*`, `note.trust.*`, `note.snitch`, `note.regular.*`, `prompt.handover`, `job.order.*` | shared regular/order system | §8.2 |
| `cust.leave`, `cust.order` | generic "regular leaves" line (kept from code); generic new-order text, same args as `job.order.sub` (`{count}` plural, `{mix:int}`, `{place}`, `{time:clock}`) | §8.2 |
| `jo.*`, `brenda.*`, `walt.*` | per regular: `order.a/b/c`, `happy.*`, `credit`/`coupon` (pay joke), `late`, `wrong`, `missed`, `trustUp`, `trustDown`, `cold` (warning <20), `leave` (Tr 0), `snitch`, `winback`, `copSaw` | §8.2 |
| `cop.notice/suspect.*` | eye filling (noticing) | §9.1 |
| `cop.stop.*`, `cop.search.*`, `cop.flee.*` | stop-and-search, clean, found, fled | §9.1 |
| `cop.1.* / cop.2.* / cop.3.*` | chase barks per star; `cop.1.tackle`, `cop.2.baton`, `cop.3.dropIt.*` (aim telegraph) | §9.2 |
| `cop.backup.*`, `cop.lkp.*`, `cop.sweep.*`, `cop.resight.*`, `cop.lost.*` | backup arrives, searching LKP, sweep, re-sighted, stars dropped | §9.3 |
| `cop.investigate.*`, `cop.heard.shot` | caller/hearing investigations (no stars) | §9.1 |
| `cop.known.*` | recognition bark while Known | §9.4 |
| `cop.ko.*` | cartoon KO | §1.2 |
| `cop.lightsOut`, `chip.lightsOut`, `note.lightsOut*`, `hint.lightsOut` | Lights Out 00:00-06:00 | §6.1 |
| `chip.*` | reason chips by the stars (`chipKey` in `police.json`); HUD draws star icons, text has no ★ | §9.2 |
| `note.lost`, `note.slipped`, `note.wanted`, `note.backupClosing`, `note.officerDown`, `note.known.*` | stars cleared; a searching cop gave up (`slipped`); cops turned hostile (`wanted`, no "WANTED" label per §1.3); backup spawned; cop KO'd (`PoliceText` in `Sim/Police/PoliceTypes.cs`); Known start/clear/halved | §9.3-9.4 |
| `ui.caught.*`, `note.busted.*` | caught screen (arrest/KO) and search bust toast | §7.5 |
| `prompt.sleep*`, `ui.recap.*`, `ui.passout.*`, `note.newDay` | sleep, day recap, pass out, 06:00 reset | §6.1 |
| `prompt.pack`, `prompt.mixProduct`, `prompt.stash`, `prompt.wardrobe`, `note.packed*`, `note.bagFull`, `note.stashed`, `note.taken`, `hint.pack`, `hint.benchOnly` | motel bench, stash | §5.2, §6.3 |
| `outfit.*`, `note.outfit.*` | wardrobe (outfit names also referenced as `nameKey` by data) | §10.3 |
| `prompt.launder*`, `note.laundered` | Snowcap machines | §7.1 |
| `hud.*` | HUD widgets: cash, clean, owe, Known, clock, hotbar, ammo, carry, loose warning, hiding, saved, phone badge, compass | §11.2 |
| `prompt.talk`, `prompt.doorHide`, `prompt.lookAt`, `note.cantAfford`, `note.bought`, `note.ammo.bought`, `note.autosave`, `note.firstSaleUsual` | shared prompts/toasts | — |
| `ui.phone.app.*` | phone app names (Texts, Map, Contacts, Stash, Settings) | §11.2 |
| `ui.phone.texts/map/contacts/stash.*`, `ui.phone.back/close` | phone app labels | §11.2 |
| `ui.title.*`, `ui.menu.*` | main menu | §11.2 |
| `ui.pause.*` | pause menu | §11.2 |
| `ui.slot.*` (incl. `autoLoadOnly`), `ui.save.*` (incl. `blocked.raid/busy`), `ui.load.*`, `ui.newGame.*`, `ui.quit*.confirm`, `ui.confirm.*` | slots, save gate reasons, load, confirm dialogs | §6.2 |
| `ui.settings.*` | settings screen | §11.2 |
| `action.*` | rebinding labels (Input System actions) | §11.2, D11 |
| `event.hotTip.*`, `event.lunch.*` + `cop.lunch.*`, `event.jackpot.*`, `event.frisk.*` + `cop.frisk.*`, `event.gull.*` + `note.gull.*` | the 5 M1 street events (title, body, barks, end) | §11.1 |
| `hint.*` | one-time hints | various |
| `product.<snake_id>`, `customer.*`, `weapon.*`, `gear.*`, `event.<snake_id>` | `nameKey` fields in `products/customers/weapons/events.json` (systems-designer data); display names only. Includes M2+ items (Rock, Fishscale, Glacier, Blue Peak, the 5 M2 regulars, SMG/shotgun/rifle, armor, 8 later events) so every data ref resolves | data defs |
| `raid.*`, `dealer.*` | RaidText in `Sim/Raids/RaidRules.cs`: `raid.warning` is a Pike text, `raid.squadMoving` a note, `raid.seized/nothing/repelled/abandoned` Scanner texts; `dealer.hired/jailed` texts from the hired dealer. No placeholders (code passes none). Raids are off in M1 | raids, dealer (M2-M4) |
| `legacy.*` — **delete with M1-03** | today's game text, copied verbatim from `Sim/Story/LegacyText.cs` for `LegacyRun` and `JobBoard` (Vince debt texts, Tess texts, end-of-run screens, legacy jobs). Args match the code: `{stash}` untyped id, `{cash:money}`, `{total:money}` | legacy run (W2-08) |
| `ui.legacy.*`, `ui.stash.*` — **delete at M1-17** | old IMGUI HUD text, verbatim from M1-05-ids-ui.md (`ui.legacy.wanted` reads "COPS!", not "WANTED", per §1.3) | `Game/UI/HudPresenter.cs`, `ViewKit.cs` |
| `legacy.prompt.*`, `legacy.bench.*`, `legacy.pack.*`, `legacy.dex.*`, `legacy.garage.*`, `legacy.brick.*`, `legacy.stash.*`, `legacy.launder.*`, `legacy.drop.*`, `place.motelBench/garageBench/snowcapMachine` — **delete with M1-03** | legacy loop prompts and notes, verbatim from M1-05-ids-gameplay.md | `Game/World/InteractionSystem.cs`, `WorldView.cs` |
| `dex.intro`, `dex.payback`, `dex.gate` | conversation titles (the ids `Sim/Story/Opening.cs` uses) | beats 2, 12, 17 |
| `event.lunch.spotted/coffee`, `event.jackpot.tip/grab`, `event.frisk.nod` | event outcome notes (`StreetEventText`) | §11.1 |
| `cop.patrol.a`, `cop.dropIt.a`, `note.pikeFiled` | `CopBrain.BarkFor`, aim bark, Pike fee paid (`Known.cs`) | §9 |
| `cap.*` | sound captions (M1-19-captions.md); `cap.stars.up/down` use a `{count}` star plural | captions line |
| `input.action.<Name>` | rebinding labels, one per `SettingsRules.RebindableActions` (K keys + Fire, Aim) | settings bindings page |
| `ui.settings.degrees`, `world.sign.staff` | FOV value; Lefty's STAFF plate (`SnowArt.cs`) | settings, world |
| `ui.load.unreadable`, `ui.title.continue` | unity-specialist: save could not be read; title-screen continue prompt (key glyph first, like other prompts) | main menu, load |
| `marco.closed`, `scanner.raid.empty` | **reserved**, kept from old code; Marco is M2, raids are off in M1 | — |

## Kept lines from the old code (9)
`pike.bribe.ok`, `cop.stop.a`, `cop.search.hud`, `cop.search.clean`, `note.lost`, `cust.leave`, `marco.closed`, `ui.title.tag`, `scanner.raid.empty`. Also kept: `pike.bribe.done`, `pike.dirty`.

## Variants
Ids ending `.a/.b/.c` are variants for `Loc.Pick(baseId, rng)`. Ids ending `.01/.02` are ordered lines, not variants.
