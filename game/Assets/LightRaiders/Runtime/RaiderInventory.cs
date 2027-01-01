using System;
using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using LightRaiders.Core;
using UnityEngine;

namespace LightRaiders
{
    /// <summary>
    /// What a Raider carries (#87). The server holds the inventory and applies the core's rules to it; only the owner
    /// receives the slots, so on any other client they are empty. The worn Shield sets the size of the Raider's Shield.
    /// The owner changes it only by asking (#89): a request is applied whole, or refused and answered with the reason.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public sealed class RaiderInventory : NetworkBehaviour
    {
        private readonly SyncList<ItemStack> _slots = new(new SyncTypeSettings(ReadPermission.OwnerOnly));

        /// <summary>Server only.</summary>
        private Inventory _inventory;
        private IReadOnlyList<ItemStack> _loadout = Loadouts.FreeKit;
        private Health _health;

        /// <summary>Owner: whether the inventory screen is open. The Raider can't fire or turn meanwhile.</summary>
        public bool IsScreenOpen { get; internal set; }

        /// <summary>Owner: the server refused a request, and nothing changed.</summary>
        public event Action<Refusal> Refused;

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
            ServerLoad(_loadout);
            // A pooled Raider is used again.
            _loadout = Loadouts.FreeKit;
        }

        /// <summary>Server: what this Raider enters with, before it is spawned. Without it, the free kit.</summary>
        public void ServerInitLoadout(IReadOnlyList<ItemStack> slots) => _loadout = slots;

        /// <summary>Server: the inventory itself, for whoever settles this Raider's death. Changes don't replicate.</summary>
        internal Inventory ServerInventory => _inventory;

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

        /// <summary>Owner: puts one slot's item in another slot, trading places if something else is there.</summary>
        [ServerRpc]
        public void RequestMove(int from, int to) => Finish(_inventory.Place(from, to));

        /// <summary>Owner: wears an item.</summary>
        [ServerRpc]
        public void RequestEquip(int slot) => Finish(_inventory.Equip(slot));

        /// <summary>Owner: drops a stack, or one of it, into the bag in reach or a new one. What is free vanishes.</summary>
        [ServerRpc]
        public void RequestDrop(int slot, bool onlyOne)
        {
            Refusal refusal = _inventory.Drop(slot, onlyOne, out ItemStack dropped);
            if (!dropped.IsEmpty)
                PutDown(dropped);
            Finish(refusal);
        }

        /// <summary>Owner: takes what is in one slot of a <see cref="LootHolder"/>, where the owner saw this item.</summary>
        [ServerRpc]
        public void RequestTake(NetworkObject from, int slot, ItemId item)
        {
            // Whoever took the last item made the bag go away.
            Finish(from != null && from.TryGetComponent(out LootHolder holder)
                ? holder.ServerTake(this, _inventory, slot, item)
                : Refusal.AlreadyTaken);
        }

        private void PutDown(ItemStack dropped)
        {
            /* A host keeps a despawned bag until its own client has let go of it. What went in there would be lost. */
            LootHolder bag = LootHolder.FindInReach(this, holder => holder.IsServerInitialized && holder.TryGetComponent(out LootBag _));
            if (bag != null)
                bag.ServerAdd(dropped);
            else
                base.NetworkManager.GetComponent<RaiderRespawner>().DropLootBag(transform.position, LayerMember.ServerLayerOf(this), dropped);
        }

        private void Finish(Refusal refusal)
        {
            if (refusal == Refusal.None)
                Publish();
            else
                TargetRefuse(base.Owner, refusal);
        }

        [TargetRpc]
        private void TargetRefuse(NetworkConnection owner, Refusal refusal) => Refused?.Invoke(refusal);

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
            SlotReplication.Mirror(_slots, _inventory.Slots);

            ItemStack shield = _inventory.Slots[InventorySlots.Shield];
            _health.ServerSetMaxShield(shield.IsEmpty ? 0 : ItemCatalog.Get(shield.Id).ShieldPoints);
        }
    }
}
