#!/usr/bin/env bash
# SNOW plain-C# checks: restore, build, unit-test Sim/, run the placeholder runner.
# macOS/Linux twin of tests/run.cmd. Usage (from anywhere): tests/run.sh
# Projects target net8.0; DOTNET_ROLL_FORWARD=Major lets a newer SDK/runtime (e.g. only .NET 10 installed)
# run the tests and the runner. Set it yourself to override (e.g. DOTNET_ROLL_FORWARD=Disable).
set -u
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
SLN="$HERE/Snow.sln"
export DOTNET_ROLL_FORWARD="${DOTNET_ROLL_FORWARD:-Major}"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1

fail() { echo "RUN: FAIL (step: $1)"; exit 1; }

dotnet restore "$SLN" --nologo -v q || fail restore
dotnet build "$SLN" -c Release --no-restore --nologo -v q || fail build
dotnet test "$SLN" -c Release --no-build --nologo -v q || fail test
dotnet run -c Release --no-build --project "$HERE/Snow.Sim.Runner/Snow.Sim.Runner.csproj" || fail runner
echo "RUN: PASS"
