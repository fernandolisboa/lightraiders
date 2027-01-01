using System;
using System.Collections.Generic;
using System.Linq;
using LightRaiders.Core;
using NUnit.Framework;

namespace LightRaiders.Tests
{
    public sealed class InventoryTests
    {
        private const int Backpack = InventorySlots.Backpack;
        private const int Pocket = InventorySlots.FirstSafePocket;
        private const int First = InventorySlots.FirstCarried;

        private static ItemStack Of(ItemId id, int count = 1, int rounds = 0, bool isFree = false) => new ItemStack(id, count, rounds, isFree);

        private static Inventory With(params (int Slot, ItemStack Stack)[] items)
        {
            var slots = new ItemStack[InventorySlots.Count];
            foreach ((int slot, ItemStack stack) in items)
                slots[slot] = stack;
            Assert.That(Inventory.TryRestore(slots, out Inventory inventory), Is.True, "the arranged inventory breaks a rule");
            return inventory;
        }

        /// <summary>Every slot of a Raider without a backpack, plus the given items, holds a Gold Ring.</summary>
        private static (int, ItemStack)[] Rings(int from, int count, params (int, ItemStack)[] others) =>
            Enumerable.Range(from, count).Select(slot => (slot, Of(ItemId.GoldRing))).Concat(others).ToArray();

        private static void AssertRefused(Inventory inventory, Refusal expected, Func<Inventory, Refusal> operation)
        {
            ItemStack[] before = inventory.Slots.ToArray();
            Assert.That(operation(inventory), Is.EqualTo(expected));
            Assert.That(inventory.Slots, Is.EqualTo(before));
        }

        [Test]
        public void ANewInventory_IsEmpty_WithSixCarriedSlots()
        {
            var inventory = new Inventory();

            Assert.That(inventory.Slots.Count, Is.EqualTo(25));
            Assert.That(inventory.Slots.All(stack => stack.IsEmpty), Is.True);
            Assert.That(inventory.CarriedSlots, Is.EqualTo(6));
        }

        [Test]
        public void Slots_CannotBeWrittenThrough()
        {
            var slots = (IList<ItemStack>)new Inventory().Slots;

            Assert.That(() => slots[0] = Of(ItemId.Pistol), Throws.InstanceOf<NotSupportedException>());
        }

        [TestCase(ItemId.BackpackTier1, 10)]
        [TestCase(ItemId.BackpackTier2, 14)]
        [TestCase(ItemId.BackpackTier3, 18)]
        public void ABackpack_SetsTheCarriedSlots(ItemId backpack, int slots)
        {
            Assert.That(With((Backpack, Of(backpack))).CarriedSlots, Is.EqualTo(slots));
        }

        [Test]
        public void Add_FillsExistingStacksFirst_ThenTheLowestEmptySlots()
        {
            Inventory inventory = With((First + 2, Of(ItemId.Scrap, 8)));

            ItemStack left = inventory.Add(Of(ItemId.Scrap, 15));

            Assert.That(left.IsEmpty, Is.True);
            Assert.That(inventory.Slots[First + 2], Is.EqualTo(Of(ItemId.Scrap, 10)));
            Assert.That(inventory.Slots[First], Is.EqualTo(Of(ItemId.Scrap, 10)));
            Assert.That(inventory.Slots[First + 1], Is.EqualTo(Of(ItemId.Scrap, 3)));
        }

        [Test]
        public void Add_ReportsWhatDidNotFit()
        {
            Inventory inventory = With(Rings(First, 5, (First + 5, Of(ItemId.LightAmmo, 50))));

            ItemStack left = inventory.Add(Of(ItemId.LightAmmo, 25));

            Assert.That(left, Is.EqualTo(Of(ItemId.LightAmmo, 15)));
            Assert.That(inventory.CountOf(ItemId.LightAmmo), Is.EqualTo(60));
            Assert.That(inventory.Add(Of(ItemId.Camera)), Is.EqualTo(Of(ItemId.Camera)));
        }

        [Test]
        public void Add_NeverWears_NorUsesTheSafePocket()
        {
            var inventory = new Inventory();

            ItemStack left = inventory.Add(Of(ItemId.Pistol, 7));

            Assert.That(left, Is.EqualTo(Of(ItemId.Pistol)));
            Assert.That(inventory.Slots.Take(First).All(stack => stack.IsEmpty), Is.True);
            Assert.That(inventory.Slots.Skip(First).Take(6).All(stack => stack == Of(ItemId.Pistol)), Is.True);
        }

