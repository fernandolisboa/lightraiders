using System.Collections.Generic;
using System.Linq;
using FishNet.Managing;
using FishNet.Object;
using LightRaiders.Core;
using UnityEngine;

namespace LightRaiders
{
    /// <summary>
    /// Populates the map while a raid is in progress (#58): tells the core's <see cref="Director"/> where the Raiders
    /// are and what is alive, and manifests the groups it answers with. Server only. Lives beside the
    /// <see cref="RaidService"/>, on maps that have manifest points.
    /// </summary>
    [RequireComponent(typeof(RaidService))]
    public sealed class EscalationDirector : MonoBehaviour
    {
        [SerializeField]
        private NetworkManager _networkManager;
        [SerializeField]
        private NetworkObject[] _unitPrefabs = new NetworkObject[0];
        [SerializeField]
        private ManifestPoint[] _points = new ManifestPoint[0];

        private readonly List<NetworkObject> _raiders = new List<NetworkObject>();
        private RaidService _raid;
        /* One per raid, so that a new raid owes nothing to the last one. */
        private Director _director;
        private bool _hooked;

        public void Configure(NetworkObject[] unitPrefabs, ManifestPoint[] points)
        {
            _unitPrefabs = unitPrefabs;
            _points = points;
        }

        public void SetNetworkManager(NetworkManager networkManager)
        {
            _networkManager = networkManager;
            TryHook();
        }

        /// <summary>Call when a unit is killed, so that its replacement takes its time.</summary>
        public void ServerUnitDied(ChoirRank rank) => _director?.UnitDied(rank, _networkManager.TimeManager.Tick);

        private void Start() => TryHook();

        private void TryHook()
        {
            if (_hooked || _networkManager == null || !_networkManager.Initialized)
                return;
            _hooked = true;
            _raid = GetComponent<RaidService>();
            _networkManager.TimeManager.OnTick += OnTick;
        }

        private void OnDestroy()
        {
            if (_hooked && _networkManager != null && _networkManager.TimeManager != null)
                _networkManager.TimeManager.OnTick -= OnTick;
        }

        private void OnTick()
        {
            if (!_networkManager.ServerManager.Started || !_raid.InProgress)
            {
                _director = null;
                return;
            }

            _director ??= CreateDirector();
            uint tick = _networkManager.TimeManager.Tick;
            uint period = (uint)Mathf.CeilToInt((float)ChoirTuning.GroupPeriodSeconds * _networkManager.TimeManager.TickRate);
            if (tick % period != 0)
                return;

            ChoirRank[] live = _raid.Spawned<ChoirUnit>().Select(unit => unit.GetComponent<ChoirUnit>().Rank).ToArray();
            ChoirSenses.AllRaiders(_networkManager.ServerManager, _raiders);
            RaiderPosition[] inPlay = _raiders
                .Select(raider => new RaiderPosition(LayerMember.ServerLayerOf(raider), raider.transform.position.x, raider.transform.position.z))
                .ToArray();
            if (_director.TryManifest(tick, _raid.Escalation, _raid.Raiders, live, inPlay, out Manifestation group))
                Manifest(group);
        }

        private Director CreateDirector() => new Director(
            _networkManager.TimeManager.TickRate,
            new System.Random(),
            _unitPrefabs.Select(prefab => prefab.GetComponent<ChoirUnit>().Rank).ToArray(),
            _points.Select(point => new ManifestSite(
                point.LayerId, LayerInfo.KindOf(point.LayerId), point.transform.position.x, point.transform.position.z)).ToArray());

        private void Manifest(Manifestation group)
        {
            ManifestPoint point = _points[group.Site];
            NetworkObject prefab = _unitPrefabs.First(candidate => candidate.GetComponent<ChoirUnit>().Rank == group.Rank);
            ChoirSpawner.SpawnGroup(_networkManager, prefab, group.Count, point.transform.position, point.LayerId, point.Route,
                group.SeeksRaiders, manifests: true);
        }
    }
}
