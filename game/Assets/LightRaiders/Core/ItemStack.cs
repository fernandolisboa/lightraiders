using System;

namespace LightRaiders.Core
{
    /// <summary>What one slot holds. The default is an empty slot.</summary>
    public readonly struct ItemStack : IEquatable<ItemStack>
    {
        public ItemStack(ItemId id, int count = 1, int rounds = 0, bool isFree = false, WeaponHeat heat = default)
        {
            Id = id;
            Count = count;
            Rounds = rounds;
            IsFree = isFree;
            Heat = heat;
        }

        public ItemId Id { get; }

        public int Count { get; }

        /// <summary>The rounds in a gun's magazine.</summary>
        public int Rounds { get; }

        /// <summary>Part of the free kit, which is worth nothing and never stacks with items that are not.</summary>
        public bool IsFree { get; }

        /// <summary>Of a gun that overheats; cold for anything else.</summary>
        public WeaponHeat Heat { get; }

        public bool IsEmpty => Equals(default);

        /// <summary>The same stack with another count; empty for a count of 0 or less.</summary>
        public ItemStack WithCount(int count) => count > 0 ? new ItemStack(Id, count, Rounds, IsFree, Heat) : default;

        /// <summary>The same gun with other rounds in its magazine.</summary>
        public ItemStack WithRounds(int rounds) => new ItemStack(Id, Count, rounds, IsFree, Heat);

        /// <summary>The same gun, hotter or colder.</summary>
        public ItemStack WithHeat(WeaponHeat heat) => new ItemStack(Id, Count, Rounds, IsFree, heat);

        public bool Equals(ItemStack other) =>
            Id == other.Id && Count == other.Count && Rounds == other.Rounds && IsFree == other.IsFree && Heat == other.Heat;

        public override bool Equals(object obj) => obj is ItemStack other && Equals(other);

        public override int GetHashCode() => (Id, Count, Rounds, IsFree, Heat).GetHashCode();

        public override string ToString() =>
            $"{Count} x {Id}, {Rounds} rounds{(IsFree ? ", free" : "")}{(Heat == default ? "" : $", heat {Heat.Level} at tick {Heat.ShotTick}")}";

        public static bool operator ==(ItemStack left, ItemStack right) => left.Equals(right);

        public static bool operator !=(ItemStack left, ItemStack right) => !left.Equals(right);
    }
}