        [Test]
        public void Add_KeepsTheRoundsInAGun()
        {
            var inventory = new Inventory();

            inventory.Add(Of(ItemId.Smg, rounds: 17));

            Assert.That(inventory.Slots[First], Is.EqualTo(Of(ItemId.Smg, rounds: 17)));
        }

        [Test]
        public void Add_DoesNotMergeFreeAndPaid()
        {
            Inventory inventory = With((First, Of(ItemId.LightAmmo, 10, isFree: true)));

            inventory.Add(Of(ItemId.LightAmmo, 10));

            Assert.That(inventory.Slots[First], Is.EqualTo(Of(ItemId.LightAmmo, 10, isFree: true)));
            Assert.That(inventory.Slots[First + 1], Is.EqualTo(Of(ItemId.LightAmmo, 10)));
        }

        private static readonly ItemStack[] InvalidStacks =
        {
            default,
            new ItemStack(ItemId.None, 5),
            new ItemStack(ItemId.None, 0, 0, true),
            new ItemStack((ItemId)200),
            new ItemStack(ItemId.Scrap, 0),
            new ItemStack(ItemId.Scrap, -1),
            new ItemStack(ItemId.Scrap, 1, 1),
            new ItemStack(ItemId.Pistol, 1, 13),
            new ItemStack(ItemId.Pistol, 1, -1),
            new ItemStack(ItemId.Pistol, 2, 1)
        };

        [TestCaseSource(nameof(InvalidStacks))]
        public void Add_ThrowsOnAnInvalidStack(ItemStack stack)
        {
            var inventory = new Inventory();

            Assert.That(StackRules.IsValid(stack), Is.False);
            Assert.That(() => inventory.Add(stack), Throws.ArgumentException);
            Assert.That(inventory.Slots.All(slot => slot.IsEmpty), Is.True);
        }

        [Test]
        public void OnlyTheDefaultStack_IsEmpty()
        {
            Assert.That(default(ItemStack).IsEmpty, Is.True);
            Assert.That(new ItemStack(ItemId.None, 0).IsEmpty, Is.True);
            Assert.That(new ItemStack(ItemId.Scrap, 0).IsEmpty, Is.False);
            Assert.That(new ItemStack(ItemId.None, 5).IsEmpty, Is.False);
            Assert.That(Of(ItemId.Scrap, 3).WithCount(0), Is.EqualTo(default(ItemStack)));
        }

        [Test]
        public void CountOf_CountsWhatIsCarriedAndPocketed_NotWhatIsWorn()
        {
            Inventory inventory = With(
                (0, Of(ItemId.Pistol)),
                (Pocket, Of(ItemId.ShieldCell, 2)),
                (First, Of(ItemId.ShieldCell, 3)),
                (First + 1, Of(ItemId.Pistol)));

            Assert.That(inventory.CountOf(ItemId.ShieldCell), Is.EqualTo(5));
            Assert.That(inventory.CountOf(ItemId.Pistol), Is.EqualTo(1));
        }

        [Test]
        public void Take_RemovesPartOfAStack_OrAllOfIt()
        {
            Inventory inventory = With((First, Of(ItemId.Scrap, 7, isFree: true)));

            Assert.That(inventory.Take(First, 3, out ItemStack taken), Is.EqualTo(Refusal.None));
            Assert.That(taken, Is.EqualTo(Of(ItemId.Scrap, 3, isFree: true)));
            Assert.That(inventory.Slots[First], Is.EqualTo(Of(ItemId.Scrap, 4, isFree: true)));

            Assert.That(inventory.Take(First, 4, out taken), Is.EqualTo(Refusal.None));
            Assert.That(taken, Is.EqualTo(Of(ItemId.Scrap, 4, isFree: true)));
            Assert.That(inventory.Slots[First].IsEmpty, Is.True);
        }

        [TestCase(-1, 1, Refusal.NoSuchSlot)]
        [TestCase(25, 1, Refusal.NoSuchSlot)]
        [TestCase(int.MaxValue, 1, Refusal.NoSuchSlot)]
        [TestCase(First + 6, 1, Refusal.NoSuchSlot)]
        [TestCase(First + 1, 1, Refusal.EmptySlot)]
        [TestCase(First, 0, Refusal.BadCount)]
        [TestCase(First, -1, Refusal.BadCount)]
        [TestCase(First, 8, Refusal.BadCount)]
        public void Take_IsRefused(int slot, int count, Refusal refusal)
        {
            Inventory inventory = With((First, Of(ItemId.Scrap, 7)));
            ItemStack taken = Of(ItemId.Camera);

            AssertRefused(inventory, refusal, i => i.Take(slot, count, out taken));
            Assert.That(taken.IsEmpty, Is.True);
        }

