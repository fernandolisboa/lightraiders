using System.Collections.Generic;
using FishNet.Object;
using LightRaiders.Core;
using UnityEngine;

namespace LightRaiders
{
    /// <summary>
    /// A Choir Remnant on the ground (#64), collected by walking over it. Server-simulated: it gathers the
    /// Raiders of its Layer, <see cref="RemnantRules"/> picks the collector, and it despawns for everyone.
    /// </summary>
    public sealed class ChoirRemnant : NetworkBehaviour
    {
        private readonly List<NetworkObject> _inLayer = new List<NetworkObject>();
        private readonly List<RaiderRemnants> _raiders = new List<RaiderRemnants>();
        private readonly List<float> _sqrDistances = new List<float>();

        public override void OnStartServer() => base.TimeManager.OnPostTick += ServerTick;

        public override void OnStopServer()
        {
            if (base.TimeManager != null)
                base.TimeManager.OnPostTick -= ServerTick;
        }

        /* PostTick: every Raider has moved, and every hit of this tick has landed. */
        private void ServerTick()
        {
            if (!IsServerInitialized)
                return;

            GatherRaiders();
            int collector = RemnantRules.Collector(_sqrDistances);
            if (collector < 0)
                return;

            _raiders[collector].ServerAdd();
            Despawn();
        }

        private void GatherRaiders()
        {
            _raiders.Clear();
            _sqrDistances.Clear();
            ChoirSenses.RaidersInLayerOf(this, _inLayer);
            foreach (NetworkObject owned in _inLayer)
            {
                if (!owned.TryGetComponent(out RaiderRemnants raider) || !owned.GetComponent<Health>().IsAlive)
                    continue;

                Vector3 offset = owned.transform.position - transform.position;
                offset.y = 0f;
                _raiders.Add(raider);
                _sqrDistances.Add(offset.sqrMagnitude);
            }
        }
    }
}
