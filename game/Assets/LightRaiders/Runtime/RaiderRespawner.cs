using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Managing.Timing;
using FishNet.Object;
using FishNet.Transporting;
using LightRaiders.Core;
using UnityEngine;

namespace LightRaiders
{
    /// <summary>
    /// Server-side Raider death consequences: leaves a bag with what the Raider had where it died
    /// and, unless death is final by then (#63), respawns that Raider with the free kit and its
    /// Safe Pocket (#91) at a spawn point after a fixed delay - crucially,
    /// OWNED by the same connection, so the player's input authority and per-client
    /// camera reattach to the fresh body. A plain MonoBehaviour wired to a
    /// NetworkManager (RaiderCameraRig mould); it does NOT spawn Raiders on connect
    /// (PlayerSpawner owns the initial spawn), only in response to death. It also makes the
    /// bag for what a living Raider drops (#89). Server-only
    /// per ADR-0005; clients receive the bag/despawn/respawn through FishNet.
    /// </summary>
    public sealed class RaiderRespawner : MonoBehaviour
    {
        // ~3s down before returning to play: a felt cost without stalling the session. Named PRD tuning.
        public const float RespawnSeconds = 3f;

        [SerializeField]
        private NetworkManager _networkManager;
        [SerializeField]
        private NetworkObject _raiderPrefab;
        [SerializeField]
        private NetworkObject _lootBagPrefab;
        [SerializeField]
        private Transform[] _spawns;

        private uint _respawnTicks;
        private bool _subscribedToServerState;
        private bool _serverBegun;
        private int _nextSpawn;
        private readonly List<PendingRespawn> _pending = new List<PendingRespawn>();

        private struct PendingRespawn
        {
            public NetworkConnection Owner;
            public uint Tick;
            public IReadOnlyList<ItemStack> Loadout;
        }

        /// <summary>Single source of truth for respawn-delay-in-ticks; tests use the same conversion.</summary>
        public static uint RespawnTicks(TimeManager timeManager)
            => (uint)Mathf.CeilToInt(RespawnSeconds * timeManager.TickRate);

        /// <summary>Seam mirroring the other session spawners; re-hooks so an already-started server begins immediately.</summary>
        public void SetNetworkManager(NetworkManager networkManager)
        {
            _networkManager = networkManager;
            TryHookServer();
        }

        public void SetRaiderPrefab(NetworkObject raiderPrefab) => _raiderPrefab = raiderPrefab;

        public void SetLootBagPrefab(NetworkObject lootBagPrefab) => _lootBagPrefab = lootBagPrefab;

        public void SetSpawns(Transform[] spawns) => _spawns = spawns;

        private void Start() => TryHookServer();

        private void OnDestroy()
        {
            if (_subscribedToServerState && _networkManager != null)
                _networkManager.ServerManager.OnServerConnectionState -= OnServerConnectionState;

            if (_serverBegun && _networkManager != null && _networkManager.TimeManager != null)
                _networkManager.TimeManager.OnTick -= TimeManager_OnTick;
        }

        private void TryHookServer()
        {
            if (_networkManager == null || !_networkManager.Initialized || _subscribedToServerState)
                return;

            _networkManager.ServerManager.OnServerConnectionState += OnServerConnectionState;
            _subscribedToServerState = true;

            if (_networkManager.ServerManager.Started)
                BeginServer();
        }

        private void OnServerConnectionState(ServerConnectionStateArgs args)
        {
            if (args.ConnectionState == LocalConnectionState.Started)
                BeginServer();
            else if (args.ConnectionState == LocalConnectionState.Stopped)
                _pending.Clear();
        }

        private void BeginServer()
        {
            if (_serverBegun)
                return;
            _serverBegun = true;

            _respawnTicks = RespawnTicks(_networkManager.TimeManager);
            _networkManager.TimeManager.OnTick += TimeManager_OnTick;
        }

