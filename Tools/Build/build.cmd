@echo off
rem SNOW one-command build (Windows). Usage: Tools\Build\build.cmd [win|mac] [-snowDev]
rem Override the editor with set UNITY_PATH=C:\path\to\Unity.exe
setlocal EnableExtensions
set "VERSION=6000.6.12f1"
set "ROOT=%~dp0..\.."
pushd "%ROOT%" >nul
set "ROOT=%CD%"
popd >nul
set "TARGET=win"
set "EXTRA="
:args
if "%~1"=="" goto argsdone
if /i "%~1"=="win" ( set "TARGET=win" & shift & goto args )
if /i "%~1"=="mac" ( set "TARGET=mac" & shift & goto args )
if /i "%~1"=="-snowDev" ( set "EXTRA=-snowDev" & shift & goto args )
echo Unknown argument: %~1 (use win^|mac and/or -snowDev)
exit /b 2
:argsdone
set "METHOD=Snow.EditorTools.SnowBuild.BuildWindows"
if /i "%TARGET%"=="mac" set "METHOD=Snow.EditorTools.SnowBuild.BuildMac"

set "UNITY=%UNITY_PATH:"=%"
if not defined UNITY if exist "%ProgramFiles%\Unity\Hub\Editor\%VERSION%\Editor\Unity.exe" set "UNITY=%ProgramFiles%\Unity\Hub\Editor\%VERSION%\Editor\Unity.exe"
if not defined UNITY if exist "%LOCALAPPDATA%\Programs\Unity\Hub\Editor\%VERSION%\Editor\Unity.exe" set "UNITY=%LOCALAPPDATA%\Programs\Unity\Hub\Editor\%VERSION%\Editor\Unity.exe"
if not defined UNITY echo Could not find Unity %VERSION%. Install it via Unity Hub ^(with Windows Build Support^), or set UNITY_PATH.& exit /b 2
if not exist "%UNITY%" echo UNITY_PATH does not exist: %UNITY%& exit /b 2
if exist "%ROOT%\Temp\UnityLockfile" echo The project looks open in the Unity editor ^(Temp\UnityLockfile exists^). Close the editor and run again ^(if no editor is running, delete that file^).& exit /b 2

if not exist "%ROOT%\Builds" mkdir "%ROOT%\Builds"
set "LOG=%ROOT%\Builds\build.log"
echo Building SNOW ^(%TARGET%^) with "%UNITY%"
"%UNITY%" -batchmode -quit -projectPath "%ROOT%" -executeMethod %METHOD% -logFile "%LOG%" %EXTRA%
set "CODE=%ERRORLEVEL%"
echo ----- last 40 lines of %LOG% -----
set "SNOW_LOG=%LOG%"
powershell -NoProfile -Command "if (Test-Path -LiteralPath $env:SNOW_LOG) { Get-Content -LiteralPath $env:SNOW_LOG -Tail 40 }"
echo Unity exit code: %CODE%
if "%CODE%"=="0" (echo OK: output is under Builds\) else (echo FAILED: send Builds\build.log back.)
exit /b %CODE%
