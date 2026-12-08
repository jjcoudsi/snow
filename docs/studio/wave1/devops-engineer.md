# devops-engineer — Wave 1

**Summary**
- This machine can already run tests without Unity: .NET SDK **8.0.426** and **11.0.100** are installed at `C:\Program Files\dotnet` (`dotnet --version` = 11.0.100). Nothing needs installing, except that the first `dotnet restore` needs network access for NuGet.
- Plan: three small projects under `tests/` that link `Assets/SNOW/Scripts/Sim/**/*.cs` and compile it as **netstandard2.1 / C# 9**, the same API level Unity uses. Then xUnit tests, a 1,000-playthrough console runner, and one command, `tests\run.cmd`.
- Blockers: `Assets/SNOW/Scripts/Sim/` does not exist yet, and `.gitignore` blocks every `*.csproj` (confirmed with `git check-ignore`). Both are fixed by four `.gitignore` lines and the lead programmer creating Sim/. All of this is M1 work.

## 1. What I found (read-only commands)

| Check | Result |
|---|---|
| `dotnet --list-sdks` | 8.0.426, 11.0.100 |
| Runtimes | NETCore.App 8.0.32, 10.0.15, 11.0.0 |
| Unity | 6000.6.12f1, `apiCompatibilityLevel: 6` (.NET Standard 2.1) |
| `Assets/SNOW/Scripts/Sim/` | **Missing.** All 12 scripts (3,847 lines) are MonoBehaviour-side. `SnowTypes.cs:4` and `SnowConfig.cs:4` have `using UnityEngine`. |
| asmdefs | None. Everything compiles into Assembly-CSharp. |
| `.gitignore` | `*.csproj` and `*.sln` match at any depth, so `tests/Snow.Sim/Snow.Sim.csproj` is ignored. `/[Oo]bj/` is anchored to the root, so `tests/**/obj` would **not** be ignored. `*.slnx` is not matched. |
| `.gitattributes` | `*.cs text eol=lf`. No LFS. |
| CI | No `.github/`. Remote is `github.com/jjcoudsi/snow`. `gh` is not installed. |

## 2. Layout (all outside `Assets/`, so Unity never sees it)

```
tests/
  Directory.Build.props      LangVersion 9.0, Nullable disable, TreatWarningsAsErrors, Deterministic
  Directory.Packages.props   pinned NuGet versions (central package management)
  Snow.slnx                  optional; *.slnx is not gitignored (SDK 9.0.200+ only)
  run.cmd                    the one command
  Snow.Sim/Snow.Sim.csproj   netstandard2.1 library, links the Sim sources
  Snow.Sim.Tests/            net8.0 xUnit, references Snow.Sim
  Snow.Sim.Runner/           net8.0 console, references Snow.Sim
```

**Why a separate netstandard2.1 library:** if a Sim file uses an API that Unity's profile lacks, or a C# 10+ feature (file-scoped namespaces, `record struct`, global usings), the build fails here instead of in the Unity editor. There are no Unity DLLs on the reference path, so any `UnityEngine` type also fails to compile. That is the strongest static check, and it costs nothing.

`tests/Snow.Sim/Snow.Sim.csproj` (core):
```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>netstandard2.1</TargetFramework>
    <EnableDefaultCompileItems>false</EnableDefaultCompileItems>
  </PropertyGroup>
  <ItemGroup>
    <Compile Include="../../Assets/SNOW/Scripts/Sim/**/*.cs"
             Link="Sim/%(RecursiveDir)%(Filename)%(Extension)" />
  </ItemGroup>
</Project>
```
- Linking leaves Unity's own compile untouched. `.meta` files are not `*.cs`, so they are skipped.
- Target net8.0 (LTS) for Tests and Runner. SDK 11 builds net8.0 fine and CI only needs 8.0.x. Do **not** add a root `global.json`, because Rider/VS reads it for Unity's generated solution.
- An empty Sim/ still builds (0 files), so the scaffold can land before any Sim code does.

## 3. Static checks (in `Snow.Sim.Tests/PurityTests.cs`)

| Test | Rule |
|---|---|
| `NoUnityUsings` | No file under Sim/ matches `using\s+Unity` or `UnityEngine\.` / `UnityEditor\.` |
| `NoNondeterminism` | No `DateTime.Now`, `Environment.TickCount`, `Guid.NewGuid`, or parameterless `new Random()`. Sim must take a seeded RNG. |
| `SimFolderExists` | Fails with a clear message if the glob matched zero files after M1 Sim work starts (guards against path typos and case typos on Linux CI) |

Belt and braces on the Unity side: the lead programmer adds `Assets/SNOW/Scripts/Sim/Snow.Sim.asmdef` with `"noEngineReferences": true`, so Unity also refuses engine code in Sim/ (needs Unity test). A quick text check for CI or anyone: `git grep -nE "Unity(Engine|Editor)" -- Assets/SNOW/Scripts/Sim` should print nothing.

