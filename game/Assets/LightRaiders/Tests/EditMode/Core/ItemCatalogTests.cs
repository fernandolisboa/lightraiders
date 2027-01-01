using System;
using System.Linq;
using LightRaiders.Core;
using NUnit.Framework;

namespace LightRaiders.Tests
{
    public sealed class ItemCatalogTests
    {
        private static readonly (ItemId Id, int Number)[] Numbers =
        {
            (ItemId.None, 0),
            (ItemId.Scrap, 1), (ItemId.Fabric, 2), (ItemId.Chemicals, 3), (ItemId.Electronics, 4), (ItemId.Alloy, 5),
            (ItemId.Wristwatch, 20), (ItemId.Camera, 21), (ItemId.MusicBox, 22), (ItemId.GoldRing, 23),
            (ItemId.Pistol, 40), (ItemId.Smg, 41), (ItemId.Shotgun, 42), (ItemId.AssaultRifle, 43),
            (ItemId.MarksmanRifle, 44), (ItemId.BoltCaster, 45), (ItemId.BeamProjector, 46),
            (ItemId.ShieldTier1, 60), (ItemId.ShieldTier2, 61), (ItemId.ShieldTier3, 62),
            (ItemId.BackpackTier1, 70), (ItemId.BackpackTier2, 71), (ItemId.BackpackTier3, 72),
            (ItemId.ShieldCell, 80), (ItemId.Bandage, 81), (ItemId.Medkit, 82), (ItemId.LightAmmo, 83),
            (ItemId.HeavyAmmo, 84), (ItemId.HatchKey, 85),
            (ItemId.ChoristerRemnant, 100), (ItemId.PowerRemnant, 101), (ItemId.HeraldRemnant, 102),
            (ItemId.DominionRemnant, 103), (ItemId.ThroneRemnant, 104),
            (ItemId.WaygateRelic, 120), (ItemId.SilenceRelic, 121)
        };

        private static ItemId[] AllIds => ((ItemId[])Enum.GetValues(typeof(ItemId))).Where(id => id != ItemId.None).ToArray();

        [Test]
        public void EveryItem_HasExactlyOneDefinition()
        {
            Assert.That(ItemCatalog.All.Select(item => item.Id), Is.EquivalentTo(AllIds));
            foreach (ItemId id in AllIds)
                Assert.That(ItemCatalog.Get(id).Id, Is.EqualTo(id));
        }

        [Test]
        public void TheNumberOfAnItem_NeverChanges()
        {
            Assert.That(Numbers.Select(pair => pair.Id), Is.EquivalentTo((ItemId[])Enum.GetValues(typeof(ItemId))));
            foreach ((ItemId id, int number) in Numbers)
                Assert.That((int)id, Is.EqualTo(number), id.ToString());
        }

        [TestCase(LootFamily.Materials, new[] { ItemId.Scrap, ItemId.Fabric, ItemId.Chemicals, ItemId.Electronics, ItemId.Alloy })]
        [TestCase(LootFamily.Valuables, new[] { ItemId.Wristwatch, ItemId.Camera, ItemId.MusicBox, ItemId.GoldRing })]
        [TestCase(LootFamily.Equipment, new[]
        {
            ItemId.Pistol, ItemId.Smg, ItemId.Shotgun, ItemId.AssaultRifle, ItemId.MarksmanRifle, ItemId.BoltCaster,
            ItemId.BeamProjector, ItemId.ShieldTier1, ItemId.ShieldTier2, ItemId.ShieldTier3, ItemId.BackpackTier1,
            ItemId.BackpackTier2, ItemId.BackpackTier3
        })]
        [TestCase(LootFamily.Consumables, new[]
        {
            ItemId.ShieldCell, ItemId.Bandage, ItemId.Medkit, ItemId.LightAmmo, ItemId.HeavyAmmo, ItemId.HatchKey
        })]
        [TestCase(LootFamily.ChoirRemnants, new[]
        {
            ItemId.ChoristerRemnant, ItemId.PowerRemnant, ItemId.HeraldRemnant, ItemId.DominionRemnant, ItemId.ThroneRemnant
        })]
        [TestCase(LootFamily.Relics, new[] { ItemId.WaygateRelic, ItemId.SilenceRelic })]
        public void AFamily_HoldsThePrdsItems(LootFamily family, ItemId[] ids)
        {
            Assert.That(ItemCatalog.All.Where(item => item.Family == family).Select(item => item.Id), Is.EquivalentTo(ids));
        }

        [TestCase(ItemId.Scrap, 10)]
        [TestCase(ItemId.Fabric, 10)]
        [TestCase(ItemId.Chemicals, 10)]
        [TestCase(ItemId.Electronics, 10)]
        [TestCase(ItemId.Alloy, 5)]
        [TestCase(ItemId.Wristwatch, 1)]
        [TestCase(ItemId.HatchKey, 1)]
        [TestCase(ItemId.ShieldCell, 4)]
        [TestCase(ItemId.Bandage, 4)]
        [TestCase(ItemId.Medkit, 2)]
        [TestCase(ItemId.LightAmmo, 60)]
        [TestCase(ItemId.HeavyAmmo, 40)]
        [TestCase(ItemId.ChoristerRemnant, 5)]
        [TestCase(ItemId.ThroneRemnant, 5)]
        public void AStack_HasItsSize(ItemId id, int size)
        {
            Assert.That(ItemCatalog.Get(id).StackSize, Is.EqualTo(size));
        }

