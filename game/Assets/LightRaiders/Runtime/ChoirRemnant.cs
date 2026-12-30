using System.Collections.Generic;
using FishNet.Connection;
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
            int layer = LayerMember.ServerLayerOf(this);
            foreach (NetworkConnection connection in base.ServerManager.Clients.Values)
            {
                foreach (NetworkObject owned in connection.Objects)
                {
                    if (owned == null || !owned.TryGetComponent(out RaiderRemnants raider)
                        || LayerMember.ServerLayerOf(owned) != layer || !owned.GetComponent<Health>().IsAlive)
                        continue;

                    Vector3 offset = owned.transform.position - transform.position;
                    offset.y = 0f;
                    _raiders.Add(raider);
                    _sqrDistances.Add(offset.sqrMagnitude);
                }
            }
        }
    }
}
