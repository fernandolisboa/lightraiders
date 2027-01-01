using System;
using System.Collections.Generic;
using System.Linq;

namespace LightRaiders.Core
{
    /// <summary>
    /// CONTEXT.md "Stash". Items stack by themselves, with at most one partial stack of each. Items of the free kit
    /// never enter it.
    /// </summary>
    public sealed class Stash
    {
        public const int Capacity = 80;

        private readonly List<ItemStack> _slots = new List<ItemStack>();

        public Stash() => Slots = _slots.AsReadOnly();

        /// <summary>A live view of the slots in use, none of them empty. There can be more than <see cref="Capacity"/>.</summary>
        public IReadOnlyList<ItemStack> Slots { get; }

        /// <summary>Whether the player has to recycle or sell before the next raid.</summary>
        public bool IsOverCapacity => _slots.Count > Capacity;

        public int CountOf(ItemId id) => _slots.Where(stack => stack.Id == id).Sum(stack => stack.Count);

        /// <summary>Always accepts, even beyond <see cref="Capacity"/>, so that no loot is ever destroyed.</summary>
        public void Add(ItemStack stack)
        {
            if (!StackRules.IsValid(stack))
                throw new ArgumentException($"Not an item: {stack}", nameof(stack));
            if (stack.IsFree)
                throw new ArgumentException($"The free kit does not enter the Stash: {stack}", nameof(stack));

            ItemStack left = StackRules.Fill(_slots, 0, _slots.Count, stack);
            int stackSize = ItemCatalog.Get(stack.Id).StackSize;
            while (!left.IsEmpty)
            {
                _slots.Add(left.WithCount(Math.Min(stackSize, left.Count)));
                left = left.WithCount(left.Count - stackSize);
            }
        }

        /// <summary>
        /// Removes all of these or nothing. A count may span several slots; a gun must have exactly the rounds asked
        /// for.
        /// </summary>
        public bool TryTake(params ItemStack[] stacks)
        {
            var after = new List<ItemStack>(_slots);
            foreach (ItemStack stack in stacks)
            {
                if (!StackRules.IsValid(stack) || !Remove(after, stack))
                    return false;
            }

            _slots.Clear();
            _slots.AddRange(after);
            return true;
        }

        /// <summary>
        /// Takes some stacks and adds others as one change, or changes nothing. With <paramref name="mustFit"/>, the
        /// change never leaves more slots in use than <see cref="Capacity"/>, or than were already in use.
        /// </summary>
        internal StationRefusal Exchange(IReadOnlyList<ItemStack> taken, IReadOnlyList<ItemStack> added, bool mustFit)
        {
            var after = new Stash();
            after._slots.AddRange(_slots);
            if (!after.TryTake(taken.ToArray()))
                return StationRefusal.NotInStash;
            foreach (ItemStack stack in added)
                after.Add(stack);
            if (mustFit && after._slots.Count > Math.Max(_slots.Count, Capacity))
                return StationRefusal.NoRoom;

            _slots.Clear();
            _slots.AddRange(after._slots);
            return StationRefusal.None;
        }

        /// <summary>From the last slot back, where the partial stack is.</summary>
        private static bool Remove(List<ItemStack> slots, ItemStack wanted)
        {
            int missing = wanted.Count;
            for (int i = slots.Count - 1; i >= 0 && missing > 0; i--)
            {
                ItemStack slot = slots[i];
                if (slot.WithCount(1) != wanted.WithCount(1))
                    continue;

                int removed = Math.Min(slot.Count, missing);
                missing -= removed;
                if (removed == slot.Count)
                    slots.RemoveAt(i);
                else
                    slots[i] = slot.WithCount(slot.Count - removed);
            }

            return missing == 0;
        }
    }
}
