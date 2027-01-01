using System;
using System.Collections.Generic;
using System.Linq;
using LightRaiders.Core;
using NUnit.Framework;

namespace LightRaiders.Tests
{
    public sealed class LoadoutPickerTests
    {
        private const int Carried = InventorySlots.FirstCarried;

        private static readonly ItemStack Smg = new ItemStack(ItemId.Smg, rounds: 17);
        private static readonly ItemStack Shotgun = new ItemStack(ItemId.Shotgun, rounds: 2);
        private static readonly ItemStack Ring = new ItemStack(ItemId.GoldRing);

        [Test]
        public void Pick_WearsWhatCanBeWorn_WhileThatSlotIsFree_AndCarriesTheRest()
        {
            var spare = new ItemStack(ItemId.Smg, rounds: 3);
            var picker = new LoadoutPicker(new[] { Smg, Shotgun, spare, new ItemStack(ItemId.BackpackTier1), Ring });

            while (picker.Stash.Count > 0)
                Assert.That(picker.Pick(0), Is.EqualTo(Refusal.None));

            Assert.That(picker.Loadout[InventorySlots.FirstWeapon], Is.EqualTo(Smg));
            Assert.That(picker.Loadout[InventorySlots.FirstWeapon + 1], Is.EqualTo(Shotgun));
            Assert.That(picker.Loadout[InventorySlots.Backpack].Id, Is.EqualTo(ItemId.BackpackTier1));
            Assert.That(picker.Loadout.Skip(Carried).Take(2), Is.EqualTo(new[] { spare, Ring }));
        }

        [Test]
        public void Pick_TakesWhatFits_AndIsRefusedWithoutRoom()
        {
            var picker = new LoadoutPicker(Enumerable.Repeat(Ring, InventorySlots.BaseCarried - 1).Append(new ItemStack(ItemId.Scrap, 14)));
            while (picker.Stash[0] == Ring)
                picker.Pick(0);

            Assert.That(picker.Pick(0), Is.EqualTo(Refusal.None));
            Assert.That(picker.Pick(0), Is.EqualTo(Refusal.NoRoom));

            Assert.That(picker.Stash, Is.EqualTo(new[] { new ItemStack(ItemId.Scrap, 4) }));
            Assert.That(picker.Pick(1), Is.EqualTo(Refusal.NoSuchSlot));
            Assert.That(picker.Pick(-1), Is.EqualTo(Refusal.NoSuchSlot));
        }

        [Test]
        public void PutBack_ReturnsOneOrAll()
        {
            var picker = new LoadoutPicker(new[] { new ItemStack(ItemId.Bandage, 3) });
            picker.Pick(0);

            Assert.That(picker.PutBack(Carried, onlyOne: true), Is.EqualTo(Refusal.None));
            Assert.That(picker.Loadout[Carried].Count, Is.EqualTo(2));
            Assert.That(picker.PutBack(Carried, onlyOne: false), Is.EqualTo(Refusal.None));
            Assert.That(picker.Stash, Is.EqualTo(new[] { new ItemStack(ItemId.Bandage, 3) }));
            Assert.That(picker.PutBack(Carried, onlyOne: false), Is.EqualTo(Refusal.EmptySlot));
        }

        [Test]
        public void Entering_ShowsTheFreeKit_WhichIsNeverPartOfTheLoadout()
        {
            var picker = new LoadoutPicker(new[] { Smg });
            Assert.That(picker.Entering, Is.EqualTo(Loadouts.FreeKit));

            picker.Pick(0);

            Assert.That(picker.Entering[InventorySlots.FirstWeapon], Is.EqualTo(Smg));
            Assert.That(picker.Entering[InventorySlots.Shield].IsFree, Is.True);
            Assert.That(picker.Loadout.Any(stack => stack.IsFree), Is.False);
        }

        /// <summary>Clicking around at random. The server must accept whatever comes out of it.</summary>
        [Test]
        public void AnyPick_KeepsEveryItem_AndIsALoadoutTheServerAccepts()
        {
            ItemStack[] stash =
            {
                Smg, Shotgun, Ring, new ItemStack(ItemId.BackpackTier1), new ItemStack(ItemId.BackpackTier3),
                new ItemStack(ItemId.ShieldTier2), new ItemStack(ItemId.LightAmmo, 130), new ItemStack(ItemId.Bandage, 9),
                new ItemStack(ItemId.HatchKey), new ItemStack(ItemId.Scrap, 35)
            };
            for (int seed = 0; seed < 200; seed++)
            {
                var random = new Random(seed);
                var picker = new LoadoutPicker(stash);
                Dictionary<ItemStack, int> owned = Counts(picker.Stash);
                for (int step = 0; step < 60; step++)
                {
                    int slot = random.Next(InventorySlots.Count);
                    switch (random.Next(4))
                    {
                        case 0: picker.PutBack(slot, random.Next(2) == 0); break;
                        case 1: picker.Place(slot, random.Next(InventorySlots.Count)); break;
                        default: picker.Pick(random.Next(picker.Stash.Count + 1)); break;
                    }

                    Assert.That(Counts(picker.Stash.Concat(picker.Loadout)), Is.EquivalentTo(owned), $"seed {seed} step {step}");
                }

                var profile = new Profile();
                foreach (ItemStack stack in stash)
                    profile.Stash.Add(stack);
                Assert.That(Inventory.TryRestore(picker.Loadout, out Inventory loadout), Is.True);
                Assert.That(profile.StartRaid(loadout, out _), Is.EqualTo(RaidRefusal.None));
            }
        }

        private static Dictionary<ItemStack, int> Counts(IEnumerable<ItemStack> stacks) =>
            stacks.Where(stack => !stack.IsEmpty)
                .GroupBy(stack => stack.WithCount(1))
                .ToDictionary(group => group.Key, group => group.Sum(stack => stack.Count));
    }
}
