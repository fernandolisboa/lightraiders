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
    }
}
