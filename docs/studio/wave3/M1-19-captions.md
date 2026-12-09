# M1-19 captions: new string ids (for the writer) and how the HUD reads them

Source: `Assets/SNOW/Scripts/Game/Audio/Captions.cs` (ring buffer of 16 `Caption` structs, no per-frame allocation), reached as `_x.Sfx.Captions`. `SfxBridge` pushes captions for everything it plays from Sim events; controllers push their own (see M1-19-callsites.md part 2).

## For unity-ui-specialist (rendering)
- `Captions.Version` changes on every push or refresh: rebuild only when it changes or when a caption ages out.
- `ActiveCount()` = how many of the newest captions are younger than 3 s. `Get(0)` is the newest.
- `Caption.Id` is a string id: show `Loc.Get(Id)`. `Caption.ArgId` is a sender or customer id for `{name}`: resolve it with `HudPresenter.FromName(ArgId)`. `Caption.Value` fills `{count}`.
- `Caption.Danger`: use the alert colour.
- `Captions.Bearing(caption, cameraTransform)`: degrees, 0 = ahead, +90 = right, ±180 = behind, NaN = no arrow.
- `Captions.Enabled` is the settings toggle (M1-15 can persist it). Default on.
- The same id from the same sender within 1.5 s refreshes the old caption instead of adding a new one (barks repeat every tick).
- Cop barks reuse the existing bark ids (`cop.notice.a`, `cop.stop.a`, `cop.suspect.a`, `cop.dropIt.a`, `cop.backup.a/b`, `cop.sweep.a`, `cop.lost.a/b`, `cop.ko.a`, `cop.frisk.a`, `cop.patrol.a`, `cop.investigate.a`, `cop.lkp.a`, `cop.resight.a`, `cop.flee.a`, `cop.heard.shot`, `cop.search.clean`). All of them are already in en.json. The renderer may wrap them in quotes.

## New ids for `Resources/Data/strings/en.json` (writer: suggested English; brackets mark a sound, not speech)
| id | English | args | pushed by |
|---|---|---|---|
| `cap.siren` | [Siren wailing] | - | bridge (2+ stars) |
| `cap.siren.yelp` | [Siren yelping, close] | - | bridge (3 stars) |
| `cap.whistle` | [Police whistle] | - | controller (legacy whistle) |
| `cap.gunshot` | [Gunshot] | - | controller (cop shots) |
| `cap.gunshot.you` | [Your gunshot] | - | controller (optional) |
| `cap.nearMiss` | [Bullet whizzes past] | - | controller |
| `cap.dispatch` | [Police radio: units dispatched] | - | bridge |
| `cap.backup` | [Police radio: backup on the way] | - | bridge |
| `cap.officerDown` | [Police radio: officer down] | - | bridge |
| `cap.raid` | [Police radio: squad moving in] | - | bridge |
| `cap.caller` | [Someone is calling the cops] | - | bridge |
| `cap.wanted` | [Alarm: you're wanted] | - | bridge |
| `cap.alert` | [Alarm] | - | bridge (generic danger) |
| `cap.stars.up` | [Heat rising: {count:int} stars] | Value | bridge |
| `cap.stars.down` | [Heat dropping: {count:int} stars] | Value | bridge |
| `cap.stars.cleared` | [Chase music fades: you lost them] | - | bridge |
| `cap.known` | [Your face is known] | - | bridge |
| `cap.phone.text` | [Phone buzzes: {name}] | ArgId | bridge |
| `cap.order` | [New order: {name}] | ArgId | bridge |
| `cap.dealer.jailed` | [Alarm: your dealer was arrested] | - | bridge |
| `cap.arrest` | [Handcuffs click] | - | bridge |
| `cap.search.found` | [Cop finds the product] | - | bridge |
| `cap.robbery` | [Someone grabs your bag] | - | controller |
| `cap.shopDoor` | [Shop bell rings] | - | controller |

Note for the writer: `{count:int}` matches the existing placeholder style (e.g. `ui.recap.sold`). The bridge passes the star count in `Value`, so the renderer fills `count` from `Caption.Value`.
