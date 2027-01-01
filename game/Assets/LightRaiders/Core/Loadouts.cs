using System;
using System.Collections.Generic;

namespace LightRaiders.Core
{
    /// <summary>What a Raider starts a raid with, as the slots of an <see cref="Inventory"/>.</summary>
    public static class Loadouts
    {
        private const int FreeRounds = 36;

        /// <summary>The kit that is always available: a Pistol with 36 rounds in all, a Shield and a Shield Cell.</summary>
        public static IReadOnlyList<ItemStack> FreeKit { get; } = Array.AsReadOnly(CreateFreeKit());

        /// <summary>
        /// Until the Fold (#92) lets a player choose: the free kit, an SMG, 3 Shield Cells, 2 Bandages and a Hatch Key.
        /// </summary>
        public static IReadOnlyList<ItemStack> Test { get; } = Array.AsReadOnly(CreateTest());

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

        private static ItemStack[] CreateTest()
        {
            ItemStack[] slots = CreateFreeKit();
            // It shares the Pistol's ammo, which leaves the carried slots alone.
            slots[InventorySlots.FirstWeapon + 1] = new ItemStack(ItemId.Smg, rounds: ItemCatalog.Get(ItemId.Smg).Magazine);
            slots[InventorySlots.FirstCarried + 2] = new ItemStack(ItemId.ShieldCell, 3);
            // In the Safe Pocket, to leave room for what the raid offers.
            slots[InventorySlots.FirstSafePocket] = new ItemStack(ItemId.Bandage, 2);
            slots[InventorySlots.FirstSafePocket + 1] = new ItemStack(ItemId.HatchKey);
            return slots;
        }
    }
}
