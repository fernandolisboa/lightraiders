namespace LightRaiders.Core
{
    /// <summary>CONTEXT.md "Loot families".</summary>
    public enum LootFamily
    {
        Materials,
        Valuables,
        Equipment,
        Consumables,
        ChoirRemnants,
        Relics
    }

    /// <summary>The kind of worn slot an item goes in, if any.</summary>
    public enum WornKind
    {
        None,
        Weapon,
        Shield,
        Backpack,
        Relic
    }

    public sealed class ItemDefinition
    {
        internal ItemDefinition(
            ItemId id, LootFamily family, int stackSize = 1, int value = 0, WornKind worn = WornKind.None, int magazine = 0,
            int carriedSlots = 0)
        {
            Id = id;
            Family = family;
            StackSize = stackSize;
            Value = value;
            Worn = worn;
            Magazine = magazine;
            CarriedSlots = carriedSlots;
        }

        public ItemId Id { get; }

        public LootFamily Family { get; }

        /// <summary>How many fit in one slot.</summary>
        public int StackSize { get; }

        /// <summary>In Lumens.</summary>
        public int Value { get; }

        public WornKind Worn { get; }

        /// <summary>The rounds a gun holds; 0 for what is not a gun and for a gun that overheats instead.</summary>
        public int Magazine { get; }

        /// <summary>For a backpack, the carried slots a Raider has in total while wearing it; 0 otherwise.</summary>
        public int CarriedSlots { get; }
    }
}
