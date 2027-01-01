# Handoff: Phase 4 (Loot and economy) agreed and sliced; development next

Written 2027-01-01. Supersedes `2026-12-30-phase3-issues-ready-development-next.md` as the session entry point. Its landmines still apply.

## State

- **Phase 3 is on `main`,** except its acceptance session with Fernando (#65). `GenerateAll` has never run on Phase 3 code, so the committed Matins has no Choir yet.
- **PRD #82 is agreed.** Fernando answered the three decisions that change the game; the rest were told to him as defaults. All are in #82 under Decisions.
- **14 issues, #83 to #96,** are sub-issues of #82 with blocking links. The order is the Slices table in #82. No code is written yet.
- **Start with #83.** Then #84, #85 and #86 can run in parallel. These four are engine-free.

## Read first

1. The issue you are taking, then #82.
2. `CONTEXT.md`: "Core Loop", "Economy" and "Player kit".
3. ADR-0005, ADR-0007, ADR-0008 and ADR-0009.

## Non-negotiables

- Item, slot, crafting, price and profile rules live in `LightRaiders.Core` and are tested with `dotnet test`.
- The server owns inventories and profiles. The host saves them for now; the target is official servers with accounts, so storage stays behind one interface (#85).
- No operation creates or destroys an item, and no loop of trades makes money. Tests hold both.
- A lost kit never blocks the next raid.
- Fernando is not asked to run anything before #96. Each Unity slice adds its by-eye checks there.

## Landmines

1. **Unity runs are scarce.** At most one a day, with PRs combined, and only when enough has accumulated. Type-check locally first.
2. **Generated content stacks up.** Run `GenerateAll` for #65 before #87 if possible, so that problems of the two phases stay apart.
3. **Duplication comes from two places holding one item:** a raid result applied twice, a bag left by someone who got their kit back, or the free kit dropped on death. #85 and #91 have a criterion for each.
4. **The Windows build cannot join another player's raid.** That is #97, after this phase.

## Exit criteria

#96 passes: from an empty Stash, a player raids, recycles, crafts or sells, and raids again better equipped, with everything kept after a restart.
