using System;
using System.Collections.Generic;
using System.Linq;

namespace LightRaiders.Core
{
    /// <summary>
    /// What containers and corpses hold (#86). The caller passes the randomness: the same seed and the same calls in
    /// the same order give the same loot.
    /// </summary>
    public static class LootRules
    {
        /// <summary>The stacks in a container of a place. Never empty; draws of one item are merged, up to its stack size.</summary>
        public static IReadOnlyList<ItemStack> Container(LayerKind place, Random random)
        {
            LootTable table = LootTuning.Container(place);
            var slots = new ItemStack[table.Draws];

            for (int draw = 0; draw < table.Draws; draw++)
            {
                LootEntry entry = Pick(table, random.Next(100));
                int count = random.Next(entry.Min, entry.Max + 1);
                // A found gun is loaded. One slot per draw always fits, as no line gives more than a stack.
                var found = new ItemStack(entry.Item, count, ItemCatalog.Get(entry.Item).Magazine);
                StackRules.Fill(slots, 0, slots.Length, found);
            }

            return slots.Where(stack => !stack.IsEmpty).ToArray();
        }

        /// <summary>What a Choir corpse of a rank leaves: its Remnant and its Relic, each by chance.</summary>
        public static IReadOnlyList<ItemStack> Corpse(ChoirRank rank, Random random)
        {
            var loot = new List<ItemStack>(2);
            if (RemnantRules.Drops(rank, random))
                loot.Add(new ItemStack(Remnant(rank)));

            (ItemId relic, double chance) = LootTuning.Relic(rank);
            if (random.NextDouble() < chance)
                loot.Add(new ItemStack(relic));

            return loot;
        }

        /* The line whose slice of 0..99 holds the roll. */
        private static LootEntry Pick(LootTable table, int roll)
        {
            foreach (LootEntry entry in table.Entries)
            {
                roll -= entry.Percent;
                if (roll < 0)
                    return entry;
            }

            throw new InvalidOperationException("The percentages of a loot table add up to less than 100.");
        }

        public static ItemId Remnant(ChoirRank rank)
        {
            switch (rank)
            {
                case ChoirRank.Chorister: return ItemId.ChoristerRemnant;
                case ChoirRank.Power: return ItemId.PowerRemnant;
                case ChoirRank.Herald: return ItemId.HeraldRemnant;
                case ChoirRank.Dominion: return ItemId.DominionRemnant;
                case ChoirRank.Throne: return ItemId.ThroneRemnant;
                default: throw new ArgumentOutOfRangeException(nameof(rank), rank, null);
            }
        }
    }
}
