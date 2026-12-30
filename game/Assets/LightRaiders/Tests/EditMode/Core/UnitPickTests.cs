using System;
using System.Collections.Generic;
using System.Linq;
using LightRaiders.Core;
using NUnit.Framework;

namespace LightRaiders.Tests
{
    public sealed class UnitPickTests
    {
        private static readonly ChoirRank[] AllRanks = (ChoirRank[])Enum.GetValues(typeof(ChoirRank));
        private static readonly ChoirRank[] NoUnits = new ChoirRank[0];

        private static List<ChoirRank?> Picks(float escalation, int raiders, IReadOnlyList<ChoirRank> live,
            IReadOnlyCollection<ChoirRank> available, int seed = 1)
        {
            var random = new Random(seed);
            return Enumerable.Range(0, 200)
                .Select(_ => UnitPick.Next(escalation, raiders, live, available, random))
                .ToList();
        }

        [TestCase(ChoirRank.Chorister, 1, 0f)]
        [TestCase(ChoirRank.Power, 3, 0f)]
        [TestCase(ChoirRank.Herald, 4, 20f)]
        [TestCase(ChoirRank.Dominion, 10, 45f)]
        [TestCase(ChoirRank.Throne, 0, 80f)]
        public void Ranks_CostAndUnlockAsTuned(ChoirRank rank, int cost, float unlocksAt)
        {
            Assert.That(ChoirTuning.Cost(rank), Is.EqualTo(cost));
            Assert.That(ChoirTuning.UnlocksAt(rank), Is.EqualTo(unlocksAt));
        }

        [Test]
        public void Ranks_UnknownRankThrows()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => ChoirTuning.Cost((ChoirRank)99));
            Assert.Throws<ArgumentOutOfRangeException>(() => ChoirTuning.UnlocksAt((ChoirRank)99));
        }

        [TestCase(1, 40)]
        [TestCase(2, 60)]
        [TestCase(3, 80)]
        public void LiveCost_NeverExceedsTheBudget_AndCapHolds(int raiders, int budgetAtMax)
        {
            var escalation = new Escalation();
            var random = new Random(raiders);
            var live = new List<ChoirRank>();
            int highestCost = 0;

            for (int step = 0; step < 2000; step++)
            {
                for (int kill = random.Next(3); kill > 0 && live.Count > 0; kill--)
                    live.RemoveAt(random.Next(live.Count));
                escalation.Advance(random.NextDouble());

                ChoirRank? pick;
                while ((pick = UnitPick.Next(escalation.Value, raiders, live, AllRanks, random)) != null)
                {
                    live.Add(pick.Value);

                    int cost = live.Sum(ChoirTuning.Cost);
                    Assert.That(cost, Is.LessThanOrEqualTo(LiveBudget.Points(escalation.Value, raiders)));
                    Assert.That(live.Count, Is.LessThanOrEqualTo(ChoirTuning.UnitCap));
                    highestCost = Math.Max(highestCost, cost);
                }
            }

            Assert.That(highestCost, Is.EqualTo(budgetAtMax), "the simulation must fill the budget");
        }

        [TestCase(44, true)]
        [TestCase(45, false)]
        public void Cap_HoldsAt45Units_WithBudgetToSpare(int alive, bool picks)
        {
            var live = Enumerable.Repeat(ChoirRank.Chorister, alive).ToList();

            ChoirRank? pick = UnitPick.Next(100f, 3, live, AllRanks, new Random(1));

            Assert.That(pick.HasValue, Is.EqualTo(picks));
        }

        [TestCase(ChoirRank.Herald)]
        [TestCase(ChoirRank.Dominion)]
        [TestCase(ChoirRank.Throne)]
        public void Rank_IsNotPickedBelowItsThreshold(ChoirRank rank)
        {
            float threshold = ChoirTuning.UnlocksAt(rank);

            Assert.That(Picks(threshold - 0.01f, 3, NoUnits, AllRanks), Has.No.Member(rank));
            Assert.That(Picks(threshold, 3, NoUnits, AllRanks), Has.Member(rank));
        }

        [Test]
        public void EveryUnlockedRankBelowTheThrone_CanBePicked()
        {
            var live = new[] { ChoirRank.Throne };

            Assert.That(Picks(100f, 1, live, AllRanks).Distinct(), Is.EquivalentTo(new ChoirRank?[]
            {
                ChoirRank.Chorister, ChoirRank.Power, ChoirRank.Herald, ChoirRank.Dominion
            }));
        }

        [Test]
        public void Throne_AtMostOneIsAlive()
        {
            var live = new[] { ChoirRank.Throne };

            Assert.That(Picks(100f, 3, live, AllRanks), Has.No.Member(ChoirRank.Throne));
        }

        [Test]
        public void Throne_ManifestsEvenWhenTheBudgetIsSpent()
        {
            var live = Enumerable.Repeat(ChoirRank.Dominion, 4).ToList();

            ChoirRank? pick = UnitPick.Next(80f, 1, live, AllRanks, new Random(1));

            Assert.That(pick, Is.EqualTo(ChoirRank.Throne));
        }

        [Test]
        public void Pick_IsNothing_WhenTheBudgetIsSpent()
        {
            var live = Enumerable.Repeat(ChoirRank.Dominion, 4).ToList();

            ChoirRank? pick = UnitPick.Next(79f, 1, live, AllRanks, new Random(1));

            Assert.That(pick, Is.Null);
        }

        [TestCase(ChoirRank.Chorister)]
        [TestCase(ChoirRank.Power)]
        [TestCase(ChoirRank.Herald)]
        [TestCase(ChoirRank.Dominion)]
        [TestCase(ChoirRank.Throne)]
        public void UnavailableRank_IsNeverPicked(ChoirRank unavailable)
        {
            var available = AllRanks.Where(rank => rank != unavailable).ToList();

            List<ChoirRank?> picks = Picks(100f, 1, NoUnits, available);

            Assert.That(picks, Has.No.Member(unavailable));
            Assert.That(picks, Has.No.Member(null));
        }

        [Test]
        public void SameSeedAndInputs_GiveTheSamePicks()
        {
            var live = new[] { ChoirRank.Throne };

            Assert.That(Picks(100f, 2, live, AllRanks, seed: 7), Is.EqualTo(Picks(100f, 2, live, AllRanks, seed: 7)));
        }

        [Test]
        public void Pick_IsNothing_WithoutRaiders()
        {
            ChoirRank? pick = UnitPick.Next(100f, 0, NoUnits, AllRanks, new Random(1));

            Assert.That(pick, Is.Null);
        }
    }
}
