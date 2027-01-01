# The server saves each player's profile, behind one storage interface

> **STATUS: ACCEPTED (2027-01-01).** Where it is saved was decided by Fernando while agreeing the Phase 4 PRD (#82).

Phase 4 gives players things worth keeping: a Stash and Lumens. The target for the finished game is official servers with matchmaking and accounts, where a player's Stash loads on any computer. Until then, sessions run on a player's machine (ADR-0005).

**The server owns every profile from the start, and today the server is whoever hosts.** A client only asks for changes to its own.

- Storage sits behind `IProfileStore`: `FileProfileStore` now, one file per player in a folder of the host; a database later.
- Players are told apart by an id generated on their computer, which an account replaces later.
- **A profile is the Stash, the Lumens, and the record of a raid in progress.** Starting a raid moves the loadout out of the Stash and into the record, and the raid's result closes it. Each raid has an id, so a result applied twice does nothing the second time.
- **Loading a profile whose record is still open means the host crashed,** so what was brought goes back to the Stash.
- A save is written under a temporary name and swapped in. It carries a format version. A file that is damaged, or from a newer version, is renamed and reported, and the player starts on a new profile.

## Considered Options

- **Each player's own computer saves their profile and presents it to the host.** The Stash would follow the player between hosts today. **Rejected** because the host would have to trust what a client says it owns (ADR-0005), and none of it would survive the move to official servers.
- **Official servers and accounts now.** It is the target. **Rejected** for now: it means paying for servers and building accounts before the loop has been proven fun.

## Consequences

- **Until there are official servers, a player has a separate Stash with each host,** and a host can edit the files. That is acceptable among friends only.
- The id works as a password: whoever presents it gets that profile. It must never be replicated to, or logged for, other players.
- What a player brought comes back if they lose the connection or the host crashes, even if they had handed it over or dropped it by dying. If a squadmate already extracted with it, it exists twice. Accepted among friends with the rule for lost connections (#82, decision 4); revisit it for official servers.
- Loading closes an open record, so a profile is loaded once while the host runs, and a second connection with the same id is refused until the first is gone. After a silent loss of connection, that can take up to a minute. Official servers that hand a profile from one process to another will need to tell a crash from a raid still running elsewhere.
