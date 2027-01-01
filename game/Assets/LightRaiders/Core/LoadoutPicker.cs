using System;
using System.Collections.Generic;
using System.Linq;

namespace LightRaiders.Core
{
    /// <summary>
    /// A player choosing a loadout from a copy of their Stash. Nothing leaves the real one until the server accepts
    /// <see cref="Loadout"/>.
    /// </summary>
    public sealed class LoadoutPicker
    {
        private readonly Stash _stash = new Stash();
        private Inventory _loadout = new Inventory();

        public LoadoutPicker(IEnumerable<ItemStack> stash)
        {
            foreach (ItemStack stack in stash)
                _stash.Add(stack);
            Update();
        }

        /// <summary>
        /// A picker on a Stash that changed, with the same picks as far as it still holds them, each in its slot. What
        /// is carried in slots that only a lost backpack gave goes back to the Stash.
        /// </summary>
        public LoadoutPicker Keeping(IEnumerable<ItemStack> stash)
        {
            var next = new LoadoutPicker(stash);
            var slots = new ItemStack[InventorySlots.Count];
            // The backpack first, as it says how many carried slots there are.
            foreach (int slot in Enumerable.Range(0, slots.Length).OrderBy(slot => slot == InventorySlots.Backpack ? 0 : 1))
            {
                ItemStack wanted = Loadout[slot];
                int existing = InventorySlots.FirstCarried + Inventory.CarriedSlotsWith(slots[InventorySlots.Backpack]);
                if (wanted.IsEmpty || slot >= existing)
                    continue;

                ItemStack found = wanted.WithCount(Math.Min(wanted.Count, next._stash.CountOf(wanted.Id)));
                if (!found.IsEmpty && next._stash.TryTake(found))
                    slots[slot] = found;
            }

            if (!Inventory.TryRestore(slots, out next._loadout))
                return new LoadoutPicker(stash);
            next.Update();
            return next;
        }

        /// <summary>What is left in the Stash.</summary>
        public IReadOnlyList<ItemStack> Stash => _stash.Slots;

        /// <summary>What was picked, in the slots of <see cref="InventorySlots"/>.</summary>
        public IReadOnlyList<ItemStack> Loadout => _loadout.Slots;

        /// <summary>What the Raider will have: the loadout and the free kit.</summary>
        public IReadOnlyList<ItemStack> Entering { get; private set; }

        /// <summary>Picks a slot of the Stash, or as much of it as fits. What can be worn is worn, if that slot is free.</summary>
        public Refusal Pick(int stashSlot)
        {
            if (stashSlot < 0 || stashSlot >= _stash.Slots.Count)
                return Refusal.NoSuchSlot;

            ItemStack stack = _stash.Slots[stashSlot];
            ItemStack left = TryWear(stack) ? default : _loadout.Add(stack);
            if (left == stack)
                return Refusal.NoRoom;

            _stash.TryTake(stack.WithCount(stack.Count - left.Count));
            Update();
            return Refusal.None;
        }

        /// <summary>Returns a stack, or one of it, to the Stash.</summary>
        public Refusal PutBack(int slot, bool onlyOne)
        {
            Refusal refusal = onlyOne ? _loadout.Take(slot, 1, out ItemStack taken) : _loadout.TakeAll(slot, out taken);
            if (refusal == Refusal.None)
                _stash.Add(taken);
            Update();
            return refusal;
        }

        /// <summary>As in a raid: into an empty slot, onto a matching stack, or a trade.</summary>
        public Refusal Place(int from, int to)
        {
            Refusal refusal = _loadout.Place(from, to);
            Update();
            return refusal;
        }

        private bool TryWear(ItemStack stack)
        {
            WornKind worn = ItemCatalog.Get(stack.Id).Worn;
            if (worn == WornKind.None)
                return false;

            ItemStack[] slots = _loadout.Slots.ToArray();
            int free = Enumerable.Range(0, slots.Length)
                .Where(slot => InventorySlots.WornAt(slot) == worn && slots[slot].IsEmpty)
                .DefaultIfEmpty(-1)
                .First();
            if (free < 0)
                return false;

            slots[free] = stack;
            return Inventory.TryRestore(slots, out _loadout);
        }

        private void Update() => Entering = Loadouts.WithFreeKit(_loadout);
    }
}
