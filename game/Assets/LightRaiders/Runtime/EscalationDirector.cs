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

        /// <summary>
        /// Brings units a song or a wave calls for (#60, #62): outside the live budget, inside the cap, manifesting
        /// off every screen as near to <paramref name="near"/> as the map allows, and heading for the Raiders.
        /// </summary>
        /// <param name="guard">Where they wait before they head for the Raiders.</param>
        /// <param name="group">Its place among the groups sent together.</param>
        /// <returns>How many came.</returns>
        public int ServerReinforce(ChoirRank rank, int count, Vector3 near, GuardPost? guard = null, int group = 0)
        {
            if (!TryGetDirector())
                return 0;

            int room = Director.RoomFor(count, _raid.Spawned<ChoirUnit>().Count);
            if (room == 0 || !_director.TryPickReinforcementSite(near.x, near.z, RaidersInPlay(), out int site, group))
                return 0;

            Manifest(new Manifestation(rank, room, site, seeksRaiders: true, guard), isReinforcement: true);
            return room;
        }

        /// <summary>
        /// Sends the wave of an Exfil called at <paramref name="site"/> (#62): reinforcements that wait around it until
        /// it departs.
        /// </summary>
        public void ServerSendWave(Vector3 site, uint departTick)
        {
            if (!TryGetDirector())
                return;

            IReadOnlyList<(ChoirRank Rank, int Count)> wave = _director.PickWave(_raid.Escalation, _raid.Raiders);
            for (int i = 0; i < wave.Count; i++)
            {
                // A Dominion is too slow to come from anywhere but the nearest point and still beat the departure.
                int turn = wave[i].Rank == ChoirRank.Dominion ? 0 : i;
                ServerReinforce(wave[i].Rank, wave[i].Count, site, GuardPost.Around(site.x, site.z, i, departTick), turn);
            }
        }

        private bool TryGetDirector()
        {
            if (!_hooked || !_raid.InProgress)
                return false;
            _director ??= CreateDirector();
            return true;
        }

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
            if (!_director.IsDue(tick))
                return;

            ChoirUnit[] units = _raid.Spawned<ChoirUnit>().Select(nob => nob.GetComponent<ChoirUnit>()).ToArray();
            ChoirRank[] budgeted = units.Where(unit => !unit.IsReinforcement).Select(unit => unit.Rank).ToArray();
            if (_director.TryManifest(tick, _raid.Escalation, _raid.Raiders, budgeted, RaidersInPlay(), out Manifestation group,
                    reinforcements: units.Length - budgeted.Length))
                Manifest(group);
        }

        private RaiderPosition[] RaidersInPlay()
        {
            ChoirSenses.AllRaiders(_networkManager.ServerManager, _raiders);
            return _raiders
                .Select(raider => new RaiderPosition(LayerMember.ServerLayerOf(raider), raider.transform.position.x, raider.transform.position.z))
                .ToArray();
        }

        private Director CreateDirector() => new Director(
            _networkManager.TimeManager.TickRate,
            new System.Random(),
            _unitPrefabs.Select(prefab => prefab.GetComponent<ChoirUnit>().Rank).ToArray(),
            _points.Select(point => new ManifestSite(
                point.LayerId, LayerInfo.KindOf(point.LayerId), point.transform.position.x, point.transform.position.z)).ToArray());

        private void Manifest(Manifestation group, bool isReinforcement = false)
        {
            ManifestPoint point = _points[group.Site];
            NetworkObject prefab = _unitPrefabs.First(candidate => candidate.GetComponent<ChoirUnit>().Rank == group.Rank);
            ChoirSpawner.SpawnGroup(_networkManager, prefab, group.Count, point.transform.position, point.LayerId, point.Route,
                group.SeeksRaiders, manifests: true, isReinforcement: isReinforcement, guard: group.Guard);
            if (group.Rank == ChoirRank.Throne)
                _raid.ServerThroneManifested();
        }
    }
}