## 4. Simulation runner (1,000 playthroughs)

`dotnet run -c Release --project tests/Snow.Sim.Runner -- --runs 1000 --seed 1 --bot all --out tests/out`

- Each run is seeded with `seed + i`, so any outlier can be replayed with `--runs 1 --seed N`. `Parallel.For` runs across cores, and the output is still deterministic per seed.
- Bots: `greedy`, `cautious`, `random`. Each one drives the Sim API through abstract intents (sell at station, buy upgrade, flee, idle) on a fixed tick (for example 0.1 s) up to a cap (for example 2 in-game hours).
- Output: `runs.csv` (one row per run: seed, bot, end cash, time to $200, max stars, arrests, escapes, softlock flag) and `summary.md` (p10/p50/p90 per metric).
- **Gates:** the exit code is non-zero if any run softlocks, throws, or breaks a balance band from a `balance-gates.json` that the economy designer owns. Example: p50 time to M1's $200 sits inside the designer's band. I set no numbers. Runtime target is under 60 s for 1,000 runs (needs a real measurement once Sim exists).
- `tests/out/` is gitignored.

## 5. The one command

PowerShell 5.1 has no `&&`, so wrap the steps in `tests\run.cmd`. It works from cmd, PowerShell and Explorer:
```bat
@echo off
dotnet test "%~dp0Snow.Sim.Tests" -c Release || exit /b 1
dotnet run -c Release --project "%~dp0Snow.Sim.Runner" -- --runs 1000 --seed 1 --out "%~dp0out" || exit /b 1
```
James runs: **`.\tests\run.cmd`** from the repo root. For tests only: `dotnet test tests/Snow.Sim.Tests`.

## 6. `.gitignore` additions (append; the negations must follow `*.csproj`)

```gitignore
# Plain-C# test harness (outside Assets, not Unity-generated)
!/tests/**/*.csproj
/tests/**/[Bb]in/
/tests/**/[Oo]bj/
/tests/**/TestResults/
/tests/out/
```
Unity's root `.csproj` and `.sln` files stay ignored. Verify with `git check-ignore -v tests/Snow.Sim/Snow.Sim.csproj`, which should print nothing.

## 7. GitHub Actions (optional, `.github/workflows/sim.yml`)

```yaml
name: sim
on:
  push:   { paths: ["Assets/SNOW/Scripts/Sim/**", "tests/**", ".github/workflows/sim.yml"] }
  pull_request: { paths: ["Assets/SNOW/Scripts/Sim/**", "tests/**"] }
jobs:
  test:
    runs-on: ubuntu-latest
    timeout-minutes: 10
    steps:
      - uses: actions/checkout@v4
      - uses: actions/setup-dotnet@v4
        with: { dotnet-version: "8.0.x" }
      - run: "! git grep -nE 'Unity(Engine|Editor)' -- Assets/SNOW/Scripts/Sim"
      - run: dotnet test tests/Snow.Sim.Tests -c Release --logger trx
      - run: dotnet run -c Release --project tests/Snow.Sim.Runner -- --runs 1000 --seed 1 --out out
      - uses: actions/upload-artifact@v4
        if: always()
        with: { name: sim-report, path: out/ }
```
- No Unity license is needed, so the job is cheap. A ~2-3 min run fits easily in the free private-repo minutes.
- Linux paths are case-sensitive: keep the folder spelled exactly `Assets/SNOW/Scripts/Sim`.
- Unity-side EditMode/PlayMode CI (game-ci plus a license secret) is **later, not M1**.

## 8. Rollout order

| # | Step | Owner | M1? |
|---|---|---|---|
| 1 | Create `Sim/` with a first pure type, such as a seeded RNG, plus `Snow.Sim.asmdef` | lead-programmer | M1 |
| 2 | `.gitignore` lines, `tests/` scaffold, purity tests, `run.cmd` | devops | M1 |
| 3 | Sim API surface the bots can drive (intents in, state out) | lead-programmer / gameplay | M1 |
| 4 | Runner bots, CSV and gates | devops + qa-lead | M1 |
| 5 | GitHub Actions workflow | devops | M1 (optional) |
| 6 | Unity Test Framework / game-ci | devops | Later |

## Open questions
1. xUnit or NUnit? I recommend **xUnit** for the dotnet tests. If Unity Test Framework will later run the same tests in the editor, NUnit lets them be shared. Technical director to decide.
2. Should CI run on every push to `main`, or only on PRs? Trunk-based work says both.
3. Who owns `balance-gates.json` numbers, and what is the M1 target band for "time to $200"?

## Depends on
- **lead-programmer**: create `Assets/SNOW/Scripts/Sim/`, the asmdef, and a drivable Sim API with no `UnityEngine`, `Vector3`, `Mathf` or `UnityEngine.Random` in it.
- **technical-director**: test framework choice, and approval for CI.
- **economy/systems designer**: balance gate numbers. **qa-lead**: bot behaviours and softlock definitions.
