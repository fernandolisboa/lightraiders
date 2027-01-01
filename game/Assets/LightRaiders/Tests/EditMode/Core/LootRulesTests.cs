using System;
using System.Collections.Generic;
using System.Linq;
using LightRaiders.Core;
using NUnit.Framework;

namespace LightRaiders.Tests
{
    public sealed class LootRulesTests
    {
        private const int Rolls = 100000;

        /* Five standard errors at worst (p = 0.5): a fixed seed keeps the run repeatable anyway. */
        private const double Tolerance = 0.008;

        private static readonly LayerKind[] Places = (LayerKind[])Enum.GetValues(typeof(LayerKind));

        private static readonly ChoirRank[] Ranks = (ChoirRank[])Enum.GetValues(typeof(ChoirRank));

        [Test]
        public void TheSameSeed_GivesTheSameLoot()
        {
            Assert.That(RollEverything(7), Is.EqualTo(RollEverything(7)));
            Assert.That(RollEverything(7), Is.Not.EqualTo(RollEverything(8)));
        }

        [Test]
        public void EveryTable_AddsUpTo100AndGivesStacksThatFitASlot()
        {
            foreach (LayerKind place in Places)
            {
                LootTable table = LootTuning.Container(place);
                Assert.That(table.Entries.Sum(entry => entry.Percent), Is.EqualTo(100), place.ToString());
                Assert.That(table.Entries.Select(entry => entry.Item), Is.Unique, place.ToString());

                foreach (LootEntry entry in table.Entries)
                {
                    Assert.That(entry.Percent, Is.GreaterThan(0), entry.Item.ToString());
                    Assert.That(entry.Min, Is.InRange(1, entry.Max), entry.Item.ToString());
                    Assert.That(entry.Max, Is.LessThanOrEqualTo(ItemCatalog.Get(entry.Item).StackSize), entry.Item.ToString());
                }
            }
        }

        [TestCase(LayerKind.Surface)]
        [TestCase(LayerKind.SmallInterior)]
        [TestCase(LayerKind.LargeInterior)]
        [TestCase(LayerKind.Undercroft)]
        public void Containers_HoldEachItemAtItsStatedOdds(LayerKind place)
        {
            LootTable table = LootTuning.Container(place);
            var random = new Random(1);
            var holding = new Dictionary<ItemId, int>();
            var total = new Dictionary<ItemId, long>();

            for (int roll = 0; roll < Rolls; roll++)
            {
                IReadOnlyList<ItemStack> loot = LootRules.Container(place, random);
                Assert.That(loot.Count, Is.InRange(1, table.Draws));
                foreach (ItemStack stack in loot)
                    Assert.That(StackRules.IsValid(stack) && !stack.IsFree, Is.True, stack.ToString());
                foreach (IGrouping<ItemId, ItemStack> item in loot.GroupBy(stack => stack.Id))
                {
                    holding.TryGetValue(item.Key, out int containers);
                    holding[item.Key] = containers + 1;
                    total.TryGetValue(item.Key, out long count);
                    int sum = item.Sum(stack => stack.Count);
                    total[item.Key] = count + sum;

                    // Draws of one item are merged: no more stacks than its count needs.
                    int stackSize = ItemCatalog.Get(item.Key).StackSize;
                    Assert.That(item.Count(), Is.EqualTo((sum + stackSize - 1) / stackSize), item.Key.ToString());
                }
            }

            Assert.That(holding.Keys, Is.EquivalentTo(table.Entries.Select(entry => entry.Item)));
            foreach (LootEntry entry in table.Entries)
            {
                double odds = AtLeastOne(entry.Percent, table.Draws);
                Assert.That(holding[entry.Item] / (double)Rolls, Is.EqualTo(odds).Within(Tolerance), entry.Item.ToString());

                double mean = table.Draws * entry.Percent / 100.0 * (entry.Min + entry.Max) / 2.0;
                Assert.That(total[entry.Item] / (double)Rolls, Is.EqualTo(mean).Within(mean * 0.05), entry.Item.ToString());
            }
        }

        [Test]
        public void AFoundGun_IsLoaded()
        {
            var random = new Random(2);
            ItemStack[] guns = Enumerable.Range(0, 1000)
                .SelectMany(_ => LootRules.Container(LayerKind.LargeInterior, random))
                .Where(stack => ItemCatalog.Get(stack.Id).Worn == WornKind.Weapon)
                .ToArray();

            Assert.That(guns, Is.Not.Empty);
            foreach (ItemStack gun in guns)
                Assert.That(gun.Rounds, Is.EqualTo(ItemCatalog.Get(gun.Id).Magazine), gun.ToString());
        }

