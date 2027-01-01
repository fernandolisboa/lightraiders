using System;
using System.Collections.Generic;
using System.Linq;
using LightRaiders.Core;
using NUnit.Framework;

namespace LightRaiders.Tests
{
    public class LootPileTests
    {
        private static readonly ItemStack Ring = new ItemStack(ItemId.GoldRing);

        [Test]
        public void Add_StacksWithWhatIsThere_AndNeverRefuses()
        {
            LootPile pile = PileOf(new ItemStack(ItemId.Scrap, 8), Ring, new ItemStack(ItemId.Scrap, 25));

            Assert.That(pile.Slots, Is.EqualTo(new[]
            {
                new ItemStack(ItemId.Scrap, 10), Ring, new ItemStack(ItemId.Scrap, 10), new ItemStack(ItemId.Scrap, 10), new ItemStack(ItemId.Scrap, 3)
            }));
        }

        [Test]
        public void Add_KeepsFreeItemsApart_AndAGunItsRounds()
        {
            var pistol = new ItemStack(ItemId.Pistol, rounds: 5, isFree: true);
            LootPile pile = PileOf(new ItemStack(ItemId.Bandage), new ItemStack(ItemId.Bandage, isFree: true), pistol);

            Assert.That(pile.Slots, Is.EqualTo(new[] { new ItemStack(ItemId.Bandage), new ItemStack(ItemId.Bandage, isFree: true), pistol }));
        }

        [Test]
        public void Add_OfSomethingThatIsNotAnItem_Throws()
        {
            Assert.Throws<ArgumentException>(() => new LootPile().Add(default));
        }

        [Test]
        public void Take_MovesTheStack_AndTheOthersKeepTheirSlots()
        {
            LootPile pile = PileOf(Ring, new ItemStack(ItemId.Camera));
            var inventory = new Inventory();

            Assert.That(pile.TakeInto(inventory, 0, ItemId.GoldRing), Is.EqualTo(Refusal.None));

            Assert.That(inventory.CountOf(ItemId.GoldRing), Is.EqualTo(1));
            Assert.That(pile.Slots, Is.EqualTo(new[] { default, new ItemStack(ItemId.Camera) }));
            Assert.That(pile.IsEmpty, Is.False);
            Assert.That(pile.TakeInto(inventory, 1, ItemId.Camera), Is.EqualTo(Refusal.None));
            Assert.That(pile.IsEmpty, Is.True);
        }

        [Test]
        public void Clear_EmptiesEverySlot_AndWhatComesNextStartsFromTheFirst()
        {
            LootPile pile = PileOf(Ring, new ItemStack(ItemId.Camera));

            pile.Clear();

            Assert.That(pile.Slots, Is.EqualTo(new ItemStack[2]));
            Assert.That(pile.TakeInto(new Inventory(), 0, ItemId.GoldRing), Is.EqualTo(Refusal.AlreadyTaken));
            pile.Add(new ItemStack(ItemId.MusicBox));
            Assert.That(pile.Slots, Is.EqualTo(new[] { new ItemStack(ItemId.MusicBox), default }));
        }

        [Test]
        public void TwoTakersOfTheSameItem_GetOneBetweenThem()
        {
            LootPile pile = PileOf(Ring);
            var first = new Inventory();
            var second = new Inventory();

            Assert.That(pile.TakeInto(first, 0, ItemId.GoldRing), Is.EqualTo(Refusal.None));
            Assert.That(pile.TakeInto(second, 0, ItemId.GoldRing), Is.EqualTo(Refusal.AlreadyTaken));

            Assert.That(first.CountOf(ItemId.GoldRing), Is.EqualTo(1));
            Assert.That(second.CountOf(ItemId.GoldRing), Is.EqualTo(0));
        }