        [Test]
        public void Take_OfTheBackpack_MovesWhatItHeldIntoTheFreeSlots_WhenItAllFits()
        {
            Inventory inventory = With(
                (Backpack, Of(ItemId.BackpackTier1)),
                (First + 1, Of(ItemId.Camera)),
                (First + 7, Of(ItemId.MusicBox)),
                (First + 9, Of(ItemId.GoldRing)));

            Assert.That(inventory.Take(Backpack, 1, out ItemStack taken), Is.EqualTo(Refusal.None));

            Assert.That(taken, Is.EqualTo(Of(ItemId.BackpackTier1)));
            Assert.That(inventory.CarriedSlots, Is.EqualTo(6));
            Assert.That(
                inventory.Slots.Skip(First).Take(3),
                Is.EqualTo(new[] { Of(ItemId.MusicBox), Of(ItemId.Camera), Of(ItemId.GoldRing) }));
            Assert.That(inventory.Slots.Skip(First + 3).All(stack => stack.IsEmpty), Is.True);
        }

        [Test]
        public void Take_OfTheBackpack_IsRefused_WhileWhatItHoldsWouldNotFit()
        {
            Inventory inventory = With(Rings(First, 7, (Backpack, Of(ItemId.BackpackTier1))));

            AssertRefused(inventory, Refusal.BackpackTooSmall, i => i.Take(Backpack, 1, out _));
        }

        [Test]
        public void TryUse_TakesFromCarriedBeforeThePocket_FreeFirst_ThenTheLowestSlot()
        {
            Inventory inventory = With(
                (Pocket, Of(ItemId.LightAmmo, 5)),
                (Pocket + 1, Of(ItemId.LightAmmo, 5, isFree: true)),
                (First, Of(ItemId.LightAmmo, 5)),
                (First + 1, Of(ItemId.LightAmmo, 5, isFree: true)),
                (First + 2, Of(ItemId.LightAmmo, 5)),
                (First + 3, Of(ItemId.LightAmmo, 5, isFree: true)));
            int[] order = { First + 1, First + 3, First, First + 2, Pocket + 1, Pocket };

            for (int emptied = 0; emptied < order.Length; emptied++)
            {
                Assert.That(inventory.TryUse(ItemId.LightAmmo, 5), Is.True);
                Assert.That(
                    order.Select(slot => inventory.Slots[slot].IsEmpty),
                    Is.EqualTo(order.Select((slot, i) => i <= emptied)));
            }
        }

        [Test]
        public void TryUse_TakesOneByDefault_AndSpansStacks()
        {
            Inventory inventory = With((First, Of(ItemId.Bandage, 2)), (Pocket, Of(ItemId.Bandage, 2)));

            Assert.That(inventory.TryUse(ItemId.Bandage), Is.True);
            Assert.That(inventory.CountOf(ItemId.Bandage), Is.EqualTo(3));
            Assert.That(inventory.TryUse(ItemId.Bandage, 3), Is.True);
            Assert.That(inventory.CountOf(ItemId.Bandage), Is.EqualTo(0));
        }

        [TestCase(ItemId.Bandage, 4)]
        [TestCase(ItemId.Bandage, 0)]
        [TestCase(ItemId.Bandage, -1)]
        [TestCase(ItemId.Bandage, int.MinValue)]
        [TestCase(ItemId.Medkit, 1)]
        [TestCase(ItemId.None, 1)]
        [TestCase((ItemId)200, 1)]
        [TestCase(ItemId.Pistol, 1)]
        [TestCase(ItemId.BackpackTier1, 1)]
        [TestCase(ItemId.WaygateRelic, 1)]
        public void TryUse_TakesNothing(ItemId id, int count)
        {
            Inventory inventory = With(
                (0, Of(ItemId.Pistol)),
                (Pocket, Of(ItemId.WaygateRelic)),
                (First, Of(ItemId.Bandage, 3)),
                (First + 1, Of(ItemId.Pistol)),
                (First + 2, Of(ItemId.BackpackTier1)));
            ItemStack[] before = inventory.Slots.ToArray();

            Assert.That(inventory.TryUse(id, count), Is.False);
            Assert.That(inventory.Slots, Is.EqualTo(before));
        }

