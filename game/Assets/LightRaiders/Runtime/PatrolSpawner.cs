using FishNet.Object;
using LightRaiders.Core;
using UnityEngine;

namespace LightRaiders
{
    /// <summary>
    /// Puts one group of Choir units on each of its routes when the server starts, side by side at the first
    /// waypoint. The members walk and hunt together.
    /// </summary>
    public sealed class PatrolSpawner : ServerStartBehaviour
    {
        /// <summary>Between neighbors, so that a group reads as several bodies.</summary>
        public const float SpacingMeters = 1.5f;

        [SerializeField]
        private NetworkObject _prefab;
        [SerializeField]
        private PatrolRoute[] _routes = new PatrolRoute[0];
        [SerializeField]
        private int _unitsPerRoute = 2;

        public void Configure(NetworkObject prefab, PatrolRoute[] routes, int unitsPerRoute)
        {
            _prefab = prefab;
            _routes = routes;
            _unitsPerRoute = unitsPerRoute;
        }

        protected override void OnServerStarted()
        {
            foreach (PatrolRoute route in _routes)
                SpawnGroup(route);
        }

        private void SpawnGroup(PatrolRoute route)
        {
            ChoirGroup group = new ChoirGroup();
            Patrol patrol = new Patrol(route);
            LayerInfo layer = route.GetComponentInParent<LayerInfo>();

            for (int i = 0; i < _unitsPerRoute; i++)
            {
                Vector3 offset = Vector3.right * ((i - (_unitsPerRoute - 1) * 0.5f) * SpacingMeters);
                NetworkObject unit = NetworkManager.GetPooledInstantiated(
                    _prefab, route.WaypointAt(0) + offset, Quaternion.identity, true);
                unit.GetComponent<ChoirUnit>().ServerAssign(group, patrol, offset);
                LayerMember.StampBeforeSpawn(unit, layer != null ? layer.LayerId : LayerMember.Surface);
                NetworkManager.ServerManager.Spawn(unit);
            }
        }
    }
}
