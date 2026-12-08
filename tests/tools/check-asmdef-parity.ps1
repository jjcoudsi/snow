<#
  Asmdef <-> shadow csproj parity check (W2-02 R1).

  The shadow-compile projects under tests/ShadowCompile are hand-written mirrors of the asmdefs under
  Assets/SNOW. If an asmdef reference changes and the csproj does not, the shadow compile can pass while
  Unity fails (or the reverse). This script fails on any difference.

  For every *.asmdef under -AsmdefRoot it finds the shadow csproj whose evaluated AssemblyName equals the
  asmdef "name", evaluates it with `dotnet msbuild -getItem` (so globs, imports and conditions are resolved
  exactly as the build sees them) and compares:
    references             asmdef names  vs  ProjectReference AssemblyNames (ReferenceOutputAssembly != false)
                                             + Reference DLLs from Library/ScriptAssemblies or tests/ShadowCompile/bin
    precompiledReferences  DLL file names vs  any other Reference DLL outside the Unity install
    noEngineReferences     true  => no UnityEngine*/UnityEditor* references; false => UnityEngine.CoreModule referenced
    includePlatforms       ["Editor"] => UnityEditor.CoreModule + UNITY_EDITOR; [] => neither (default flavor = Player)
    defineConstraints      each symbol defined (or, for "!SYM", not defined)
  It also fails on a shadow csproj with no matching asmdef.

  One tolerated gap: a package reference whose DLL is not in Library/ScriptAssemblies yet (Unity has not
  resolved the package) may be absent from the evaluated set, provided the csproj/Unity.props still name it
  (they include it with an Exists() condition). The check prints a NOTE for it.

  Usage: powershell -NoProfile -ExecutionPolicy Bypass -File tests\tools\check-asmdef-parity.ps1 [-AsmdefRoot <dir>] [-ShadowDir <dir>]
  Exit 0 = parity, 1 = mismatch, 2 = could not run.
#>
param(
  [string]$AsmdefRoot,
  [string]$ShadowDir
)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
if (-not $AsmdefRoot) { $AsmdefRoot = Join-Path $repo 'Assets\SNOW' }
if (-not $ShadowDir)  { $ShadowDir  = Join-Path $repo 'tests\ShadowCompile' }
$AsmdefRoot = (Resolve-Path $AsmdefRoot).Path
$ShadowDir  = (Resolve-Path $ShadowDir).Path

