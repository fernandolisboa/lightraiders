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
    /// <summary>Server → everyone in the raid: a rank of the Choir may appear from now on.</summary>
    public struct RankUnlockedBroadcast : IBroadcast
    {
        public ChoirRank Rank;
    }

    /// <summary>Server → everyone in the raid: a Throne is here, and from now on death is final.</summary>
    public struct ThroneManifestedBroadcast : IBroadcast
    {
        public byte Unused;
    }

    /// <summary>Server → every client, development builds only: the numbers players never see.</summary>
    public struct RaidDebugBroadcast : IBroadcast
    {
        public float Escalation;
        public int Budget;
        public int LiveUnits;
    }

    /// <summary>Client → server, development builds only: jump Escalation forward.</summary>
    public struct EscalationJumpBroadcast : IBroadcast
    {
        public byte Unused;
    }

    /// <summary>
    /// Server side of the raid (#57): tells the core's <see cref="Raid"/> who is in play or waiting to respawn, and
    /// carries out its answer. Broadcasts, because the raid belongs to no Layer. Lives beside the NetworkManager,
    /// like <see cref="LayerService"/>.
    /// </summary>
    public sealed class RaidService : MonoBehaviour
    {
        public const float DebugBroadcastSeconds = 0.25f;

        [SerializeField]
        private NetworkManager _networkManager;

        private readonly List<NetworkConnection> _raiders = new List<NetworkConnection>();
        /* Those in the raid who heard of the Throne. A list, because a connection's hash changes when it closes. */
        private readonly List<NetworkConnection> _toldDeathIsFinal = new List<NetworkConnection>();
        private Raid _raid = new Raid();
        private bool _hooked;

        public bool InProgress => _raid.InProgress;
        public float Escalation => _raid.Escalation;
        /// <summary>Raiders in play or waiting to respawn.</summary>
        public int Raiders => _raid.Raiders;
        /// <summary>Whether a Raider who dies now stays out of this raid.</summary>
        public bool DeathIsFinal => _raid.DeathIsFinal;

        /// <summary>A Herald sang to the end (#60).</summary>
        public void ServerFinishSong() => _raid.FinishSong();

        /// <summary>Server: an idle Exfil site has just been called.</summary>
        public void ServerCallExfil() => _raid.CallExfil();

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
            _networkManager.ServerManager.RegisterBroadcast<EscalationJumpBroadcast>(OnEscalationJump);
            _networkManager.TimeManager.OnTick += OnTick;
        }

        private void OnDestroy()
        {
            if (!_hooked || _networkManager == null)
                return;
            _networkManager.ServerManager.OnServerConnectionState -= OnServerConnectionState;
            _networkManager.ServerManager.UnregisterBroadcast<EscalationJumpBroadcast>(OnEscalationJump);
            if (_networkManager.TimeManager != null)
                _networkManager.TimeManager.OnTick -= OnTick;
        }

        private void OnServerConnectionState(ServerConnectionStateArgs args)
        {
            if (args.ConnectionState == LocalConnectionState.Stopped)
                _raid = new Raid();
        }

        private void OnEscalationJump(NetworkConnection connection, EscalationJumpBroadcast message, Channel channel)
        {
            if (Debug.isDebugBuild)
                _raid.DebugJump();
        }

        private void OnTick()
        {
            if (!_networkManager.ServerManager.Started)
                return;

            int inPlay = GatherRaiders();
            RaidTick tick = _raid.Tick(_networkManager.TimeManager.TickDelta, inPlay, _raiders.Count - inPlay);

            if (tick.Reset)
            {
                ClearGround();
                foreach (NetworkObject site in Spawned<ExfilSite>())
                    site.GetComponent<ExfilSite>().ServerCancelCall();
                foreach (NetworkObject container in Spawned<LootContainer>())
                    container.GetComponent<LootContainer>().ServerClose();
                ExtractionService extraction = ExtractionService.Of(_networkManager);
                if (extraction != null)
                    extraction.ServerRaidEnded();
            }

            foreach (ChoirRank rank in tick.Unlocked)
            {
                foreach (NetworkConnection raider in _raiders)
                    _networkManager.ServerManager.Broadcast(raider, new RankUnlockedBroadcast { Rank = rank });
            }

            TellDeathIsFinal();

            if (Debug.isDebugBuild)
                BroadcastDebug();
        }

        /// <summary>Call when a Throne manifests: everyone in the raid hears of it on the next tick, in every Layer.</summary>
        public void ServerThroneManifested()
        {
            _raid.ThroneManifested();
            _toldDeathIsFinal.Clear();
        }

        /// <summary>Also tells whoever enters later, before they lose their Raider to a rule they never heard of.</summary>
        private void TellDeathIsFinal()
        {
            _toldDeathIsFinal.RemoveAll(raider => !_raiders.Contains(raider));
            if (!DeathIsFinal)
                return;

            foreach (NetworkConnection raider in _raiders)
            {
                if (_toldDeathIsFinal.Contains(raider))
                    continue;
                _toldDeathIsFinal.Add(raider);
                _networkManager.ServerManager.Broadcast(raider, new ThroneManifestedBroadcast());
            }
        }

        /// <summary>Fills <see cref="_raiders"/>: those in play first, then those waiting to respawn.</summary>
        /// <returns>How many are in play.</returns>
        private int GatherRaiders()
        {
            _raiders.Clear();
            foreach (NetworkObject nob in _networkManager.ServerManager.Objects.Spawned.Values)
            {
                if (nob != null && nob.Owner.IsActive && nob.GetComponent<Raider>() != null)
                    _raiders.Add(nob.Owner);
            }

            int inPlay = _raiders.Count;
            RaiderRespawner respawner = _networkManager.GetComponent<RaiderRespawner>();
            if (respawner != null)
                respawner.AddWaitingTo(_raiders);
            return inPlay;
        }

        private void ClearGround()
        {
            // Collected first: despawning changes the spawned collection.
            foreach (NetworkObject unit in Spawned<ChoirUnit>())
                _networkManager.ServerManager.Despawn(unit);
            // What the last raid left on the ground goes with it.
            foreach (NetworkObject remnant in Spawned<ChoirRemnant>())
                _networkManager.ServerManager.Despawn(remnant);
            foreach (NetworkObject bag in Spawned<LootBag>())
                _networkManager.ServerManager.Despawn(bag);
        }

        /// <summary>Everything on the server with a component of this type.</summary>
        public List<NetworkObject> Spawned<T>()
        {
            var found = new List<NetworkObject>();
            foreach (NetworkObject nob in _networkManager.ServerManager.Objects.Spawned.Values)
            {
                if (nob != null && nob.GetComponent<T>() != null)
                    found.Add(nob);
            }

            return found;
        }

        private void BroadcastDebug()
        {
            uint interval = (uint)Mathf.CeilToInt(DebugBroadcastSeconds * _networkManager.TimeManager.TickRate);
            if (_networkManager.TimeManager.Tick % interval != 0)
                return;

            _networkManager.ServerManager.Broadcast(new RaidDebugBroadcast
            {
                Escalation = _raid.Escalation,
                Budget = _raid.Budget,
                LiveUnits = Spawned<ChoirUnit>().Count,
            });
        }
    }
}
