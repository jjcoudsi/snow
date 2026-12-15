#!/usr/bin/env bash
# SNOW one-command build (macOS/Linux shell). Usage: Tools/Build/build.sh [win|mac] [-snowDev]
# Override the editor with UNITY_PATH=/path/to/Unity binary.
set -u
VERSION="6000.6.12f1"
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
TARGET="win"; EXTRA=()
for a in "$@"; do
  case "$a" in
    win|mac) TARGET="$a" ;;
    -snowDev) EXTRA+=("-snowDev") ;;
    *) echo "Unknown argument: $a (use win|mac and/or -snowDev)"; exit 2 ;;
  esac
done
METHOD="Snow.EditorTools.SnowBuild.BuildWindows"; [ "$TARGET" = "mac" ] && METHOD="Snow.EditorTools.SnowBuild.BuildMac"

UNITY="${UNITY_PATH:-}"
if [ -z "$UNITY" ]; then
  for c in "/Applications/Unity/Hub/Editor/$VERSION/Unity.app/Contents/MacOS/Unity" \
           "$HOME/Unity/Hub/Editor/$VERSION/Editor/Unity"; do
    [ -x "$c" ] && UNITY="$c" && break
  done
fi
if [ -z "$UNITY" ] || [ ! -x "$UNITY" ]; then
  echo "Could not find Unity $VERSION. Install it via Unity Hub (with the Windows/Mac Build Support module for your target), or set UNITY_PATH."
  exit 2
fi
if [ -f "$ROOT/Temp/UnityLockfile" ]; then
  echo "The project looks open in the Unity editor (Temp/UnityLockfile exists). Close the editor and run again (if no editor is running, delete that file)."
  exit 2
fi

mkdir -p "$ROOT/Builds"
LOG="$ROOT/Builds/build.log"
echo "Building SNOW ($TARGET) with $UNITY"
"$UNITY" -batchmode -quit -projectPath "$ROOT" -executeMethod "$METHOD" -logFile "$LOG" ${EXTRA[@]+"${EXTRA[@]}"}
CODE=$?
echo "----- last 40 lines of $LOG -----"
tail -n 40 "$LOG" 2>/dev/null
echo "Unity exit code: $CODE"
[ $CODE -eq 0 ] && echo "OK: output is under $ROOT/Builds/" || echo "FAILED: send Builds/build.log back."
exit $CODE
