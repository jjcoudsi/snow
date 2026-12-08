# release-manager — Wave 1

**Summary**
- Version scheme `0.M.P`. M1 "Fists and $200" ships as **0.1.0**. The version lives in 3 places (PlayerSettings, a Sim constant, the save envelope), and a build-time check fails any build where they disagree.
- Today `bundleVersion: 1.0`, `companyName: DefaultCompany` and `productName: snow` are all wrong. Fix them **before** the save system lands, because company and product names set the save folder path.
- There is no LFS today (`.gitattributes` stores binaries directly, the pack is 19 MB) and that is fine for M1. There are no tags, no CHANGELOG, and the README is stale (Unity 6.3, co-op, 7-day debt, "no art assets", an LFS step that contradicts `.gitattributes`).

## 1. Current state (read-only checks)

| Item | Found | Action |
|---|---|---|
| `ProjectSettings.asset:150` bundleVersion | `1.0` | Set to `0.1.0` when M1 ships. Use `0.1.0-dev` until then. |
| `:15-16` companyName / productName | `DefaultCompany` / `snow` | Set to the studio name / `SNOW` **before save/load merges**. `Application.persistentDataPath` = `%USERPROFILE%\AppData\LocalLow\<company>\<product>`, so changing these later orphans every save. |
| `ProjectVersion.txt` | `6000.6.12f1` | README still says 6.3 LTS. Fix it in the M1 README pass. |
| Scripting backend | Mono (default), apiCompat .NET Std 2.1 | Keep Mono for M1 (faster builds). Decide on IL2CPP later. |
| Scenes in build | `Assets/Scenes/SNOW.unity` only | OK |
| Tags | none | First tag is `v0.1.0`. |
| Branches | `feat/empire-m1` = `main` (0 commits apart). `unity-6.6` is already merged into main. | `unity-6.6` can be deleted (James does it). |
| Untracked | `docs/studio/` | Commit it with the M1 plan, or decide to keep it local. |

## 2. Version scheme

`0.MILESTONE.PATCH`, for example `0.1.0` = M1, `0.1.1` = an M1 hotfix, `0.2.0` = M2 "The Corner". **1.0.0** is reserved for a public release (after M6 at the earliest; producer decides). Between milestones the version carries a `-dev` suffix (`0.2.0-dev`), so a dev build can never be mistaken for a hand-off build.

| Where | Value | Who reads it |
|---|---|---|
| `PlayerSettings.bundleVersion` | `0.1.0` | `Application.version`, the window title, Player.log |
| `Assets/SNOW/Scripts/Sim/GameVersion.cs` | `public const string Version = "0.1.0";` | Sim, the save envelope, the 1,000-run report header. Sim can't touch `Application.version` (no UnityEngine). |
| Save envelope | `schemaVersion` (int) + `gameVersion` (string) | Loader and migrations (technical-director §4) |

Rules:
- **schemaVersion is separate from gameVersion.** Bump it only when the save shape changes, and every bump commits `Tests/Fixtures/save_vN.json`. M1 ships schema **1**.
- **One source of truth:** an Editor `IPreprocessBuildWithReport` fails the build if `PlayerSettings.bundleVersion != GameVersion.Version` (lead-programmer owns it; needs Unity test). A dotnet test can also grep `ProjectSettings.asset` against the constant without Unity.
- **Build id:** the debug menu and Player.log print `GameVersion.Version + "+" + <git short hash>`. The hash is baked by the same pre-build step into a generated file; the editor shows `+editor`.
- A tag names exactly one commit: `v0.1.0` is never moved or reused. A late fix ships as `0.1.1`.

## 3. Milestone hand-off checklist (run once per milestone; all boxes ticked or it doesn't ship)

| # | Check | Evidence |
|---|---|---|
| 1 | Work is on its milestone branch (`m1/fists-and-200`, or keep `feat/empire-m1`), rebased on `main` | `git log main..HEAD` |
| 2 | `.\tests\run.cmd` is green: unit tests plus purity tests | Exit code 0 |
| 3 | 1,000-run sim is green: 0 softlocks, 0 exceptions, balance gates pass | `tests/out/summary.md` attached to the PR |
| 4 | **0 Critical, 0 High** open; at most 5 Medium (qa-lead gate) | Bug table in the PR |
| 5 | `docs/PLAYTEST_M1.md` filled in by James: 15-minute run, 0 red Console errors, the VISION "done when" sentence completed | The doc, with date and build id |
| 6 | Unity Console clean after import (no compile errors or warnings flood) | James, needs Unity test |
| 7 | Every new asset has its `.meta` committed, and there are no orphan `.meta` files | `git status` clean after Unity closes. Each `git ls-files Assets` path should have a matching `.meta`. |
| 8 | Version bumped in all 3 places; the build-time check passes | Windows build succeeds |
| 9 | Save fixture `save_v<schema>.json` committed if the schema changed; the old fixtures still load | Test output |
| 10 | `CHANGELOG.md` entry written (format in §6) | Diff |
| 11 | README updated: **Unity 6.6 (6000.6.12f1)**, single-player, open campaign not 7 days, the LFS line matches `.gitattributes`, the new controls (fists, stars, save) | Diff |
| 12 | Windows standalone build made with §4 and smoke-tested outside the editor | Zip name + build id in the PR |
| 13 | **Draft PR** to `main` with: summary, CHANGELOG excerpt, sim summary, bug counts, playtest link | PR URL |
| 14 | After James approves and merges: tag `v0.M.0` on the merge commit and push the tag | `git tag` |