        [Test]
        public void Move_PutsAStackInAnEmptySlot()
        {
            Inventory inventory = With((First, Of(ItemId.Scrap, 7)));

            Assert.That(inventory.Move(First, Pocket), Is.EqualTo(Refusal.None));

            Assert.That(inventory.Slots[First].IsEmpty, Is.True);
            Assert.That(inventory.Slots[Pocket], Is.EqualTo(Of(ItemId.Scrap, 7)));
        }

        [Test]
        public void Move_MergesAsManyAsFit_AndLeavesTheRestWhereItWas()
        {
            Inventory inventory = With((First, Of(ItemId.Scrap, 7)), (First + 1, Of(ItemId.Scrap, 6)));

            Assert.That(inventory.Move(First, First + 1), Is.EqualTo(Refusal.None));

            Assert.That(inventory.Slots[First], Is.EqualTo(Of(ItemId.Scrap, 3)));
            Assert.That(inventory.Slots[First + 1], Is.EqualTo(Of(ItemId.Scrap, 10)));
        }

        [TestCase(-1, First, Refusal.NoSuchSlot)]
        [TestCase(First, 25, Refusal.NoSuchSlot)]
        [TestCase(First, int.MaxValue, Refusal.NoSuchSlot)]
        [TestCase(First, First + 6, Refusal.NoSuchSlot)]
        [TestCase(First + 6, First, Refusal.NoSuchSlot)]
        [TestCase(First + 5, First, Refusal.EmptySlot)]
        [TestCase(First + 5, First + 5, Refusal.EmptySlot)]
        [TestCase(First, First, Refusal.SameSlot)]
        [TestCase(First, First + 1, Refusal.Occupied)]
        [TestCase(First, First + 2, Refusal.Occupied)]
        [TestCase(First + 3, First + 4, Refusal.Occupied)]
        [TestCase(First + 1, First + 3, Refusal.Occupied)]
        [TestCase(First, Pocket, Refusal.StackFull)]
        [TestCase(First, 0, Refusal.NotWearable)]
        [TestCase(First + 3, Backpack, Refusal.WrongSlot)]
        public void Move_IsRefused(int from, int to, Refusal refusal)
        {
            Inventory inventory = With(
                (Pocket, Of(ItemId.Scrap, 10)),
                (First, Of(ItemId.Scrap, 7)),
                (First + 1, Of(ItemId.Camera)),
                (First + 2, Of(ItemId.Scrap, 2, isFree: true)),
                (First + 3, Of(ItemId.Pistol)),
                (First + 4, Of(ItemId.Pistol)));

            AssertRefused(inventory, refusal, i => i.Move(from, to));
        }

        private static IEnumerable<ItemId> Equipment =>
            ItemCatalog.All.Where(item => item.Family == LootFamily.Equipment).Select(item => item.Id);

        [TestCaseSource(nameof(Equipment))]
        public void TheSafePocket_RefusesEquipment(ItemId id)
        {
            Inventory inventory = With((First, Of(id)), (Pocket, Of(ItemId.Camera)));

            AssertRefused(inventory, Refusal.SafePocketForbids, i => i.Move(First, Pocket + 1));
            AssertRefused(inventory, Refusal.SafePocketForbids, i => i.Swap(First, Pocket));
            AssertRefused(inventory, Refusal.SafePocketForbids, i => i.Swap(Pocket, First));
        }

        [Test]
        public void TheSafePocket_TakesARelic()
        {
            Inventory inventory = With((InventorySlots.Relic, Of(ItemId.SilenceRelic)));

            Assert.That(inventory.Move(InventorySlots.Relic, Pocket), Is.EqualTo(Refusal.None));
        }

        [Test]
        public void Split_PutsPartOfAStackInAnEmptySlot()
        {
            Inventory inventory = With((First, Of(ItemId.Scrap, 7, isFree: true)));

            Assert.That(inventory.Split(First, Pocket, 3), Is.EqualTo(Refusal.None));

            Assert.That(inventory.Slots[First], Is.EqualTo(Of(ItemId.Scrap, 4, isFree: true)));
            Assert.That(inventory.Slots[Pocket], Is.EqualTo(Of(ItemId.Scrap, 3, isFree: true)));
        }

