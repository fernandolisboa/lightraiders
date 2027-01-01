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

        /// <summary>The loadout being chosen; null before <see cref="HasProfile"/>. A new profile starts it over.</summary>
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

        public bool MayEnterRaid => HasProfile && IsInFold && !Profile.IsFallen && !IsEntering;

        /// <summary>Asks the server for a Raider with the chosen loadout.</summary>
        public void RequestRaid()
        {
            if (!MayEnterRaid || !IsConnected)
                return;

            IsEntering = true;
            RaidRefusal = RaidRefusal.None;
            _networkManager.ClientManager.Broadcast(new EnterRaidBroadcast { Loadout = Picker.Loadout.ToArray() });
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
            _nextJoinAt = 0f;
        }

        private void OnProfile(ProfileBroadcast message, Channel channel)
        {
            Profile = message;
            Picker = new LoadoutPicker(message.Stash);
            JoinRefusal = JoinRefusal.None;
            IsEntering = false;
            if (message.IsInRaid)
                LastRaid = null;
        }

        private void OnJoinRefused(JoinRefusedBroadcast message, Channel channel) => JoinRefusal = message.Reason;

        private void OnEnterRefused(EnterRefusedBroadcast message, Channel channel)
        {
            RaidRefusal = message.Reason;
            IsEntering = false;
        }

        private void OnRaidEnded(RaidEndedBroadcast message, Channel channel) => LastRaid = message;
    }
}
