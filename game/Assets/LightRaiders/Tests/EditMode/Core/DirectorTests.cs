using System;
using System.Collections.Generic;
using System.Linq;
using LightRaiders.Core;
using NUnit.Framework;

namespace LightRaiders.Tests
{
    public sealed class DirectorTests
    {
        private const int TicksPerSecond = 30;
        private const uint ReplacementTicks = (uint)(ChoirTuning.ReplacementSeconds * TicksPerSecond);
        private const uint PeriodTicks = (uint)(ChoirTuning.GroupPeriodSeconds * TicksPerSecond);
        private const int Undercroft = 1;

        private static readonly ChoirRank[] AllRanks = (ChoirRank[])Enum.GetValues(typeof(ChoirRank));
        private static readonly ChoirRank[] NoUnits = new ChoirRank[0];
        private static readonly RaiderPosition[] AtTheOrigin = { Surface(0f, 0f) };
        private static readonly RaiderPosition[] InTheUndercroft = { new RaiderPosition(Undercroft, 0f, 0f) };
        private static readonly ManifestSite[] FarAway = { Site(100f, 0f) };

        private static RaiderPosition Surface(float x, float z) => new RaiderPosition(0, x, z);
        private static ManifestSite Site(float x, float z) => new ManifestSite(0, LayerKind.Surface, x, z);

        private static Director NewDirector(int seed, IReadOnlyCollection<ChoirRank> available, params ManifestSite[] sites) =>
            new Director(TicksPerSecond, new Random(seed), available, sites);

        /// <summary>What directors with 200 different seeds manifest first, null for nothing.</summary>
        private static List<Manifestation?> Firsts(float escalation, int raiders, IReadOnlyCollection<ChoirRank> live,
            IReadOnlyCollection<ChoirRank> available, ManifestSite[] sites = null, RaiderPosition[] inPlay = null)
        {
            return Enumerable.Range(0, 200).Select(seed =>
                NewDirector(seed, available, sites ?? FarAway).TryManifest(0, escalation, raiders, live, inPlay ?? AtTheOrigin, out Manifestation first)
                    ? first : (Manifestation?)null).ToList();
        }

        private static List<ChoirRank?> FirstRanks(float escalation, int raiders, IReadOnlyCollection<ChoirRank> live,
            IReadOnlyCollection<ChoirRank> available) =>
            Firsts(escalation, raiders, live, available).Select(first => first?.Rank).ToList();

        /// <summary>Lets a director manifest everything it wants to, one period after another.</summary>
        /// <returns>The first tick at which it may manifest again.</returns>
        private static uint Fill(Director director, uint tick, float escalation, int raiders, List<ChoirRank> live)
        {
            while (director.TryManifest(tick, escalation, raiders, live, AtTheOrigin, out Manifestation group))
            {
                live.AddRange(Enumerable.Repeat(group.Rank, group.Count));
                tick += PeriodTicks;
            }

            return tick;
        }

        [TestCase(ChoirRank.Chorister, 1, 0f, 4, 6)]
        [TestCase(ChoirRank.Power, 3, 0f, 1, 2)]
        [TestCase(ChoirRank.Herald, 4, 20f, 1, 1)]
        [TestCase(ChoirRank.Dominion, 10, 45f, 1, 1)]
        [TestCase(ChoirRank.Throne, 0, 80f, 1, 1)]
        public void Ranks_CostUnlockAndGroupAsTuned(ChoirRank rank, int cost, float unlocksAt, int min, int max)
        {
            Assert.That(ChoirTuning.Cost(rank), Is.EqualTo(cost));
            Assert.That(ChoirTuning.UnlocksAt(rank), Is.EqualTo(unlocksAt));
            Assert.That(ChoirTuning.GroupSize(rank), Is.EqualTo((min, max)));
        }