        [TestCase(-1, First + 2, 1, Refusal.NoSuchSlot)]
        [TestCase(First, 25, 1, Refusal.NoSuchSlot)]
        [TestCase(First, First + 6, 1, Refusal.NoSuchSlot)]
        [TestCase(First + 5, First + 2, 1, Refusal.EmptySlot)]
        [TestCase(First, First, 1, Refusal.SameSlot)]
        [TestCase(First, First + 2, 0, Refusal.BadCount)]
        [TestCase(First, First + 2, -1, Refusal.BadCount)]
        [TestCase(First, First + 2, 7, Refusal.BadCount)]
        [TestCase(First, First + 2, int.MaxValue, Refusal.BadCount)]
        [TestCase(First + 1, First + 2, 1, Refusal.BadCount)]
        [TestCase(First, First + 1, 1, Refusal.Occupied)]
        [TestCase(First, 0, 1, Refusal.NotWearable)]
        public void Split_IsRefused(int from, int to, int count, Refusal refusal)
        {
            Inventory inventory = With((First, Of(ItemId.Scrap, 7)), (First + 1, Of(ItemId.Pistol, rounds: 3)));

            AssertRefused(inventory, refusal, i => i.Split(from, to, count));
        }

        [Test]
        public void Swap_TradesTwoStacks_AndNeverMergesThem()
        {
            Inventory inventory = With((First, Of(ItemId.Scrap, 7)), (Pocket, Of(ItemId.Scrap, 2)));

            Assert.That(inventory.Swap(First, Pocket), Is.EqualTo(Refusal.None));

            Assert.That(inventory.Slots[First], Is.EqualTo(Of(ItemId.Scrap, 2)));
            Assert.That(inventory.Slots[Pocket], Is.EqualTo(Of(ItemId.Scrap, 7)));
        }

        [TestCase(-1, First, Refusal.NoSuchSlot)]
        [TestCase(First, 25, Refusal.NoSuchSlot)]
        [TestCase(First, First + 6, Refusal.NoSuchSlot)]
        [TestCase(First + 5, First, Refusal.EmptySlot)]
        [TestCase(First, First + 5, Refusal.EmptySlot)]
        [TestCase(First, First, Refusal.SameSlot)]
        [TestCase(First, 0, Refusal.NotWearable)]
        [TestCase(0, First, Refusal.NotWearable)]
        [TestCase(0, InventorySlots.Shield, Refusal.WrongSlot)]
        public void Swap_IsRefused(int a, int b, Refusal refusal)
        {
            Inventory inventory = With(
                (0, Of(ItemId.Pistol)),
                (InventorySlots.Shield, Of(ItemId.ShieldTier1)),
                (First, Of(ItemId.Scrap, 7)));

            AssertRefused(inventory, refusal, i => i.Swap(a, b));
        }

        [Test]
        public void TakeAll_RemovesTheWholeStack()
        {
            Inventory inventory = With((First, Of(ItemId.Scrap, 7)));

            Assert.That(inventory.TakeAll(First, out ItemStack taken), Is.EqualTo(Refusal.None));

            Assert.That(taken, Is.EqualTo(Of(ItemId.Scrap, 7)));
            Assert.That(inventory.TakeAll(First, out _), Is.EqualTo(Refusal.EmptySlot));
            Assert.That(inventory.TakeAll(-1, out _), Is.EqualTo(Refusal.NoSuchSlot));
            Assert.That(inventory.TakeAll(InventorySlots.Count, out _), Is.EqualTo(Refusal.NoSuchSlot));
        }

        [Test]
        public void Place_Moves_Merges_OrTradesPlaces()
        {
            Inventory inventory = With((First, Of(ItemId.Scrap, 7)), (First + 1, Of(ItemId.Scrap, 2)), (First + 2, Of(ItemId.Camera)));

            Assert.That(inventory.Place(First, First + 1), Is.EqualTo(Refusal.None));
            Assert.That(inventory.Slots[First + 1], Is.EqualTo(Of(ItemId.Scrap, 9)));

            Assert.That(inventory.Place(First + 1, First + 2), Is.EqualTo(Refusal.None));
            Assert.That(inventory.Slots[First + 1], Is.EqualTo(Of(ItemId.Camera)));
            Assert.That(inventory.Slots[First + 2], Is.EqualTo(Of(ItemId.Scrap, 9)));

            Assert.That(inventory.Place(First + 2, First), Is.EqualTo(Refusal.None));
            Assert.That(inventory.Slots[First], Is.EqualTo(Of(ItemId.Scrap, 9)));
        }

