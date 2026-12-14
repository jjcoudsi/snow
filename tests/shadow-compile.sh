#!/usr/bin/env bash
# Shadow compile: builds Assets/SNOW/Scripts against an installed Unity editor's DLLs, no editor needed.
# macOS/Linux twin of tests/shadow-compile.cmd; same steps and PASS/FAIL line:
#   0. Parity        - tests/tools/check-asmdef-parity.ps1 (needs PowerShell 7: `pwsh`; skipped with a WARN if absent)
#   1. Player        - runtime scripts, UnityEngine only, no UNITY_EDITOR
#   2. Editor        - runtime scripts with UnityEditor + UNITY_EDITOR
#   3. EditorScripts - every Editor/ folder, against 2.
# Unity install: UNITY_EDITOR_DIR if set (macOS: .../Unity.app/Contents; Linux: .../Editor), else the version in
# ProjectSettings/ProjectVersion.txt under the Unity Hub folder, else the newest installed 6000.x (with a WARN).
# Needs Library/ScriptAssemblies, which Unity fills the first time it opens the project.
# Usage (from anywhere): tests/shadow-compile.sh
set -u
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO="$(cd "$HERE/.." && pwd)"
SC="$HERE/ShadowCompile"
ARGS=(-c Release --nologo -v q)
FAILED=""
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1

# --- locate Unity -----------------------------------------------------------------------------------------
editor_dir_for() { # $1 = version -> prints the editor dir if installed
  local v="$1" d
  for d in \
    "/Applications/Unity/Hub/Editor/$v/Unity.app/Contents" \
    "$HOME/Applications/Unity/Hub/Editor/$v/Unity.app/Contents" \
    "$HOME/Unity/Hub/Editor/$v/Editor" \
    "/opt/unity/editors/$v/Editor"; do
    [ -d "$d" ] && { echo "$d"; return 0; }
  done
  return 1
}
installed_6000() { # newest-first list of installed 6000.x versions
  local root
  for root in /Applications/Unity/Hub/Editor "$HOME/Applications/Unity/Hub/Editor" "$HOME/Unity/Hub/Editor" /opt/unity/editors; do
    [ -d "$root" ] && ls -1 "$root" 2>/dev/null | grep '^6000\.'
  done | sort -t. -k1,1nr -k2,2nr -k3,3Vr | uniq
}

if [ -n "${UNITY_EDITOR_DIR:-}" ]; then
  echo "[shadow] Unity: $UNITY_EDITOR_DIR (from UNITY_EDITOR_DIR)"
else
  WANT="$(sed -n 's/^m_EditorVersion: *//p' "$REPO/ProjectSettings/ProjectVersion.txt" 2>/dev/null | tr -d '\r')"
  if [ -n "$WANT" ] && UNITY_EDITOR_DIR="$(editor_dir_for "$WANT")"; then
    echo "[shadow] Unity $WANT: $UNITY_EDITOR_DIR"
  else
    UNITY_EDITOR_DIR=""
    for v in $(installed_6000); do
      if d="$(editor_dir_for "$v")"; then UNITY_EDITOR_DIR="$d"; GOT="$v"; break; fi
    done
    if [ -z "$UNITY_EDITOR_DIR" ]; then
      echo "[shadow] ERROR: Unity ${WANT:-?} (ProjectSettings/ProjectVersion.txt) is not installed and no 6000.x editor was found."
      echo "[shadow]        Install it with Unity Hub, or set UNITY_EDITOR_DIR (macOS: .../Unity.app/Contents)."
      echo "SHADOW COMPILE: FAIL (failed: UnityNotFound)"
      exit 1
    fi
    echo "[shadow] WARN: Unity ${WANT:-?} (ProjectSettings/ProjectVersion.txt) is not installed; falling back to $GOT at $UNITY_EDITOR_DIR."
    echo "[shadow] WARN: API differences between $GOT and ${WANT:-the project version} can cause false passes or failures."
  fi
fi
export UNITY_EDITOR_DIR

# --- steps -------------------------------------------------------------------------------------------------
SKIPPED=""
echo "[shadow] Parity"
if command -v pwsh >/dev/null 2>&1; then
  pwsh -NoProfile -File "$HERE/tools/check-asmdef-parity.ps1" || FAILED="$FAILED Parity"
else
  echo "[shadow] WARN: Parity skipped: PowerShell 7 (pwsh) not installed (brew install --cask powershell)."
  SKIPPED=" Parity"
fi

echo "[shadow] Player"
dotnet build "$SC/ShadowCompile.csproj" "${ARGS[@]}" -p:ShadowFlavor=Player || FAILED="$FAILED Player"
echo "[shadow] Editor"
dotnet build "$SC/ShadowCompile.csproj" "${ARGS[@]}" -p:ShadowFlavor=Editor || FAILED="$FAILED Editor"
if [ -z "$FAILED" ]; then
  echo "[shadow] EditorScripts"
  dotnet build "$SC/Editor/ShadowCompile.Editor.csproj" "${ARGS[@]}" || FAILED="$FAILED EditorScripts"
else
  echo "[shadow] EditorScripts skipped: runtime scripts did not compile"
fi

if [ -n "$FAILED" ]; then
  echo "SHADOW COMPILE: FAIL (failed:$FAILED)"
  exit 1
fi
if [ -n "$SKIPPED" ]; then
  echo "SHADOW COMPILE: PASS (Player, Editor, EditorScripts; skipped:$SKIPPED)"
else
  echo "SHADOW COMPILE: PASS (Parity, Player, Editor, EditorScripts)"
fi
exit 0
