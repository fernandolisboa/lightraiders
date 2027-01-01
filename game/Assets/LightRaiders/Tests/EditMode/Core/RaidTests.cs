using System.Collections.Generic;
using LightRaiders.Core;
using NUnit.Framework;

namespace LightRaiders.Tests
{
    public sealed class RaidTests
    {
        private const double TickSeconds = 1.0 / 30;

        /// <summary>How long Escalation takes to rise this much by time alone.</summary>
        private static double SecondsToRise(int escalation) => (double)escalation * ChoirTuning.TimeRampSeconds / ChoirTuning.TimeRampEscalation;

        private static Raid RaidInProgress()
        {
            var raid = new Raid();
            raid.Tick(TickSeconds, inPlay: 1, waiting: 0);
            return raid;
        }

        [Test]
        public void Escalation_StaysAtZero_UntilARaiderIsInPlay()
        {
            var raid = new Raid();

            for (int i = 0; i < 100; i++)
                raid.Tick(60, inPlay: 0, waiting: 0);

            Assert.That(raid.InProgress, Is.False);
            Assert.That(raid.Escalation, Is.EqualTo(0f));
        }

        [Test]
        public void Raid_BeginsAtZero_WithTheFirstRaiderInPlay()
        {
            var raid = new Raid();

            raid.Tick(60, inPlay: 1, waiting: 0);

            Assert.That(raid.InProgress, Is.True);
            Assert.That(raid.Escalation, Is.EqualTo(0f));
        }

        [Test]
        public void Escalation_RisesOnSchedule_WhileTheRaidIsInProgress()
        {
            Raid raid = RaidInProgress();

            for (int second = 0; second < SecondsToRise(40); second++)
                raid.Tick(1, inPlay: 1, waiting: 0);

            Assert.That(raid.Escalation, Is.EqualTo(40f).Within(0.001f));
        }

        [Test]
        public void Raid_DoesNotReset_WhileItsOnlyRaiderWaitsToRespawn()
        {
            Raid raid = RaidInProgress();
            raid.Tick(SecondsToRise(10), inPlay: 1, waiting: 0);

            RaidTick tick = raid.Tick(SecondsToRise(10), inPlay: 0, waiting: 1);

            Assert.That(tick.Reset, Is.False);
            Assert.That(raid.Escalation, Is.EqualTo(20f).Within(0.001f));
        }

        [Test]
        public void Raid_ResetsOnce_WhenNoRaiderIsLeft()
        {
            Raid raid = RaidInProgress();
            raid.Tick(SecondsToRise(10), inPlay: 1, waiting: 0);

            Assert.That(raid.Tick(TickSeconds, inPlay: 0, waiting: 0).Reset, Is.True);
            Assert.That(raid.InProgress, Is.False);
            Assert.That(raid.Escalation, Is.EqualTo(0f));
            Assert.That(raid.Budget, Is.EqualTo(0));
            Assert.That(raid.Tick(TickSeconds, inPlay: 0, waiting: 0).Reset, Is.False);
        }

        [Test]
        public void Rejoin_AfterAReset_StartsANewRaidAtZero()
        {
            Raid raid = RaidInProgress();
            raid.Tick(SecondsToRise(10), inPlay: 1, waiting: 0);
            raid.Tick(TickSeconds, inPlay: 0, waiting: 0);

            raid.Tick(TickSeconds, inPlay: 1, waiting: 0);

            Assert.That(raid.InProgress, Is.True);
            Assert.That(raid.Escalation, Is.EqualTo(0f));
        }

        [Test]
        public void LateJoiner_EntersTheRaidInProgress()
        {
            Raid raid = RaidInProgress();
            raid.Tick(SecondsToRise(10), inPlay: 1, waiting: 0);
            int soloBudget = raid.Budget;

            RaidTick tick = raid.Tick(TickSeconds, inPlay: 2, waiting: 0);

            Assert.That(tick.Reset, Is.False);
            Assert.That(raid.Escalation, Is.GreaterThanOrEqualTo(10f));
            Assert.That(raid.Budget, Is.GreaterThan(soloBudget));
        }

