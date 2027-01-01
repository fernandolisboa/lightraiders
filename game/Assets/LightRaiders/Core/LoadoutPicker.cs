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
