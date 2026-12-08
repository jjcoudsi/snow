@echo off
rem SNOW plain-C# checks: restore, build, unit-test Sim/, run the placeholder runner.
rem Usage (cmd or PowerShell, from anywhere): tests\run.cmd
setlocal
set "SLN=%~dp0Snow.sln"
set "STEP=restore"
dotnet restore "%SLN%" --nologo -v q || goto :fail
set "STEP=build"
dotnet build "%SLN%" -c Release --no-restore --nologo -v q || goto :fail
set "STEP=test"
dotnet test "%SLN%" -c Release --no-build --nologo -v q || goto :fail
set "STEP=runner"
dotnet run -c Release --no-build --project "%~dp0Snow.Sim.Runner\Snow.Sim.Runner.csproj" || goto :fail
echo RUN: PASS
endlocal & exit /b 0
:fail
echo RUN: FAIL (step: %STEP%)
endlocal & exit /b 1