        [Test]
        public void Place_IsRefused_WhenTheTradeBreaksASlotRule()
        {
            Inventory inventory = With((0, Of(ItemId.Pistol)), (Pocket, Of(ItemId.Camera)), (First, Of(ItemId.Scrap, 10)), (First + 1, Of(ItemId.Scrap, 10)));

            AssertRefused(inventory, Refusal.NotWearable, i => i.Place(0, Pocket));
            AssertRefused(inventory, Refusal.NotWearable, i => i.Place(First, 0));
            AssertRefused(inventory, Refusal.StackFull, i => i.Place(First, First + 1));
        }

        [Test]
        public void Equip_FillsTheFirstEmptyWeaponSlot_ThenTradesWithTheFirstOne()
        {
            Inventory inventory = With(
                (First, Of(ItemId.Pistol, rounds: 5)),
                (First + 1, Of(ItemId.Smg)),
                (First + 2, Of(ItemId.Shotgun)));

            Assert.That(inventory.Equip(First), Is.EqualTo(Refusal.None));
            Assert.That(inventory.Equip(First + 1), Is.EqualTo(Refusal.None));
            Assert.That(inventory.Slots[0], Is.EqualTo(Of(ItemId.Pistol, rounds: 5)));
            Assert.That(inventory.Slots[1], Is.EqualTo(Of(ItemId.Smg)));

            Assert.That(inventory.Equip(First + 2), Is.EqualTo(Refusal.None));
            Assert.That(inventory.Slots[0], Is.EqualTo(Of(ItemId.Shotgun)));
            Assert.That(inventory.Slots[1], Is.EqualTo(Of(ItemId.Smg)));
            Assert.That(inventory.Slots[First + 2], Is.EqualTo(Of(ItemId.Pistol, rounds: 5)));
        }

        [TestCase(ItemId.ShieldTier2, InventorySlots.Shield)]
        [TestCase(ItemId.BackpackTier2, InventorySlots.Backpack)]
        [TestCase(ItemId.SilenceRelic, InventorySlots.Relic)]
        public void Equip_WearsAnItemInItsSlot(ItemId id, int slot)
        {
            Inventory inventory = With((First, Of(id)));

            Assert.That(inventory.Equip(First), Is.EqualTo(Refusal.None));

            Assert.That(inventory.Slots[slot], Is.EqualTo(Of(id)));
            Assert.That(inventory.Slots[First].IsEmpty, Is.True);
        }

        [Test]
        public void Equip_FromThePocket_TradesRelics()
        {
            Inventory inventory = With((InventorySlots.Relic, Of(ItemId.SilenceRelic)), (Pocket, Of(ItemId.WaygateRelic)));

            Assert.That(inventory.Equip(Pocket), Is.EqualTo(Refusal.None));

            Assert.That(inventory.Slots[InventorySlots.Relic], Is.EqualTo(Of(ItemId.WaygateRelic)));
            Assert.That(inventory.Slots[Pocket], Is.EqualTo(Of(ItemId.SilenceRelic)));
        }

        [TestCase(-1, Refusal.NoSuchSlot)]
        [TestCase(25, Refusal.NoSuchSlot)]
        [TestCase(First + 6, Refusal.NoSuchSlot)]
        [TestCase(First + 5, Refusal.EmptySlot)]
        [TestCase(1, Refusal.EmptySlot)]
        [TestCase(0, Refusal.SameSlot)]
        [TestCase(First, Refusal.NotWearable)]
        public void Equip_IsRefused(int from, Refusal refusal)
        {
            Inventory inventory = With((0, Of(ItemId.Pistol)), (First, Of(ItemId.Scrap, 7)));

            AssertRefused(inventory, refusal, i => i.Equip(from));
        }

        [Test]
        public void ASmallerBackpack_IsRefused_WhileTheCarriedItemsWouldNotFit()
        {
            // Nine rings and the displaced backpack fit ten slots; ten rings and the backpack do not.
            Inventory inventory = With(Rings(First, 10, (Backpack, Of(ItemId.BackpackTier2)), (First + 13, Of(ItemId.BackpackTier1))));

            AssertRefused(inventory, Refusal.BackpackTooSmall, i => i.Equip(First + 13));
            AssertRefused(inventory, Refusal.BackpackTooSmall, i => i.Swap(Backpack, First + 13));
            AssertRefused(inventory, Refusal.BackpackTooSmall, i => i.Swap(First + 13, Backpack));
        }

