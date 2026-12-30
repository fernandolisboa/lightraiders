using UnityEngine;
using UnityEngine.AI;

namespace LightRaiders
{
    /// <summary>
    /// Walks a Choir unit along NavMesh paths, one server tick at a time. Floors are flat, so a unit keeps its
    /// height. Without walkable ground in reach it stays where it is.
    /// </summary>
    public sealed class NavMeshWalker
    {
        /// <summary>How far a destination may drift before the path is computed again.</summary>
        private const float RepathMeters = 0.5f;
        /// <summary>How far from walkable ground a unit or its destination may be, as beside a wall.</summary>
        private const float SnapMeters = 2f;

        private const float ArrivedMeters = 0.01f;

        private readonly Transform _unit;
        private readonly float _metersPerTick;
        private readonly NavMeshPath _path = new NavMeshPath();

        private Vector3[] _corners;
        private int _nextCorner;
        private Vector3 _destination;

        public NavMeshWalker(Transform unit, float metersPerTick)
        {
            _unit = unit;
            _metersPerTick = metersPerTick;
        }

        /// <summary>Takes one tick's step toward a destination, facing the way it goes.</summary>
        /// <returns>Whether the unit is as close to the destination as walking gets it.</returns>
        public bool StepToward(Vector3 destination)
        {
            Vector3 toDestination = destination - _unit.position;
            toDestination.y = 0f;
            if (toDestination.sqrMagnitude < ArrivedMeters * ArrivedMeters)
                return true;

            bool isPathCurrent = _corners != null && (destination - _destination).sqrMagnitude <= RepathMeters * RepathMeters;
            if (!isPathCurrent && !TryFindPath(destination))
                return false;

            Vector3 position = _unit.position;
            Vector3 heading = Vector3.zero;
            float left = _metersPerTick;
            while (left > 0f && _nextCorner < _corners.Length)
            {
                Vector3 toCorner = _corners[_nextCorner] - position;
                toCorner.y = 0f;
                float distance = toCorner.magnitude;
                if (distance > left)
                {
                    position += toCorner * (left / distance);
                    heading = toCorner;
                    break;
                }

                position += toCorner;
                left -= distance;
                _nextCorner++;
            }

            _unit.position = position;
            if (heading != Vector3.zero)
                _unit.rotation = Quaternion.LookRotation(heading, Vector3.up);
            return _nextCorner >= _corners.Length;
        }

        /// <summary>Moves the unit off its path, unless that would take it off walkable ground.</summary>
        public void MoveStraight(Vector3 offset)
        {
            if (!NavMesh.SamplePosition(_unit.position, out NavMeshHit from, SnapMeters, NavMesh.AllAreas)
                || NavMesh.Raycast(from.position, from.position + offset, out _, NavMesh.AllAreas))
                return;

            _unit.position += offset;
            // Keep the path while its next corner is still in a straight line; else plan again, never across a wall.
            if (_corners != null && _nextCorner < _corners.Length
                && NavMesh.Raycast(from.position + offset, _corners[_nextCorner], out _, NavMesh.AllAreas))
                _corners = null;
        }

        private bool TryFindPath(Vector3 destination)
        {
            _corners = null;
            if (!NavMesh.SamplePosition(_unit.position, out NavMeshHit from, SnapMeters, NavMesh.AllAreas)
                || !NavMesh.SamplePosition(destination, out NavMeshHit to, SnapMeters, NavMesh.AllAreas)
                || !NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, _path))
                return false;

            _corners = _path.corners;
            _nextCorner = 0;
            _destination = destination;
            return true;
        }
    }
}
