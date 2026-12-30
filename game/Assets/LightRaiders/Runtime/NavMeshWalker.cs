using System.Collections.Generic;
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
        /// <summary>A slow turner stops to come around rather than walk backwards.</summary>
        private const float MaxWalkOffFacingDegrees = 90f;

        /* Where to go to get clear of a threat: points tried around each one, this much beyond the distance asked for. */
        private const int ClearCandidates = 16;
        private const float ClearMarginMeters = 0.5f;

        private readonly Transform _unit;
        private readonly float _metersPerTick;
        private readonly float _degreesPerTick;
        private readonly NavMeshPath _path = new NavMeshPath();

        private Vector3[] _corners;
        private int _nextCorner;
        private Vector3 _destination;
        private Vector3? _clearPoint;

        /// <param name="degreesPerTick">How far the unit can turn in a tick. By default it turns at once.</param>
        public NavMeshWalker(Transform unit, float metersPerTick, float degreesPerTick = 360f)
        {
            _unit = unit;
            _metersPerTick = metersPerTick;
            _degreesPerTick = degreesPerTick;
        }

        /// <summary>Takes one tick's turn toward a direction. Zero leaves the unit as it is.</summary>
        public void Face(Vector3 direction)
        {
            if (direction != Vector3.zero)
                _unit.rotation = Quaternion.RotateTowards(_unit.rotation, Quaternion.LookRotation(direction, Vector3.up), _degreesPerTick);
        }

        /// <summary>Takes one tick's step toward a destination, turning to face the way it goes.</summary>
        /// <returns>Whether the unit is as close to the destination as walking gets it.</returns>
        public bool StepToward(Vector3 destination)
        {
            _clearPoint = null;
            return Walk(destination);
        }

        /// <summary>
        /// Takes one tick's step toward the nearest walk to a point at least <paramref name="meters"/> from every
        /// threat, or straight away from the first one if there is no such point.
        /// </summary>
        public void StepAway(IReadOnlyList<Vector3> threats, float meters)
        {
            if (_clearPoint == null || !IsClear(_clearPoint.Value, threats, meters))
                _clearPoint = FindClearPoint(threats, meters);
            Walk(_clearPoint.Value);
        }

        /// <summary>Call after moving the unit by other means: the path it was on starts somewhere else.</summary>
        public void Forget()
        {
            _corners = null;
            _clearPoint = null;
        }

        private bool Walk(Vector3 destination)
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
            int nextCorner = _nextCorner;
            while (left > 0f && nextCorner < _corners.Length)
            {
                Vector3 toCorner = _corners[nextCorner] - position;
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
                nextCorner++;
            }

            Face(heading);
            if (heading != Vector3.zero && Vector3.Angle(_unit.forward, heading) > MaxWalkOffFacingDegrees)
                return false;

            _unit.position = position;
            _nextCorner = nextCorner;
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

        private Vector3 FindClearPoint(IReadOnlyList<Vector3> threats, float meters)
        {
            Vector3 best = default;
            float bestLength = float.PositiveInfinity;
            float radius = meters + ClearMarginMeters;
            for (int i = 0; i < threats.Count; i++)
            {
                for (int step = 0; step < ClearCandidates; step++)
                {
                    Vector3 direction = Quaternion.Euler(0f, step * 360f / ClearCandidates, 0f) * Vector3.forward;
                    Vector3 candidate = threats[i] + direction * radius;
                    candidate.y = _unit.position.y;
                    // A short reach: what is left of a path that stops at a wall, or climbs a roof, is no way out.
                    if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, ClearMarginMeters, NavMesh.AllAreas)
                        || !IsClear(hit.position, threats, meters)
                        || !TryMeasurePath(hit.position, out float length)
                        || length >= bestLength)
                        continue;

                    best = hit.position;
                    bestLength = length;
                }
            }

            if (bestLength < float.PositiveInfinity)
                return best;

            Vector3 away = _unit.position - threats[0];
            away.y = 0f;
            return threats[0] + (away == Vector3.zero ? Vector3.forward : away.normalized) * radius;
        }

        private static bool IsClear(Vector3 point, IReadOnlyList<Vector3> threats, float meters)
        {
            for (int i = 0; i < threats.Count; i++)
            {
                Vector3 offset = point - threats[i];
                offset.y = 0f;
                if (offset.sqrMagnitude < meters * meters)
                    return false;
            }

            return true;
        }

        private bool TryMeasurePath(Vector3 to, out float length)
        {
            length = 0f;
            if (!NavMesh.SamplePosition(_unit.position, out NavMeshHit from, SnapMeters, NavMesh.AllAreas)
                || !NavMesh.CalculatePath(from.position, to, NavMesh.AllAreas, _path)
                || _path.status != NavMeshPathStatus.PathComplete)
                return false;

            Vector3[] corners = _path.corners;
            for (int i = 1; i < corners.Length; i++)
                length += Vector3.Distance(corners[i - 1], corners[i]);
            return true;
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