        [Test]
        public void ASmallerBackpack_EquippedFromBeyondItsSize_KeepsEveryItem()
        {
            Inventory inventory = With(Rings(First, 9, (Backpack, Of(ItemId.BackpackTier2)), (First + 13, Of(ItemId.BackpackTier1))));

            Assert.That(inventory.Equip(First + 13), Is.EqualTo(Refusal.None));

            Assert.That(inventory.CarriedSlots, Is.EqualTo(10));
            Assert.That(inventory.Slots[Backpack], Is.EqualTo(Of(ItemId.BackpackTier1)));
            Assert.That(inventory.Slots[First + 9], Is.EqualTo(Of(ItemId.BackpackTier2)));
            Assert.That(inventory.CountOf(ItemId.GoldRing), Is.EqualTo(9));
        }

        [Test]
        public void TheBackpack_MovedBeyondTheSlotsLeftWithoutIt_EndsInTheLowestFreeOne()
        {
            Inventory inventory = With((Backpack, Of(ItemId.BackpackTier1)), (First, Of(ItemId.Camera)));

            Assert.That(inventory.Move(Backpack, First + 9), Is.EqualTo(Refusal.None));

            Assert.That(inventory.CarriedSlots, Is.EqualTo(6));
            Assert.That(inventory.Slots[First + 1], Is.EqualTo(Of(ItemId.BackpackTier1)));
            Assert.That(inventory.Slots[First + 9].IsEmpty, Is.True);
        }

        [Test]
        public void TheBackpack_CannotBeMovedIntoCarried_WhenThereIsNoRoomForItToo()
        {
            Inventory inventory = With(Rings(First, 6, (Backpack, Of(ItemId.BackpackTier1))));

            AssertRefused(inventory, Refusal.BackpackTooSmall, i => i.Move(Backpack, First + 6));
        }

        [TestCase(true, 1)]
        [TestCase(false, 3)]
        public void Drop_RemovesOneOrAll_AndWhatIsFreeVanishes(bool onlyOne, int removed)
        {
            Inventory inventory = With((First, Of(ItemId.Scrap, 3)), (First + 1, Of(ItemId.Scrap, 3, isFree: true)));

            Assert.That(inventory.Drop(First, onlyOne, out ItemStack dropped), Is.EqualTo(Refusal.None));
            Assert.That(dropped, Is.EqualTo(Of(ItemId.Scrap, removed)));
            Assert.That(inventory.Slots[First].Count, Is.EqualTo(3 - removed));

            Assert.That(inventory.Drop(First + 1, onlyOne, out dropped), Is.EqualTo(Refusal.None));
            Assert.That(dropped.IsEmpty);
            Assert.That(inventory.Slots[First + 1].Count, Is.EqualTo(3 - removed));
        }

        [Test]
        public void Death_LeavesTheSafePocket_AndBagsEverythingElseThatIsNotFree()
        {
            Inventory inventory = With(
                (0, Of(ItemId.Smg, rounds: 9)),
                (1, Of(ItemId.Pistol, rounds: 4, isFree: true)),
                (Backpack, Of(ItemId.BackpackTier1)),
                (Pocket, Of(ItemId.GoldRing)),
                (Pocket + 1, Of(ItemId.Scrap, 6)),
                (First + 8, Of(ItemId.LightAmmo, 30)),
                (First + 1, Of(ItemId.LightAmmo, 24, isFree: true)),
                (First, Of(ItemId.Camera)));
            ItemStack[] owned = inventory.Slots.Where(stack => !stack.IsEmpty && !stack.IsFree).ToArray();

            List<ItemStack> bag = inventory.TakeAllButSafePocket();

            Assert.That(
                bag,
                Is.EqualTo(new[]
                {
                    Of(ItemId.Smg, rounds: 9), Of(ItemId.BackpackTier1), Of(ItemId.Camera), Of(ItemId.LightAmmo, 30)
                }));
            ItemStack[] kept = inventory.Slots.Where(stack => !stack.IsEmpty).ToArray();
            Assert.That(kept, Is.EqualTo(new[] { Of(ItemId.GoldRing), Of(ItemId.Scrap, 6) }));
            Assert.That(bag.Concat(kept), Is.EquivalentTo(owned));
            Assert.That(inventory.CarriedSlots, Is.EqualTo(6));
        }

        [Test]
        public void Restore_RoundTrips_AndCopiesWhatItIsGiven()
        {
            Inventory original = With((0, Of(ItemId.Pistol, rounds: 4)), (Backpack, Of(ItemId.BackpackTier3)), (24, Of(ItemId.Scrap, 10)));
            ItemStack[] saved = original.Slots.ToArray();

            Assert.That(Inventory.TryRestore(saved, out Inventory restored), Is.True);
            saved[0] = default;

            Assert.That(restored.Slots, Is.EqualTo(original.Slots));
        }