        [Test]
        public void Ranks_UnknownRankThrows()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => ChoirTuning.Cost((ChoirRank)99));
            Assert.Throws<ArgumentOutOfRangeException>(() => ChoirTuning.UnlocksAt((ChoirRank)99));
            Assert.Throws<ArgumentOutOfRangeException>(() => ChoirTuning.GroupSize((ChoirRank)99));
        }

        [Test]
        public void ANewSoloRaid_BeginsWithinSixPoints_AndNeverEmpty()
        {
            for (int seed = 0; seed < 200; seed++)
            {
                var live = new List<ChoirRank>();
                Fill(NewDirector(seed, AllRanks, FarAway), 0, 0f, 1, live);

                Assert.That(live.Sum(ChoirTuning.Cost), Is.InRange(1, 6));
            }
        }

        [TestCase(1, 40)]
        [TestCase(2, 60)]
        [TestCase(3, 80)]
        public void LiveCost_NeverExceedsTheBudget_AndTheCapHolds(int raiders, int budgetAtMax)
        {
            var escalation = new Escalation();
            var random = new Random(raiders);
            Director director = NewDirector(raiders, AllRanks, FarAway);
            var live = new List<ChoirRank>();
            int highestCost = 0;

            for (uint tick = 0; tick < 200000; tick += PeriodTicks)
            {
                if (random.Next(4) == 0 && live.Count > 0)
                {
                    int killed = random.Next(live.Count);
                    director.UnitDied(live[killed], tick);
                    live.RemoveAt(killed);
                }

                escalation.Advance(ChoirTuning.GroupPeriodSeconds);
                if (director.TryManifest(tick, escalation.Value, raiders, live, AtTheOrigin, out Manifestation group))
                    live.AddRange(Enumerable.Repeat(group.Rank, group.Count));

                int cost = live.Sum(ChoirTuning.Cost);
                Assert.That(cost, Is.LessThanOrEqualTo(LiveBudget.Points(escalation.Value, raiders)));
                Assert.That(live.Count, Is.LessThanOrEqualTo(ChoirTuning.UnitCap));
                highestCost = Math.Max(highestCost, cost);
            }

            Assert.That(highestCost, Is.GreaterThan(budgetAtMax - ChoirTuning.Cost(ChoirRank.Dominion)), "the simulation must come close to the budget");
        }

        [TestCase(39, true)]
        [TestCase(42, false)]
        public void Cap_HoldsAt45Units_WithBudgetToSpare(int alive, bool manifests)
        {
            var live = Enumerable.Repeat(ChoirRank.Chorister, alive).ToList();

            List<ChoirRank?> firsts = FirstRanks(100f, 3, live, new[] { ChoirRank.Chorister });

            Assert.That(firsts, Is.All.EqualTo(manifests ? ChoirRank.Chorister : (ChoirRank?)null));
        }

        [Test]
        public void Kills_FreeBudget_ButTheReplacementArrivesLater()
        {
            var powers = new[] { ChoirRank.Power };
            Director director = NewDirector(1, powers, FarAway);
            var live = new List<ChoirRank>();
            uint died = Fill(director, 0, 0f, 1, live);
            Assert.That(live.Count, Is.EqualTo(2), "six points buy two Powers");

            live.Clear();
            director.UnitDied(ChoirRank.Power, died);
            director.UnitDied(ChoirRank.Power, died);

            Fill(director, died + ReplacementTicks - 1, 0f, 1, live);
            Assert.That(live, Is.Empty, "a kill must buy a pause");
            Fill(director, died + ReplacementTicks, 0f, 1, live);
            Assert.That(live.Count, Is.EqualTo(2));
        }

        [Test]
        public void Groups_ArriveOneAtATime_HoweverMuchBudgetIsFree()
        {
            Director director = NewDirector(1, AllRanks, FarAway);

            Assert.That(director.TryManifest(5, 60f, 3, NoUnits, AtTheOrigin, out _), Is.True, "the first one does not wait");
            Assert.That(director.IsDue(5 + PeriodTicks - 1), Is.False);
            Assert.That(director.TryManifest(5 + PeriodTicks - 1, 60f, 3, NoUnits, AtTheOrigin, out _), Is.False);
            Assert.That(director.TryManifest(5 + PeriodTicks, 60f, 3, NoUnits, AtTheOrigin, out _), Is.True);
        }

        [Test]
        public void AnExpensiveRank_IsSavedFor_WhileCheaperOnesAreAffordable()
        {
            // The budget grows a point at a time, so a rank that costs ten is never affordable by chance.
            var live = new List<ChoirRank>();
            Director director = NewDirector(1, new[] { ChoirRank.Power, ChoirRank.Dominion }, FarAway);
            uint tick = 0;
            for (float escalation = 0f; escalation <= 100f; escalation += 0.5f)
                tick = Fill(director, tick, escalation, 1, live);

            Assert.That(live, Has.Member(ChoirRank.Dominion));
            Assert.That(live.Count(rank => rank == ChoirRank.Power), Is.GreaterThan(2));
        }

        [TestCase(ChoirRank.Herald)]
        [TestCase(ChoirRank.Dominion)]
        [TestCase(ChoirRank.Throne)]
        public void Rank_DoesNotManifestBelowItsThreshold(ChoirRank rank)
        {
            float threshold = ChoirTuning.UnlocksAt(rank);

            Assert.That(FirstRanks(threshold - 0.01f, 3, NoUnits, AllRanks), Has.No.Member(rank));
            Assert.That(FirstRanks(threshold, 3, NoUnits, AllRanks), Has.Member(rank));
        }

        [Test]
        public void EveryUnlockedRankBelowTheThrone_CanManifest()
        {
            Assert.That(FirstRanks(100f, 1, new[] { ChoirRank.Throne }, AllRanks).Distinct(), Is.EquivalentTo(new ChoirRank?[]
            {
                ChoirRank.Chorister, ChoirRank.Power, ChoirRank.Herald, ChoirRank.Dominion
            }));
        }

        [Test]
        public void Throne_ManifestsEvenWhenTheBudgetIsSpent_AndOnlyOneIsAlive()
        {
            var live = Enumerable.Repeat(ChoirRank.Dominion, 4).ToList();
            Assert.That(FirstRanks(80f, 1, live, AllRanks), Is.All.EqualTo(ChoirRank.Throne));

            live.Add(ChoirRank.Throne);
            Assert.That(FirstRanks(80f, 1, live, AllRanks), Is.All.Null);
        }

        [Test]
        public void AnotherThrone_ManifestsThreeMinutesAfterAKill_AndTheOthersKeepComing()
        {
            const uint died = 1000;
            const uint returns = died + 180 * TicksPerSecond;
            Director director = NewDirector(1, AllRanks, FarAway);
            var live = new List<ChoirRank>();
            Fill(director, 0, 80f, 1, live);
            Assert.That(live, Has.Exactly(1).EqualTo(ChoirRank.Throne));

            live.Clear();
            director.UnitDied(ChoirRank.Throne, died);
            Fill(director, died, 80f, 1, live);
            Assert.That(live, Is.Not.Empty.And.No.Member(ChoirRank.Throne));
            Fill(director, returns - 1, 80f, 1, live);
            Assert.That(live, Has.No.Member(ChoirRank.Throne), "it came back early");
            Fill(director, returns, 80f, 1, live);
            Assert.That(live, Has.Exactly(1).EqualTo(ChoirRank.Throne));
        }

        [TestCase(ChoirRank.Chorister)]
        [TestCase(ChoirRank.Power)]
        [TestCase(ChoirRank.Herald)]
        [TestCase(ChoirRank.Dominion)]
        [TestCase(ChoirRank.Throne)]
        public void UnavailableRank_IsSkipped(ChoirRank unavailable)
        {
            List<ChoirRank?> firsts = FirstRanks(100f, 1, NoUnits, AllRanks.Where(rank => rank != unavailable).ToList());

            Assert.That(firsts, Has.No.Member(unavailable));
            Assert.That(firsts, Has.No.Member(null));
        }

        [Test]
        public void WithNoRankAvailable_NothingManifests()
        {
            Assert.That(FirstRanks(100f, 3, NoUnits, NoUnits), Is.All.Null);
        }

        [Test]
        public void WhileNobodyIsInPlay_NothingManifests()
        {
            // The only Raider of the raid waits to respawn.
            Assert.That(Firsts(100f, 1, NoUnits, AllRanks, inPlay: new RaiderPosition[0]), Is.All.Null);
        }

        [Test]
        public void SameSeedAndInputs_GiveTheSameRaid()
        {
            List<Manifestation> Run()
            {
                Director director = NewDirector(7, AllRanks, Site(100f, 0f), Site(-100f, 0f), Site(0f, 100f));
                var live = new List<ChoirRank>();
                var groups = new List<Manifestation>();
                for (uint step = 0; step < 100; step++)
                {
                    if (!director.TryManifest(step * PeriodTicks, step, 3, live, AtTheOrigin, out Manifestation group))
                        continue;
                    groups.Add(group);
                    live.AddRange(Enumerable.Repeat(group.Rank, group.Count));
                }

                return groups;
            }

            Assert.That(Run(), Is.Not.Empty);
            Assert.That(Run(), Is.EqualTo(Run()));
        }

        [Test]
        public void NothingManifestsOnARaidersScreen_WhileAnOffScreenSiteExists()
        {
            // Up-screen of one Raider, beside the other, and out of sight of both.
            ManifestSite[] sites = { Site(0f, 17f), Site(60f, 5f), Site(25f, -30f) };
            RaiderPosition[] raiders = { Surface(0f, 0f), Surface(50f, 0f) };

            Assert.That(Firsts(0f, 2, NoUnits, AllRanks, sites, raiders).Select(first => first?.Site), Is.All.EqualTo(2));
        }

        [Test]
        public void WithEverySiteOnScreen_TheGroupManifestsAtLeast12MetersFromEveryRaider()
        {
            // All on the first Raider's screen, and only one far enough from both.
            ManifestSite[] sites = { Site(0f, 8f), Site(15f, 5f), Site(-15f, 5f) };
            RaiderPosition[] raiders = { Surface(0f, 0f), Surface(20f, 0f) };

            List<Manifestation?> firsts = Firsts(0f, 2, NoUnits, AllRanks, sites, raiders);

            Assert.That(firsts.Select(first => first?.Site), Is.All.EqualTo(2));
            foreach (Manifestation group in firsts)
            {
                for (int member = 0; member < group.Count; member++)
                {
                    (float x, float z) = GroupFormation.Offset(member, group.Count);
                    x += sites[2].X;
                    z += sites[2].Z;
                    Assert.That(raiders.Min(raider => Math.Sqrt(Math.Pow(x - raider.X, 2) + Math.Pow(z - raider.Z, 2))), Is.GreaterThanOrEqualTo(12));
                }
            }
        }

        [Test]
        public void WithEverySiteTooClose_TheGroupWaits_AndIsNotLost()
        {
            Director director = NewDirector(1, AllRanks, Site(0f, 8f));

            Assert.That(director.TryManifest(0, 0f, 1, NoUnits, AtTheOrigin, out _), Is.False);
            Assert.That(director.TryManifest(1, 0f, 1, NoUnits, new[] { Surface(60f, 0f) }, out _), Is.True);
        }

        [Test]
        public void ARaider_CoversOnlySitesOfTheirOwnLayer()
        {
            Assert.That(Firsts(0f, 1, NoUnits, AllRanks, new[] { Site(0f, 0f) }, InTheUndercroft), Has.No.Member(null));
        }

        [Test]
        public void UndercroftSites_AreForChoristersAlone_FromEscalation20()
        {
            ManifestSite[] sites = { new ManifestSite(Undercroft, LayerKind.Undercroft, 100f, 0f) };

            Assert.That(Firsts(19.9f, 3, NoUnits, AllRanks, sites, InTheUndercroft), Is.All.Null);
            Assert.That(Firsts(20f, 3, NoUnits, AllRanks, sites, InTheUndercroft).Select(first => first?.Rank).Distinct(),
                Is.EquivalentTo(new ChoirRank?[] { ChoirRank.Chorister, null }));
            Assert.That(Firsts(100f, 3, NoUnits, new[] { ChoirRank.Throne }, sites, InTheUndercroft), Is.All.Null);
        }

        [Test]
        public void NothingManifestsInTheUndercroft_WhileNoRaiderIsThere()
        {
            ManifestSite[] sites = { new ManifestSite(Undercroft, LayerKind.Undercroft, 100f, 0f) };

            Assert.That(Firsts(100f, 3, NoUnits, new[] { ChoirRank.Chorister }, sites, AtTheOrigin), Is.All.Null);
        }

        [Test]
        public void ShareOfGroupsThatSeekRaiders_RisesWithEscalation()
        {
            int Seeking(float escalation) => Firsts(escalation, 3, NoUnits, new[] { ChoirRank.Power }).Count(first => first.Value.SeeksRaiders);

            Assert.That(Seeking(0f), Is.EqualTo(0));
            Assert.That(Seeking(50f), Is.InRange(50, 110));
            Assert.That(Seeking(100f), Is.InRange(135, 185));
        }

        [Test]
        public void AGroupThatSeeksRaiders_ManifestsInTheLayerOfOne()
        {
            ManifestSite[] sites = { Site(100f, 0f), new ManifestSite(Undercroft, LayerKind.Undercroft, 100f, 0f) };
            var choristers = new[] { ChoirRank.Chorister };

            List<Manifestation?> onlyBelow = Firsts(100f, 1, NoUnits, choristers, sites, InTheUndercroft);
            Assert.That(onlyBelow.Where(first => first.Value.SeeksRaiders).Select(first => first.Value.Site).Distinct(), Is.EqualTo(new[] { 1 }));
            Assert.That(onlyBelow.Select(first => first.Value.Site), Has.Member(0), "the others patrol anywhere");

            RaiderPosition[] indoors = { new RaiderPosition(5, 0f, 0f) };
            Assert.That(Firsts(100f, 1, NoUnits, choristers, sites, indoors).Any(first => first.Value.SeeksRaiders), Is.False);
        }

        [Test]
        public void Formation_KeepsMembersApart_AndWithinItsRadius()
        {
            int largest = AllRanks.Max(rank => ChoirTuning.GroupSize(rank).Max);
            for (int count = 1; count <= largest; count++)
            {
                List<(float X, float Z)> offsets = Enumerable.Range(0, count).Select(member => GroupFormation.Offset(member, count)).ToList();
                for (int i = 0; i < count; i++)
                {
                    // Bodies and glow reach a little over a meter farther.
                    Assert.That(Math.Sqrt(offsets[i].X * offsets[i].X + offsets[i].Z * offsets[i].Z), Is.LessThanOrEqualTo(GroupFormation.RadiusMeters - 1.25));
                    for (int j = 0; j < i; j++)
                        Assert.That(Math.Pow(offsets[i].X - offsets[j].X, 2) + Math.Pow(offsets[i].Z - offsets[j].Z, 2),
                            Is.GreaterThanOrEqualTo(GroupFormation.SpacingMeters * GroupFormation.SpacingMeters - 0.001));
                }
            }
        }

        [TestCase(10f, 1)]
        [TestCase(50f, 2)]
        [TestCase(79f, 3)]
        public void AnExfilWave_IsWorthHalfTheBudget(float escalation, int raiders)
        {
            for (int seed = 0; seed < 100; seed++)
            {
                IReadOnlyList<(ChoirRank Rank, int Count)> wave = NewDirector(seed, AllRanks, FarAway).PickWave(escalation, raiders);

                Assert.That(wave.Sum(group => ChoirTuning.Cost(group.Rank) * group.Count),
                    Is.EqualTo(LiveBudget.Points(escalation, raiders) / 2));
                Assert.That(wave.Select(group => group.Rank), Has.None.EqualTo(ChoirRank.Throne));
                Assert.That(wave.Select(group => ChoirTuning.UnlocksAt(group.Rank)), Is.All.LessThanOrEqualTo(escalation));
                Assert.That(wave.All(group => group.Count >= 1 && group.Count <= ChoirTuning.GroupSize(group.Rank).Max));
            }
        }

        [Test]
        public void GroupsOfAWave_TakeTurnsAtTheNearestSites()
        {
            Director director = NewDirector(1, AllRanks, Site(140f, 0f), Site(20f, 0f), Site(30f, 0f), Site(40f, 0f));

            List<int> sites = Enumerable.Range(0, 4).Select(group =>
            {
                director.TryPickReinforcementSite(0f, 0f, AtTheOrigin, out int site, group);
                return site;
            }).ToList();

            Assert.That(sites, Is.EqualTo(new[] { 1, 2, 3, 1 }));
        }

        [Test]
        public void GroupsOfAWave_WaitAroundTheSite_UntilItDeparts()
        {
            List<GuardPost> posts = Enumerable.Range(0, 16).Select(group => GuardPost.Around(10f, 20f, group, 1350)).ToList();

            Assert.That((posts[0].X, posts[0].Z), Is.EqualTo((10f, 20f)));
            Assert.That(posts.Select(post => post.UntilTick), Is.All.EqualTo(1350));
            for (int i = 0; i < posts.Count; i++)
            {
                Assert.That(Math.Sqrt(Math.Pow(posts[i].X - 10f, 2) + Math.Pow(posts[i].Z - 20f, 2)),
                    Is.LessThanOrEqualTo(ChoirTuning.ExfilWaveSpreadMeters + 0.001));
                for (int j = 0; j < i; j++)
                    Assert.That(Math.Sqrt(Math.Pow(posts[i].X - posts[j].X, 2) + Math.Pow(posts[i].Z - posts[j].Z, 2)), Is.GreaterThan(0.8));
            }
        }

        [TestCase(39, true)]
        [TestCase(42, false)]
        public void Reinforcements_CountTowardTheCap(int reinforcements, bool manifests)
        {
            bool manifested = NewDirector(1, new[] { ChoirRank.Chorister }, FarAway)
                .TryManifest(0, 100f, 3, NoUnits, AtTheOrigin, out _, reinforcements);

            Assert.That(manifested, Is.EqualTo(manifests));
        }

        [Test]
        public void Reinforcements_DoNotSpendTheBudget()
        {
            bool manifested = NewDirector(1, new[] { ChoirRank.Power }, FarAway)
                .TryManifest(0, 0f, 1, NoUnits, AtTheOrigin, out _, reinforcements: 20);

            Assert.That(manifested);
        }

        [TestCase(6, 0, 6)]
        [TestCase(6, 40, 5)]
        [TestCase(6, 45, 0)]
        [TestCase(1, 50, 0)]
        public void Reinforcements_RespectTheCapOf45(int wanted, int alive, int fit)
        {
            Assert.That(Director.RoomFor(wanted, alive), Is.EqualTo(fit));
        }

        [Test]
        public void Reinforcements_ManifestAtTheNearestOffScreenSurfaceSite()
        {
            var sites = new[]
            {
                Site(100f, 0f),
                Site(1f, 0f), // on screen
                new ManifestSite(Undercroft, LayerKind.Undercroft, 40f, 0f),
                Site(40f, 0f),
            };

            bool found = NewDirector(1, AllRanks, sites).TryPickReinforcementSite(0f, 0f, AtTheOrigin, out int site);

            Assert.That(found);
            Assert.That(site, Is.EqualTo(3));
        }

        [Test]
        public void Reinforcements_NeverManifestOnTopOfARaider()
        {
            bool found = NewDirector(1, AllRanks, Site(1f, 0f)).TryPickReinforcementSite(0f, 0f, AtTheOrigin, out _);

            Assert.That(found, Is.False);
        }
    }
}
