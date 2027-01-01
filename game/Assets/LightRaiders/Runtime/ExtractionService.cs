using System.Collections.Generic;
using FishNet.Broadcast;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Object;
using FishNet.Transporting;
using LightRaiders.Core;
using UnityEngine;

namespace LightRaiders
{
    /// <summary>How a Raider got out (for the client's overlay and later stats).</summary>
    public enum ExtractionRoute : byte
    {
        Exfil = 0,
        Hatch = 1,
    }

    /// <summary>Server → owner: your Raider extracted and was despawned.</summary>
    public struct ExtractedBroadcast : IBroadcast
    {
        public ExtractionRoute Route;
        /// <summary>Choir Remnants carried out.</summary>
        public int Remnants;
    }

    /// <summary>Server → owner: your Raider died for good, and you are out of this raid.</summary>
    public struct FallenBroadcast : IBroadcast
    {
        public byte Unused;
    }

    /// <summary>Server → everyone who fell: the raid you fell in is over, so you may rejoin.</summary>
    public struct FallenReleasedBroadcast : IBroadcast
    {
        public byte Unused;
    }

    /// <summary>Client → server (debug, Phase 2): give me a Raider again.</summary>
    public struct RejoinRequestBroadcast : IBroadcast
    {
        public byte Unused;
    }

    /// <summary>
    /// Server-side bookkeeping of who is out of the raid. Extraction, shared by
    /// Exfil (#38) and Hatches (#39), despawns the Raider everywhere, tells its
    /// owner with a broadcast, and remembers the connection so a debug rejoin
    /// request can bring it back at a Surface spawn point (PRD #31 Q4). A final
    /// death (#63) does the same, but the rejoin waits until that raid is over.
    /// Real raid-end flow arrives in Phase 5.
    /// Lives beside the NetworkManager, like <see cref="LayerService"/>.
    /// </summary>
    public sealed class ExtractionService : MonoBehaviour
    {
        [SerializeField]
        private NetworkManager _networkManager;

        private readonly HashSet<NetworkConnection> _mayRejoin = new HashSet<NetworkConnection>();
        /* Out of a raid that is still going on. */
        private readonly HashSet<NetworkConnection> _fallen = new HashSet<NetworkConnection>();
        private bool _hooked;
        private bool _broadcastRegistered;

        public void SetNetworkManager(NetworkManager networkManager)
        {
            _networkManager = networkManager;
            TryHook();
        }

        private void Start() => TryHook();

        private void TryHook()
        {
            if (_hooked || _networkManager == null || !_networkManager.Initialized)
                return;
            _hooked = true;
            _networkManager.ServerManager.OnServerConnectionState += OnServerConnectionState;
            _networkManager.ServerManager.OnRemoteConnectionState += OnRemoteConnectionState;
            if (_networkManager.ServerManager.Started)
                RegisterBroadcast();
        }

        private void OnDestroy()
        {
            if (!_hooked || _networkManager == null)
                return;
            _networkManager.ServerManager.OnServerConnectionState -= OnServerConnectionState;
            _networkManager.ServerManager.OnRemoteConnectionState -= OnRemoteConnectionState;
            if (_broadcastRegistered)
                _networkManager.ServerManager.UnregisterBroadcast<RejoinRequestBroadcast>(OnRejoinRequest);
        }

        private void OnServerConnectionState(ServerConnectionStateArgs args)
        {
            if (args.ConnectionState == LocalConnectionState.Started)
                RegisterBroadcast();
            else if (args.ConnectionState == LocalConnectionState.Stopped)
            {
                _mayRejoin.Clear();
                _fallen.Clear();
            }
        }

        private void RegisterBroadcast()
        {
            if (_broadcastRegistered)
                return;
            _broadcastRegistered = true;
            _networkManager.ServerManager.RegisterBroadcast<RejoinRequestBroadcast>(OnRejoinRequest);
        }

        private void OnRemoteConnectionState(NetworkConnection connection, RemoteConnectionStateArgs args)
        {
            if (args.ConnectionState != RemoteConnectionState.Stopped)
                return;
            _mayRejoin.Remove(connection);
            _fallen.Remove(connection);
        }

        /// <summary>
        /// Server: extracts one Raider. Despawns it (every observer drops it) and,
        /// if it had a live owner, sends that owner the Extracted notice.
        /// </summary>
        public void ServerExtract(NetworkObject raider, ExtractionRoute route)
        {
            if (_networkManager == null || raider == null || !raider.IsSpawned)
                return;

            NetworkConnection owner = raider.Owner;
            // Read before the despawn takes the Raider.
            int remnants = raider.TryGetComponent(out RaiderInventory inventory) ? inventory.CountOf(LootFamily.ChoirRemnants) : 0;
            _networkManager.ServerManager.Despawn(raider);

            if (owner != null && owner.IsActive)
            {
                _mayRejoin.Add(owner);
                _networkManager.ServerManager.Broadcast(owner, new ExtractedBroadcast { Route = route, Remnants = remnants });
            }
        }

        /// <summary>Server: takes the owner of a Raider who died, and is already despawned, out of the raid in progress.</summary>
        public void ServerFall(NetworkConnection owner)
        {
            _fallen.Add(owner);
            _networkManager.ServerManager.Broadcast(owner, new FallenBroadcast());
        }

        /// <summary>Server: lets everyone who fell in the raid that just ended rejoin.</summary>
        public void ServerRaidEnded()
        {
            foreach (NetworkConnection fallen in _fallen)
            {
                _mayRejoin.Add(fallen);
                _networkManager.ServerManager.Broadcast(fallen, new FallenReleasedBroadcast());
            }

            _fallen.Clear();
        }

        private void OnRejoinRequest(NetworkConnection connection, RejoinRequestBroadcast message, Channel channel)
        {
            // Anyone else is in play, waiting to respawn, or out until the raid ends.
            if (!_mayRejoin.Contains(connection))
                return;

            RaiderRespawner respawner = _networkManager.GetComponent<RaiderRespawner>();
            if (respawner == null)
            {
                Debug.LogError("Rejoin requested but no RaiderRespawner sits beside the NetworkManager.", this);
                return;
            }

            // Forget the connection only once it actually has a Raider again.
            if (respawner.RejoinRaider(connection))
                _mayRejoin.Remove(connection);
        }

        /// <summary>The service beside a NetworkManager, or null.</summary>
        public static ExtractionService Of(NetworkManager networkManager)
            => networkManager != null ? networkManager.GetComponent<ExtractionService>() : null;
    }
}
