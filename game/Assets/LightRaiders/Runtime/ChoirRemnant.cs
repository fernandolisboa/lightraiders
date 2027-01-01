using System.Collections.Generic;
using FishNet.Object;
using LightRaiders.Core;
using UnityEngine;

namespace LightRaiders
{
    /// <summary>
    /// A Choir Remnant (#64) or a Relic (#95) that a corpse left on the ground, collected by walking over it. Server-simulated: it gathers the
    /// Raiders of its Layer with room for it, <see cref="RemnantRules"/> picks the collector, and it despawns for
    /// everyone. With nobody to take it, it stays.
    /// </summary>
    public sealed class ChoirRemnant : NetworkBehaviour
    {
        private readonly List<NetworkObject> _inLayer = new List<NetworkObject>();
        private readonly List<RaiderInventory> _raiders = new List<RaiderInventory>();
        private readonly List<float> _sqrDistances = new List<float>();

        private ItemStack _item;

        /// <summary>Server only.</summary>
        public ItemId Item => _item.Id;

        /// <summary>Server: which item this is. Call before it is spawned; without it nobody can collect it.</summary>
        public void ServerInit(ItemId item) => _item = new ItemStack(item);

        public override void OnStartServer() => base.TimeManager.OnPostTick += ServerTick;

        public override void OnStopServer()
        {
            if (base.TimeManager != null)
                base.TimeManager.OnPostTick -= ServerTick;
        }

        /* PostTick: every Raider has moved, and every hit of this tick has landed. */
        private void ServerTick()
        {
            if (!IsServerInitialized || _item.IsEmpty)
                return;

            GatherRaiders();
            int collector = RemnantRules.Collector(_sqrDistances);
            if (collector < 0)
                return;

            _raiders[collector].ServerAdd(_item);
            Despawn();
        }

        private void GatherRaiders()
        {
            _raiders.Clear();
            _sqrDistances.Clear();
            ChoirSenses.RaidersInLayerOf(this, _inLayer);
            foreach (NetworkObject owned in _inLayer)
            {
                if (!owned.TryGetComponent(out RaiderInventory raider) || !owned.GetComponent<Health>().IsAlive
                    || !raider.ServerHasRoomFor(_item))
                    continue;

                Vector3 offset = owned.transform.position - transform.position;
                offset.y = 0f;
                _raiders.Add(raider);
                _sqrDistances.Add(offset.sqrMagnitude);
            }
        }
    }
}
