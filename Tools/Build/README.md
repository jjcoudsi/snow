# SNOW build scripts (M1-25)

Why `Tools/Build/` and not `tools/build.cmd` as the ROADMAP says: the repo already has a top-level `Tools/`, and `tools/` and `Tools/` collide on case-insensitive filesystems (macOS, Windows).

## Run

Close the Unity editor first (the scripts refuse if `Temp/UnityLockfile` exists).

- Windows: `Tools\Build\build.cmd` (add `mac` for a Mac build, `-snowDev` for a development build)
- macOS: `Tools/Build/build.sh` (default target is `win`; use `Tools/Build/build.sh mac` for a Mac build)

Needs Unity 6000.6.12f1 from Unity Hub plus the matching Build Support module for the target. Other install locations: set `UNITY_PATH` to the Unity executable.

The Windows build can be made on a Mac (Windows Build Support, Mono) but is best checked on the PC.

## Output

`Builds/<Windows|Mac>/SNOW-0.1.0-dev/SNOW.exe` (or `SNOW.app`). `Builds/` is git-ignored. Log: `Builds/build.log`. A build report (result, size, time, errors) is near the end of the log, and the script prints the last 40 lines and Unity's exit code (0 = success).

From inside the editor: SNOW > Build menu.

## If it fails

Send back `Builds/build.log` (whole file) and the exit code. Exit code 2 means the script could not start Unity (path or editor open), 1 means the build failed.

## Version

`Assets/SNOW/Scripts/Sim/GameVersion.cs` is the single source; a unit test checks it equals `bundleVersion` in ProjectSettings.

The build sets `PlayerSettings.bundleVersion` from `GameVersion`. After a version bump this can leave `ProjectSettings/ProjectSettings.asset` modified; review and commit that change with the bump.