        [Test]
        public void ALateTaker_DoesNotGetWhatReplacedTheItem()
        {
            LootPile pile = PileOf(Ring);
            pile.TakeInto(new Inventory(), 0, ItemId.GoldRing);
            pile.Add(new ItemStack(ItemId.Scrap));
            var late = new Inventory();

            Assert.That(pile.Slots[0].Id, Is.EqualTo(ItemId.Scrap), "An emptied slot is used again.");
            Assert.That(pile.TakeInto(late, 0, ItemId.GoldRing), Is.EqualTo(Refusal.AlreadyTaken));
            Assert.That(late.Slots, Is.All.EqualTo(default(ItemStack)));
        }

        [Test]
        public void Take_LeavesWhatDoesNotFit()
        {
            LootPile pile = PileOf(new ItemStack(ItemId.Scrap, 7));
            Inventory inventory = Full();
            inventory.Take(InventorySlots.FirstCarried, 1, out _);
            inventory.Add(new ItemStack(ItemId.Scrap, 6));

            Assert.That(pile.TakeInto(inventory, 0, ItemId.Scrap), Is.EqualTo(Refusal.None));
            Assert.That(inventory.CountOf(ItemId.Scrap), Is.EqualTo(10));
            Assert.That(pile.Slots[0], Is.EqualTo(new ItemStack(ItemId.Scrap, 3)));

            Assert.That(pile.TakeInto(inventory, 0, ItemId.Scrap), Is.EqualTo(Refusal.NoRoom));
            Assert.That(pile.Slots[0].Count, Is.EqualTo(3));
        }

        [TestCase(-1)]
        [TestCase(1)]
        public void Take_FromASlotThatDoesNotExist_IsRefused(int slot)
        {
            Assert.That(PileOf(Ring).TakeInto(new Inventory(), slot, ItemId.GoldRing), Is.EqualTo(Refusal.NoSuchSlot));
        }

        [Test]
        public void NoSequenceOfDropsAndTakes_CreatesOrDestroysAnItem()
        {
            for (int seed = 0; seed < 100; seed++)
            {
                var random = new Random(seed);
                Inventory[] raiders = { new Inventory(), new Inventory() };
                var pile = new LootPile();
                foreach (ItemDefinition item in ItemCatalog.All)
                    pile.Add(new ItemStack(item.Id, random.Next(1, 2 * item.StackSize + 1), isFree: random.Next(2) == 0));
                Dictionary<(ItemId, bool), int> before = Totals(raiders, pile);
                int taken = 0;
                int dropped = 0;

                for (int step = 0; step < 300; step++)
                {
                    Inventory raider = raiders[random.Next(2)];
                    int slot = random.Next(-1, InventorySlots.Count + 1);
                    switch (random.Next(3))
                    {
                        case 0:
                            int from = random.Next(pile.Slots.Count);
                            if (pile.TakeInto(raider, from, pile.Slots[from].Id) == Refusal.None)
                                taken++;
                            break;
                        case 1:
                            if (raider.Take(slot, random.Next(1, 4), out ItemStack stack) != Refusal.None)
                                break;
                            pile.Add(stack);
                            dropped++;
                            break;
                        default:
                            raider.Place(slot, random.Next(-1, InventorySlots.Count + 1));
                            break;
                    }
                }

                Assert.That(taken, Is.GreaterThan(0));
                Assert.That(dropped, Is.GreaterThan(0));
                Assert.That(Totals(raiders, pile), Is.EquivalentTo(before), "Seed " + seed);
            }
        }

        private static Dictionary<(ItemId, bool), int> Totals(IEnumerable<Inventory> raiders, LootPile pile) =>
            raiders.SelectMany(raider => raider.Slots).Concat(pile.Slots)
                .Where(stack => !stack.IsEmpty)
                .GroupBy(stack => (stack.Id, stack.IsFree))
                .ToDictionary(group => group.Key, group => group.Sum(stack => stack.Count));

        private static LootPile PileOf(params ItemStack[] stacks)
        {
            var pile = new LootPile();
            foreach (ItemStack stack in stacks)
                pile.Add(stack);
            return pile;
        }

        private static Inventory Full()
        {
            var inventory = new Inventory();
            for (int i = 0; i < InventorySlots.BaseCarried; i++)
                inventory.Add(new ItemStack(ItemId.Camera));
            return inventory;
        }
    }
}
