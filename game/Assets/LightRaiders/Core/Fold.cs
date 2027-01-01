using System;
using System.Collections.Generic;
using System.Linq;

namespace LightRaiders.Core
{
    /// <summary>Why a connection did not get a profile.</summary>
    public enum JoinRefusal
    {
        None,
        NoPlayerId,
        /// <summary>This player is here through another connection, which may not have noticed yet that it was lost.</summary>
        AlreadyConnected,
        StorageFailed
    }

    /// <summary>A player the server knows. Their id stays in here: whoever presents it gets the profile.</summary>
    public sealed class FoldPlayer
    {
        internal FoldPlayer(Guid id, LoadedProfile loaded)
        {
            Id = id;
            Profile = loaded.Profile;
            Problem = loaded.Problem;
        }

        internal Guid Id { get; }

        public Profile Profile { get; }

        /// <summary>Why they started on a new profile, if their saved one could not be used.</summary>
        public ProfileProblem Problem { get; }

        /// <summary>CONTEXT.md "Fallen".</summary>
        public bool IsFallen { get; internal set; }

        /// <summary>False if the latest change is only in memory. The next save includes it, at the latest when the server stops.</summary>
        public bool IsSaved { get; internal set; } = true;
    }

    /// <summary>
    /// The server's side of the Fold: whose connection is whose, who may enter a raid and with what, and what a raid
    /// brings home. A profile is loaded once and kept while the server runs (ADR-0010), and no player is here twice.
    /// Connections are numbers; a number may be used again after <see cref="Leave"/>.
    /// </summary>
    public sealed class Fold
    {
        private readonly IProfileStore _store;
        private readonly Action<Exception> _storageFailed;
        private readonly Dictionary<Guid, FoldPlayer> _players = new Dictionary<Guid, FoldPlayer>();
        private readonly Dictionary<int, FoldPlayer> _connected = new Dictionary<int, FoldPlayer>();

        /// <param name="storageFailed">Hears what the store throws. Its message can contain a player's id.</param>
        public Fold(IProfileStore store, Action<Exception> storageFailed)
        {
            _store = store;
            _storageFailed = storageFailed;
        }

        /// <summary>The player behind a connection, or null before they have joined.</summary>
        public FoldPlayer PlayerOf(int connection) => _connected.TryGetValue(connection, out FoldPlayer player) ? player : null;

        /// <summary>Gives a connection the profile of a player. Joining again changes nothing.</summary>
        public JoinRefusal Join(int connection, Guid playerId)
        {
            if (playerId == Guid.Empty)
                return JoinRefusal.NoPlayerId;
            if (_connected.TryGetValue(connection, out FoldPlayer current))
                return current.Id == playerId ? JoinRefusal.None : JoinRefusal.AlreadyConnected;

            if (!_players.TryGetValue(playerId, out FoldPlayer player))
            {
                try
                {
                    player = new FoldPlayer(playerId, _store.Load(playerId));
                }
                catch (Exception exception)
                {
                    _storageFailed(exception);
                    return JoinRefusal.StorageFailed;
                }

                _players.Add(playerId, player);
            }

            if (_connected.ContainsValue(player))
                return JoinRefusal.AlreadyConnected;

            _connected.Add(connection, player);
            return JoinRefusal.None;
        }

        /// <summary>
        /// Takes the loadout a player asks for out of their Stash and saves, or changes nothing. Once it returns None,
        /// spawn a Raider with the slots in <paramref name="entering"/>: the loadout and the free kit.
        /// </summary>
        public RaidRefusal Enter(int connection, IReadOnlyList<ItemStack> loadout, out IReadOnlyList<ItemStack> entering)
        {
            entering = null;
            FoldPlayer player = PlayerOf(connection);
            if (player == null)
                return RaidRefusal.NotInFold;
            if (player.IsFallen)
                return RaidRefusal.Fallen;

            // Only what the Stash is checked against. Anything else a client says about an item is ignored.
            ItemStack[] claimed = loadout?.Select(stack => new ItemStack(stack.Id, stack.Count, stack.Rounds, stack.IsFree)).ToArray();
            if (!Inventory.TryRestore(claimed, out Inventory brought))
                return RaidRefusal.ForbiddenLoadout;

            RaidRefusal refusal = player.Profile.StartRaid(brought, out int raidId);
            if (refusal != RaidRefusal.None)
                return refusal;

            if (!Save(player))
            {
                player.Profile.FinishRaid(RaidResult.ConnectionLost(raidId));
                return RaidRefusal.NotSaved;
            }

            entering = Loadouts.WithFreeKit(brought);
            return RaidRefusal.None;
        }

        /// <summary>
        /// A player's request to a station, carried out and saved, or nothing changes. A save that fails keeps the
        /// change, like the result of a raid.
        /// </summary>
        public StationRefusal Use(int connection, StationAction action, ItemStack item)
        {
            FoldPlayer player = PlayerOf(connection);
            if (player == null)
                return StationRefusal.NotInFold;

            StationRefusal refusal = Stations.Apply(player.Profile, action, item);
            if (refusal == StationRefusal.None)
                Save(player);
            return refusal;
        }

        /// <summary>Brings home everything a Raider carried, and returns it.</summary>
        public IReadOnlyList<ItemStack> Extract(int connection, Inventory inventory) =>
            Finish(PlayerOf(connection), raidId => RaidResult.Extracted(raidId, inventory));

        /// <summary>
        /// A death for good: brings home the Safe Pocket and returns it. The player waits until
        /// <see cref="RaidEnded"/>, also if they leave and come back.
        /// </summary>
        public IReadOnlyList<ItemStack> Fall(int connection, Inventory inventory)
        {
            FoldPlayer player = PlayerOf(connection);
            if (player != null)
                player.IsFallen = true;
            return Finish(player, raidId => RaidResult.Died(raidId, inventory));
        }

        /// <summary>A connection is gone. In a raid, the player gets back what they brought.</summary>
        public void Leave(int connection)
        {
            Finish(PlayerOf(connection), RaidResult.ConnectionLost);
            _connected.Remove(connection);
        }

        /// <summary>The raid is over for everyone. Returns the connections of the Fallen, who may enter the next one.</summary>
        public IReadOnlyList<int> RaidEnded()
        {
            int[] released = _connected.Where(pair => pair.Value.IsFallen).Select(pair => pair.Key).ToArray();
            foreach (FoldPlayer player in _players.Values)
                player.IsFallen = false;
            return released;
        }

        /// <summary>
        /// Before the server stops: tries once more to save every change that is only in memory. A raid in progress
        /// stays on record.
        /// </summary>
        public void SaveUnsaved()
        {
            foreach (FoldPlayer player in _players.Values.Where(player => !player.IsSaved))
                Save(player);
        }

        private IReadOnlyList<ItemStack> Finish(FoldPlayer player, Func<int, RaidResult> resultOf)
        {
            RaidResult result = resultOf(player?.Profile.RaidsStarted ?? 0);
            // Also when only an earlier change is left to save: a player who leaves may not bring another chance.
            if (player != null && (player.Profile.FinishRaid(result) || !player.IsSaved))
                Save(player);
            return result.Kept;
        }

        private bool Save(FoldPlayer player)
        {
            try
            {
                _store.Save(player.Id, player.Profile);
                player.IsSaved = true;
            }
            catch (Exception exception)
            {
                player.IsSaved = false;
                _storageFailed(exception);
            }

            return player.IsSaved;
        }
    }
}