        /// <summary>
        /// Called server-side by a dying Raider's RaiderDeathHandler. Leaves a bag at
        /// the death position, unless there is nothing to put in it, and schedules the
        /// owner's respawn, or takes them out of the raid once a Throne has manifested.
        /// An owner who is disconnecting leaves no bag: they get back what they brought
        /// (ADR-0010), and it must not lie here too.
        /// </summary>
        public void HandleRaiderDeath(NetworkConnection owner, Inventory inventory, Vector3 deathPosition, int deathLayer)
        {
            if (_networkManager == null || !_networkManager.ServerManager.Started)
                return;

            if (owner == null || !owner.IsActive)
                return;

            IReadOnlyList<ItemStack> loadout = Loadouts.AfterDeath(inventory.Slots);
            List<ItemStack> left = inventory.TakeAllButSafePocket();
            if (left.Count > 0)
                DropLootBag(deathPosition, deathLayer, left.ToArray());

            RaidService raid = _networkManager.GetComponent<RaidService>();
            ExtractionService extraction = ExtractionService.Of(_networkManager);
            if (raid != null && raid.DeathIsFinal && extraction != null)
                extraction.ServerFall(owner);
            else
            {
                uint tick = _networkManager.TimeManager.Tick + _respawnTicks;
                _pending.Add(new PendingRespawn { Owner = owner, Tick = tick, Loadout = loadout });
            }
        }

        /// <summary>
        /// Debug rejoin after extraction (#38): spawns the connection a fresh Raider
        /// at the next Surface spawn point immediately - no loot bag, no delay.
        /// </summary>
        /// <returns>True when a Raider was spawned for the connection.</returns>
        public bool RejoinRaider(NetworkConnection owner)
        {
            if (_networkManager == null || !_networkManager.ServerManager.Started || owner == null || !owner.IsActive)
                return false;
            RespawnRaider(owner, Loadouts.Test);
            return true;
        }

        /// <summary>Server: adds every connection whose dead Raider is still to respawn.</summary>
        public void AddWaitingTo(List<NetworkConnection> connections)
        {
            foreach (PendingRespawn pending in _pending)
            {
                if (pending.Owner.IsActive)
                    connections.Add(pending.Owner);
            }
        }

        /// <summary>Server: leaves a bag with these items on the ground.</summary>
        public void DropLootBag(Vector3 position, int layer, params ItemStack[] items)
        {
            if (_lootBagPrefab == null)
                return;

            NetworkObject nob = _networkManager.GetPooledInstantiated(_lootBagPrefab, position, Quaternion.identity, true);
            // The bag stays in the Layer of the Raider who left it (ADR-0008).
            LayerMember.StampBeforeSpawn(nob, layer);
            foreach (ItemStack item in items)
                nob.GetComponent<LootHolder>().ServerAdd(item);
            _networkManager.ServerManager.Spawn(nob);
        }

        private void TimeManager_OnTick()
        {
            if (_pending.Count == 0)
                return;

            uint tick = _networkManager.TimeManager.Tick;
            // Iterate backwards so due entries can be removed in place.
            for (int i = _pending.Count - 1; i >= 0; i--)
            {
                if (tick < _pending[i].Tick)
                    continue;
                RespawnRaider(_pending[i].Owner, _pending[i].Loadout);
                _pending.RemoveAt(i);
            }
        }

        private void RespawnRaider(NetworkConnection owner, IReadOnlyList<ItemStack> loadout)
        {
            // The owner may have disconnected during the down time; drop the respawn if so.
            if (owner == null || !owner.IsActive)
                return;

            Transform spawn = NextSpawn();
            Vector3 position = spawn != null ? spawn.position : Vector3.zero;
            Quaternion rotation = spawn != null ? spawn.rotation : Quaternion.identity;

            /* Respawns are on the Surface (spawn points are Surface points). Move the
             * connection's view there BEFORE spawning so the owner observes its fresh
             * Raider from the first evaluation; the prefab's LayerMember defaults to
             * the Surface too. */
            LayerService layers = _networkManager.GetComponent<LayerService>();
            if (layers != null)
                layers.ServerSetConnectionLayer(owner, LayerMember.Surface);

            NetworkObject nob = _networkManager.GetPooledInstantiated(_raiderPrefab, position, rotation, true);
            nob.GetComponent<RaiderInventory>().ServerInitLoadout(loadout);
            /* Spawn OWNED by the original connection: FishNet gives that client input
             * authority, and its RaiderCameraRig re-acquires the owned Raider on the
             * next frame - camera and control survive death with no extra wiring. */
            _networkManager.ServerManager.Spawn(nob, owner);
        }

        private Transform NextSpawn()
        {
            if (_spawns == null || _spawns.Length == 0)
                return null;

            Transform spawn = _spawns[_nextSpawn];
            _nextSpawn = (_nextSpawn + 1) % _spawns.Length;
            return spawn;
        }
    }
}
