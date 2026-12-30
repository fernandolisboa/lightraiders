using FishNet.Object;
using LightRaiders.Core;
using UnityEngine;

namespace LightRaiders
{
    /// <summary>
    /// What every unit of the Choir shares: its rank, its orders (whom it hunts with, and the route it patrols), and
    /// what happens when it dies. The server despawns it and, by rank, leaves a Choir Remnant where it fell.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public sealed class ChoirUnit : NetworkBehaviour
    {
        [SerializeField]
        private ChoirRank _rank;
        [SerializeField]
        private NetworkObject _remnantPrefab;

        private Health _health;
        private System.Random _random;

        private PatrolRoute _route;
        private Vector3 _routeOffset;
        private int _waypoint;

        public ChoirRank Rank => _rank;

        /// <summary>A unit that nobody assigned is a group of its own.</summary>
        public ChoirGroup Group { get; private set; } = new ChoirGroup();

        public void SetRank(ChoirRank rank) => _rank = rank;

        /// <summary>
        /// Call before the unit is spawned. <paramref name="routeOffset"/> is its place in the group, kept along
        /// the whole route. Without a route it stands still until it notices someone.
        /// </summary>
        public void ServerAssign(ChoirGroup group, PatrolRoute route = null, Vector3 routeOffset = default)
        {
            Group = group;
            _route = route;
            _routeOffset = routeOffset;
            _waypoint = 0;
        }

        public void PatrolStep(NavMeshWalker walker)
        {
            if (_route != null && walker.StepToward(_route.WaypointAt(_waypoint) + _routeOffset))
                _waypoint = (_waypoint + 1) % _route.WaypointCount;
        }

        public override void OnStartServer()
        {
            _random = new System.Random(unchecked(base.ObjectId * 397 ^ (int)base.TimeManager.Tick));
            _health = GetComponent<Health>();
            _health.Died += OnDied;
        }

        public override void OnStopServer()
        {
            if (_health != null)
                _health.Died -= OnDied;
        }

        private void OnDied()
        {
            if (RemnantRules.Drops(_rank, _random))
                DropRemnant();
            Despawn();
        }

        private void DropRemnant()
        {
            NetworkObject remnant = base.NetworkManager.GetPooledInstantiated(_remnantPrefab, transform.position, Quaternion.identity, true);
            LayerMember.StampBeforeSpawn(remnant, LayerMember.ServerLayerOf(this));
            base.ServerManager.Spawn(remnant);
        }
    }
}
