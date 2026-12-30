using System;
using LightRaiders.Core;
using NUnit.Framework;

namespace LightRaiders.Tests
{
    public sealed class HeraldBrainTests
    {
        private const int TicksPerSecond = 30;
        private const uint SongTicks = (uint)(HeraldTuning.SongSeconds * TicksPerSecond);
        private const uint GapTicks = (uint)(HeraldTuning.SongGapSeconds * TicksPerSecond);

        private static HeraldBrain NewBrain() => new HeraldBrain(TicksPerSecond, new ChoirGroup());

        private static PerceivedRaider[] Raider(float x, float z, bool inLineOfSight = true) =>
            new[] { new PerceivedRaider(1, x, z, inLineOfSight) };

        /* Twelve metres to the Raider's side: within their screen. */
        private static readonly PerceivedRaider[] InPlace = Raider(12f, 0f);

        /// <summary>Runs ticks up to and including <paramref name="last"/>.</summary>
        /// <returns>The tick a song finished, or null.</returns>
        private static uint? Run(HeraldBrain brain, uint first, uint last, PerceivedRaider[] raiders)
        {
            for (uint tick = first; tick <= last; tick++)
            {
                if (brain.Next(tick, raiders).FinishesSong)
                    return tick;
            }

            return null;
        }

        [Test]
        public void Herald_IsTunedAsThePrdSays()
        {
            Assert.That(HeraldTuning.MaxHealth, Is.EqualTo(75));
            Assert.That(HeraldTuning.SpeedMetersPerSecond, Is.EqualTo(5.5f));
            Assert.That(HeraldTuning.SongSeconds, Is.EqualTo(6));
            Assert.That(HeraldTuning.SongGapSeconds, Is.EqualTo(10));
            Assert.That(HeraldTuning.KeepMeters, Is.EqualTo(12f));
            Assert.That(HeraldTuning.SongChoristers, Is.EqualTo(5));
            Assert.That(HeraldTuning.SongPowers, Is.EqualTo(1));
        }

        [Test]
        public void AnUnbrokenSong_FinishesOnce_AfterSixSeconds()
        {
            HeraldBrain brain = NewBrain();

            brain.Next(1, InPlace);
            Assert.That(brain.State, Is.EqualTo(HeraldState.Singing));
            Assert.That(brain.StateStartTick, Is.EqualTo(1u));

            Assert.That(Run(brain, 2, 1000, InPlace), Is.EqualTo(1 + SongTicks));
            Assert.That(brain.State, Is.EqualTo(HeraldState.Silent));
        }

        [Test]
        public void AFinishedSong_IsFollowedByTenSecondsWithoutSinging()
        {
            HeraldBrain brain = NewBrain();
            uint finished = Run(brain, 1, 1000, InPlace).Value;

            Run(brain, finished + 1, finished + GapTicks - 1, InPlace);
            Assert.That(brain.State, Is.EqualTo(HeraldState.Silent));
            brain.Next(finished + GapTicks, InPlace);
            Assert.That(brain.State, Is.EqualTo(HeraldState.Singing));
        }

        [Test]
        public void Damage_BreaksTheSong_AndNothingFinishes()
        {
            HeraldBrain brain = NewBrain();
            Run(brain, 1, SongTicks, InPlace);

            brain.Interrupt(SongTicks);

            Assert.That(brain.State, Is.EqualTo(HeraldState.Silent));
            Assert.That(Run(brain, SongTicks + 1, SongTicks + GapTicks - 1, InPlace), Is.Null);
            Assert.That(brain.State, Is.EqualTo(HeraldState.Silent));
            brain.Next(SongTicks + GapTicks, InPlace);
            Assert.That(brain.State, Is.EqualTo(HeraldState.Singing));
        }

        [Test]
        public void Damage_WhileSilent_DelaysNothing()
        {
            HeraldBrain brain = NewBrain();

            brain.Interrupt(1);
            brain.Next(2, InPlace);

            Assert.That(brain.State, Is.EqualTo(HeraldState.Singing));
        }

