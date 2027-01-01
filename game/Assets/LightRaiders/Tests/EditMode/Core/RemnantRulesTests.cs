using System;
using System.Linq;
using LightRaiders.Core;
using NUnit.Framework;

namespace LightRaiders.Tests
{
    public class RemnantRulesTests
    {
        [TestCase(ChoirRank.Power)]
        [TestCase(ChoirRank.Herald)]
        [TestCase(ChoirRank.Dominion)]
        [TestCase(ChoirRank.Throne)]
        public void EveryRankAboveChorister_AlwaysDropsOne(ChoirRank rank)
        {
            var random = new Random(1);
            Assert.That(Enumerable.Range(0, 1000).All(_ => RemnantRules.Drops(rank, random)), Is.True);
        }

        [Test]
        public void AChorister_DropsOneInTen()
        {
            var random = new Random(1);
            int drops = Enumerable.Range(0, 10000).Count(_ => RemnantRules.Drops(ChoirRank.Chorister, random));
            Assert.That(drops, Is.InRange(900, 1100));
        }

        [TestCase(ChoirRank.Chorister, ItemId.ChoristerRemnant)]
        [TestCase(ChoirRank.Power, ItemId.PowerRemnant)]
        [TestCase(ChoirRank.Herald, ItemId.HeraldRemnant)]
        [TestCase(ChoirRank.Dominion, ItemId.DominionRemnant)]
        [TestCase(ChoirRank.Throne, ItemId.ThroneRemnant)]
        public void EveryRank_LeavesItsOwnRemnant(ChoirRank rank, ItemId item)
        {
            Assert.That(RemnantRules.ItemOf(rank), Is.EqualTo(item));
        }

        [Test]
        public void TheNearestRaiderInReach_Collects()
        {
            Assert.That(RemnantRules.Collector(new[] { 0.9f, 0.1f, 0.5f }), Is.EqualTo(1));
        }

        [Test]
        public void TwoRaidersAtTheSameDistance_GetOneRemnantBetweenThem()
        {
            Assert.That(RemnantRules.Collector(new[] { 0.25f, 0.25f }), Is.EqualTo(0));
        }

        [Test]
        public void TheEdgeOfTheRadius_IsInReach_AndBeyondItIsNot()
        {
            float edge = RemnantRules.PickupRadiusMeters * RemnantRules.PickupRadiusMeters;
            Assert.That(RemnantRules.Collector(new[] { edge }), Is.EqualTo(0));
            Assert.That(RemnantRules.Collector(new[] { edge * 1.01f }), Is.EqualTo(-1));
            Assert.That(RemnantRules.Collector(new float[0]), Is.EqualTo(-1));
        }
    }
}
