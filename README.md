# SNOW

First-person co-op crime business shooter for PC, built in **Unity 6 (6.3 LTS)** with URP.
You run a soda route as cover, hide product in Snowcap Cola six-packs, take orders on a
pull-out phone, and fight or dodge the police before the debt collector comes.

This is the Unity port of the browser prototype. Everything (town, characters, HUD, phone,
sounds) is built from code at runtime, so there are no art assets yet.

## First-time setup (do this on ONE machine first)

1. Install **Unity Hub** and **Unity 6.3 LTS** (any 6000.3.x patch). Add *Windows Build
   Support* on the PC or *Mac Build Support* on the Mac.
2. Install **Git LFS** once: `git lfs install` (GitHub Desktop does this for you).
3. Clone this repo (GitHub Desktop: File > Clone repository > `snow`).
4. In Unity Hub: **Add > Add project from disk**, pick the cloned `snow` folder, open it.
   If Hub asks which editor version, pick your 6000.3.x. If it asks to enable the new Input
   System backends and restart, click **Yes**.
5. The first import takes a few minutes. SNOW then sets itself up: it creates a URP asset,
   the `Assets/Scenes/SNOW.unity` scene, and opens it. Press **Play**.
6. Commit and push what Unity generated (`ProjectSettings/`, `Packages/packages-lock.json`,
   `Assets/Scenes`, `Assets/SNOW/Settings`, `Assets/SNOW/Resources` and the `.meta` files).

## Second machine

Pull first, then open the project in Unity Hub. Opening it before pulling makes Unity
generate its own copies of the settings files, which then conflict.

## Controls

Mouse look (click the Game view to lock the cursor) · WASD move · Shift sprint · Space jump ·
C crouch · Left click shoot or punch · R reload · 1-5 inventory · E interact · hold F to pack
at a bench (Z / X change the special-can mix) · Tab phone (Q / E switch apps, Up / Down and
Enter set the job the compass follows) · P or Esc pause · M mute.

## Where things are

| Path | What |
|---|---|
| `Assets/SNOW/Scripts/SnowConfig.cs` | every tuning value (create an asset via Assets > Create > SNOW > Config to tune in the Inspector) |
| `Assets/SNOW/Scripts/SnowGame*.cs` | game state and economy, movement / weapons / police, HUD and phone |
| `Assets/SNOW/Scripts/Town.cs` | the town layout and buildings |
| `Assets/SNOW/Scripts/Person.cs` | the cartoon characters |
| `Assets/SNOW/Scripts/Editor/SnowSetup.cs` | first-open setup, menu **SNOW** |

## Known limits of this first port

- Single player only; co-op (Netcode for GameObjects) comes later.
- The HUD uses Unity's immediate-mode GUI as a placeholder for a proper UI Toolkit HUD.
- The "dark shift" in fights darkens light and sky but does not desaturate yet (needs a URP
  post-processing Volume).
- Placeholder synthesised sounds.
