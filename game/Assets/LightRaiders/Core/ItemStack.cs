using System;

namespace LightRaiders.Core
{
    /// <summary>What one slot holds. The default is an empty slot.</summary>
    public readonly struct ItemStack : IEquatable<ItemStack>
    {
        public ItemStack(ItemId id, int count = 1, int rounds = 0, bool isFree = false)
        {
            Id = id;
            Count = count;
            Rounds = rounds;
            IsFree = isFree;
        }

        public ItemId Id { get; }

        public int Count { get; }

        /// <summary>The rounds in a gun's magazine.</summary>
        public int Rounds { get; }

        /// <summary>Part of the free kit, which is worth nothing and never stacks with items that are not.</summary>
        public bool IsFree { get; }

        public bool IsEmpty => Equals(default);

        /// <summary>The same stack with another count; empty for a count of 0 or less.</summary>
        public ItemStack WithCount(int count) => count > 0 ? new ItemStack(Id, count, Rounds, IsFree) : default;

        /// <summary>The same gun with other rounds in its magazine.</summary>
        public ItemStack WithRounds(int rounds) => new ItemStack(Id, Count, rounds, IsFree);

        public bool Equals(ItemStack other) => Id == other.Id && Count == other.Count && Rounds == other.Rounds && IsFree == other.IsFree;

        public override bool Equals(object obj) => obj is ItemStack other && Equals(other);

        public override int GetHashCode() => (Id, Count, Rounds, IsFree).GetHashCode();

        public override string ToString() => $"{Count} x {Id}, {Rounds} rounds{(IsFree ? ", free" : "")}";

        public static bool operator ==(ItemStack left, ItemStack right) => left.Equals(right);

        public static bool operator !=(ItemStack left, ItemStack right) => !left.Equals(right);
    }
}
