@echo off
rem Shadow compile: builds Assets/SNOW/Scripts against the installed Unity 6.6 DLLs, no editor needed.
rem   0. Parity  - tests\tools\check-asmdef-parity.ps1 checks each asmdef under Assets\SNOW against its
rem                hand-written shadow csproj (references, precompiled, platforms, engine refs, define constraints).
rem   1. Player  - runtime scripts, UnityEngine only, no UNITY_EDITOR (what a standalone build sees)
rem   2. Editor  - runtime scripts with UnityEditor + UNITY_EDITOR (what the editor's Assembly-CSharp sees)
rem   3. EditorScripts - every Editor/ folder, against 2. (Assembly-CSharp-Editor)
rem Set UNITY_EDITOR_DIR to point at another Unity install (the folder that holds Data\Managed).
rem Needs Library\ScriptAssemblies, which Unity fills the first time it opens the project.
rem Usage (cmd or PowerShell, from anywhere): tests\shadow-compile.cmd
setlocal
set "SC=%~dp0ShadowCompile"
set "ARGS=-c Release --nologo -v q"
set "FAILED="

echo [shadow] Parity
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0tools\check-asmdef-parity.ps1" || set "FAILED=%FAILED% Parity"

echo [shadow] Player
dotnet build "%SC%\ShadowCompile.csproj" %ARGS% -p:ShadowFlavor=Player || set "FAILED=%FAILED% Player"
echo [shadow] Editor
dotnet build "%SC%\ShadowCompile.csproj" %ARGS% -p:ShadowFlavor=Editor || set "FAILED=%FAILED% Editor"
if not defined FAILED (
  echo [shadow] EditorScripts
  dotnet build "%SC%\Editor\ShadowCompile.Editor.csproj" %ARGS% || set "FAILED=%FAILED% EditorScripts"
) else (
  echo [shadow] EditorScripts skipped: runtime scripts did not compile
)

if defined FAILED (
  echo SHADOW COMPILE: FAIL ^(failed:%FAILED%^)
  endlocal & exit /b 1
)
echo SHADOW COMPILE: PASS ^(Parity, Player, Editor, EditorScripts^)
endlocal & exit /b 0
