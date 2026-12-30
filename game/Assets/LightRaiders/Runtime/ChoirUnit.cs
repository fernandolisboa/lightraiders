using System;
using FishNet.Object;
using LightRaiders.Core;
using UnityEngine;

namespace LightRaiders
{
    /// <summary>
    /// What every unit of the Choir shares: its rank, and what happens when it dies. The server despawns it
    /// and, by rank, leaves a Choir Remnant where it fell.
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

        public ChoirRank Rank => _rank;

        public void SetRank(ChoirRank rank) => _rank = rank;

        public override void OnStartServer()
        {
            _random = new System.Random(HashCode.Combine(base.ObjectId, base.TimeManager.Tick));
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
