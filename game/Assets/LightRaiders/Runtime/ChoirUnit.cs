using LightRaiders.Core;
using UnityEngine;

namespace LightRaiders
{
    /// <summary>
    /// Marks a unit of the Choir and names its rank. On the server it also holds the unit's orders: whom it hunts
    /// with, and the route it patrols.
    /// </summary>
    public sealed class ChoirUnit : MonoBehaviour
    {
        [SerializeField]
        private ChoirRank _rank;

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
    }
}
