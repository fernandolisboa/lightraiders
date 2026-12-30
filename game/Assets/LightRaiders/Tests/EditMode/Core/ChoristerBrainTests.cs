using System.Collections.Generic;
using LightRaiders.Core;
using NUnit.Framework;

namespace LightRaiders.Tests
{
    public sealed class ChoristerBrainTests
    {
        private const int TicksPerSecond = 30;
        private const uint WindUpTicks = 12;
        private const uint AttackPeriodTicks = 30;

        private static readonly PerceivedRaider[] Nobody = new PerceivedRaider[0];

        private static PerceivedRaider[] At(float x, float z, bool inLineOfSight = true, int id = 7) =>
            new[] { new PerceivedRaider(id, x, z, inLineOfSight) };

        private static ChoristerBrain NewBrain() => new ChoristerBrain(TicksPerSecond, new ChoirGroup());

        [Test]
        public void Tuning_IsTheOneOfThePrd()
        {
            Assert.That(ChoristerTuning.MaxHealth, Is.EqualTo(50));
            Assert.That(ChoristerTuning.MeleeDamage, Is.EqualTo(10));
            Assert.That(ChoristerTuning.SpeedMetersPerSecond, Is.EqualTo(6f));
            Assert.That(new[] { ChoristerTuning.MinPackSize, ChoristerTuning.MaxPackSize }, Is.EqualTo(new[] { 4, 6 }));
            Assert.That(ChoristerBrain.WindUpTicks(TicksPerSecond), Is.EqualTo(WindUpTicks));
        }

        [Test]
        public void Strike_LandsAfterTheWindUp_OncePerSecond()
        {
            var brain = NewBrain();
            var windUps = new List<uint>();
            var strikes = new List<uint>();

            for (uint tick = 100; tick < 100 + 3 * AttackPeriodTicks; tick++)
            {
                ChoristerActionKind action = brain.Next(tick, At(1, 0)).Kind;
                if (action == ChoristerActionKind.BeginWindUp)
                    windUps.Add(tick);
                else if (action == ChoristerActionKind.Strike)
                    strikes.Add(tick);
            }

            Assert.That(windUps, Is.EqualTo(new uint[] { 100, 130, 160 }));
            Assert.That(strikes, Is.EqualTo(new uint[] { 112, 142, 172 }));
        }

        [Test]
        public void NobodyNoticed_Patrols()
        {
            Assert.That(NewBrain().Next(100, Nobody).Kind, Is.EqualTo(ChoristerActionKind.Patrol));
        }

        [Test]
        public void OutOfStrikingDistance_RunsAtTheRaider()
        {
            ChoristerAction action = NewBrain().Next(100, At(5, -2));

            Assert.That(action.Kind, Is.EqualTo(ChoristerActionKind.Approach));
            Assert.That(new[] { action.TargetX, action.TargetZ }, Is.EqualTo(new[] { 5f, -2f }));
        }

        [TestCase(1.5f, true, TestName = "Strike_LandsOnARaiderStillWithinReach")]
        [TestCase(1.7f, false, TestName = "Strike_MissesARaiderWhoSteppedOutOfReach")]
        public void Strike_DependsOnWhereTheRaiderIsWhenItLands(float distance, bool hits)
        {
            var brain = NewBrain();
            brain.Next(100, At(1, 0));

            ChoristerAction action = brain.Next(112, At(distance, 0));

            Assert.That(action.Kind, Is.EqualTo(hits ? ChoristerActionKind.Strike : ChoristerActionKind.None));
            Assert.That(action.RaiderId, Is.EqualTo(hits ? 7 : 0));
        }

        // The strike is aimed to the right, at a Raider one metre away.
        [TestCase(2f, 0f, true, TestName = "Lunge_FollowsARaiderWhoRunsStraightAway")]
        [TestCase(1f, 2f, false, TestName = "Lunge_DoesNotFollowASidestep")]
        [TestCase(-2f, 0f, false, TestName = "Lunge_DoesNotTurnBack")]
        [TestCase(1.1f, 0f, false, TestName = "Lunge_StandsStillWhileTheRaiderDoes")]
        public void Lunge(float x, float z, bool lunges)
        {
            var brain = NewBrain();
            brain.Next(100, At(1, 0));

            ChoristerAction action = brain.Next(105, At(x, z));

            Assert.That(action.Kind, Is.EqualTo(lunges ? ChoristerActionKind.Lunge : ChoristerActionKind.None));
            Assert.That(new[] { action.TargetX, action.TargetZ }, Is.EqualTo(new[] { lunges ? 1f : 0f, 0f }));
        }

        [Test]
        public void Strike_DoesNotReachThroughCover()
        {
            var brain = NewBrain();
            brain.Next(100, At(1, 0));

            Assert.That(brain.Next(112, At(1, 0, inLineOfSight: false)).Kind, Is.EqualTo(ChoristerActionKind.None));
        }

        [Test]
        public void Strike_IsOnlyForTheRaiderItWasMeantFor()
        {
            var brain = NewBrain();
            brain.Next(100, At(1, 0, id: 7));

            Assert.That(brain.Next(112, At(1, 0, id: 8)).Kind, Is.EqualTo(ChoristerActionKind.None));
        }

        [Test]
        public void ATargetWhoTookADoor_IsFollowedThroughIt_AndNotStruck()
        {
            var brain = NewBrain();
            brain.Next(100, At(1, 0));

            Assert.That(brain.Next(112, new[] { PerceivedRaider.Gone(7, 1, 0, canFollow: true) }).Kind,
                Is.EqualTo(ChoristerActionKind.None), "The blow must not land through a door.");
            Assert.That(brain.Next(113, new[] { PerceivedRaider.Gone(7, 1, 0, canFollow: true) }).Kind,
                Is.EqualTo(ChoristerActionKind.Follow));
        }

        [Test]
        public void ATargetInRefuge_IsKeptAwayFrom()
        {
            var brain = NewBrain();
            brain.Next(100, At(5, 0));

            Assert.That(brain.Next(101, new[] { PerceivedRaider.Gone(7, 5, 0, canFollow: false) }).Kind,
                Is.EqualTo(ChoristerActionKind.Retreat));
            Assert.That(brain.Next(102, new[] { PerceivedRaider.Gone(7, 16, 0, canFollow: false) }).Kind,
                Is.EqualTo(ChoristerActionKind.None));
        }
    }
}
