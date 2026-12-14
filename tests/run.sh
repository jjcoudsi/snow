#!/usr/bin/env bash
# SNOW plain-C# checks: restore, build, unit-test Sim/, run the placeholder runner.
# macOS/Linux twin of tests/run.cmd. Usage (from anywhere): tests/run.sh
# Projects target net8.0; DOTNET_ROLL_FORWARD=Major lets a newer SDK/runtime (e.g. only .NET 10 installed)
# run the tests and the runner. Set it yourself to override (e.g. DOTNET_ROLL_FORWARD=Disable).
# Only one gate run at a time: a mkdir lock (portable; macOS has no flock) in tests/.run.lock.
# SNOW_LOCK_WAIT_SEC (default 600) = how long to wait for the lock; SNOW_LOCK_STALE_SEC (default 1800) = age after which a lock is stale.
# A failing test run keeps its TRX report in tests/TestResults/ and prints the failing test names.
set -u
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
SLN="$HERE/Snow.sln"
export DOTNET_ROLL_FORWARD="${DOTNET_ROLL_FORWARD:-Major}"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1

LOCK="$HERE/.run.lock"
WAIT_SEC="${SNOW_LOCK_WAIT_SEC:-600}"
STALE_SEC="${SNOW_LOCK_STALE_SEC:-1800}"
HAVE_LOCK=0
release_lock() { [ "$HAVE_LOCK" = 1 ] && rm -rf "$LOCK"; HAVE_LOCK=0; }
trap release_lock EXIT
trap 'exit 130' INT
trap 'exit 143' TERM

lock_age() { # seconds since the lock dir was last modified (portable GNU/BSD stat)
  local m; m=$(stat -c %Y "$LOCK" 2>/dev/null || stat -f %m "$LOCK" 2>/dev/null) || { echo 0; return; }
  echo $(( $(date +%s) - m ))
}
waited=0
until mkdir "$LOCK" 2>/dev/null; do
  if [ -d "$LOCK" ] && [ "$(lock_age)" -gt "$STALE_SEC" ]; then
    echo "RUN: removing stale lock ($LOCK, older than ${STALE_SEC}s, holder: $(cat "$LOCK/info" 2>/dev/null))"
    rm -rf "$LOCK"; continue
  fi
  if [ "$waited" -ge "$WAIT_SEC" ]; then
    echo "RUN: FAIL (step: lock) another gate run holds $LOCK ($(cat "$LOCK/info" 2>/dev/null)); gave up after ${WAIT_SEC}s"
    exit 1
  fi
  [ "$waited" -eq 0 ] && echo "RUN: another gate run is in progress ($(cat "$LOCK/info" 2>/dev/null)); waiting up to ${WAIT_SEC}s..."
  sleep 5; waited=$((waited + 5))
done
HAVE_LOCK=1
echo "pid $$ started $(date '+%Y-%m-%d %H:%M:%S')" > "$LOCK/info"

fail() { echo "RUN: FAIL (step: $1)"; exit 1; }

dotnet restore "$SLN" --nologo -v q || fail restore
dotnet build "$SLN" -c Release --no-restore --nologo -v q || fail build

RESULTS="$HERE/TestResults"
TRX="run-$(date +%Y%m%d-%H%M%S)-$$.trx"
if dotnet test "$SLN" -c Release --no-build --nologo -v q \
     --logger "trx;LogFileName=$TRX" --results-directory "$RESULTS"; then
  find "$RESULTS" -name "$TRX" -delete 2>/dev/null
else
  echo "RUN: failing tests:"
  find "$RESULTS" -name "$TRX" -exec grep -h 'outcome="Failed"' {} + 2>/dev/null \
    | sed -n 's/.*testName="\([^"]*\)".*/  - \1/p' | sort -u
  echo "RUN: TRX kept: $(find "$RESULTS" -name "$TRX" 2>/dev/null | head -1)"
  fail test
fi

dotnet run -c Release --no-build --project "$HERE/Snow.Sim.Runner/Snow.Sim.Runner.csproj" || fail runner
echo "RUN: PASS"
