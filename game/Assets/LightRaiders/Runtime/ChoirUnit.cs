using System.Collections.Generic;
using FishNet.Object;
using LightRaiders.Core;
using UnityEngine;

namespace LightRaiders
{
    /// <summary>
    /// What every unit of the Choir shares: its rank, its orders (whom it hunts with, and the route it patrols), how
    /// it uses doors, and what happens when it dies. The server despawns it and, by rank, leaves a Choir Remnant
    /// where it fell.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public sealed class ChoirUnit : NetworkBehaviour
    {
        /// <summary>The room a unit needs on the far side of a door, so that it never lands inside a Raider.</summary>
        public const float BodyRadius = 0.5f;
        public const float BodyHeight = 2f;

        [SerializeField]
        private ChoirRank _rank;
        [SerializeField]
        private NetworkObject _remnantPrefab;

        private Health _health;
        private System.Random _random;

        private Patrol _patrol;
        private Vector3 _patrolOffset;
        private int _patrolLayer;
        private readonly WayBack<Door> _wayBack = new WayBack<Door>();
        private readonly List<Vector3> _refugeDoors = new List<Vector3>();

        public ChoirRank Rank => _rank;

        /// <summary>A unit that nobody assigned is a group of its own.</summary>
        public ChoirGroup Group { get; private set; } = new ChoirGroup();

        public void SetRank(ChoirRank rank) => _rank = rank;

        /// <summary>
        /// Call before the unit is spawned. The members of a group share <paramref name="patrol"/>, and
        /// <paramref name="patrolOffset"/> is this one's place in it. Without a patrol the unit stands still until
        /// it notices someone.
        /// </summary>
        public void ServerAssign(ChoirGroup group, Patrol patrol = null, Vector3 patrolOffset = default)
        {
            Group = group;
            _patrol = patrol;
            _patrolOffset = patrolOffset;
        }

        /// <summary>One tick of patrol. A unit that a hunt led out of its route's Layer goes back the way it came.</summary>
        public void PatrolStep(NavMeshWalker walker)
        {
            if (_patrol == null)
                return;

            if (LayerMember.ServerLayerOf(this) == _patrolLayer)
                _patrol.Step(walker, _patrolOffset);
            else if (_wayBack.TryPeek(out Door back))
                Follow(walker, back.transform.position);
        }

        /// <summary>One tick toward the door at <paramref name="doorPosition"/>, and through it once within reach.</summary>
        public void Follow(NavMeshWalker walker, Vector3 doorPosition)
        {
            Vector3 toDoor = doorPosition - transform.position;
            toDoor.y = 0f;
            Door door = toDoor.sqrMagnitude <= Door.UseRadius * Door.UseRadius ? Door.FindUsable(doorPosition) : null;
            if (door != null)
                TakeDoor(walker, door);
            else
                walker.StepToward(doorPosition);
        }

        /// <summary>One tick away from the doors of Raiders the unit may not follow.</summary>
        public void Retreat(NavMeshWalker walker, IReadOnlyList<PerceivedRaider> doors)
        {
            _refugeDoors.Clear();
            for (int i = 0; i < doors.Count; i++)
                _refugeDoors.Add(transform.position + new Vector3(doors[i].X, 0f, doors[i].Z));
            walker.StepAway(_refugeDoors, ChoirTuning.RefugeMeters);
        }

        private void TakeDoor(NavMeshWalker walker, Door door)
        {
            Door destination = door.Linked;
            // With every slot taken, the unit waits at the door.
            if (!destination.TryFindArrivalPosition(BodyRadius, BodyHeight, base.NetworkObject, out Vector3 arrival))
                return;

            transform.SetPositionAndRotation(arrival, Quaternion.LookRotation(destination.transform.forward, Vector3.up));
            walker.Forget();

            _wayBack.Took(door, destination, destination.LayerId == _patrolLayer);

            // After the move, so that whoever starts seeing the unit sees it where it arrived.
            base.NetworkManager.GetComponent<LayerService>().ServerMove(base.NetworkObject, destination.LayerId);
        }

        public override void OnStartServer()
        {
            _random = new System.Random(unchecked(base.ObjectId * 397 ^ (int)base.TimeManager.Tick));
            _health = GetComponent<Health>();
            _health.Died += OnDied;
            _patrolLayer = LayerMember.ServerLayerOf(this);
        }

        public override void OnStopServer()
        {
            if (_health != null)
                _health.Died -= OnDied;
            // Pooled instances are reused.
            _wayBack.Clear();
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
