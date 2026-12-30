using UnityEngine;

namespace LightRaiders
{
    /// <summary>
    /// One group's progress along a route. The members share it, so that whoever falls behind heads for the same
    /// waypoint as the rest and catches up.
    /// </summary>
    public sealed class Patrol
    {
        private readonly PatrolRoute _route;
        private int _waypoint;

        public Patrol(PatrolRoute route) => _route = route;

        /// <summary>A patrol that joins the route at the waypoint nearest to where the group starts.</summary>
        public static Patrol From(PatrolRoute route, Vector3 start)
        {
            Patrol patrol = new Patrol(route);
            for (int i = 1; i < route.WaypointCount; i++)
            {
                if ((route.WaypointAt(i) - start).sqrMagnitude < (route.WaypointAt(patrol._waypoint) - start).sqrMagnitude)
                    patrol._waypoint = i;
            }

            return patrol;
        }

        /// <summary>Takes one tick's step toward the group's waypoint, keeping the member's place in the group.</summary>
        public void Step(NavMeshWalker walker, Vector3 offset)
        {
            if (walker.StepToward(_route.WaypointAt(_waypoint) + offset))
                _waypoint = (_waypoint + 1) % _route.WaypointCount;
        }
    }
}
