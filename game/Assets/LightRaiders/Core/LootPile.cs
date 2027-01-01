using System;
using System.Collections.Generic;

namespace LightRaiders.Core
{
    /// <summary>
    /// What lies in one place for anyone to take. A slot keeps its index for as long as it holds something, so taking
    /// one item never changes what a request for another one means.
    /// </summary>
    public sealed class LootPile
    {
        private readonly List<ItemStack> _slots = new List<ItemStack>();

        public LootPile() => Slots = _slots.AsReadOnly();

        /// <summary>A live view. Emptied slots stay until something is added to them.</summary>
        public IReadOnlyList<ItemStack> Slots { get; }

        public bool IsEmpty => _slots.TrueForAll(stack => stack.IsEmpty);

        /// <summary>
        /// Always takes the whole stack: a pile has no size. Nothing free may lie around, or every new free kit would
        /// add to what is there.
        /// </summary>
        public void Add(ItemStack stack)
        {
            if (!StackRules.IsValid(stack))
                throw new ArgumentException($"Not an item: {stack}", nameof(stack));
            if (stack.IsFree)
                throw new ArgumentException($"Free items vanish instead of lying around: {stack}", nameof(stack));

            StackRules.FillOrGrow(_slots, stack);
        }

        /// <summary>
        /// Moves a stack into the carried slots, as far as there is room. <paramref name="item"/> is what the taker saw
        /// in the slot: if that is gone, they don't get what has replaced it.
        /// </summary>
        public Refusal TakeInto(Inventory inventory, int slot, ItemId item)
        {
            if (slot < 0 || slot >= _slots.Count)
                return Refusal.NoSuchSlot;
            ItemStack stack = _slots[slot];
            if (stack.IsEmpty || stack.Id != item)
                return Refusal.AlreadyTaken;

            ItemStack left = inventory.Add(stack);
            if (left == stack)
                return Refusal.NoRoom;

            _slots[slot] = left;
            return Refusal.None;
        }
    }
}
