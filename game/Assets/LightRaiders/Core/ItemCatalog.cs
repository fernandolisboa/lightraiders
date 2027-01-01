using System;
using System.Collections.Generic;
using System.Linq;

namespace LightRaiders.Core
{
    /// <summary>The items of the Phase 4 PRD (#82).</summary>
    public static class ItemCatalog
    {
        private static readonly ItemDefinition[] Definitions =
        {
            Material(ItemId.Scrap, 10),
            Material(ItemId.Fabric, 10),
            Material(ItemId.Chemicals, 10),
            Material(ItemId.Electronics, 10),
            Material(ItemId.Alloy, 5),

            Valuable(ItemId.Wristwatch, 40),
            Valuable(ItemId.Camera, 80),
            Valuable(ItemId.MusicBox, 150),
            Valuable(ItemId.GoldRing, 300),

            Weapon(ItemId.Pistol, magazine: 12),
            Weapon(ItemId.Smg, magazine: 30),
            Weapon(ItemId.Shotgun, magazine: 6),
            Weapon(ItemId.AssaultRifle, magazine: 30),
            Weapon(ItemId.MarksmanRifle, magazine: 8),
            Weapon(ItemId.BoltCaster, magazine: 0),
            Weapon(ItemId.BeamProjector, magazine: 0),

            Shield(ItemId.ShieldTier1, 50),
            Shield(ItemId.ShieldTier2, 75),
            Shield(ItemId.ShieldTier3, 100),

            Backpack(ItemId.BackpackTier1, 10),
            Backpack(ItemId.BackpackTier2, 14),
            Backpack(ItemId.BackpackTier3, InventorySlots.MaxCarried),

            Consumable(ItemId.ShieldCell, 4, useSeconds: 1.5),
            Consumable(ItemId.Bandage, 4, useSeconds: 3, heals: 30),
            Consumable(ItemId.Medkit, 2, useSeconds: 6, heals: 100),
            Consumable(ItemId.LightAmmo, 60),
            Consumable(ItemId.HeavyAmmo, 40),
            Consumable(ItemId.HatchKey, 1),

            Remnant(ItemId.ChoristerRemnant),
            Remnant(ItemId.PowerRemnant),
            Remnant(ItemId.HeraldRemnant),
            Remnant(ItemId.DominionRemnant),
            Remnant(ItemId.ThroneRemnant),

            Relic(ItemId.WaygateRelic),
            Relic(ItemId.SilenceRelic)
        };

        private static readonly Dictionary<ItemId, ItemDefinition> ById = Definitions.ToDictionary(item => item.Id);

        public static IReadOnlyList<ItemDefinition> All { get; } = Array.AsReadOnly(Definitions);

        /// <summary>A stack as it comes into the world, found, made or bought: a gun is loaded.</summary>
        internal static ItemStack NewStack(ItemId id, int count = 1) => new ItemStack(id, count, Get(id).Magazine);

        public static bool TryGet(ItemId id, out ItemDefinition definition) => ById.TryGetValue(id, out definition);

        public static ItemDefinition Get(ItemId id) =>
            TryGet(id, out ItemDefinition definition) ? definition : throw new ArgumentOutOfRangeException(nameof(id), id, null);

        private static ItemDefinition Material(ItemId id, int stackSize) => new ItemDefinition(id, LootFamily.Materials, stackSize);

        private static ItemDefinition Valuable(ItemId id, int value) => new ItemDefinition(id, LootFamily.Valuables, value: value);

        private static ItemDefinition Weapon(ItemId id, int magazine) =>
            new ItemDefinition(id, LootFamily.Equipment, worn: WornKind.Weapon, magazine: magazine);

        private static ItemDefinition Shield(ItemId id, int shieldPoints) =>
            new ItemDefinition(id, LootFamily.Equipment, worn: WornKind.Shield, shieldPoints: shieldPoints);

        private static ItemDefinition Backpack(ItemId id, int carriedSlots) =>
            new ItemDefinition(id, LootFamily.Equipment, worn: WornKind.Backpack, carriedSlots: carriedSlots);

        private static ItemDefinition Consumable(ItemId id, int stackSize, double useSeconds = 0, int heals = 0) =>
            new ItemDefinition(id, LootFamily.Consumables, stackSize, heals: heals, useSeconds: useSeconds);

        private static ItemDefinition Remnant(ItemId id) => new ItemDefinition(id, LootFamily.ChoirRemnants, stackSize: 5);

        private static ItemDefinition Relic(ItemId id) => new ItemDefinition(id, LootFamily.Relics, worn: WornKind.Relic);
    }
}
