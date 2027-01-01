using System;
using System.Collections.Generic;

namespace LightRaiders.Core
{
    /// <summary>Why an inventory operation changed nothing.</summary>
    public enum Refusal
    {
        None,
        NoSuchSlot,
        EmptySlot,
        /// <summary>The source is the target, including an item that is already worn.</summary>
        SameSlot,
        BadCount,
        Occupied,
        StackFull,
        NotWearable,
        WrongSlot,
        SafePocketForbids,
        BackpackTooSmall,
        NoRoom,
        /// <summary>Somebody else was faster, or something else lies there now.</summary>
        AlreadyTaken,
        OutOfReach
    }

    /// <summary>
    /// What a Raider has on them, in the slots of <see cref="InventorySlots"/>. An operation applies or is refused and
    /// changes nothing; only <see cref="Add"/> and a merging <see cref="Move"/> may apply to part of a stack, leaving
    /// the rest where it was. Taking a backpack off can shift carried items, so read <see cref="Slots"/> again after
    /// an operation.
    /// </summary>
    public sealed class Inventory
    {
        private readonly ItemStack[] _slots = new ItemStack[InventorySlots.Count];

        public Inventory() => Slots = Array.AsReadOnly(_slots);

        /// <summary>A live view of every slot, including the carried ones beyond <see cref="CarriedSlots"/>.</summary>
        public IReadOnlyList<ItemStack> Slots { get; }

        public int CarriedSlots => CarriedSlotsWith(_slots[InventorySlots.Backpack]);

        /// <summary>How many are carried or in the Safe Pocket. What is worn does not count.</summary>
        public int CountOf(ItemId id) => CountOf(_slots, id);

        /// <summary>The same count over a copy of the slots, which may be empty.</summary>
        public static int CountOf(IReadOnlyList<ItemStack> slots, ItemId id)
        {
            int count = 0;
            for (int i = InventorySlots.FirstSafePocket; i < slots.Count; i++)
            {
                if (slots[i].Id == id)
                    count += slots[i].Count;
            }

            return count;
        }

        /// <summary>How many items of a family are carried or in the Safe Pocket, over a copy of the slots.</summary>
        public static int CountOf(IReadOnlyList<ItemStack> slots, LootFamily family)
        {
            int count = 0;
            for (int i = InventorySlots.FirstSafePocket; i < slots.Count; i++)
            {
                if (ItemCatalog.TryGet(slots[i].Id, out ItemDefinition item) && item.Family == family)
                    count += slots[i].Count;
            }

            return count;
        }

        /// <summary>Whether <see cref="Add"/> would take the whole stack.</summary>
        public bool HasRoomFor(ItemStack stack)
        {
            if (!StackRules.IsValid(stack))
                throw new ArgumentException($"Not an item: {stack}", nameof(stack));

            return StackRules.Room(_slots, InventorySlots.FirstCarried, CarriedSlots, stack) >= stack.Count;
        }

        /// <summary>Picks up into the carried slots, never wearing or pocketing. Returns what did not fit.</summary>
        public ItemStack Add(ItemStack stack)
        {
            if (!StackRules.IsValid(stack))
                throw new ArgumentException($"Not an item: {stack}", nameof(stack));

            return StackRules.Fill(_slots, InventorySlots.FirstCarried, CarriedSlots, stack);
        }

        /// <summary>Removes part or all of a stack, to be dropped or handed over.</summary>
        public Refusal Take(int slot, int count, out ItemStack taken)
        {
            taken = default;
            if (!Exists(slot))
                return Refusal.NoSuchSlot;
            ItemStack source = _slots[slot];
            if (source.IsEmpty)
                return Refusal.EmptySlot;
            if (count < 1 || count > source.Count)
                return Refusal.BadCount;

            Refusal refusal = Apply(slot, source.WithCount(source.Count - count));
            if (refusal == Refusal.None)
                taken = source.WithCount(count);
            return refusal;
        }

        /// <summary>Removes a whole stack, however many there are.</summary>
        public Refusal TakeAll(int slot, out ItemStack taken) => Take(slot, Exists(slot) ? _slots[slot].Count : 0, out taken);

        /// <summary>
        /// Removes a stack, or one of it, to lie on the ground. What is free vanishes instead, and leaves
        /// <paramref name="dropped"/> empty.
        /// </summary>
        public Refusal Drop(int slot, bool onlyOne, out ItemStack dropped)
        {
            Refusal refusal = onlyOne ? Take(slot, 1, out dropped) : TakeAll(slot, out dropped);
            if (dropped.IsFree)
                dropped = default;
            return refusal;
        }

