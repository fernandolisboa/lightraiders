using System;
using System.Collections.Generic;
using System.Linq;
using LightRaiders.Core;
using NUnit.Framework;

namespace LightRaiders.Tests
{
    public sealed class LoadoutsTests
    {
        [Test]
        public void TheFreeKit_IsAPistolWith36Rounds_AShieldAndAShieldCell_AllFree()
        {
            Assert.That(Inventory.TryRestore(Loadouts.FreeKit, out Inventory kit), Is.True);

            Assert.That(kit.Slots[InventorySlots.FirstWeapon].Id, Is.EqualTo(ItemId.Pistol));
            Assert.That(kit.Slots[InventorySlots.FirstWeapon].Rounds + kit.CountOf(ItemId.LightAmmo), Is.EqualTo(36));
            Assert.That(kit.Slots[InventorySlots.Shield].Id, Is.EqualTo(ItemId.ShieldTier1));
            Assert.That(kit.CountOf(ItemId.ShieldCell), Is.EqualTo(1));
            Assert.That(kit.Slots.Where(stack => !stack.IsEmpty).Select(stack => stack.IsFree), Is.All.True);
            Assert.That(kit.Slots.Count(stack => !stack.IsEmpty), Is.EqualTo(4));
        }

        [Test]
        public void TheTestLoadout_AddsALoadedSmg_ShieldCells_BandagesAndAHatchKey_ToTheFreeKit()
        {
            Assert.That(Inventory.TryRestore(Loadouts.Test, out Inventory loadout), Is.True);

            Assert.That(loadout.Slots.Where(stack => stack.IsFree), Is.EquivalentTo(Loadouts.FreeKit.Where(stack => !stack.IsEmpty)));
            Assert.That(
                loadout.Slots.Where(stack => !stack.IsEmpty && !stack.IsFree),
                Is.EquivalentTo(new[]
                {
                    new ItemStack(ItemId.Smg, rounds: 30), new ItemStack(ItemId.ShieldCell, 3), new ItemStack(ItemId.Bandage, 2),
                    new ItemStack(ItemId.HatchKey)
                }));
        }

        [Test]
        public void AfterDeath_IsTheFreeKit_AndWhatTheSafePocketHeld()
        {
            ItemStack[] died = Loadouts.Test.ToArray();
            died[InventorySlots.FirstWeapon] = new ItemStack(ItemId.Smg, rounds: 30);

            ItemStack[] expected = Loadouts.FreeKit.ToArray();
            expected[InventorySlots.FirstSafePocket] = new ItemStack(ItemId.Bandage, 2);
            expected[InventorySlots.FirstSafePocket + 1] = new ItemStack(ItemId.HatchKey);

            Assert.That(Loadouts.AfterDeath(died), Is.EqualTo(expected));
        }

        /// <summary>A Raider who dies on purpose, over and over, with everything they could do in between.</summary>
        [Test]
        public void DyingRepeatedly_CreatesNothing_AndLosesNothingThatIsNotFree()
        {
            int pocketedFree = 0;
            for (int seed = 0; seed < 100; seed++)
            {
                var random = new Random(seed);
                Inventory.TryRestore(Loadouts.Test, out Inventory raider);
                var ground = new LootPile();
                ground.Add(new ItemStack(ItemId.BackpackTier2));
                Dictionary<ItemId, int> owned = Owned(raider, ground);

                for (int death = 0; death < 20; death++)
                {
                    for (int step = 0; step < 30; step++)
                    {
                        int slot = random.Next(InventorySlots.Count);
                        switch (random.Next(4))
                        {
                            case 0:
                                int from = random.Next(ground.Slots.Count);
                                ground.TakeInto(raider, from, ground.Slots[from].Id);
                                break;
                            case 1:
                                raider.Drop(slot, random.Next(2) == 0, out ItemStack dropped);
                                if (!dropped.IsEmpty)
                                    ground.Add(dropped);
                                break;
                            case 2:
                                raider.Equip(slot);
                                break;
                            default:
                                raider.Place(slot, random.Next(InventorySlots.Count));
                                break;
                        }
                    }

                    if (raider.Slots.Where((stack, slot) => stack.IsFree && InventorySlots.IsSafePocket(slot)).Any())
                        pocketedFree++;
                    IReadOnlyList<ItemStack> next = Loadouts.AfterDeath(raider.Slots);
                    foreach (ItemStack left in raider.TakeAllButSafePocket())
                        ground.Add(left);
                    Assert.That(Inventory.TryRestore(next, out raider), Is.True);

                    Assert.That(raider.Slots.Where(stack => stack.IsFree), Is.EquivalentTo(Loadouts.FreeKit.Where(stack => !stack.IsEmpty)));
                    Assert.That(Owned(raider, ground), Is.EquivalentTo(owned), $"seed {seed} death {death}");
                }
            }

            Assert.That(pocketedFree, Is.GreaterThan(0), "No death had a free item in the Safe Pocket.");
        }

        private static Dictionary<ItemId, int> Owned(Inventory raider, LootPile ground) =>
            raider.Slots.Concat(ground.Slots)
                .Where(stack => !stack.IsEmpty && !stack.IsFree)
                .GroupBy(stack => stack.Id)
                .ToDictionary(group => group.Key, group => group.Sum(stack => stack.Count));
    }
}
