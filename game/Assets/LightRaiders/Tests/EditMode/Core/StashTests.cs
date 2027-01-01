using System;
using System.Collections.Generic;
using System.Linq;
using LightRaiders.Core;
using NUnit.Framework;

namespace LightRaiders.Tests
{
    public sealed class StashTests
    {
        private static Stash With(params ItemStack[] stacks)
        {
            var stash = new Stash();
            foreach (ItemStack stack in stacks)
                stash.Add(stack);
            return stash;
        }

        private static ItemStack Of(ItemId id, int count = 1, int rounds = 0) => new ItemStack(id, count, rounds);

        [Test]
        public void Add_FillsThePartialStack_ThenOpensSlots()
        {
            Stash stash = With(Of(ItemId.Scrap, 8), Of(ItemId.GoldRing), Of(ItemId.Scrap, 15));

            Assert.That(stash.Slots, Is.EqualTo(new[] { Of(ItemId.Scrap, 10), Of(ItemId.GoldRing), Of(ItemId.Scrap, 10), Of(ItemId.Scrap, 3) }));
            Assert.That(stash.CountOf(ItemId.Scrap), Is.EqualTo(23));
        }

        [Test]
        public void Add_KeepsTheRoundsOfAGun()
        {
            Assert.That(With(Of(ItemId.Smg, rounds: 17)).Slots, Is.EqualTo(new[] { Of(ItemId.Smg, rounds: 17) }));
        }

        [Test]
        public void Add_StoresAGunCold()
        {
            Stash stash = With(new ItemStack(ItemId.BeamProjector, heat: new WeaponHeat(WeaponHeat.Full, 1000)));

            Assert.That(stash.Slots, Is.EqualTo(new[] { new ItemStack(ItemId.BeamProjector) }));
        }

        [Test]
        public void Add_AcceptsBeyondTheCapacity()
        {
            var stash = new Stash();
            for (int i = 0; i < 80; i++)
                stash.Add(Of(ItemId.GoldRing));
            Assert.That(stash.IsOverCapacity, Is.False);

            stash.Add(Of(ItemId.GoldRing));

            Assert.That(stash.Slots.Count, Is.EqualTo(81));
            Assert.That(stash.IsOverCapacity, Is.True);
        }

        [Test]
        public void Add_ThrowsForWhatIsNotAnItem_AndForTheFreeKit()
        {
            var stash = new Stash();

            Assert.That(() => stash.Add(default), Throws.ArgumentException);
            Assert.That(() => stash.Add(Of(ItemId.Scrap, -1)), Throws.ArgumentException);
            Assert.That(() => stash.Add(new ItemStack(ItemId.Pistol, isFree: true)), Throws.ArgumentException);
            Assert.That(stash.Slots, Is.Empty);
        }

        [Test]
        public void TryTake_SpansSlots_AndLeavesOnePartialStack()
        {
            Stash stash = With(Of(ItemId.Scrap, 23), Of(ItemId.Fabric, 4));

            IReadOnlyList<ItemStack> slots = stash.Slots;

            Assert.That(stash.TryTake(Of(ItemId.Scrap, 14), Of(ItemId.Fabric, 4)), Is.True);

            Assert.That(slots, Is.EqualTo(new[] { Of(ItemId.Scrap, 9) }));
        }

        [Test]
        public void TryTake_TakesAllOrNothing()
        {
            Stash stash = With(Of(ItemId.Scrap, 23), Of(ItemId.Fabric, 4));
            ItemStack[] before = stash.Slots.ToArray();

            Assert.That(stash.TryTake(Of(ItemId.Scrap, 14), Of(ItemId.Fabric, 5)), Is.False);
            Assert.That(stash.TryTake(Of(ItemId.Scrap, 20), Of(ItemId.Scrap, 20)), Is.False, "the same item twice");

            Assert.That(stash.Slots, Is.EqualTo(before));
        }

        [Test]
        public void TryTake_RefusesAGunWithOtherRounds_AndWhatIsNotAnItem()
        {
            Stash stash = With(Of(ItemId.Smg, rounds: 17), Of(ItemId.Scrap, 3));

            Assert.That(stash.TryTake(Of(ItemId.Smg, rounds: 30)), Is.False);
            Assert.That(stash.TryTake(new ItemStack(ItemId.Scrap, isFree: true)), Is.False);
            Assert.That(stash.TryTake(Of(ItemId.Scrap, -3)), Is.False);
            Assert.That(stash.TryTake(Of(ItemId.Smg, rounds: 17)), Is.True);
        }

        [Test]
        public void Lumens_AreEarned_AndSpentOnlyIfThereAreEnough()
        {
            var lumens = new LumenBalance(100);
            lumens.Earn(50);

            Assert.That(lumens.TrySpend(151), Is.False);
            Assert.That(lumens.Amount, Is.EqualTo(150));
            Assert.That(lumens.TrySpend(150), Is.True);
            Assert.That(lumens.Amount, Is.EqualTo(0));
        }

        [Test]
        public void Lumens_AreNeverNegative()
        {
            var lumens = new LumenBalance(100);

            Assert.That(() => new LumenBalance(-1), Throws.InstanceOf<ArgumentOutOfRangeException>());
            Assert.That(() => lumens.Earn(-1), Throws.InstanceOf<ArgumentOutOfRangeException>());
            Assert.That(() => lumens.TrySpend(-1), Throws.InstanceOf<ArgumentOutOfRangeException>());
            Assert.That(lumens.Amount, Is.EqualTo(100));
        }
    }
}