        /// <summary>
        /// Consumes from the carried slots before the Safe Pocket, free stacks first. All or nothing, and never what
        /// can be worn.
        /// </summary>
        public bool TryUse(ItemId id, int count = 1)
        {
            if (count <= 0 || !ItemCatalog.TryGet(id, out ItemDefinition item) || item.Worn != WornKind.None || CountOf(id) < count)
                return false;

            Use(InventorySlots.FirstCarried, CarriedSlots, id, isFree: true, ref count);
            Use(InventorySlots.FirstCarried, CarriedSlots, id, isFree: false, ref count);
            Use(InventorySlots.FirstSafePocket, InventorySlots.SafePocketSize, id, isFree: true, ref count);
            Use(InventorySlots.FirstSafePocket, InventorySlots.SafePocketSize, id, isFree: false, ref count);
            return true;
        }

        /// <summary>Spends one round from the magazine of the gun in a slot, if it has any.</summary>
        public bool TrySpendRound(int slot)
        {
            if (!Exists(slot) || _slots[slot].Rounds == 0)
                return false;

            _slots[slot] = _slots[slot].WithRounds(_slots[slot].Rounds - 1);
            return true;
        }

        /// <summary>
        /// Fills the magazine of the gun in a slot with ammo from this inventory, as far as there is any. Returns how
        /// many rounds went in.
        /// </summary>
        public int Reload(int slot)
        {
            if (!Exists(slot) || !WeaponCatalog.TryGet(_slots[slot].Id, out WeaponDefinition weapon))
                return 0;

            ItemStack gun = _slots[slot];
            int rounds = Math.Min(ItemCatalog.Get(gun.Id).Magazine - gun.Rounds, CountOf(weapon.Ammo));
            if (!TryUse(weapon.Ammo, rounds))
                return 0;

            _slots[slot] = gun.WithRounds(gun.Rounds + rounds);
            return rounds;
        }

        /// <summary>Into an empty slot, or onto a matching stack as far as there is room.</summary>
        public Refusal Move(int from, int to)
        {
            Refusal refusal = CheckPair(from, to);
            if (refusal != Refusal.None)
                return refusal;

            ItemStack source = _slots[from];
            ItemStack target = _slots[to];
            if (target.IsEmpty)
                return Apply(from, default, to, source);
            if (!StackRules.Stacks(source, target))
                return Refusal.Occupied;

            int moved = Math.Min(ItemCatalog.Get(target.Id).StackSize - target.Count, source.Count);
            if (moved <= 0)
                return Refusal.StackFull;

            return Apply(from, source.WithCount(source.Count - moved), to, target.WithCount(target.Count + moved));
        }

        /// <summary>Puts an item where another may be: a <see cref="Move"/>, or a trade if the two don't stack.</summary>
        public Refusal Place(int from, int to)
        {
            Refusal refusal = Move(from, to);
            return refusal == Refusal.Occupied ? Swap(from, to) : refusal;
        }

        /// <summary>Part of a stack into an empty slot.</summary>
        public Refusal Split(int from, int to, int count)
        {
            Refusal refusal = CheckPair(from, to);
            if (refusal != Refusal.None)
                return refusal;

            ItemStack source = _slots[from];
            if (count < 1 || count >= source.Count)
                return Refusal.BadCount;
            if (!_slots[to].IsEmpty)
                return Refusal.Occupied;

            return Apply(from, source.WithCount(source.Count - count), to, source.WithCount(count));
        }

        /// <summary>Trades two stacks, never merging them.</summary>
        public Refusal Swap(int a, int b)
        {
            Refusal refusal = CheckPair(a, b);
            if (refusal != Refusal.None)
                return refusal;
            if (_slots[b].IsEmpty)
                return Refusal.EmptySlot;

            return Apply(a, _slots[b], b, _slots[a]);
        }

        /// <summary>
        /// Wears an item, trading places with what was there. A weapon takes the first empty weapon slot, or else the
        /// first one.
        /// </summary>
        public Refusal Equip(int from)
        {
            if (!Exists(from))
                return Refusal.NoSuchSlot;
            ItemStack source = _slots[from];
            if (source.IsEmpty)
                return Refusal.EmptySlot;
            if (InventorySlots.WornAt(from) != WornKind.None)
                return Refusal.SameSlot;

            int to;
            switch (ItemCatalog.Get(source.Id).Worn)
            {
                case WornKind.Weapon:
                    int empty = Array.FindIndex(_slots, InventorySlots.FirstWeapon, InventorySlots.WeaponCount, stack => stack.IsEmpty);
                    to = empty < 0 ? InventorySlots.FirstWeapon : empty;
                    break;
                case WornKind.Shield:
                    to = InventorySlots.Shield;
                    break;
                case WornKind.Backpack:
                    to = InventorySlots.Backpack;
                    break;
                case WornKind.Relic:
                    to = InventorySlots.Relic;
                    break;
                default:
                    return Refusal.NotWearable;
            }

            return Apply(from, _slots[to], to, source);
        }