## 4. Windows standalone build (James, in Unity 6.6)

Needs Unity test: menu names are from Unity 6 Build Profiles and may shift slightly in 6.6.

1. **Unity Hub > Installs > 6000.6.12f1 > Add modules:** tick *Windows Build Support (Mono)* if it is missing.
2. Close Unity, then run `git status`. It must be clean before you build.
3. Open the project. **File > Build Profiles** (Ctrl+Shift+B). Under *Platforms*, pick **Windows**. If it isn't active, click **Switch Platform**.
4. **Scene List:** only `Assets/Scenes/SNOW.unity`, ticked.
5. **Player Settings** (button in the window): confirm *Company Name*, *Product Name* = `SNOW`, *Version* = `0.1.0`. Leave *Fullscreen Mode* and 1920x1080 as they are.
6. Pick a build type:
   - **Dev build (debug menu on):** tick **Development Build**. Leave *Script Debugging* and *Autoconnect Profiler* off unless you are chasing something. The debug menu should check `Debug.isDebugBuild`, which is true here and false in release.
   - **Hand-off build:** untick Development Build.
7. **Build.** Choose a folder **outside the repo**: `C:\Dev\snow-builds\0.1.0\dev\` or `...\0.1.0\release\`. Unity must never write into `C:\Dev\snow\` (the `/Build/` and `/Builds/` ignore rules only cover the root, so other folders inside the repo would show up in git).
8. Run `SNOW.exe`. Check: the title screen, new game, a 2-minute play, save, quit, relaunch, load. Then open `%USERPROFILE%\AppData\LocalLow\<Company>\SNOW\Player.log`. Any exception counts as Critical.
9. Zip the folder as `SNOW-0.1.0-win64-<release|dev>-<hash>.zip`. Leave out `*_BurstDebugInformation_DoNotShip` if it exists.
10. Run `git status` again. It must be clean (a build can dirty `ProjectSettings`; commit that only if the change was intended).

## 5. Git hygiene

- **LFS: not for M1.** `.gitattributes` deliberately stores binaries as `binary` because LFS isn't on the Mac. The pack is 19.4 MB. The biggest files are about 1 MB preview PNGs in `Tools/Blender/previews` (9.2 MB) and `Resources/Art` (7.3 MB, 32 FBX). The README's step 2 ("install Git LFS") contradicts this; reword it as "not used yet".
- **Move to LFS when any one of these holds:** a single file is over 10 MB, the repo pack is over 300 MB, or real audio or texture sets land (likely M2-M3). To migrate, install LFS on **both** machines first, then add `*.fbx *.png *.wav *.ogg *.psd *.blend filter=lfs diff=lfs merge=lfs -text`, then run `git lfs migrate` on a fresh branch (never on main history without James).
- **Churn watch:** re-rendering `Tools/Blender/previews/*.png` adds about 9 MB of history each time. Commit previews only when the art changes.
- **.meta:** always commit them together with their asset, and commit a rename or delete as a pair.
- **Commits:** conventional prefixes, as the repo already does (`feat:`, `fix:`, `build:`, `docs:`, `test:`). These feed the CHANGELOG.
- **.gitignore:** take devops' `tests/` additions (`!/tests/**/*.csproj`, `bin/obj/out`). Builds stay outside the repo, so no other change is needed.

## 6. `CHANGELOG.md` format (repo root, newest first, written for James, not for git)

```markdown
# Changelog
All notable changes to SNOW. Versions are 0.<milestone>.<patch>.

## [Unreleased]

## [0.1.0] - 2027-MM-DD - M1 "Fists and $200"
Save schema: 1 · Unity 6000.6.12f1 · Build: <short hash>
### Added
- New opening: Dex fronts your first bag.
### Changed
- You start with fists and $200 (was pistol and $400).
### Fixed
- Raid squad now shoots back (BUG-ID).
### Removed
- 7-day debt timer and 3-strike game over.
### Known issues
- Cops can snag on corners (Medium, QA-3).
```
Sections are Added / Changed / Fixed / Removed / Known issues, and empty sections are left out. Keep player-facing wording; no real-drug terms (per the brief).

## Open questions
1. What company name goes into PlayerSettings? It is permanent once saves ship.
2. Branch per milestone (`m1/...`), or keep `feat/empire-m1`?
3. Should hand-off zips live somewhere shared (a Drive folder or GitHub Releases as a draft), or only on James's PC?

## Depends on
- **lead-programmer:** `GameVersion.cs`, the pre-build version and hash check, `Debug.isDebugBuild` gating for the debug menu.
- **devops-engineer:** `tests\run.cmd`, the 1,000-run runner and the `.gitignore` lines.
- **qa-lead:** severity gate and `docs/PLAYTEST_M1.md`. **technical-director / engine-programmer:** save envelope (`schemaVersion`, `gameVersion`) and fixtures.
- **producer:** milestone dates and the 1.0.0 definition.
