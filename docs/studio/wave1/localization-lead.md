# localization-lead — Wave 1

**Summary**
- There are about 180 player-facing literals in 4 files (no string table, 4 hand-made plurals, culture-dependent `Money()`, and speaker colors keyed on display names). About 70 carry into M1. The rest die with the 7-day debt, strike and summary flow.
- Plan: one `Resources/Data/strings/en.json` keyed by writer.md ids. A plain-C# `Loc` in `Sim/Text/` with `{named:type}` placeholders, an ICU-subset plural, and our own number/money/time formatting (no `CultureInfo`). Pseudo-locale with +35% length.
- A dotnet ratchet lint (`tests/`) fails any new hardcoded string in gameplay code. M1 ships English only but is fully keyed. Unity Localization package: not in M1 (and it needs James's approval anyway).

## 1. Audit: player-facing strings by file

| File | Say (calls) | AddNote (calls) | Prompt | Jobs (title+sub) | HUD/OnGUI `Label`/rows | endText | Names/places | ≈ Total |
|---|---|---|---|---|---|---|---|---|
| `SnowGame.cs` | 7 (9 texts) | 18 | 14 (`Prompt()` 233-254) | 8 jobs / 16 | 0 | 2 | 22 (8 customers, Marco, Pike, Dex, 3 spots, 8 drops) | **~82** |
| `SnowGame.Play.cs` | 6 | 13 (14 texts) | 0 | 0 | 0 | 2 | 0 | **~23** |
| `SnowGame.Hud.cs` | 0 | 0 | 0 | 0 | 22 `Label("`, 4 `APPS`, 4 compass, 4 controls, 12 bank/heat/summary rows | 0 | 0 | **~55** |
| `Town.cs` | 0 | 0 | 0 | 0 | 0 (world `TextMesh` signs via `Shapes.Sign`) | 0 | 11 signs = 18 lines + Snowcap billboard 2 | **~20** |
| Person, Shapes, SnowArt, Sfx, Feel, Config, Types, Input, Editor/* | — | — | — | — | — | — | GameObject names, hex colors, asset ids only | **0** |

Formatting call sites: `Money()` ×38 (SnowGame 20, Hud 17, Play 1), `Fmt()` ×8, `ToString("0.0")` ×1 (Hud:177), plural `"s" : ""` ×4 (SnowGame.cs:253, 319, 329, 355).

**M1 carry-over:** HUD, prompts, cop barks, Marco/Pike lines and compass survive (~70). The debt timer, strikes, garage purchase, summary screen and old title text (~110) are cut by the redesign. **Do not migrate dead strings.** New M1 code is written against `Loc` from day one, and writer.md's ~230 M1 lines go straight into `en.json`.

## 2. Bugs / loc blockers

ID | Severity | File:line | Steps | Impact | Suggested fix
---|---|---|---|---|---
L1 | Medium | SnowGame.cs:202 | Set Windows region to de-DE or fr-FR, then open the Bank app | `N0` uses the current culture: "$1.200" (de), "$1 200" with U+202F (fr). That glyph may be missing from the default font (tofu). It also disagrees with save/analytics numbers. Needs Unity test | `Loc.Money()` with explicit separators from the locale file. Never use `CultureInfo.CurrentCulture`
L2 | Medium | SnowGame.Hud.cs:258 | Localize speaker names | Message color is chosen by `m.from == "Vince"` / `"Pike"` / `"Scanner"` and breaks as soon as names are translated | Store `speakerId` (`vince`); look up name and color by id
L3 | Medium | SnowGame.cs:191, SnowTypes.cs:40 | Switch language mid-run (or load a save) | `Text`/`Note` store the already rendered string, so old messages stay in the old language. If the save system persists them, they are frozen forever | Store `{id, args}` and render at draw time. Tell engine-programmer: `RunState` saves the id+args, not text
L4 | Low | SnowGame.cs:253,319,329,355 | Any language with >2 plural forms | `"pack" + (n>1?"s":"")` cannot be translated | ICU plural (sec. 4)
L5 | Low | SnowGame.Play.cs:296, Hud:307, SnowGame.cs:365 | Trigger a raid | Internal id `"motel"`/`"garage"` is shown in the player text ("Clear the motel stash") | Pass `{place}` from `place.motel.name`
L6 | Low | SnowGame.cs:241-253, Hud:341-344 | Rebind keys (later) | `[E]`, `hold F`, `Z / X`, `Tab` are baked into the text | `{key:interact}` token, resolved from `SnowInput` bindings

## 3. String table format (M1)

`Assets/SNOW/Resources/Data/strings/en.json`. The Unity side loads it as a `TextAsset` and passes the text to `Loc.Load()`. `Sim/` never touches `Resources`.

```json
{ "_meta": { "locale": "en", "fallback": null, "version": 1,
             "fmt": { "group": ",", "decimal": ".", "money": "${n}", "clock": "24h" } },
  "hud.owe":        { "t": "Owe Dex: {amount:money}", "ctx": "HUD top-left, always on", "max": 22 },
  "note.dex.handed":{ "t": "Handed Dex {n, plural, one {# pack} other {# packs}}.", "ctx": "toast, 3 s", "max": 40 },
  "dex.intro.03":   { "t": "Here. A bag of Street Cut, in Snowcap cans. I'm fronting you. You owe me {front_cost:money}.", "ctx": "Dex talk beat 3", "max": 120 },
  "name.dex":       { "t": "Dex", "ctx": "speaker name; glossary: keep" } }
```

- **Ids:** I adopt writer.md as is: `speaker.scene.nn`, `ui.*`, `hud.*`, `note.*`, and variants `.a/.b/.c`. Add `name.<speaker>`, `place.<id>`, `product.<id>`, `key.<action>`. Ids are permanent. A rename moves every reference plus translations in one commit.
- `ctx` and `max` (characters, already including the +35% budget) are required for UI strings and optional for phone texts (they wrap).
- One file per locale for M1 (~300 keys). Split by area (`en/ui.json`, `en/story.json`) only past ~1,500 keys.
- **Signs (`Town.cs`) are art, not text, in M1:** brand and place names stay English the way a real beach town's signs would. The taglines ("pie all day") become `sign.*` keys later.

## 4. `Loc` API (`Sim/Text/Loc.cs`, no UnityEngine, ~250 lines)

```csharp
Loc.Load(string json, string fallbackJson = null);          // parse once, pre-split templates into segments
string Loc.Get(string id);
string Loc.Get(string id, LocArgs a);                         // new LocArgs { {"amount", 400}, {"n", 3} }
string Loc.Pick(string baseId, IRng rng);                     // .a/.b/.c variants, seeded PCG32 (deterministic)
string Loc.Money(long dollars); string Loc.Clock(float hour); string Loc.Int(long n);
```

- **Placeholders:** `{name}` or `{name:type}` with type ∈ `money | int | time | key | name`. Plurals use the ICU subset `{n, plural, one {...} other {...}}` plus `#`. `other` is mandatory (a load error otherwise). Plural rules are a per-locale function table: en for M1; de/es/fr/pt-BR/ru/pl tables when those locales land.
- **Formatting is ours, not `CultureInfo`:** separators and money pattern come from `_meta.fmt`. That makes it deterministic in IL2CPP, tests and saves. In-fiction money is always dollars: only the grouping and symbol position change ("1.200 $" in de). Clock: in-game time, 24h or 12h per locale.
- **Missing id:** fallback chain locale → en. In dev builds show `⟦id⟧` and log it once. Never show a raw key in release.
- **Missing arg:** `{name}` is left visible plus a dev log, so it is caught in pseudo.
- **Perf:** HUD strings run in `OnGUI` every frame. Use a reused `StringBuilder` and cache the result per (id, arg values). Allocation must be no worse than today's concatenation (needs Unity profiling).

## 5. Text expansion, fonts, pseudo-locale

- **+35% rule:** every fixed box is sized for 1.35× the English. Tight spots today: the phone tabs (4 across, "Messages" becomes "Nachrichten", +38%), prompt line, compass job title, hotbar counts. Long text wraps or shrinks to a floor of 12 px (accessibility-specialist A4). Never clip.
- **Pseudo-locale `qps`** (generated at load, no file, ~40 lines): accents + 35% padding + brackets, `[Ĥàñđ Ðéх 3 ƥàçķš·····]`. Any text *not* in brackets on screen is hardcoded. Toggle with the `-pseudo` command-line flag or a dev key. **M1.**
- **Fonts:** IMGUI and signs use `LegacyRuntime.ttf`/Arial (Shapes.cs:216). M1 needs Latin-1 + General Punctuation (· — … ' " ★ U+202F). writer.md uses `★` in `hud.stars` and `ui.save.slot`, and I can't confirm the built-in font has it (needs Unity test). The chosen UI font (art-director/ux) must cover Latin Ext-A + Cyrillic. CJK later uses a subsetted Noto fallback (~4-8 MB per script) and is not M1.
- **Glyph test:** a dotnet test checks that every char in every locale file is in the font's charset list (exported once). A Unity EditMode `Font.HasCharacter` check comes later.

## 6. Lint: no new hardcoded strings (dotnet test in `tests/`, M1)

`HardcodedStringRatchet` scans `Assets/SNOW/Scripts/**/*.cs`, skipping `Editor/`, `Sim/Text/` and tests:
- It flags string literals that contain a letter run plus a space, or start with A-Z, **in** `Say(`, `AddNote(`, `Label(`, `Wrapped(`, `endText =`, `title =`, `sub =`, `Prompt` returns and `Sign(`. It also flags any literal matching `[A-Za-z]{3,} [A-Za-z]{2,}`.
- **Ignored:** hex colors, `new GameObject("…")`, `sfx.Play`, `Find`/`Shader.Find`/`GetBuiltinResource`, `Debug.Log`, tags, and lines marked `// loc-ok: <reason>`.
- **Ratchet:** `tests/loc-baseline.json` holds the per-file count (today ~180). The test fails if any file's count goes **up**. Lower the baseline as code migrates, and it reaches 0 by M1 code-complete.
- **Companion checks:** every `Loc.Get("x"` id exists in `en.json`. The args named at the call site match the template's placeholders. Every plural has `other`. The English text is ≤ `max / 1.35`. Unused ids are a warning.

## 7. Scope

| Item | M1 | Later |
|---|---|---|
| `en.json`, writer ids, `Loc` + plural (en) + money/clock/int formatting | ✔ | |
| Speaker/message stored as id+args (L2, L3), saves store ids | ✔ | |
| Pseudo-locale, ratchet lint, id/arg/plural tests, glyph list test | ✔ | |
| Fix L1, L4-L6 in carried-over code | ✔ | |
| Second language, plural tables beyond en, glossary + translator kit, LQA | | M3+ |
| Unity Localization package (only if UI moves to UI Toolkit/uGUI; ids map 1:1 via CSV import) | | needs James's approval |
| CJK/RTL fonts and layout, translated signs | | later |

## Open questions
1. Which locales, and when? Producer call. Note that the drug theme rules out some markets/ratings (e.g. China). That decides whether CJK work ever happens.
2. Clock style for English: keep `22:00` (current HUD) or `10pm` (writer's Vince line)? One must win.
3. Will the M1 HUD stay IMGUI? That decides auto-size/wrap work and whether the package is ever worth it.

## Depends on
- **writer:** final ids and `ctx`/max per line, and `{name:type}` on placeholders.
- **lead-programmer / devops-engineer:** `Sim/` + asmdef, the `tests/` dotnet project (where Loc and the lint live), PCG32 `IRng`.
- **engine-programmer:** the shared hand-written `JsonReader`. `RunState` stores message ids+args.
- **ux-designer / ui-programmer / art-director:** box sizes for 1.35×, the UI font choice and its charset.
- **accessibility-specialist:** 12 px floor and UI scale interplay with wrapping.
- **producer:** locale list.
