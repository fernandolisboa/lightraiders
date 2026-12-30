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

        private Patrol _patrol;
        private Vector3 _patrolOffset;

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

        public void PatrolStep(NavMeshWalker walker) => _patrol?.Step(walker, _patrolOffset);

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
