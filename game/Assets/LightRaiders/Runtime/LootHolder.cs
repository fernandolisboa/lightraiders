using System;
using System.Collections.Generic;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using LightRaiders.Core;
using UnityEngine;

namespace LightRaiders
{
    /// <summary>
    /// Items that lie somewhere for any Raider of that Layer to take (#89). Put it on whatever holds them: what it
    /// holds, who sees it and how it is taken are decided here, and when it appears or goes away is up to the object.
    /// The server owns the contents; they replicate to whoever observes the object, so a holder needs Layer scoping.
    /// </summary>
    [RequireComponent(typeof(LayerMember))]
    public sealed class LootHolder : NetworkBehaviour
    {
        /// <summary>Planar distance from which a Raider can take.</summary>
        public const float Reach = 2f;
        private const float HeightTolerance = 2f;

        private static readonly List<LootHolder> _active = new List<LootHolder>();

        private readonly SyncList<ItemStack> _slots = new();

        /// <summary>Server only.</summary>
        private readonly LootPile _pile = new LootPile();
        private LayerMember _member;

        /// <summary>What it holds, on the server and every client in its Layer. Emptied slots stay in the list.</summary>
        public IReadOnlyList<ItemStack> Slots => _slots;

        public bool HasItems
        {
            get
            {
                for (int i = 0; i < _slots.Count; i++)
                {
                    if (!_slots[i].IsEmpty)
                        return true;
                }

                return false;
            }
        }

        /// <summary>Server: the last item was just taken.</summary>
        public event Action ServerEmptied;

        public override void OnStartNetwork()
        {
            _member = GetComponent<LayerMember>();
            if (!_active.Contains(this))
                _active.Add(this);
        }

        public override void OnStopNetwork() => _active.Remove(this);

        public override void OnStartServer() => Publish();

        /// <summary>Server: adds a stack, before or after this is spawned.</summary>
        public void ServerAdd(ItemStack stack)
        {
            _pile.Add(stack);
            if (IsServerInitialized)
                Publish();
        }

        /// <summary>Server: moves what fits of one stack into the inventory of a Raider in reach.</summary>
        internal Refusal ServerTake(NetworkBehaviour raider, Inventory inventory, int slot, ItemId item)
        {
            // Also false on a prefab, which a client could name instead of a spawned object.
            if (!IsServerInitialized || !IsInReachOf(raider))
                return Refusal.OutOfReach;

            Refusal refusal = _pile.TakeInto(inventory, slot, item);
            if (refusal != Refusal.None)
                return refusal;

            Publish();
            if (_pile.IsEmpty)
                ServerEmptied?.Invoke();
            return Refusal.None;
        }

        /// <summary>The nearest one a Raider can take from, among those that <paramref name="match"/>; null without any.</summary>
        public static LootHolder FindInReach(NetworkBehaviour raider, Predicate<LootHolder> match)
        {
            LootHolder best = null;
            float bestDistance = float.PositiveInfinity;
            foreach (LootHolder holder in _active)
            {
                if (holder == null || holder.NetworkManager != raider.NetworkManager || !holder.IsInReachOf(raider) || !match(holder))
                    continue;

                float distance = holder.OffsetTo(raider).sqrMagnitude;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = holder;
                }
            }

            return best;
        }

        private bool IsInReachOf(NetworkBehaviour raider)
        {
            if (raider.GetComponent<LayerMember>().LayerId != _member.LayerId)
                return false;

            Vector3 offset = OffsetTo(raider);
            return Mathf.Abs(offset.y) <= HeightTolerance && new Vector2(offset.x, offset.z).sqrMagnitude <= Reach * Reach;
        }

        private Vector3 OffsetTo(NetworkBehaviour raider) => raider.transform.position - transform.position;

        private void Publish() => SlotReplication.Mirror(_slots, _pile.Slots);
    }
}
