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
            int carriedSlots = 0, int shieldPoints = 0, int heals = 0, double useSeconds = 0)
        {
            Id = id;
            Family = family;
            StackSize = stackSize;
            Value = value;
            Worn = worn;
            Magazine = magazine;
            CarriedSlots = carriedSlots;
            ShieldPoints = shieldPoints;
            Heals = heals;
            UseSeconds = useSeconds;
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

        /// <summary>The size of the Shield a Raider has while wearing it; 0 for what is not a Shield.</summary>
        public int ShieldPoints { get; }

        /// <summary>The Health it gives back; 0 for what does not heal.</summary>
        public int Heals { get; }

        /// <summary>How long it takes to use; 0 for what is not used on oneself.</summary>
        public double UseSeconds { get; }

        public uint UseTicks(int ticksPerSecond) => Ticks.FromSeconds(UseSeconds, ticksPerSecond);
    }
}
