using System;
using LightRaiders.Core;
using NUnit.Framework;

namespace LightRaiders.Tests
{
    public sealed class DoorRuleTests
    {
        private static readonly ChoirRank[] Ranks = (ChoirRank[])Enum.GetValues(typeof(ChoirRank));

        private static bool Admits(ChoirRank rank, LayerKind destination, float escalation) =>
            DoorRule.Admits(rank, destination, escalation);

        [TestCase(0)]
        [TestCase(100)]
        public void Surface_AndLargeInteriors_AdmitEveryRank(float escalation)
        {
            foreach (ChoirRank rank in Ranks)
            {
                Assert.That(Admits(rank, LayerKind.Surface, escalation), Is.True, rank.ToString());
                Assert.That(Admits(rank, LayerKind.LargeInterior, escalation), Is.True, rank.ToString());
            }
        }

        [TestCase(0)]
        [TestCase(100)]
        public void SmallInteriors_AdmitNobody(float escalation)
        {
            foreach (ChoirRank rank in Ranks)
                Assert.That(Admits(rank, LayerKind.SmallInterior, escalation), Is.False, rank.ToString());
        }

        [Test]
        public void Undercroft_BelowEscalation20_AdmitsOnlyAHuntingThrone()
        {
            foreach (ChoirRank rank in Ranks)
                Assert.That(Admits(rank, LayerKind.Undercroft, 19.9f), Is.EqualTo(rank == ChoirRank.Throne), rank.ToString());
        }

        [Test]
        public void Undercroft_FromEscalation20_AdmitsChoristersToo()
        {
            foreach (ChoirRank rank in Ranks)
            {
                Assert.That(Admits(rank, LayerKind.Undercroft, 20),
                    Is.EqualTo(rank == ChoirRank.Chorister || rank == ChoirRank.Throne), rank.ToString());
            }
        }
    }
}
