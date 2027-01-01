using System;
using System.Collections.Generic;
using System.Linq;
using LightRaiders.Core;
using NUnit.Framework;

namespace LightRaiders.Tests
{
    /// <summary>Random sequences of operations between an inventory and the ground.</summary>
    public sealed class InventoryConservationTests
    {
        private const int Seeds = 200;
        private const int Steps = 500;

        private enum Operation { Add, Take, Use, Move, Split, Swap, Equip }

        [Test]
        public void NoSequenceOfOperations_CreatesOrDestroysAnItem()
        {
            var succeeded = new HashSet<Operation>();

            for (int seed = 0; seed < Seeds; seed++)
                Run(seed, succeeded);

            Assert.That(succeeded, Is.EquivalentTo((Operation[])Enum.GetValues(typeof(Operation))));
        }

        private static void Run(int seed, HashSet<Operation> succeeded)
        {
            var random = new Random(seed);
            var inventory = new Inventory();
            List<ItemStack> ground = Enumerable.Range(0, 60).Select(_ => RandomStack(random)).ToList();

            for (int step = 0; step < Steps; step++)
            {
                ItemStack[] before = inventory.Slots.ToArray();
                ItemStack[] groundBefore = ground.ToArray();
                var operation = (Operation)random.Next(7);
                ItemId used = ItemId.None;
                int usedCount = 0;
                bool done;

                switch (operation)
                {
                    case Operation.Add:
                        done = Add(inventory, ground, random);
                        break;
                    case Operation.Take:
                        done = inventory.Take(Slot(inventory, random), Count(random), out ItemStack taken) == Refusal.None;
                        if (done)
                            ground.Add(taken);
                        break;
                    case Operation.Use:
                        int slot = Slot(inventory, random);
                        ItemStack held = slot >= 0 && slot < InventorySlots.Count ? inventory.Slots[slot] : default;
                        ItemId id = held.IsEmpty ? ItemId.ShieldCell : held.Id;
                        int count = Count(random);
                        done = inventory.TryUse(id, count);
                        if (done)
                        {
                            used = id;
                            usedCount = count;
                        }

                        break;
                    case Operation.Move:
                        done = inventory.Move(Slot(inventory, random), Slot(inventory, random)) == Refusal.None;
                        break;
                    case Operation.Split:
                        done = inventory.Split(Slot(inventory, random), Slot(inventory, random), Count(random)) == Refusal.None;
                        break;
                    case Operation.Swap:
                        done = inventory.Swap(Slot(inventory, random), Slot(inventory, random)) == Refusal.None;
                        break;
                    default:
                        done = inventory.Equip(Slot(inventory, random)) == Refusal.None;
                        break;
                }

                if (done)
                    succeeded.Add(operation);
                else if (!inventory.Slots.SequenceEqual(before) || !ground.SequenceEqual(groundBefore))
                    Assert.Fail($"seed {seed} step {step}: a refused {operation} changed something");

                Dictionary<(ItemId, bool, int), int> missing = Totals(before.Concat(groundBefore));
                foreach (KeyValuePair<(ItemId, bool, int), int> total in Totals(inventory.Slots.Concat(ground)))
                {
                    missing.TryGetValue(total.Key, out int had);
                    missing[total.Key] = had - total.Value;
                }

                if (missing.Any(pair => pair.Value < 0 || (pair.Value > 0 && pair.Key.Item1 != used))
                    || missing.Values.Sum() != usedCount)
                    Assert.Fail($"seed {seed} step {step}: {operation} created or destroyed an item");

                if (!Inventory.TryRestore(inventory.Slots, out _))
                    Assert.Fail($"seed {seed} step {step}: {operation} left the inventory breaking a rule");
            }

            ItemStack[] original = inventory.Slots
                .Where((stack, slot) => !stack.IsEmpty && (!stack.IsFree || InventorySlots.IsSafePocket(slot)))
                .ToArray();
            List<ItemStack> bag = inventory.TakeAllButSafePocket();
            ItemStack[] split = bag.Concat(inventory.Slots.Where(stack => !stack.IsEmpty)).ToArray();

            Assert.That(split, Is.EquivalentTo(original), $"seed {seed}: the death split");
        }

        private static bool Add(Inventory inventory, List<ItemStack> ground, Random random)
        {
            if (ground.Count == 0)
                return false;

            int index = random.Next(ground.Count);
            ItemStack offered = ground[index];
            ItemStack left = inventory.Add(offered);
            if (left == offered)
                return false;

            if (left.IsEmpty)
                ground.RemoveAt(index);
            else
                ground[index] = left;
            return true;
        }

        private static Dictionary<(ItemId, bool, int), int> Totals(IEnumerable<ItemStack> stacks)
        {
            var totals = new Dictionary<(ItemId, bool, int), int>();
            foreach (ItemStack stack in stacks)
            {
                if (stack.IsEmpty)
                    continue;
                var key = (stack.Id, stack.IsFree, stack.Rounds);
                totals.TryGetValue(key, out int count);
                totals[key] = count + stack.Count;
            }

            return totals;
        }

        private static ItemStack RandomStack(Random random)
        {
            ItemDefinition[] favoured = ItemCatalog.All.Where(item => item.CarriedSlots > 0 || item.Magazine > 0).ToArray();
            ItemDefinition item = random.Next(3) == 0
                ? favoured[random.Next(favoured.Length)]
                : ItemCatalog.All[random.Next(ItemCatalog.All.Count)];

            return new ItemStack(
                item.Id, 1 + random.Next(item.StackSize), random.Next(item.Magazine + 1), isFree: random.Next(4) == 0);
        }

        /// <summary>Mostly a slot that holds something, a worn one or the Safe Pocket; sometimes none that exists.</summary>
        private static int Slot(Inventory inventory, Random random)
        {
            int[] holding = Enumerable.Range(0, InventorySlots.Count).Where(i => !inventory.Slots[i].IsEmpty).ToArray();
            if (holding.Length > 0 && random.Next(2) == 0)
                return holding[random.Next(holding.Length)];

            switch (random.Next(10))
            {
                case 0: return InventorySlots.Backpack;
                case 1: return random.Next(InventorySlots.FirstCarried);
                case 2: return random.Next(2) == 0 ? -1 : int.MaxValue;
                default: return random.Next(InventorySlots.Count + 1);
            }
        }

        private static int Count(Random random) => random.Next(10) == 0 ? int.MaxValue : random.Next(-1, 6);
    }
}
