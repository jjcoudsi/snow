# unity-ui-specialist — Wave 1

**Summary**
1. Replace the IMGUI `OnGUI` HUD with UI Toolkit: one committed PanelSettings asset, a theme sheet, and 3 UIDocuments (HUD, Overlay, Menus). The UIDocuments are created from code by the existing bootstrap. Layout lives in committed `.uxml`/`.uss` files under `Assets/SNOW/UI/`.
2. Fast-changing widgets (crosshair, compass, eye meters, stars) use hand-written presenters that compare before they set, plus `style.translate` with usage hints. Runtime data binding is used only for slow panels such as Contacts, Stash and Settings. The target is 0 B GC per frame in Play.
3. The migration goes widget by widget behind a `HudOwner` flag, so the old HUD keeps drawing everything the new one doesn't own yet. `OnGUI` is deleted last. All of this is M1, and everything here **needs a Unity test**.

## Verified Unity 6.x facts (web, Dec 2026)
| Fact | Consequence for SNOW |
|---|---|
| UI Toolkit runtime is built in (`com.unity.modules.uielements`, already in the manifest). | No new package. |
| PanelSettings exposes `scaleMode`, `referenceResolution`, `match`, `scale`, `themeStyleSheet` and `sortingOrder`. | Scaling and the UI-scale option are settings, not code. |
| A **runtime-created PanelSettings** (`ScriptableObject.CreateInstance`) logged errors every frame in Players, including "ICU Data not available". This was UUM-150415, fixed in 6000.6.0f1. We are on 6000.6.12f1. | It is fixed, but a code-made panel still has no ICU/text data. **Commit a PanelSettings asset** and load it. Don't create it from code. |
| World-space UI Toolkit exists from 6.2: PanelSettings Render Mode = World Space, a UIRenderer is added for you, `worldSpaceSizeMode`, and colliders are needed for input. | Usable, but each world-space document is its own panel. M1 won't use it (see "Cop eyes" below). |
| Runtime binding (`dataSource`, `[CreateProperty]`, `INotifyBindablePropertyChanged`, `IDataSourceViewHashProvider`) is fast only when notified. Each binding has a cost, and boxing allocates. | Don't bind per-frame values. |
| The `UsageHints.DynamicTransform` and `DynamicColor` hints and `style.translate` move elements without a layout or mesh rebuild. | Use them for compass ticks, markers, the crosshair and eye pips. |

## Assets: committed, not code-built
The town is built from code, but UI layout needs **assets** for three reasons. A built Player needs the ICU/text data that only an authored PanelSettings carries. USS is the theme's single source of truth. Designers can edit UXML in UI Builder.

```
Assets/SNOW/UI/
  Fonts/  Fredoka-SemiBold.ttf, Fredoka-Bold.ttf, Nunito-Regular.ttf, Nunito-Bold.ttf, OFL.txt, *.asset (FontAssets)
  Theme/  SnowTheme.tss (imports the default runtime theme + the files below)
          USS_Snow_Tokens.uss  USS_Snow_Hud.uss  USS_Snow_Phone.uss  USS_Snow_Menu.uss
  Uxml/   UI_Hud.uxml  UI_Overlay.uxml  UI_Phone_*.uxml (Home, Texts, Map, Contacts, Stash, Settings)
          UI_Sale.uxml  UI_Menu_Main.uxml  UI_Menu_Pause.uxml  UI_Menu_SaveLoad.uxml  UI_Menu_Settings.uxml
          UI_Item_Toast.uxml  UI_Item_Contact.uxml  UI_Item_TextMsg.uxml  UI_Item_HotbarSlot.uxml
Assets/SNOW/Resources/UI/
  SnowPanel.asset   (PanelSettings → SnowTheme.tss)
  SnowUiCatalog.asset (ScriptableObject that references every UXML above)
```
Only the two files under `Resources/UI/` are loaded by name, which follows the existing `Resources.Load` pattern in Shapes.cs:24 and SnowArt.cs:38. Everything else is pulled in through references. At boot, `SnowGame.Boot()` (SnowGame.cs:54) adds a `SnowUi` component that creates 3 GameObjects, each with a `UIDocument` (panelSettings = SnowPanel, visualTreeAsset from the catalog):

| UIDocument | sortingOrder | Contains | Picking |
|---|---|---|---|
| Hud | 0 | crosshair, compass, stars and Known badge, reason chips, cop-eye pool, health, hotbar, cash, phone badge, prompt, notes, vignette | `Ignore` on the root, so it never eats mouse clicks or focus |
| Overlay | 10 | phone, sale panel, toasts, "Saved" disc, search banner | Phone and sale only |
| Menus | 20 | main, pause, save/load, settings, confirm dialog | Full, with focus trapped |

