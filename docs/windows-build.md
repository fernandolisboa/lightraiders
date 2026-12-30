# Windows build from a button

**Actions > Windows build > Run workflow** builds the chosen commit in [Unity Build Automation](https://docs.unity.com/en-us/build-automation) and publishes `LightRaiders-<commit>.zip` as a GitHub Release. No local Unity, Unity login or license activation takes part.

The design comes from [blame-the-pigeon](https://github.com/fernandolisboa/blame-the-pigeon/blob/main/docs/spec/stage-1-build.md), which explains the choices behind it: why it calls the API instead of the Unity CLI, why the tag exists before the build, and why a build is never requested twice. This page records only what is particular to this repository.

## Choices

| Item | Value |
| --- | --- |
| Target | `standalonewindows64`, release build, in `build/windows-target.json` |
| Unity | 6000.3.29f1, the version in `ProjectVersion.txt` |
| Backend | Mono. IL2CPP for Windows [builds only on a Windows machine](https://docs.unity.com/ugs/en-us/manual/devops/manual/build-automation/reference/supported-platforms-on-each-builder-os), and the script prefers Mac Standard |
| Scene | `Matins`, the only one in the Build Settings |
| Automatic builds | Off. Only the button starts a build |

- Scene, backend and product name live in `game/ProjectSettings`, so an Editor build gives the same game. There is no pre-export method: Build Automation skips one it cannot find without an error.
- When the map to play changes, change the scene in the Build Settings and in `build/unity-project.test.mjs`.
- When the Editor is upgraded, change `unityVersion` in `build/windows-target.json` too. A test fails when the two differ.
- Before the Release, the zip is checked: `LightRaiders.exe`, `UnityPlayer.dll`, the game's code, and no IL2CPP library.
- This repository is public, so the logs, the run summary and the Releases are public too. The access check does not print the account's usage for that reason.

## Access check

**Unity access check** spends no build minutes. It confirms secrets, variables, service account, Unity version, machine and repository connection. The build runs the same script first. On a pull request that touches `build/`, a workflow or the project settings, it runs the script tests and then only reads.

The secrets are `UNITY_SERVICE_ACCOUNT_ID` and `UNITY_SERVICE_ACCOUNT_SECRET`; the variables are `UNITY_ORG_ID` and `UNITY_PROJECT_ID`.

## Repository connection

Unity reads the repository through `git@github.com:fernandolisboa/lightraiders.git`, with no deploy key. The SSH key belongs to the Unity organization and is already the deploy key of blame-the-pigeon, and GitHub accepts a key only once. **Do not regenerate that key:** the other game depends on it. If Unity cannot read this repository, reconnect it with a fine-grained token that has only `Contents: Read-only` here.

## Limits

- The monthly build minutes belong to the Unity organization, so both games share them.
- Each copy of the game hosts its own session and connects to `localhost`. Joining another player's session does not exist yet.
