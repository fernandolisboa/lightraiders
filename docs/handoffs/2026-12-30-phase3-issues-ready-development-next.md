# Handoff: Phase 3 (The Choir) agreed and sliced; development next

Written 2026-12-30. Supersedes `2026-11-20-phase2-done-phase3-next.md` as the session entry point. That document is still the best summary of what Phase 2 built, and its landmines still apply.

## State

- **PRD #51 is agreed.** Fernando accepted all nine recommendations on 2026-12-30.
- **14 issues are published, #52 to #65,** as sub-issues of #51 with blocking links. No code is written yet.
- **Start with #52 and #53.** Nothing blocks them, and they can run in parallel.

## Read first

1. The issue you are taking, then #51: its Implementation Decisions, tuning tables and Resolved Decisions.
2. `CONTEXT.md`, sections "Core Loop" and "The Choir".
3. ADR-0004, ADR-0005, ADR-0007 and ADR-0008.
4. The "What Phase 2 built" table and "Landmines" in the previous handoff.

## Order

| Issue | Slice | Blocked by |
|---|---|---|
| #52 | Engine-free core with the Escalation model | nothing |
| #53 | Placeholder Shield Cells | nothing |
| #54 | The Power, stationary; replaces the hostile emitter | #52 |
| #55 | Powers patrol, notice and hunt | #54 |
| #56 | Chorister packs | #55 |
| #57 | A raid begins, escalates and resets | #52 |
| #58 | The Escalation director populates Matins | #56, #57 |
| #59 | The Choir through doors | #55, #57 |
| #60 | Herald | #58 |
| #61 | Dominion | #55 |
| #62 | Exfil spike and wave | #58 |
| #63 | Throne and final death | #58, #59 |
| #64 | Choir Remnants | #54 |
| #65 | Acceptance session (HITL) | #53, #60 to #64 |

One session per issue. Each issue suggests a model and effort.

## Branches

Several slices have two blockers, so the linear stack of Phase 2 does not fit. Proposed: one integration branch, `feat/phase-3-choir`, cut from `main`. Slice PRs target it, and one PR takes it to `main` after the acceptance session. Merging still needs Fernando's yes, as with any PR.

## Non-negotiables

- The server decides everything; clients send intent (ADR-0005).
- Decisions go in the engine-free core and are tested there. Unity components gather what a unit perceives and carry out the answer.
- Small interiors never admit the Choir (ADR-0004).
- Every attack has a visible wind-up, and none starts from off the target's screen.
- Tuning values are named constants, starting from the tables in #51.
- Fernando is not asked to run anything before #65. Each slice adds its own checks to that issue.

## New landmines

1. **The view is lopsided.** At 16:9 a Raider sees about 18 m up-screen and 6.6 m down-screen. A circular attack range shoots from off-screen.
2. **Shots fly flat at y = 1.** Anything meant to be hit needs a hit volume at that height, and weak points cannot depend on height.
3. **Prefabs only exist after `GenerateAll` runs in Unity.** Until then a build can prove that the code compiles, and nothing more.
4. **Unity minutes are shared with another game.** Fernando approved exactly one cloud build for this phase, reserved for #65.

## Exit criteria

#65 passes: solo and with three players, a raid on Matins has a quiet start, rising pressure and a Throne-driven exit.