        /// <summary>
        /// Empties everything but the Safe Pocket, and returns what a death leaves behind, in slot order. What is free
        /// is not left behind: it is gone.
        /// </summary>
        public List<ItemStack> TakeAllButSafePocket()
        {
            var taken = new List<ItemStack>();
            for (int i = 0; i < InventorySlots.Count; i++)
            {
                if (InventorySlots.IsSafePocket(i) || _slots[i].IsEmpty)
                    continue;
                if (!_slots[i].IsFree)
                    taken.Add(_slots[i]);
                _slots[i] = default;
            }

            return taken;
        }

        /// <summary>
        /// Rebuilds an inventory from its slots, a save or a chosen loadout, if they keep every rule. Missing slots at
        /// the end are empty.
        /// </summary>
        public static bool TryRestore(IReadOnlyList<ItemStack> slots, out Inventory inventory)
        {
            inventory = null;
            if (slots == null || slots.Count > InventorySlots.Count)
                return false;

            var restored = new Inventory();
            for (int i = 0; i < slots.Count; i++)
            {
                ItemStack stack = slots[i];
                if (stack.IsEmpty)
                    continue;
                if (!StackRules.IsValid(stack) || !StackRules.FitsOneSlot(stack) || CheckSlot(i, stack) != Refusal.None)
                    return false;
                restored._slots[i] = stack;
            }

            for (int i = InventorySlots.FirstCarried + restored.CarriedSlots; i < InventorySlots.Count; i++)
            {
                if (!restored._slots[i].IsEmpty)
                    return false;
            }

            inventory = restored;
            return true;
        }

        /// <summary>How many carried slots there are with this backpack, or with an empty stack for none.</summary>
        public static int CarriedSlotsWith(ItemStack backpack) =>
            backpack.IsEmpty ? InventorySlots.BaseCarried : ItemCatalog.Get(backpack.Id).CarriedSlots;

        private static Refusal CheckSlot(int slot, ItemStack stack)
        {
            if (stack.IsEmpty)
                return Refusal.None;

            ItemDefinition item = ItemCatalog.Get(stack.Id);
            WornKind worn = InventorySlots.WornAt(slot);
            if (worn != WornKind.None && item.Worn != worn)
                return item.Worn == WornKind.None ? Refusal.NotWearable : Refusal.WrongSlot;
            if (InventorySlots.IsSafePocket(slot) && item.Family == LootFamily.Equipment)
                return Refusal.SafePocketForbids;

            return Refusal.None;
        }

        private bool Exists(int slot) => slot >= 0 && slot < InventorySlots.FirstCarried + CarriedSlots;

        private Refusal CheckPair(int from, int to)
        {
            if (!Exists(from) || !Exists(to))
                return Refusal.NoSuchSlot;
            if (_slots[from].IsEmpty)
                return Refusal.EmptySlot;

            return from == to ? Refusal.SameSlot : Refusal.None;
        }

        private Refusal Apply(int slot, ItemStack stack) => Apply(slot, stack, slot, stack);

        /// <summary>A change to one or two slots: checks the slot rules and the capacity, then writes both or neither.</summary>
        private Refusal Apply(int a, ItemStack newA, int b, ItemStack newB)
        {
            Refusal refusal = CheckSlot(a, newA);
            if (refusal == Refusal.None)
                refusal = CheckSlot(b, newB);
            if (refusal != Refusal.None)
                return refusal;

            var after = (ItemStack[])_slots.Clone();
            after[a] = newA;
            after[b] = newB;
            int carried = 0;
            for (int i = InventorySlots.FirstCarried; i < InventorySlots.Count; i++)
            {
                if (!after[i].IsEmpty)
                    carried++;
            }

            if (carried > CarriedSlotsWith(after[InventorySlots.Backpack]))
                return Refusal.BackpackTooSmall;

            after.CopyTo(_slots, 0);
            Compact();
            return Refusal.None;
        }

        /// <summary>Moves what lies beyond a smaller backpack into the lowest free slots. It fits: Apply counted.</summary>
        private void Compact()
        {
            int free = InventorySlots.FirstCarried;
            for (int i = InventorySlots.FirstCarried + CarriedSlots; i < InventorySlots.Count; i++)
            {
                if (_slots[i].IsEmpty)
                    continue;
                while (!_slots[free].IsEmpty)
                    free++;
                _slots[free] = _slots[i];
                _slots[i] = default;
            }
        }

        private void Use(int first, int length, ItemId id, bool isFree, ref int count)
        {
            for (int i = first; i < first + length && count > 0; i++)
            {
                if (_slots[i].Id != id || _slots[i].IsFree != isFree)
                    continue;
                int used = Math.Min(_slots[i].Count, count);
                _slots[i] = _slots[i].WithCount(_slots[i].Count - used);
                count -= used;
            }
        }
    }
}
