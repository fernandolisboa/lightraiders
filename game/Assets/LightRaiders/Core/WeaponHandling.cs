using System.Collections.Generic;

namespace LightRaiders.Core
{
    /// <summary>
    /// What a Raider does with the two guns it wears: which one is in hand, when it may fire, and its reload. It reads
    /// the slots of an <see cref="Inventory"/> and never changes them: the caller calls
    /// <see cref="Inventory.TrySpendShot"/> for a shot, and <see cref="Inventory.Reload"/> when a reload is done. So a
    /// reload that is cancelled costs nothing.
    /// </summary>
    public sealed class WeaponHandling
    {
        private readonly int _ticksPerSecond;
        /* Not a whole tick: 7 shots a second are 4.29 ticks apart, and rounding each wait up would make them 6. One
         * wait for both guns, so that swapping never fires faster than either. */
        private double _nextShotTick;
        /* The gun as it was when its reload began. Any change to that slot ends the reload. */
        private ItemStack _reloading;

        public WeaponHandling(int ticksPerSecond) => _ticksPerSecond = ticksPerSecond;

        /// <summary>The weapon slot in hand. After <see cref="Advance"/> it is empty only if the other is too.</summary>
        public int Slot { get; private set; } = InventorySlots.FirstWeapon;

        public bool IsReloading => !_reloading.IsEmpty;

        public uint ReloadStartTick { get; private set; }

        public uint ReloadEndTick { get; private set; }

        /// <summary>Takes the other gun in hand, if there is one. Ends a reload.</summary>
        public void Swap(IReadOnlyList<ItemStack> slots)
        {
            int other = InventorySlots.FirstWeapon + (Slot - InventorySlots.FirstWeapon + 1) % InventorySlots.WeaponCount;
            if (slots[other].IsEmpty)
                return;

            Slot = other;
            CancelReload();
        }

        /// <summary>Does nothing with a full magazine, without ammo for this gun, or during a reload.</summary>
        public void BeginReload(IReadOnlyList<ItemStack> slots, uint tick)
        {
            ItemStack gun = slots[Slot];
            if ((IsReloading && gun == _reloading)
                || !WeaponCatalog.TryGet(gun.Id, out WeaponDefinition weapon)
                || gun.Rounds >= ItemCatalog.Get(gun.Id).Magazine
                || Inventory.CountOf(slots, weapon.Ammo) == 0)
                return;

            _reloading = gun;
            ReloadStartTick = tick;
            ReloadEndTick = tick + weapon.ReloadTicks(_ticksPerSecond);
        }

        public void CancelReload() => _reloading = default;

        /// <summary>
        /// Once a tick, after the inventory has changed. Returns whether a reload of the gun in hand is done now.
        /// </summary>
        public bool Advance(IReadOnlyList<ItemStack> slots, uint tick)
        {
            if (IsReloading && slots[Slot] != _reloading)
                CancelReload();
            if (slots[Slot].IsEmpty)
                Swap(slots);
            if (!IsReloading || tick < ReloadEndTick)
                return false;

            CancelReload();
            return true;
        }

        /// <summary>
        /// Whether the gun in hand fires in this tick of a held trigger. The caller then spends the shot from
        /// <see cref="Slot"/>.
        /// </summary>
        public bool TryFire(IReadOnlyList<ItemStack> slots, uint tick, out WeaponDefinition weapon)
        {
            ItemStack gun = slots[Slot];
            if (!WeaponCatalog.TryGet(gun.Id, out weapon) || IsReloading || tick < _nextShotTick)
                return false;
            if (weapon.Overheats ? weapon.IsOverheated(gun.Heat, tick, _ticksPerSecond) : gun.Rounds == 0)
                return false;

            // A shot less than a tick late keeps the rhythm of the one before it.
            double start = tick - _nextShotTick < 1 ? _nextShotTick : tick;
            _nextShotTick = start + _ticksPerSecond / weapon.ShotsPerSecond;
            return true;
        }
    }
}
