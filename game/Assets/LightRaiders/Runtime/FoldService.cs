using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FishNet.Broadcast;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Object;
using FishNet.Transporting;
using LightRaiders.Core;
using UnityEngine;

namespace LightRaiders
{
    /// <summary>How a Raider got out.</summary>
    public enum ExtractionRoute : byte
    {
        Exfil = 0,
        Hatch = 1,
    }

    /// <summary>Client → server: who I am. The id works as a password (ADR-0010), so it goes nowhere else.</summary>
    public struct JoinFoldBroadcast : IBroadcast
    {
        public Guid PlayerId;
    }

    /// <summary>Server → that client: no profile for you. Asking again later may work.</summary>
    public struct JoinRefusedBroadcast : IBroadcast
    {
        public JoinRefusal Reason;
    }

    /// <summary>Server → its own player only: your profile, after every change.</summary>
    public struct ProfileBroadcast : IBroadcast
    {
        public ItemStack[] Stash;
        public long Lumens;
        /// <summary>Also while waiting to respawn.</summary>
        public bool IsInRaid;
        public bool IsFallen;
        public bool IsSaved;
        public ProfileProblem Problem;
    }

    /// <summary>Client → server: put me in the raid with this, in the slots of <see cref="InventorySlots"/>.</summary>
    public struct EnterRaidBroadcast : IBroadcast
    {
        public ItemStack[] Loadout;
    }

    /// <summary>Server → that client: you stay in the Fold, and nothing left your Stash.</summary>
    public struct EnterRefusedBroadcast : IBroadcast
    {
        public RaidRefusal Reason;
    }

    /// <summary>Client → server: do this at a station (#93).</summary>
    public struct StationRequestBroadcast : IBroadcast
    {
        public StationAction Action;
        public ItemStack Item;
    }

    /// <summary>Server → that client: the answer to a station request, after the new profile if it changed anything.</summary>
    public struct StationReplyBroadcast : IBroadcast
    {
        public StationRefusal Refusal;
    }

    /// <summary>Server → owner: the raid is over for you, and your Raider is gone.</summary>
    public struct RaidEndedBroadcast : IBroadcast
    {
        /// <summary>Extracted, or else Fallen.</summary>
        public bool IsExtracted;
        /// <summary>Only after an extraction.</summary>
        public ExtractionRoute Route;
        /// <summary>What came home.</summary>
        public ItemStack[] Kept;
    }

    /// <summary>
    /// Carries out what the core's <see cref="Fold"/> decides (#92): a connected player without a Raider is in the
    /// Fold, and gets one only by entering a raid. Extraction, shared by Exfil (#38) and Hatches (#39), and a final
    /// death (#63) bring them back here. Broadcasts, because the Fold belongs to no Layer. Lives beside the
    /// NetworkManager, like <see cref="LayerService"/>.
    /// </summary>
    public sealed class FoldService : MonoBehaviour
    {
        [SerializeField]
        private NetworkManager _networkManager;

        private IProfileStore _store;
        private Fold _fold;
        private bool _hooked;

        public void SetNetworkManager(NetworkManager networkManager)
        {
            _networkManager = networkManager;
            TryHook();
        }

        /// <summary>Before the server starts. Without it, profiles are files on this computer.</summary>
        public void SetStore(IProfileStore store) => _store = store;

        /// <summary>The service beside a NetworkManager, or null.</summary>
        public static FoldService Of(NetworkManager networkManager)
            => networkManager != null ? networkManager.GetComponent<FoldService>() : null;

        private void Start() => TryHook();

        private void TryHook()
        {
            if (_hooked || _networkManager == null || !_networkManager.Initialized)
                return;
            _hooked = true;
            _networkManager.ServerManager.OnServerConnectionState += OnServerConnectionState;
            _networkManager.ServerManager.OnRemoteConnectionState += OnRemoteConnectionState;
            _networkManager.ServerManager.RegisterBroadcast<JoinFoldBroadcast>(OnJoin);
            _networkManager.ServerManager.RegisterBroadcast<EnterRaidBroadcast>(OnEnterRaid);
            _networkManager.ServerManager.RegisterBroadcast<StationRequestBroadcast>(OnStationRequest);
            if (_networkManager.ServerManager.Started)
                Open();
        }

        private void OnDestroy()
        {
            Close();
            if (!_hooked || _networkManager == null)
                return;
            _networkManager.ServerManager.OnServerConnectionState -= OnServerConnectionState;
            _networkManager.ServerManager.OnRemoteConnectionState -= OnRemoteConnectionState;
            _networkManager.ServerManager.UnregisterBroadcast<JoinFoldBroadcast>(OnJoin);
            _networkManager.ServerManager.UnregisterBroadcast<EnterRaidBroadcast>(OnEnterRaid);
            _networkManager.ServerManager.UnregisterBroadcast<StationRequestBroadcast>(OnStationRequest);
        }

        private void OnServerConnectionState(ServerConnectionStateArgs args)
        {
            if (args.ConnectionState == LocalConnectionState.Started)
                Open();
            else if (args.ConnectionState == LocalConnectionState.Stopped)
                Close();
        }

