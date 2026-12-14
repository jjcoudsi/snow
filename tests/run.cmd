@echo off
rem SNOW plain-C# checks: restore, build, unit-test Sim/, run the placeholder runner.
rem Usage (cmd or PowerShell, from anywhere): tests\run.cmd
rem Only one gate run at a time: mkdir lock tests\.run.lock (waits up to 600 s; a lock older than 30 min is treated as stale).
rem A failing test run keeps its TRX report in tests\TestResults\ and prints the failing test names.
setlocal EnableDelayedExpansion
set "SLN=%~dp0Snow.sln"
set "LOCK=%~dp0.run.lock"
set "RESULTS=%~dp0TestResults"
set "HAVELOCK="
set "WAITED=0"
set "STEP=lock"
:acquire
mkdir "%LOCK%" 2>nul && goto :locked
rem stale check: lock dir not modified for 30 minutes (forfiles /d needs a date, so use PowerShell)
powershell -NoProfile -Command "if ((Test-Path '%LOCK%') -and ((Get-Date) - (Get-Item '%LOCK%').LastWriteTime).TotalMinutes -gt 30) { exit 1 } else { exit 0 }"
if errorlevel 1 (
  echo RUN: removing stale lock %LOCK%
  rmdir /s /q "%LOCK%"
  goto :acquire
)
if !WAITED! GEQ 600 goto :fail
if "!WAITED!"=="0" echo RUN: another gate run is in progress, waiting up to 600 s...
timeout /t 5 /nobreak >nul
set /a WAITED+=5
goto :acquire
:locked
set "HAVELOCK=1"
echo started %DATE% %TIME% > "%LOCK%\info"
set "STEP=restore"
dotnet restore "%SLN%" --nologo -v q || goto :fail
set "STEP=build"
dotnet build "%SLN%" -c Release --no-restore --nologo -v q || goto :fail
set "STEP=test"
set "TRX=run-%RANDOM%%RANDOM%.trx"
dotnet test "%SLN%" -c Release --no-build --nologo -v q --logger "trx;LogFileName=!TRX!" --results-directory "%RESULTS%" && goto :testok
echo RUN: failing tests:
powershell -NoProfile -Command "Get-ChildItem -Path '%RESULTS%' -Recurse -Filter '!TRX!' | Select-String 'outcome=\"Failed\"' | ForEach-Object { if ($_.Line -match 'testName=\"([^\"]*)\"') { '  - ' + $Matches[1] } } | Sort-Object -Unique"
echo RUN: TRX kept in %RESULTS% as !TRX!
goto :fail
:testok
del /s /q "%RESULTS%\!TRX!" >nul 2>nul
set "STEP=runner"
dotnet run -c Release --no-build --project "%~dp0Snow.Sim.Runner\Snow.Sim.Runner.csproj" || goto :fail
echo RUN: PASS
if defined HAVELOCK rmdir /s /q "%LOCK%"
endlocal & exit /b 0
:fail
echo RUN: FAIL (step: !STEP!)
if defined HAVELOCK rmdir /s /q "%LOCK%"
endlocal & exit /b 1