## Scaling (1080p and up)
- `scaleMode = ScaleWithScreenSize`, `referenceResolution = 1920×1080`, `match = 1` (height). On 21:9 the HUD widens to the corners. It does not letterbox like the current 1280×720 matrix (Hud.cs:20-21).
- The UX UI-scale option (0.8–1.4×) is written to `PanelSettings.scale`.
- Minimum text at 1080p is 21 px. That equals UX's 14 px at 720p.
- FontAssets: Dynamic, SDF, sampling size 90, padding 9, so text stays sharp at 4K. IMGUI rasterizes glyphs at the requested font size and then scales them up, so text is blurry above 720p today (see UI-02).

## Theme (art-bible palette as USS variables)
```
:root {
  --ink:#1d2433; --panel:rgba(29,36,51,0.74); --paper:#fff3d1; --snow:#eaf7ff;
  --brand:#2f7fe0; --brand-deep:#1d559c; --gold:#ffd34d; --good:#5ee6a0;
  --warn:#e9a23b; --alert:#ff7b54; --danger:#e2574c; --police:#2d3e6b;
  --product:#ff6fa8;  /* contraband only: product icons and sale panel, nothing else (art bible :114) */
  --r-sm:10px; --r-md:16px; --r-lg:28px; --stroke:3px; --fs-body:22px; --fs-head:30px;
}
```
- **Chunky:** 3 px `--ink` borders, radius 16, and an offset "drop" sibling 4 px down. `box-shadow` is unverified in 6.6, so don't rely on it. Buttons squash on `:active` (scale 0.95 with a 80 ms transition).
- **Pastel:** phone and menu cards are `--paper` with `--ink` text. HUD chips stay on dark `--panel` so they read against bright walls. All HUD text gets a 2 px `--ink` `-unity-text-outline`.
- **Fonts:** headings in **Fredoka** (round and chunky), body and numbers in **Nunito**. Both are SIL OFL and ship with `OFL.txt`, with no paid fonts. Fallback is Unity's default font. Only the Latin range is needed for M1.
- **Icons:** stars, eyes (open, filling, "!", "?"), the hide ring and the hotbar glyphs are small `VisualElement` subclasses drawn with `generateVisualContent` + `Painter2D`. They need no textures, stay crisp at any scale, and match the "built from code" style. This needs art-director sign-off on the shapes. Portraits and the map come later as textures.

## Mapping each feature to UXML
| Feature | Structure | Per-frame update |
|---|---|---|
| Crosshair + hit markers | `#crosshair` > 4 `.ch-arm` + dot; `#hitmark` rotated 45° | Arms use `translate` by the spread gap (same math as Hud.cs:118-120). Hit markers fade by opacity |
| Compass | `#compass` (overflow hidden) > `#compass-strip` (2× tick strip, DynamicTransform) + pooled `.marker` ×16 + `#job-line` Label | `translate.x` from yaw; markers by `translate`; distance text only when the whole metre changes |
| Stars / Known / reason chips | `#heat` > `StarIcon`×3 (5 in M2) + `HideRing` + `#known` (badge + bar) + `#chips` (2 pooled Labels) | Toggle classes `.star--on`, `.star--grey`; ring `value` repaint only on change |
| Cop eyes | Pool of 8 `EyeIcon` in Hud, positioned by `Camera.WorldToScreenPoint` → `RuntimePanelUtils.ScreenToPanel`, minimum 18 px | One screen-space panel, so batching is cheap. Off-screen cops snap to an `.edge-arc` |
| Health, hotbar, cash, phone badge | `#health` (fill element, width %), `#hotbar` > 5 `UI_Item_HotbarSlot` templates, `#cash`, `#phone-badge` | `.is-idle` dims to 40% via a transition; health `.is-full` fades out after 4 s |
| Prompt | `#prompt` > glyph `.key` + Label | Auto-sized; the `pr.Length*8.2` estimate in Hud.cs:98 goes away |
| Notes / toasts | `#notes` with 3 pooled `UI_Item_Toast` | Recycle the oldest one; slide in with a `translate` + opacity transition |
| Phone | `#phone` (frame, hand, status bar) > `#phone-screen` swaps 1 of 6 app templates; Texts and Contacts use a **ListView** (virtualized) | Raise is `translate.y` from the existing `phoneRaise`. Selection follows the game's `phoneSel` via a `.selected` class |
| Sale panel | `UI_Sale`: header (name, mood pips, patience pips), tells row, product/qty/price steppers, action row, `#sale-warn` | Event-driven updates from sale state changes |
| Menus | One UXML per screen. `MenuStack` with Push/Pop/Replace; Esc = Pop | Focus goes to the first button; dialogs trap focus |
| Vignette / siren | `#vignette` left and right gradients, using `DynamicColor` | The art bible (:196) bans a red full-screen tint, so keep it to edges, and the "reduce flashing" option disables the pulse |

## Allocation-free updates
- Presenters (`Game/UI/*Presenter.cs`, owned by ui-programmer) query each element **once** in `Bind()` and cache it. Nothing calls `Q()` per frame.
- Compare-and-set: `if (cash != lastCash) { lastCash = cash; cashLabel.text = MoneyCache.Get(cash); }`. Distances, ammo and counts use precomputed `string[]` tables for 0–999.
- Visibility uses class toggles or `style.display`. There are no `new` calls in the update path and no LINQ. The hotbar `counts` array (Hud.cs:177) disappears.
- Presenters run in `LateUpdate` once per frame, while `OnGUI` runs 2+ times per frame today.
- Gate: Profiler shows **0 B GC Alloc** in the PlayerLoop during 60 s of play, and the UI costs **< 1 ms** CPU on the 1660-class target. Needs Unity test.