        private void Open()
        {
            _store ??= new FileProfileStore(Path.Combine(Application.persistentDataPath, "Profiles"));
            _fold = new Fold(_store, OnStorageFailed);
        }

        /// <summary>A raid still on record counts as a crash when its profile is loaded again.</summary>
        private void Close()
        {
            _fold?.SaveUnsaved();
            _fold = null;
        }

        /// <summary>Without the message: it can contain the player's id, and logs get shared.</summary>
        private void OnStorageFailed(Exception exception) =>
            Debug.LogError("A profile could not be loaded or saved: " + exception.GetType().Name + ", code 0x" + exception.HResult.ToString("X8"), this);

        private void OnRemoteConnectionState(NetworkConnection connection, RemoteConnectionStateArgs args)
        {
            if (args.ConnectionState == RemoteConnectionState.Stopped)
                _fold?.Leave(args.ConnectionId);
        }

        private void OnJoin(NetworkConnection connection, JoinFoldBroadcast message, Channel channel)
        {
            if (_fold == null || !connection.IsActive)
                return;

            JoinRefusal refusal = _fold.Join(connection.ClientId, message.PlayerId);
            if (refusal == JoinRefusal.None)
                SendProfile(connection);
            else
                _networkManager.ServerManager.Broadcast(connection, new JoinRefusedBroadcast { Reason = refusal });
        }

        private void OnEnterRaid(NetworkConnection connection, EnterRaidBroadcast message, Channel channel)
        {
            if (_fold == null || !connection.IsActive)
                return;

            RaiderRespawner respawner = _networkManager.GetComponent<RaiderRespawner>();
            if (respawner == null)
            {
                Debug.LogError("A player wants to raid but no RaiderRespawner sits beside the NetworkManager.", this);
                return;
            }

            RaidRefusal refusal = _fold.Enter(connection.ClientId, message.Loadout, out IReadOnlyList<ItemStack> entering);
            if (refusal != RaidRefusal.None)
            {
                _networkManager.ServerManager.Broadcast(connection, new EnterRefusedBroadcast { Reason = refusal });
                return;
            }

            respawner.SpawnRaider(connection, entering);
            SendProfile(connection);
        }

        private void OnStationRequest(NetworkConnection connection, StationRequestBroadcast message, Channel channel)
        {
            if (_fold == null || !connection.IsActive)
                return;

            StationRefusal refusal = _fold.Use(connection.ClientId, message.Action, message.Item);
            if (refusal == StationRefusal.None)
                SendProfile(connection);
            _networkManager.ServerManager.Broadcast(connection, new StationReplyBroadcast { Refusal = refusal });
        }

        /// <summary>
        /// Server: extracts one Raider. Despawns it (every observer drops it) and brings home what it carried. The
        /// owner of a Raider whose connection is closing gets back what they brought instead.
        /// </summary>
        public void ServerExtract(NetworkObject raider, ExtractionRoute route)
        {
            if (_fold == null || raider == null || !raider.IsSpawned)
                return;

            NetworkConnection owner = raider.Owner;
            // Read before the despawn takes the Raider.
            Inventory inventory = raider.GetComponent<RaiderInventory>().ServerInventory;
            _networkManager.ServerManager.Despawn(raider);

            if (owner != null && owner.IsActive)
                EndRaid(owner, new RaidEndedBroadcast { IsExtracted = true, Route = route, Kept = _fold.Extract(owner.ClientId, inventory).ToArray() });
        }

        /// <summary>
        /// Server: takes the owner of a Raider who died, and is already despawned, out of the raid in progress. They
        /// keep the Safe Pocket.
        /// </summary>
        public void ServerFall(NetworkConnection owner, Inventory inventory)
        {
            if (_fold != null)
                EndRaid(owner, new RaidEndedBroadcast { Kept = _fold.Fall(owner.ClientId, inventory).ToArray() });
        }

        /// <summary>Server: lets everyone who fell in the raid that just ended enter another.</summary>
        public void ServerRaidEnded()
        {
            if (_fold == null)
                return;

            foreach (int released in _fold.RaidEnded())
            {
                if (_networkManager.ServerManager.Clients.TryGetValue(released, out NetworkConnection connection))
                    SendProfile(connection);
            }
        }

        private void EndRaid(NetworkConnection owner, RaidEndedBroadcast message)
        {
            _networkManager.ServerManager.Broadcast(owner, message);
            SendProfile(owner);
        }

        private void SendProfile(NetworkConnection connection)
        {
            FoldPlayer player = _fold.PlayerOf(connection.ClientId);
            if (player == null)
                return;

            _networkManager.ServerManager.Broadcast(connection, new ProfileBroadcast
            {
                Stash = player.Profile.Stash.Slots.ToArray(),
                Lumens = player.Profile.Lumens.Amount,
                IsInRaid = player.Profile.IsInRaid,
                IsFallen = player.IsFallen,
                IsSaved = player.IsSaved,
                Problem = player.Problem,
            });
        }
    }
}