function Normalize([string]$p) { return ([System.IO.Path]::GetFullPath($p)).TrimEnd('\','/').ToLowerInvariant() }
function Under([string]$path, [string]$dir) { return (Normalize $path).StartsWith((Normalize $dir) + '\') }

$evalCache = @{}
function Get-Eval([string]$proj) {
  $key = Normalize $proj
  if ($evalCache.ContainsKey($key)) { return $evalCache[$key] }
  $out = & dotnet msbuild $proj -nologo '-getProperty:AssemblyName' '-getProperty:DefineConstants' '-getProperty:UnityEditorDir' '-getProperty:ScriptAssembliesDir' '-getProperty:ShadowDir' '-getItem:Reference' '-getItem:ProjectReference' 2>&1
  if ($LASTEXITCODE -ne 0) { throw "dotnet msbuild could not evaluate ${proj}:`n$($out -join "`n")" }
  $json = ($out -join "`n") | ConvertFrom-Json
  $evalCache[$key] = $json
  return $json
}
function Items($json, [string]$name) {
  if ($json.Items -and ($json.Items.PSObject.Properties.Name -contains $name)) { return @($json.Items.$name) }
  return @()
}

$fail = New-Object System.Collections.Generic.List[string]
$notes = New-Object System.Collections.Generic.List[string]

try {
  # Shadow projects (skip bin/obj), keyed by evaluated AssemblyName.
  $projects = @{}
  Get-ChildItem -Path $ShadowDir -Recurse -Filter *.csproj | Where-Object { $_.FullName -notmatch '\\(bin|obj)\\' } | ForEach-Object {
    $ev = Get-Eval $_.FullName
    $an = $ev.Properties.AssemblyName
    if ($projects.ContainsKey($an)) { $fail.Add("Two shadow projects build '$an': $($projects[$an]) and $($_.FullName)") }
    else { $projects[$an] = $_.FullName }
  }

  $asmdefs = @(Get-ChildItem -Path $AsmdefRoot -Recurse -Filter *.asmdef)
  if ($asmdefs.Count -eq 0) { throw "No *.asmdef under $AsmdefRoot" }
  $seen = @{}

  foreach ($a in $asmdefs) {
    $ad = Get-Content -Raw -Path $a.FullName | ConvertFrom-Json
    $name = $ad.name
    $rel = $a.FullName.Substring($AsmdefRoot.Length).TrimStart('\')
    $tag = "$name ($rel)"
    $seen[$name] = $true
    if (-not $projects.ContainsKey($name)) { $fail.Add("${tag}: no shadow csproj under tests/ShadowCompile has AssemblyName '$name'. Add one (or the asmdef is new and unmirrored)."); continue }
    $proj = $projects[$name]
    $projRel = $proj.Substring($repo.Length).TrimStart('\')
    $ev = Get-Eval $proj
    $p = $ev.Properties
    $unityManaged = Join-Path $p.UnityEditorDir 'Data\Managed'
    $unityDir = $p.UnityEditorDir
    $defines = @($p.DefineConstants -split ';' | Where-Object { $_ })

    # Classify Reference items.
    $csRefs = New-Object System.Collections.Generic.HashSet[string]
    $csPrecompiled = New-Object System.Collections.Generic.HashSet[string]
    $hasEngine = $false; $hasEditor = $false
    foreach ($r in (Items $ev 'Reference')) {
      $fp = $r.FullPath; $fn = $r.Filename
      if (Under $fp $unityManaged) {
        if ($fn -like 'UnityEditor*') { $hasEditor = $true } elseif ($fn -like 'UnityEngine*') { $hasEngine = $true }
      } elseif (Under $fp $unityDir) {
        # BCL / reference assemblies: not an asmdef concern.
      } elseif ((Under $fp $p.ScriptAssembliesDir) -or (Under $fp (Join-Path $p.ShadowDir 'bin'))) {
        [void]$csRefs.Add($fn)
      } else {
        [void]$csPrecompiled.Add("$fn$($r.Extension)")
      }
    }
    foreach ($pr in (Items $ev 'ProjectReference')) {
      if ($pr.ReferenceOutputAssembly -eq 'false') { continue }
      [void]$csRefs.Add((Get-Eval $pr.FullPath).Properties.AssemblyName)
    }

    # references
    $adRefs = @($ad.references | Where-Object { $_ })
    foreach ($ref in $adRefs) {
      if ($ref -like 'GUID:*') { $fail.Add("${tag}: reference '$ref' is by GUID; the parity check needs name references (untick 'Use GUIDs' in the asmdef inspector)."); continue }
      if (-not $csRefs.Contains($ref)) {
        $dll = Join-Path $p.ScriptAssembliesDir "$ref.dll"
        $src = (Get-Content -Raw $proj) + (Get-Content -Raw (Join-Path $ShadowDir 'Unity.props'))
        if (-not (Test-Path $dll) -and $src.Contains("$ref.dll")) {
          $notes.Add("${tag}: '$ref' not in Library/ScriptAssemblies yet; csproj names it conditionally, accepted.")
        } else {
          $fail.Add("${tag}: asmdef references '$ref' but $projRel does not. Add it to the csproj (or Unity.props).")
        }
      }
    }
    foreach ($ref in $csRefs) {
      if ($adRefs -notcontains $ref) { $fail.Add("${tag}: $projRel references '$ref' but the asmdef does not. Remove it from the csproj, or add it to the asmdef.") }
    }

    # precompiledReferences
    $adPre = @($ad.precompiledReferences | Where-Object { $_ })
    foreach ($d in $adPre) { if (-not $csPrecompiled.Contains($d)) { $fail.Add("${tag}: asmdef precompiledReferences has '$d' but $projRel does not reference it.") } }
    foreach ($d in $csPrecompiled) { if ($adPre -notcontains $d) { $fail.Add("${tag}: $projRel references precompiled '$d' but the asmdef's precompiledReferences does not.") } }
    if ($adPre.Count -gt 0 -and -not $ad.overrideReferences) { $fail.Add("${tag}: precompiledReferences is set but overrideReferences is false (Unity ignores the list).") }

    # noEngineReferences
    if ($ad.noEngineReferences) {
      if ($hasEngine -or $hasEditor) { $fail.Add("${tag}: asmdef has noEngineReferences=true but $projRel references UnityEngine/UnityEditor DLLs.") }
    } elseif (-not $hasEngine) {
      $fail.Add("${tag}: asmdef has noEngineReferences=false but $projRel references no UnityEngine DLLs.")
    }

    # includePlatforms / excludePlatforms
    $inc = @($ad.includePlatforms | Where-Object { $_ }); $exc = @($ad.excludePlatforms | Where-Object { $_ })
    $editorDefined = $defines -contains 'UNITY_EDITOR'
    if ($exc.Count -gt 0) { $fail.Add("${tag}: excludePlatforms [$($exc -join ',')] is not mirrored by the shadow compile; update tests/tools/check-asmdef-parity.ps1 and the csproj.") }
    if ($inc.Count -eq 1 -and $inc[0] -eq 'Editor') {
      if (-not $hasEditor) { $fail.Add("${tag}: includePlatforms=[Editor] but $projRel references no UnityEditor DLLs.") }
      if (-not $editorDefined) { $fail.Add("${tag}: includePlatforms=[Editor] but $projRel does not define UNITY_EDITOR.") }
    } elseif ($inc.Count -eq 0) {
      if ($hasEditor -or $editorDefined) { $fail.Add("${tag}: includePlatforms=[] (all platforms) but $projRel's default flavor references UnityEditor or defines UNITY_EDITOR; the player build would not see those.") }
    } else {
      $fail.Add("${tag}: includePlatforms [$($inc -join ',')] is not mirrored by the shadow compile; update tests/tools/check-asmdef-parity.ps1 and the csproj.")
    }

    # defineConstraints
    foreach ($c in @($ad.defineConstraints | Where-Object { $_ })) {
      if ($c -match '[|&()]') { $fail.Add("${tag}: defineConstraint '$c' uses an expression the parity check does not parse."); continue }
      if ($c.StartsWith('!')) {
        if ($defines -contains $c.Substring(1)) { $fail.Add("${tag}: defineConstraint '$c' but $projRel defines $($c.Substring(1)) (Unity would skip this assembly).") }
      } elseif ($defines -notcontains $c) {
        $fail.Add("${tag}: defineConstraint '$c' but $projRel does not define it (Unity would skip this assembly).")
      }
    }
  }

  foreach ($an in $projects.Keys) {
    if (-not $seen.ContainsKey($an)) { $fail.Add("Shadow project $($projects[$an].Substring($repo.Length).TrimStart('\')) builds '$an' but no asmdef under $AsmdefRoot has that name (renamed or deleted asmdef?).") }
  }
} catch {
  Write-Output "ASMDEF PARITY: ERROR $($_.Exception.Message)"
  exit 2
}

foreach ($n in $notes) { Write-Output "  NOTE $n" }
if ($fail.Count -gt 0) {
  foreach ($f in $fail) { Write-Output "  MISMATCH $f" }
  Write-Output "ASMDEF PARITY: FAIL ($($fail.Count) mismatch(es); asmdefs under $AsmdefRoot vs tests/ShadowCompile)"
  exit 1
}
Write-Output "ASMDEF PARITY: PASS ($($asmdefs.Count) asmdefs match their shadow projects)"
exit 0
