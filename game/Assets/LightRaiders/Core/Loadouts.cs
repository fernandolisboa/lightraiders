using System;
using System.Collections.Generic;
using System.Linq;

namespace LightRaiders.Core
{
    /// <summary>What a Raider starts a raid with, as the slots of an <see cref="Inventory"/>.</summary>
    public static class Loadouts
    {
        private const int FreeRounds = 36;

        /// <summary>The kit that is always available: a Pistol with 36 rounds in all, a Shield and a Shield Cell.</summary>
        public static IReadOnlyList<ItemStack> FreeKit { get; } = Array.AsReadOnly(CreateFreeKit());

        /// <summary>
        /// A loadout as the Raider enters with it: the free kit fills in what the player does not bring. That is a
        /// Pistol and its ammo without a gun to hold, a Shield without one to wear, and a Shield Cell without any.
        /// What finds no free slot is left out.
        /// </summary>
        public static IReadOnlyList<ItemStack> WithFreeKit(Inventory brought)
        {
            ItemStack[] slots = brought.Slots.ToArray();
            var loose = new List<ItemStack>();
            if (slots[InventorySlots.FirstWeapon].IsEmpty && slots[InventorySlots.FirstWeapon + 1].IsEmpty)
            {
                slots[InventorySlots.FirstWeapon] = FreeKit[InventorySlots.FirstWeapon];
                loose.Add(FreeKit[InventorySlots.FirstCarried]);
            }

            if (slots[InventorySlots.Shield].IsEmpty)
                slots[InventorySlots.Shield] = FreeKit[InventorySlots.Shield];
            if (brought.CountOf(ItemId.ShieldCell) == 0)
                loose.Add(FreeKit[InventorySlots.FirstCarried + 1]);

            if (!Inventory.TryRestore(slots, out Inventory entering))
                throw new InvalidOperationException("The free kit broke a loadout that kept every rule.");
            foreach (ItemStack stack in loose)
                entering.Add(stack);
            return entering.Slots;
        }

        /// <summary>
        /// What a Raider comes back with after a death: the free kit, and the Safe Pocket they died with. A free item in
        /// there is left out, because the new kit replaces it.
        /// </summary>
        public static IReadOnlyList<ItemStack> AfterDeath(IReadOnlyList<ItemStack> slots)
        {
            ItemStack[] after = CreateFreeKit();
            for (int i = InventorySlots.FirstSafePocket; i < InventorySlots.FirstSafePocket + InventorySlots.SafePocketSize; i++)
            {
                if (!slots[i].IsFree)
                    after[i] = slots[i];
            }

            return after;
        }

        private static ItemStack[] CreateFreeKit()
        {
            int magazine = ItemCatalog.Get(ItemId.Pistol).Magazine;
            var slots = new ItemStack[InventorySlots.Count];
            slots[InventorySlots.FirstWeapon] = new ItemStack(ItemId.Pistol, rounds: magazine, isFree: true);
            slots[InventorySlots.Shield] = new ItemStack(ItemId.ShieldTier1, isFree: true);
            slots[InventorySlots.FirstCarried] = new ItemStack(ItemId.LightAmmo, FreeRounds - magazine, isFree: true);
            slots[InventorySlots.FirstCarried + 1] = new ItemStack(ItemId.ShieldCell, isFree: true);
            return slots;
        }
    }
}
