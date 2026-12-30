using FishNet.Object;
using UnityEngine;

namespace LightRaiders
{
    /// <summary>
    /// Puts one group of Choir units on each of its routes when the server starts, side by side at the first
    /// waypoint. The members walk and hunt together.
    /// </summary>
    public sealed class PatrolSpawner : ServerStartBehaviour
    {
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
            {
                LayerInfo layer = route.GetComponentInParent<LayerInfo>();
                ChoirSpawner.SpawnGroup(NetworkManager, _prefab, _unitsPerRoute, route.WaypointAt(0),
                    layer != null ? layer.LayerId : LayerMember.Surface, route);
            }
        }
    }
}
