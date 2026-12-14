# SNOW

First-person co-op crime business shooter for PC, built in **Unity 6000.6.12f1** with URP.
Current version: **0.1.0** (Milestone 1, see `CHANGELOG.md`).

You run a soda route as cover, hide product in Snowcap Cola six-packs, take orders on a
pull-out phone, and fight or dodge the police before the debt collector comes.

The town, characters, HUD, phone and sounds are mostly built from code at runtime; game
rules live in a plain C# simulation under `Assets/SNOW/Scripts/Sim`.

## First-time setup (do this on ONE machine first)

1. Install **Unity Hub** and Unity **6000.6.12f1** (the version in
   `ProjectSettings/ProjectVersion.txt`). Add *Windows Build
   Support* on the PC or *Mac Build Support* on the Mac.
2. Install **Git LFS** once: `git lfs install` (GitHub Desktop does this for you).
3. Clone this repo (GitHub Desktop: File > Clone repository > `snow`).
4. In Unity Hub: **Add > Add project from disk**, pick the cloned `snow` folder, open it.
   If Hub asks which editor version, pick 6000.6.12f1. If it asks to enable the new Input
   System backends and restart, click **Yes**.
5. The first import takes a few minutes. SNOW then sets itself up: it creates a URP asset,
   the `Assets/Scenes/SNOW.unity` scene, and opens it. Press **Play**.
6. Commit and push what Unity generated (`ProjectSettings/`, `Packages/packages-lock.json`,
   `Assets/Scenes`, `Assets/SNOW/Settings`, `Assets/SNOW/Resources` and the `.meta` files).

## Second machine

Pull first, then open the project in Unity Hub. Opening it before pulling makes Unity
generate its own copies of the settings files, which then conflict.

## Open and play

Open the project in Unity Hub, open `Assets/Scenes/SNOW.unity` if it is not already open, and
press **Play**. Click the Game view to lock the cursor. Load and continue are in the main menu.

## Controls

Keyboard and mouse, from `Assets/SNOW/Resources/Input/Snow.inputactions`. Keys can be
rebound in the Settings screen.

| Key | Action |
|---|---|
| Mouse | Look |
| W A S D | Move |
| Left Shift | Sprint |
| Space | Jump |
| C (or Left Ctrl) | Crouch |
| Left click | Attack / fire |
| Right click | Aim |
| R | Reload |
| 1 / 2 / 3 / 4 | Fists / Pistol / Bag / Cash (5, 6 spare slots) |
| Mouse wheel | Scroll |
| E | Interact |
| Hold F | Pack at a station |
| Z / X | Mix down / mix up |
| Q | Walk away (sale) / previous phone app |
| Tab | Phone |
| Arrow keys, Enter | Move around and confirm on the phone and in menus |
| Esc | Back / menu |
| P | Pause |
| M | Mute |
| F1 | Dev panel (editor and development builds only) |
| F9 | Switch to the fallback HUD |

## Tests

No editor needed for either check (both need the .NET SDK):

- `tests\run.cmd`: builds and unit-tests the simulation (`Assets/SNOW/Scripts/Sim`) and runs
  the headless runner. Ends with `RUN: PASS` or `RUN: FAIL (step: ...)`.
- `tests\shadow-compile.cmd`: compiles all of `Assets/SNOW/Scripts` against the installed
  Unity DLLs (player, editor and editor-script flavours, plus an asmdef parity check). Needs
  `Library\ScriptAssemblies`, which Unity fills the first time it opens the project. Set
  `UNITY_EDITOR_DIR` to use another Unity install.

### Running the gates on macOS

`tests/run.sh` and `tests/shadow-compile.sh` do the same steps and print the same PASS/FAIL lines
as the `.cmd` files.

- `run.sh` sets `DOTNET_ROLL_FORWARD=Major`, so the net8.0 projects run on a newer SDK
  (e.g. only .NET 10 installed). Set the variable yourself to override.
- `shadow-compile.sh` reads the Unity version from `ProjectSettings/ProjectVersion.txt` and looks
  for it under `/Applications/Unity/Hub/Editor/<version>/Unity.app/Contents`. If that version is
  missing it falls back to the newest installed 6000.x with a `WARN` (results may differ from the
  project version); if none is installed it fails. `UNITY_EDITOR_DIR` (pointing at
  `Unity.app/Contents`) overrides the search.
- The asmdef parity step needs PowerShell 7 (`brew install --cask powershell`); without `pwsh` it
  is skipped with a `WARN` and the PASS line lists it as skipped.

## Where things are

| Path | What |
|---|---|
| `Assets/SNOW/Scripts/Sim/` | game rules in plain C# (story, economy, customers, police, combat, save, text) |
| `Assets/SNOW/Scripts/Game/` | Unity side: player, police, world, UI, audio, effects, save, dev panel |
| `Assets/SNOW/Resources/Data/` | tuning and content data (JSON) and player-facing strings (`strings/en.json`) |
| `Assets/SNOW/Resources/Input/Snow.inputactions` | key bindings |
| `Assets/SNOW/Scripts/Town.cs` | the town layout and buildings |
| `Assets/SNOW/Scripts/Editor/SnowSetup.cs` | first-open setup, menu **SNOW** |
| `tests/` | simulation tests, runner and shadow compile |
| `docs/` | game plan, architecture, roadmap, bug list |

## Known limits

- Single player only; co-op (Netcode for GameObjects) comes later.
- Raids are switched off in Milestone 1.
- Music and most sounds are made in code as placeholders.
