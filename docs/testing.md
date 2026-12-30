# Testing — CLI invocation and constraints

## Run the core tests (no Unity)

`LightRaiders.Core` and its tests (`Tests/EditMode/Core`) also build as plain .NET
projects, so they need only the .NET 10 SDK and the editor may stay open:

```sh
dotnet test dotnet/Core.Tests
dotnet build dotnet/Core.Tests.UnityCompat
```

The second command compiles the same tests against Unity's NUnit 3.5. GitHub
Actions runs both on every push (ADR-0009).

## Prerequisite: the Unity editor must be CLOSED

The Unity runs below are in batch mode, which locks `game/Library`. If the
editor (or any MPPM virtual player) is open, CLI runs fail or hang. Close
everything Unity before running the commands below.

## Generate session assets (prefabs, bootstrap arena and Matins scenes)

On a fresh checkout, generation is a prerequisite for the test run: the PlayMode
tests fail with an actionable message until the Raider prefab exists.

The `New-Item` line matters because `artifacts/` is gitignored and won't exist on
a fresh checkout, and Unity won't reliably create parent directories for
`-logFile`/`-testResults`.

```powershell
New-Item -ItemType Directory -Force "C:\Users\ferna\source\repos\lightraiders\artifacts" | Out-Null
& "D:\Unity\Editors\6000.3.29f1\Editor\Unity.exe" -batchmode -quit -projectPath "C:\Users\ferna\source\repos\lightraiders\game" -executeMethod LightRaiders.Editor.ArenaSceneGenerator.GenerateAll -logFile "C:\Users\ferna\source\repos\lightraiders\artifacts\generate.log"
```

**Generated assets are committed.** The generator's outputs — `Raider.prefab`,
`BootstrapArena.unity`, the materials, and the updated
`Assets/DefaultPrefabObjects.asset` — are committed to git after generation:
GUID stability across machines and MPPM clones requires it. Regeneration is
idempotent and GUID-preserving.

## Run PlayMode tests

```powershell
New-Item -ItemType Directory -Force "C:\Users\ferna\source\repos\lightraiders\artifacts" | Out-Null
& "D:\Unity\Editors\6000.3.29f1\Editor\Unity.exe" -runTests -batchmode -projectPath "C:\Users\ferna\source\repos\lightraiders\game" -testPlatform PlayMode -testResults "C:\Users\ferna\source\repos\lightraiders\artifacts\playmode-results.xml" -logFile "C:\Users\ferna\source\repos\lightraiders\artifacts\playmode.log"
```

Note: NO `-quit` on the test command — it aborts the test run.

## Run EditMode tests

EditMode tests (`Tests/EditMode`, e.g. the Matins map smoke test) build
generated content in memory and need no network session:

```powershell
& "D:\Unity\Editors\6000.3.29f1\Editor\Unity.exe" -runTests -batchmode -projectPath "C:\Users\ferna\source\repos\lightraiders\game" -testPlatform EditMode -testResults "C:\Users\ferna\source\repos\lightraiders\artifacts\editmode-results.xml" -logFile "C:\Users\ferna\source\repos\lightraiders\artifacts\editmode.log"
```

The hardcoded editor path version (`6000.3.29f1`) must match
`game/ProjectSettings/ProjectVersion.txt`; update the three commands above, and
`unityVersion` in both `build/*-target.json` files, when the editor is upgraded.

The suites can also run in the cloud, from a button that spends Unity build
minutes: see `docs/windows-build.md`.

## Exit codes

| Code | Meaning | Where to look |
| ---- | ------- | ------------- |
| 0 | All tests passed | — |
| 2 | Test failures | Read the results XML |
| 3 | Other error (compile failure / project locked) | Read the log file |

## Fallback

If a batch-mode PlayMode run fails during graphics initialization, retry the same
command without `-batchmode`.

`artifacts/` is gitignored; logs and result XMLs land there.

## MPPM landmines

- After editing any networked prefab (e.g. `Raider.prefab`), restart the MPPM
  virtual players. Otherwise clones fail with "Prefab Id not found" — an unfixed
  Unity limitation.
- Keep Domain Reload enabled.