        [TestCase(ItemId.Pistol, 12)]
        [TestCase(ItemId.Smg, 30)]
        [TestCase(ItemId.Shotgun, 6)]
        [TestCase(ItemId.AssaultRifle, 30)]
        [TestCase(ItemId.MarksmanRifle, 8)]
        [TestCase(ItemId.BoltCaster, 0)]
        [TestCase(ItemId.BeamProjector, 0)]
        public void AWeapon_HasItsMagazine(ItemId id, int rounds)
        {
            Assert.That(ItemCatalog.Get(id).Magazine, Is.EqualTo(rounds));
            Assert.That(ItemCatalog.Get(id).Worn, Is.EqualTo(WornKind.Weapon));
        }

        [TestCase(ItemId.Wristwatch, 40)]
        [TestCase(ItemId.Camera, 80)]
        [TestCase(ItemId.MusicBox, 150)]
        [TestCase(ItemId.GoldRing, 300)]
        public void AValuable_IsWorthItsLumens(ItemId id, int lumens)
        {
            Assert.That(ItemCatalog.Get(id).Value, Is.EqualTo(lumens));
        }

        [Test]
        public void OnlyValuables_HaveAValue()
        {
            foreach (ItemDefinition item in ItemCatalog.All)
                Assert.That(item.Value > 0, Is.EqualTo(item.Family == LootFamily.Valuables), item.Id.ToString());
        }

        [TestCase(ItemId.BackpackTier1, 10)]
        [TestCase(ItemId.BackpackTier2, 14)]
        [TestCase(ItemId.BackpackTier3, 18)]
        public void ABackpack_GivesItsCarriedSlots(ItemId id, int slots)
        {
            Assert.That(ItemCatalog.Get(id).CarriedSlots, Is.EqualTo(slots));
            Assert.That(ItemCatalog.Get(id).Worn, Is.EqualTo(WornKind.Backpack));
        }

        [TestCase(ItemId.ShieldTier1, 50)]
        [TestCase(ItemId.ShieldTier2, 75)]
        [TestCase(ItemId.ShieldTier3, 100)]
        public void AShield_HasItsSize(ItemId id, int points)
        {
            Assert.That(ItemCatalog.Get(id).ShieldPoints, Is.EqualTo(points));
        }

        [Test]
        public void OnlyShields_HaveShieldPoints()
        {
            foreach (ItemDefinition item in ItemCatalog.All)
                Assert.That(item.ShieldPoints > 0, Is.EqualTo(item.Worn == WornKind.Shield), item.Id.ToString());
        }

        [TestCase(ItemId.ShieldCell, 0, 45u)]
        [TestCase(ItemId.Bandage, 30, 90u)]
        [TestCase(ItemId.Medkit, 100, 180u)]
        [TestCase(ItemId.Scrap, 0, 0u)]
        public void AnItem_HealsAndTakesItsTime(ItemId id, int heals, uint ticksAt30PerSecond)
        {
            Assert.That(ItemCatalog.Get(id).Heals, Is.EqualTo(heals));
            Assert.That(ItemCatalog.Get(id).UseTicks(30), Is.EqualTo(ticksAt30PerSecond));
        }

        [TestCase(ItemId.ShieldTier1, WornKind.Shield)]
        [TestCase(ItemId.ShieldTier3, WornKind.Shield)]
        [TestCase(ItemId.WaygateRelic, WornKind.Relic)]
        [TestCase(ItemId.SilenceRelic, WornKind.Relic)]
        [TestCase(ItemId.ShieldCell, WornKind.None)]
        public void AnItem_IsWornWhereItBelongs(ItemId id, WornKind worn)
        {
            Assert.That(ItemCatalog.Get(id).Worn, Is.EqualTo(worn));
        }

        [Test]
        public void WhatCanBeWorn_DoesNotStack()
        {
            foreach (ItemDefinition item in ItemCatalog.All.Where(item => item.Worn != WornKind.None))
                Assert.That(item.StackSize, Is.EqualTo(1), item.Id.ToString());
        }

        [TestCase(ItemId.None)]
        [TestCase((ItemId)6)]
        [TestCase((ItemId)255)]
        public void AnUnknownId_HasNoDefinition(ItemId id)
        {
            Assert.That(ItemCatalog.TryGet(id, out ItemDefinition definition), Is.False);
            Assert.That(definition, Is.Null);
            Assert.That(() => ItemCatalog.Get(id), Throws.InstanceOf<ArgumentException>());
        }
    }
}