        [Test]
        public void Restore_PadsAShortList()
        {
            Assert.That(Inventory.TryRestore(new[] { Of(ItemId.Pistol) }, out Inventory inventory), Is.True);

            Assert.That(inventory.Slots.Count, Is.EqualTo(25));
            Assert.That(inventory.Slots[0], Is.EqualTo(Of(ItemId.Pistol)));
        }

        [Test]
        public void Restore_RefusesNoList_AndATooLongOne()
        {
            Assert.That(Inventory.TryRestore(null, out Inventory inventory), Is.False);
            Assert.That(inventory, Is.Null);
            Assert.That(Inventory.TryRestore(new ItemStack[26], out inventory), Is.False);
            Assert.That(inventory, Is.Null);
        }

        [Test]
        public void HasRoomFor_AgreesWithAdd()
        {
            Inventory full = With(Rings(First, 6));
            Inventory oneShort = With(Rings(First, 5, (First + 5, Of(ItemId.PowerRemnant, 4))));

            AssertRoom(full, Of(ItemId.PowerRemnant), false);
            AssertRoom(oneShort, Of(ItemId.PowerRemnant), true);
            AssertRoom(oneShort, Of(ItemId.PowerRemnant, 2), false);
            AssertRoom(oneShort, Of(ItemId.HeraldRemnant), false);
            AssertRoom(oneShort, Of(ItemId.PowerRemnant, isFree: true), false);
            AssertRoom(new Inventory(), Of(ItemId.PowerRemnant, 30), true);
            AssertRoom(new Inventory(), Of(ItemId.PowerRemnant, 31), false);
        }

        private static void AssertRoom(Inventory inventory, ItemStack stack, bool expected)
        {
            Assert.That(inventory.HasRoomFor(stack), Is.EqualTo(expected), stack.ToString());

            // Add changes what it is given, so it runs on a copy.
            Assert.That(Inventory.TryRestore(inventory.Slots, out Inventory copy), Is.True);
            Assert.That(copy.Add(stack).IsEmpty, Is.EqualTo(expected), $"Add disagrees on {stack}.");
        }

        [Test]
        public void HasRoomFor_IgnoresTheSafePocket()
        {
            Assert.That(With(Rings(First, 6, (Pocket, Of(ItemId.Bandage)))).HasRoomFor(Of(ItemId.Bandage)), Is.False);
        }

        [Test]
        public void CountOfAFamily_CoversEverythingCarried_AndAnEmptyCopyHoldsNothing()
        {
            Inventory inventory = With(
                (Pocket, Of(ItemId.ThroneRemnant)), (First, Of(ItemId.PowerRemnant, 3)), (First + 1, Of(ItemId.Scrap, 5)));

            Assert.That(Inventory.CountOf(inventory.Slots, LootFamily.ChoirRemnants), Is.EqualTo(4));
            Assert.That(Inventory.CountOf(new ItemStack[0], LootFamily.ChoirRemnants), Is.EqualTo(0));
            Assert.That(Inventory.CountOf(new ItemStack[0], ItemId.Scrap), Is.EqualTo(0));
        }

        private static IEnumerable<ItemStack> InvalidContents => InvalidStacks.Where(stack => !stack.IsEmpty);

        [TestCaseSource(nameof(InvalidContents))]
        public void Restore_RefusesAnInvalidStack(ItemStack stack)
        {
            var slots = new ItemStack[InventorySlots.Count];
            slots[First] = stack;

            Assert.That(Inventory.TryRestore(slots, out Inventory inventory), Is.False);
            Assert.That(inventory, Is.Null);
        }

        [TestCase(First, ItemId.Scrap, 11)]
        [TestCase(First, ItemId.Pistol, 2)]
        [TestCase(0, ItemId.Scrap, 1)]
        [TestCase(0, ItemId.ShieldTier1, 1)]
        [TestCase(InventorySlots.Backpack, ItemId.Pistol, 1)]
        [TestCase(Pocket, ItemId.Pistol, 1)]
        [TestCase(First + 6, ItemId.Scrap, 1)]
        public void Restore_RefusesAStackThatBreaksASlotRule(int slot, ItemId id, int count)
        {
            var slots = new ItemStack[InventorySlots.Count];
            slots[slot] = Of(id, count);

            Assert.That(Inventory.TryRestore(slots, out Inventory inventory), Is.False);
            Assert.That(inventory, Is.Null);
        }
    }
}