        [Test]
        public void EachRankBelowTheThrone_UnlocksOnce_AndTheStartingRanksNever()
        {
            Raid raid = RaidInProgress();
            var unlocked = new List<ChoirRank>();

            for (int second = 0; second < ChoirTuning.TimeRampSeconds; second++)
                unlocked.AddRange(raid.Tick(1, inPlay: 1, waiting: 0).Unlocked);

            Assert.That(unlocked, Is.EqualTo(new[] { ChoirRank.Herald, ChoirRank.Dominion }));
        }

        [Test]
        public void Ranks_UnlockAgain_InTheNextRaid()
        {
            Raid raid = RaidInProgress();
            raid.Tick(SecondsToRise(22), inPlay: 1, waiting: 0);
            raid.Tick(TickSeconds, inPlay: 0, waiting: 0);
            raid.Tick(TickSeconds, inPlay: 1, waiting: 0);

            Assert.That(raid.Tick(SecondsToRise(22), inPlay: 1, waiting: 0).Unlocked, Is.EqualTo(new[] { ChoirRank.Herald }));
        }

        [Test]
        public void Death_IsFinalFromTheFirstThroneOn_UntilTheNextRaid()
        {
            Raid raid = RaidInProgress();
            raid.Tick(ChoirTuning.TimeRampSeconds, inPlay: 1, waiting: 0);
            Assert.That(raid.Escalation, Is.GreaterThanOrEqualTo(80f));
            Assert.That(raid.DeathIsFinal, Is.False, "the Throne has not manifested yet");

            raid.ThroneManifested();
            raid.Tick(TickSeconds, inPlay: 1, waiting: 0);
            Assert.That(raid.DeathIsFinal, Is.True);
            raid.ThroneManifested();
            Assert.That(raid.DeathIsFinal, Is.True, "a second Throne changes nothing");

            raid.Tick(TickSeconds, inPlay: 0, waiting: 0);
            raid.Tick(TickSeconds, inPlay: 1, waiting: 0);
            Assert.That(raid.DeathIsFinal, Is.False);
        }

        [Test]
        public void ThroneManifested_DoesNothing_WithoutARaid()
        {
            var raid = new Raid();

            raid.ThroneManifested();
            raid.Tick(TickSeconds, inPlay: 1, waiting: 0);

            Assert.That(raid.DeathIsFinal, Is.False);
        }

        [Test]
        public void DebugJump_Adds10_AndUnlocksTheRanksItPasses()
        {
            Raid raid = RaidInProgress();

            raid.DebugJump();
            Assert.That(raid.Escalation, Is.EqualTo(10f));
            raid.DebugJump();

            Assert.That(raid.Tick(TickSeconds, inPlay: 1, waiting: 0).Unlocked, Is.EqualTo(new[] { ChoirRank.Herald }));
        }

        [Test]
        public void AnExfilCall_Adds10_AndNothingWithoutARaid()
        {
            var idle = new Raid();
            idle.CallExfil();
            Assert.That(idle.Escalation, Is.EqualTo(0f));

            Raid raid = RaidInProgress();
            raid.CallExfil();
            Assert.That(raid.Escalation, Is.EqualTo(ChoirTuning.ExfilCallStep));
        }

        [Test]
        public void DebugJump_DoesNothing_WithoutARaid()
        {
            var raid = new Raid();

            raid.DebugJump();
            raid.Tick(TickSeconds, inPlay: 1, waiting: 0);

            Assert.That(raid.Escalation, Is.EqualTo(0f));
        }

        [Test]
        public void AFinishedSong_RaisesTheEscalationOfTheRaidByFive()
        {
            var raid = new Raid();
            raid.FinishSong();
            raid.Tick(TickSeconds, inPlay: 1, waiting: 0);
            Assert.That(raid.Escalation, Is.EqualTo(0f), "a song before the raid counts for nothing");

            raid.FinishSong();

            Assert.That(raid.Escalation, Is.EqualTo(5f));
        }
    }
}
