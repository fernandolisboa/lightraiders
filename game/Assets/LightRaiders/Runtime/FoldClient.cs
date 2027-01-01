using System;
using System.Linq;
using FishNet.Managing;
using FishNet.Transporting;
using LightRaiders.Core;
using UnityEngine;

namespace LightRaiders
{
    /// <summary>
    /// Client side of the Fold (#92): tells the server who this player is, keeps what it answers, and asks to enter a
    /// raid. <see cref="FoldScreen"/> shows it.
    /// </summary>
    public sealed class FoldClient : MonoBehaviour
    {
        /// <summary>A player whose lost connection still counts on the server gets in by asking again.</summary>
        public const float JoinRetrySeconds = 3f;

        [SerializeField]
        private NetworkManager _networkManager;

        private Guid _playerId;
        private bool _registered;
        private float _nextJoinAt;

        /// <summary>A new profile arrived, or the old one is gone with the connection.</summary>
        public event Action ProfileChanged;

        public void SetNetworkManager(NetworkManager networkManager)
        {
            _networkManager = networkManager;
            TryRegister();
        }

        /// <summary>Instead of the id kept on this computer.</summary>
        public void SetPlayerId(Guid playerId) => _playerId = playerId;

        public bool IsConnected => _networkManager != null && _networkManager.Initialized && _networkManager.ClientManager.Started;

        /// <summary>Whether the server has answered with a profile.</summary>
        public bool HasProfile => Picker != null;

        /// <summary>The server's latest word; empty before <see cref="HasProfile"/>.</summary>
        public ProfileBroadcast Profile { get; private set; }

        /// <summary>
        /// The loadout being chosen; null before <see cref="HasProfile"/>. A new profile starts it over, unless a
        /// station made it: then the picks stay, as far as the Stash still holds them.
        /// </summary>
        public LoadoutPicker Picker { get; private set; }

        public bool IsInFold => !Profile.IsInRaid;

        /// <summary>How the last raid went; null before the first one, and once the next begins.</summary>
        public RaidEndedBroadcast? LastRaid { get; private set; }

        /// <summary>Why there is no profile yet.</summary>
        public JoinRefusal JoinRefusal { get; private set; }

        /// <summary>Why the latest request to enter a raid was refused.</summary>
        public RaidRefusal RaidRefusal { get; private set; }

        /// <summary>Whether the server still has to answer a request to enter a raid.</summary>
        public bool IsEntering { get; private set; }

        /// <summary>Why the latest station request changed nothing.</summary>
        public StationRefusal StationRefusal { get; private set; }

        /// <summary>Whether the server still has to answer a station request.</summary>
        public bool IsAwaitingStation { get; private set; }

        public bool MayEnterRaid => MayUseStations && !Profile.IsFallen;

        /// <summary>One request at a time, so that a repeated click asks only once.</summary>
        public bool MayUseStations => HasProfile && IsInFold && !IsEntering && !IsAwaitingStation;

        /// <summary>Asks the server for a Raider with the chosen loadout.</summary>
        public void RequestRaid()
        {
            if (!MayEnterRaid || !IsConnected)
                return;

            IsEntering = true;
            RaidRefusal = RaidRefusal.None;
            _networkManager.ClientManager.Broadcast(new EnterRaidBroadcast { Loadout = Picker.Loadout.ToArray() });
        }

        /// <summary>Asks the server to craft, recycle, buy or sell. Returns whether it asked.</summary>
        public bool RequestStation(StationAction action, ItemStack item)
        {
            if (!MayUseStations || !IsConnected)
                return false;

            IsAwaitingStation = true;
            StationRefusal = StationRefusal.None;
            // What kept the player out of a raid may be what they are about to fix.
            RaidRefusal = RaidRefusal.None;
            _networkManager.ClientManager.Broadcast(new StationRequestBroadcast { Action = action, Item = item });
            return true;
        }

        private void Start() => TryRegister();

        private void TryRegister()
        {
            if (_registered || _networkManager == null || !_networkManager.Initialized)
                return;
            _registered = true;
            _networkManager.ClientManager.OnClientConnectionState += OnClientConnectionState;
            _networkManager.ClientManager.RegisterBroadcast<ProfileBroadcast>(OnProfile);
            _networkManager.ClientManager.RegisterBroadcast<JoinRefusedBroadcast>(OnJoinRefused);
            _networkManager.ClientManager.RegisterBroadcast<EnterRefusedBroadcast>(OnEnterRefused);
            _networkManager.ClientManager.RegisterBroadcast<RaidEndedBroadcast>(OnRaidEnded);
            _networkManager.ClientManager.RegisterBroadcast<StationReplyBroadcast>(OnStationReply);
        }

        private void OnDestroy()
        {
            if (!_registered || _networkManager == null)
                return;
            _networkManager.ClientManager.OnClientConnectionState -= OnClientConnectionState;
            _networkManager.ClientManager.UnregisterBroadcast<ProfileBroadcast>(OnProfile);
            _networkManager.ClientManager.UnregisterBroadcast<JoinRefusedBroadcast>(OnJoinRefused);
            _networkManager.ClientManager.UnregisterBroadcast<EnterRefusedBroadcast>(OnEnterRefused);
            _networkManager.ClientManager.UnregisterBroadcast<RaidEndedBroadcast>(OnRaidEnded);
            _networkManager.ClientManager.UnregisterBroadcast<StationReplyBroadcast>(OnStationReply);
        }

        private void Update()
        {
            /* Until the start scenes are loaded, the server can't spawn anything for this client. */
            if (HasProfile || !IsConnected || !_networkManager.ClientManager.Connection.LoadedStartScenes() || Time.unscaledTime < _nextJoinAt)
                return;

            if (_playerId == Guid.Empty)
                _playerId = PlayerIdentity.Load();
            _nextJoinAt = Time.unscaledTime + JoinRetrySeconds;
            _networkManager.ClientManager.Broadcast(new JoinFoldBroadcast { PlayerId = _playerId });
        }

        private void OnClientConnectionState(ClientConnectionStateArgs args)
        {
            if (args.ConnectionState != LocalConnectionState.Stopped)
                return;
            Profile = default;
            Picker = null;
            LastRaid = null;
            JoinRefusal = JoinRefusal.None;
            RaidRefusal = RaidRefusal.None;
            IsEntering = false;
            StationRefusal = StationRefusal.None;
            IsAwaitingStation = false;
            _nextJoinAt = 0f;
            ProfileChanged?.Invoke();
        }

        private void OnProfile(ProfileBroadcast message, Channel channel)
        {
            Profile = message;
            // The profile of a station request arrives before its reply.
            Picker = IsAwaitingStation && Picker != null ? Picker.Keeping(message.Stash) : new LoadoutPicker(message.Stash);
            JoinRefusal = JoinRefusal.None;
            IsEntering = false;
            if (message.IsInRaid)
                LastRaid = null;
            ProfileChanged?.Invoke();
        }

        private void OnJoinRefused(JoinRefusedBroadcast message, Channel channel) => JoinRefusal = message.Reason;

        private void OnEnterRefused(EnterRefusedBroadcast message, Channel channel)
        {
            RaidRefusal = message.Reason;
            IsEntering = false;
        }

        private void OnRaidEnded(RaidEndedBroadcast message, Channel channel) => LastRaid = message;

        private void OnStationReply(StationReplyBroadcast message, Channel channel)
        {
            StationRefusal = message.Refusal;
            IsAwaitingStation = false;
        }
    }
}
