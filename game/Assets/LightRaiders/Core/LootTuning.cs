using System.Collections.Generic;

namespace LightRaiders.Core
{
    /// <summary>One line of a loot table: what a draw may give.</summary>
    public readonly struct LootEntry
    {
        public LootEntry(ItemId item, int percent, int min = 1, int max = 1)
        {
            Item = item;
            Percent = percent;
            Min = min;
            Max = max;
        }

        public ItemId Item { get; }

        /// <summary>The chance that one draw gives this item.</summary>
        public int Percent { get; }

        public int Min { get; }

        public int Max { get; }
    }

    /// <summary>What a container of one place holds: this many draws, each giving one line of the table.</summary>
    public sealed class LootTable
    {
        internal LootTable(int draws, params LootEntry[] entries)
        {
            Draws = draws;
            Entries = System.Array.AsReadOnly(entries);
        }

        public int Draws { get; }

        /// <summary>Their percentages add up to 100.</summary>
        public IReadOnlyList<LootEntry> Entries { get; }
    }

    /// <summary>The loot of the Phase 4 PRD (#82). First guesses, to be tuned in the playtest.</summary>
    public static class LootTuning
    {
        private static readonly LootTable Surface = new LootTable(
            2,
            new LootEntry(ItemId.Scrap, 30, 2, 5),
            new LootEntry(ItemId.Fabric, 20, 1, 3),
            new LootEntry(ItemId.Chemicals, 12, 1, 3),
            new LootEntry(ItemId.Electronics, 8, 1, 2),
            new LootEntry(ItemId.LightAmmo, 18, 12, 24),
            new LootEntry(ItemId.HeavyAmmo, 12, 8, 16));

        private static readonly LootTable SmallInterior = new LootTable(
            2,
            new LootEntry(ItemId.Scrap, 20, 2, 5),
            new LootEntry(ItemId.Fabric, 15, 1, 3),
            new LootEntry(ItemId.Chemicals, 10, 1, 3),
            new LootEntry(ItemId.Electronics, 8, 1, 2),
            new LootEntry(ItemId.LightAmmo, 12, 12, 24),
            new LootEntry(ItemId.HeavyAmmo, 8, 8, 16),
            new LootEntry(ItemId.Bandage, 12, 1, 2),
            new LootEntry(ItemId.ShieldCell, 9, 1, 2),
            new LootEntry(ItemId.Wristwatch, 6));

        private static readonly LootTable LargeInterior = new LootTable(
            3,
            new LootEntry(ItemId.Scrap, 6, 2, 5),
            new LootEntry(ItemId.Electronics, 10, 1, 3),
            new LootEntry(ItemId.Alloy, 3),
            new LootEntry(ItemId.LightAmmo, 8, 12, 24),
            new LootEntry(ItemId.HeavyAmmo, 8, 8, 16),
            new LootEntry(ItemId.Bandage, 5, 1, 2),
            new LootEntry(ItemId.ShieldCell, 6, 1, 2),
            new LootEntry(ItemId.Medkit, 3),
            new LootEntry(ItemId.HatchKey, 1),
            new LootEntry(ItemId.Wristwatch, 8),
            new LootEntry(ItemId.Camera, 10),
            new LootEntry(ItemId.MusicBox, 5),
            new LootEntry(ItemId.GoldRing, 1),
            new LootEntry(ItemId.Smg, 5),
            new LootEntry(ItemId.Shotgun, 5),
            new LootEntry(ItemId.AssaultRifle, 4),
            new LootEntry(ItemId.MarksmanRifle, 2),
            new LootEntry(ItemId.ShieldTier1, 3),
            new LootEntry(ItemId.ShieldTier2, 2),
            new LootEntry(ItemId.BackpackTier1, 3),
            new LootEntry(ItemId.BackpackTier2, 2));

        private static readonly LootTable Undercroft = new LootTable(
            3,
            new LootEntry(ItemId.Alloy, 24, 1, 2),
            new LootEntry(ItemId.Electronics, 14, 1, 3),
            new LootEntry(ItemId.Chemicals, 12, 1, 3),
            new LootEntry(ItemId.Scrap, 8, 2, 5),
            new LootEntry(ItemId.HeavyAmmo, 10, 8, 16),
            new LootEntry(ItemId.LightAmmo, 8, 12, 24),
            new LootEntry(ItemId.Medkit, 3),
            new LootEntry(ItemId.ShieldCell, 6, 1, 2),
            new LootEntry(ItemId.HatchKey, 3),
            new LootEntry(ItemId.GoldRing, 4),
            new LootEntry(ItemId.Camera, 5),
            new LootEntry(ItemId.MusicBox, 3));

        public static LootTable Container(LayerKind place)
        {
            switch (place)
            {
                case LayerKind.Surface: return Surface;
                case LayerKind.SmallInterior: return SmallInterior;
                case LayerKind.LargeInterior: return LargeInterior;
                case LayerKind.Undercroft: return Undercroft;
                default: throw new System.ArgumentOutOfRangeException(nameof(place), place, null);
            }
        }

        /// <summary>The Relic a corpse of this rank may leave, and the chance of it; None for a rank with no Relic.</summary>
        public static (ItemId Item, double Chance) Relic(ChoirRank rank)
        {
            switch (rank)
            {
                case ChoirRank.Chorister:
                case ChoirRank.Power:
                case ChoirRank.Herald: return (ItemId.None, 0);
                case ChoirRank.Dominion: return (ItemId.WaygateRelic, 0.1);
                case ChoirRank.Throne: return (ItemId.SilenceRelic, 1);
                default: throw new System.ArgumentOutOfRangeException(nameof(rank), rank, null);
            }
        }
    }
}
