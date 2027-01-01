using System;
using System.Collections.Generic;
using System.Linq;
using LightRaiders.Core;
using NUnit.Framework;

namespace LightRaiders.Tests
{
    public sealed class LoadoutsTests
    {
        /// <summary>The free kit, and things that are not free, some of them in the Safe Pocket.</summary>
        private static readonly IReadOnlyList<ItemStack> Carrying = CreateCarrying();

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
        public void WithFreeKit_AnEmptyLoadout_IsTheFreeKit()
        {
            Assert.That(Loadouts.WithFreeKit(new Inventory()), Is.EqualTo(Loadouts.FreeKit));
        }

        [Test]
        public void WithFreeKit_FillsInOnlyWhatIsMissing()
        {
            var smg = new ItemStack(ItemId.Smg, rounds: 3);
            var shield = new ItemStack(ItemId.ShieldTier2);
            var cell = new ItemStack(ItemId.ShieldCell, 2);

            Assert.That(FreeWith((InventorySlots.FirstWeapon + 1, smg)), Is.EquivalentTo(new[] { ItemId.ShieldTier1, ItemId.ShieldCell }));
            Assert.That(FreeWith((InventorySlots.Shield, shield)), Is.EquivalentTo(new[] { ItemId.Pistol, ItemId.LightAmmo, ItemId.ShieldCell }));
            Assert.That(FreeWith((InventorySlots.FirstSafePocket, cell)), Is.EquivalentTo(new[] { ItemId.Pistol, ItemId.LightAmmo, ItemId.ShieldTier1 }));
            Assert.That(
                FreeWith((InventorySlots.FirstWeapon, smg), (InventorySlots.Shield, shield), (InventorySlots.FirstCarried, cell)), Is.Empty);
        }

        [Test]
        public void WithFreeKit_KeepsWhatWasBrought_AndLeavesOutWhatFindsNoSlot()
        {
            (int, ItemStack)[] full = Enumerable.Range(InventorySlots.FirstCarried, InventorySlots.BaseCarried)
                .Select(slot => (slot, new ItemStack(ItemId.GoldRing)))
                .ToArray();

            Assert.That(FreeWith(full), Is.EquivalentTo(new[] { ItemId.Pistol, ItemId.ShieldTier1 }));
        }

        [Test]
        public void AfterDeath_IsTheFreeKit_AndWhatTheSafePocketHeld()
        {
            ItemStack[] died = Carrying.ToArray();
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
                Inventory.TryRestore(Carrying, out Inventory raider);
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

        private static ItemStack[] CreateCarrying()
        {
            ItemStack[] slots = Loadouts.FreeKit.ToArray();
            slots[InventorySlots.FirstWeapon + 1] = new ItemStack(ItemId.Smg, rounds: 30);
            slots[InventorySlots.FirstCarried + 2] = new ItemStack(ItemId.ShieldCell, 3);
            slots[InventorySlots.FirstSafePocket] = new ItemStack(ItemId.Bandage, 2);
            slots[InventorySlots.FirstSafePocket + 1] = new ItemStack(ItemId.HatchKey);
            return slots;
        }

        /// <summary>The free items that come with a loadout, after checking that the rest is still where it was.</summary>
        private static ItemId[] FreeWith(params (int Slot, ItemStack Stack)[] brought)
        {
            var slots = new ItemStack[InventorySlots.Count];
            foreach ((int slot, ItemStack stack) in brought)
                slots[slot] = stack;
            Assert.That(Inventory.TryRestore(slots, out Inventory loadout), Is.True);

            IReadOnlyList<ItemStack> entering = Loadouts.WithFreeKit(loadout);

            Assert.That(Inventory.TryRestore(entering, out _), Is.True);
            Assert.That(entering.Select(stack => stack.IsFree ? default : stack), Is.EqualTo(slots));
            return entering.Where(stack => stack.IsFree).Select(stack => stack.Id).ToArray();
        }

        private static Dictionary<ItemId, int> Owned(Inventory raider, LootPile ground) =>
            raider.Slots.Concat(ground.Slots)
                .Where(stack => !stack.IsEmpty && !stack.IsFree)
                .GroupBy(stack => stack.Id)
                .ToDictionary(group => group.Key, group => group.Sum(stack => stack.Count));
    }
}
