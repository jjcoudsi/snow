# ui-programmer — Wave 1

**Summary**
1. The UI stops reading `SnowGame` fields. Each frame a plain-C# `HudPresenter` builds one immutable `HudSnapshot` from `GameState` plus a small `WorldFacts` struct (the only Unity-side input). The view only draws it, and every player action goes back as an `UiIntent`.
2. Phone, sale panel, menus and input focus are pure state machines under `Sim/UI/`. They are unit-testable with no Unity. Toasts, texts and star changes reach the UI as queued `UiEvent`s, which replace `AddNote` and `Say`.
3. 14 bugs logged in the current HUD and phone. The worst are game state changed inside `OnGUI`, per-frame GC from `Jobs()` and `LookTarget()` in draw code, and mouse look staying live while the phone is up.

All of this is M1 unless marked **[Later]**. Nothing here has been compiled or run, so every item needs a Unity test.

## 1. Layering

```
Sim/ (no UnityEngine)                         Unity side
GameState ──► HudPresenter.Build(state, facts) ──► HudSnapshot ──► IHudView.Draw(snap)
   ▲              ▲          │                                         │
   │         UiEventQueue    └─ PhoneModel / SaleModel / MenuModel ◄── InputRouter (keys → UiCommand)
   └──────── GameCommands ◄── UiIntent (SetWaypoint, Offer, Save(slot), NewGame…)
```

| Piece | Lives in | Testable without Unity |
|---|---|---|
| `HudSnapshot` + sub-structs (readonly) | `Sim/UI/HudSnapshot.cs` | Yes |
| `HudPresenter.Build(GameState, in WorldFacts)` | `Sim/UI/HudPresenter.cs` | Yes |
| `UiEventQueue`, `ToastQueue`, `TextLog` | `Sim/UI/` | Yes |
| `PhoneModel`, `SaleModel`, `MenuModel`, `FocusStack` | `Sim/UI/` | Yes |
| `WorldFacts` filler (heading, bearings, distances, look target) | `UI/WorldFactsProvider.cs` | No (raycasts) |
| `InputRouter` (SnowInput → `UiCommand`) | `UI/InputRouter.cs` | Thin; mapping table is in Sim |
| `IHudView` renderer | `UI/ImguiHudView.cs` (M1) | No (needs a Unity test) |

**Rules:** the snapshot is built once per frame in `LateUpdate`, never in `OnGUI`. The view holds no game references. Strings are loc keys plus args (`LocText{key, args[]}`) and are resolved in the view. M1 can use an English table, but no literals live in Sim.

**Toolkit:** M1 keeps the IMGUI renderer (1280x720 canvas), rewritten to draw the snapshot only. There is no icon set yet, and the renderer can be swapped later. **[Later] M2:** move to UI Toolkit behind the same `IHudView`. Nothing above changes when we do.

## 2. Snapshot contents (M1)

