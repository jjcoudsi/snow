# M1-05 new string ids: gameplay-programmer cut

For the writer to add to `Assets/SNOW/Resources/Data/strings/en.json`. Code already uses these ids, and they sit in `LocLintTests.KnownMissing` until they land. When you add them, take them out of KnownMissing.

The English below is today's legacy text, kept as it is. Placeholders follow ARCHITECTURE §5. `{interact:key}`, `{pack:key}`, `{mixDown:key}` and `{mixUp:key}` get the key glyph.

The legacy loop (Marco's bricks, garage, hired Dex, special-can packing) goes away once M1 wiring lands. Short, plain text is fine here.

## Prompts (`Game/World/InteractionSystem.cs`)

| id | English | placeholders |
|---|---|---|
| `legacy.prompt.garage` | `{interact:key} Buy the garage: second stash ({amount:money} clean)` | interact, amount |
| `legacy.prompt.bench` | `{pack:key} hold to pack ({mix:int} special / {real:int} real, {mixDown:key} / {mixUp:key})   {interact:key} {action}` | pack, mix, real, mixDown, mixUp, interact, action (one of the three below) |
| `legacy.bench.storeAll` | `store all` | none |
| `legacy.bench.take` | `take stock` | none |
| `legacy.bench.empty` | `stash is empty` | none |
| `legacy.prompt.brick` | `{interact:key} Buy a brick · {amount:money}` | interact, amount |
| `legacy.prompt.launder` | `{interact:key} Launder ({amount:money} left today)` | interact, amount |
| `legacy.prompt.hireDex` | `{interact:key} Hire Dex · {amount:money} clean` | interact, amount |
| `legacy.prompt.collectDex` | `{interact:key} Collect {amount:money}, restock ({count:int}/{max:int})` | interact, amount, count, max |
| `legacy.prompt.drop` | `{interact:key} Hand {name} {count, plural, one {# pack} other {# packs}} ({mix:int}+ special)` | interact, name, count, mix |
| `legacy.dex.jailed` | `Dex is in a cell until tomorrow` | none |
| `legacy.dex.needRep` | `Get a name first. (rep {rep:int}/{need:int})` | rep, need (code prefixes `name.dex` + ": ") |

## Notes (`Game/World/InteractionSystem.cs`)

| id | English | placeholders |
|---|---|---|
| `legacy.pack.fewCans` | `Only {count:int} special cans left: lower the mix ({mixDown:key}).` | count, mixDown |
| `legacy.pack.noCans` | `No special cans: buy a brick from Marco.` | none |
| `legacy.pack.noCash` | `Not even enough for soda.` | none |
| `legacy.pack.done` | `Packed a six-pack ({mix:int} special)` | mix |
| `legacy.garage.bought` | `Garage bought: a second stash.` | none |
| `legacy.garage.needClean` | `The garage needs clean cash: launder first.` | none |
| `legacy.stash.stored` | `Stored. Stock in a stash builds heat there.` | none |
| `legacy.brick.broke` | `Not enough cash for a brick.` | none |
| `legacy.brick.bought` | `+1 brick ({count:int} special cans)` | count |
| `legacy.launder.noDirty` | `No dirty cash to launder.` | none |
| `legacy.dex.needClean` | `Dex wants clean cash up front.` | none |
| `legacy.dex.collected` | `+{amount:money} from Dex` | amount |
| `legacy.dex.handed` | `Handed Dex {count, plural, one {# pack} other {# packs}}.` | count |
| `legacy.drop.wants` | `{name} wants {count, plural, one {# pack} other {# packs}} with {mix:int}+ special.` | name, count, mix |

## Spot names (`Game/World/WorldView.cs`)

| id | English | placeholders |
|---|---|---|
| `place.motelBench` | `Motel bench` | none |
| `place.garageBench` | `Garage bench` | none |
| `place.snowcapMachine` | `Snowcap machine` | none |

## Reused existing ids (no writer work)

`marco.closed`, `pike.prompt`, `pike.bribe.ok`, `pike.bribe.done`, `pike.dirty`, `note.bagFull`, `prompt.launder.full`, `note.laundered`, `note.order.done`, `note.order.copSaw`, `name.marco`, `name.pike`, `name.dex`, `place.diner`, `place.palmApts`, `place.laundromat`, `place.seaview`, `place.arcade`, `place.stripMall`, `place.fountain`, `place.beachHuts`.

Wording changes from reusing them:
- Pike's name shows as "Officer Pike" (was "Pike").
- Drops show as "Palm Apts" (was "Palm Apartments") and "Suds Laundromat" (was "Laundromat").
- The launder note now reads "Laundered $X into $Y clean." (was "+$Y clean").
- The delivery note now reads "+$X from Name" (was "+$X  Name is happy").
- The cop note now reads "A cop saw that handover." (was "...that deal!").

## Removed literals

The `PersonLook.name` values are GameObject names only, never shown to the player, so they are now lower-case ids. Lil Tony, Gus, Dr. Feld, Mrs. Pham and Chad use the existing `customer.*` ids.

## Not text

`dex.intro`, `dex.payback` and `dex.gate` (Sim/Story/Opening.cs) are conversation ids, not text. They stay in KnownMissing. They can be renamed if the lint should skip them.