        /* Only Valuables have a value until prices exist (#84). */
        [Test]
        public void RiskierPlaces_AreWorthMoreOnAverage()
        {
            double surface = AverageValue(LayerKind.Surface);
            double small = AverageValue(LayerKind.SmallInterior);

            Assert.That(small, Is.GreaterThan(surface));
            Assert.That(AverageValue(LayerKind.LargeInterior), Is.GreaterThan(small));
            Assert.That(AverageValue(LayerKind.Undercroft), Is.GreaterThan(small));
        }

        [TestCase(ItemId.HatchKey)]
        [TestCase(ItemId.Alloy)]
        [TestCase(ItemId.GoldRing)]
        public void TheUndercroft_HasTheBestOdds(ItemId item)
        {
            double undercroft = Odds(LayerKind.Undercroft, item);

            foreach (LayerKind place in Places.Where(place => place != LayerKind.Undercroft))
                Assert.That(Odds(place, item), Is.LessThan(undercroft), place.ToString());
        }

        [TestCase(ChoirRank.Chorister, ItemId.ChoristerRemnant, 0.1)]
        [TestCase(ChoirRank.Power, ItemId.PowerRemnant, 1)]
        [TestCase(ChoirRank.Herald, ItemId.HeraldRemnant, 1)]
        [TestCase(ChoirRank.Dominion, ItemId.DominionRemnant, 1)]
        [TestCase(ChoirRank.Throne, ItemId.ThroneRemnant, 1)]
        public void EachRank_DropsItsOwnRemnant(ChoirRank rank, ItemId remnant, double chance)
        {
            Dictionary<ItemId, int> drops = CorpseDrops(rank);

            Assert.That(drops.Keys.Where(id => ItemCatalog.Get(id).Family == LootFamily.ChoirRemnants), Is.EqualTo(new[] { remnant }));
            Assert.That(drops[remnant] / (double)Rolls, Is.EqualTo(chance).Within(Tolerance));
        }

        [TestCase(ChoirRank.Dominion, ItemId.WaygateRelic, 0.1)]
        [TestCase(ChoirRank.Throne, ItemId.SilenceRelic, 1)]
        public void AnEliteRank_DropsItsRelic(ChoirRank rank, ItemId relic, double chance)
        {
            Dictionary<ItemId, int> drops = CorpseDrops(rank);

            Assert.That(drops[relic] / (double)Rolls, Is.EqualTo(chance).Within(Tolerance));
        }

        [TestCase(ChoirRank.Chorister)]
        [TestCase(ChoirRank.Power)]
        [TestCase(ChoirRank.Herald)]
        public void ALesserRank_DropsNoRelic(ChoirRank rank) =>
            Assert.That(CorpseDrops(rank).Keys.Where(id => ItemCatalog.Get(id).Family == LootFamily.Relics), Is.Empty);

        private static Dictionary<ItemId, int> CorpseDrops(ChoirRank rank)
        {
            var random = new Random(3);
            return Enumerable.Range(0, Rolls)
                .SelectMany(_ => LootRules.Corpse(rank, random))
                .GroupBy(stack => stack.Id)
                .ToDictionary(item => item.Key, item => item.Sum(stack => stack.Count));
        }

        private static ItemStack[] RollEverything(int seed)
        {
            var random = new Random(seed);
            return Enumerable.Range(0, 20)
                .SelectMany(_ => Places.SelectMany(place => LootRules.Container(place, random))
                    .Concat(Ranks.SelectMany(rank => LootRules.Corpse(rank, random))))
                .ToArray();
        }

        private static double AverageValue(LayerKind place)
        {
            var random = new Random(4);
            return Enumerable.Range(0, Rolls)
                .Average(_ => (double)LootRules.Container(place, random).Sum(stack => ItemCatalog.Get(stack.Id).Value * stack.Count));
        }

        private static double Odds(LayerKind place, ItemId item)
        {
            LootTable table = LootTuning.Container(place);
            int percent = table.Entries.Where(entry => entry.Item == item).Sum(entry => entry.Percent);
            return AtLeastOne(percent, table.Draws);
        }

        private static double AtLeastOne(int percent, int draws) => 1 - Math.Pow(1 - percent / 100.0, draws);
    }
}
