# Choir and Escalation decisions live in an engine-free core

> **STATUS: ACCEPTED (2026-12-30).** Agreed with Fernando as part of the Phase 3 PRD (#51).

Nothing agents write is compiled or tested until Fernando opens Unity, and the Choir's rules (Escalation, the live budget, unit picks, unit behavior) are the logic most likely to be wrong.

**Those decisions live in `LightRaiders.Core`, an assembly with `noEngineReferences: true`.** It is compiled twice from the same sources: by Unity, and by the .NET projects in `dotnet/`, which GitHub Actions tests on every push with no Unity license. The tests are shared the same way, so Unity's EditMode runner sees them too.

- A decision takes a snapshot of what is perceived and returns an action. Unity components gather the snapshot and carry the action out, on the server only (ADR-0005).
- Randomness is seeded and passed in.

## Considered Options

- **Keep the logic in `LightRaiders.Runtime`, tested in EditMode and PlayMode.** No second build. **Rejected** because it runs only in Unity, so a mistake surfaces at a batched session.
- **Run Unity's tests in CI.** It would cover the Unity components too. **Rejected** for now: it needs a Unity license on the runner and is far slower than `dotnet test`.

## Consequences

- The core cannot use `UnityEngine` types; callers translate them.
- Its code and tests are limited to C# 9 and to what Unity's profile offers. Unity ships NUnit 3.5, which does not load on modern .NET, so the tests run on NUnit 3.14 and a compile-only project (`dotnet/Core.Tests.UnityCompat`) builds them against 3.5.
