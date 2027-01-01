using System;
using System.Collections.Generic;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using LightRaiders.Core;
using UnityEngine;

namespace LightRaiders
{
    /// <summary>
    /// What a Raider carries (#87). The server holds the inventory and applies the core's rules to it; only the owner
    /// receives the slots, so on any other client they are empty. The worn Shield sets the size of the Raider's Shield.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public sealed class RaiderInventory : NetworkBehaviour
    {
        private readonly SyncList<ItemStack> _slots = new(new SyncTypeSettings(ReadPermission.OwnerOnly));

        /// <summary>Server only.</summary>
        private Inventory _inventory;
        private Health _health;

        /// <summary>The slots of <see cref="InventorySlots"/>, on the server and the owner.</summary>
        public IReadOnlyList<ItemStack> Slots => _slots;

        public int CountOf(ItemId id) => Inventory.CountOf(_slots, id);

        public int CountOf(LootFamily family) => Inventory.CountOf(_slots, family);

        /// <summary>The Relic being worn, or <see cref="ItemId.None"/>; on the server and the owner.</summary>
        public ItemId WornRelic => _slots.Count > InventorySlots.Relic ? _slots[InventorySlots.Relic].Id : ItemId.None;

        /// <summary>The same for any Raider object; None for one that carries nothing.</summary>
        public static ItemId WornRelicOf(Component raider) =>
            raider.TryGetComponent(out RaiderInventory inventory) ? inventory.WornRelic : ItemId.None;

        /* Health comes before this on the prefab, so its bars are already set up. */
        public override void OnStartServer()
        {
            _health = GetComponent<Health>();
            ServerLoad(Loadouts.Test);
        }

        /// <summary>Server: replaces everything carried and fills the Shield. The slots must keep every rule.</summary>
        public void ServerLoad(IReadOnlyList<ItemStack> slots)
        {
            if (!IsServerInitialized)
                return;
            if (!Inventory.TryRestore(slots, out Inventory loaded))
                throw new ArgumentException("These slots break an inventory rule.", nameof(slots));

            _inventory = loaded;
            Publish();
            _health.ServerRefillShield();
        }

        /// <summary>Server: whether the whole stack would fit.</summary>
        public bool ServerHasRoomFor(ItemStack stack) => IsServerInitialized && _inventory.HasRoomFor(stack);

        /// <summary>Server: picks a stack up. Returns what did not fit.</summary>
        public ItemStack ServerAdd(ItemStack stack)
        {
            if (!IsServerInitialized)
                return stack;

            ItemStack left = _inventory.Add(stack);
            Publish();
            return left;
        }

        /// <summary>Server: consumes one of an item, if any is held.</summary>
        public bool ServerTryUse(ItemId id)
        {
            if (!IsServerInitialized || !_inventory.TryUse(id))
                return false;

            Publish();
            return true;
        }

        /// <summary>Server: spends one round from the magazine of the gun in a slot, if it has any.</summary>
        public void ServerSpendRound(int slot)
        {
            if (IsServerInitialized && _inventory.TrySpendRound(slot))
                Publish();
        }

        /// <summary>Server: fills the magazine of the gun in a slot with carried ammo, as far as there is any.</summary>
        public void ServerReload(int slot)
        {
            if (IsServerInitialized && _inventory.Reload(slot) > 0)
                Publish();
        }

        private void Publish()
        {
            IReadOnlyList<ItemStack> slots = _inventory.Slots;
            for (int i = 0; i < slots.Count; i++)
            {
                if (i == _slots.Count)
                    _slots.Add(slots[i]);
                else if (_slots[i] != slots[i])
                    _slots[i] = slots[i];
            }

            ItemStack shield = slots[InventorySlots.Shield];
            _health.ServerSetMaxShield(shield.IsEmpty ? 0 : ItemCatalog.Get(shield.Id).ShieldPoints);
        }
    }
}
