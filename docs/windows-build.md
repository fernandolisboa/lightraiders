# Windows build from a button

**Actions > Windows build > Run workflow** builds the chosen commit in [Unity Build Automation](https://docs.unity.com/en-us/build-automation) and publishes `LightRaiders-<commit>.zip` as a GitHub Release. No local Unity, Unity login or license activation takes part.

The design comes from another game of the same Unity organization, where it has been building since 2026-12-28.

## Why it works this way

- It calls the [API](https://docs.unity.com/en-us/oas-build-automation-client/2.0.0) with the service account key itself. The Unity CLI (1.3.0 and 1.4.0, tried on 2026-12-28) trades that key for a token the API refuses with 401.
- The Release tag is created before the build and removed if no Release comes out. GitHub refuses a late tag on a commit that changed a workflow once the branch has moved on.
- The request to start a build is never repeated, because a second one is a second build. Reading its files is.
- A build unfinished after 75 minutes, or whose run is cancelled, is cancelled in Unity too.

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
- Before the Release, the zip is checked: an `.exe` beside `UnityPlayer.dll`, the game's code, and no IL2CPP library.
- This repository is public, so the logs (with the Unity organization and project ids), the run summary and the Releases are public too. The access check does not print the account's usage for that reason.

## Access check

**Unity access check** spends no build minutes. It confirms secrets, variables, service account, Unity version, machine and repository connection. The build runs the same script first. On a pull request that touches `build/`, a workflow or the project settings, it runs the script tests and then only reads.

The secrets are `UNITY_SERVICE_ACCOUNT_ID` and `UNITY_SERVICE_ACCOUNT_SECRET`; the variables are `UNITY_ORG_ID` and `UNITY_PROJECT_ID`.

## Repository connection

Unity reads the repository through `git@github.com:fernandolisboa/lightraiders.git`, with no deploy key. The SSH key belongs to the Unity organization and is already the deploy key of the other game, and GitHub accepts a key only once. **Do not regenerate that key:** the other game depends on it. If Unity cannot read this repository, reconnect it with a fine-grained token that has only `Contents: Read-only` here.

The LFS files come over HTTPS, set in `.lfsconfig`: anyone can read them in a public repository, while that SSH key may not be enough for LFS. FishNet does not compile without its LFS files. If this repository ever becomes private, both the connection and `.lfsconfig` need a credential.

## Limits

- The monthly build minutes belong to the Unity organization, so both games share them.
- One copy per PC: each hosts its own session on UDP port 7770, and a second copy opens without a Raider. Joining another player's session does not exist yet.
