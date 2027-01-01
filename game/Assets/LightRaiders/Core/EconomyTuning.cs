using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace LightRaiders.Core
{
    /// <summary>What the Trader hands over for one purchase, and its price in Lumens.</summary>
    public readonly struct TraderOffer
    {
        internal TraderOffer(ItemStack lot, int price)
        {
            Lot = lot;
            Price = price;
        }

        public ItemStack Lot { get; }

        public int Price { get; }
    }

    /// <summary>
    /// The recipes, yields and prices of the Phase 4 PRD (#82). First guesses, to be tuned in the playtest. What the
    /// Trader pays for an item is <see cref="ItemDefinition.Value"/>.
    /// </summary>
    public static class EconomyTuning
    {
        private static readonly ItemStack[] Nothing = Array.Empty<ItemStack>();

        /// <summary>What the Workbench needs to make one of an item.</summary>
        public static IReadOnlyDictionary<ItemId, IReadOnlyList<ItemStack>> Recipes { get; } = ReadOnly(
            new Dictionary<ItemId, IReadOnlyList<ItemStack>>
            {
                [ItemId.Smg] = Of((ItemId.Scrap, 8), (ItemId.Fabric, 2), (ItemId.Electronics, 2)),
                [ItemId.Shotgun] = Of((ItemId.Scrap, 10), (ItemId.Fabric, 2), (ItemId.Alloy, 1)),
                [ItemId.AssaultRifle] = Of((ItemId.Scrap, 10), (ItemId.Electronics, 3), (ItemId.Alloy, 3)),
                [ItemId.MarksmanRifle] = Of((ItemId.Scrap, 8), (ItemId.Electronics, 4), (ItemId.Alloy, 4)),
                [ItemId.BoltCaster] = Of(
                    (ItemId.Alloy, 5), (ItemId.Electronics, 6), (ItemId.ChoristerRemnant, 4), (ItemId.PowerRemnant, 3),
                    (ItemId.HeraldRemnant, 1)),
                [ItemId.BeamProjector] = Of(
                    (ItemId.Alloy, 6), (ItemId.Electronics, 8), (ItemId.PowerRemnant, 3), (ItemId.HeraldRemnant, 2),
                    (ItemId.DominionRemnant, 2)),
                [ItemId.ShieldTier2] = Of((ItemId.Scrap, 6), (ItemId.Electronics, 3), (ItemId.Chemicals, 2)),
                [ItemId.ShieldTier3] = Of((ItemId.Electronics, 6), (ItemId.Chemicals, 4), (ItemId.Alloy, 4)),
                [ItemId.BackpackTier2] = Of((ItemId.Fabric, 10), (ItemId.Scrap, 4)),
                [ItemId.BackpackTier3] = Of((ItemId.Fabric, 16), (ItemId.Scrap, 8), (ItemId.Alloy, 2)),
                [ItemId.Medkit] = Of((ItemId.Fabric, 3), (ItemId.Chemicals, 4)),
                [ItemId.HatchKey] = Of((ItemId.Alloy, 5), (ItemId.Electronics, 8))
            });

        /* What the Trader sells yields no Electronics or Alloy, so that Lumens cannot buy the way up. */
        private static readonly Dictionary<ItemId, IReadOnlyList<ItemStack>> RecycleYields =
            new Dictionary<ItemId, IReadOnlyList<ItemStack>>
            {
                [ItemId.Pistol] = Of((ItemId.Scrap, 2)),
                [ItemId.Smg] = Of((ItemId.Scrap, 4), (ItemId.Fabric, 1), (ItemId.Electronics, 1)),
                [ItemId.Shotgun] = Of((ItemId.Scrap, 5), (ItemId.Fabric, 1)),
                [ItemId.AssaultRifle] = Of((ItemId.Scrap, 5), (ItemId.Electronics, 1), (ItemId.Alloy, 1)),
                [ItemId.MarksmanRifle] = Of((ItemId.Scrap, 4), (ItemId.Electronics, 2), (ItemId.Alloy, 2)),
                [ItemId.BoltCaster] = Of((ItemId.Alloy, 2), (ItemId.Electronics, 3)),
                [ItemId.BeamProjector] = Of((ItemId.Alloy, 3), (ItemId.Electronics, 4)),

                [ItemId.ShieldTier1] = Of((ItemId.Scrap, 2), (ItemId.Chemicals, 1)),
                [ItemId.ShieldTier2] = Of((ItemId.Scrap, 3), (ItemId.Electronics, 1), (ItemId.Chemicals, 1)),
                [ItemId.ShieldTier3] = Of((ItemId.Electronics, 3), (ItemId.Chemicals, 2), (ItemId.Alloy, 2)),
                [ItemId.BackpackTier1] = Of((ItemId.Fabric, 3)),
                [ItemId.BackpackTier2] = Of((ItemId.Fabric, 5), (ItemId.Scrap, 2)),
                [ItemId.BackpackTier3] = Of((ItemId.Fabric, 8), (ItemId.Scrap, 4), (ItemId.Alloy, 1)),

                [ItemId.ShieldCell] = Of((ItemId.Chemicals, 1)),
                [ItemId.Bandage] = Of((ItemId.Fabric, 1)),
                [ItemId.Medkit] = Of((ItemId.Fabric, 1), (ItemId.Chemicals, 2)),
                [ItemId.HatchKey] = Of((ItemId.Alloy, 2), (ItemId.Electronics, 4)),

                [ItemId.Wristwatch] = Of((ItemId.Electronics, 2)),
                [ItemId.Camera] = Of((ItemId.Electronics, 3), (ItemId.Scrap, 2)),
                [ItemId.MusicBox] = Of((ItemId.Alloy, 2), (ItemId.Scrap, 3)),
                [ItemId.GoldRing] = Of((ItemId.Alloy, 4)),

                [ItemId.ChoristerRemnant] = Of((ItemId.Chemicals, 1)),
                [ItemId.PowerRemnant] = Of((ItemId.Chemicals, 2)),
                [ItemId.HeraldRemnant] = Of((ItemId.Chemicals, 3)),
                [ItemId.DominionRemnant] = Of((ItemId.Alloy, 2)),
                [ItemId.ThroneRemnant] = Of((ItemId.Alloy, 5)),

                [ItemId.WaygateRelic] = Of((ItemId.Alloy, 2), (ItemId.Electronics, 3)),
                [ItemId.SilenceRelic] = Of((ItemId.Alloy, 2), (ItemId.Electronics, 3))
            };

        /// <summary>The basics, and nothing else.</summary>
        public static IReadOnlyDictionary<ItemId, TraderOffer> Offers { get; } = ReadOnly(
            new Dictionary<ItemId, TraderOffer>
            {
                [ItemId.Pistol] = Offer(ItemId.Pistol, 100),
                [ItemId.ShieldTier1] = Offer(ItemId.ShieldTier1, 80),
                [ItemId.BackpackTier1] = Offer(ItemId.BackpackTier1, 120),
                [ItemId.Bandage] = Offer(ItemId.Bandage, 15),
                [ItemId.ShieldCell] = Offer(ItemId.ShieldCell, 25),
                [ItemId.LightAmmo] = Offer(ItemId.LightAmmo, 20, count: 24),
                [ItemId.HeavyAmmo] = Offer(ItemId.HeavyAmmo, 30, count: 16)
            });

        /// <summary>
        /// The Materials that recycling one of an item gives. Empty for Materials and ammo: recycling them only throws
        /// them away, which is how an overfull Stash can always be cleared.
        /// </summary>
        public static IReadOnlyList<ItemStack> Yields(ItemId item) =>
            RecycleYields.TryGetValue(item, out IReadOnlyList<ItemStack> yields) ? yields : Nothing;

        /// <summary>One newly made or bought item or lot. A gun comes loaded, like a found one.</summary>
        internal static ItemStack New(ItemId item, int count = 1) => new ItemStack(item, count, ItemCatalog.Get(item).Magazine);

        private static TraderOffer Offer(ItemId item, int price, int count = 1) => new TraderOffer(New(item, count), price);

        private static IReadOnlyList<ItemStack> Of(params (ItemId Item, int Count)[] stacks) =>
            Array.AsReadOnly(Array.ConvertAll(stacks, stack => new ItemStack(stack.Item, stack.Count)));

        private static IReadOnlyDictionary<ItemId, T> ReadOnly<T>(Dictionary<ItemId, T> dictionary) =>
            new ReadOnlyDictionary<ItemId, T>(dictionary);
    }
}
