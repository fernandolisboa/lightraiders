using System;
using System.Collections.Generic;

namespace LightRaiders.Core
{
    /// <summary>The rules of stacking, the same wherever items are held.</summary>
    public static class StackRules
    {
        /// <summary>Whether this is something that exists. It may still be more than one slot holds.</summary>
        public static bool IsValid(ItemStack stack) =>
            ItemCatalog.TryGet(stack.Id, out ItemDefinition item)
            && stack.Count > 0
            && stack.Rounds >= 0
            && stack.Rounds <= item.Magazine
            && (stack.Rounds == 0 || stack.Count == 1)
            && (stack.Heat == default || CanBeThisHot(stack));

        private static bool CanBeThisHot(ItemStack stack) =>
            WeaponCatalog.TryGet(stack.Id, out WeaponDefinition weapon)
            && weapon.Overheats
            && stack.Heat.Level > 0
            && stack.Heat.Level <= WeaponHeat.Full;

        /// <summary>Whether the two may share a slot, room permitting.</summary>
        public static bool Stacks(ItemStack a, ItemStack b) =>
            a.Id == b.Id && a.IsFree == b.IsFree && ItemCatalog.TryGet(a.Id, out ItemDefinition item) && item.StackSize > 1;

        /// <summary>How many of an item a range of slots can still take.</summary>
        internal static int Room(IReadOnlyList<ItemStack> slots, int first, int count, ItemStack added)
        {
            int stackSize = ItemCatalog.Get(added.Id).StackSize;
            int room = 0;
            for (int i = first; i < first + count; i++)
            {
                if (slots[i].IsEmpty)
                    room += stackSize;
                else if (Stacks(slots[i], added))
                    room += stackSize - slots[i].Count;
            }

            return room;
        }

        internal static bool FitsOneSlot(ItemStack stack) => stack.Count <= ItemCatalog.Get(stack.Id).StackSize;

        /// <summary>
        /// Puts a valid stack into a range of slots, existing stacks first and then empty slots. Returns what did not
        /// fit.
        /// </summary>
        internal static ItemStack Fill(IList<ItemStack> slots, int first, int count, ItemStack added)
        {
            int stackSize = ItemCatalog.Get(added.Id).StackSize;

            for (int i = first; i < first + count && !added.IsEmpty; i++)
            {
                if (!Stacks(slots[i], added))
                    continue;
                int moved = Math.Min(stackSize - slots[i].Count, added.Count);
                slots[i] = slots[i].WithCount(slots[i].Count + moved);
                added = added.WithCount(added.Count - moved);
            }

            for (int i = first; i < first + count && !added.IsEmpty; i++)
            {
                if (!slots[i].IsEmpty)
                    continue;
                slots[i] = added.WithCount(Math.Min(stackSize, added.Count));
                added = added.WithCount(added.Count - slots[i].Count);
            }

            return added;
        }

        /// <summary>Puts a whole valid stack into slots that have no limit, adding slots for what does not fit.</summary>
        internal static void FillOrGrow(List<ItemStack> slots, ItemStack added)
        {
            ItemStack left = Fill(slots, 0, slots.Count, added);
            while (!left.IsEmpty)
            {
                slots.Add(default);
                left = Fill(slots, slots.Count - 1, 1, left);
            }
        }
    }
}
