using FishNet.Object;
using FishNet.Object.Synchronizing;
using LightRaiders.Core;
using UnityEngine;

namespace LightRaiders
{
    /// <summary>
    /// A Raider using a Shield Cell (#53) or a healing item (#87) on itself. One press starts one use, one use runs at
    /// a time, and the item is consumed only on completion. The Raider can walk but not fire. Damage does not cancel
    /// it; death and extraction despawn the Raider and so end it unconsumed.
    /// Nothing here is predicted: RaiderMovement forwards the intent on the server
    /// branch only, so a client's replays can never start a use.
    /// </summary>
    [RequireComponent(typeof(Health), typeof(RaiderInventory))]
    public sealed class RaiderItemUse : NetworkBehaviour
    {
        /// <summary>None while no use is running. What a Raider carries is for its owner alone, and so is this.</summary>
        private readonly SyncVar<ItemId> _item = new(new SyncTypeSettings(ReadPermission.OwnerOnly));
        private readonly SyncVar<uint> _startTick = new(new SyncTypeSettings(ReadPermission.OwnerOnly));
        private readonly SyncVar<uint> _endTick = new(new SyncTypeSettings(ReadPermission.OwnerOnly));

        private Health _health;
        private RaiderInventory _inventory;
        /* A held control starts at most one use; it must be released first. */
        private bool _shieldCellLatched;
        private bool _healLatched;

        /// <summary>The item in use, on the server and the owner; None otherwise.</summary>
        public ItemId Item => _item.Value;
        public bool IsUsing => Item != ItemId.None;

        /// <summary>0..1 by this peer's view of the server tick; 0 when idle.</summary>
        public float Progress => IsUsing && base.TimeManager != null
            ? TickProgress.Of(base.TimeManager.Tick, _startTick.Value, _endTick.Value)
            : 0f;

        /* PostTick, as in Hatch: every hit of the final tick lands first, so a
         * lethal one consumes nothing and a survivable one is refilled over. */
        public override void OnStartServer()
        {
            _health = GetComponent<Health>();
            _inventory = GetComponent<RaiderInventory>();
            _item.Value = ItemId.None;
            _shieldCellLatched = false;
            _healLatched = false;
            base.TimeManager.OnPostTick += ServerTick;
        }

        public override void OnStopServer()
        {
            if (base.TimeManager != null)
                base.TimeManager.OnPostTick -= ServerTick;
        }

        /// <summary>Server: the level-state use controls for one tick of real input.</summary>
        internal void ServerHandleUseIntent(bool shieldCell, bool heal)
        {
            if (!IsServerInitialized)
                return;

            if (shieldCell && !_shieldCellLatched && _health.Shield < _health.MaxShield)
                ServerTryStart(ItemId.ShieldCell);
            if (heal && !_healLatched)
                ServerTryStart(HealingRules.Choose(_inventory.Slots, _health.MaxHealth - _health.CurrentHealth));

            _shieldCellLatched = shieldCell;
            _healLatched = heal;
        }

        private void ServerTryStart(ItemId item)
        {
            if (IsUsing || !_health.IsAlive || _inventory.CountOf(item) == 0)
                return;

            uint tick = base.TimeManager.Tick;
            _startTick.Value = tick;
            _endTick.Value = tick + ItemCatalog.Get(item).UseTicks(base.TimeManager.TickRate);
            _item.Value = item;
        }

        private void ServerTick()
        {
            // An extraction earlier in the same PostTick has already despawned this Raider.
            if (!IsServerInitialized || !IsUsing || base.TimeManager.Tick < _endTick.Value)
                return;

            ItemId item = _item.Value;
            _item.Value = ItemId.None;
            if (!_health.IsAlive || !_inventory.ServerTryUse(item))
                return;

            if (item == ItemId.ShieldCell)
                _health.ServerRefillShield();
            else
                _health.ServerHeal(ItemCatalog.Get(item).Heals);
        }
    }
}