## Input
- The game keeps reading `SnowInput` for the HUD and phone. The UI only reflects that state, so it never has to win focus fights.
- HUD and overlay elements are `focusable = false`. UI Toolkit uses **Tab** for focus navigation, and Tab is our phone key, so this needs a Unity test.
- Menus use Buttons with `clicked` handlers that send commands (`Save`, `Resume`…) and never change game state directly. Keyboard-only navigation comes from `NavigationMoveEvent`/`NavigationSubmitEvent`. Gamepad prompt glyphs are **[Later]**.

## Migration plan (old HUD stays live)
| Phase | Content | Exit test |
|---|---|---|
| 0 | Fonts, theme, PanelSettings, catalog, `SnowUi` boot. `[Flags] HudOwner` in `SnowGame`; each IMGUI `Draw*` returns early if its bit is owned by the new HUD. A dev toggle (F9) flips all bits | Both HUDs drawn without overlap |
| 1 | Health, hotbar, cash, badge, notes, prompt, search banner | Matches screenshots at 1080p, 1440p, 4K and 21:9 |
| 2 | Crosshair and hit markers, compass, vignette | Crosshair gap matches IMGUI within 1 px; 0 B GC |
| 3 | Stars, Known, chips, cop eyes, hide ring (needs ai-programmer's per-cop state) | Fairness playtest: "who sees me" understood |
| 4 | Phone (5 apps), sale panel, toasts, Saved disc | Keyboard-only run of the opening |
| 5 | Main, pause, save/load, settings menus. Remove Summary/Over/Results (7-day run cut) | New game → in the motel in < 5 s |
| 6 | Delete `OnGUI` and the IMGUI helpers in `SnowGame.Hud.cs` | M1 parity checklist signed by ux-designer |

**[Later]:** world-space phone on the hand model, diegetic shop UI on world-space panels, a high-contrast theme `.tss`, localization tables, gamepad glyphs.

## Bugs
| ID | Severity | File:line | Steps | Impact | Suggested fix |
|---|---|---|---|---|---|
| UI-01 | Medium | SnowGame.Hud.cs:177, 255-256, 283 | Play with the phone open on Texts or Bank | `new string[]` and `Money()` strings every OnGUI pass; `new GUIContent` per message; `new List<string[]>` per frame, multiplied by 2+ OnGUI passes per frame. GC spikes | Fixed by the move to UI Toolkit; meanwhile cache them (overlaps LP-04) |
| UI-02 | Medium | SnowGame.Hud.cs:20-21 | Run at 2560×1440 or 4K | The GUI.matrix upscales glyphs rasterized at 720p, so text is soft or blurry. At 21:9 the HUD is letterboxed into the centre | SDF FontAssets + ScaleWithScreenSize (above). Needs Unity test |
| UI-03 | Low | SnowGame.Hud.cs:98 | Show a long or short prompt | Width comes from `Length*8.2`, so it can clip or pad wrongly | Flex auto-size |
| UI-04 | Low | SnowGame.Hud.cs:83, 89 | Take damage while wanted | Red bands plus a dark full-screen tint get close to the art-bible ban on red full-screen tint (:196) | Edge-only gradient, opacity ≤ 0.22, flash toggle |

## Open questions
1. Do the icons stay code-drawn with Painter2D (my recommendation), or will art-director supply an SVG/PNG set? This decides whether we need the Vector Graphics importer.
2. Is the phone a flat screen-space panel in M1 (my recommendation) or the world-space phone in the hand?
3. Do we accept Fredoka + Nunito (OFL), or is there a brand font preference?

## Depends on
ux-designer (final layouts and states), ui-programmer (presenters, `HudOwner` in SnowGame), lead-programmer (read-only Sim views and the `Game/UI` split), ai-programmer (per-cop perception state for the eyes), art-director (icon shapes, phone skin), game-designer (sale and haggle data), save/load engineer (slot metadata for the Load screen).

Sources: [6.6 World Space UI](https://docs.unity3d.com/Manual/ui-systems/world-space-ui.html), [6.2 world-space guide](https://unity.com/en/resources/how-to-create-world-space-ui-toolkit), [PanelSettings API](https://docs.unity.com/en-us/engine/6000.6/script-reference/unityengine/uielements/panelsettings), [UUM-150415 runtime PanelSettings](https://issuetracker.unity.com/issues/24220/errors-are-logged-continuously-in-the-player-when-panelsettings-is-created-at-runtime), [6.6 data binding best practice](https://docs.unity.com/en-us/engine/6000.6/manual/best-practice-guides/bpg-uiad-index/data-binding), [Usage hints](https://docs.unity3d.com/Manual/UIE-use-usage-hints-to-reduce-draw-calls-and-geometry-regeneration.html).