        [Test]
        public void AHeraldThatKnowsNoRaider_PatrolsInSilence()
        {
            HeraldBrain brain = NewBrain();

            HeraldAction action = brain.Next(1, Raider(12f, 0f, inLineOfSight: false));

            Assert.That(action.Kind, Is.EqualTo(HeraldActionKind.Patrol));
            Assert.That(brain.State, Is.EqualTo(HeraldState.Silent));
        }

        [Test]
        public void ASong_OnlyBeginsOnARaidersScreen()
        {
            HeraldBrain brain = NewBrain();

            // The Raider is up-screen of the Herald by more than the little they see below themselves.
            brain.Next(1, Raider(0f, 12f));

            Assert.That(brain.State, Is.EqualTo(HeraldState.Silent));
        }

        /// <summary>The Herald walks what it decides to, in the open, around a Raider who stands still.</summary>
        [Test]
        public void FromAnySide_ItWorksItsWayOntoTheScreen_AndSings([Range(0, 350, 10)] int bearing)
        {
            HeraldBrain brain = NewBrain();
            float x = 15f * (float)Math.Cos(bearing * Math.PI / 180);
            float z = 15f * (float)Math.Sin(bearing * Math.PI / 180);
            const float step = HeraldTuning.SpeedMetersPerSecond / TicksPerSecond;

            for (uint tick = 1; tick <= 10 * TicksPerSecond && brain.State == HeraldState.Silent; tick++)
            {
                HeraldAction action = brain.Next(tick, Raider(-x, -z));
                if (action.Kind != HeraldActionKind.Approach && action.Kind != HeraldActionKind.Reposition)
                    continue;
                float length = (float)Math.Sqrt(action.TargetX * action.TargetX + action.TargetZ * action.TargetZ);
                x += action.TargetX / length * step;
                z += action.TargetZ / length * step;
                Assert.That(Math.Sqrt(x * x + z * z), Is.GreaterThan(HeraldTuning.KeepMeters - HeraldTuning.KeepSlackMeters),
                    "it strayed close enough to back away");
            }

            Assert.That(brain.State, Is.EqualTo(HeraldState.Singing));
        }

        [TestCase(5f)]
        [TestCase(10f)]
        public void ARaiderWhoApproaches_IsBackedAwayFrom_EvenWhileSinging(float distance)
        {
            HeraldBrain brain = NewBrain();
            brain.Next(1, InPlace);

            HeraldAction action = brain.Next(2, Raider(distance, 0f));

            Assert.That(action.Kind, Is.EqualTo(HeraldActionKind.KeepAway));
            Assert.That(brain.Threats.Count, Is.EqualTo(1));
            Assert.That(brain.State, Is.EqualTo(HeraldState.Singing));
        }

        [Test]
        public void ARaiderFartherThanItKeeps_IsApproached_ButNotWhileSinging()
        {
            HeraldBrain silent = NewBrain();
            Assert.That(silent.Next(1, Raider(0f, 15f)).Kind, Is.EqualTo(HeraldActionKind.Approach));

            HeraldBrain singing = NewBrain();
            singing.Next(1, InPlace);
            Assert.That(singing.Next(2, Raider(15f, 0f)).Kind, Is.EqualTo(HeraldActionKind.None));
        }

        [Test]
        public void AtItsDistance_ItStands_AndNoActionIsAnAttack()
        {
            HeraldBrain brain = NewBrain();

            HeraldAction action = brain.Next(1, InPlace);

            Assert.That(action.Kind, Is.EqualTo(HeraldActionKind.None));
            Assert.That(action.TargetX, Is.EqualTo(12f), "it faces its audience");
        }

        [Test]
        public void ARaiderBeyondADoor_IsFollowedOnlyWhenSilent()
        {
            PerceivedRaider[] gone = { PerceivedRaider.Gone(1, 3f, 0f, canFollow: true) };
            HeraldBrain brain = NewBrain();
            brain.Next(1, InPlace);

            Assert.That(brain.Next(2, gone).Kind, Is.EqualTo(HeraldActionKind.None));
            brain.Interrupt(2);
            Assert.That(brain.Next(3, gone).Kind, Is.EqualTo(HeraldActionKind.Follow));
        }
    }
}
