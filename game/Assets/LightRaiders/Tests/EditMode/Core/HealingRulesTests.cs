using LightRaiders.Core;
using NUnit.Framework;

namespace LightRaiders.Tests
{
    public sealed class HealingRulesTests
    {
        [TestCase(1, 1, 1, ItemId.Bandage)]
        [TestCase(30, 1, 1, ItemId.Bandage)]
        [TestCase(31, 1, 1, ItemId.Medkit)]
        [TestCase(31, 1, 0, ItemId.Bandage)]
        [TestCase(1, 0, 1, ItemId.Medkit)]
        [TestCase(99, 0, 0, ItemId.None)]
        [TestCase(0, 1, 1, ItemId.None)]
        public void Healing_PicksTheItem(int missingHealth, int bandages, int medkits, ItemId expected)
        {
            var inventory = new Inventory();
            if (bandages > 0)
                inventory.Add(new ItemStack(ItemId.Bandage, bandages));
            if (medkits > 0)
                inventory.Add(new ItemStack(ItemId.Medkit, medkits));

            Assert.That(HealingRules.Choose(inventory.Slots, missingHealth), Is.EqualTo(expected));
        }
    }
}