| Struct | Fields |
|---|---|
| `HudSnapshot` | `clock`, `cash` (dirty only in M1), `health01`, `healthVisible`, `hotbar[4]`, `stars`, `known`, `chips[≤2]`, `prompt?`, `compass`, `job?`, `unread`, `toasts[≤3]`, `phone`, `sale?`, `searchBanner?`, `saveIcon` |
| `HotbarSlot` | `slot` (gameplay's `Slot` enum), `owned`, `selected`, `countText`, `dimmed` (5 s idle) |
| `StarsView` | `count 0-3`, `mode {Chasing, Searching}`, `hideRing01`, `hidden` (in a hide spot), `flash` |
| `KnownView` | `active`, `remaining01`, `remainingSecs` |
| `Chip` | `ReasonKind` (ProductInHand, GunOut, Running, SeenDealing, Trespassing), `age` |
| `PromptView` | `action` (Interact/Hold/Punch), `label LocText`, `enabled`, `reasonIfDisabled` |
| `CompassView` | `heading`, `markers[]{bearing, kind(Job/Order/Cop/Ghost), dist}`, cops only if they see you or search for you |

Per-cop eye icons are world-space and drawn by `CopView`, not the HUD. Their fill comes from the ai-programmer's per-cop awareness, which also goes into the snapshot as `watchers[]{copId, fill01, state}` for the edge arcs.

## 3. Events (replace `AddNote`, `Say`, direct `unread++`)

Sim pushes `UiEvent`s into a queue. The presenter drains it once per frame. The events are deterministic and stay out of the save.

| Event | Raised by | UI effect |
|---|---|---|
| `Toast(kind Info/Good/Gold/Alert, LocText)` | any module | `ToastQueue`: max 3, Alert has priority (it never gets pushed out by Info), same key within 1 s is merged |
| `TextReceived(threadId, msgIndex)` | Story, Customers | `TextLog` adds it as unread, raises a phone buzz, and posts one coalesced toast ("Dex (2)") |
| `StarsChanged(old, new, reason)` | Police | Stars flash, plus a chip and a sound cue |
| `KnownChanged(active)` | Police | Badge on or off |
| `SaleOutcome(kind, amount)` | StreetDeal | Panel outcome animation, plus a cash pop |
| `Saved(slot)` / `SaveFailed(reasonKey)` | Save | Disc icon for 2 s, or an error toast |
| `ObjectiveChanged(jobId)` | Jobs | Compass retarget |

`unread` is **derived**: it is the count of messages in `TextLog` with `read == false`. It is never a separate counter (see UI-05). `TextLog{threads: contactId → List<Msg{from, LocText, gameMinute, read}>}` is saved in `GameState`.

## 4. Phone state machine (`PhoneModel`)

`Closed ⇄ Home ⇄ App(id, sub)`. `Tab` toggles it. `Q`, `Backspace` or `Esc` goes back one level (Home → Closed).

| App | Sub-states | Intents out |
|---|---|---|
| Texts | `ThreadList(sel)` → `Thread(id, scroll)` | `MarkRead(thread)` when a thread is viewed for 0.5 s; `SetWaypoint(jobId)` on a text that carries a job |
| Map / Jobs | `JobList(sel)` | `SetWaypoint(jobId)` |
| Contacts / Trust | `List(sel)` → `Card(id)` | `RequestOrder(id)` [M1 if the designer wants it], `Bribe(pike)` on Pike's card |
| Stash | read-only, scroll | none |
| Settings / Save | `Menu(sel)` → `SlotList` → `Confirm` | `Save(slot)`, `Load(slot)`, settings changes |

- **Open rule:** if unread > 0, open straight on the newest unread thread. Otherwise open where you left off.
- **Selection** is clamped by the presenter against the snapshot's list length. The view never writes to it (see UI-01).
- **Save gate:** `CanSave(state) → (bool, reasonKey)`. It returns false while stars > 0, during a sale, during a search, or while a raid is live. The row stays visible, greyed out, with its reason.
- The world keeps running, and the phone sets `moveScale 0.6` and `noSprint` (ux-designer §4).

## 5. Street-sale panel (`SaleModel`)

It wraps gameplay's `StreetDeal`. The UI never computes WTP. It only shows what `StreetDeal` returns.

| State | Shows | Input → next |
|---|---|---|
| `Reading` | name or type, 2 tells, mood, patience pips (3) | `E` → `Offering` · `Q` → `Closed` |
| `Offering` | product ◀▶ (W/S), qty, price ◀▶ (A/D, $5 steps), usual range after 3 sales of that product, ⚠ if any cop eye > 0 | `E` → `Waiting` (Offer intent) · `Q` → walk away |
| `Waiting` | customer thinking, 0.6 s | deal result → `Countered` / `Outcome` |
| `Countered(price)` | speech bubble with the number, one pip lost | `E` accept counter · A/D re-offer → `Waiting` · `Q` walk |
| `Outcome(Accepted/Walked/Robbed/Snitched)` | 1.2 s animation | → `Closed`; Robbed hands focus back to gameplay at once so you can punch |

Patience = `3 − StreetDeal.rounds`. The mood face shows the risk before you press. **Interrupts:** the panel closes with `Walked` when a search starts, stars go above 0, you take damage, or the customer gets more than `reach + 1 m` away. The panel is not saved, and saving is blocked while it is open.

## 6. Menus (`MenuModel`)

| Screen | Items | Enabled when |
|---|---|---|
| Main | Continue, New Game, Load, Settings, Quit | Continue/Load: `ISaveIndex` has at least 1 slot |
| Pause | Resume, Save, Load, Settings, Quit to menu, Quit to desktop | Save: `CanSave` |
| Slots | 3 manual + 1 autosave (`SlotMeta{playTime, savedAt, stage, thumb?}`) | Autosave is load-only |
| Confirm | Overwrite slot? / Load and lose N min? / Quit and lose N min? | Shown only if `now − lastSave > 60 s` |

Intents out: `NewGame`, `Load(slot)`, `Save(slot)`, `QuitToMenu`, `QuitApp`. `Pause` sets `timeScale 0`. Menus run on unscaled time.

## 7. Input focus and cursor (`FocusStack`)

Only the top context reads input. A transition **consumes the frame**: the key or click that opened or closed a context is not seen by the context below it (this generalizes `lockClick`).

| Context (low → high) | Cursor | Look | Move | Fire | E | Q | Tab | Esc/P |
|---|---|---|---|---|---|---|---|---|
| Gameplay | locked | yes | yes | yes | Interact | — | Phone | Pause |
| Phone | locked | yes (watch cops) | 60% | no | Select | Back | Close | Back, then Pause |
| Sale | locked | yes | no (WASD = panel) | no | Offer | Walk | ignored | Pause |
| Search (cop stop) | locked | yes | no | no | — | — | ignored | Pause |
| Pause / Main / Slots | free, visible | no | no | no | Select | Back | — | Back / Resume |
| Confirm | free | no | no | no | Yes | No | — | No |

- `CursorPolicy.For(topContext) → {lock, visible, look, moveScale, fire}` is a pure function. One Unity `CursorApplier` applies it. That replaces the 3 scattered writers (SnowGame.cs:424-425, :450, :432).
- In the Phone context, LMB = Select, with no pointer. A free cursor on the phone is **[Later]**, as a settings option.
- **Conflict for gameplay-programmer:** the planned bench product cycle on Q/E clashes with E (store) at the same bench. Suggest Q only (2 products in M1) or the scroll wheel while looking at the bench.

## 8. Tests (EditMode, `Tests/Sim/UI/`)
- `PhoneModel`: open-on-unread, back stack, selection clamp when a list shrinks, Save disabled with the right reason.
- `SaleModel`: a scripted `StreetDeal` stub drives every transition and every interrupt.
- `FocusStack`: the key table, and the frame-consume on open and close.
- `ToastQueue`: cap, priority, merge.
- `TextLog`: unread is derived, the round trip through `GameState` serialization keeps it.
- `HudPresenter`: a golden snapshot from a fixed `GameState` and `WorldFacts`.

The renderer, readability and feel need James in Unity.

## Bugs in the current HUD and phone

| ID | Severity | File:line | Steps | Impact | Suggested fix |
|---|---|---|---|---|---|
| UI-01 | Medium | SnowGame.Hud.cs:268 | Open the Jobs app while a job disappears | `OnGUI` writes `phoneSel`. It runs at least twice a frame (Layout and Repaint), so state depends on draw order | Clamp in the presenter; the view is read-only |
| UI-02 | Medium | SnowGame.cs:383-388 via Hud.cs:92 | Any frame in Play | `ActiveTarget()` changes `activeJob` from inside `OnGUI`, so the compass "auto-picks" a job as a side effect of drawing | Pick the job in the sim (`ObjectiveChanged`) |
| UI-03 | Medium | Hud.cs:92, :97, :268; SnowGame.cs:218, :362 | Play with the phone on Jobs | `Jobs()` and `LookTarget()` allocate lists, Jobs and strings 3-5 times per frame, plus `Money()` and concatenation strings → GC spikes against 60 fps | Build once per frame into the snapshot; cache strings when values change (needs a profiler check) |
| UI-04 | Medium | SnowGame.Play.cs:136 | Open the phone and move the mouse | The view keeps turning while you use the phone, and the hint at Hud.cs:279 says "click", which selects without a pointer | Make that deliberate via `CursorPolicy`; change the hint to "Click/Enter: select" |
| UI-05 | Medium | Play.cs:114, :129; SnowGame.cs:193 | Open the phone on Jobs with unread texts; or get a text with the phone open | `unread = 0` on any open, so texts are never seen; a text that arrives while you read it leaves a stale badge | Derive unread from `TextLog.read` |
| UI-06 | Medium | Hud.cs:257; Play.cs:122 | Get more than about 8 texts | Older texts are cut off by `break` and can't be scrolled (the wheel moves `phoneSel`). Story texts get lost | Thread view with scroll |
| UI-07 | Low | Play.cs:105 | Press Tab during a cop search | `UpdatePlay` returns early, so the phone can't toggle and `phoneRaise` freezes mid-animation | The Search context closes the phone on entry |
| UI-08 | Low | Play.cs:122-123 | Press Up/Down in Messages, Bank or Heat | It clicks and moves a hidden selection clamped to `Jobs().Count` | Per-app selection in `PhoneModel` |
| UI-09 | Low | SnowGame.cs:406-417 | Day ends with the phone open | The phone is still up next morning; old notes stay | Reset the focus stack on scene change |
| UI-10 | Low | SnowGame.cs:194, :197 | A text arrives right after "Seized" | The "new message" note can push an Alert note out of the 3-note cap | `ToastQueue` priority |
| UI-11 | Low | Hud.cs:98, :225 | A long prompt or note, or any future translation | Width is guessed as `Length*8`, so text overflows or clips its pill | `style.CalcSize` (IMGUI) or auto layout |
| UI-12 | Low | Hud.cs:97 | Get stopped by a cop while looking at a bench | The `[E]` prompt still shows, but E does nothing | Prompt is null outside the Gameplay context |
| UI-13 | Low | Hud.cs:258-260 | Any text | Sender colour is chosen by name strings ("Vince", "Pike", "Scanner") | `ContactDef.tint` |
| UI-14 | Low | Shapes.cs:30 via Hud.cs (about 40 calls) | Any frame | `Shapes.Hex` parses hex strings in every draw pass | Static readonly palette colours |

Already logged by others, not repeated: UX-02 (E = next app and interact), G-06 (packing with the phone open).

## Open questions
1. Should the phone keep mouse look live, so you can watch cops while texting (my default), or free the cursor for pointing?
2. Is IMGUI acceptable for the M1 "new HUD", with UI Toolkit in M2? Or does lead-programmer want UI Toolkit now?
3. Does a street sale freeze the customer and the player in place, which is needed if WASD drives the panel, or should moving away cancel it?

## Depends on
- **lead-programmer:** the `Sim/` asmdef, the `GameState` DTO, and the save index API.
- **gameplay-programmer:** the `StreetDeal` API (rounds, counter, outcome), the `Slot` enum, and the `Jobs` source.
- **ai-programmer:** per-cop awareness, the ghost position, the hide ring, and Known.
- **ux-designer / art-director:** timings, icons, and the phone skin.
- **narrative:** text loc keys.
